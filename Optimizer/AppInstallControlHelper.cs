using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// App Install Control (1.1): stop unapproved software installs with
    /// built-in Windows policy, in layers an admin can roll back.
    ///
    /// Honesty rules:
    /// - Real enforcement needs standard (non-admin) user accounts.
    ///   A local administrator can undo any of this; the diagnostics
    ///   say so instead of pretending otherwise.
    /// - MSI/Store/winget toggles write documented machine policy
    ///   values and read them back to verify. Previous values are
    ///   backed up first and can be restored.
    /// - AppLocker is exported as an AuditOnly policy file for IT to
    ///   review and import. This module never enforces AppLocker by
    ///   itself: a wrong allowlist can lock out legitimate apps.
    /// </summary>
    internal static class AppInstallControlHelper {
        internal sealed class DiagnosticItem {
            public string Component { get; set; } = string.Empty;
            public string Status { get; set; } = string.Empty;
            public string Detail { get; set; } = string.Empty;
            // 0 neutral, 1 ok/allowed, 2 warning, 3 blocked/bad.
            // Panel colors by severity, not English status words.
            public int Severity { get; set; }
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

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

        const string InstallerPolicy =
            @"SOFTWARE\Policies\Microsoft\Windows\Installer";
        const string StorePolicy =
            @"SOFTWARE\Policies\Microsoft\WindowsStore";
        const string AppInstallerPolicy =
            @"SOFTWARE\Policies\Microsoft\Windows\AppInstaller";
        const string AppxPolicy =
            @"SOFTWARE\Policies\Microsoft\Windows\Appx";
        const string SystemPolicy =
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        const string AppLockerPolicy =
            @"SOFTWARE\Policies\Microsoft\Windows\SrpV2";
        const string WindowsUpdatePolicy =
            @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        const string WindowsUpdateAuPolicy =
            @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";

        static string BackupFile
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.CommonApplicationData),
                    "AIO Tools IT Helpdesk",
                    "install-control-backup.json");
            }
        }

        internal static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal =
                        new WindowsPrincipal(identity);
                    return principal.IsInRole(
                        WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        // ---------- diagnostics (read-only) ----------

        internal static List<DiagnosticItem> Diagnose()
        {
            List<DiagnosticItem> items = new List<DiagnosticItem>();
            string edition = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion",
                "EditionID");
            string product = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion",
                "ProductName");
            bool admin = IsAdministrator();
            items.Add(new DiagnosticItem
            {
                Component = L("Windows edition / account",
                    "Phiên bản Windows / tài khoản"),
                Status = (string.IsNullOrEmpty(product)
                        ? L("Unknown edition", "Không rõ phiên bản")
                        : product) +
                    (admin ? L(" | running as administrator",
                                " | đang chạy quyền quản trị")
                           : L(" | not elevated",
                                " | chưa nâng quyền")),
                Severity = admin ? 2 : 0,
                Detail = string.Format(L(
                    "EditionID: {0}. Install control only holds for standard user accounts; a local administrator can undo any policy here and install anyway. Give daily users standard accounts and keep a separate admin account for approved installs.",
                    "EditionID: {0}. Kiểm soát cài đặt chỉ giữ được với tài khoản thường; quản trị viên cục bộ có thể gỡ mọi policy tại đây và vẫn cài được. Hãy cho user hằng ngày tài khoản thường và giữ tài khoản admin riêng cho cài đặt được duyệt."),
                    string.IsNullOrEmpty(edition)
                        ? L("unknown", "không rõ") : edition)
            });

            int? enableLua = RegistryDword(Registry.LocalMachine,
                SystemPolicy, "EnableLUA");
            int? consent = RegistryDword(Registry.LocalMachine,
                SystemPolicy, "ConsentPromptBehaviorAdmin");
            items.Add(new DiagnosticItem
            {
                Component = "UAC",
                Status = enableLua == 0
                    ? L("DISABLED", "ĐÃ TẮT") : L("Enabled", "Đang bật"),
                Severity = enableLua == 0 ? 3 : 1,
                Detail = enableLua == 0
                    ? L("EnableLUA=0 turns UAC off; admin approval prompts cannot protect installs. Re-enable UAC first.",
                        "EnableLUA=0 tắt UAC; lời nhắc phê duyệt admin không bảo vệ được cài đặt. Bật lại UAC trước.")
                    : string.Format(L(
                        "EnableLUA={0}, ConsentPromptBehaviorAdmin={1} (5 = prompt for consent on the secure desktop for non-Windows binaries).",
                        "EnableLUA={0}, ConsentPromptBehaviorAdmin={1} (5 = hỏi đồng ý trên secure desktop với file thực thi ngoài Windows)."),
                        Text(enableLua), Text(consent))
            });

            int? disableMsi = RegistryDword(Registry.LocalMachine,
                InstallerPolicy, "DisableMSI");
            int? disableUserInstalls = RegistryDword(Registry.LocalMachine,
                InstallerPolicy, "DisableUserInstalls");
            items.Add(new DiagnosticItem
            {
                Component = "Windows Installer (MSI)",
                Status = MsiStatus(disableMsi),
                Severity = disableMsi == 1 || disableMsi == 2 ? 3 : 1,
                Detail = string.Format(L(
                    "DisableMSI={0} (0/absent = allowed, 1 = unmanaged blocked, 2 = all blocked including repair), DisableUserInstalls={1}. MSI policy does not block .exe installers, portable apps or Store apps.",
                    "DisableMSI={0} (0/không có = cho phép, 1 = chặn chưa duyệt, 2 = chặn tất cả kể cả sửa chữa), DisableUserInstalls={1}. Policy MSI không chặn installer .exe, app portable hay app Store."),
                    Text(disableMsi), Text(disableUserInstalls))
            });

            int? removeStore = RegistryDword(Registry.LocalMachine,
                StorePolicy, "RemoveWindowsStore");
            bool storePolicySupported =
                edition.IndexOf("Enterprise",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                edition.IndexOf("Education",
                    StringComparison.OrdinalIgnoreCase) >= 0;
            items.Add(new DiagnosticItem
            {
                Component = "Microsoft Store",
                Status = removeStore == 1
                    ? (storePolicySupported
                        ? L("Blocked", "Đã chặn")
                        : L("Policy set, edition may ignore it",
                            "Đã đặt policy, phiên bản này có thể bỏ qua"))
                    : L("Allowed", "Được phép"),
                Severity = removeStore == 1
                    ? (storePolicySupported ? 3 : 2) : 1,
                Detail = string.Format(L(
                    "RemoveWindowsStore={0}. Microsoft only enforces the Turn off the Store policy on Enterprise/Education; on Pro/Home the value can be set yet the Store still opens for everyone, including administrators. On Pro, block the Store with an AppLocker packaged-app deny rule instead, and sign out or restart after changing Store policy.",
                    "RemoveWindowsStore={0}. Microsoft chỉ ép policy tắt Store trên Enterprise/Education; trên Pro/Home đặt giá trị rồi Store vẫn mở cho mọi người, kể cả quản trị viên. Trên Pro, hãy chặn Store bằng rule AppLocker từ chối app đóng gói, và đăng xuất hoặc khởi động lại sau khi đổi policy Store."),
                    Text(removeStore))
            });

            int? enableAppInstaller = RegistryDword(Registry.LocalMachine,
                AppInstallerPolicy, "EnableAppInstaller");
            items.Add(new DiagnosticItem
            {
                Component = "winget / App Installer",
                Status = enableAppInstaller == 0
                    ? L("Blocked", "Đã chặn") : L("Allowed", "Được phép"),
                Severity = enableAppInstaller == 0 ? 3 : 1,
                Detail = string.Format(L(
                    "EnableAppInstaller={0} (0 = blocked). Without this, standard users can install many apps per-user with winget.",
                    "EnableAppInstaller={0} (0 = đã chặn). Không chặn, user thường cài được nhiều app theo user bằng winget."),
                    Text(enableAppInstaller))
            });

            int? blockNonAdmin = RegistryDword(Registry.LocalMachine,
                AppxPolicy, "BlockNonAdminUserInstall");
            items.Add(new DiagnosticItem
            {
                Component = L("Packaged apps (MSIX/AppX)",
                    "App đóng gói (MSIX/AppX)"),
                Status = blockNonAdmin == 1
                    ? L("Non-admin install blocked",
                        "Đã chặn user thường cài")
                    : L("Allowed", "Được phép"),
                Severity = blockNonAdmin == 1 ? 3 : 1,
                Detail = string.Format(L(
                    "BlockNonAdminUserInstall={0} under the Appx policy key.",
                    "BlockNonAdminUserInstall={0} trong khóa policy Appx."),
                    Text(blockNonAdmin))
            });

            items.Add(DiagnoseWindowsUpdate());
            items.Add(DiagnoseAppLocker());
            return items;
        }

        static DiagnosticItem DiagnoseWindowsUpdate()
        {
            int? noAutoUpdate = RegistryDword(Registry.LocalMachine,
                WindowsUpdateAuPolicy, "NoAutoUpdate");
            int? disableAccess = RegistryDword(Registry.LocalMachine,
                WindowsUpdatePolicy, "DisableWindowsUpdateAccess");
            int? disableUx = RegistryDword(Registry.LocalMachine,
                WindowsUpdatePolicy, "SetDisableUXWUAccess");
            bool blocked = noAutoUpdate == 1 || disableAccess == 1 ||
                disableUx == 1;
            bool rebootPending = RegistryKeyExists(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion" +
                @"\Component Based Servicing\RebootPending") ||
                RegistryKeyExists(Registry.LocalMachine,
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion" +
                    @"\WindowsUpdate\Auto Update\RebootRequired");
            return new DiagnosticItem
            {
                Component = "Windows Update",
                Status = (blocked
                        ? L("Blocked by policy", "Bị chặn bởi policy")
                        : L("Allowed", "Được phép")) +
                    (rebootPending
                        ? L(" | restart pending", " | chờ khởi động lại")
                        : string.Empty),
                Severity = blocked ? 3 : rebootPending ? 2 : 1,
                Detail = "NoAutoUpdate=" + Text(noAutoUpdate) +
                    ", DisableWindowsUpdateAccess=" + Text(disableAccess) +
                    ", SetDisableUXWUAccess=" + Text(disableUx) +
                    string.Format(L(
                        ". Services: wuauserv {0}, UsoSvc {1}. This app only diagnoses Windows Update; it never blocks updates, because a forgotten block misses security patches. Domain WSUS policy can override these local values.",
                        ". Dịch vụ: wuauserv {0}, UsoSvc {1}. App này chỉ chẩn đoán Windows Update; không bao giờ chặn cập nhật, vì chặn rồi quên sẽ lỡ vá bảo mật. Policy WSUS của domain có thể ghi đè các giá trị cục bộ này."),
                        ServiceState("wuauserv"), ServiceState("UsoSvc"))
            };
        }

        static bool RegistryKeyExists(RegistryKey root, string path)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(path))
                    return key != null;
            }
            catch
            {
                return false;
            }
        }

        static string ServiceState(string name)
        {
            try
            {
                using (ServiceController controller =
                    new ServiceController(name))
                    return controller.Status + "/" + controller.StartType;
            }
            catch
            {
                return L("unknown", "không rõ");
            }
        }

        // First version deliberately has NO Windows Update blocking:
        // DiagnoseWindowsUpdate reports state and OpenWindowsUpdate
        // opens Settings, nothing more. Blocking updates machine-wide
        // is too easy to leave on and miss security patches.

        internal static Result OpenWindowsUpdate()
        {
            return OpenExternal("ms-settings:windowsupdate",
                string.Empty, L(
                "Opened Settings > Windows Update. If the page says some settings are managed by your organization, a block policy set outside this app is still active; this app only diagnoses Windows Update and never blocks it.",
                "Đã mở Settings > Windows Update. Nếu trang báo một số cài đặt do tổ chức quản lý, policy chặn đặt ngoài app này vẫn đang hoạt động; app này chỉ chẩn đoán Windows Update và không bao giờ chặn nó."));
        }

        static DiagnosticItem DiagnoseAppLocker()
        {
            string service = "unknown";
            try
            {
                using (ServiceController controller =
                    new ServiceController("AppIDSvc"))
                {
                    service = controller.Status + ", start " +
                        controller.StartType;
                }
            }
            catch (Exception ex)
            {
                service = "not readable (" + ex.Message + ")";
            }
            List<string> collections = new List<string>();
            foreach (string name in new[]
                { "Exe", "Msi", "Script", "Appx", "Dll" })
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine
                        .OpenSubKey(AppLockerPolicy + "\\" + name))
                    {
                        if (key == null) continue;
                        int rules = key.GetSubKeyNames().Length;
                        object mode = key.GetValue("EnforcementMode");
                        collections.Add(string.Format(L(
                            "{0}: {1} rule(s), {2}",
                            "{0}: {1} rule, {2}"),
                            name, rules, EnforcementName(mode)));
                    }
                }
                catch
                {
                    // Best-effort diagnostics.
                }
            }
            return new DiagnosticItem
            {
                Component = "AppLocker",
                Status = collections.Count == 0
                    ? L("No policy", "Chưa có policy")
                    : L("Policy present", "Đã có policy"),
                Severity = collections.Count == 0 ? 0 : 2,
                Detail = string.Format(L(
                    "Application Identity service (AppIDSvc): {0}. ",
                    "Dịch vụ Application Identity (AppIDSvc): {0}. "),
                    service) +
                    (collections.Count == 0
                        ? L("No AppLocker rule collections in local policy. Export the AuditOnly starter policy from this tab, review it, import it, watch the AppLocker event log, then enforce.",
                            "Chưa có bộ rule AppLocker trong policy cục bộ. Xuất policy AuditOnly khởi đầu từ tab này, duyệt, import, theo dõi nhật ký sự kiện AppLocker, rồi mới Enforce.")
                        : string.Join(" | ", collections.ToArray()) + L(
                          ". AuditOnly logs without blocking; Enforce blocks anything not allowed.",
                          ". AuditOnly chỉ ghi log không chặn; Enforce chặn mọi thứ không được phép."))
            };
        }

        internal static string EnforcementName(object mode)
        {
            if (mode == null) return L(
                "mode not set (rules still enforced)",
                "chưa đặt chế độ (rule vẫn được ép)");
            int value;
            if (!int.TryParse(mode.ToString(), out value))
                return string.Format(L("mode {0}", "chế độ {0}"), mode);
            if (value == 0) return "AuditOnly";
            if (value == 1) return "Enforce";
            return string.Format(L("mode {0}", "chế độ {0}"), value);
        }

        internal static string MsiStatus(int? value)
        {
            if (value == 1) return L("Unmanaged installs blocked",
                "Đã chặn cài MSI chưa duyệt");
            if (value == 2) return L("All MSI installs blocked",
                "Đã chặn mọi cài đặt MSI");
            return L("Allowed", "Được phép");
        }

        // ---------- policy toggles (admin, backed up, verified) ----------

        internal static Result SetMsiMode(int mode)
        {
            if (mode < 0 || mode > 2)
                return Result.Failure(L("Invalid MSI mode.",
                    "Chế độ MSI không hợp lệ."));
            return SetPolicy(InstallerPolicy, "DisableMSI",
                mode == 0 ? (int?)null : mode,
                string.Format(L(
                    "Windows Installer policy set to {0}. Approved MSI deployments by IT {1}",
                    "Policy Windows Installer đã đặt: {0}. Triển khai MSI được IT duyệt {1}"),
                    MsiStatus(mode),
                    mode == 1
                        ? L("still work when managed/elevated.",
                            "vẫn chạy khi có quản lý/nâng quyền.")
                        : mode == 2
                            ? L("are also blocked, including repair; set MSI back to Allow or Unmanaged-blocked before maintenance windows.",
                                "cũng bị chặn, kể cả sửa chữa; đặt MSI lại Cho phép hoặc Chặn chưa duyệt trước cửa sổ bảo trì.")
                            : L("are allowed again.",
                                "được phép lại.")));
        }

        internal static Result SetStoreBlocked(bool blocked)
        {
            return SetPolicy(StorePolicy, "RemoveWindowsStore",
                blocked ? 1 : (int?)null,
                blocked
                    ? L("Microsoft Store policy set on this PC. Note: Microsoft only enforces it on Enterprise/Education; on Pro/Home the Store may still open. Sign out or restart, then verify. On Pro, use an AppLocker packaged-app deny rule to block the Store for standard users.",
                        "Đã đặt policy Microsoft Store trên máy này. Lưu ý: Microsoft chỉ ép trên Enterprise/Education; trên Pro/Home Store có thể vẫn mở. Đăng xuất hoặc khởi động lại, rồi kiểm chứng. Trên Pro, dùng rule AppLocker từ chối app đóng gói để chặn Store cho user thường.")
                    : L("Microsoft Store allowed again.",
                        "Microsoft Store được phép lại."));
        }

        internal static Result SetWingetBlocked(bool blocked)
        {
            return SetPolicy(AppInstallerPolicy, "EnableAppInstaller",
                blocked ? 0 : (int?)null,
                blocked
                    ? L("winget / App Installer blocked on this PC.",
                        "Đã chặn winget / App Installer trên máy này.")
                    : L("winget / App Installer allowed again.",
                        "winget / App Installer được phép lại."));
        }

        internal static Result SetPackagedAppBlock(bool blocked)
        {
            return SetPolicy(AppxPolicy, "BlockNonAdminUserInstall",
                blocked ? 1 : (int?)null,
                blocked
                    ? L("Non-admin MSIX/AppX installs blocked.",
                        "Đã chặn user thường cài MSIX/AppX.")
                    : L("Non-admin MSIX/AppX installs allowed again.",
                        "User thường cài MSIX/AppX được phép lại."));
        }

        static Result SetPolicy(string keyPath, string valueName,
            int? newValue, string successMessage)
        {
            if (!IsAdministrator())
                return Result.Failure(L(
                    "Administrator rights are required to change machine install policy. Restart AIO Tools as administrator. Nothing was changed.",
                    "Cần quyền quản trị để đổi policy cài đặt toàn máy. Khởi động lại AIO Tools bằng quyền quản trị. Chưa thay đổi gì."));
            try
            {
                int? previous = RegistryDword(Registry.LocalMachine,
                    keyPath, valueName);
                // Backup first, and it must succeed: a policy change
                // without a recorded previous value (including
                // "was unset") cannot be restored exactly, so the
                // change is refused instead of proceeding blind.
                string backupError;
                if (!SaveBackupEntry(keyPath, valueName, previous,
                        out backupError))
                    return Result.Failure(string.Format(L(
                        "Could not back up the previous policy value, so nothing was changed: {0}",
                        "Không sao lưu được giá trị policy cũ nên chưa thay đổi gì: {0}"),
                        backupError));
                using (RegistryKey key = Registry.LocalMachine
                    .CreateSubKey(keyPath))
                {
                    if (key == null)
                        return Result.Failure(string.Format(L(
                            "Could not open policy key {0}.",
                            "Không mở được khóa policy {0}."), keyPath));
                    if (newValue.HasValue)
                        key.SetValue(valueName, newValue.Value,
                            RegistryValueKind.DWord);
                    else
                        key.DeleteValue(valueName, false);
                }
                int? readBack = RegistryDword(Registry.LocalMachine,
                    keyPath, valueName);
                if (readBack != newValue)
                    return Result.Failure(string.Format(L(
                        "Policy write did not verify: {0} is {1}, expected {2}. Domain Group Policy may be overriding local policy.",
                        "Ghi policy không kiểm chứng được: {0} là {1}, mong đợi {2}. Group Policy của domain có thể đang ghi đè policy cục bộ."),
                        valueName, Text(readBack), Text(newValue)));
                AuditChainHelper.Append("InstallControlSetPolicy",
                    valueName + "=" + Text(newValue) +
                    " previous=" + Text(previous));
                return Result.Success(successMessage +
                    Environment.NewLine + string.Format(L(
                        "{0} = {1} (verified). Previous value {2} backed up; use Restore Previous Policy to undo. A sign-out or restart may be needed for some apps to notice.",
                        "{0} = {1} (đã kiểm chứng). Giá trị cũ {2} đã sao lưu; dùng Khôi phục policy cũ để hoàn tác. Một số app cần đăng xuất hoặc khởi động lại mới nhận thay đổi."),
                        valueName, Text(readBack), Text(previous)));
            }
            catch (Exception ex)
            {
                return Result.Failure(string.Format(L(
                    "Could not set {0}: {1}",
                    "Không đặt được {0}: {1}"), valueName, ex.Message));
            }
        }

        // The only policy values this module may ever write or
        // restore. Restore validates the backup file against this
        // allowlist, so a tampered backup JSON cannot make the app
        // write arbitrary HKLM values. Note Windows Update values
        // are absent on purpose (diagnose/open only, first version).
        static readonly string[][] KnownPolicies =
        {
            new[] { InstallerPolicy, "DisableMSI" },
            new[] { StorePolicy, "RemoveWindowsStore" },
            new[] { AppInstallerPolicy, "EnableAppInstaller" },
            new[] { AppxPolicy, "BlockNonAdminUserInstall" }
        };

        internal static bool IsKnownPolicy(string keyPath,
            string valueName)
        {
            foreach (string[] known in KnownPolicies)
                if (string.Equals(known[0], keyPath,
                        StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(known[1], valueName,
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        internal sealed class PolicyValue {
            public string KeyPath;
            public string ValueName;
            public int? Value; // null = was unset, restore deletes it
        }

        // Pure backup merge: the FIRST recorded value wins (that is
        // the state before this tab ever changed it), including an
        // explicit null for "was unset". Returns true when the
        // document changed. Unit-tested.
        internal static bool MergeBackupEntry(JObject root,
            string keyPath, string valueName, int? previous)
        {
            string id = keyPath + "\\" + valueName;
            if (root[id] != null) return false;
            root[id] = previous.HasValue
                ? (JToken)new JValue(previous.Value)
                : JValue.CreateNull();
            return true;
        }

        // Pure restore-plan parse: skips metadata, malformed entries
        // and anything outside the known-policy allowlist (reported
        // in rejected so the user sees what was refused).
        internal static List<PolicyValue> ParseBackup(JObject backup,
            out List<string> rejected)
        {
            List<PolicyValue> plan = new List<PolicyValue>();
            rejected = new List<string>();
            if (backup == null) return plan;
            foreach (JProperty property in backup.Properties())
            {
                if (property.Name == "savedUtc") continue;
                int split = property.Name.LastIndexOf('\\');
                if (split <= 0)
                {
                    rejected.Add(property.Name);
                    continue;
                }
                string keyPath = property.Name.Substring(0, split);
                string valueName = property.Name.Substring(split + 1);
                if (!IsKnownPolicy(keyPath, valueName))
                {
                    rejected.Add(property.Name);
                    continue;
                }
                int? value;
                if (property.Value.Type == JTokenType.Null)
                    value = null;
                else if (property.Value.Type == JTokenType.Integer)
                    value = property.Value.Value<int>();
                else
                {
                    rejected.Add(property.Name);
                    continue;
                }
                plan.Add(new PolicyValue
                {
                    KeyPath = keyPath,
                    ValueName = valueName,
                    Value = value
                });
            }
            return plan;
        }

        static bool SaveBackupEntry(string keyPath, string valueName,
            int? previous, out string error)
        {
            error = null;
            try
            {
                JObject root = LoadBackup();
                if (!MergeBackupEntry(root, keyPath, valueName, previous))
                    return true; // original value already recorded
                if (root["savedUtc"] == null)
                    root["savedUtc"] = DateTime.UtcNow.ToString(
                        "yyyy-MM-ddTHH:mm:ssZ",
                        CultureInfo.InvariantCulture);
                string folder = Path.GetDirectoryName(BackupFile);
                if (!string.IsNullOrEmpty(folder))
                    Directory.CreateDirectory(folder);
                File.WriteAllText(BackupFile,
                    root.ToString(Formatting.Indented));
                // Read back: the backup only counts if it is really
                // on disk and parses with our entry present.
                JObject verify = LoadBackup();
                if (verify[keyPath + "\\" + valueName] == null)
                {
                    error = "backup file did not verify";
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        static JObject LoadBackup()
        {
            try
            {
                if (File.Exists(BackupFile))
                    return JObject.Parse(File.ReadAllText(BackupFile));
            }
            catch
            {
                // Fall through to a fresh backup document.
            }
            return new JObject();
        }

        internal static Result RestorePreviousPolicy()
        {
            if (!IsAdministrator())
                return Result.Failure(L(
                    "Administrator rights are required. Nothing was changed.",
                    "Cần quyền quản trị. Chưa thay đổi gì."));
            List<string> rejected;
            List<PolicyValue> plan = ParseBackup(LoadBackup(),
                out rejected);
            if (plan.Count == 0)
                return Result.Failure(L(
                    "No install-control policy backup found on this PC.",
                    "Không thấy bản sao lưu policy kiểm soát cài đặt trên máy này.") +
                    (rejected.Count > 0
                        ? string.Format(L(
                            " Refused unknown entries: {0}.",
                            " Đã từ chối mục lạ: {0}."),
                            string.Join(", ", rejected.ToArray()))
                        : string.Empty));
            List<string> restored = new List<string>();
            List<string> failed = new List<string>();
            foreach (PolicyValue entry in plan)
            {
                Result result = SetPolicyWithoutBackup(entry.KeyPath,
                    entry.ValueName, entry.Value);
                if (result.Ok)
                    restored.Add(entry.ValueName + "=" +
                        Text(entry.Value));
                else
                    failed.Add(entry.ValueName + " (" +
                        result.Message + ")");
            }
            AuditChainHelper.Append("InstallControlRestorePolicy",
                "restored=" + string.Join(",", restored.ToArray()) +
                " failed=" + failed.Count +
                " rejected=" + rejected.Count);
            string summary = string.Format(L(
                "Restored previous install policy: {0}",
                "Đã khôi phục policy cài đặt cũ: {0}"),
                restored.Count == 0
                    ? L("(none)", "(không có)")
                    : string.Join(", ", restored.ToArray())) +
                (failed.Count > 0
                    ? Environment.NewLine + string.Format(L(
                        "Could not restore: {0}",
                        "Không khôi phục được: {0}"),
                        string.Join(", ", failed.ToArray()))
                    : string.Empty) +
                (rejected.Count > 0
                    ? Environment.NewLine + string.Format(L(
                        "Refused unknown backup entries: {0}",
                        "Đã từ chối mục backup lạ: {0}"),
                        string.Join(", ", rejected.ToArray()))
                    : string.Empty);
            return failed.Count == 0
                ? Result.Success(summary)
                : Result.Failure(summary);
        }

        static Result SetPolicyWithoutBackup(string keyPath,
            string valueName, int? newValue)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine
                    .CreateSubKey(keyPath))
                {
                    if (key == null)
                        return Result.Failure(string.Format(L(
                            "Could not open policy key {0}.",
                            "Không mở được khóa policy {0}."), keyPath));
                    if (newValue.HasValue)
                        key.SetValue(valueName, newValue.Value,
                            RegistryValueKind.DWord);
                    else
                        key.DeleteValue(valueName, false);
                }
                int? readBack = RegistryDword(Registry.LocalMachine,
                    keyPath, valueName);
                return readBack == newValue
                    ? Result.Success("ok")
                    : Result.Failure(string.Format(L(
                        "{0} did not verify.",
                        "{0} không kiểm chứng được."), valueName));
            }
            catch (Exception ex)
            {
                return Result.Failure(string.Format(L(
                    "Could not restore {0}: {1}",
                    "Không khôi phục được {0}: {1}"),
                    valueName, ex.Message));
            }
        }

        // ---------- AppLocker starter policy export (AuditOnly) ----------

        internal static Result ExportAppLockerAuditPolicy(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return Result.Failure(L("No destination file chosen.",
                    "Chưa chọn file đích."));
            try
            {
                string folder = Path.GetDirectoryName(
                    Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(folder))
                    Directory.CreateDirectory(folder);
                File.WriteAllText(path, BuildAppLockerPolicy(),
                    new UTF8Encoding(false));
                AuditChainHelper.Append("InstallControlExportAppLocker",
                    "auditOnly starter policy exported");
                return Result.Success(
                    string.Format(L(
                        "AppLocker AuditOnly starter policy written to {0}",
                        "Đã ghi policy AppLocker AuditOnly khởi đầu vào {0}"),
                        path) + Environment.NewLine + L(
                    "Next steps for IT:",
                    "Bước tiếp theo cho IT:") + Environment.NewLine + L(
                    "1. Review the XML. Default rules allow Windows, Program Files and administrators; everything else is only logged in AuditOnly mode.",
                    "1. Duyệt file XML. Rule mặc định cho phép Windows, Program Files và quản trị viên; mọi thứ khác chỉ ghi log ở chế độ AuditOnly.") +
                    Environment.NewLine + L(
                    "2. Import on a pilot PC: Local Security Policy (secpol.msc) > Application Control Policies > AppLocker > Import Policy, or PowerShell Set-AppLockerPolicy -XmlPolicy <file>.",
                    "2. Import trên máy pilot: Local Security Policy (secpol.msc) > Application Control Policies > AppLocker > Import Policy, hoặc PowerShell Set-AppLockerPolicy -XmlPolicy <file>.") +
                    Environment.NewLine + L(
                    "3. Make sure the Application Identity service (AppIDSvc) runs and starts automatically, or rules are ignored.",
                    "3. Bảo đảm dịch vụ Application Identity (AppIDSvc) chạy và tự khởi động, nếu không rule bị bỏ qua.") +
                    Environment.NewLine + L(
                    "4. Watch Event Viewer > Applications and Services Logs > Microsoft > Windows > AppLocker for 1-2 weeks, add allow rules for approved apps (prefer publisher rules), then switch collections to Enforce.",
                    "4. Theo dõi Event Viewer > Applications and Services Logs > Microsoft > Windows > AppLocker trong 1-2 tuần, thêm rule cho phép app được duyệt (ưu tiên rule nhà phát hành), rồi chuyển bộ rule sang Enforce.") +
                    Environment.NewLine + L(
                    "Do not enforce on production PCs before the audit period. This app exports the file only; it never applies AppLocker itself.",
                    "Đừng Enforce trên máy thật trước thời gian audit. App này chỉ xuất file; không bao giờ tự áp AppLocker."));
            }
            catch (Exception ex)
            {
                return Result.Failure(string.Format(L(
                    "Could not write AppLocker policy: {0}",
                    "Không ghi được policy AppLocker: {0}"), ex.Message));
            }
        }

        internal static string BuildAppLockerPolicy()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<!-- AIO Tools IT Helpdesk AppLocker starter " +
                "policy. AuditOnly: logs, never blocks. Review before " +
                "import; enforce only after an audit period. -->");
            sb.AppendLine("<AppLockerPolicy Version=\"1\">");
            AppendPathCollection(sb, "Exe");
            AppendMsiCollection(sb);
            AppendPathCollection(sb, "Script");
            AppendAppxCollection(sb);
            sb.AppendLine("</AppLockerPolicy>");
            return sb.ToString();
        }

        static void AppendPathCollection(StringBuilder sb, string type)
        {
            sb.AppendLine("  <RuleCollection Type=\"" + type +
                "\" EnforcementMode=\"AuditOnly\">");
            AppendPathRule(sb, "Everyone", "S-1-1-0", "%PROGRAMFILES%\\*");
            AppendPathRule(sb, "Everyone", "S-1-1-0", "%WINDIR%\\*");
            AppendPathRule(sb, "Administrators", "S-1-5-32-544", "*");
            sb.AppendLine("  </RuleCollection>");
        }

        static void AppendMsiCollection(StringBuilder sb)
        {
            sb.AppendLine("  <RuleCollection Type=\"Msi\" " +
                "EnforcementMode=\"AuditOnly\">");
            AppendPathRule(sb, "Everyone", "S-1-1-0",
                "%WINDIR%\\Installer\\*");
            AppendPathRule(sb, "Administrators", "S-1-5-32-544", "*");
            sb.AppendLine("  </RuleCollection>");
        }

        static void AppendAppxCollection(StringBuilder sb)
        {
            sb.AppendLine("  <RuleCollection Type=\"Appx\" " +
                "EnforcementMode=\"AuditOnly\">");
            sb.AppendLine("    <FilePublisherRule Id=\"" +
                Guid.NewGuid().ToString("B") +
                "\" Name=\"(Default Rule) All signed packaged apps\" " +
                "Description=\"\" UserOrGroupSid=\"S-1-1-0\" " +
                "Action=\"Allow\">");
            sb.AppendLine("      <Conditions>");
            sb.AppendLine("        <FilePublisherCondition " +
                "PublisherName=\"*\" ProductName=\"*\" " +
                "BinaryName=\"*\">");
            sb.AppendLine("          <BinaryVersionRange " +
                "LowSection=\"0.0.0.0\" HighSection=\"*\" />");
            sb.AppendLine("        </FilePublisherCondition>");
            sb.AppendLine("      </Conditions>");
            sb.AppendLine("    </FilePublisherRule>");
            sb.AppendLine("  </RuleCollection>");
        }

        static void AppendPathRule(StringBuilder sb, string who,
            string sid, string path)
        {
            sb.AppendLine("    <FilePathRule Id=\"" +
                Guid.NewGuid().ToString("B") +
                "\" Name=\"(Default Rule) Allow " + who + " " + path +
                "\" Description=\"\" UserOrGroupSid=\"" + sid +
                "\" Action=\"Allow\">");
            sb.AppendLine("      <Conditions>");
            sb.AppendLine("        <FilePathCondition Path=\"" + path +
                "\" />");
            sb.AppendLine("      </Conditions>");
            sb.AppendLine("    </FilePathRule>");
        }

        // ---------- open Windows admin tools ----------

        internal static Result OpenLocalSecurityPolicy()
        {
            return OpenExternal("secpol.msc", string.Empty, L(
                "Opened Local Security Policy. AppLocker lives under Application Control Policies > AppLocker. It is not available in the Home edition snap-in.",
                "Đã mở Local Security Policy. AppLocker nằm trong Application Control Policies > AppLocker. Snap-in này không có trên bản Home."));
        }

        internal static Result OpenLocalUsers()
        {
            return OpenExternal("lusrmgr.msc", string.Empty, L(
                "Opened Local Users and Groups. Make daily accounts standard users (remove from Administrators) and keep a separate admin account for approved installs.",
                "Đã mở Local Users and Groups. Chuyển tài khoản hằng ngày thành user thường (gỡ khỏi Administrators) và giữ tài khoản admin riêng cho cài đặt được duyệt."));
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
                    "Could not open {0}: {1}",
                    "Không mở được {0}: {1}"), fileName, ex.Message));
            }
        }

        // ---------- internals ----------

        static int? RegistryDword(RegistryKey root, string path,
            string name)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(path))
                {
                    if (key == null) return null;
                    object value = key.GetValue(name);
                    if (value == null) return null;
                    return Convert.ToInt32(value,
                        CultureInfo.InvariantCulture);
                }
            }
            catch
            {
                return null;
            }
        }

        static string RegistryText(RegistryKey root, string path,
            string name)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(path))
                {
                    if (key == null) return string.Empty;
                    object value = key.GetValue(name);
                    return value == null
                        ? string.Empty : value.ToString().Trim();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        static string Text(int? value)
        {
            return value.HasValue
                ? value.Value.ToString(CultureInfo.InvariantCulture)
                : L("absent", "không có");
        }
    }
}
