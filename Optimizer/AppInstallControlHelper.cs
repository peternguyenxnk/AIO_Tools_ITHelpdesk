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
                Component = "Windows edition / account",
                Status = (string.IsNullOrEmpty(product)
                        ? "Unknown edition" : product) +
                    (admin ? " | running as administrator"
                           : " | not elevated"),
                Detail = "EditionID: " +
                    (string.IsNullOrEmpty(edition) ? "unknown" : edition) +
                    ". Install control only holds for standard user " +
                    "accounts; a local administrator can undo policy. " +
                    "Give daily users standard accounts and keep a " +
                    "separate admin account for approved installs."
            });

            int? enableLua = RegistryDword(Registry.LocalMachine,
                SystemPolicy, "EnableLUA");
            int? consent = RegistryDword(Registry.LocalMachine,
                SystemPolicy, "ConsentPromptBehaviorAdmin");
            items.Add(new DiagnosticItem
            {
                Component = "UAC",
                Status = enableLua == 0 ? "DISABLED" : "Enabled",
                Detail = enableLua == 0
                    ? "EnableLUA=0 turns UAC off; admin approval prompts " +
                      "cannot protect installs. Re-enable UAC first."
                    : "EnableLUA=" + Text(enableLua) +
                      ", ConsentPromptBehaviorAdmin=" + Text(consent) +
                      " (5 = prompt for consent on the secure desktop " +
                      "for non-Windows binaries)."
            });

            int? disableMsi = RegistryDword(Registry.LocalMachine,
                InstallerPolicy, "DisableMSI");
            int? disableUserInstalls = RegistryDword(Registry.LocalMachine,
                InstallerPolicy, "DisableUserInstalls");
            items.Add(new DiagnosticItem
            {
                Component = "Windows Installer (MSI)",
                Status = MsiStatus(disableMsi),
                Detail = "DisableMSI=" + Text(disableMsi) +
                    " (0/absent = allowed, 1 = unmanaged blocked, " +
                    "2 = all blocked including repair), " +
                    "DisableUserInstalls=" + Text(disableUserInstalls) +
                    ". MSI policy does not block .exe installers, " +
                    "portable apps or Store apps."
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
                        ? "Blocked"
                        : "Policy set, edition may ignore it")
                    : "Allowed",
                Detail = "RemoveWindowsStore=" + Text(removeStore) +
                    ". Microsoft only enforces the Turn off the Store " +
                    "policy on Enterprise/Education; on Pro/Home the " +
                    "value can be set yet the Store still opens for " +
                    "everyone, including administrators. On Pro, " +
                    "block the Store with an AppLocker packaged-app " +
                    "deny rule instead, and sign out or restart after " +
                    "changing Store policy."
            });

            int? enableAppInstaller = RegistryDword(Registry.LocalMachine,
                AppInstallerPolicy, "EnableAppInstaller");
            items.Add(new DiagnosticItem
            {
                Component = "winget / App Installer",
                Status = enableAppInstaller == 0 ? "Blocked" : "Allowed",
                Detail = "EnableAppInstaller=" + Text(enableAppInstaller) +
                    " (0 = blocked). Without this, standard users can " +
                    "install many apps per-user with winget."
            });

            int? blockNonAdmin = RegistryDword(Registry.LocalMachine,
                AppxPolicy, "BlockNonAdminUserInstall");
            items.Add(new DiagnosticItem
            {
                Component = "Packaged apps (MSIX/AppX)",
                Status = blockNonAdmin == 1
                    ? "Non-admin install blocked" : "Allowed",
                Detail = "BlockNonAdminUserInstall=" + Text(blockNonAdmin) +
                    " under the Appx policy key."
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
                Status = (blocked ? "Blocked by policy" : "Allowed") +
                    (rebootPending ? " | restart pending" : string.Empty),
                Detail = "NoAutoUpdate=" + Text(noAutoUpdate) +
                    ", DisableWindowsUpdateAccess=" + Text(disableAccess) +
                    ", SetDisableUXWUAccess=" + Text(disableUx) +
                    ". Services: wuauserv " + ServiceState("wuauserv") +
                    ", UsoSvc " + ServiceState("UsoSvc") +
                    ". Blocking updates is a security risk if left " +
                    "on; use it for maintenance windows and reopen " +
                    "for monthly patching. Domain WSUS policy can " +
                    "override these local values."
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
                return "unknown";
            }
        }

        internal static Result SetWindowsUpdateBlocked(bool blocked)
        {
            // Policy-only block: no service is disabled, so reopening
            // is instant and Store/other servicing keeps working.
            // NoAutoUpdate stops automatic download/install,
            // DisableWindowsUpdateAccess removes update access, and
            // SetDisableUXWUAccess hides the Settings page entry.
            string[][] values =
            {
                new[] { WindowsUpdateAuPolicy, "NoAutoUpdate" },
                new[] { WindowsUpdatePolicy,
                    "DisableWindowsUpdateAccess" },
                new[] { WindowsUpdatePolicy, "SetDisableUXWUAccess" }
            };
            List<string> done = new List<string>();
            foreach (string[] entry in values)
            {
                Result result = SetPolicy(entry[0], entry[1],
                    blocked ? 1 : (int?)null,
                    entry[1] + " updated.");
                if (!result.Ok)
                    return Result.Failure(
                        "Windows Update policy change stopped at " +
                        entry[1] + ": " + result.Message +
                        (done.Count > 0
                            ? " Already applied: " +
                              string.Join(", ", done.ToArray()) + "."
                            : string.Empty));
                done.Add(entry[1] + "=" + (blocked ? "1" : "absent"));
            }
            AuditChainHelper.Append("InstallControlWindowsUpdate",
                blocked ? "blocked" : "allowed");
            return Result.Success(blocked
                ? "Windows Update blocked by policy: " +
                  string.Join(", ", done.ToArray()) +
                  ". Automatic updates and the Settings update page " +
                  "are off for all users, including administrators, " +
                  "until reopened here. Do not leave this on: " +
                  "reopen for monthly security patching."
                : "Windows Update reopened: " +
                  string.Join(", ", done.ToArray()) +
                  ". Use Open Windows Update to check for updates " +
                  "now.");
        }

        internal static Result OpenWindowsUpdate()
        {
            return OpenExternal("ms-settings:windowsupdate",
                string.Empty,
                "Opened Settings > Windows Update. If the page says " +
                "some settings are managed by your organization, a " +
                "block policy is still active; use Allow Windows " +
                "Update first.");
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
                        collections.Add(name + ": " + rules + " rule(s), " +
                            EnforcementName(mode));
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
                    ? "No policy" : "Policy present",
                Detail = "Application Identity service (AppIDSvc): " +
                    service + ". " +
                    (collections.Count == 0
                        ? "No AppLocker rule collections in local policy. " +
                          "Export the AuditOnly starter policy from " +
                          "this tab, review it, import it, watch the " +
                          "AppLocker event log, then enforce."
                        : string.Join(" | ", collections.ToArray()) +
                          ". AuditOnly logs without blocking; " +
                          "Enforce blocks anything not allowed.")
            };
        }

        static string EnforcementName(object mode)
        {
            if (mode == null) return "mode not set (rules still enforced)";
            int value;
            if (!int.TryParse(mode.ToString(), out value))
                return "mode " + mode;
            if (value == 0) return "AuditOnly";
            if (value == 1) return "Enforce";
            return "mode " + value;
        }

        static string MsiStatus(int? value)
        {
            if (value == 1) return "Unmanaged installs blocked";
            if (value == 2) return "All MSI installs blocked";
            return "Allowed";
        }

        // ---------- policy toggles (admin, backed up, verified) ----------

        internal static Result SetMsiMode(int mode)
        {
            if (mode < 0 || mode > 2)
                return Result.Failure("Invalid MSI mode.");
            return SetPolicy(InstallerPolicy, "DisableMSI",
                mode == 0 ? (int?)null : mode,
                "Windows Installer policy set to " + MsiStatus(mode) +
                ". Approved MSI deployments by IT " +
                (mode == 1
                    ? "still work when managed/elevated."
                    : mode == 2
                        ? "are also blocked, including repair; set MSI " +
                          "back to Allow or Unmanaged-blocked before " +
                          "maintenance windows."
                        : "are allowed again."));
        }

        internal static Result SetStoreBlocked(bool blocked)
        {
            return SetPolicy(StorePolicy, "RemoveWindowsStore",
                blocked ? 1 : (int?)null,
                blocked
                    ? "Microsoft Store policy set on this PC. Note: " +
                      "Microsoft only enforces it on Enterprise/" +
                      "Education; on Pro/Home the Store may still " +
                      "open. Sign out or restart, then verify. On " +
                      "Pro, use an AppLocker packaged-app deny rule " +
                      "to block the Store for standard users."
                    : "Microsoft Store allowed again.");
        }

        internal static Result SetWingetBlocked(bool blocked)
        {
            return SetPolicy(AppInstallerPolicy, "EnableAppInstaller",
                blocked ? 0 : (int?)null,
                blocked
                    ? "winget / App Installer blocked on this PC."
                    : "winget / App Installer allowed again.");
        }

        internal static Result SetPackagedAppBlock(bool blocked)
        {
            return SetPolicy(AppxPolicy, "BlockNonAdminUserInstall",
                blocked ? 1 : (int?)null,
                blocked
                    ? "Non-admin MSIX/AppX installs blocked."
                    : "Non-admin MSIX/AppX installs allowed again.");
        }

        static Result SetPolicy(string keyPath, string valueName,
            int? newValue, string successMessage)
        {
            if (!IsAdministrator())
                return Result.Failure(
                    "Administrator rights are required to change " +
                    "machine install policy. Restart AIO Tools as " +
                    "administrator. Nothing was changed.");
            try
            {
                int? previous = RegistryDword(Registry.LocalMachine,
                    keyPath, valueName);
                SaveBackupEntry(keyPath, valueName, previous);
                using (RegistryKey key = Registry.LocalMachine
                    .CreateSubKey(keyPath))
                {
                    if (key == null)
                        return Result.Failure(
                            "Could not open policy key " + keyPath + ".");
                    if (newValue.HasValue)
                        key.SetValue(valueName, newValue.Value,
                            RegistryValueKind.DWord);
                    else
                        key.DeleteValue(valueName, false);
                }
                int? readBack = RegistryDword(Registry.LocalMachine,
                    keyPath, valueName);
                if (readBack != newValue)
                    return Result.Failure(
                        "Policy write did not verify: " + valueName +
                        " is " + Text(readBack) + ", expected " +
                        Text(newValue) +
                        ". Domain Group Policy may be overriding " +
                        "local policy.");
                AuditChainHelper.Append("InstallControlSetPolicy",
                    valueName + "=" + Text(newValue) +
                    " previous=" + Text(previous));
                return Result.Success(successMessage +
                    Environment.NewLine + valueName + " = " +
                    Text(readBack) + " (verified). Previous value " +
                    Text(previous) + " backed up; use Restore Previous " +
                    "Policy to undo. A sign-out or restart may be " +
                    "needed for some apps to notice.");
            }
            catch (Exception ex)
            {
                return Result.Failure(
                    "Could not set " + valueName + ": " + ex.Message);
            }
        }

        static void SaveBackupEntry(string keyPath, string valueName,
            int? previous)
        {
            try
            {
                JObject root = LoadBackup();
                string id = keyPath + "\\" + valueName;
                if (root[id] == null)
                {
                    root[id] = previous.HasValue
                        ? (JToken)new JValue(previous.Value)
                        : JValue.CreateNull();
                    root["savedUtc"] = DateTime.UtcNow.ToString(
                        "yyyy-MM-ddTHH:mm:ssZ",
                        CultureInfo.InvariantCulture);
                    string folder = Path.GetDirectoryName(BackupFile);
                    if (!string.IsNullOrEmpty(folder))
                        Directory.CreateDirectory(folder);
                    File.WriteAllText(BackupFile,
                        root.ToString(Formatting.Indented));
                }
            }
            catch
            {
                // Backup is best-effort; the verified write and audit
                // log still record previous and new values.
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
                return Result.Failure(
                    "Administrator rights are required. Nothing was " +
                    "changed.");
            JObject backup = LoadBackup();
            List<string> restored = new List<string>();
            foreach (JProperty property in backup.Properties())
            {
                if (property.Name == "savedUtc") continue;
                int split = property.Name.LastIndexOf('\\');
                if (split <= 0) continue;
                string keyPath = property.Name.Substring(0, split);
                string valueName = property.Name.Substring(split + 1);
                int? value = property.Value.Type == JTokenType.Null
                    ? (int?)null
                    : property.Value.Value<int>();
                Result result = SetPolicyWithoutBackup(keyPath,
                    valueName, value);
                if (!result.Ok) return result;
                restored.Add(valueName + "=" + Text(value));
            }
            if (restored.Count == 0)
                return Result.Failure(
                    "No install-control policy backup found on this PC.");
            AuditChainHelper.Append("InstallControlRestorePolicy",
                string.Join(", ", restored.ToArray()));
            return Result.Success(
                "Restored previous install policy: " +
                string.Join(", ", restored.ToArray()));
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
                        return Result.Failure(
                            "Could not open policy key " + keyPath + ".");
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
                    : Result.Failure(valueName + " did not verify.");
            }
            catch (Exception ex)
            {
                return Result.Failure(
                    "Could not restore " + valueName + ": " + ex.Message);
            }
        }

        // ---------- AppLocker starter policy export (AuditOnly) ----------

        internal static Result ExportAppLockerAuditPolicy(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return Result.Failure("No destination file chosen.");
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
                    "AppLocker AuditOnly starter policy written to " +
                    path + Environment.NewLine +
                    "Next steps for IT:" + Environment.NewLine +
                    "1. Review the XML. Default rules allow Windows, " +
                    "Program Files and administrators; everything else " +
                    "is only logged in AuditOnly mode." +
                    Environment.NewLine +
                    "2. Import on a pilot PC: Local Security Policy " +
                    "(secpol.msc) > Application Control Policies > " +
                    "AppLocker > Import Policy, or PowerShell " +
                    "Set-AppLockerPolicy -XmlPolicy <file>." +
                    Environment.NewLine +
                    "3. Make sure the Application Identity service " +
                    "(AppIDSvc) runs and starts automatically, or " +
                    "rules are ignored." + Environment.NewLine +
                    "4. Watch Event Viewer > Applications and " +
                    "Services Logs > Microsoft > Windows > AppLocker " +
                    "for 1-2 weeks, add allow rules for approved " +
                    "apps (prefer publisher rules), then switch " +
                    "collections to Enforce." + Environment.NewLine +
                    "Do not enforce on production PCs before the " +
                    "audit period.");
            }
            catch (Exception ex)
            {
                return Result.Failure(
                    "Could not write AppLocker policy: " + ex.Message);
            }
        }

        static string BuildAppLockerPolicy()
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
            return OpenExternal("secpol.msc", string.Empty,
                "Opened Local Security Policy. AppLocker lives under " +
                "Application Control Policies > AppLocker. It is not " +
                "available in the Home edition snap-in.");
        }

        internal static Result OpenLocalUsers()
        {
            return OpenExternal("lusrmgr.msc", string.Empty,
                "Opened Local Users and Groups. Make daily accounts " +
                "standard users (remove from Administrators) and keep " +
                "a separate admin account for approved installs.");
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
                return Result.Failure(
                    "Could not open " + fileName + ": " + ex.Message);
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
                : "absent";
        }
    }
}
