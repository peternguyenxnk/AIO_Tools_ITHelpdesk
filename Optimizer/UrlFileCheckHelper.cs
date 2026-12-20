using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// Offline URL/File check (Security group). Everything runs
    /// locally: URL heuristics + local allow/block policy + optional
    /// cached public blocklist, file hash/magic/disguise checks,
    /// Authenticode trust, bundled YARA rules and a targeted
    /// Microsoft Defender scan (MpCmdRun, remediation disabled).
    /// The only network actions are explicit user clicks: updating
    /// the public blocklist cache, and opening a VirusTotal web
    /// search link in the browser. There is no VirusTotal API use
    /// and nothing is ever uploaded by this app. A clean result is
    /// "no signal found", never a guarantee of safety.
    /// </summary>
    internal sealed class FileCheckResult {
        public string Path = string.Empty;
        public long SizeBytes = -1;
        public string Sha256 = string.Empty;
        public string Sha1 = string.Empty;
        public string Md5 = string.Empty;
        public string DetectedType = string.Empty;
        public readonly List<string> Findings = new List<string>();
        public int Score;
        public string Level = "LOW";
        public string SignatureSummary = string.Empty;
        public string YaraSummary = string.Empty;
        public string DefenderSummary = string.Empty;
    }

    internal sealed class BlocklistInfo {
        public int DomainCount;
        public DateTime UpdatedLocal;
        public bool HasCache;
        public string Source = "URLhaus hostfile (abuse.ch)";
    }

    internal static class UrlFileCheckHelper {
        public const string BlocklistUrl =
            "https://urlhaus.abuse.ch/downloads/hostfile/";
        const long MaxBlocklistBytes = 8L * 1024 * 1024;
        const long MaxHashBytes = 2L * 1024 * 1024 * 1024;

        static string CacheDir()
        {
            string dir = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData),
                @"AIO_Helpdesk");
            Directory.CreateDirectory(dir);
            return dir;
        }
        static string BlocklistPath()
        {
            return Path.Combine(CacheDir(), "urlhaus-hosts.txt");
        }

        public static BlocklistInfo GetBlocklistInfo()
        {
            BlocklistInfo info = new BlocklistInfo();
            string path = BlocklistPath();
            if (File.Exists(path))
            {
                info.HasCache = true;
                info.UpdatedLocal = File.GetLastWriteTime(path);
                info.DomainCount = LoadBlocklist().Count;
            }
            return info;
        }

        public static HashSet<string> LoadBlocklist()
        {
            HashSet<string> domains = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = BlocklistPath();
                if (!File.Exists(path)) return domains;
                foreach (string line in File.ReadAllLines(path))
                {
                    string domain = ParseHostLine(line);
                    if (domain.Length > 0) domains.Add(domain);
                }
            }
            catch { }
            return domains;
        }

        internal static string ParseHostLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return string.Empty;
            string s = line.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal))
                return string.Empty;
            string[] parts = s.Split(new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries);
            string candidate = parts.Length >= 2 ? parts[1] : parts[0];
            if (candidate == "localhost") return string.Empty;
            return BrowserQuickInspectionHelper
                .NormalizeDomain(candidate);
        }

        /// <summary>Manual, explicit update only. HTTPS, size-capped,
        /// written to a temp file first so a failed download never
        /// destroys the previous cache.</summary>
        public static BlocklistInfo UpdateBlocklist()
        {
            ServicePointManager.SecurityProtocol |=
                SecurityProtocolType.Tls12;
            HttpWebRequest request =
                (HttpWebRequest)WebRequest.Create(BlocklistUrl);
            request.Timeout = 30000;
            request.UserAgent = "AIO-Tools-ITHelpdesk";
            string temp = BlocklistPath() + ".tmp";
            using (HttpWebResponse response =
                (HttpWebResponse)request.GetResponse())
            using (Stream input = response.GetResponseStream())
            using (FileStream output = new FileStream(temp,
                FileMode.Create, FileAccess.Write))
            {
                byte[] buffer = new byte[65536];
                long total = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > MaxBlocklistBytes)
                        throw new InvalidOperationException(
                            "Blocklist download exceeded size cap.");
                    output.Write(buffer, 0, read);
                }
            }
            if (new FileInfo(temp).Length == 0)
                throw new InvalidOperationException(
                    "Blocklist download was empty.");
            if (File.Exists(BlocklistPath()))
                File.Delete(BlocklistPath());
            File.Move(temp, BlocklistPath());
            return GetBlocklistInfo();
        }

        public static UrlVerdict CheckUrl(string url)
        {
            UrlVerdict verdict = BrowserQuickInspectionHelper
                .EvaluateUrl(url,
                    BrowserQuickInspectionHelper.LoadPolicy());
            if (verdict.Level != "BLOCKED" &&
                verdict.Level != "ALLOWED" &&
                verdict.Domain.Length > 0)
            {
                HashSet<string> blocklist = LoadBlocklist();
                if (blocklist.Count > 0 &&
                    (blocklist.Contains(verdict.Domain) ||
                     blocklist.Contains(BrowserQuickInspectionHelper
                         .RegistrableDomain(verdict.Domain))))
                {
                    verdict.Score = 100;
                    verdict.Level = "BLOCKED";
                    verdict.Reasons.Insert(0,
                        "Domain is in the cached public blocklist " +
                        "(URLhaus). Treat as malicious until proven " +
                        "otherwise.");
                }
                else if (blocklist.Count == 0)
                {
                    verdict.Reasons.Add(
                        "Public blocklist cache is empty; update it " +
                        "manually for an offline blocklist check.");
                }
            }
            return verdict;
        }

        public static string VirusTotalSearchUrl(string hashOrUrl)
        {
            // Manual web link only: no API key, no upload. The user
            // decides on the VirusTotal site whether to search or
            // upload anything.
            return "https://www.virustotal.com/gui/search/" +
                Uri.EscapeDataString(hashOrUrl ?? string.Empty);
        }

        // ---------- file checks ----------

        public static FileCheckResult CheckFile(string path,
            bool runYara, bool runDefender,
            CancellationToken cancellationToken)
        {
            FileCheckResult r = new FileCheckResult { Path = path };
            FileInfo info = new FileInfo(path);
            if (!info.Exists)
            {
                r.Level = "HIGH-ATTENTION";
                r.Score = 80;
                r.Findings.Add("File not found.");
                return r;
            }
            r.SizeBytes = info.Length;
            if (info.Length <= MaxHashBytes)
            {
                r.Sha256 = HashFile(path, "SHA256");
                r.Sha1 = HashFile(path, "SHA1");
                r.Md5 = HashFile(path, "MD5");
            }
            else r.Findings.Add("File over 2 GB: hash skipped.");

            byte[] head = ReadHead(path, 4096);
            r.DetectedType = DetectType(head);
            CheckDisguise(r, path, head);
            CheckZoneIdentifier(r, path);

            try
            {
                DriverInstallHelper.AuthenticodeResult auth =
                    DriverInstallHelper.VerifyAuthenticode(path);
                r.SignatureSummary = auth.Describe();
                string ext = Path.GetExtension(path)
                    .ToLowerInvariant();
                bool executable = IsExecutableExtension(ext) ||
                    r.DetectedType.StartsWith("PE executable",
                        StringComparison.Ordinal);
                if (executable && !auth.HasEmbeddedSignature)
                {
                    r.Score += 25;
                    r.Findings.Add(
                        "Executable without an Authenticode signature.");
                }
                else if (executable && !auth.WinVerifyTrustOk)
                {
                    r.Score += 35;
                    r.Findings.Add(
                        "Authenticode signature present but Windows " +
                        "does not trust it (status 0x" +
                        auth.WinVerifyTrustStatus.ToString("X8",
                            CultureInfo.InvariantCulture) + ").");
                }
                else if (executable)
                    r.Findings.Add("Authenticode trusted; signer: " +
                        auth.SignerSubject);
            }
            catch (Exception ex)
            {
                r.SignatureSummary = "Signature check failed: " +
                    ex.Message;
            }

            if (runYara) r.YaraSummary = RunYara(r, path,
                cancellationToken);
            if (runDefender) r.DefenderSummary = RunDefender(r, path);

            if (r.Score > 100) r.Score = 100;
            r.Level = r.Score >= 60 ? "HIGH-ATTENTION"
                : r.Score >= 30 ? "REVIEW" : "LOW";
            if (r.Findings.Count == 0)
                r.Findings.Add(
                    "No heuristic signal found. This is not a " +
                    "guarantee the file is safe.");
            return r;
        }

        static string RunYara(FileCheckResult r, string path,
            CancellationToken cancellationToken)
        {
            string engine = YaraScannerHelper.LocateEngine(null);
            List<YaraScannerHelper.RuleFile> rules =
                YaraScannerHelper.ListRules();
            List<string> rulePaths = new List<string>();
            foreach (YaraScannerHelper.RuleFile rule in rules)
                rulePaths.Add(rule.Path);
            if (string.IsNullOrEmpty(engine) || rulePaths.Count == 0)
                return "YARA not run: bundled engine or rules not found.";
            YaraScannerHelper.ScanResult result = YaraScannerHelper.Scan(
                engine, rulePaths,
                new List<YaraScannerHelper.YaraTarget> {
                    new YaraScannerHelper.YaraTarget {
                        Kind = YaraScannerHelper.TargetKind.File,
                        Path = path, Display = Path.GetFileName(path) } },
                false, 60, 256, cancellationToken, null);
            if (result.Findings.Count > 0)
            {
                r.Score += 60;
                List<string> names = new List<string>();
                foreach (YaraScannerHelper.Finding f in result.Findings)
                    names.Add(f.RuleName);
                r.Findings.Add("YARA match: " +
                    string.Join(", ", names.ToArray()));
                return "YARA: " + result.Findings.Count +
                    " match(es) with bundled rules.";
            }
            if (result.Errors.Count > 0 || result.Cancelled ||
                result.TimedOut)
                return "YARA incomplete: " + string.Join("; ",
                    result.Errors.ToArray());
            return "YARA: no match with bundled rules (not a " +
                "guarantee of safety).";
        }

        static string RunDefender(FileCheckResult r, string path)
        {
            string mpCmdRun = LocateMpCmdRun();
            if (mpCmdRun.Length == 0)
                return "Defender not run: MpCmdRun.exe not found " +
                    "(Defender may be replaced by another antivirus).";
            try
            {
                ProcessStartInfo start = new ProcessStartInfo {
                    FileName = mpCmdRun,
                    Arguments = "-Scan -ScanType 3 -File \"" + path +
                        "\" -DisableRemediation",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process process = Process.Start(start))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    string error = process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(180000))
                    {
                        try { process.Kill(); } catch { }
                        return "Defender scan timed out after 180 s.";
                    }
                    string detail = (output + " " + error).Trim();
                    if (process.ExitCode == 0)
                        return "Defender targeted scan: no threat " +
                            "found (not a guarantee of safety).";
                    if (process.ExitCode == 2)
                    {
                        r.Score += 70;
                        r.Findings.Add(
                            "Microsoft Defender reports a threat in " +
                            "this file. Do not open it; follow " +
                            "Windows Security guidance.");
                        return "Defender targeted scan: THREAT FOUND. " +
                            FirstLine(detail);
                    }
                    return "Defender scan exit code " +
                        process.ExitCode + ": " + FirstLine(detail);
                }
            }
            catch (Exception ex)
            {
                return "Defender scan failed: " + ex.Message;
            }
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string[] lines = text.Split(new[] { '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : string.Empty;
        }

        internal static string LocateMpCmdRun()
        {
            string programFiles = Environment.GetFolderPath(
                Environment.SpecialFolder.ProgramFiles);
            string direct = Path.Combine(programFiles,
                @"Windows Defender\MpCmdRun.exe");
            if (File.Exists(direct)) return direct;
            string platform = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonApplicationData),
                @"Microsoft\Windows Defender\Platform");
            string best = string.Empty;
            DateTime bestTime = DateTime.MinValue;
            try
            {
                if (Directory.Exists(platform))
                    foreach (string dir in Directory.GetDirectories(
                        platform))
                    {
                        string candidate = Path.Combine(dir,
                            "MpCmdRun.exe");
                        if (!File.Exists(candidate)) continue;
                        DateTime written =
                            File.GetLastWriteTime(candidate);
                        if (written > bestTime)
                        {
                            bestTime = written;
                            best = candidate;
                        }
                    }
            }
            catch { }
            return best;
        }

        internal static string DetectType(byte[] head)
        {
            if (head == null || head.Length < 4) return "unknown";
            if (head[0] == 0x4D && head[1] == 0x5A)
                return "PE executable (MZ)";
            if (head[0] == 0x50 && head[1] == 0x4B &&
                head[2] == 0x03 && head[3] == 0x04)
                return "ZIP container (zip/office/jar/apk)";
            if (StartsWithAscii(head, "%PDF")) return "PDF document";
            if (head[0] == 0x89 && head[1] == 0x50 &&
                head[2] == 0x4E && head[3] == 0x47) return "PNG image";
            if (head[0] == 0xFF && head[1] == 0xD8 &&
                head[2] == 0xFF) return "JPEG image";
            if (StartsWithAscii(head, "GIF8")) return "GIF image";
            if (head[0] == 0x7F && head[1] == 0x45 &&
                head[2] == 0x4C && head[3] == 0x46)
                return "ELF executable (Linux)";
            if (head[0] == 0xD0 && head[1] == 0xCF &&
                head[2] == 0x11 && head[3] == 0xE0)
                return "OLE compound (legacy Office/MSI)";
            if (StartsWithAscii(head, "#!")) return "script (shebang)";
            if (StartsWithAscii(head, "Rar!")) return "RAR archive";
            if (head[0] == 0x37 && head[1] == 0x7A &&
                head[2] == 0xBC && head[3] == 0xAF)
                return "7-Zip archive";
            return "unknown / text";
        }

        static bool StartsWithAscii(byte[] head, string text)
        {
            if (head.Length < text.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (head[i] != (byte)text[i]) return false;
            return true;
        }

        internal static bool IsExecutableExtension(string ext)
        {
            foreach (string e in new[] { ".exe", ".dll", ".scr",
                ".com", ".msi", ".bat", ".cmd", ".ps1", ".vbs", ".js",
                ".jse", ".wsf", ".hta", ".jar", ".lnk", ".reg" })
                if (ext == e) return true;
            return false;
        }

        static void CheckDisguise(FileCheckResult r, string path,
            byte[] head)
        {
            string name = Path.GetFileName(path);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (name.IndexOf('\u202E') >= 0 || name.IndexOf('\u202D') >= 0)
            {
                r.Score += 50;
                r.Findings.Add(
                    "File name contains a right-to-left override " +
                    "character (classic extension disguise).");
            }
            string[] parts = name.Split('.');
            if (parts.Length >= 3 &&
                IsExecutableExtension("." + parts[parts.Length - 1]
                    .ToLowerInvariant()) &&
                IsDocumentExtension("." + parts[parts.Length - 2]
                    .ToLowerInvariant()))
            {
                r.Score += 40;
                r.Findings.Add("Double extension disguise: " + name);
            }
            bool pe = r.DetectedType.StartsWith("PE executable",
                StringComparison.Ordinal);
            if (pe && !IsExecutableExtension(ext))
            {
                r.Score += 60;
                r.Findings.Add(
                    "Content is a Windows executable but the " +
                    "extension is '" + ext + "' (disguised file).");
            }
            if (!pe && (ext == ".exe" || ext == ".scr" ||
                ext == ".com"))
            {
                r.Score += 30;
                r.Findings.Add(
                    "Executable extension but content is " +
                    r.DetectedType + ".");
            }
            if (r.DetectedType.StartsWith("script",
                StringComparison.Ordinal) &&
                IsDocumentExtension(ext))
            {
                r.Score += 40;
                r.Findings.Add(
                    "Script content disguised as a document.");
            }
            if (ext == ".lnk")
            {
                r.Score += 20;
                r.Findings.Add(
                    "Shortcut (.lnk): check its target before " +
                    "opening; shortcuts are a common lure.");
            }
            if (ext == ".iso" || ext == ".img" || ext == ".vhd" ||
                ext == ".vhdx")
            {
                r.Score += 15;
                r.Findings.Add(
                    "Disk image: Mark-of-the-Web often does not " +
                    "propagate to files inside; scan contents too.");
            }
        }

        static bool IsDocumentExtension(string ext)
        {
            foreach (string e in new[] { ".pdf", ".doc", ".docx",
                ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".jpg",
                ".jpeg", ".png", ".gif", ".zip" })
                if (ext == e) return true;
            return false;
        }

        static void CheckZoneIdentifier(FileCheckResult r, string path)
        {
            try
            {
                string ads = path + ":Zone.Identifier";
                if (!File.Exists(ads)) return;
                string text = File.ReadAllText(ads);
                if (text.IndexOf("ZoneId=3", StringComparison.Ordinal)
                    >= 0)
                    r.Findings.Add(
                        "Mark-of-the-Web: downloaded from the " +
                        "internet (ZoneId=3).");
                else if (text.IndexOf("ZoneId=",
                    StringComparison.Ordinal) >= 0)
                    r.Findings.Add(
                        "Zone.Identifier present: " +
                        FirstLine(text.Replace("\r", " ")));
            }
            catch { }
        }

        static byte[] ReadHead(string path, int count)
        {
            try
            {
                using (FileStream stream = new FileStream(path,
                    FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite))
                {
                    byte[] buffer = new byte[count];
                    int read = stream.Read(buffer, 0, count);
                    if (read == count) return buffer;
                    byte[] head = new byte[read];
                    Array.Copy(buffer, head, read);
                    return head;
                }
            }
            catch { return new byte[0]; }
        }

        static string HashFile(string path, string algorithm)
        {
            try
            {
                using (FileStream stream = new FileStream(path,
                    FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite))
                using (HashAlgorithm hash =
                    HashAlgorithm.Create(algorithm))
                {
                    byte[] digest = hash.ComputeHash(stream);
                    StringBuilder sb = new StringBuilder(
                        digest.Length * 2);
                    foreach (byte b in digest)
                        sb.Append(b.ToString("x2",
                            CultureInfo.InvariantCulture));
                    return sb.ToString();
                }
            }
            catch { return string.Empty; }
        }
    }
}
