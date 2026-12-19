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
    /// COPY-ONLY (owner, 2026-12-19): left-click copies the exact
    /// command to the clipboard and NEVER runs it - no PowerShell /
    /// CMD window is launched by this app. The owner pastes the
    /// command into their own elevated CMD/PowerShell and presses
    /// Enter themselves. Values from the top fields (product key,
    /// KMS host/port, Office last-5) are regex-validated first and
    /// substituted into the copied text only; missing/invalid
    /// values block the copy, so no placeholder or unvalidated
    /// input can reach the clipboard as a runnable command.
    /// KMS hosts are only what the owner types (their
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

        internal enum InputKind { None, ProductKey, KmsHostPort, KmsHost, KmsPort, OfficeLast5 }

        internal sealed class CommandDef {
            public string Id = string.Empty;          // e.g. "win-dli"
            public string Group = string.Empty;       // "Windows" | "Office" | "PowerShell"
            public string Category = string.Empty;    // "Check" | "Manage" | "KMS"
            public string Shell = "CMD";              // "CMD" | "PowerShell" (paste target)
            public string Template = string.Empty;    // fixed command (winver, slui, CIM...)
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
            return OsppNotFoundText(false);
        }

        // App-language only (owner rule): never EN+VN side by side.
        internal static string OsppNotFoundText(bool vn)
        {
            if (vn)
                return "Không tìm thấy ospp.vbs. Đã kiểm tra: " +
                    string.Join("; ", OsppCandidatePaths()) +
                    ". Không phát hiện Office bản volume (LTSC/2016/2019/2021); " +
                    "Office Microsoft 365/thuê bao không dùng ospp.vbs - kiểm tra " +
                    "File > Account trong một ứng dụng Office. Không sao chép lệnh giả nào.";
            return "ospp.vbs not found. Checked: " +
                string.Join("; ", OsppCandidatePaths()) +
                ". Volume-license Office (LTSC/2016/2019/2021) was not " +
                "detected; Microsoft 365/subscription Office does not use " +
                "ospp.vbs - check File > Account in an Office app. " +
                "No fake command is copied.";
        }

        // ------------------------------------------------------ catalog

        // Curated copy-only catalog, grouped Check / Manage / KMS
        // (owner, 2026-12-19). Windows + Office rows are CMD commands
        // (cscript //nologo "<full script path>" /option); the three
        // PowerShell rows are CIM/Get-ComputerInfo checks. Clicking a
        // row only copies - the owner pastes into their own elevated
        // CMD/PowerShell. Nothing here ever auto-runs.
        internal static List<CommandDef> Catalog()
        {
            return new List<CommandDef>
            {
                // ---- Windows · Check (CMD, slmgr.vbs) ----
                Win("Check", "dli", "View license info", "Xem thông tin bản quyền",
                    "Edition, channel and partial key (last 5) of the installed Windows license. Read-only.",
                    "Phiên bản, kênh và 5 ký tự cuối khóa Windows đang cài. Chỉ đọc.",
                    "LOW", InputKind.None, false),
                Win("Check", "dlv", "Detailed license info", "Thông tin bản quyền chi tiết",
                    "Full licensing detail: activation ID, grace period, KMS client info. Read-only.",
                    "Chi tiết đầy đủ: Activation ID, thời gian gia hạn, thông tin KMS client. Chỉ đọc.",
                    "LOW", InputKind.None, false),
                Win("Check", "xpr", "Activation expiry", "Hạn kích hoạt",
                    "Whether Windows is permanently activated or when activation expires. Read-only.",
                    "Windows đã kích hoạt vĩnh viễn hay hết hạn khi nào. Chỉ đọc.",
                    "LOW", InputKind.None, false),
                Fixed("Windows", "Check", "CMD", "winver", "winver",
                    "Windows version dialog", "Hộp thoại phiên bản Windows",
                    "Opens the About Windows dialog (version and build). Read-only; no admin needed.",
                    "Mở hộp thoại About Windows (phiên bản và build). Chỉ đọc; không cần admin.",
                    "LOW"),
                Fixed("Windows", "Check", "CMD", "slui3", "slui 3",
                    "Change product key dialog", "Hộp thoại đổi khóa sản phẩm",
                    "Opens the Windows change-product-key dialog (slui 3). Opening it changes nothing until you enter a key there.",
                    "Mở hộp thoại đổi khóa sản phẩm của Windows (slui 3). Mở hộp thoại chưa thay đổi gì cho đến khi bạn nhập khóa tại đó.",
                    "LOW"),

                // ---- Windows · Manage (CMD, slmgr.vbs) ----
                Win("Manage", "ipk", "Install product key", "Cài khóa sản phẩm",
                    "Installs the 5x5 key from the Product key field above, replacing the current key. The field is validated before copying.",
                    "Cài khóa 5x5 từ ô Khóa sản phẩm ở trên, thay khóa hiện tại. Ô nhập được kiểm tra trước khi sao chép.",
                    "REVIEW", InputKind.ProductKey, true),
                Win("Manage", "ato", "Activate Windows", "Kích hoạt Windows",
                    "Attempts activation now; contacts Microsoft or your organization KMS host.",
                    "Kích hoạt ngay; liên hệ Microsoft hoặc máy chủ KMS của tổ chức bạn.",
                    "REVIEW", InputKind.None, true),
                Win("Manage", "upk", "Uninstall product key", "Gỡ khóa sản phẩm",
                    "Removes the installed key; after restart Windows is Unlicensed until a valid key is installed.",
                    "Gỡ khóa đang cài; sau khi khởi động lại Windows sẽ chưa có bản quyền cho đến khi cài khóa hợp lệ.",
                    "HIGH-ATTENTION", InputKind.None, true),
                Win("Manage", "cpky", "Clear key from registry", "Xóa khóa khỏi registry",
                    "Clears the product key from the registry so it cannot be stolen by malware. Cannot be undone here.",
                    "Xóa khóa khỏi registry để mã độc không đánh cắp được. Không hoàn tác được tại đây.",
                    "HIGH-ATTENTION", InputKind.None, true),
                Win("Manage", "rearm", "Rearm activation timers", "Đặt lại bộ đếm kích hoạt (rearm)",
                    "Resets activation grace timers. Legitimate troubleshooting only; limited number of rearms.",
                    "Đặt lại thời gian gia hạn kích hoạt. Chỉ dùng khi xử lý sự cố hợp lệ; số lần rearm có giới hạn.",
                    "HIGH-ATTENTION", InputKind.None, true),
                Win("Manage", "rilc", "Reinstall license files", "Cài lại file bản quyền",
                    "Reinstalls the system license files (.xrm-ms) from the SPP tokens folder. Troubleshooting for corrupted licensing store; needs admin and can take a while.",
                    "Cài lại file bản quyền hệ thống (.xrm-ms) từ thư mục SPP tokens. Dùng khi kho bản quyền lỗi; cần admin và có thể mất một lúc.",
                    "HIGH-ATTENTION", InputKind.None, true),

                // ---- Windows · KMS (CMD, slmgr.vbs) ----
                Win("KMS", "skms", "Set KMS host", "Đặt máy chủ KMS",
                    "Points Windows at your organization KMS host:port (fields above) and disables auto-discovery. Only a host you type - no public KMS.",
                    "Trỏ Windows tới máy chủ KMS của tổ chức bạn (host:port, ô nhập ở trên), tắt tự dò tìm. Chỉ máy chủ bạn tự nhập - không dùng KMS công cộng.",
                    "REVIEW", InputKind.KmsHostPort, true),
                Win("KMS", "ckms", "Clear KMS host", "Xóa máy chủ KMS",
                    "Removes the KMS host name and restores auto-discovery (DNS).",
                    "Xóa tên máy chủ KMS và khôi phục tự dò tìm qua DNS.",
                    "REVIEW", InputKind.None, true),

                // ---- PowerShell · Check ----
                Fixed("PowerShell", "Check", "PowerShell", "oa3",
                    "(Get-CimInstance -ClassName SoftwareLicensingService).OA3xOriginalProductKey",
                    "OA3 firmware key (CIM)", "Khóa OA3 trong firmware (CIM)",
                    "Shows the OEM OA3 firmware key when the manufacturer embedded one; empty on machines without it. Read-only.",
                    "Hiện khóa OA3 OEM trong firmware nếu nhà sản xuất có nhúng; trống nếu máy không có. Chỉ đọc.",
                    "LOW"),
                Fixed("PowerShell", "Check", "PowerShell", "partial",
                    "Get-CimInstance -ClassName SoftwareLicensingProduct -Filter \"PartialProductKey IS NOT NULL\" | Select-Object Name, PartialProductKey, LicenseStatus",
                    "Installed products, partial key (CIM)", "Sản phẩm đang cài, khóa một phần (CIM)",
                    "Lists licensed products with partial key (last 5) and LicenseStatus (1 = Licensed). Read-only; full installed keys are not exposed.",
                    "Liệt kê sản phẩm có bản quyền với 5 ký tự cuối khóa và LicenseStatus (1 = Licensed). Chỉ đọc; khóa đầy đủ đang cài không được công khai.",
                    "LOW"),
                Fixed("PowerShell", "Check", "PowerShell", "computerinfo",
                    "Get-ComputerInfo | Select-Object WindowsProductName, WindowsVersion, WindowsEditionId, OsArchitecture",
                    "Windows edition/build (Get-ComputerInfo)", "Phiên bản/build Windows (Get-ComputerInfo)",
                    "Edition, version and architecture from Get-ComputerInfo. Read-only.",
                    "Edition, phiên bản và kiến trúc từ Get-ComputerInfo. Chỉ đọc.",
                    "LOW"),

                // ---- Office · Check (CMD, ospp.vbs) ----
                Office("Check", "dstatus", "Office license status", "Trạng thái bản quyền Office",
                    "Installed Office licenses and partial key (last 5). Read-only.",
                    "Bản quyền Office đang cài và 5 ký tự cuối khóa. Chỉ đọc.",
                    "LOW", InputKind.None, false),

                // ---- Office · Manage (CMD, ospp.vbs) ----
                Office("Manage", "inpkey", "Install Office key", "Cài khóa Office",
                    "Installs the 5x5 Office key from the Product key field above, replacing the existing key. The field is validated before copying.",
                    "Cài khóa Office 5x5 từ ô Khóa sản phẩm ở trên, thay khóa hiện tại. Ô nhập được kiểm tra trước khi sao chép.",
                    "REVIEW", InputKind.ProductKey, true),
                Office("Manage", "act", "Activate Office", "Kích hoạt Office",
                    "Attempts Office activation now; contacts Microsoft or your organization KMS host.",
                    "Kích hoạt Office ngay; liên hệ Microsoft hoặc máy chủ KMS của tổ chức bạn.",
                    "REVIEW", InputKind.None, true),
                Office("Manage", "unpkey", "Uninstall Office key (last 5)", "Gỡ khóa Office (5 ký tự cuối)",
                    "Uninstalls the Office key identified by the last 5 characters in the field above (see Office Status first).",
                    "Gỡ khóa Office theo 5 ký tự cuối trong ô nhập ở trên (xem Office Status trước để biết).",
                    "HIGH-ATTENTION", InputKind.OfficeLast5, true),
                Office("Manage", "chngpid", "Change Office product key (legacy)", "Đổi khóa Office (cũ)",
                    "Legacy ospp.vbs option to change the product key using the Product key field above. Newer Office may not support /chngpid - prefer Install Office key (/inpkey) there.",
                    "Tùy chọn ospp.vbs cũ để đổi khóa bằng ô Khóa sản phẩm ở trên. Office mới có thể không hỗ trợ /chngpid - nên dùng Cài khóa Office (/inpkey).",
                    "REVIEW", InputKind.ProductKey, true),

                // ---- Office · KMS (CMD, ospp.vbs) ----
                Office("KMS", "sethst", "Set Office KMS host", "Đặt máy chủ KMS cho Office",
                    "Points Office at your organization KMS host (field above). Only a host you type - no public KMS.",
                    "Trỏ Office tới máy chủ KMS của tổ chức bạn (ô nhập ở trên). Chỉ máy chủ bạn tự nhập - không dùng KMS công cộng.",
                    "REVIEW", InputKind.KmsHost, true),
                Office("KMS", "setprt", "Set Office KMS port", "Đặt cổng KMS cho Office",
                    "Sets the Office KMS port from the Port field above (default 1688).",
                    "Đặt cổng KMS cho Office từ ô Cổng ở trên (mặc định 1688).",
                    "REVIEW", InputKind.KmsPort, true),
                Office("KMS", "remhst", "Remove Office KMS host", "Xóa máy chủ KMS của Office",
                    "Removes the Office KMS host name and resets the port to 1688.",
                    "Xóa tên máy chủ KMS của Office và đặt lại cổng 1688.",
                    "REVIEW", InputKind.None, true),
            };
        }

        static CommandDef Win(string category, string option, string nameEn, string nameVn,
            string descEn, string descVn, string risk, InputKind input, bool destructive)
        {
            return new CommandDef
            {
                Id = "win-" + option, Group = "Windows", Category = category,
                Shell = "CMD", Option = option,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = input, Destructive = destructive
            };
        }

        static CommandDef Office(string category, string option, string nameEn, string nameVn,
            string descEn, string descVn, string risk, InputKind input, bool destructive)
        {
            return new CommandDef
            {
                Id = "office-" + option, Group = "Office", Category = category,
                Shell = "CMD", Option = option,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = input, Destructive = destructive
            };
        }

        static CommandDef Fixed(string group, string category, string shell,
            string id, string template, string nameEn, string nameVn,
            string descEn, string descVn, string risk)
        {
            return new CommandDef
            {
                Id = group.ToLowerInvariant() + "-" + id, Group = group,
                Category = category, Shell = shell, Option = id,
                Template = template,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = InputKind.None, Destructive = false
            };
        }

        // ------------------------------------------------------ command text

        /// <summary>The exact command shown on the row and copied to
        /// the clipboard (copy-only: this app never runs it). CMD form
        /// with the full detected script path in double quotes, so it
        /// pastes cleanly into an elevated Command Prompt (and also
        /// works in PowerShell). With no argument value it shows the
        /// placeholder; the caller substitutes a validated top-field
        /// value before copying and blocks the copy when the field is
        /// missing/invalid. Returns empty for Office commands when
        /// ospp.vbs was not found (caller shows the honest not-found
        /// text instead of a fake command).</summary>
        internal static string BuildCommand(CommandDef def, string argument)
        {
            if (!string.IsNullOrEmpty(def.Template)) return def.Template;
            string script = def.Group == "Office" ? FindOspp() : SlmgrPath;
            if (script.Length == 0) return string.Empty;
            string arg = ArgumentText(def, argument);
            return "cscript //nologo \"" + script + "\" /" + def.Option + arg;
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
                    case InputKind.KmsPort:
                        return ":" + (placeholder ? "<PORT>" : argument);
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

        // ------------------------------------------------------ hidden read-only
        // Kept only for the License tab's automatic Office partial-key
        // read (/dstatus). License Commands rows are copy-only and
        // never run through this (or any) runner.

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
