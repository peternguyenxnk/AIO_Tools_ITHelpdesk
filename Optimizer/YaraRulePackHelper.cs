using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Versioned YARA rule-pack update (Batch D, item 12). Data/file layer;
    /// YaraScannerPanel owns dialogs.
    ///
    /// A rule pack is a ZIP file or a folder containing:
    ///   manifest.json  { "name": "...", "version": "...",
    ///                    "files": [ { "path": "category/rule.yar",
    ///                                 "sha256": "&lt;64 hex&gt;" } ] }
    ///   *.yar / *.yara rule files (subfolders = categories), optional README.
    ///
    /// Safety design (verify BEFORE installing, never trust the pack):
    ///  - ZIP reading uses System.IO.Compression.ZipArchive over a FileStream
    ///    (Microsoft Learn: ZipArchive/ZipArchiveEntry.Open/Length/FullName;
    ///    assembly System.IO.Compression, already referenced in the csproj).
    ///    ZipFile/ExtractToFile would need the separate
    ///    System.IO.Compression.FileSystem assembly, so entries are copied
    ///    manually with size caps instead.
    ///  - Path traversal is rejected: absolute paths, drive letters, ".."
    ///    segments and entries escaping the staging folder. Only .yar/.yara
    ///    payloads plus manifest.json/README are accepted; executables or
    ///    scripts in a pack abort the whole import.
    ///  - Size caps: pack ZIP 50 MB, 500 entries, 10 MB per rule (same as
    ///    single-rule import), 100 MB total uncompressed.
    ///  - Every rule file's SHA-256 must match the manifest, the manifest
    ///    must list exactly the rule files present, and all rules must
    ///    compile (existing empty-probe validation) BEFORE anything in
    ///    rules\ is touched. Without yara64.exe the import is refused,
    ///    because unvalidated rules must not be installed.
    ///  - The previous rules\ content is backed up under
    ///    %APPDATA%\AIO_Tools_ITHelpdesk\rulepack-backups\ (local only,
    ///    never committed) and Rollback restores the newest backup after
    ///    backing up the current state first.
    ///  - Optional HTTPS download: the user pastes a URL and the expected
    ///    SHA-256 of the ZIP; the download is size-capped, hash-verified,
    ///    then goes through the exact same import path. No URL is built in
    ///    and nothing is ever downloaded automatically.
    /// </summary>
    internal sealed class RulePackResult {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string PackName { get; set; } = string.Empty;
        public string PackVersion { get; set; } = string.Empty;
        public int RuleCount { get; set; }
    }

    internal static class YaraRulePackHelper {
        const long MaxZipBytes = 50L * 1024 * 1024;
        const long MaxRuleBytes = 10L * 1024 * 1024;
        const long MaxTotalBytes = 100L * 1024 * 1024;
        const int MaxEntries = 500;

        static string StagingRoot
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "rulepack-staging"); }
        }

        internal static string BackupsRoot
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "rulepack-backups"); }
        }

        /// <summary>Installed pack identity from rules\manifest.json, or an honest "no manifest" text.</summary>
        internal static string CurrentPackDescription()
        {
            try
            {
                string manifestPath = Path.Combine(YaraScannerHelper.RulesDirectory, "manifest.json");
                if (!File.Exists(manifestPath))
                    return "Installed rules: no rule-pack manifest (rules were added manually or shipped with the app).";
                JObject manifest = JObject.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                string name = (string)manifest["name"];
                string version = (string)manifest["version"];
                if (string.IsNullOrWhiteSpace(name)) name = "(unnamed pack)";
                if (string.IsNullOrWhiteSpace(version)) version = "(no version)";
                return "Installed rule pack: " + name + "  version " + version;
            }
            catch
            {
                return "Installed rules: manifest.json exists but could not be read.";
            }
        }

        internal static RulePackResult ImportZip(string zipPath, string enginePath)
        {
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
                return Fail("Rule-pack ZIP not found.");
            if (new FileInfo(zipPath).Length > MaxZipBytes)
                return Fail("Rule-pack ZIP is larger than 50 MB and was not imported.");
            string staging = NewStagingFolder();
            try
            {
                string error = ExtractZip(zipPath, staging);
                if (error != null) return Fail(error);
                return VerifyAndInstall(staging, enginePath);
            }
            finally { TryDeleteFolder(staging); }
        }

        internal static RulePackResult ImportFolder(string folderPath, string enginePath)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
                return Fail("Rule-pack folder not found.");
            string staging = NewStagingFolder();
            try
            {
                string error = CopyFolder(folderPath, staging);
                if (error != null) return Fail(error);
                return VerifyAndInstall(staging, enginePath);
            }
            finally { TryDeleteFolder(staging); }
        }

        /// <summary>User-entered HTTPS URL + expected ZIP SHA-256; same verification as a local ZIP.</summary>
        internal static async Task<RulePackResult> DownloadAndImportAsync(
            string url, string expectedSha256, string enginePath)
        {
            Uri uri;
            if (!Uri.TryCreate((url ?? string.Empty).Trim(), UriKind.Absolute, out uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                return Fail("Enter a valid https:// URL for the rule-pack ZIP (plain http is refused).");
            string expected = (expectedSha256 ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsSha256Hex(expected))
                return Fail("Enter the expected SHA-256 of the ZIP (64 hex characters) from the pack publisher.");

            string tempZip = Path.Combine(Path.GetTempPath(),
                "aio_rulepack_" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(120);
                    using (HttpResponseMessage response = await client
                        .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode)
                            return Fail("Download failed: HTTP " + (int)response.StatusCode + ".");
                        using (Stream input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (FileStream output = new FileStream(tempZip, FileMode.CreateNew,
                                   FileAccess.Write, FileShare.None))
                        {
                            byte[] buffer = new byte[81920];
                            long total = 0;
                            int read;
                            while ((read = await input.ReadAsync(buffer, 0, buffer.Length)
                                       .ConfigureAwait(false)) > 0)
                            {
                                total += read;
                                if (total > MaxZipBytes)
                                    return Fail("Download exceeded the 50 MB cap and was discarded.");
                                output.Write(buffer, 0, read);
                            }
                        }
                    }
                }
                string actual = YaraScannerHelper.ComputeSha256(tempZip);
                if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                    return Fail("Downloaded ZIP SHA-256 does not match the expected hash, so it was " +
                                "discarded without importing.\nExpected: " + expected + "\nActual:   " + actual);
                return ImportZip(tempZip, enginePath);
            }
            catch (Exception ex)
            {
                return Fail("Rule-pack download failed (" + ex.GetType().Name + "): " + ex.Message);
            }
            finally { try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { } }
        }

        // ------------------------------------------------------------------ staging

        static string NewStagingFolder()
        {
            string staging = Path.Combine(StagingRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            return staging;
        }

        static string ExtractZip(string zipPath, string staging)
        {
            try
            {
                using (FileStream stream = new FileStream(zipPath, FileMode.Open,
                           FileAccess.Read, FileShare.Read))
                using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    if (archive.Entries.Count > MaxEntries)
                        return "Rule pack has more than " + MaxEntries + " entries and was rejected.";
                    long total = 0;
                    HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = NormalizeRelative(entry.FullName);
                        if (relative == null)
                            return "Rejected unsafe path in ZIP: " + entry.FullName;
                        if (relative.Length == 0) continue; // directory entry
                        if (!seen.Add(relative))
                            return "Rejected duplicate path in ZIP: " + relative;
                        string allowed = AllowedPayloadError(relative);
                        if (allowed != null) return allowed;
                        if (entry.Length > MaxRuleBytes && IsRuleFile(relative))
                            return "Rule file larger than 10 MB rejected: " + relative;
                        total += entry.Length;
                        if (total > MaxTotalBytes)
                            return "Rule pack uncompressed size exceeds 100 MB and was rejected.";
                        string destination = SafeCombine(staging, relative);
                        if (destination == null)
                            return "Rejected path escaping the staging folder: " + entry.FullName;
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        using (Stream input = entry.Open())
                        using (FileStream output = new FileStream(destination, FileMode.CreateNew,
                                   FileAccess.Write, FileShare.None))
                        {
                            CopyCapped(input, output, MaxTotalBytes);
                        }
                    }
                }
                return null;
            }
            catch (InvalidDataException)
            {
                return "That file is not a readable ZIP archive.";
            }
            catch (IOException ex)
            {
                return "Could not extract the rule pack (" + ex.Message + ").";
            }
            catch (Exception ex)
            {
                return "Could not extract the rule pack (" + ex.GetType().Name + ").";
            }
        }

        static string CopyFolder(string sourceRoot, string staging)
        {
            string root = Path.GetFullPath(sourceRoot);
            string[] files;
            try { files = Directory.GetFiles(root, "*", SearchOption.AllDirectories); }
            catch (Exception ex) { return "Could not read the rule-pack folder (" + ex.GetType().Name + ")."; }
            if (files.Length > MaxEntries)
                return "Rule-pack folder has more than " + MaxEntries + " files and was rejected.";
            long total = 0;
            foreach (string file in files)
            {
                FileInfo info = new FileInfo(file);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                    return "Rejected link/reparse-point in rule-pack folder: " + file;
                string relative = NormalizeRelative(file.Substring(root.Length));
                if (relative == null || relative.Length == 0)
                    return "Rejected unsafe path in folder: " + file;
                string allowed = AllowedPayloadError(relative);
                if (allowed != null) return allowed;
                if (info.Length > MaxRuleBytes && IsRuleFile(relative))
                    return "Rule file larger than 10 MB rejected: " + relative;
                total += info.Length;
                if (total > MaxTotalBytes)
                    return "Rule pack total size exceeds 100 MB and was rejected.";
                string destination = SafeCombine(staging, relative);
                if (destination == null) return "Rejected path escaping the staging folder: " + file;
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, false);
            }
            return null;
        }

        static void CopyCapped(Stream input, Stream output, long cap)
        {
            byte[] buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > cap) throw new IOException("Entry exceeds the size cap.");
                output.Write(buffer, 0, read);
            }
        }

        /// <summary>Normalizes to a forward-slash relative path, or null when unsafe.</summary>
        static string NormalizeRelative(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string p = path.Trim().Replace('\\', '/').TrimStart('/');
            if (p.Length == 0) return string.Empty;
            if (p.IndexOf(':') >= 0) return null; // drive letter / ADS
            List<string> parts = new List<string>();
            foreach (string part in p.Split('/'))
            {
                if (part.Length == 0 || part == ".") continue;
                if (part == "..") return null;
                parts.Add(part);
            }
            return string.Join("/", parts.ToArray());
        }

        static string SafeCombine(string root, string relativeForwardSlash)
        {
            string fullRoot = Path.GetFullPath(root);
            string combined = Path.GetFullPath(Path.Combine(fullRoot,
                relativeForwardSlash.Replace('/', Path.DirectorySeparatorChar)));
            string prefix = fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
            return combined.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? combined : null;
        }

        static bool IsRuleFile(string relative)
        {
            return relative.EndsWith(".yar", StringComparison.OrdinalIgnoreCase) ||
                   relative.EndsWith(".yara", StringComparison.OrdinalIgnoreCase);
        }

        static string AllowedPayloadError(string relative)
        {
            string name = Path.GetFileName(relative);
            if (IsRuleFile(relative)) return null;
            if (string.Equals(name, "manifest.json", StringComparison.OrdinalIgnoreCase)) return null;
            if (name.StartsWith("README", StringComparison.OrdinalIgnoreCase) &&
                (name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
                 name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(name, "README", StringComparison.OrdinalIgnoreCase)))
                return null;
            return "Rejected non-rule payload in rule pack: " + relative +
                   " (only .yar/.yara, manifest.json and README are allowed).";
        }

        // ------------------------------------------------------------------ verify + install

        sealed class PackFile {
            public string RelativePath;
            public string Sha256;
        }

        static RulePackResult VerifyAndInstall(string staging, string enginePath)
        {
            // Allow one wrapping top folder (common when zipping a folder):
            // if manifest.json is only inside a single subfolder, use it as root.
            string packRoot = staging;
            if (!File.Exists(Path.Combine(packRoot, "manifest.json")))
            {
                string[] subdirs = Directory.GetDirectories(staging);
                if (subdirs.Length == 1 &&
                    File.Exists(Path.Combine(subdirs[0], "manifest.json")))
                    packRoot = subdirs[0];
            }
            string manifestPath = Path.Combine(packRoot, "manifest.json");
            if (!File.Exists(manifestPath))
                return Fail("Rule pack has no manifest.json at its root, so its name, version and " +
                            "file hashes cannot be verified. Nothing was installed.");

            string packName, packVersion;
            List<PackFile> manifestFiles;
            string parseError = ParseManifest(manifestPath, out packName, out packVersion, out manifestFiles);
            if (parseError != null) return Fail(parseError);
            if (manifestFiles.Count == 0)
                return Fail("manifest.json lists no rule files. Nothing was installed.");

            // Manifest must list exactly the rule files present.
            Dictionary<string, string> expected = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (PackFile file in manifestFiles)
            {
                string normalized = NormalizeRelative(file.RelativePath);
                if (normalized == null || normalized.Length == 0 || !IsRuleFile(normalized))
                    return Fail("manifest.json lists an invalid rule path: " + file.RelativePath);
                if (!IsSha256Hex(file.Sha256))
                    return Fail("manifest.json has an invalid SHA-256 for: " + normalized);
                if (expected.ContainsKey(normalized))
                    return Fail("manifest.json lists a file twice: " + normalized);
                expected[normalized] = file.Sha256.Trim().ToLowerInvariant();
            }
            List<string> presentRules = new List<string>();
            foreach (string file in Directory.GetFiles(packRoot, "*", SearchOption.AllDirectories))
            {
                string relative = NormalizeRelative(
                    file.Substring(Path.GetFullPath(packRoot).Length));
                if (relative != null && IsRuleFile(relative)) presentRules.Add(relative);
            }
            foreach (string relative in presentRules)
            {
                if (!expected.ContainsKey(relative))
                    return Fail("Rule file is present but not listed (with a hash) in manifest.json: " +
                                relative + ". Nothing was installed.");
            }
            List<string> stagedRulePaths = new List<string>();
            foreach (KeyValuePair<string, string> pair in expected)
            {
                string full = SafeCombine(packRoot, pair.Key);
                if (full == null || !File.Exists(full))
                    return Fail("manifest.json lists a missing rule file: " + pair.Key);
                string actual = YaraScannerHelper.ComputeSha256(full);
                if (!string.Equals(actual, pair.Value, StringComparison.OrdinalIgnoreCase))
                    return Fail("SHA-256 mismatch for " + pair.Key +
                                " - the pack is corrupt or tampered with. Nothing was installed." +
                                "\nManifest: " + pair.Value + "\nActual:   " + actual);
                stagedRulePaths.Add(full);
            }

            // Rules must compile before rules\ is touched.
            if (string.IsNullOrEmpty(enginePath) || !File.Exists(enginePath))
                return Fail("yara64.exe was not found, so the pack's rules cannot be validated. " +
                            "Unvalidated rules are not installed; place the engine in tools\\ first.");
            string diagnostics;
            if (!YaraScannerHelper.ValidateRules(enginePath, stagedRulePaths, out diagnostics))
                return Fail("Rule-pack validation FAILED (rules do not compile). Nothing was installed." +
                            "\nCompiler output: " + diagnostics);

            string backupError = BackupCurrentRules("before installing " + packName + " " + packVersion);
            if (backupError != null) return Fail(backupError);

            string installError = ReplaceRulesWith(packRoot);
            if (installError != null)
            {
                string rollbackError = RestoreNewestBackup(false);
                return Fail(installError + (rollbackError == null
                    ? " The previous rules were restored from backup."
                    : " Automatic rollback also failed: " + rollbackError));
            }
            return new RulePackResult
            {
                Success = true,
                PackName = packName,
                PackVersion = packVersion,
                RuleCount = expected.Count,
                Message = "Rule pack installed: " + packName + " version " + packVersion +
                          " (" + expected.Count + " rule file(s), all SHA-256 verified and compiled). " +
                          "The previous rules were backed up locally; use Rollback to undo."
            };
        }

        static string ParseManifest(string manifestPath, out string name, out string version,
                                    out List<PackFile> files)
        {
            name = string.Empty; version = string.Empty; files = new List<PackFile>();
            try
            {
                JObject manifest = JObject.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                name = ((string)manifest["name"] ?? string.Empty).Trim();
                version = ((string)manifest["version"] ?? string.Empty).Trim();
                if (name.Length == 0 || version.Length == 0)
                    return "manifest.json must contain a non-empty \"name\" and \"version\".";
                JToken filesToken = manifest["files"];
                JArray array = filesToken as JArray;
                if (array != null)
                {
                    foreach (JToken item in array)
                    {
                        JObject obj = item as JObject;
                        if (obj == null) return "manifest.json \"files\" entries must be objects with path + sha256.";
                        files.Add(new PackFile
                        {
                            RelativePath = (string)obj["path"] ?? string.Empty,
                            Sha256 = (string)obj["sha256"] ?? string.Empty
                        });
                    }
                    return null;
                }
                JObject map = filesToken as JObject;
                if (map != null)
                {
                    foreach (JProperty property in map.Properties())
                        files.Add(new PackFile
                        {
                            RelativePath = property.Name,
                            Sha256 = (string)property.Value ?? string.Empty
                        });
                    return null;
                }
                return "manifest.json must contain a \"files\" list with path + sha256 per rule file.";
            }
            catch (JsonException ex)
            {
                return "manifest.json is not valid JSON: " + ex.Message;
            }
            catch (IOException ex)
            {
                return "manifest.json could not be read: " + ex.Message;
            }
            catch (Exception ex)
            {
                return "manifest.json could not be understood (" + ex.GetType().Name + ").";
            }
        }

        static bool IsSha256Hex(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim().Length != 64) return false;
            foreach (char c in value.Trim())
            {
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ backup / rollback

        static string BackupCurrentRules(string reason)
        {
            try
            {
                string rulesDir = YaraScannerHelper.RulesDirectory;
                Directory.CreateDirectory(BackupsRoot);
                string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) +
                               "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                string backupDir = Path.Combine(BackupsRoot, stamp);
                Directory.CreateDirectory(backupDir);
                if (Directory.Exists(rulesDir))
                    CopyTree(rulesDir, backupDir);
                JObject info = new JObject
                {
                    ["backedUpUtc"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    ["reason"] = reason ?? string.Empty,
                    ["previousPack"] = CurrentPackDescription()
                };
                File.WriteAllText(Path.Combine(backupDir, "backup-info.json"),
                    info.ToString(Formatting.Indented), new UTF8Encoding(false));
                return null;
            }
            catch (Exception ex)
            {
                return "Could not back up the current rules (" + ex.GetType().Name +
                       "), so the pack was not installed.";
            }
        }

        internal static RulePackResult Rollback(string enginePath)
        {
            string newest = NewestBackupFolder();
            if (newest == null)
                return Fail("No rule-pack backup exists yet. A backup is created automatically " +
                            "before each pack install.");
            // Validate the backup's rules compile before swapping (when an
            // engine is available); a broken backup must not replace good rules.
            List<string> backupRules = new List<string>();
            foreach (string file in Directory.GetFiles(newest, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (string.Equals(name, "backup-info.json", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsRuleFile(name)) backupRules.Add(file);
            }
            if (backupRules.Count > 0 && !string.IsNullOrEmpty(enginePath) && File.Exists(enginePath))
            {
                string diagnostics;
                if (!YaraScannerHelper.ValidateRules(enginePath, backupRules, out diagnostics))
                    return Fail("The newest backup's rules do not compile, so rollback was refused.\n" +
                                "Compiler output: " + diagnostics);
            }
            string backupError = BackupCurrentRules("before rollback");
            if (backupError != null) return Fail(backupError);
            string error = RestoreNewestBackup(true);
            if (error != null) return Fail(error);
            return new RulePackResult
            {
                Success = true,
                RuleCount = backupRules.Count,
                Message = "Rolled back to the previous rules (" + backupRules.Count +
                          " rule file(s)). " + CurrentPackDescription() +
                          " The rules you replaced were also backed up first."
            };
        }

        // Restores the newest backup that is not the one just created for a
        // failed install. skipNewest=true is used by explicit Rollback after
        // backing up current state, so it restores the backup before that.
        static string RestoreNewestBackup(bool skipNewest)
        {
            List<string> backups = BackupFoldersNewestFirst();
            int index = skipNewest ? 1 : 0;
            if (backups.Count <= index) return "No backup folder is available to restore.";
            try
            {
                string rulesDir = YaraScannerHelper.RulesDirectory;
                ClearFolder(rulesDir);
                CopyTree(backups[index], rulesDir, "backup-info.json");
                return null;
            }
            catch (Exception ex)
            {
                return "Restoring the backup failed (" + ex.GetType().Name + "): " + ex.Message;
            }
        }

        static string NewestBackupFolder()
        {
            List<string> backups = BackupFoldersNewestFirst();
            return backups.Count > 0 ? backups[0] : null;
        }

        static List<string> BackupFoldersNewestFirst()
        {
            List<string> folders = new List<string>();
            if (!Directory.Exists(BackupsRoot)) return folders;
            folders.AddRange(Directory.GetDirectories(BackupsRoot));
            folders.Sort((a, b) => string.Compare(
                Path.GetFileName(b), Path.GetFileName(a), StringComparison.OrdinalIgnoreCase));
            return folders;
        }

        static string ReplaceRulesWith(string packRoot)
        {
            try
            {
                string rulesDir = YaraScannerHelper.RulesDirectory;
                ClearFolder(rulesDir);
                CopyTree(packRoot, rulesDir, null);
                return null;
            }
            catch (Exception ex)
            {
                return "Installing the rule pack failed (" + ex.GetType().Name + "): " + ex.Message + ".";
            }
        }

        static void ClearFolder(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                File.Delete(file);
            string[] subdirs = Directory.GetDirectories(folder, "*", SearchOption.AllDirectories);
            Array.Sort(subdirs, (a, b) => b.Length.CompareTo(a.Length));
            foreach (string dir in subdirs)
            {
                try { Directory.Delete(dir, false); } catch { }
            }
        }

        static void CopyTree(string sourceRoot, string destinationRoot)
        {
            CopyTree(sourceRoot, destinationRoot, null);
        }

        static void CopyTree(string sourceRoot, string destinationRoot, string skipFileName)
        {
            string root = Path.GetFullPath(sourceRoot);
            Directory.CreateDirectory(destinationRoot);
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                if (skipFileName != null &&
                    string.Equals(Path.GetFileName(file), skipFileName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetDirectoryName(file), root, StringComparison.OrdinalIgnoreCase))
                    continue;
                string relative = file.Substring(root.Length).TrimStart('\\', '/');
                string destination = Path.Combine(destinationRoot, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, false);
            }
        }

        static void TryDeleteFolder(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
        }

        static RulePackResult Fail(string message)
        {
            return new RulePackResult { Success = false, Message = message };
        }
    }
}
