using Microsoft.Win32;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Browser-extension audit + local account / MFA posture (v1.0.3 Batch 3,
    /// ROADMAP section 6 item 3). READ-ONLY by design:
    /// - Browser profiles are never modified, and cookies, saved passwords and
    ///   browsing history are never read. Only extension manifest metadata
    ///   (Chromium) and the Firefox add-on registry summary are parsed.
    /// - No credential, token or authenticator data is read. A local app cannot
    ///   verify cloud MFA enrolment, so MFA is guidance, never a verdict.
    /// - Risk badges are review prompts (observations), not malware verdicts.
    ///
    /// Verified against primary documentation (checked 2026-12-19):
    /// - Chrome user data: %LOCALAPPDATA%\Google\Chrome\User Data with profile
    ///   folders Default / Profile N (Google Chrome Enterprise FAQ + Chrome
    ///   Help). Manifest fields name/version/permissions/host_permissions/
    ///   content_scripts.matches/update_url and the &lt;all_urls&gt; host pattern
    ///   (Chrome for Developers, "Declare permissions"; MV2 host patterns live
    ///   inside "permissions", MV3 in "host_permissions").
    /// - Edge manifest.json fields incl. host_permissions/update_url
    ///   (Microsoft Learn, "Manifest file format for extensions" and
    ///   "Declare API permissions in the manifest"); profile layout
    ///   %LOCALAPPDATA%\Microsoft\Edge\User Data\&lt;profile&gt;\Extensions\
    ///   &lt;id&gt;\&lt;version&gt;\manifest.json (Chromium layout; edge://version
    ///   shows the authoritative profile path, custom --user-data-dir profiles
    ///   are therefore not covered and are stated as a limit).
    /// - Firefox profiles: %APPDATA%\Mozilla\Firefox\Profiles (Mozilla Support,
    ///   "Profiles - Where Firefox stores your user data"; MSIX/Store build
    ///   under %LOCALAPPDATA%\Packages\Mozilla.Firefox*\LocalCache\Roaming\
    ///   Mozilla\Firefox\Profiles). extensions.json in the profile folder is
    ///   the add-on database (Mozilla source XPIDatabase: FILE_JSON_DB =
    ///   "extensions.json"; persisted fields include id, version, type,
    ///   defaultLocale, visible, active, sourceURI, updateURL). Granted
    ///   WebExtension permissions are NOT part of the fields relied on here,
    ///   so Firefox permission risk is reported as not assessed.
    /// - Installed-browser detection via the App Paths registry registration
    ///   (HKLM/HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\
    ///   &lt;exe&gt;), the mechanism the Windows Run dialog uses (Microsoft Learn).
    /// - Local accounts via Win32_UserAccount (Name, Disabled, Lockout,
    ///   PasswordRequired, PasswordExpires, PasswordChangeable, LocalAccount,
    ///   SID) and Administrators membership via the Win32_GroupUser
    ///   association (GroupComponent = Win32_Group, PartComponent =
    ///   Win32_Account; Microsoft Scripting Blog / WMI class reference).
    ///   Built-in Administrator RID 500 / Guest RID 501 and Administrators
    ///   group SID S-1-5-32-544 (Microsoft Learn, "Local accounts" and
    ///   "Well-known SIDs"), so localized account names still classify.
    /// - Password/lockout policy via NetUserModalsGet levels 0 and 3
    ///   (USER_MODALS_INFO_0 / _3, Microsoft Learn network-management docs);
    ///   no "net accounts" shell parsing, so no locale-dependent text parsing.
    /// - Windows Hello / PIN / biometric enrolment: the documented probe
    ///   (Windows.Security.Credentials.KeyCredentialManager.IsSupportedAsync,
    ///   UserConsentVerifier.CheckAvailabilityAsync) is WinRT/UWP API and is
    ///   not available to this .NET Framework 4.8 WinForms app without a WinRT
    ///   reference; registry guesses are not used. Presence is therefore
    ///   labelled "not verifiable from this app", with guidance to check
    ///   Settings &gt; Accounts &gt; Sign-in options.
    /// </summary>
    internal sealed class BrowserInfo {
        public string Name = string.Empty;
        public string ExecutablePath = string.Empty;
        public string Version = string.Empty;
        public string ProfileRoot = string.Empty;
        public bool ProfileRootFound;
        public int ProfileCount;
        public int ExtensionCount;
        public string Note = string.Empty;
    }

    internal sealed class ExtensionInfo {
        public string Browser = string.Empty;
        public string Profile = string.Empty;
        public string Id = string.Empty;
        public string Name = string.Empty;
        public string Version = string.Empty;
        public string State = string.Empty;          // Active / Inactive / Unknown
        public string Source = string.Empty;         // update_url host / sourceURI host / unknown
        public string Permissions = string.Empty;    // comma list, or "not assessed"
        public string HostAccess = string.Empty;     // comma list of host patterns
        public string Badge = "LOW";                 // LOW / REVIEW / HIGH-ATTENTION
        public string ExplanationEn = string.Empty;
        public string ExplanationVn = string.Empty;
        public string Detail = string.Empty;
    }

    internal sealed class LocalAccountInfo {
        public string Name = string.Empty;
        public string FullName = string.Empty;
        public string Kind = string.Empty;           // Built-in Administrator / Guest / Local account
        public bool IsAdministrator;
        public bool Disabled;
        public bool Lockout;
        public bool? PasswordRequired;
        public bool? PasswordExpires;
        public bool? PasswordChangeable;
        public string Sid = string.Empty;
        public string ObservationEn = string.Empty;
        public string ObservationVn = string.Empty;
    }

    internal sealed class BrowserAccountPostureResult {
        public DateTime CollectedAt = DateTime.Now;
        public readonly List<BrowserInfo> Browsers = new List<BrowserInfo>();
        public readonly List<ExtensionInfo> Extensions = new List<ExtensionInfo>();
        public readonly List<LocalAccountInfo> Accounts = new List<LocalAccountInfo>();
        public readonly List<string> AdministratorMembers = new List<string>();
        public readonly List<string> Notes = new List<string>();
        public string PasswordPolicyText = string.Empty;
        public string CurrentUserText = string.Empty;
    }

    internal static class BrowserAccountPostureHelper {
        const int MaxProfilesPerBrowser = 20;
        const int MaxExtensionsPerProfile = 200;
        const int MaxExtensionsTotal = 1000;
        const long MaxJsonBytes = 8L * 1024 * 1024;
        const int StaleDays = 730;

        static readonly string[] SensitivePermissions = {
            "cookies", "webRequest", "webRequestBlocking", "nativeMessaging",
            "debugger", "management", "proxy", "privacy", "browsingData",
            "history", "tabs", "clipboardRead", "downloads", "declarativeNetRequest"
        };

        sealed class BrowserDef {
            public string Name;
            public string Exe;
            public string UserDataRelative; // under %LOCALAPPDATA%, Chromium only
            public bool IsFirefox;
        }

        static readonly BrowserDef[] Defs = {
            new BrowserDef { Name = "Google Chrome", Exe = "chrome.exe",
                UserDataRelative = @"Google\Chrome\User Data", IsFirefox = false },
            new BrowserDef { Name = "Microsoft Edge", Exe = "msedge.exe",
                UserDataRelative = @"Microsoft\Edge\User Data", IsFirefox = false },
            new BrowserDef { Name = "Mozilla Firefox", Exe = "firefox.exe",
                UserDataRelative = null, IsFirefox = true }
        };

        public static BrowserAccountPostureResult Collect()
        {
            BrowserAccountPostureResult result = new BrowserAccountPostureResult();
            foreach (BrowserDef def in Defs)
            {
                try { CollectBrowser(def, result); }
                catch (Exception ex)
                {
                    result.Notes.Add(def.Name + ": collection failed (" + ex.GetType().Name +
                        ": " + ex.Message + "). Other browsers/accounts are unaffected.");
                }
            }
            try { CollectAccounts(result); }
            catch (Exception ex)
            {
                result.Notes.Add("Local accounts: WMI collection failed (" + ex.GetType().Name +
                    ": " + ex.Message + ").");
            }
            result.PasswordPolicyText = CollectPasswordPolicy();
            result.CurrentUserText =
                "Signed in as " + Environment.UserDomainName + "\\" + Environment.UserName +
                ". Win32_UserAccount LocalAccount=True covers both a pure local account and a " +
                "Microsoft-account-linked local profile, so this app cannot reliably tell them " +
                "apart; check Settings > Accounts > Your info. Cloud MFA enrolment likewise " +
                "cannot be verified locally. / Tài khoản cục bộ thuần và tài khoản liên kết " +
                "Microsoft đều hiện LocalAccount=True nên ứng dụng không phân biệt chắc chắn " +
                "được; hãy kiểm tra trong Settings > Accounts. MFA trên đám mây cũng không " +
                "thể xác minh từ máy này.";
            return result;
        }

        // ---------- browsers ----------

        static void CollectBrowser(BrowserDef def, BrowserAccountPostureResult result)
        {
            BrowserInfo info = new BrowserInfo { Name = def.Name };
            info.ExecutablePath = FindAppPath(def.Exe) ?? string.Empty;
            if (info.ExecutablePath.Length > 0 && File.Exists(info.ExecutablePath))
            {
                try
                {
                    FileVersionInfo fv = FileVersionInfo.GetVersionInfo(info.ExecutablePath);
                    info.Version = fv.FileVersion ?? string.Empty;
                }
                catch { info.Version = string.Empty; }
            }

            List<string> profileRoots = new List<string>();
            if (def.IsFirefox)
            {
                string roaming = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Mozilla\Firefox\Profiles");
                profileRoots.Add(roaming);
                // MSIX (Microsoft Store) Firefox keeps profiles under Packages.
                string packages = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages");
                foreach (string pkg in SafeGetDirectories(packages, "Mozilla.Firefox*"))
                    profileRoots.Add(Path.Combine(pkg, @"LocalCache\Roaming\Mozilla\Firefox\Profiles"));
            }
            else
            {
                profileRoots.Add(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    def.UserDataRelative));
            }
            info.ProfileRoot = string.Join(" ; ", profileRoots.ToArray());

            foreach (string root in profileRoots)
            {
                if (!Directory.Exists(root)) continue;
                info.ProfileRootFound = true;
                List<string> profiles = SafeGetDirectories(root, "*");
                profiles.Sort(StringComparer.OrdinalIgnoreCase);
                int seen = 0;
                foreach (string profileDir in profiles)
                {
                    if (seen >= MaxProfilesPerBrowser)
                    {
                        result.Notes.Add(def.Name + ": profile list capped at " +
                            MaxProfilesPerBrowser + " profiles; remaining profiles were not scanned.");
                        break;
                    }
                    bool counted = def.IsFirefox
                        ? CollectFirefoxProfile(def, profileDir, info, result)
                        : CollectChromiumProfile(def, profileDir, info, result);
                    if (counted) { seen++; info.ProfileCount++; }
                }
            }

            if (info.ExecutablePath.Length == 0 && !info.ProfileRootFound)
                info.Note = "Not detected (no App Paths registration and no profile folder). " +
                    "Portable/custom-profile installs are not covered.";
            else if (info.ExecutablePath.Length == 0)
                info.Note = "Profile data found, but no App Paths executable registration.";
            else if (!info.ProfileRootFound)
                info.Note = "Installed, but no profile folder found for the current Windows user.";
            result.Browsers.Add(info);
        }

        static string FindAppPath(string exe)
        {
            string sub = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe;
            string[] hives = { "HKLM64", "HKLM", "HKCU" };
            foreach (string hive in hives)
            {
                RegistryKey baseKey = null;
                try
                {
                    if (hive == "HKLM64")
                        baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                    else if (hive == "HKLM")
                        baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
                    else
                        baseKey = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);
                    using (RegistryKey key = baseKey.OpenSubKey(sub))
                    {
                        if (key == null) continue;
                        string value = key.GetValue(null) as string;
                        if (!string.IsNullOrWhiteSpace(value))
                            return Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
                    }
                }
                catch { /* try next hive */ }
                finally { if (baseKey != null) baseKey.Dispose(); }
            }
            return null;
        }

        static List<string> SafeGetDirectories(string root, string pattern)
        {
            List<string> list = new List<string>();
            try
            {
                if (Directory.Exists(root))
                    list.AddRange(Directory.GetDirectories(root, pattern));
            }
            catch { /* locked/inaccessible root: treated as not found, noted by caller state */ }
            return list;
        }

        static string ReadJsonFile(string path, List<string> notes, string label)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists) return null;
                if (fi.Length > MaxJsonBytes)
                {
                    notes.Add(label + ": file larger than 8 MB, skipped (" + path + ").");
                    return null;
                }
                // Shared read: the browser may hold the file open; never lock or modify it.
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader reader = new StreamReader(fs, Encoding.UTF8, true))
                    return reader.ReadToEnd();
            }
            catch (Exception ex)
            {
                notes.Add(label + ": could not read " + path + " (" + ex.GetType().Name +
                    "). It may be locked or corrupt; nothing was changed.");
                return null;
            }
        }

        // ---------- Chromium (Chrome / Edge) ----------

        static bool CollectChromiumProfile(BrowserDef def, string profileDir,
            BrowserInfo info, BrowserAccountPostureResult result)
        {
            string extRoot = Path.Combine(profileDir, "Extensions");
            if (!Directory.Exists(extRoot)) return false;
            string profileName = Path.GetFileName(profileDir);
            List<string> idDirs = SafeGetDirectories(extRoot, "*");
            idDirs.Sort(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            foreach (string idDir in idDirs)
            {
                if (count >= MaxExtensionsPerProfile || result.Extensions.Count >= MaxExtensionsTotal)
                {
                    result.Notes.Add(def.Name + " / " + profileName +
                        ": extension list capped; remaining extensions were not scanned.");
                    break;
                }
                // Newest version folder per extension ID = the installed copy;
                // older leftover version folders are ignored, not double-counted.
                string manifestPath = null;
                DateTime newest = DateTime.MinValue;
                foreach (string versionDir in SafeGetDirectories(idDir, "*"))
                {
                    string candidate = Path.Combine(versionDir, "manifest.json");
                    try
                    {
                        if (!File.Exists(candidate)) continue;
                        DateTime written = File.GetLastWriteTimeUtc(candidate);
                        if (written > newest) { newest = written; manifestPath = candidate; }
                    }
                    catch { /* unreadable version folder: skip it, keep scanning */ }
                }
                if (manifestPath == null) continue;
                ExtensionInfo ext = ParseChromiumManifest(def, profileName,
                    Path.GetFileName(idDir), manifestPath, newest, result.Notes);
                result.Extensions.Add(ext);
                info.ExtensionCount++;
                count++;
            }
            return true;
        }

        static ExtensionInfo ParseChromiumManifest(BrowserDef def, string profile, string id,
            string manifestPath, DateTime manifestWrittenUtc, List<string> notes)
        {
            ExtensionInfo ext = new ExtensionInfo {
                Browser = def.Name, Profile = profile, Id = id, State = "Unknown",
                Name = id, Source = "unknown"
            };
            List<string> flagsEn = new List<string>();
            List<string> flagsVn = new List<string>();
            int score = 0;
            string text = ReadJsonFile(manifestPath, notes, def.Name + " extension " + id);
            JObject manifest = null;
            if (text != null)
            {
                try { manifest = JObject.Parse(text); }
                catch (Exception ex)
                {
                    notes.Add(def.Name + " extension " + id + ": manifest.json is not valid JSON (" +
                        ex.GetType().Name + "); listed for review, profile untouched.");
                }
            }
            if (manifest == null)
            {
                ext.Badge = "REVIEW";
                ext.ExplanationEn = "Manifest could not be read/parsed, so permissions are unknown. " +
                    "Check this extension in the browser's extensions page.";
                ext.ExplanationVn = "Không đọc/phân tích được manifest nên chưa rõ quyền. " +
                    "Hãy kiểm tra extension này trong trang quản lý extension của trình duyệt.";
                ext.Detail = "Manifest: " + manifestPath;
                return ext;
            }

            ext.Name = ResolveChromiumName(manifest, manifestPath, id);
            ext.Version = JsonString(manifest, "version");
            string updateUrl = JsonString(manifest, "update_url");
            ext.Source = updateUrl.Length > 0 ? HostOf(updateUrl) : "no update_url";
            int manifestVersion = JsonInt(manifest, "manifest_version");

            List<string> permissions = new List<string>();
            List<string> hostPatterns = new List<string>();
            foreach (string p in JsonStringArray(manifest, "permissions"))
            {
                // MV2 declares host patterns inside "permissions".
                if (IsHostPattern(p)) hostPatterns.Add(p); else permissions.Add(p);
            }
            hostPatterns.AddRange(JsonStringArray(manifest, "host_permissions"));
            List<string> contentMatches = new List<string>();
            JArray scripts = manifest["content_scripts"] as JArray;
            if (scripts != null)
                foreach (JToken script in scripts)
                {
                    JObject obj = script as JObject;
                    if (obj != null) contentMatches.AddRange(JsonStringArray(obj, "matches"));
                }
            List<string> optional = JsonStringArray(manifest, "optional_permissions");

            ext.Permissions = permissions.Count > 0 ? string.Join(", ", permissions.ToArray()) : "(none declared)";
            List<string> allHosts = new List<string>(hostPatterns);
            allHosts.AddRange(contentMatches);
            ext.HostAccess = allHosts.Count > 0 ? string.Join(", ", allHosts.ToArray()) : "(none declared)";

            bool broad = false;
            foreach (string h in allHosts) if (IsBroadHost(h)) broad = true;
            if (broad)
            {
                score += 3;
                flagsEn.Add("broad host access (can read/change data on all or most websites)");
                flagsVn.Add("quyền truy cập website rất rộng (đọc/sửa dữ liệu trên mọi hoặc hầu hết website)");
            }
            List<string> sensitive = new List<string>();
            foreach (string p in permissions)
                foreach (string s in SensitivePermissions)
                    if (string.Equals(p, s, StringComparison.OrdinalIgnoreCase)) sensitive.Add(p);
            if (sensitive.Count > 0)
            {
                score += Math.Min(3, sensitive.Count);
                flagsEn.Add("sensitive permission(s): " + string.Join(", ", sensitive.ToArray()));
                flagsVn.Add("quyền nhạy cảm: " + string.Join(", ", sensitive.ToArray()));
            }
            List<string> optionalSensitive = new List<string>();
            foreach (string p in optional)
            {
                if (IsBroadHost(p)) optionalSensitive.Add(p);
                foreach (string sens in SensitivePermissions)
                    if (string.Equals(p, sens, StringComparison.OrdinalIgnoreCase)) optionalSensitive.Add(p);
            }
            if (optionalSensitive.Count > 0)
            {
                score += 1;
                flagsEn.Add("optional permission(s) that can be granted later: " +
                    string.Join(", ", optionalSensitive.ToArray()));
                flagsVn.Add("quyền tùy chọn có thể được cấp sau: " +
                    string.Join(", ", optionalSensitive.ToArray()));
            }
            if (updateUrl.Length == 0)
            {
                score += 1;
                flagsEn.Add("no update_url (not updated through a store/update server; " +
                    "may be sideloaded, unpacked, or a built-in component)");
                flagsVn.Add("không có update_url (không cập nhật qua store/máy chủ cập nhật; " +
                    "có thể cài ngoài, unpacked, hoặc là thành phần tích hợp)");
            }
            if (manifestVersion == 2)
            {
                score += 1;
                flagsEn.Add("Manifest V2 (older extension platform, being phased out)");
                flagsVn.Add("Manifest V2 (nền tảng extension cũ, đang bị loại bỏ dần)");
            }
            if (manifestWrittenUtc != DateTime.MinValue &&
                (DateTime.UtcNow - manifestWrittenUtc).TotalDays > StaleDays)
            {
                score += 1;
                flagsEn.Add("manifest files not updated in over 2 years (check the store for a newer version)");
                flagsVn.Add("file manifest không cập nhật hơn 2 năm (kiểm tra store xem có bản mới hơn)");
            }

            ext.Badge = score >= 4 ? "HIGH-ATTENTION" : score >= 1 ? "REVIEW" : "LOW";
            ext.ExplanationEn = flagsEn.Count == 0
                ? "No broad host access or sensitive permission observed in the manifest. " +
                  "This is an observation, not a safety guarantee."
                : "Review prompt, not an accusation: " + string.Join("; ", flagsEn.ToArray()) +
                  ". Many legitimate extensions (e.g. ad blockers, password managers) need broad access.";
            ext.ExplanationVn = flagsVn.Count == 0
                ? "Không thấy quyền truy cập website rộng hoặc quyền nhạy cảm trong manifest. " +
                  "Đây là quan sát, không phải bảo đảm an toàn."
                : "Gợi ý kiểm tra, không phải kết luận xấu: " + string.Join("; ", flagsVn.ToArray()) +
                  ". Nhiều extension hợp lệ (chặn quảng cáo, quản lý mật khẩu) cần quyền rộng.";
            ext.Detail = "ID: " + id + "\r\nProfile: " + profile + "\r\nManifest: " + manifestPath +
                "\r\nManifest version: " + (manifestVersion > 0 ? manifestVersion.ToString(CultureInfo.InvariantCulture) : "unknown") +
                "\r\nUpdate URL: " + (updateUrl.Length > 0 ? updateUrl : "(none)") +
                "\r\nPermissions: " + ext.Permissions +
                "\r\nHost access: " + ext.HostAccess +
                (optional.Count > 0 ? "\r\nOptional permissions (granted only if you approved): " +
                    string.Join(", ", optional.ToArray()) : string.Empty) +
                "\r\nEnabled state is not read from the profile (that would require parsing " +
                "browser preference stores); check the browser extensions page.";
            return ext;
        }

        static string ResolveChromiumName(JObject manifest, string manifestPath, string id)
        {
            string name = JsonString(manifest, "name");
            if (name.Length == 0) name = JsonString(manifest, "short_name");
            if (name.StartsWith("__MSG_", StringComparison.Ordinal) &&
                name.EndsWith("__", StringComparison.Ordinal) && name.Length > 8)
            {
                string key = name.Substring(6, name.Length - 8);
                string dir = Path.GetDirectoryName(manifestPath);
                string[] locales = { "en", "en_US" };
                string defaultLocale = JsonString(manifest, "default_locale");
                List<string> tryLocales = new List<string>();
                if (defaultLocale.Length > 0) tryLocales.Add(defaultLocale);
                tryLocales.AddRange(locales);
                foreach (string locale in tryLocales)
                {
                    string messages = Path.Combine(dir, "_locales", locale, "messages.json");
                    string text = ReadJsonFile(messages, new List<string>(), "locale");
                    if (text == null) continue;
                    try
                    {
                        JObject root = JObject.Parse(text);
                        JObject entry = root[key] as JObject;
                        if (entry != null)
                        {
                            string message = JsonString(entry, "message");
                            if (message.Length > 0) return message;
                        }
                    }
                    catch { /* fall through to ID display */ }
                }
                return id + " (localized name not resolved)";
            }
            return name.Length > 0 ? name : id;
        }

        // ---------- Firefox ----------

        static bool CollectFirefoxProfile(BrowserDef def, string profileDir,
            BrowserInfo info, BrowserAccountPostureResult result)
        {
            string dbPath = Path.Combine(profileDir, "extensions.json");
            if (!File.Exists(dbPath)) return false;
            string profileName = Path.GetFileName(profileDir);
            string text = ReadJsonFile(dbPath, result.Notes, "Firefox profile " + profileName);
            if (text == null) return true;
            JObject root = null;
            try { root = JObject.Parse(text); }
            catch (Exception ex)
            {
                result.Notes.Add("Firefox profile " + profileName +
                    ": extensions.json is not valid JSON (" + ex.GetType().Name +
                    "); skipped, profile untouched.");
                return true;
            }
            JArray addons = root["addons"] as JArray;
            if (addons == null) return true;
            int count = 0;
            foreach (JToken token in addons)
            {
                JObject addon = token as JObject;
                if (addon == null) continue;
                if (!string.Equals(JsonString(addon, "type"), "extension",
                    StringComparison.OrdinalIgnoreCase))
                    continue; // themes/dictionaries/locales are not extensions
                if (count >= MaxExtensionsPerProfile || result.Extensions.Count >= MaxExtensionsTotal)
                {
                    result.Notes.Add("Firefox / " + profileName +
                        ": extension list capped; remaining extensions were not scanned.");
                    break;
                }
                result.Extensions.Add(ParseFirefoxAddon(def, profileName, addon, dbPath));
                info.ExtensionCount++;
                count++;
            }
            return true;
        }

        static ExtensionInfo ParseFirefoxAddon(BrowserDef def, string profile, JObject addon, string dbPath)
        {
            ExtensionInfo ext = new ExtensionInfo {
                Browser = def.Name, Profile = profile,
                Id = JsonString(addon, "id"), Version = JsonString(addon, "version"),
                Permissions = "not assessed (Firefox granted permissions are not read)",
                HostAccess = "not assessed"
            };
            JObject locale = addon["defaultLocale"] as JObject;
            ext.Name = locale != null ? JsonString(locale, "name") : string.Empty;
            if (ext.Name.Length == 0) ext.Name = ext.Id.Length > 0 ? ext.Id : "(unnamed)";
            bool? active = JsonBool(addon, "active");
            bool? appDisabled = JsonBool(addon, "appDisabled");
            ext.State = appDisabled == true ? "Disabled by Firefox"
                : active == true ? "Active" : active == false ? "Inactive" : "Unknown";
            string sourceUri = JsonString(addon, "sourceURI");
            string updateUrl = JsonString(addon, "updateURL");
            string location = JsonString(addon, "location");
            ext.Source = sourceUri.Length > 0 ? HostOf(sourceUri)
                : location.Length > 0 ? location : "unknown";

            List<string> flagsEn = new List<string>();
            List<string> flagsVn = new List<string>();
            int score = 0;
            bool builtin = location.StartsWith("app-builtin", StringComparison.OrdinalIgnoreCase) ||
                location.StartsWith("app-system", StringComparison.OrdinalIgnoreCase);
            if (!builtin && sourceUri.Length > 0 &&
                sourceUri.IndexOf("addons.mozilla.org", StringComparison.OrdinalIgnoreCase) < 0)
            {
                score += 2;
                flagsEn.Add("installed from outside addons.mozilla.org (" + HostOf(sourceUri) + ")");
                flagsVn.Add("cài từ ngoài addons.mozilla.org (" + HostOf(sourceUri) + ")");
            }
            else if (!builtin && sourceUri.Length == 0)
            {
                score += 1;
                flagsEn.Add("install source not recorded (may be sideloaded or policy-deployed)");
                flagsVn.Add("không ghi nguồn cài đặt (có thể cài ngoài hoặc triển khai bằng policy)");
            }
            if (appDisabled == true)
            {
                score += 1;
                flagsEn.Add("disabled by Firefox (incompatible or blocked)");
                flagsVn.Add("bị Firefox vô hiệu hóa (không tương thích hoặc bị chặn)");
            }
            long updateMs = JsonLong(addon, "updateDate");
            if (updateMs > 0)
            {
                DateTime updated = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                    .AddMilliseconds(updateMs);
                if ((DateTime.UtcNow - updated).TotalDays > StaleDays)
                {
                    score += 1;
                    flagsEn.Add("not updated in over 2 years (check addons.mozilla.org for a newer version)");
                    flagsVn.Add("không cập nhật hơn 2 năm (kiểm tra addons.mozilla.org)");
                }
            }

            // Permissions were not assessed, so LOW would be a fake
            // all-clear: minimum badge is REVIEW (unknown permissions).
            ext.Badge = score >= 4 ? "HIGH-ATTENTION" : "REVIEW";
            ext.ExplanationEn = (flagsEn.Count == 0
                ? "No source/state concern observed, but permissions are unknown. "
                : "Review prompt, not an accusation: " + string.Join("; ", flagsEn.ToArray()) + ". ") +
                "Firefox granted permissions/host access were not assessed by this app.";
            ext.ExplanationVn = (flagsVn.Count == 0
                ? "Không thấy lo ngại về nguồn/trạng thái. "
                : "Gợi ý kiểm tra, không phải kết luận xấu: " + string.Join("; ", flagsVn.ToArray()) + ". ") +
                "Ứng dụng không đánh giá quyền truy cập website của Firefox.";
            ext.Detail = "ID: " + ext.Id + "\r\nProfile: " + profile +
                "\r\nRegistry: " + dbPath +
                "\r\nLocation: " + (location.Length > 0 ? location : "unknown") +
                "\r\nSource URI: " + (sourceUri.Length > 0 ? sourceUri : "(none recorded)") +
                "\r\nUpdate URL: " + (updateUrl.Length > 0 ? updateUrl : "(none recorded)");
            return ext;
        }

        // ---------- local accounts ----------

        static void CollectAccounts(BrowserAccountPostureResult result)
        {
            HashSet<string> adminNames = CollectAdministratorMembers(result);
            string query = "SELECT Name, FullName, Disabled, Lockout, PasswordRequired, " +
                "PasswordExpires, PasswordChangeable, LocalAccount, SID, Description " +
                "FROM Win32_UserAccount WHERE LocalAccount = True";
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
            using (ManagementObjectCollection rows = searcher.Get())
            {
                foreach (ManagementBaseObject row in rows)
                {
                    using (row)
                    {
                        LocalAccountInfo account = new LocalAccountInfo {
                            Name = WmiString(row, "Name"),
                            FullName = WmiString(row, "FullName"),
                            Disabled = WmiBool(row, "Disabled") == true,
                            Lockout = WmiBool(row, "Lockout") == true,
                            PasswordRequired = WmiBool(row, "PasswordRequired"),
                            PasswordExpires = WmiBool(row, "PasswordExpires"),
                            PasswordChangeable = WmiBool(row, "PasswordChangeable"),
                            Sid = WmiString(row, "SID")
                        };
                        account.Kind = account.Sid.EndsWith("-500", StringComparison.Ordinal)
                            ? "Built-in Administrator"
                            : account.Sid.EndsWith("-501", StringComparison.Ordinal)
                                ? "Built-in Guest" : "Local account";
                        account.IsAdministrator =
                            adminNames.Contains(account.Name) ||
                            account.Kind == "Built-in Administrator";
                        BuildAccountObservation(account);
                        result.Accounts.Add(account);
                    }
                }
            }
            result.Accounts.Sort(delegate (LocalAccountInfo a, LocalAccountInfo b)
            {
                int byAdmin = b.IsAdministrator.CompareTo(a.IsAdministrator);
                return byAdmin != 0 ? byAdmin
                    : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }

        static HashSet<string> CollectAdministratorMembers(BrowserAccountPostureResult result)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string groupName = null;
            string groupDomain = null;
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                "SELECT Name, Domain FROM Win32_Group WHERE LocalAccount = True AND SID = 'S-1-5-32-544'"))
            using (ManagementObjectCollection rows = searcher.Get())
            {
                foreach (ManagementBaseObject row in rows)
                {
                    using (row)
                    {
                        groupName = WmiString(row, "Name");
                        groupDomain = WmiString(row, "Domain");
                    }
                }
            }
            if (string.IsNullOrEmpty(groupName))
            {
                result.Notes.Add("Administrators group (S-1-5-32-544) not found via WMI; " +
                    "admin membership is shown from account kind only.");
                return names;
            }
            string groupComponent = "Win32_Group.Domain='" + WqlEscape(groupDomain) +
                "',Name='" + WqlEscape(groupName) + "'";
            string query = "SELECT PartComponent FROM Win32_GroupUser WHERE GroupComponent = \"" +
                groupComponent + "\"";
            using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
            using (ManagementObjectCollection rows = searcher.Get())
            {
                foreach (ManagementBaseObject row in rows)
                {
                    using (row)
                    {
                        string part = WmiString(row, "PartComponent");
                        string memberName = ExtractWmiKey(part, "Name");
                        string memberDomain = ExtractWmiKey(part, "Domain");
                        if (memberName.Length == 0) continue;
                        names.Add(memberName);
                        result.AdministratorMembers.Add(memberDomain.Length > 0
                            ? memberDomain + "\\" + memberName : memberName);
                    }
                }
            }
            return names;
        }

        static void BuildAccountObservation(LocalAccountInfo account)
        {
            List<string> en = new List<string>();
            List<string> vn = new List<string>();
            if (account.Kind == "Built-in Administrator" && !account.Disabled)
            {
                en.Add("built-in Administrator is enabled; prefer a named admin account and keep this disabled");
                vn.Add("tài khoản Administrator tích hợp đang bật; nên dùng tài khoản admin có tên riêng và tắt tài khoản này");
            }
            if (account.Kind == "Built-in Guest" && !account.Disabled)
            {
                en.Add("Guest account is enabled; disable it unless it is deliberately needed");
                vn.Add("tài khoản Guest đang bật; hãy tắt trừ khi thật sự cần");
            }
            if (account.IsAdministrator && !account.Disabled &&
                account.Kind == "Local account")
            {
                en.Add("enabled local administrator; use a standard account for daily work where possible");
                vn.Add("quản trị viên cục bộ đang bật; nên dùng tài khoản thường cho công việc hằng ngày");
            }
            if (account.PasswordRequired == false && !account.Disabled)
            {
                en.Add("password not required for this account");
                vn.Add("tài khoản này không bắt buộc mật khẩu");
            }
            if (account.Lockout)
            {
                en.Add("currently locked out (repeated failed sign-ins or policy)");
                vn.Add("đang bị khóa (đăng nhập sai nhiều lần hoặc do policy)");
            }
            if (account.Disabled)
            {
                en.Add("disabled");
                vn.Add("đang bị vô hiệu hóa");
            }
            account.ObservationEn = en.Count > 0
                ? string.Join("; ", en.ToArray()) + "."
                : "No account-state concern observed.";
            account.ObservationVn = vn.Count > 0
                ? string.Join("; ", vn.ToArray()) + "."
                : "Không thấy lo ngại về trạng thái tài khoản.";
        }

        // ---------- password / lockout policy (NetUserModalsGet) ----------

        [StructLayout(LayoutKind.Sequential)]
        struct UserModalsInfo0 {
            public uint MinPasswordLength;
            public uint MaxPasswordAgeSeconds;
            public uint MinPasswordAgeSeconds;
            public uint ForceLogoffSeconds;
            public uint PasswordHistoryLength;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct UserModalsInfo3 {
            public uint LockoutDurationSeconds;
            public uint LockoutObservationWindowSeconds;
            public uint LockoutThreshold;
        }

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        static extern int NetUserModalsGet(string serverName, uint level, out IntPtr buffer);

        [DllImport("netapi32.dll")]
        static extern int NetApiBufferFree(IntPtr buffer);

        static string CollectPasswordPolicy()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Local password & lockout policy (NetUserModalsGet, no shell parsing):");
            IntPtr buffer = IntPtr.Zero;
            try
            {
                int status = NetUserModalsGet(null, 0, out buffer);
                if (status == 0 && buffer != IntPtr.Zero)
                {
                    UserModalsInfo0 info = (UserModalsInfo0)Marshal.PtrToStructure(
                        buffer, typeof(UserModalsInfo0));
                    sb.AppendLine("- Minimum password length: " + info.MinPasswordLength +
                        (info.MinPasswordLength == 0 ? " (no minimum enforced)" : string.Empty));
                    sb.AppendLine("- Maximum password age: " + FormatAge(info.MaxPasswordAgeSeconds));
                    sb.AppendLine("- Minimum password age: " + FormatAge(info.MinPasswordAgeSeconds));
                    sb.AppendLine("- Password history remembered: " + info.PasswordHistoryLength);
                    sb.AppendLine("- Force logoff after: " + FormatAge(info.ForceLogoffSeconds));
                }
                else
                {
                    sb.AppendLine("- Password policy not available (NetUserModalsGet level 0 returned " +
                        status + ").");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("- Password policy not available (" + ex.GetType().Name + ").");
            }
            finally
            {
                if (buffer != IntPtr.Zero) NetApiBufferFree(buffer);
                buffer = IntPtr.Zero;
            }
            try
            {
                int status = NetUserModalsGet(null, 3, out buffer);
                if (status == 0 && buffer != IntPtr.Zero)
                {
                    UserModalsInfo3 info = (UserModalsInfo3)Marshal.PtrToStructure(
                        buffer, typeof(UserModalsInfo3));
                    sb.AppendLine("- Account lockout threshold: " + info.LockoutThreshold +
                        (info.LockoutThreshold == 0
                            ? " (0 = accounts never lock out; consider a threshold such as 10)"
                            : " failed sign-ins"));
                    sb.AppendLine("- Lockout duration: " + FormatAge(info.LockoutDurationSeconds));
                    sb.AppendLine("- Lockout observation window: " +
                        FormatAge(info.LockoutObservationWindowSeconds));
                }
                else
                {
                    sb.AppendLine("- Lockout policy not available (NetUserModalsGet level 3 returned " +
                        status + ").");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine("- Lockout policy not available (" + ex.GetType().Name + ").");
            }
            finally
            {
                if (buffer != IntPtr.Zero) NetApiBufferFree(buffer);
            }
            sb.AppendLine("Domain/Entra policy can override local values for domain accounts; " +
                "complexity requirements are not exposed by this API and are not guessed.");
            sb.AppendLine("Chính sách domain/Entra có thể ghi đè giá trị cục bộ; yêu cầu độ phức tạp " +
                "mật khẩu không được API này cung cấp nên không suy đoán.");
            return sb.ToString();
        }

        static string FormatAge(uint seconds)
        {
            if (seconds == uint.MaxValue) return "never / unlimited";
            if (seconds == 0) return "0 (none)";
            if (seconds % 86400 == 0) return (seconds / 86400) + " day(s)";
            if (seconds % 3600 == 0) return (seconds / 3600) + " hour(s)";
            if (seconds % 60 == 0) return (seconds / 60) + " minute(s)";
            return seconds + " second(s)";
        }

        // ---------- CSV ----------

        public static string BuildCsv(BrowserAccountPostureResult result)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Section,Browser/Profile,Name,Version/Kind,State,Source/Admin,Badge/Disabled,Permissions/Observation,HostAccess,Explanation");
            foreach (ExtensionInfo ext in result.Extensions)
            {
                sb.AppendLine(string.Join(",", new[] {
                    Csv("Extension"), Csv(ext.Browser + " / " + ext.Profile), Csv(ext.Name),
                    Csv(ext.Version), Csv(ext.State), Csv(ext.Source), Csv(ext.Badge),
                    Csv(ext.Permissions), Csv(ext.HostAccess), Csv(ext.ExplanationEn)
                }));
            }
            foreach (LocalAccountInfo account in result.Accounts)
            {
                sb.AppendLine(string.Join(",", new[] {
                    Csv("Account"), Csv(account.Sid), Csv(account.Name), Csv(account.Kind),
                    Csv(account.Lockout ? "Locked out" : "Not locked out"),
                    Csv(account.IsAdministrator ? "Administrator" : "Standard"),
                    Csv(account.Disabled ? "Disabled" : "Enabled"),
                    Csv(account.ObservationEn), Csv(string.Empty), Csv(account.ObservationVn)
                }));
            }
            return sb.ToString();
        }

        static string Csv(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string v = value.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ");
            return v.IndexOfAny(new[] { ',', '"', ';' }) >= 0 ? "\"" + v + "\"" : v;
        }

        // ---------- small parsing helpers ----------

        static bool IsHostPattern(string value)
        {
            return value != null && (value == "<all_urls>" ||
                value.IndexOf("://", StringComparison.Ordinal) >= 0);
        }

        static bool IsBroadHost(string pattern)
        {
            if (string.IsNullOrEmpty(pattern)) return false;
            string p = pattern.Trim().ToLowerInvariant();
            return p == "<all_urls>" || p == "*://*/*" || p == "http://*/*" ||
                p == "https://*/*" || p == "*://*.com/*" || p.EndsWith("://*/*", StringComparison.Ordinal);
        }

        static string HostOf(string url)
        {
            try
            {
                Uri uri = new Uri(url);
                return uri.Host.Length > 0 ? uri.Host : url;
            }
            catch { return url; }
        }

        static string JsonString(JObject obj, string key)
        {
            JToken token = obj[key];
            if (token == null || token.Type == JTokenType.Null) return string.Empty;
            return token.ToString().Trim();
        }

        static int JsonInt(JObject obj, string key)
        {
            JToken token = obj[key];
            int value;
            return token != null && int.TryParse(token.ToString(),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        static long JsonLong(JObject obj, string key)
        {
            JToken token = obj[key];
            long value;
            return token != null && long.TryParse(token.ToString(),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : 0;
        }

        static bool? JsonBool(JObject obj, string key)
        {
            JToken token = obj[key];
            if (token == null || token.Type == JTokenType.Null) return null;
            bool value;
            return bool.TryParse(token.ToString(), out value) ? (bool?)value : null;
        }

        static List<string> JsonStringArray(JObject obj, string key)
        {
            List<string> list = new List<string>();
            JArray array = obj[key] as JArray;
            if (array == null) return list;
            foreach (JToken token in array)
            {
                string value = token == null ? string.Empty : token.ToString().Trim();
                if (value.Length > 0) list.Add(value);
            }
            return list;
        }

        static string WmiString(ManagementBaseObject row, string key)
        {
            try
            {
                object value = row[key];
                return value == null ? string.Empty : value.ToString().Trim();
            }
            catch { return string.Empty; }
        }

        static bool? WmiBool(ManagementBaseObject row, string key)
        {
            try
            {
                object value = row[key];
                if (value == null) return null;
                return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
            }
            catch { return null; }
        }

        static string WqlEscape(string value)
        {
            return (value ?? string.Empty).Replace("\\", "\\\\").Replace("'", "\\'");
        }

        static string ExtractWmiKey(string partComponent, string key)
        {
            if (string.IsNullOrEmpty(partComponent)) return string.Empty;
            string marker = key + "=\"";
            int start = partComponent.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return string.Empty;
            start += marker.Length;
            int end = partComponent.IndexOf('"', start);
            return end > start ? partComponent.Substring(start, end - start) : string.Empty;
        }
    }
}
