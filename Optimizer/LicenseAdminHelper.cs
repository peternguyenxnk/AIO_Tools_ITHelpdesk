using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Documented Microsoft licensing administration (slmgr.vbs/ospp.vbs)
    /// as a visible command catalog (owner, 2026-12-19).
    ///
    /// Why the previous admin buttons "seemed not to work": they ran
    /// cscript hidden (CreateNoWindow, redirected output) and dumped
    /// the result into a small detail box, while the four inputs had
    /// no visible labels (placeholder text lived only in the hover
    /// tooltip / AccessibleName, and the key box was masked), so the
    /// owner could not see what to type, what ran, or what it printed.
    ///
    /// Now every command is a row showing its exact command line.
    /// Left-click copies that exact command to the clipboard AND runs
    /// it in a visible elevated PowerShell window (-NoExit) so the
    /// output stays on screen. The script is passed with
    /// -EncodedCommand (Base64 of UTF-16LE), never as an interpolated
    /// shell string, and every substituted value (product key, KMS
    /// host/port, Office last-5) is regex-validated first, so no
    /// input can break out into another command. Destructive/input
    /// commands confirm first (default No) before anything is copied
    /// or run. KMS hosts are only what the owner types (their
    /// organization server); no public KMS endpoint is suggested,
    /// bundled, or defaulted. Command lines containing keys are
    /// never logged; the log records only the option name.
    ///
    /// Full-key honesty: the OA3 firmware key is the only full key
    /// Windows documents/exposes to the owner/admin
    /// (SoftwareLicensingService.OA3xOriginalProductKey). Installed
    /// Windows/Office keys are exposed as partial last-5 only
    /// (SoftwareLicensingProduct.PartialProductKey / ospp.vbs
    /// /dstatus). A digital license linked to a Microsoft account
    /// may have no full key at all. DigitalProductId is never
    /// decoded. Owners who know a full key can keep it in the
    /// optional DPAPI (CurrentUser) vault below; vault keys are
    /// never logged, exported, or included in any report.
    /// </summary>
    internal static class LicenseAdminHelper {
        internal sealed class Result {
            public bool Success;
            public string Output = string.Empty;
        }

        internal enum InputKind { None, ProductKey, KmsHostPort, KmsHost, OfficeLast5 }

        internal sealed class CommandDef {
            public string Id = string.Empty;          // e.g. "win-dli"
            public string Group = string.Empty;       // "Windows" | "Office"
            public string Option = string.Empty;      // "dli", "dstatus", ...
            public string NameEn = string.Empty;
            public string NameVn = string.Empty;
            public string DescEn = string.Empty;
            public string DescVn = string.Empty;
            // LOW = read-only, REVIEW = changes state / network,
            // HIGH-ATTENTION = destructive. Rendered as a risk badge
            // by PanelUi's chip painter.
            public string Risk = "LOW";
            public InputKind Input = InputKind.None;
            public bool Destructive;
        }

        static readonly Regex FullKeyRegex = new Regex(
            @"\b[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}\b|\b[A-Za-z0-9]{25}\b",
            RegexOptions.Compiled);
        static readonly Regex KeyInputRegex = new Regex(
            @"^[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}$", RegexOptions.Compiled);
        static readonly Regex HostRegex = new Regex(
            @"^[A-Za-z0-9._-]{1,253}$", RegexOptions.Compiled);
        static readonly Regex Last5Regex = new Regex(
            @"^[A-Za-z0-9]{5}$", RegexOptions.Compiled);

        internal static bool IsValidKey(string key)
        {
            return !string.IsNullOrWhiteSpace(key) && KeyInputRegex.IsMatch(key.Trim());
        }

        internal static bool IsValidLast5(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && Last5Regex.IsMatch(value.Trim());
        }

        internal static bool IsValidHost(string host)
        {
            return !string.IsNullOrWhiteSpace(host) && HostRegex.IsMatch(host.Trim());
        }

        internal static bool IsValidPort(string text, out int port)
        {
            port = 1688;
            if (string.IsNullOrWhiteSpace(text)) return true; // default KMS port
            return int.TryParse(text.Trim(), out port) && port >= 1 && port <= 65535;
        }

        internal static string Redact(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return FullKeyRegex.Replace(text, match =>
            {
                string compact = match.Value.Replace("-", string.Empty);
                return "XXXXX-XXXXX-XXXXX-XXXXX-" +
                    compact.Substring(compact.Length - 5).ToUpperInvariant();
            });
        }

        // ------------------------------------------------------ paths

        internal static string CscriptPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "cscript.exe");
            }
        }

        internal static string SlmgrPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "slmgr.vbs");
            }
        }

        internal static string PowerShellPath
        {
            get
            {
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    @"WindowsPowerShell\v1.0\powershell.exe");
                return File.Exists(path) ? path : "powershell.exe";
            }
        }

        /// <summary>Documented ospp.vbs locations checked, in order.
        /// Office 2016/2019/LTSC/2021 volume installs put ospp.vbs in
        /// the Office16 folder (Click-to-Run under root\Office16, MSI
        /// under Office16); Office 2013 uses Office15, 2010 Office14.
        /// Both Program Files roots are checked so 32-bit Office on
        /// 64-bit Windows is found. Microsoft 365/subscription Office
        /// may have no ospp.vbs at all - callers must say so honestly
        /// instead of inventing a path.</summary>
        internal static string[] OsppCandidatePaths()
        {
            string[] roots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            };
            string[] relative =
            {
                @"Microsoft Office\root\Office16\ospp.vbs",
                @"Microsoft Office\Office16\ospp.vbs",
                @"Microsoft Office\root\Office15\ospp.vbs",
                @"Microsoft Office\Office15\ospp.vbs",
                @"Microsoft Office\Office14\ospp.vbs"
            };
            List<string> paths = new List<string>();
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                foreach (string rel in relative)
                {
                    string path = Path.Combine(root, rel);
                    if (!paths.Contains(path)) paths.Add(path);
                }
            }
            return paths.ToArray();
        }

        internal static string FindOspp()
        {
            foreach (string path in OsppCandidatePaths())
                if (File.Exists(path)) return path;
            return string.Empty;
        }

        internal static string OsppNotFoundText()
        {
            return "ospp.vbs not found. Checked: " +
                string.Join("; ", OsppCandidatePaths()) +
                ". Volume-license Office (LTSC/2016/2019/2021) was not " +
                "detected; Microsoft 365/subscription Office does not use " +
                "ospp.vbs - check File > Account in an Office app. / " +
                "Không tìm thấy ospp.vbs; Office Microsoft 365/thuê bao " +
                "không dùng ospp.vbs - kiểm tra File > Account trong Office.";
        }

        // ------------------------------------------------------ catalog

        internal static List<CommandDef> Catalog()
        {
            return new List<CommandDef>
            {
                Win("dli", "View license info", "Xem thông tin bản quyền",
                    "Edition, channel and partial key (last 5) of the installed Windows license. Read-only.",
                    "Phiên bản, kênh và 5 ký tự cuối khóa Windows đang cài. Chỉ đọc.",
                    "LOW", InputKind.None, false),
                Win("dlv", "Detailed license info", "Thông tin bản quyền chi tiết",
                    "Full licensing detail: activation ID, grace period, KMS client info. Read-only.",
                    "Chi tiết đầy đủ: Activation ID, thời gian gia hạn, thông tin KMS client. Chỉ đọc.",
                    "LOW", InputKind.None, false),
                Win("xpr", "Activation expiry", "Hạn kích hoạt",
                    "Whether Windows is permanently activated or when activation expires. Read-only.",
                    "Windows đã kích hoạt vĩnh viễn hay hết hạn khi nào. Chỉ đọc.",
                    "LOW", InputKind.None, false),
                Win("ipk", "Install product key", "Cài khóa sản phẩm",
                    "Installs the 5x5 key you enter, replacing the current key. You will be prompted; the key is validated first.",
                    "Cài khóa 5x5 bạn nhập, thay khóa hiện tại. Sẽ hỏi nhập và kiểm tra định dạng trước.",
                    "REVIEW", InputKind.ProductKey, true),
                Win("ato", "Activate Windows", "Kích hoạt Windows",
                    "Attempts activation now; contacts Microsoft or your organization KMS host.",
                    "Kích hoạt ngay; liên hệ Microsoft hoặc máy chủ KMS của tổ chức bạn.",
                    "REVIEW", InputKind.None, true),
                Win("upk", "Uninstall product key", "Gỡ khóa sản phẩm",
                    "Removes the installed key; after restart Windows is Unlicensed until a valid key is installed.",
                    "Gỡ khóa đang cài; sau khi khởi động lại Windows sẽ chưa có bản quyền cho đến khi cài khóa hợp lệ.",
                    "HIGH-ATTENTION", InputKind.None, true),
                Win("cpky", "Clear key from registry", "Xóa khóa khỏi registry",
                    "Clears the product key from the registry so it cannot be stolen by malware. Cannot be undone here.",
                    "Xóa khóa khỏi registry để mã độc không đánh cắp được. Không hoàn tác được tại đây.",
                    "HIGH-ATTENTION", InputKind.None, true),
                Win("rearm", "Rearm activation timers", "Đặt lại bộ đếm kích hoạt (rearm)",
                    "Resets activation grace timers. Legitimate troubleshooting only; limited number of rearms.",
                    "Đặt lại thời gian gia hạn kích hoạt. Chỉ dùng khi xử lý sự cố hợp lệ; số lần rearm có giới hạn.",
                    "HIGH-ATTENTION", InputKind.None, true),
                Win("skms", "Set KMS host", "Đặt máy chủ KMS",
                    "Points Windows at your organization KMS host:port and disables auto-discovery. Only a host you type - no public KMS.",
                    "Trỏ Windows tới máy chủ KMS của tổ chức bạn (host:port), tắt tự dò tìm. Chỉ máy chủ bạn tự nhập - không dùng KMS công cộng.",
                    "REVIEW", InputKind.KmsHostPort, true),
                Win("ckms", "Clear KMS host", "Xóa máy chủ KMS",
                    "Removes the KMS host name and restores auto-discovery (DNS).",
                    "Xóa tên máy chủ KMS và khôi phục tự dò tìm qua DNS.",
                    "REVIEW", InputKind.None, true),

                Office("dstatus", "Office license status", "Trạng thái bản quyền Office",
                    "Installed Office licenses and partial key (last 5). Read-only.",
                    "Bản quyền Office đang cài và 5 ký tự cuối khóa. Chỉ đọc.",
                    "LOW", InputKind.None, false),
                Office("inpkey", "Install Office key", "Cài khóa Office",
                    "Installs the 5x5 Office key you enter, replacing the existing key. Prompted and validated first.",
                    "Cài khóa Office 5x5 bạn nhập, thay khóa hiện tại. Sẽ hỏi nhập và kiểm tra trước.",
                    "REVIEW", InputKind.ProductKey, true),
                Office("unpkey", "Uninstall Office key (last 5)", "Gỡ khóa Office (5 ký tự cuối)",
                    "Uninstalls the Office key identified by its last 5 characters (see Status first).",
                    "Gỡ khóa Office theo 5 ký tự cuối (xem Status trước để biết).",
                    "HIGH-ATTENTION", InputKind.OfficeLast5, true),
                Office("act", "Activate Office", "Kích hoạt Office",
                    "Attempts Office activation now; contacts Microsoft or your organization KMS host.",
                    "Kích hoạt Office ngay; liên hệ Microsoft hoặc máy chủ KMS của tổ chức bạn.",
                    "REVIEW", InputKind.None, true),
                Office("sethst", "Set Office KMS host", "Đặt máy chủ KMS cho Office",
                    "Points Office at your organization KMS host. Only a host you type - no public KMS.",
                    "Trỏ Office tới máy chủ KMS của tổ chức bạn. Chỉ máy chủ bạn tự nhập - không dùng KMS công cộng.",
                    "REVIEW", InputKind.KmsHost, true),
                Office("remhst", "Remove Office KMS host", "Xóa máy chủ KMS của Office",
                    "Removes the Office KMS host name and resets the port to 1688.",
                    "Xóa tên máy chủ KMS của Office và đặt lại cổng 1688.",
                    "REVIEW", InputKind.None, true),
            };
        }

        static CommandDef Win(string option, string nameEn, string nameVn,
            string descEn, string descVn, string risk, InputKind input, bool destructive)
        {
            return new CommandDef
            {
                Id = "win-" + option, Group = "Windows", Option = option,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = input, Destructive = destructive
            };
        }

        static CommandDef Office(string option, string nameEn, string nameVn,
            string descEn, string descVn, string risk, InputKind input, bool destructive)
        {
            return new CommandDef
            {
                Id = "office-" + option, Group = "Office", Option = option,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = input, Destructive = destructive
            };
        }

        // ------------------------------------------------------ command text

        static string QuotePs(string path)
        {
            // PowerShell single-quoted literal; embedded single quotes
            // are doubled. No variable/subexpression expansion inside.
            return "'" + (path ?? string.Empty).Replace("'", "''") + "'";
        }

        /// <summary>The exact command shown on the row, copied to the
        /// clipboard, and run in PowerShell. With no argument value it
        /// shows the placeholder that will be substituted only after
        /// the prompted value validates. Returns empty for Office
        /// commands when ospp.vbs was not found (caller shows the
        /// honest not-found text instead of a fake command).</summary>
        internal static string BuildCommand(CommandDef def, string argument)
        {
            string script = def.Group == "Office" ? FindOspp() : SlmgrPath;
            if (script.Length == 0) return string.Empty;
            string arg = ArgumentText(def, argument);
            return "& " + QuotePs(CscriptPath) + " //nologo " + QuotePs(script) +
                " /" + def.Option + arg;
        }

        static string ArgumentText(CommandDef def, string argument)
        {
            bool placeholder = string.IsNullOrEmpty(argument);
            if (def.Group == "Office")
            {
                switch (def.Input)
                {
                    case InputKind.ProductKey:
                        return ":" + (placeholder
                            ? "<XXXXX-XXXXX-XXXXX-XXXXX-XXXXX>" : argument);
                    case InputKind.OfficeLast5:
                        return ":" + (placeholder ? "<LAST5>" : argument);
                    case InputKind.KmsHost:
                        return ":" + (placeholder ? "<KMS-HOST>" : argument);
                    default:
                        return string.Empty;
                }
            }
            switch (def.Input)
            {
                case InputKind.ProductKey:
                    return " " + (placeholder
                        ? "<XXXXX-XXXXX-XXXXX-XXXXX-XXXXX>" : argument);
                case InputKind.KmsHostPort:
                    return " " + (placeholder ? "<KMS-HOST>:<PORT>" : argument);
                default:
                    return string.Empty;
            }
        }

        /// <summary>Runs the exact command in a visible, elevated
        /// PowerShell window that stays open (-NoExit) so output is
        /// readable. The script travels as -EncodedCommand
        /// (Base64 UTF-16LE): no shell-string interpolation of user
        /// input ever happens, and every substituted value was
        /// regex-validated by the caller before BuildCommand.
        /// Throws Win32Exception 1223 when the owner declines UAC;
        /// the caller reports that honestly (clipboard copy already
        /// happened, so the command can still be pasted manually).</summary>
        internal static void RunInElevatedPowerShell(string title, string command)
        {
            string script =
                "$Host.UI.RawUI.WindowTitle = 'AIO Tools - License Command'\r\n" +
                "Write-Host '" + title.Replace("'", "''") +
                "' -ForegroundColor Cyan\r\n" +
                "Write-Host 'Output below. This window stays open (-NoExit); " +
                "close it when done. / Kết quả ở dưới; cửa sổ giữ nguyên, " +
                "đóng khi xong.' -ForegroundColor DarkGray\r\n" +
                command + "\r\n" +
                "Write-Host ('[exit code: ' + $LASTEXITCODE + ']') " +
                "-ForegroundColor DarkGray\r\n";
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = PowerShellPath,
                Arguments = "-NoExit -NoProfile -ExecutionPolicy Bypass " +
                    "-EncodedCommand " + encoded,
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
            using (Process process = Process.Start(psi))
            {
                // Elevated window owns itself from here; do not wait,
                // do not redirect - output must stay visible there.
            }
            AppLog.Info("license", "command window opened: " + Redact(title));
        }

        // ------------------------------------------------------ hidden read-only
        // Kept only for the License tab's automatic Office partial-key
        // read (/dstatus). Interactive commands go through the visible
        // PowerShell path above, never this hidden runner.

        internal static Task<Result> RunOfficeAsync(string option, string argument)
        {
            string ospp = FindOspp();
            if (ospp.Length == 0)
            {
                return Task.FromResult(new Result
                {
                    Success = false,
                    Output = OsppNotFoundText()
                });
            }
            string arg = string.IsNullOrEmpty(argument)
                ? "/" + option
                : "/" + option + ":" + argument;
            return RunScriptAsync(ospp, arg, option);
        }

        static Task<Result> RunScriptAsync(string script, string firstArg,
            string optionForLog)
        {
            return Task.Run(() =>
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = CscriptPath,
                        Arguments = "//nologo \"" + script + "\" " + firstArg,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    using (Process process = Process.Start(psi))
                    {
                        if (process == null)
                            return new Result { Success = false, Output = "Could not start cscript.exe." };
                        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                        Task<string> stderr = process.StandardError.ReadToEndAsync();
                        if (!process.WaitForExit(120000))
                        {
                            try { process.Kill(); } catch (Exception) { }
                            AppLog.Warn("license", "admin option " + optionForLog + " timed out");
                            return new Result
                            {
                                Success = false,
                                Output = "Timed out after 120 seconds; process stopped."
                            };
                        }
                        Task.WaitAll(new Task[] { stdout, stderr }, 5000);
                        string output = Redact((stdout.Result ?? string.Empty) +
                            (stderr.Result ?? string.Empty)).Trim();
                        bool error = output.IndexOf("Error:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            process.ExitCode != 0;
                        AppLog.Info("license", "admin option " + optionForLog +
                            " exit=" + process.ExitCode);
                        return new Result
                        {
                            Success = !error,
                            Output = output.Length > 0 ? output :
                                "Completed with exit code " + process.ExitCode + " (no output)."
                        };
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Warn("license", "admin option " + optionForLog +
                        " failed " + ex.GetType().Name);
                    return new Result
                    {
                        Success = false,
                        Output = "Failed: " + ex.GetType().Name + " - " + ex.Message
                    };
                }
            });
        }
    }

    /// <summary>
    /// Optional owner-entered full-key vault. Windows/Office do not
    /// expose installed full keys (partial last-5 only) and a digital
    /// license may have no full key, so the only full keys this app
    /// can ever show are the OA3 firmware key and keys the owner
    /// types here themselves. Stored DPAPI-encrypted (CurrentUser)
    /// under %APPDATA%\AIO_Tools_ITHelpdesk\license-key-vault.dpapi -
    /// readable only by the same Windows user on the same machine.
    /// Never logged, exported, audited, or included in any report;
    /// show/copy happen only on explicit clicks in the UI.
    /// </summary>
    internal static class LicenseKeyVault {
        internal sealed class Entry {
            public string Label = string.Empty;
            public string Key = string.Empty;
            public string Last5
            {
                get
                {
                    return Key.Length >= 5
                        ? Key.Substring(Key.Length - 5).ToUpperInvariant()
                        : Key;
                }
            }
        }

        static readonly byte[] Entropy =
            Encoding.UTF8.GetBytes("AIO_Tools_ITHelpdesk.license-vault.v1");

        static string VaultPath
        {
            get
            {
                return Path.Combine(SecretProtectionHelper.AppDataFolder,
                    "license-key-vault.dpapi");
            }
        }

        internal static bool IsValidLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return false;
            string trimmed = label.Trim();
            return trimmed.Length <= 60 &&
                trimmed.IndexOfAny(new[] { '\t', '\r', '\n' }) < 0;
        }

        internal static List<Entry> Load()
        {
            List<Entry> entries = new List<Entry>();
            try
            {
                if (!File.Exists(VaultPath)) return entries;
                byte[] blob = File.ReadAllBytes(VaultPath);
                if (blob.Length == 0) return entries;
                byte[] plain = ProtectedData.Unprotect(blob, Entropy,
                    DataProtectionScope.CurrentUser);
                string text = Encoding.UTF8.GetString(plain);
                foreach (string line in text.Split(
                    new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    string label = line.Substring(0, tab);
                    string key = line.Substring(tab + 1).Trim();
                    if (LicenseAdminHelper.IsValidKey(key))
                        entries.Add(new Entry { Label = label, Key = key.ToUpperInvariant() });
                }
            }
            catch (Exception ex)
            {
                // Other user/machine or corrupt vault: report empty,
                // never overwrite silently, never log contents.
                AppLog.Warn("license", "key vault unreadable: " + ex.GetType().Name);
                return new List<Entry>();
            }
            return entries;
        }

        internal static void Save(List<Entry> entries)
        {
            Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
            if (entries == null || entries.Count == 0)
            {
                if (File.Exists(VaultPath)) File.Delete(VaultPath);
                return;
            }
            StringBuilder sb = new StringBuilder();
            foreach (Entry entry in entries)
                sb.Append(entry.Label.Trim()).Append('\t')
                  .Append(entry.Key.Trim().ToUpperInvariant()).Append("\r\n");
            byte[] blob = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(sb.ToString()), Entropy,
                DataProtectionScope.CurrentUser);
            string temp = VaultPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, blob);
                if (File.Exists(VaultPath)) File.Replace(temp, VaultPath, null);
                else File.Move(temp, VaultPath);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
