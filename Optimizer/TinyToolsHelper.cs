using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>Read-only Windows activation summary. Only the last five
    /// characters of the installed key are ever held (that is all
    /// Windows exposes); there is no full key, no key change and no
    /// activation bypass anywhere in this type.</summary>
    internal sealed class WindowsActivationInfo {
        public string Edition = string.Empty;      // e.g. Windows 11 Pro
        public string ProductName = string.Empty;  // WMI Name, as reported
        public string Channel = string.Empty;      // Retail / OEM / Volume...
        public int StatusCode = -1;                // LicenseStatus 0-6
        public string PartialKey = string.Empty;   // last 5 chars only
        public long GraceMinutes = -1;             // GracePeriodRemaining
        public string EvaluationEnd = string.Empty;
        public string Error = string.Empty;

        public string MaskedKey
        {
            get { return TinyToolsHelper.MaskPartialKey(PartialKey); }
        }
    }

    /// <summary>
    /// Small read-only helpers (supplementary batch A):
    ///  - Windows activation status via the documented
    ///    SoftwareLicensingProduct WMI class (ApplicationID of Windows)
    ///    plus the CurrentVersion registry edition. Legitimate status
    ///    reporting only: no crack, no KMS redirection, no key install.
    ///  - ISO mount/eject through the official Storage cmdlets
    ///    (Mount-DiskImage / Dismount-DiskImage / Get-DiskImage) run in
    ///    a controlled powershell.exe child with a quoted path, and
    ///    disc burning handed to the built-in Windows isoburn.exe.
    ///    The ISO file itself is never created, edited or overwritten.
    ///  - Hex viewing primitives: paged reads (the file is opened with
    ///    read/write/delete sharing so viewing never locks it), page
    ///    formatting, offset parsing and streaming pattern search.
    ///    Strictly read-only; there is no edit/save path.
    /// Pure functions (channel parsing, masking, hex formatting,
    /// offset/pattern parsing) are covered by Optimizer.CoreTests.
    /// </summary>
    internal static class TinyToolsHelper {
        // Windows ApplicationID in SoftwareLicensingProduct (Microsoft
        // Learn, SoftwareLicensingProduct class reference).
        internal const string WindowsApplicationId =
            "55c92734-d682-4d71-983e-d6ec3f16059f";

        // -------------------------------------------------- activation

        internal static string MaskPartialKey(string partial)
        {
            if (string.IsNullOrWhiteSpace(partial)) return string.Empty;
            string last = partial.Trim();
            if (last.Length > 5) last = last.Substring(last.Length - 5);
            return "XXXXX-XXXXX-XXXXX-XXXXX-" + last.ToUpperInvariant();
        }

        /// <summary>License channel from the WMI Description text, e.g.
        /// "Windows(R) Operating System, RETAIL channel" or
        /// "..., VOLUME_KMSCLIENT channel". Channel names are proper
        /// nouns and are shown untranslated; the About tab explains
        /// what each channel means.</summary>
        internal static string ParseChannel(string description)
        {
            if (string.IsNullOrEmpty(description)) return "Unknown";
            string d = description.ToUpperInvariant();
            if (d.Contains("VOLUME_KMSCLIENT")) return "Volume (KMS client)";
            if (d.Contains("VOLUME_MAK")) return "Volume (MAK)";
            if (d.Contains("VOLUME")) return "Volume";
            if (d.Contains("OEM")) return "OEM";
            if (d.Contains("RETAIL")) return "Retail";
            if (d.Contains("EVAL")) return "Evaluation";
            return "Unknown";
        }

        internal static WindowsActivationInfo CollectWindowsActivation()
        {
            var info = new WindowsActivationInfo();
            info.Edition = ReadEdition();
            try
            {
                string query =
                    "SELECT Name, Description, LicenseStatus, PartialProductKey, " +
                    "GracePeriodRemaining, EvaluationEndDate " +
                    "FROM SoftwareLicensingProduct WHERE ApplicationID='" +
                    WindowsApplicationId + "'";
                WindowsActivationInfo best = null;
                using (var searcher = new ManagementObjectSearcher(query))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            var candidate = new WindowsActivationInfo
                            {
                                Edition = info.Edition,
                                ProductName = WmiString(row, "Name"),
                                Channel = ParseChannel(WmiString(row, "Description")),
                                StatusCode = SafeInt(row["LicenseStatus"], -1),
                                PartialKey = WmiString(row, "PartialProductKey"),
                                GraceMinutes = SafeLong(row["GracePeriodRemaining"], -1),
                                EvaluationEnd = WmiDate(row, "EvaluationEndDate")
                            };
                            // Prefer the licensed row with a key; then any
                            // row with a key; then the first row at all.
                            if (best == null ||
                                (candidate.PartialKey.Length > 0 &&
                                 best.PartialKey.Length == 0) ||
                                (candidate.StatusCode == 1 &&
                                 best.StatusCode != 1 &&
                                 candidate.PartialKey.Length > 0))
                                best = candidate;
                        }
                    }
                }
                if (best != null) return best;
                info.Error = "No Windows licensing row was returned.";
                return info;
            }
            catch (Exception ex)
            {
                // Honest N/A: the caller shows the reason and points to
                // Settings > System > Activation as the authority.
                info.Error = ex.GetType().Name;
                return info;
            }
        }

        static string ReadEdition()
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(
                    RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key == null) return string.Empty;
                    string product = RegString(key, "ProductName");
                    string display = RegString(key, "DisplayVersion");
                    // ProductName still says "Windows 10 ..." on many
                    // Windows 11 builds; the build number decides.
                    int build;
                    if (int.TryParse(RegString(key, "CurrentBuildNumber"),
                            NumberStyles.Integer, CultureInfo.InvariantCulture,
                            out build) && build >= 22000 &&
                        product.StartsWith("Windows 10", StringComparison.Ordinal))
                        product = "Windows 11" + product.Substring("Windows 10".Length);
                    if (product.Length > 0 && display.Length > 0)
                        product += " " + display;
                    return product;
                }
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        // -------------------------------------------------- ISO images

        internal static bool IsIsoPath(string path)
        {
            return !string.IsNullOrWhiteSpace(path) &&
                string.Equals(Path.GetExtension(path.Trim()), ".iso",
                    StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Mounts the ISO read-only as a virtual drive and
        /// returns its drive letter ("E"), or null with <paramref
        /// name="error"/> set. Mounting an already-mounted ISO just
        /// returns the existing letter (no orphan drives).</summary>
        internal static string MountIso(string path, out string error)
        {
            error = ValidateIso(path);
            if (error != null) return null;
            string quoted = QuotePowerShell(path.Trim());
            string script =
                "$ErrorActionPreference='Stop';" +
                "$img=Get-DiskImage -ImagePath " + quoted + ";" +
                "if(-not $img.Attached){" +
                "$img=Mount-DiskImage -ImagePath " + quoted + " -PassThru};" +
                "$vol=$img | Get-Volume;" +
                "if($vol -and $vol.DriveLetter){$vol.DriveLetter}";
            string output = RunPowerShell(script, out error);
            if (output == null) return null;
            string letter = output.Trim();
            if (letter.Length == 1 && char.IsLetter(letter[0]))
                return letter.ToUpperInvariant();
            // Mounted but Windows assigned no letter (rare): report
            // honestly instead of inventing one.
            error = "Mounted, but Windows assigned no drive letter.";
            return null;
        }

        internal static string EjectIso(string path)
        {
            string error = ValidateIso(path);
            if (error != null) return error;
            string script =
                "$ErrorActionPreference='Stop';" +
                "Dismount-DiskImage -ImagePath " +
                QuotePowerShell(path.Trim()) + " | Out-Null;'OK'";
            string output = RunPowerShell(script, out error);
            return output == null ? error : null;
        }

        /// <summary>Opens the built-in Windows disc image burner for
        /// this ISO. Returns null on success, else a plain reason.
        /// Burning itself (and its confirmations) stays in Windows.</summary>
        internal static string BurnIsoWithWindows(string path)
        {
            string error = ValidateIso(path);
            if (error != null) return error;
            string burner = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "isoburn.exe");
            if (!File.Exists(burner))
                return "Windows disc image burner (isoburn.exe) was not found.";
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = burner,
                    Arguments = "\"" + path.Trim() + "\"",
                    UseShellExecute = true
                });
                return null;
            }
            catch (Exception ex)
            {
                return ex.GetType().Name + ": " + ex.Message;
            }
        }

        static string ValidateIso(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return "Choose an ISO file first.";
            if (!IsIsoPath(path))
                return "Only .iso files can be mounted here.";
            if (!File.Exists(path.Trim()))
                return "The ISO file does not exist (moved or deleted?).";
            return null;
        }

        internal static string QuotePowerShell(string value)
        {
            // Single-quoted PowerShell literal: only '' needs escaping,
            // so a hostile file name cannot break out of the string.
            return "'" + (value ?? string.Empty).Replace("'", "''") + "'";
        }

        static string RunPowerShell(string script, out string error)
        {
            error = null;
            string exe = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                @"WindowsPowerShell\v1.0\powershell.exe");
            if (!File.Exists(exe)) exe = "powershell.exe";
            try
            {
                var start = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" +
                        script.Replace("\"", "\\\"") + "\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process process = Process.Start(start))
                {
                    string stdout = process.StandardOutput.ReadToEnd();
                    string stderr = process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(60000))
                    {
                        try { process.Kill(); } catch (Exception) { }
                        error = "Windows storage command timed out.";
                        return null;
                    }
                    if (process.ExitCode != 0)
                    {
                        string detail = (stderr ?? string.Empty).Trim();
                        if (detail.Length > 300)
                            detail = detail.Substring(0, 300) + "...";
                        error = detail.Length > 0 ? detail
                            : "Windows storage command failed (exit " +
                              process.ExitCode + ").";
                        return null;
                    }
                    return stdout ?? string.Empty;
                }
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return null;
            }
        }

        // -------------------------------------------------- hex viewer

        internal const int HexPageSize = 4096; // 256 lines of 16 bytes

        /// <summary>Reads one page without locking the file: sharing
        /// allows other programs to keep writing/deleting it while we
        /// look. Returns fewer bytes at end of file, empty past it.</summary>
        internal static byte[] ReadHexPage(string path, long offset, int count)
        {
            using (var stream = new FileStream(path, FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete))
            {
                if (offset < 0) offset = 0;
                if (offset >= stream.Length) return new byte[0];
                stream.Seek(offset, SeekOrigin.Begin);
                int want = (int)Math.Min(count, stream.Length - offset);
                byte[] buffer = new byte[want];
                int read = 0;
                while (read < want)
                {
                    int n = stream.Read(buffer, read, want - read);
                    if (n <= 0) break;
                    read += n;
                }
                if (read < want) Array.Resize(ref buffer, read);
                return buffer;
            }
        }

        /// <summary>Classic 16-bytes-per-line dump: offset, hex bytes
        /// (grouped 8+8), printable ASCII or '.'. Pure and tested.</summary>
        internal static string FormatHexPage(byte[] data, long baseOffset)
        {
            if (data == null || data.Length == 0) return string.Empty;
            var sb = new StringBuilder(data.Length * 5);
            for (int line = 0; line < data.Length; line += 16)
            {
                int count = Math.Min(16, data.Length - line);
                sb.Append((baseOffset + line).ToString("X8",
                    CultureInfo.InvariantCulture));
                sb.Append("  ");
                for (int i = 0; i < 16; i++)
                {
                    if (i == 8) sb.Append(' ');
                    if (i < count)
                        sb.Append(data[line + i].ToString("X2",
                            CultureInfo.InvariantCulture)).Append(' ');
                    else
                        sb.Append("   ");
                }
                sb.Append(" |");
                for (int i = 0; i < count; i++)
                {
                    byte b = data[line + i];
                    sb.Append(b >= 32 && b < 127 ? (char)b : '.');
                }
                sb.Append('|');
                if (line + 16 < data.Length) sb.Append("\r\n");
            }
            return sb.ToString();
        }

        /// <summary>Offset input: decimal, 0x-prefixed hex, or a plain
        /// hex value ending in h. Clamped into [0, fileLength].</summary>
        internal static bool TryParseOffset(string text, long fileLength,
            out long offset)
        {
            offset = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string t = text.Trim().Replace(",", string.Empty)
                .Replace("_", string.Empty).Replace(" ", string.Empty);
            long value;
            bool ok;
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                ok = long.TryParse(t.Substring(2), NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out value);
            else if (t.EndsWith("h", StringComparison.OrdinalIgnoreCase) &&
                     t.Length > 1)
                ok = long.TryParse(t.Substring(0, t.Length - 1),
                    NumberStyles.HexNumber, CultureInfo.InvariantCulture,
                    out value);
            else
                ok = long.TryParse(t, NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out value);
            if (!ok || value < 0) return false;
            offset = Math.Min(value, Math.Max(0, fileLength));
            return true;
        }

        /// <summary>"4D 5A 90" / "4D5A90" -> bytes. Null when invalid
        /// or empty; an odd nibble count is rejected, never guessed.</summary>
        internal static byte[] ParseHexPattern(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text.Replace(" ", string.Empty)
                .Replace("-", string.Empty).Replace(",", string.Empty);
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                t = t.Substring(2);
            if (t.Length == 0 || t.Length % 2 != 0 || t.Length > 512)
                return null;
            byte[] bytes = new byte[t.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                int hi = HexValue(t[i * 2]);
                int lo = HexValue(t[i * 2 + 1]);
                if (hi < 0 || lo < 0) return null;
                bytes[i] = (byte)((hi << 4) | lo);
            }
            return bytes;
        }

        static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        internal static int FindPattern(byte[] haystack, byte[] needle,
            int start)
        {
            if (haystack == null || needle == null || needle.Length == 0 ||
                needle.Length > haystack.Length)
                return -1;
            int last = haystack.Length - needle.Length;
            for (int i = Math.Max(0, start); i <= last; i++)
            {
                bool match = true;
                for (int j = 0; j < needle.Length; j++)
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                if (match) return i;
            }
            return -1;
        }

        /// <summary>Streaming search from <paramref name="startOffset"/>
        /// to end of file in 1 MiB chunks (overlap keeps matches that
        /// straddle a chunk boundary). -1 when not found. The whole
        /// file is never loaded into memory, however large it is.</summary>
        internal static long SearchFile(string path, byte[] needle,
            long startOffset, CancellationToken token)
        {
            if (needle == null || needle.Length == 0) return -1;
            const int chunkSize = 1024 * 1024;
            using (var stream = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long position = Math.Max(0, startOffset);
                if (position >= stream.Length) return -1;
                stream.Seek(position, SeekOrigin.Begin);
                byte[] carry = new byte[0];
                byte[] chunk = new byte[chunkSize];
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    int read = stream.Read(chunk, 0, chunk.Length);
                    if (read <= 0) return -1;
                    byte[] window = new byte[carry.Length + read];
                    Array.Copy(carry, 0, window, 0, carry.Length);
                    Array.Copy(chunk, 0, window, carry.Length, read);
                    int found = FindPattern(window, needle, 0);
                    if (found >= 0)
                        return position - carry.Length + found;
                    int keep = Math.Min(needle.Length - 1, window.Length);
                    carry = new byte[keep];
                    Array.Copy(window, window.Length - keep, carry, 0, keep);
                    position += read;
                    if (read < chunk.Length) return -1;
                }
            }
        }

        // -------------------------------------------------- shared bits

        static string RegString(RegistryKey key, string name)
        {
            try
            {
                object value = key.GetValue(name);
                return value == null ? string.Empty
                    : Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        static string WmiString(ManagementBaseObject row, string property)
        {
            try
            {
                object value = row[property];
                return value == null ? string.Empty
                    : Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        static string WmiDate(ManagementBaseObject row, string property)
        {
            string raw = WmiString(row, property);
            if (raw.Length == 0) return string.Empty;
            try
            {
                DateTime when = ManagementDateTimeConverter.ToDateTime(raw);
                // 1601-01-01 is the WMI "no date" sentinel.
                if (when.Year <= 1601) return string.Empty;
                return when.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        static int SafeInt(object value, int fallback)
        {
            try
            {
                return value == null ? fallback
                    : Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        static long SafeLong(object value, long fallback)
        {
            try
            {
                return value == null ? fallback
                    : Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
