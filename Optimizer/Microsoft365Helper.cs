using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Microsoft 365 Repair Center (1.1): read-only diagnostics for Office,
    /// Outlook, Teams and OneDrive, plus signature/rules backup and a
    /// reversible Teams cache cleanup.
    ///
    /// Honesty rules, same as the rest of the app:
    /// - Diagnostics never read mail or document content.
    /// - Signature backup covers classic Outlook files under
    ///   %APPDATA%\Microsoft\Signatures. New Outlook keeps signatures in
    ///   the cloud; an empty local folder is reported as such, never as a
    ///   successful backup.
    /// - Outlook rules for Exchange/Microsoft 365 mostly live server-side
    ///   with the mailbox. This module never automates Outlook or reads
    ///   mailbox data; the user exports a .rwz file in Outlook and this
    ///   module only packs that chosen file into the backup ZIP.
    /// - Cache cleanup renames folders to timestamped backups. Nothing is
    ///   deleted, and the latest backup can be restored.
    /// </summary>
    internal static class Microsoft365Helper {
        internal sealed class DiagnosticItem {
            public string Component { get; set; } = string.Empty;
            public string Status { get; set; } = string.Empty;
            public string Detail { get; set; } = string.Empty;
            // 0 neutral, 1 ok, 2 warning, 3 bad. The panel colors by
            // severity, never by matching English status words, so
            // localized statuses keep their meaning.
            public int Severity { get; set; }
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        // Email masking (privacy rule): full addresses never reach
        // the UI, the exported report or the audit log. Only the
        // first character of the local part and the domain survive,
        // e.g. p***@example.com. Pure logic, unit-tested.
        internal static string MaskEmail(string email)
        {
            if (string.IsNullOrEmpty(email)) return string.Empty;
            int at = email.IndexOf('@');
            if (at <= 0 || at == email.Length - 1) return "***";
            string local = email.Substring(0, at);
            string domain = email.Substring(at + 1);
            return local.Substring(0, 1) + "***@" + domain;
        }

        static readonly Regex EmailPattern = new Regex(
            @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}");

        internal static string MaskEmails(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return EmailPattern.Replace(text,
                match => MaskEmail(match.Value));
        }

        internal sealed class Result {
            public bool Ok { get; set; }
            public string Message { get; set; } = string.Empty;

            internal static Result Success(string message)
            {
                return new Result { Ok = true, Message = message };
            }

            internal static Result Failure(string message)
            {
                return new Result { Ok = false, Message = message };
            }
        }

        static string AppDataRoaming
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); }
        }

        static string AppDataLocal
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
        }

        internal static string SignaturesFolder
        {
            get { return Path.Combine(AppDataRoaming, "Microsoft", "Signatures"); }
        }

        // ---------- diagnostics (read-only) ----------

        internal static List<DiagnosticItem> Diagnose()
        {
            List<DiagnosticItem> items = new List<DiagnosticItem>();
            DiagnoseOffice(items);
            DiagnoseOfficeProcesses(items);
            DiagnoseOfficeCache(items);
            DiagnoseOutlook(items);
            DiagnoseTeams(items);
            DiagnoseOneDrive(items);
            return items;
        }

        static void DiagnoseOffice(List<DiagnosticItem> items)
        {
            string version = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "VersionToReport");
            if (string.IsNullOrEmpty(version))
            {
                string installRoot = RegistryText(Registry.LocalMachine,
                    @"SOFTWARE\Microsoft\Office\16.0\Common\InstallRoot", "Path");
                items.Add(new DiagnosticItem
                {
                    Component = "Office",
                    Status = string.IsNullOrEmpty(installRoot)
                        ? L("Not detected", "Không phát hiện")
                        : L("Detected (MSI/legacy)", "Đã phát hiện (MSI/cũ)"),
                    Severity = string.IsNullOrEmpty(installRoot) ? 2 : 1,
                    Detail = string.IsNullOrEmpty(installRoot)
                        ? L("No Click-to-Run configuration and no Office 16.0 install root found.",
                            "Không thấy cấu hình Click-to-Run và thư mục cài Office 16.0.")
                        : string.Format(L("Install root: {0}",
                            "Thư mục cài: {0}"), RedactPath(installRoot))
                });
                return;
            }
            string products = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "ProductReleaseIds");
            string platform = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "Platform");
            string channel = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "UpdateChannel");
            items.Add(new DiagnosticItem
            {
                Component = "Office (Click-to-Run)",
                Status = string.Format(L("Version {0}", "Phiên bản {0}"),
                    version),
                Severity = 1,
                Detail = string.Format(L(
                    "Products: {0} | Platform: {1} | Update channel: {2}",
                    "Sản phẩm: {0} | Nền tảng: {1} | Kênh cập nhật: {2}"),
                    ValueOr(products, L("unknown", "không rõ")),
                    ValueOr(platform, L("unknown", "không rõ")),
                    ChannelName(channel))
            });
        }

        // Office apps left open for days without a shutdown are the usual
        // reason users ask for a "reset": memory grows, add-ins wedge and
        // the document cache bloats. Show real uptime and memory so the
        // decision to close and clear cache is based on numbers.
        static readonly string[] OfficeProcessNames =
        {
            "WINWORD", "EXCEL", "POWERPNT", "OUTLOOK", "MSACCESS", "MSPUB",
            "VISIO", "WINPROJ", "ONENOTE"
        };

        static void DiagnoseOfficeProcesses(List<DiagnosticItem> items)
        {
            List<string> running = new List<string>();
            double longestHours = 0;
            foreach (string name in OfficeProcessNames)
            {
                try
                {
                    foreach (Process process in Process.GetProcessesByName(name))
                    {
                        using (process)
                        {
                            double hours = 0;
                            try
                            {
                                hours = (DateTime.Now - process.StartTime)
                                    .TotalHours;
                            }
                            catch { }
                            if (hours > longestHours) longestHours = hours;
                            long memory = 0;
                            try { memory = process.WorkingSet64; } catch { }
                            running.Add(string.Format(L(
                                "{0}.EXE up {1} h, {2}",
                                "{0}.EXE đã chạy {1} giờ, {2}"),
                                name,
                                hours.ToString("0.0",
                                    CultureInfo.InvariantCulture),
                                FormatBytes(memory)));
                        }
                    }
                }
                catch
                {
                    // Best-effort diagnostics.
                }
            }
            items.Add(new DiagnosticItem
            {
                Component = L("Office apps running",
                    "Ứng dụng Office đang chạy"),
                Status = running.Count == 0
                    ? L("None running", "Không app nào đang chạy")
                    : string.Format(L(
                        "{0} process(es), longest {1} h",
                        "{0} tiến trình, lâu nhất {1} giờ"),
                        running.Count,
                        longestHours.ToString("0.0",
                            CultureInfo.InvariantCulture)),
                Severity = running.Count == 0 ? 1
                    : longestHours >= 72 ? 3 : 2,
                Detail = running.Count == 0
                    ? L("Word, Excel, Outlook and friends are all closed; cache cleanup can run now.",
                        "Word, Excel, Outlook đều đã đóng; có thể dọn cache ngay.")
                    : string.Join(" | ", running.ToArray()) +
                      (longestHours >= 72
                          ? L(" | Over 72 h without closing: save work, close the apps, then clear Office cache.",
                              " | Chạy trên 72 giờ không đóng: lưu công việc, đóng app, rồi dọn cache Office.")
                          : L(" | Close these apps before clearing cache.",
                              " | Đóng các app này trước khi dọn cache."))
            });
        }

        // Cache folders that are safe to move aside: Office recreates
        // them. Deliberately NOT included: OST/PST data files, Word /
        // Excel AutoRecover folders (unsaved work), Outlook profile
        // settings (.srs, navigation pane) and signatures.
        static List<KeyValuePair<string, string>> OfficeCacheTargets()
        {
            List<KeyValuePair<string, string>> targets =
                new List<KeyValuePair<string, string>>();
            foreach (string version in new[] { "16.0", "15.0" })
            {
                targets.Add(new KeyValuePair<string, string>(
                    "Office document cache " + version,
                    Path.Combine(AppDataLocal, "Microsoft", "Office",
                        version, "OfficeFileCache")));
            }
            // RoamCache (autocomplete addresses) is deliberately not a
            // cache target: it holds user data, and touching it looks
            // like address harvesting to endpoint protection.
            targets.Add(new KeyValuePair<string, string>(
                "Outlook Offline Address Book",
                Path.Combine(AppDataLocal, "Microsoft", "Outlook",
                    "Offline Address Books")));
            targets.Add(new KeyValuePair<string, string>(
                "Outlook attachment temp cache",
                Path.Combine(AppDataLocal, "Microsoft", "Windows",
                    "INetCache", "Content.Outlook")));
            return targets;
        }

        static void DiagnoseOfficeCache(List<DiagnosticItem> items)
        {
            List<string> parts = new List<string>();
            long total = 0;
            foreach (KeyValuePair<string, string> target in OfficeCacheTargets())
            {
                if (!Directory.Exists(target.Value)) continue;
                long size = DirectorySize(target.Value);
                total += size;
                parts.Add(target.Key + ": " + FormatBytes(size));
            }
            items.Add(new DiagnosticItem
            {
                Component = L("Office cache (Excel/Word/Outlook)",
                    "Cache Office (Excel/Word/Outlook)"),
                Status = parts.Count == 0
                    ? L("No cache folders found",
                        "Không thấy thư mục cache")
                    : string.Format(L("Total {0}", "Tổng {0}"),
                        FormatBytes(total)),
                Severity = 0,
                Detail = parts.Count == 0
                    ? L("Nothing to clear.", "Không có gì để dọn.")
                    : string.Join(" | ", parts.ToArray()) + L(
                      " | Clearing renames these to timestamped backups; OST/PST and AutoRecover are never touched.",
                      " | Dọn cache đổi tên thành bản backup có dấu thời gian; OST/PST và AutoRecover không bao giờ bị đụng.")
            });
        }

        internal static Result ClearOfficeCache()
        {
            List<string> running = RunningOfficeApps();
            if (running.Count > 0)
                return Result.Failure(string.Format(L(
                    "These Office apps are still running: {0}. Save your work and close them completely, then try again. Nothing was changed.",
                    "Các ứng dụng Office này vẫn đang chạy: {0}. Lưu công việc và đóng hẳn chúng, rồi thử lại. Chưa thay đổi gì."),
                    string.Join(", ", running.ToArray())));
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture);
            List<string> renamed = new List<string>();
            List<string> failed = new List<string>();
            long freed = 0;
            foreach (KeyValuePair<string, string> target in OfficeCacheTargets())
            {
                if (!Directory.Exists(target.Value)) continue;
                long size = DirectorySize(target.Value);
                try
                {
                    Directory.Move(target.Value,
                        target.Value + ".bak-" + stamp);
                    renamed.Add(target.Key + " (" + FormatBytes(size) + ")");
                    freed += size;
                }
                catch (Exception ex)
                {
                    failed.Add(target.Key + " (" + ex.Message + ")");
                }
            }
            AuditChainHelper.Append("M365ClearOfficeCache",
                "renamed=" + renamed.Count + " failed=" + failed.Count +
                " bytes=" + freed);
            if (renamed.Count == 0)
                return Result.Failure(L(
                    "No Office cache folders were moved aside.",
                    "Không thư mục cache Office nào được dời đi.") +
                    (failed.Count > 0
                        ? string.Format(L(" Failed: {0}",
                            " Thất bại: {0}"),
                            string.Join(", ", failed.ToArray()))
                        : L(" Cache may already be empty.",
                            " Cache có thể đã trống.")));
            return Result.Success(
                string.Format(L(
                    "Office cache reset. Moved aside (not deleted), total {0}:",
                    "Đã reset cache Office. Đã dời sang một bên (không xóa), tổng {0}:"),
                    FormatBytes(freed)) + Environment.NewLine +
                string.Join(Environment.NewLine, renamed.ToArray()) +
                Environment.NewLine +
                string.Format(L("Backup suffix: .bak-{0}",
                    "Hậu tố backup: .bak-{0}"), stamp) +
                Environment.NewLine +
                (failed.Count > 0
                    ? string.Format(L("Could not rename: {0}",
                        "Không đổi tên được: {0}"),
                        string.Join(", ", failed.ToArray())) +
                      Environment.NewLine
                    : string.Empty) + L(
                "Open Excel/Word/Outlook again; caches rebuild automatically. First Outlook start may re-download the address book. Use Restore Office Cache if something looks wrong, and delete the .bak folders later once all is well.",
                "Mở lại Excel/Word/Outlook; cache tự dựng lại. Lần mở Outlook đầu có thể tải lại sổ địa chỉ. Dùng Khôi phục cache Office nếu có gì bất thường, và xóa thư mục .bak sau khi mọi thứ ổn."));
        }

        internal static Result RestoreOfficeCache()
        {
            List<string> running = RunningOfficeApps();
            if (running.Count > 0)
                return Result.Failure(string.Format(L(
                    "These Office apps are still running: {0}. Close them completely first. Nothing was changed.",
                    "Các ứng dụng Office này vẫn đang chạy: {0}. Đóng hẳn chúng trước. Chưa thay đổi gì."),
                    string.Join(", ", running.ToArray())));
            List<string> restored = new List<string>();
            foreach (KeyValuePair<string, string> target in OfficeCacheTargets())
            {
                string parent = Path.GetDirectoryName(target.Value);
                string name = Path.GetFileName(target.Value);
                if (string.IsNullOrEmpty(parent) ||
                    !Directory.Exists(parent))
                    continue;
                string latest = LatestBackupFolder(parent, name);
                if (latest == null) continue;
                try
                {
                    if (Directory.Exists(target.Value))
                    {
                        string aside = target.Value + ".replaced-" +
                            DateTime.Now.ToString("yyyyMMdd-HHmmss",
                                CultureInfo.InvariantCulture);
                        Directory.Move(target.Value, aside);
                    }
                    Directory.Move(latest, target.Value);
                    restored.Add(target.Key);
                }
                catch
                {
                    // Report exactly what came back below.
                }
            }
            AuditChainHelper.Append("M365RestoreOfficeCache",
                "restored=" + restored.Count);
            return restored.Count == 0
                ? Result.Failure(L(
                    "No Office cache backup (.bak-*) found to restore.",
                    "Không thấy bản backup cache Office (.bak-*) để khôi phục."))
                : Result.Success(string.Format(L(
                    "Restored Office cache folder(s): {0}",
                    "Đã khôi phục thư mục cache Office: {0}"),
                    string.Join(", ", restored.ToArray())));
        }

        static List<string> RunningOfficeApps()
        {
            List<string> running = new List<string>();
            foreach (string name in OfficeProcessNames)
                if (IsProcessRunning(name)) running.Add(name + ".EXE");
            return running;
        }

        static void DiagnoseOutlook(List<DiagnosticItem> items)
        {
            List<string> profiles = OutlookProfiles();
            string defaultProfile = RegistryText(Registry.CurrentUser,
                @"Software\Microsoft\Office\16.0\Outlook", "DefaultProfile");
            items.Add(new DiagnosticItem
            {
                Component = L("Outlook profiles", "Profile Outlook"),
                Status = profiles.Count == 0
                    ? L("None found", "Không thấy")
                    : string.Format(L("{0} profile(s)", "{0} profile"),
                        profiles.Count),
                Severity = profiles.Count == 0 ? 2 : 1,
                Detail = profiles.Count == 0
                    ? L("No classic Outlook profile in the registry. New Outlook does not use these profiles.",
                        "Không có profile Outlook classic trong registry. New Outlook không dùng profile này.")
                    : MaskEmails(string.Join(", ", profiles.ToArray())) +
                      (string.IsNullOrEmpty(defaultProfile)
                          ? string.Empty
                          : string.Format(L(" | Default: {0}",
                                " | Mặc định: {0}"),
                                MaskEmails(defaultProfile)))
            });

            List<string> accounts = OutlookAccountEmails();
            items.Add(new DiagnosticItem
            {
                Component = L("Outlook mail sign-in",
                    "Đăng nhập thư Outlook"),
                Status = accounts.Count == 0
                    ? L("No account found", "Không thấy tài khoản")
                    : string.Format(L("{0} account(s)", "{0} tài khoản"),
                        accounts.Count),
                Severity = accounts.Count == 0 ? 2 : 1,
                // accounts are already masked by
                // OutlookAccountEmails; MaskEmails again is a
                // belt-and-braces guard for every display path.
                Detail = accounts.Count == 0
                    ? L("No mail account email found in classic Outlook profiles or Office identity. New Outlook keeps accounts in the cloud profile.",
                        "Không thấy email tài khoản thư trong profile Outlook classic hay Office identity. New Outlook giữ tài khoản trong profile cloud.")
                    : MaskEmails(string.Join(", ", accounts.ToArray())) +
                      L(". Addresses are masked. Stored passwords are never read or shown; use Check Mail Sign-in for the password-prompt checklist.",
                        ". Địa chỉ đã được che. Không bao giờ đọc hay hiện mật khẩu đã lưu; dùng Kiểm tra đăng nhập mail để xem checklist vòng lặp hỏi mật khẩu.")
            });

            List<string> dataFiles = new List<string>();
            long totalBytes = 0;
            CollectDataFiles(Path.Combine(AppDataLocal, "Microsoft", "Outlook"),
                dataFiles, ref totalBytes);
            CollectDataFiles(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Outlook Files"), dataFiles, ref totalBytes);
            items.Add(new DiagnosticItem
            {
                Component = L("Outlook data files (OST/PST)",
                    "File dữ liệu Outlook (OST/PST)"),
                Status = dataFiles.Count == 0
                    ? L("None found", "Không thấy")
                    : string.Format(L("{0} file(s), {1}",
                        "{0} file, {1}"), dataFiles.Count,
                        FormatBytes(totalBytes)),
                Severity = totalBytes > 40L * 1024 * 1024 * 1024 ? 3 : 0,
                Detail = dataFiles.Count == 0
                    ? L("No OST/PST in the standard locations.",
                        "Không có OST/PST ở vị trí chuẩn.")
                    : MaskEmails(string.Join(Environment.NewLine,
                          dataFiles.ToArray())) +
                      (totalBytes > 40L * 1024 * 1024 * 1024
                          ? Environment.NewLine + L(
                            "Warning: total over 40 GiB; very large OST files are a common cause of Outlook slowness.",
                            "Cảnh báo: tổng trên 40 GiB; file OST rất lớn là nguyên nhân thường gặp khiến Outlook chậm.")
                          : string.Empty)
            });

            List<string> signatures = SignatureNames();
            items.Add(new DiagnosticItem
            {
                Component = L("Outlook signatures (local)",
                    "Chữ ký Outlook (cục bộ)"),
                Status = signatures.Count == 0
                    ? L("None found locally", "Không thấy cục bộ")
                    : string.Format(L("{0} signature(s)", "{0} chữ ký"),
                        signatures.Count),
                Severity = signatures.Count == 0 ? 2 : 1,
                Detail = signatures.Count == 0
                    ? L("No .htm signature in %APPDATA%\\Microsoft\\Signatures. New Outlook stores signatures in the cloud, so there may be nothing local to back up.",
                        "Không có chữ ký .htm trong %APPDATA%\\Microsoft\\Signatures. New Outlook lưu chữ ký trên cloud, nên có thể không có gì cục bộ để backup.")
                    : MaskEmails(string.Join(", ", signatures.ToArray()))
            });
        }

        static void DiagnoseTeams(List<DiagnosticItem> items)
        {
            string classic = Path.Combine(AppDataRoaming, "Microsoft", "Teams");
            bool classicExists = Directory.Exists(classic);
            string newTeams = NewTeamsFolder();
            bool running = IsProcessRunning("Teams") || IsProcessRunning("ms-teams");
            if (!classicExists && newTeams == null)
            {
                items.Add(new DiagnosticItem
                {
                    Component = "Teams",
                    Status = L("Not detected", "Không phát hiện"),
                    Severity = 0,
                    Detail = L("Neither classic Teams data nor the new Teams package folder was found.",
                        "Không thấy dữ liệu Teams classic lẫn thư mục gói new Teams.")
                });
                return;
            }
            List<string> parts = new List<string>();
            if (classicExists)
                parts.Add(string.Format(L("Classic cache data: {0}",
                    "Dữ liệu cache classic: {0}"),
                    FormatBytes(DirectorySize(classic))));
            if (newTeams != null)
                parts.Add(string.Format(L("New Teams data: {0}",
                    "Dữ liệu new Teams: {0}"),
                    FormatBytes(DirectorySize(newTeams))));
            items.Add(new DiagnosticItem
            {
                Component = "Teams",
                Status = running ? L("Running", "Đang chạy")
                    : L("Not running", "Không chạy"),
                Severity = running ? 2 : 1,
                Detail = string.Join(" | ", parts.ToArray()) +
                    (running
                        ? L(" | Close Teams before clearing cache.",
                            " | Đóng Teams trước khi dọn cache.")
                        : string.Empty)
            });
        }

        static void DiagnoseOneDrive(List<DiagnosticItem> items)
        {
            bool running = IsProcessRunning("OneDrive");
            List<string> folders = new List<string>();
            foreach (string account in new[] { "Personal", "Business1", "Business2" })
            {
                string folder = RegistryText(Registry.CurrentUser,
                    @"Software\Microsoft\OneDrive\Accounts\" + account,
                    "UserFolder");
                if (!string.IsNullOrEmpty(folder))
                    folders.Add(account + ": " +
                        MaskEmails(RedactPath(folder)) +
                        (Directory.Exists(folder) ? string.Empty
                            : L(" (missing)", " (thiếu)")));
            }
            items.Add(new DiagnosticItem
            {
                Component = "OneDrive",
                Status = folders.Count == 0
                    ? L("Not configured", "Chưa cấu hình")
                    : (running ? L("Running", "Đang chạy")
                        : L("Not running", "Không chạy")),
                Severity = folders.Count == 0 ? 0 : running ? 1 : 2,
                Detail = folders.Count == 0
                    ? L("No OneDrive account folder in the registry.",
                        "Không có thư mục tài khoản OneDrive trong registry.")
                    : string.Join(Environment.NewLine, folders.ToArray())
            });
        }

        internal static string BuildDiagnosticReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(L("Microsoft 365 diagnostic report",
                "Báo cáo chẩn đoán Microsoft 365"));
            sb.AppendLine(string.Format(L("Machine: {0}", "Máy: {0}"),
                Environment.MachineName));
            sb.AppendLine(string.Format(L("Generated (UTC): {0}",
                "Tạo lúc (UTC): {0}"), DateTime.UtcNow.ToString(
                "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
            sb.AppendLine(L(
                "Note: no mail or document content was read. Email addresses are masked and user profile paths are redacted.",
                "Lưu ý: không đọc nội dung thư hay tài liệu. Địa chỉ email đã che và đường dẫn profile đã ẩn."));
            sb.AppendLine();
            foreach (DiagnosticItem item in Diagnose())
            {
                // Mask again at the report boundary: the exported
                // file must never carry a full address, whatever a
                // future diagnostic detail contains.
                sb.AppendLine(MaskEmails(
                    "[" + item.Component + "] " + item.Status));
                sb.AppendLine(MaskEmails(item.Detail));
                sb.AppendLine();
            }
            return sb.ToString();
        }

        // ---------- signature + rules backup / restore ----------

        // Rules backup without automating Outlook: the user exports a
        // .rwz file in Outlook themselves and picks it here; this code
        // only packs that file next to the signatures. No COM, no MAPI,
        // no reading of mailbox data.
        internal static Result BackupSignaturesAndRules(string zipPath,
            string rulesFilePath)
        {
            if (string.IsNullOrWhiteSpace(zipPath))
                return Result.Failure(L("No destination file chosen.",
                    "Chưa chọn file đích."));
            bool includeRules = !string.IsNullOrWhiteSpace(rulesFilePath);
            if (includeRules && !File.Exists(rulesFilePath))
                return Result.Failure(string.Format(L(
                    "Rules file not found: {0}",
                    "Không thấy file rules: {0}"),
                    MaskEmails(rulesFilePath)));
            List<string> signatureFiles = SignatureFiles();
            if (signatureFiles.Count == 0 && !includeRules)
            {
                return Result.Failure(L(
                    "Nothing to back up: no local signature files found and no exported rules (.rwz) file was chosen. New Outlook keeps signatures and rules in the cloud.",
                    "Không có gì để backup: không thấy file chữ ký cục bộ và chưa chọn file rules (.rwz) đã export. New Outlook giữ chữ ký và rules trên cloud."));
            }

            try
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(zipPath));
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                JArray manifestFiles = new JArray();
                using (FileStream stream = new FileStream(zipPath, FileMode.Create,
                    FileAccess.Write, FileShare.None))
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (string file in signatureFiles)
                    {
                        string relative = RelativePath(SignaturesFolder, file);
                        string entryName = "Signatures/" +
                            relative.Replace('\\', '/');
                        AddFileToZip(zip, file, entryName);
                        manifestFiles.Add(new JObject
                        {
                            ["entry"] = entryName,
                            ["sha256"] = Sha256Hex(file),
                            ["bytes"] = new FileInfo(file).Length
                        });
                    }
                    if (includeRules)
                    {
                        AddFileToZip(zip, rulesFilePath, "rules.rwz");
                        manifestFiles.Add(new JObject
                        {
                            ["entry"] = "rules.rwz",
                            ["sha256"] = Sha256Hex(rulesFilePath),
                            ["bytes"] = new FileInfo(rulesFilePath).Length
                        });
                    }
                    AddTextToZip(zip, "README.txt",
                        "Outlook signature + rules backup\r\n" +
                        "Created (UTC): " + DateTime.UtcNow.ToString(
                            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                        "\r\nMachine: " + Environment.MachineName + "\r\n\r\n" +
                        "Signatures: restore with AIO Tools IT Helpdesk > " +
                        "Microsoft 365 Repair > Restore Signatures, or copy " +
                        "the Signatures folder content to " +
                        "%APPDATA%\\Microsoft\\Signatures.\r\n" +
                        "Rules: " + (includeRules
                            ? "rules.rwz was exported by the user in Outlook. " +
                              "Import it in Outlook: File > Manage Rules " +
                              "& Alerts > Options > Import Rules.\r\n"
                            : "no rules file was included. Export one in " +
                              "Outlook: File > Manage Rules & Alerts > " +
                              "Options > Export Rules.\r\n") +
                        "Exchange/Microsoft 365 rules mostly live " +
                        "server-side with the mailbox and follow the " +
                        "account.\r\n");
                    JObject manifest = new JObject
                    {
                        ["schema"] = "aio.outlook-backup",
                        ["schemaVersion"] = 2,
                        ["createdUtc"] = DateTime.UtcNow.ToString(
                            "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                        ["machineName"] = Environment.MachineName,
                        ["signatureFileCount"] = signatureFiles.Count,
                        ["rulesFileIncluded"] = includeRules,
                        ["files"] = manifestFiles
                    };
                    AddTextToZip(zip, "manifest.json",
                        manifest.ToString(Formatting.Indented));
                }
                AuditChainHelper.Append("M365BackupSignaturesRules",
                    "signatureFiles=" + signatureFiles.Count +
                    " rulesFile=" + (includeRules ? "yes" : "no"));
                return Result.Success(
                    string.Format(L("Backup written to {0}",
                        "Đã ghi backup vào {0}"), MaskEmails(zipPath)) +
                    Environment.NewLine +
                    string.Format(L("Signature files: {0}",
                        "File chữ ký: {0}"), signatureFiles.Count) +
                    Environment.NewLine +
                    (includeRules
                        ? L("Rules file packed as rules.rwz.",
                            "File rules đã đóng gói thành rules.rwz.")
                        : L("No rules file included. Export .rwz in Outlook and run backup again to include it.",
                            "Chưa kèm file rules. Export .rwz trong Outlook rồi backup lại để kèm theo.")));
            }
            catch (Exception ex)
            {
                return Result.Failure(string.Format(L(
                    "Backup failed: {0}", "Backup thất bại: {0}"),
                    MaskEmails(ex.Message)));
            }
        }

        internal static Result RestoreSignatures(string zipPath)
        {
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
                return Result.Failure(L("Backup file not found.",
                    "Không thấy file backup."));
            try
            {
                List<KeyValuePair<string, byte[]>> entries =
                    new List<KeyValuePair<string, byte[]>>();
                using (FileStream stream = new FileStream(zipPath, FileMode.Open,
                    FileAccess.Read, FileShare.Read))
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string name = entry.FullName.Replace('\\', '/');
                        if (!name.StartsWith("Signatures/",
                                StringComparison.OrdinalIgnoreCase))
                            continue;
                        string relative = name.Substring("Signatures/".Length);
                        if (relative.Length == 0 || relative.EndsWith("/"))
                            continue;
                        // Zip-slip guard: never write outside the
                        // signatures folder, whatever the package claims.
                        string destination = Path.GetFullPath(Path.Combine(
                            SignaturesFolder,
                            relative.Replace('/', Path.DirectorySeparatorChar)));
                        string root = Path.GetFullPath(SignaturesFolder) +
                            Path.DirectorySeparatorChar;
                        if (!destination.StartsWith(root,
                                StringComparison.OrdinalIgnoreCase))
                            return Result.Failure(string.Format(L(
                                "Backup package contains an unsafe path: {0}. Restore refused.",
                                "Gói backup chứa đường dẫn không an toàn: {0}. Đã từ chối khôi phục."),
                                entry.FullName));
                        using (Stream entryStream = entry.Open())
                        using (MemoryStream memory = new MemoryStream())
                        {
                            entryStream.CopyTo(memory);
                            entries.Add(new KeyValuePair<string, byte[]>(
                                destination, memory.ToArray()));
                        }
                    }
                }
                if (entries.Count == 0)
                    return Result.Failure(L(
                        "This package contains no signature files under Signatures/. Nothing was changed.",
                        "Gói này không chứa file chữ ký trong Signatures/. Chưa thay đổi gì."));

                string backupNote = string.Empty;
                if (Directory.Exists(SignaturesFolder) &&
                    Directory.GetFiles(SignaturesFolder, "*",
                        SearchOption.AllDirectories).Length > 0)
                {
                    string backupFolder = SignaturesFolder + ".bak-" +
                        DateTime.Now.ToString("yyyyMMdd-HHmmss",
                            CultureInfo.InvariantCulture);
                    Directory.Move(SignaturesFolder, backupFolder);
                    backupNote = string.Format(L(
                        "Previous signatures kept at {0}",
                        "Chữ ký cũ được giữ tại {0}"),
                        MaskEmails(RedactPath(backupFolder))) +
                        Environment.NewLine;
                }
                Directory.CreateDirectory(SignaturesFolder);
                foreach (KeyValuePair<string, byte[]> entry in entries)
                {
                    string dir = Path.GetDirectoryName(entry.Key);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllBytes(entry.Key, entry.Value);
                }
                AuditChainHelper.Append("M365RestoreSignatures",
                    "files=" + entries.Count);
                return Result.Success(
                    string.Format(L(
                        "Restored {0} signature file(s) to %APPDATA%\\Microsoft\\Signatures.",
                        "Đã khôi phục {0} file chữ ký vào %APPDATA%\\Microsoft\\Signatures."),
                        entries.Count) + Environment.NewLine +
                    backupNote + L(
                    "Restart classic Outlook, then pick the signature in File > Options > Mail > Signatures if it is not selected automatically.",
                    "Khởi động lại Outlook classic, rồi chọn chữ ký trong File > Options > Mail > Signatures nếu chưa tự chọn."));
            }
            catch (Exception ex)
            {
                return Result.Failure(string.Format(L(
                    "Restore failed: {0}", "Khôi phục thất bại: {0}"),
                    MaskEmails(ex.Message)));
            }
        }

        // Guidance only. This module never automates Outlook or reads
        // mailbox rules itself; the user exports/imports .rwz in
        // Outlook, which keeps the feature transparent to endpoint
        // protection and to the user.
        internal static Result RulesGuidance()
        {
            return Result.Success(
                L("Outlook rules are exported and imported inside Outlook:",
                  "Rules Outlook được export/import ngay trong Outlook:") +
                Environment.NewLine + L(
                "Export: File > Manage Rules & Alerts > Options > Export Rules, save the .rwz file.",
                "Export: File > Manage Rules & Alerts > Options > Export Rules, lưu file .rwz.") +
                Environment.NewLine + L(
                "Then run Backup Signatures + Rules here and choose that .rwz file to pack it with the signatures.",
                "Rồi chạy Backup chữ ký + rules tại đây và chọn file .rwz đó để đóng gói cùng chữ ký.") +
                Environment.NewLine + L(
                "Import: File > Manage Rules & Alerts > Options > Import Rules.",
                "Import: File > Manage Rules & Alerts > Options > Import Rules.") +
                Environment.NewLine + L(
                "Note: Exchange/Microsoft 365 rules mostly live server-side with the mailbox and follow the account to a new PC automatically.",
                "Lưu ý: rules Exchange/Microsoft 365 phần lớn nằm phía server theo hộp thư và tự theo tài khoản sang máy mới."));
        }

        // ---------- Teams cache (rename to backup, restorable) ----------

        static readonly string[] TeamsCacheFolders =
        {
            "Cache", "Code Cache", "GPUCache", "blob_storage",
            "databases", "IndexedDB", "Local Storage", "tmp"
        };

        internal static Result ClearTeamsCache()
        {
            if (IsProcessRunning("Teams") || IsProcessRunning("ms-teams"))
                return Result.Failure(L(
                    "Teams is still running. Close Teams completely (including the tray icon), then try again. Nothing was changed.",
                    "Teams vẫn đang chạy. Đóng hẳn Teams (kể cả biểu tượng khay hệ thống), rồi thử lại. Chưa thay đổi gì."));
            string classic = Path.Combine(AppDataRoaming, "Microsoft", "Teams");
            if (!Directory.Exists(classic))
                return Result.Failure(L(
                    "Classic Teams data folder not found. New Teams cache lives in its app package and is reset through Windows Settings > Apps > Microsoft Teams > Advanced options > Reset. Nothing was changed.",
                    "Không thấy thư mục dữ liệu Teams classic. Cache new Teams nằm trong gói ứng dụng và reset qua Windows Settings > Apps > Microsoft Teams > Advanced options > Reset. Chưa thay đổi gì."));
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture);
            List<string> renamed = new List<string>();
            List<string> failed = new List<string>();
            foreach (string name in TeamsCacheFolders)
            {
                string source = Path.Combine(classic, name);
                if (!Directory.Exists(source)) continue;
                try
                {
                    Directory.Move(source, source + ".bak-" + stamp);
                    renamed.Add(name);
                }
                catch (Exception ex)
                {
                    failed.Add(name + " (" + ex.Message + ")");
                }
            }
            AuditChainHelper.Append("M365ClearTeamsCache",
                "renamed=" + renamed.Count + " failed=" + failed.Count);
            if (renamed.Count == 0)
                return Result.Failure(L(
                    "No Teams cache folders were renamed.",
                    "Không thư mục cache Teams nào được đổi tên.") +
                    (failed.Count > 0
                        ? string.Format(L(" Failed: {0}",
                            " Thất bại: {0}"),
                            string.Join(", ", failed.ToArray()))
                        : L(" Cache may already be empty.",
                            " Cache có thể đã trống.")));
            return Result.Success(
                string.Format(L(
                    "Teams cache moved aside (not deleted): {0}",
                    "Cache Teams đã dời sang một bên (không xóa): {0}"),
                    string.Join(", ", renamed.ToArray())) +
                Environment.NewLine +
                string.Format(L("Backup suffix: .bak-{0}",
                    "Hậu tố backup: .bak-{0}"), stamp) +
                Environment.NewLine +
                (failed.Count > 0
                    ? string.Format(L("Could not rename: {0}",
                        "Không đổi tên được: {0}"),
                        string.Join(", ", failed.ToArray())) +
                      Environment.NewLine
                    : string.Empty) + L(
                "Start Teams and sign in again if asked. Use Restore Teams Cache if something looks wrong.",
                "Mở Teams và đăng nhập lại nếu được hỏi. Dùng Khôi phục cache Teams nếu có gì bất thường."));
        }

        internal static Result RestoreTeamsCache()
        {
            if (IsProcessRunning("Teams") || IsProcessRunning("ms-teams"))
                return Result.Failure(L(
                    "Teams is still running. Close Teams completely first. Nothing was changed.",
                    "Teams vẫn đang chạy. Đóng hẳn Teams trước. Chưa thay đổi gì."));
            string classic = Path.Combine(AppDataRoaming, "Microsoft", "Teams");
            if (!Directory.Exists(classic))
                return Result.Failure(L(
                    "Classic Teams data folder not found.",
                    "Không thấy thư mục dữ liệu Teams classic."));
            List<string> restored = new List<string>();
            foreach (string name in TeamsCacheFolders)
            {
                string latest = LatestBackupFolder(classic, name);
                if (latest == null) continue;
                string target = Path.Combine(classic, name);
                try
                {
                    if (Directory.Exists(target))
                    {
                        string aside = target + ".replaced-" +
                            DateTime.Now.ToString("yyyyMMdd-HHmmss",
                                CultureInfo.InvariantCulture);
                        Directory.Move(target, aside);
                    }
                    Directory.Move(latest, target);
                    restored.Add(name);
                }
                catch
                {
                    // Keep going with the other folders; the summary
                    // below reports exactly what came back.
                }
            }
            AuditChainHelper.Append("M365RestoreTeamsCache",
                "restored=" + restored.Count);
            return restored.Count == 0
                ? Result.Failure(L(
                    "No Teams cache backup (.bak-*) found to restore.",
                    "Không thấy bản backup cache Teams (.bak-*) để khôi phục."))
                : Result.Success(string.Format(L(
                    "Restored Teams cache folder(s): {0}",
                    "Đã khôi phục thư mục cache Teams: {0}"),
                    string.Join(", ", restored.ToArray())));
        }

        internal static string LatestBackupFolder(string parent, string name)
        {
            string latest = null;
            try
            {
                foreach (string dir in Directory.GetDirectories(
                    parent, name + ".bak-*"))
                {
                    if (latest == null ||
                        string.Compare(dir, latest,
                            StringComparison.OrdinalIgnoreCase) > 0)
                        latest = dir;
                }
            }
            catch
            {
                return null;
            }
            return latest;
        }

        // ---------- open Windows/Office dialogs ----------

        internal static Result CheckMailSignIn()
        {
            // Accounts come back masked from OutlookAccountEmails;
            // profiles are masked here too. No password, token or
            // mail content is read anywhere in this check.
            List<string> accounts = OutlookAccountEmails();
            List<string> profiles = OutlookProfiles();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(L("Outlook mail sign-in check",
                "Kiểm tra đăng nhập thư Outlook"));
            sb.AppendLine(string.Format(L("Profiles: {0}",
                "Profile: {0}"), profiles.Count == 0
                ? L("none found (classic Outlook)",
                    "không thấy (Outlook classic)")
                : MaskEmails(string.Join(", ", profiles.ToArray()))));
            sb.AppendLine(string.Format(L("Accounts (masked): {0}",
                "Tài khoản (đã che): {0}"), accounts.Count == 0
                ? L("none found in profile/Office identity",
                    "không thấy trong profile/Office identity")
                : string.Join(", ", accounts.ToArray())));
            sb.AppendLine();
            sb.AppendLine(L(
                "Stored passwords are not read or displayed. Modern Microsoft 365 sign-in uses OAuth/MFA tokens, so there is often no reusable mail password on the PC to check, and typing the password into a checker would not prove Outlook can sign in.",
                "Không đọc hay hiển thị mật khẩu đã lưu. Đăng nhập Microsoft 365 hiện đại dùng token OAuth/MFA, nên thường không có mật khẩu thư dùng lại được trên máy để kiểm tra, và gõ mật khẩu vào công cụ kiểm tra cũng không chứng minh Outlook đăng nhập được."));
            sb.AppendLine();
            sb.AppendLine(L("If Outlook keeps asking for the password:",
                "Nếu Outlook cứ hỏi mật khẩu:"));
            sb.AppendLine(L(
                "1. Confirm the same account signs in at outlook.office.com, including MFA.",
                "1. Xác nhận cùng tài khoản đăng nhập được tại outlook.office.com, gồm MFA."));
            sb.AppendLine(L(
                "2. Open Credential Manager and remove stale MicrosoftOffice / Outlook / MS.Outlook entries for that account, then restart Outlook and sign in once.",
                "2. Mở Credential Manager và xóa mục MicrosoftOffice / Outlook / MS.Outlook cũ của tài khoản đó, rồi khởi động lại Outlook và đăng nhập một lần."));
            sb.AppendLine(L(
                "3. In Outlook: File > Account Settings > check the account; for Exchange/M365 it should use modern authentication, not an app password.",
                "3. Trong Outlook: File > Account Settings > kiểm tra tài khoản; với Exchange/M365 nên dùng xác thực hiện đại, không dùng app password."));
            sb.AppendLine(L(
                "4. Ctrl+right-click the Outlook tray icon > Connection Status to see whether it is Connected, Disconnected or Needs Password.",
                "4. Ctrl+chuột phải biểu tượng Outlook ở khay hệ thống > Connection Status để xem Connected, Disconnected hay Needs Password."));
            sb.AppendLine(L(
                "5. If only this PC fails, create a new Outlook profile from Mail Profiles and test before deleting the old one.",
                "5. Nếu chỉ máy này lỗi, tạo profile Outlook mới từ Mail Profiles và test trước khi xóa profile cũ."));
            return Result.Success(sb.ToString());
        }

        internal static Result OpenCredentialManager()
        {
            return OpenExternal("control.exe",
                "/name Microsoft.CredentialManager", L(
                "Opened Windows Credential Manager. Under Windows Credentials, look for MicrosoftOffice / Outlook / MS.Outlook entries. Remove only stale entries for the affected account, then restart Outlook.",
                "Đã mở Windows Credential Manager. Trong Windows Credentials, tìm mục MicrosoftOffice / Outlook / MS.Outlook. Chỉ xóa mục cũ của tài khoản bị lỗi, rồi khởi động lại Outlook."));
        }

        // Returns MASKED addresses only (p***@example.com). The
        // full address exists only transiently during the registry
        // scan and is never returned, displayed, reported or logged.
        static List<string> OutlookAccountEmails()
        {
            List<string> emails = new List<string>();
            foreach (string version in new[] { "16.0", "15.0" })
            {
                CollectEmailsFromRegistry(
                    @"Software\Microsoft\Office\" + version +
                    @"\Outlook\Profiles", emails, 0);
                CollectEmailsFromRegistry(
                    @"Software\Microsoft\Office\" + version +
                    @"\Common\Identity\Identities", emails, 0);
            }
            List<string> masked = new List<string>();
            foreach (string email in emails)
            {
                string value = MaskEmail(email);
                if (!masked.Contains(value)) masked.Add(value);
            }
            masked.Sort(StringComparer.OrdinalIgnoreCase);
            return masked;
        }

        static void CollectEmailsFromRegistry(string path,
            List<string> emails, int depth)
        {
            if (depth > 5) return;
            try
            {
                using (RegistryKey key =
                    Registry.CurrentUser.OpenSubKey(path))
                {
                    if (key == null) return;
                    foreach (string valueName in key.GetValueNames())
                    {
                        object value = key.GetValue(valueName);
                        string text = value as string;
                        byte[] bytes = value as byte[];
                        if (text == null && bytes != null)
                        {
                            text = Encoding.Unicode.GetString(bytes) +
                                " " + Encoding.ASCII.GetString(bytes);
                        }
                        if (string.IsNullOrEmpty(text)) continue;
                        foreach (Match match in Regex.Matches(text,
                            @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+" +
                            @"\.[A-Za-z]{2,}"))
                        {
                            string email = match.Value.Trim();
                            if (!emails.Exists(e => string.Equals(e,
                                    email,
                                    StringComparison.OrdinalIgnoreCase)))
                                emails.Add(email);
                        }
                    }
                    foreach (string sub in key.GetSubKeyNames())
                        CollectEmailsFromRegistry(path + "\\" + sub,
                            emails, depth + 1);
                }
            }
            catch
            {
                // Best-effort diagnostics; never fail the scan.
            }
        }

        internal static Result OpenMailProfiles()
        {
            return OpenExternal("control.exe", "mlcfg32.cpl", L(
                "Opened the Mail (Outlook profile) dialog. If it does not appear, classic Outlook may not be installed.",
                "Đã mở hộp thoại Mail (profile Outlook). Nếu không hiện, có thể chưa cài Outlook classic."));
        }

        internal static Result OpenOfficeRepair()
        {
            return OpenExternal("control.exe", "appwiz.cpl", L(
                "Opened Programs and Features. Select Microsoft 365 / Office > Change > Quick Repair first; Online Repair reinstalls and takes longer.",
                "Đã mở Programs and Features. Chọn Microsoft 365 / Office > Change > Quick Repair trước; Online Repair cài lại và lâu hơn."));
        }

        static Result OpenExternal(string fileName, string arguments,
            string successMessage)
        {
            try
            {
                Process.Start(new ProcessStartInfo(fileName, arguments)
                {
                    UseShellExecute = true
                });
                return Result.Success(successMessage);
            }
            catch (Exception ex)
            {
                return Result.Failure(string.Format(L(
                    "Could not open {0} {1}: {2}",
                    "Không mở được {0} {1}: {2}"),
                    fileName, arguments, ex.Message));
            }
        }

        // ---------- internals ----------

        static List<string> OutlookProfiles()
        {
            List<string> profiles = new List<string>();
            foreach (string version in new[] { "16.0", "15.0" })
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Office\" + version +
                        @"\Outlook\Profiles"))
                    {
                        if (key == null) continue;
                        foreach (string name in key.GetSubKeyNames())
                            if (!profiles.Contains(name)) profiles.Add(name);
                    }
                }
                catch
                {
                    // Registry access is best-effort diagnostics.
                }
            }
            return profiles;
        }

        static List<string> SignatureNames()
        {
            List<string> names = new List<string>();
            try
            {
                if (!Directory.Exists(SignaturesFolder)) return names;
                foreach (string file in Directory.GetFiles(
                    SignaturesFolder, "*.htm"))
                    names.Add(Path.GetFileNameWithoutExtension(file));
            }
            catch
            {
                // Best-effort diagnostics.
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        static List<string> SignatureFiles()
        {
            List<string> files = new List<string>();
            try
            {
                if (!Directory.Exists(SignaturesFolder)) return files;
                files.AddRange(Directory.GetFiles(SignaturesFolder, "*",
                    SearchOption.AllDirectories));
            }
            catch
            {
                return new List<string>();
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        static void CollectDataFiles(string folder, List<string> results,
            ref long totalBytes)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                foreach (string pattern in new[] { "*.ost", "*.pst" })
                {
                    foreach (string file in Directory.GetFiles(folder, pattern))
                    {
                        long size = 0;
                        try { size = new FileInfo(file).Length; } catch { }
                        totalBytes += size;
                        results.Add(MaskEmails(RedactPath(file)) +
                            " (" + FormatBytes(size) + ")");
                    }
                }
            }
            catch
            {
                // Best-effort diagnostics.
            }
        }

        static string NewTeamsFolder()
        {
            try
            {
                string packages = Path.Combine(AppDataLocal, "Packages");
                if (!Directory.Exists(packages)) return null;
                foreach (string dir in Directory.GetDirectories(
                    packages, "MSTeams_*"))
                    return dir;
            }
            catch
            {
                return null;
            }
            return null;
        }

        static bool IsProcessRunning(string name)
        {
            try
            {
                Process[] processes = Process.GetProcessesByName(name);
                bool running = processes.Length > 0;
                foreach (Process process in processes) process.Dispose();
                return running;
            }
            catch
            {
                return false;
            }
        }

        static long DirectorySize(string folder)
        {
            long total = 0;
            try
            {
                foreach (string file in Directory.GetFiles(folder, "*",
                    SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(file).Length; } catch { }
                }
            }
            catch
            {
                // Locked/unreadable files make the size a lower bound;
                // diagnostics wording already treats it as data size.
            }
            return total;
        }

        static string RegistryText(RegistryKey root, string path, string name)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(path))
                {
                    if (key == null) return string.Empty;
                    object value = key.GetValue(name);
                    return value == null ? string.Empty : value.ToString().Trim();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        static string ChannelName(string channelUrl)
        {
            if (string.IsNullOrEmpty(channelUrl))
                return L("unknown", "không rõ");
            if (channelUrl.IndexOf("492350f6", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Current";
            if (channelUrl.IndexOf("55338b82", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Monthly Enterprise";
            if (channelUrl.IndexOf("7ffbc6bf", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Semi-Annual Enterprise";
            if (channelUrl.IndexOf("5445d1f5", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Beta";
            if (channelUrl.IndexOf("b8f9b850", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Current (Preview)";
            return channelUrl;
        }

        static void AddFileToZip(ZipArchive zip, string file, string entryName)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryName,
                CompressionLevel.Optimal);
            using (Stream entryStream = entry.Open())
            using (FileStream fileStream = new FileStream(file, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite))
            {
                fileStream.CopyTo(entryStream);
            }
        }

        static void AddTextToZip(ZipArchive zip, string entryName, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryName,
                CompressionLevel.Optimal);
            using (Stream entryStream = entry.Open())
            using (StreamWriter writer = new StreamWriter(entryStream,
                new UTF8Encoding(false)))
            {
                writer.Write(text);
            }
        }

        internal static string RelativePath(string root, string file)
        {
            string fullRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string fullFile = Path.GetFullPath(file);
            return fullFile.StartsWith(fullRoot,
                    StringComparison.OrdinalIgnoreCase)
                ? fullFile.Substring(fullRoot.Length)
                : Path.GetFileName(file);
        }

        static string Sha256Hex(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(file, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static string RedactPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string user = Environment.UserName;
            if (!string.IsNullOrEmpty(user))
                path = path.Replace("\\" + user + "\\", "\\<user>\\");
            return path;
        }

        static string ValueOr(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        internal static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "N/A";
            string[] units = { "B", "KiB", "MiB", "GiB", "TiB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            return value.ToString(unit == 0 ? "0" : "0.0",
                CultureInfo.InvariantCulture) + " " + units[unit];
        }

    }
}
