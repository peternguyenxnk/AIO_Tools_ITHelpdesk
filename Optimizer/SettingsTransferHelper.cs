using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Export / import of app settings as a portable JSON file
    /// (schema version 1), so a technician can carry the same setup
    /// to another PC.
    ///
    /// Exported: the Options settings (language, theme, behaviour,
    /// tool switches, tweak states, execution-control lists, CIS
    /// profile), the report identity (organization, auditor reply
    /// email, report output folder) and the report redaction
    /// (masking) toggles.
    ///
    /// Never exported, by allowlist construction: channel secrets
    /// (webhook URLs, bot tokens, SMTP password/username, channel
    /// IDs), DPAPI-protected secrets, and machine-specific values
    /// (apps folder, folder-observer path/exclusions, internal DNS).
    /// Import therefore also never touches the channel
    /// configuration already on the target PC.
    ///
    /// Import validates the whole file (schema, exact key sets,
    /// value types and ranges) before changing anything: a wrong or
    /// corrupt file changes nothing. Before applying, the current
    /// settings are backed up in the same export format, so the
    /// backup file itself can be imported to undo. If applying
    /// fails halfway, the previous values are re-applied.
    /// </summary>
    internal static class SettingsTransferHelper {
        internal const int SchemaVersion = 1;
        const string ExportKind = "settings-export";
        const string ExportApp = "AIO_Tools_ITHelpdesk";
        const long MaxImportBytes = 1024 * 1024;
        const int MaxListItems = 500;
        const int MaxListItemLength = 256;

        // Explicit allowlist of boolean Options properties. A future
        // Options property is NOT exported until it is added here on
        // purpose, so a new secret-bearing field can never leak into
        // an export by accident.
        static readonly string[] BoolOptionNames = {
            "EnableTray", "AutoStart", "UpdateOnLaunch",
            "DisableIndicium", "DisableAppsTool", "DisableHostsEditor",
            "DisableUWPApps", "DisableStartupTool", "DisableCleaner",
            "DisableIntegrator", "DisablePinger",
            "EnablePerformanceTweaks", "DisableNetworkThrottling",
            "DisableSystemRestore", "DisablePrintService",
            "DisableMediaPlayerSharing", "DisableErrorReporting",
            "DisableHomeGroup", "DisableSuperfetch",
            "DisableTelemetryTasks", "DisableDefenderTelemetry",
            "DisableCompatibilityAssistant", "DisableFaxService",
            "DisableSmartScreen", "DisableCloudClipboard",
            "DisableStickyKeys", "DisableHibernation", "DisableSMB1",
            "DisableSMB2", "DisableNTFSTimeStamp", "DisableSearch",
            "EnableUtcTime", "ShowAllTrayIcons", "RemoveMenusDelay",
            "DisableOffice2016Telemetry", "DisableVisualStudioTelemetry",
            "DisableFirefoxTemeletry", "DisableChromeTelemetry",
            "DisableNVIDIATelemetry", "DisableEdgeDiscoverBar",
            "DisableEdgeTelemetry", "DisableOneDrive",
            "EnableLegacyVolumeSlider", "DisableQuickAccessHistory",
            "DisableStartMenuAds", "UninstallOneDrive",
            "DisableMyPeople", "DisableAutomaticUpdates",
            "ExcludeDrivers", "DisableTelemetryServices",
            "DisablePrivacyOptions", "DisableCortana",
            "DisableSensorServices", "DisableWindowsInk",
            "DisableSpellingTyping", "DisableXboxLive",
            "DisableGameBar", "DisableInsiderService",
            "DisableStoreUpdates", "EnableLongPaths",
            "RemoveCastToDevice", "EnableGamingMode",
            "RestoreClassicPhotoViewer", "DisableModernStandby",
            "HideTaskbarWeather", "HideTaskbarSearch",
            "DisableNewsInterests", "TaskbarToLeft",
            "DisableSnapAssist", "DisableWidgets", "DisableChat",
            "ClassicMenu", "DisableTPMCheck", "CompactMode",
            "DisableStickers", "DisableVBS", "DisableCoPilotAI",
            "DisableHPET", "EnableLoginVerbose",
            "EnableRegistryBackups"
        };

        static readonly string[] NullableBoolOptionNames = {
            "ObserverCreated", "ObserverModified", "ObserverDeleted",
            "ObserverRenamed", "ObserverExclusionsEnabled"
        };

        static readonly string[] ListOptionNames = {
            "BlockedExtensions", "BlockedInterpreters", "BlockedLOLBins"
        };

        static readonly string[] BlockActionNames = {
            "OpenWithNotepad", "OpenWithBlocker", "DenyExecute",
            "RunInSandbox"
        };

        internal sealed class ImportPlan {
            internal JObject Root;
            // "options.LanguageCode"-style keys whose value differs
            // from the current settings, for the confirm dialog.
            internal List<string> ChangedKeys = new List<string>();
            internal string LanguageCode = string.Empty;
            internal string ThemeMode = string.Empty;
            internal string Organization = string.Empty;
        }

        // ---------------------------------------------------- export

        internal static string BuildExportJson()
        {
            JObject root = BuildSnapshot();
            root["exportedAtUtc"] = DateTime.UtcNow.ToString(
                "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            return root.ToString(Formatting.Indented);
        }

        internal static void ExportToFile(string path)
        {
            WriteFileAtomically(path, BuildExportJson());
        }

        static JObject BuildSnapshot()
        {
            Options options = OptionsHelper.CurrentOptions ?? new Options();
            ReportAppConfig report = LoadReportConfigChecked();
            ReportRedactionOptions redaction = ReportRedactionHelper.Load();

            JObject opts = new JObject();
            opts["LanguageCode"] = options.LanguageCode.ToString();
            opts["ThemeMode"] = options.ThemeMode.ToString();
            opts["ThemeArgb"] = options.Theme.ToArgb();
            foreach (string name in BoolOptionNames)
                opts[name] = (bool)GetOptionProperty(name).GetValue(options, null);
            foreach (string name in NullableBoolOptionNames)
            {
                bool? value = (bool?)GetOptionProperty(name).GetValue(options, null);
                opts[name] = value.HasValue ? (JToken)value.Value : JValue.CreateNull();
            }
            foreach (string name in ListOptionNames)
            {
                List<string> list =
                    (List<string>)GetOptionProperty(name).GetValue(options, null);
                JArray array = new JArray();
                if (list != null)
                    foreach (string item in list)
                        array.Add(item ?? string.Empty);
                opts[name] = array;
            }
            opts["BlockExtensionAction"] =
                string.IsNullOrEmpty(options.BlockExtensionAction)
                    ? "OpenWithNotepad" : options.BlockExtensionAction;
            opts["CisScoringProfile"] =
                string.IsNullOrEmpty(options.CisScoringProfile)
                    ? "Windows11" : options.CisScoringProfile;

            JObject root = new JObject();
            root["schemaVersion"] = SchemaVersion;
            root["app"] = ExportApp;
            root["kind"] = ExportKind;
            root["options"] = opts;
            root["report"] = new JObject {
                { "organization", report.Organization ?? string.Empty },
                { "auditorReplyEmail", report.AuditorReplyEmail ?? string.Empty },
                { "reportOutputFolder", report.ReportOutputFolder ?? string.Empty }
            };
            root["redaction"] = new JObject {
                { "maskIpAddresses", redaction.MaskIpAddresses },
                { "maskUsernames", redaction.MaskUsernames },
                { "maskWifi", redaction.MaskWifi },
                { "maskSerials", redaction.MaskSerials }
            };
            return root;
        }

        // A corrupt config.js loads as empty defaults with a warning;
        // exporting (or overwriting) those defaults would silently
        // lose the real report identity, so refuse instead.
        static ReportAppConfig LoadReportConfigChecked()
        {
            string loadedPath, loadWarning;
            ReportAppConfig config = ConfigJsHelper.Load(out loadedPath, out loadWarning);
            if (!string.IsNullOrEmpty(loadWarning) &&
                (loadWarning.IndexOf("Syntax error", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 loadWarning.IndexOf("does not contain a valid JSON", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                throw new InvalidOperationException(
                    "The report configuration file (config.js) could not be read, " +
                    "so settings were not exported or changed. Fix or back up config.js first.");
            }
            config.EnsureDefaults();
            return config;
        }

        // ---------------------------------------------------- import

        /// <summary>
        /// Reads and fully validates an import file. Throws
        /// InvalidDataException with a user-readable reason on any
        /// problem; nothing is changed by this method.
        /// </summary>
        internal static ImportPlan ParseAndValidate(string path)
        {
            FileInfo info = new FileInfo(path);
            if (!info.Exists)
                throw new InvalidDataException("The selected file does not exist.");
            if (info.Length == 0)
                throw new InvalidDataException("The selected file is empty.");
            if (info.Length > MaxImportBytes)
                throw new InvalidDataException(
                    "The selected file is too large to be a settings export (limit 1 MB).");

            string text = File.ReadAllText(path, Encoding.UTF8);
            JObject root;
            try
            {
                using (JsonTextReader reader = new JsonTextReader(new StringReader(text)))
                {
                    root = JObject.Load(reader, new JsonLoadSettings {
                        DuplicatePropertyNameHandling =
                            DuplicatePropertyNameHandling.Error
                    });
                    if (reader.Read())
                        throw new InvalidDataException(
                            "The file contains extra data after the settings object.");
                }
            }
            catch (InvalidDataException) { throw; }
            catch (Exception ex)
            {
                throw new InvalidDataException(
                    "The file is not valid JSON (" + ex.Message + "). Nothing was changed.");
            }

            ValidateRoot(root);

            ImportPlan plan = new ImportPlan { Root = root };
            JObject opts = (JObject)root["options"];
            plan.LanguageCode = (string)opts["LanguageCode"];
            plan.ThemeMode = (string)opts["ThemeMode"];
            plan.Organization = (string)((JObject)root["report"])["organization"];
            plan.ChangedKeys = DiffKeys(BuildSnapshot(), root);
            return plan;
        }

        static void ValidateRoot(JObject root)
        {
            RequireExactKeys(root, "file",
                "schemaVersion", "app", "kind", "options", "report",
                "redaction", "exportedAtUtc");
            // exportedAtUtc is the only optional key.
            foreach (string required in new[] {
                "schemaVersion", "app", "kind", "options", "report", "redaction" })
            {
                if (root[required] == null)
                    throw Bad("missing \"" + required + "\"");
            }

            JToken version = root["schemaVersion"];
            if (version.Type != JTokenType.Integer ||
                (long)version != SchemaVersion)
            {
                throw Bad("unsupported schemaVersion (this app reads version " +
                          SchemaVersion + ")");
            }
            if (!IsString(root["app"], ExportApp))
                throw Bad("this is not an " + ExportApp + " settings file");
            if (!IsString(root["kind"], ExportKind))
                throw Bad("this is not a settings export file");
            if (root["exportedAtUtc"] != null &&
                (root["exportedAtUtc"].Type != JTokenType.String ||
                 ((string)root["exportedAtUtc"]).Length > 64))
            {
                throw Bad("\"exportedAtUtc\" must be a short string");
            }

            ValidateOptions(RequireObject(root, "options"));
            ValidateReport(RequireObject(root, "report"));
            ValidateRedaction(RequireObject(root, "redaction"));
        }

        static void ValidateOptions(JObject opts)
        {
            List<string> allowed = new List<string> {
                "LanguageCode", "ThemeMode", "ThemeArgb",
                "BlockExtensionAction", "CisScoringProfile"
            };
            allowed.AddRange(BoolOptionNames);
            allowed.AddRange(NullableBoolOptionNames);
            allowed.AddRange(ListOptionNames);
            RequireExactKeys(opts, "options", allowed.ToArray());
            foreach (string name in allowed)
                if (opts[name] == null)
                    throw Bad("options is missing \"" + name + "\"");

            string language = RequireString(opts, "LanguageCode", 8);
            LanguageCode parsedLanguage;
            if (!Enum.TryParse(language, false, out parsedLanguage) ||
                parsedLanguage.ToString() != language)
                throw Bad("options.LanguageCode \"" + language + "\" is not a known language");

            string themeMode = RequireString(opts, "ThemeMode", 8);
            if (themeMode != "Dark" && themeMode != "Light")
                throw Bad("options.ThemeMode must be \"Dark\" or \"Light\"");

            JToken argb = opts["ThemeArgb"];
            if (argb.Type != JTokenType.Integer)
                throw Bad("options.ThemeArgb must be an integer");
            long argbValue = (long)argb;
            if (argbValue < int.MinValue || argbValue > int.MaxValue ||
                ((argbValue >> 24) & 0xFF) != 0xFF)
                throw Bad("options.ThemeArgb must be an opaque ARGB color");

            foreach (string name in BoolOptionNames)
                if (opts[name].Type != JTokenType.Boolean)
                    throw Bad("options." + name + " must be true or false");
            foreach (string name in NullableBoolOptionNames)
                if (opts[name].Type != JTokenType.Boolean &&
                    opts[name].Type != JTokenType.Null)
                    throw Bad("options." + name + " must be true, false or null");
            foreach (string name in ListOptionNames)
                ValidateStringList(opts[name], "options." + name);

            string action = RequireString(opts, "BlockExtensionAction", 32);
            if (Array.IndexOf(BlockActionNames, action) < 0)
                throw Bad("options.BlockExtensionAction \"" + action + "\" is not supported");
            string profile = RequireString(opts, "CisScoringProfile", 16);
            if (profile != "Windows11" && profile != "Windows10")
                throw Bad("options.CisScoringProfile must be \"Windows11\" or \"Windows10\"");
        }

        static void ValidateReport(JObject report)
        {
            RequireExactKeys(report, "report",
                "organization", "auditorReplyEmail", "reportOutputFolder");
            RequireString(report, "organization", 200);
            string email = RequireString(report, "auditorReplyEmail", 254);
            if (email.Length > 0 && !ConfigJsHelper.IsValidEmail(email))
                throw Bad("report.auditorReplyEmail is not a valid email address");
            RequireString(report, "reportOutputFolder", 1024);
        }

        static void ValidateRedaction(JObject redaction)
        {
            string[] keys = {
                "maskIpAddresses", "maskUsernames", "maskWifi", "maskSerials"
            };
            RequireExactKeys(redaction, "redaction", keys);
            foreach (string key in keys)
            {
                if (redaction[key] == null)
                    throw Bad("redaction is missing \"" + key + "\"");
                if (redaction[key].Type != JTokenType.Boolean)
                    throw Bad("redaction." + key + " must be true or false");
            }
        }

        static void ValidateStringList(JToken token, string label)
        {
            JArray array = token as JArray;
            if (array == null)
                throw Bad(label + " must be a list of strings");
            if (array.Count > MaxListItems)
                throw Bad(label + " has too many items (limit " + MaxListItems + ")");
            foreach (JToken item in array)
            {
                if (item.Type != JTokenType.String)
                    throw Bad(label + " must contain only strings");
                string value = (string)item;
                if (value.Length > MaxListItemLength || HasControlChars(value))
                    throw Bad(label + " contains an item that is too long or has control characters");
            }
        }

        // ----------------------------------------------------- apply

        internal static string BackupFolder
        {
            get {
                return Path.Combine(SecretProtectionHelper.AppDataFolder,
                    "settings-backups");
            }
        }

        /// <summary>
        /// Backs up the current settings (same export format, so the
        /// backup can be imported to undo), then applies a validated
        /// plan. Returns the backup file path. On any failure the
        /// previous values are re-applied before rethrowing.
        /// </summary>
        internal static string Apply(ImportPlan plan)
        {
            if (plan == null) throw new ArgumentNullException("plan");
            // Fail before touching anything if config.js is corrupt.
            LoadReportConfigChecked();

            JObject previous = BuildSnapshot();
            Directory.CreateDirectory(BackupFolder);
            string backupPath = Path.Combine(BackupFolder,
                "settings-backup-" +
                DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
                ".json");
            if (File.Exists(backupPath))
            {
                backupPath = Path.Combine(BackupFolder,
                    "settings-backup-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
                    "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".json");
            }
            WriteFileAtomically(backupPath, BuildExportJson());

            try
            {
                ApplyValues(plan.Root);
            }
            catch (Exception ex)
            {
                try { ApplyValues(previous); }
                catch (Exception rollbackEx)
                {
                    throw new InvalidOperationException(
                        "Import failed (" + ex.Message + ") and rolling back also " +
                        "failed (" + rollbackEx.Message + "). Your previous settings " +
                        "are in the backup file: " + backupPath, ex);
                }
                throw new InvalidOperationException(
                    "Import failed and the previous settings were restored: " +
                    ex.Message + " Backup: " + backupPath, ex);
            }
            return backupPath;
        }

        static void ApplyValues(JObject root)
        {
            JObject opts = (JObject)root["options"];
            Options options = OptionsHelper.CurrentOptions ?? new Options();

            options.LanguageCode =
                (LanguageCode)Enum.Parse(typeof(LanguageCode),
                    (string)opts["LanguageCode"], false);
            options.ThemeMode =
                (string)opts["ThemeMode"] == "Dark" ? ThemeMode.Dark : ThemeMode.Light;
            options.Theme = Color.FromArgb((int)(long)opts["ThemeArgb"]);
            // The imported theme is an explicit choice; never let the
            // one-time light-default migration override it later.
            options.ThemeDefaultVersion = 1;
            foreach (string name in BoolOptionNames)
                GetOptionProperty(name).SetValue(options, (bool)opts[name], null);
            foreach (string name in NullableBoolOptionNames)
            {
                bool? value = opts[name].Type == JTokenType.Null
                    ? (bool?)null : (bool)opts[name];
                GetOptionProperty(name).SetValue(options, value, null);
            }
            foreach (string name in ListOptionNames)
            {
                List<string> list = new List<string>();
                foreach (JToken item in (JArray)opts[name])
                    list.Add((string)item);
                GetOptionProperty(name).SetValue(options, list, null);
            }
            options.BlockExtensionAction = (string)opts["BlockExtensionAction"];
            options.CisScoringProfile = (string)opts["CisScoringProfile"];
            OptionsHelper.CurrentOptions = options;
            OptionsHelper.SaveSettings();

            JObject redactionJson = (JObject)root["redaction"];
            ReportRedactionOptions redaction = new ReportRedactionOptions {
                MaskIpAddresses = (bool)redactionJson["maskIpAddresses"],
                MaskUsernames = (bool)redactionJson["maskUsernames"],
                MaskWifi = (bool)redactionJson["maskWifi"],
                MaskSerials = (bool)redactionJson["maskSerials"]
            };
            Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
            WriteFileAtomically(ReportRedactionHelper.SettingsPath,
                JsonConvert.SerializeObject(redaction, Formatting.Indented));

            // Report identity only: the existing channel configuration
            // (including its secrets) on this PC is preserved as-is.
            ReportAppConfig report = LoadReportConfigChecked();
            JObject reportJson = (JObject)root["report"];
            report.Organization = (string)reportJson["organization"];
            report.AuditorReplyEmail = (string)reportJson["auditorReplyEmail"];
            report.ReportOutputFolder = (string)reportJson["reportOutputFolder"];
            string status;
            ConfigJsHelper.SaveWithStatus(report,
                ConfigJsHelper.ResolveConfigJsPath(), out status);
        }

        // --------------------------------------------------- helpers

        static List<string> DiffKeys(JObject current, JObject imported)
        {
            List<string> changed = new List<string>();
            foreach (string section in new[] { "options", "report", "redaction" })
            {
                JObject before = (JObject)current[section];
                JObject after = (JObject)imported[section];
                foreach (JProperty property in after.Properties())
                {
                    if (!JToken.DeepEquals(before[property.Name], property.Value))
                        changed.Add(section + "." + property.Name);
                }
            }
            return changed;
        }

        static PropertyInfo GetOptionProperty(string name)
        {
            PropertyInfo property = typeof(Options).GetProperty(name);
            if (property == null)
                throw new InvalidOperationException(
                    "Options property missing from this build: " + name);
            return property;
        }

        static JObject RequireObject(JObject root, string key)
        {
            JObject value = root[key] as JObject;
            if (value == null)
                throw Bad("\"" + key + "\" must be an object");
            return value;
        }

        static void RequireExactKeys(JObject obj, string label, params string[] allowed)
        {
            foreach (JProperty property in obj.Properties())
            {
                if (Array.IndexOf(allowed, property.Name) < 0)
                    throw Bad(label + " contains an unsupported field \"" +
                              property.Name + "\"");
            }
        }

        static string RequireString(JObject obj, string key, int maxLength)
        {
            JToken token = obj[key];
            if (token == null)
                throw Bad("missing \"" + key + "\"");
            if (token.Type != JTokenType.String)
                throw Bad("\"" + key + "\" must be a string");
            string value = (string)token;
            if (value.Length > maxLength)
                throw Bad("\"" + key + "\" is too long (limit " + maxLength + " characters)");
            if (HasControlChars(value))
                throw Bad("\"" + key + "\" contains control characters");
            return value;
        }

        static bool IsString(JToken token, string expected)
        {
            return token != null && token.Type == JTokenType.String &&
                   (string)token == expected;
        }

        static bool HasControlChars(string value)
        {
            foreach (char c in value)
                if (c < ' ' || c == '\x7F') return true;
            return false;
        }

        static InvalidDataException Bad(string reason)
        {
            return new InvalidDataException(
                "Invalid settings file: " + reason + ". Nothing was changed.");
        }

        static void WriteFileAtomically(string path, string contents)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            string temporaryFile = path + "." +
                Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(contents);
                using (FileStream stream = new FileStream(temporaryFile,
                    FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    4096, FileOptions.WriteThrough))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path))
                    File.Replace(temporaryFile, path, null);
                else
                    File.Move(temporaryFile, path);
            }
            finally
            {
                if (File.Exists(temporaryFile)) File.Delete(temporaryFile);
            }
        }
    }
}
