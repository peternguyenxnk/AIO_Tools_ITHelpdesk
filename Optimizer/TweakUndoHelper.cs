using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Global Restore Default / undo snapshot store + System Restore Point access
    /// (v1.0.3 Batch 1, ROADMAP section 6 item 1).
    ///
    /// What is recorded, honestly: the tweak toggle mechanism in MainForm applies
    /// each tweak through an existing OptimizeHelper enable/disable pair and stores
    /// only the toggle state in Options. There is no per-tweak registry/service
    /// before-value exposed by that mechanism, so this store records the toggle
    /// before/after state (id, display name, category, timestamp) and undo replays
    /// the existing inverse handler by setting the toggle back. It does NOT claim
    /// to snapshot raw registry values. Changes made before this feature existed,
    /// through silent JSON templates, or outside the app have no entry here and
    /// cannot be undone from the history; the Global Restore Defaults action and
    /// Windows System Restore Points cover those cases as far as they can.
    ///
    /// Storage: %APPDATA%\AIO_Tools_ITHelpdesk\tweak-undo-history.json, atomic
    /// write, capped, no secrets. Every undo / global restore / restore-point
    /// action also appends an audit entry, so the history shows what was done,
    /// not only what was changed.
    ///
    /// System Restore verification (Microsoft Learn, checked 2026-12-19):
    /// - Checkpoint-Computer uses the CreateRestorePoint method of the
    ///   SystemRestore WMI class with a BEGIN_SYSTEM_CHANGE event; restore point
    ///   types include MODIFY_SETTINGS. Beginning with Windows 8 it cannot create
    ///   more than one restore point each day (24-hour throttle).
    /// - Get-ComputerRestorePoint returns SystemRestore WMI objects with
    ///   CreationTime / Description / SequenceNumber / EventType /
    ///   RestorePointType; there is no GetRestorePoints method, listing is an
    ///   enumeration of SystemRestore instances in root\default.
    /// - RESTOREPOINTINFO values: BEGIN_SYSTEM_CHANGE = 100, MODIFY_SETTINGS = 12
    ///   (already used by CisBenchmarkHelper.CreateSystemRestorePoint, which this
    ///   helper reuses instead of duplicating).
    /// - Calling SRSetRestorePoint: when a restore point was already created in
    ///   the last 24 hours Windows may skip creating a new one while still
    ///   reporting success, so creation is verified against the list afterwards
    ///   and a skipped creation is reported honestly, never as success.
    /// </summary>
    internal sealed class TweakUndoEntry {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("timestampUtc")]
        public DateTime TimestampUtc { get; set; }

        // "TweakChange", "Undo", "UndoAll", "GlobalRestore", "RestorePoint"
        [JsonProperty("kind")]
        public string Kind { get; set; } = "TweakChange";

        // ToggleCard control name, e.g. "smartScreenSw". Empty for audit entries.
        [JsonProperty("tweakId")]
        public string TweakId { get; set; } = string.Empty;

        [JsonProperty("tweakName")]
        public string TweakName { get; set; } = string.Empty;

        [JsonProperty("category")]
        public string Category { get; set; } = string.Empty;

        [JsonProperty("oldState")]
        public bool? OldState { get; set; }

        [JsonProperty("newState")]
        public bool? NewState { get; set; }

        // "Recorded" (undoable), "Undone", "Failed", "Info" (audit only)
        [JsonProperty("status")]
        public string Status { get; set; } = "Recorded";

        [JsonProperty("detail")]
        public string Detail { get; set; } = string.Empty;

        [JsonProperty("undoneUtc")]
        public DateTime? UndoneUtc { get; set; }
    }

    internal sealed class RestorePointInfo {
        public DateTime CreationTimeLocal { get; set; }
        public string Description { get; set; } = string.Empty;
        public uint SequenceNumber { get; set; }
        public uint EventType { get; set; }
        public uint RestorePointType { get; set; }

        public string TypeText
        {
            get { return TypeTextFor(false); }
        }

        public string TypeTextFor(bool vn)
        {
            // Values verified against Microsoft Learn RESTOREPOINTINFO.
            switch (RestorePointType)
            {
                case 0: return vn ? "Cài ứng dụng" : "Application install";
                case 1: return vn ? "Gỡ ứng dụng" : "Application uninstall";
                case 10: return vn ? "Cài driver thiết bị" : "Device driver install";
                case 12: return vn ? "Sửa cài đặt" : "Modify settings";
                case 13: return vn ? "Thao tác đã hủy" : "Cancelled operation";
                default: return (vn ? "Loại " : "Type ") +
                    RestorePointType.ToString(CultureInfo.InvariantCulture);
            }
        }
    }

    internal static class TweakUndoHelper {
        const int MaxEntries = 500;
        static readonly object Gate = new object();

        internal static string StorePath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "tweak-undo-history.json"); }
        }

        sealed class StoreFile {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("entries")]
            public List<TweakUndoEntry> Entries { get; set; } = new List<TweakUndoEntry>();
        }

        internal static List<TweakUndoEntry> LoadAll()
        {
            lock (Gate)
            {
                List<TweakUndoEntry> copy = new List<TweakUndoEntry>(ReadStoreLocked().Entries);
                copy.Sort((a, b) => b.TimestampUtc.CompareTo(a.TimestampUtc));
                return copy;
            }
        }

        /// <summary>Records one toggle change. Never throws into the toggle handler.</summary>
        internal static bool RecordChange(string tweakId, string tweakName, string category, bool oldState, bool newState)
        {
            TweakUndoEntry entry = new TweakUndoEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                TimestampUtc = DateTime.UtcNow,
                Kind = "TweakChange",
                TweakId = tweakId ?? string.Empty,
                TweakName = tweakName ?? string.Empty,
                Category = category ?? string.Empty,
                OldState = oldState,
                NewState = newState,
                Status = "Recorded",
                Detail = "Toggle changed " + StateText(oldState) + " -> " + StateText(newState) + "."
            };
            bool appended = Append(entry);
            // R2: mirror into the hash-chained audit log (best-effort).
            AuditChainHelper.Append("TweakChange",
                (tweakName ?? tweakId ?? "tweak") + " (" + (category ?? string.Empty) +
                ") " + StateText(oldState) + " -> " + StateText(newState));
            return appended;
        }

        /// <summary>Appends an audit entry for undo / global restore / restore point actions.</summary>
        internal static bool RecordAudit(string kind, string status, string detail)
        {
            TweakUndoEntry entry = new TweakUndoEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                TimestampUtc = DateTime.UtcNow,
                Kind = kind ?? "Info",
                Status = status ?? "Info",
                Detail = detail ?? string.Empty
            };
            bool appended = Append(entry);
            // R2 central audit hook: CIS apply/restore, tweak undo, global
            // restore, restore points and secure erase all record through
            // RecordAudit, so they all land in the hash-chained log here.
            AuditChainHelper.Append(kind ?? "Info",
                "[" + (status ?? "Info") + "] " + (detail ?? string.Empty));
            return appended;
        }

        internal static bool MarkUndone(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId)) return false;
            lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                foreach (TweakUndoEntry e in store.Entries)
                {
                    if (string.Equals(e.Id, entryId, StringComparison.Ordinal))
                    {
                        e.Status = "Undone";
                        e.UndoneUtc = DateTime.UtcNow;
                        return WriteStoreLocked(store);
                    }
                }
                return false;
            }
        }

        internal static string StateText(bool? state)
        {
            return StateText(state, false);
        }

        internal static string StateText(bool? state, bool vn)
        {
            if (!state.HasValue) return "-";
            return state.Value ? (vn ? "BẬT" : "ON") : (vn ? "TẮT" : "OFF");
        }

        // ===== Single-language history display (owner rule 2026-12-19) =====
        // Stored records keep exactly what was recorded (tweakName /
        // category in the language active at change time, detail as
        // evidence text) - records/data are never rewritten. Display
        // re-localizes from the stable tweakId instead: catalog ids via
        // ToggleCatalog NameEn/NameVn, legacy card ids via the EN/VN
        // i18n resources (key = control name), categories via the tab
        // name pairs, and names embedded in audit detail text via
        // longest-first replacement. Unknown ids fall back to the
        // stored text, so nothing is hidden or invented.

        static Dictionary<string, string> _enNames;
        static Dictionary<string, string> _vnNames;

        static Dictionary<string, string> Names(bool vn)
        {
            if (vn)
            {
                if (_vnNames == null) _vnNames = ParseNames(Properties.Resources.VN);
                return _vnNames;
            }
            if (_enNames == null) _enNames = ParseNames(Properties.Resources.EN);
            return _enNames;
        }

        static Dictionary<string, string> ParseNames(string json)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            try
            {
                JObject obj = JObject.Parse(json ?? "{}");
                foreach (JProperty prop in obj.Properties())
                {
                    string value = prop.Value == null ? null : prop.Value.ToString();
                    if (!string.IsNullOrWhiteSpace(value)) map[prop.Name] = value.Trim();
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("TweakUndoHelper.ParseNames",
                    "i18n names could not be parsed; history falls back to stored names.",
                    ex.GetType().Name);
            }
            return map;
        }

        static string CleanName(string value)
        {
            return (value ?? string.Empty).Replace("&&", "&").Trim();
        }

        internal static string DisplayName(TweakUndoEntry entry, bool vn)
        {
            if (entry == null) return string.Empty;
            string id = entry.TweakId ?? string.Empty;
            if (id.StartsWith("catalog:", StringComparison.Ordinal))
            {
                string catalogId = id.Substring("catalog:".Length);
                foreach (ToggleDefinition def in ToggleCatalog.All)
                {
                    if (def.Id == catalogId) return def.Name(vn);
                }
            }
            else if (id.Length > 0)
            {
                string localized;
                if (Names(vn).TryGetValue(id, out localized) &&
                    localized.IndexOf('{') < 0 && localized.IndexOf('\n') < 0)
                    return CleanName(localized);
            }
            return string.IsNullOrEmpty(entry.TweakName) ? id : entry.TweakName;
        }

        internal static string DisplayCategory(TweakUndoEntry entry, bool vn)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Category))
                return string.Empty;
            string stored = entry.Category.Trim();
            string suffix = string.Empty;
            const string bundleEn = " (Global Restore bundle)";
            const string bundleVn = " (gói Global Restore)";
            if (stored.EndsWith(bundleEn, StringComparison.Ordinal))
            {
                stored = stored.Substring(0, stored.Length - bundleEn.Length);
                suffix = vn ? bundleVn : bundleEn;
            }
            else if (stored.EndsWith(bundleVn, StringComparison.Ordinal))
            {
                stored = stored.Substring(0, stored.Length - bundleVn.Length);
                suffix = vn ? bundleVn : bundleEn;
            }
            // Catalog categories are recorded in English by
            // ToggleCatalogPanel.CategoryText().
            if (stored == "General" || stored == "Chung")
                return (vn ? "Chung" : "General") + suffix;
            if (stored == "General — Windows Features" ||
                stored == "Chung — Tính năng Windows")
                return (vn ? "Chung — Tính năng Windows"
                           : "General — Windows Features") + suffix;
            if (stored == "Tweaks")
                return (vn ? "Tinh chỉnh" : "Tweaks") + suffix;
            // Legacy category = tab page text at record time; map the
            // stored EN or VN tab name to the app language via i18n.
            Dictionary<string, string> en = Names(false);
            Dictionary<string, string> vnNames = Names(true);
            foreach (KeyValuePair<string, string> pair in en)
            {
                if (!pair.Key.EndsWith("Tab", StringComparison.Ordinal) &&
                    !pair.Key.StartsWith("sub", StringComparison.Ordinal))
                    continue;
                string vnValue;
                vnNames.TryGetValue(pair.Key, out vnValue);
                if (string.Equals(CleanName(pair.Value), stored, StringComparison.Ordinal) ||
                    string.Equals(CleanName(vnValue), stored, StringComparison.Ordinal))
                {
                    string wanted = vn ? vnValue : pair.Value;
                    if (!string.IsNullOrWhiteSpace(wanted))
                        return CleanName(wanted) + suffix;
                }
            }
            return entry.Category;
        }

        internal static string DisplayKind(TweakUndoEntry entry, bool vn)
        {
            if (entry == null) return string.Empty;
            switch (entry.Kind)
            {
                case "TweakChange": return vn ? "Thay đổi tinh chỉnh" : "Tweak change";
                case "Undo": return vn ? "Hoàn tác" : "Undo";
                case "UndoAll": return vn ? "Hoàn tác tất cả" : "Undo all";
                case "GlobalRestore": return vn ? "Khôi phục mặc định toàn cục" : "Global restore defaults";
                case "RestorePoint": return vn ? "Điểm khôi phục" : "Restore point";
                case "CisApply": return vn ? "Áp dụng CIS" : "CIS apply";
                case "CisRestore": return vn ? "Khôi phục CIS" : "CIS restore";
                default: return entry.Kind ?? string.Empty;
            }
        }

        internal static string DisplayStatus(TweakUndoEntry entry, bool vn)
        {
            if (entry == null) return string.Empty;
            switch (entry.Status)
            {
                case "Recorded": return vn ? "Đã ghi (hoàn tác được)" : "Recorded";
                case "Undone": return vn ? "Đã hoàn tác" : "Undone";
                case "Failed": return vn ? "Thất bại" : "Failed";
                case "Info": return vn ? "Thông tin" : "Info";
                default: return entry.Status ?? string.Empty;
            }
        }

        // Detail display: tweak-change rows are regenerated from the
        // recorded before/after states in the app language; audit rows
        // keep their recorded evidence sentence but any tweak/CIS name
        // embedded in it is shown in the app language.
        internal static string DisplayDetail(TweakUndoEntry entry, bool vn)
        {
            if (entry == null) return string.Empty;
            if (entry.Kind == "TweakChange" && entry.OldState.HasValue && entry.NewState.HasValue)
            {
                return vn
                    ? "Công tắc đã đổi " + StateText(entry.OldState, true) +
                      " -> " + StateText(entry.NewState, true) + "."
                    : "Toggle changed " + StateText(entry.OldState) +
                      " -> " + StateText(entry.NewState) + ".";
            }
            string detail = entry.Detail ?? string.Empty;
            if (detail.Length == 0) return detail;
            List<KeyValuePair<string, string>> pairs =
                new List<KeyValuePair<string, string>>();
            Dictionary<string, string> from = Names(!vn);
            Dictionary<string, string> to = Names(vn);
            foreach (KeyValuePair<string, string> pair in from)
            {
                string target;
                if (!to.TryGetValue(pair.Key, out target)) continue;
                string source = CleanName(pair.Value);
                string wanted = CleanName(target);
                if (source.Length < 4 || source == wanted) continue;
                if (source.IndexOf('{') >= 0 || source.IndexOf('\n') >= 0) continue;
                pairs.Add(new KeyValuePair<string, string>(source, wanted));
            }
            foreach (ToggleDefinition def in ToggleCatalog.All)
            {
                string source = vn ? def.NameEn : def.NameVn;
                string wanted = vn ? def.NameVn : def.NameEn;
                if (!string.IsNullOrEmpty(source) && source != wanted)
                    pairs.Add(new KeyValuePair<string, string>(source, wanted));
            }
            foreach (CisBenchmarkHelper.CisControl control in
                     CisBenchmarkHelper.GetCatalogControls())
            {
                string source = CisBenchmarkHelper.TitleText(control, !vn);
                string wanted = CisBenchmarkHelper.TitleText(control, vn);
                if (!string.IsNullOrEmpty(source) && source != wanted)
                    pairs.Add(new KeyValuePair<string, string>(source, wanted));
            }
            pairs.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
            foreach (KeyValuePair<string, string> pair in pairs)
                detail = detail.Replace(pair.Key, pair.Value);
            return detail;
        }

        static bool Append(TweakUndoEntry entry)
        {
            lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                store.Entries.Add(entry);
                while (store.Entries.Count > MaxEntries)
                {
                    // Drop the oldest audit/finished entry first; keep undoable work.
                    int drop = -1;
                    DateTime oldest = DateTime.MaxValue;
                    for (int i = 0; i < store.Entries.Count; i++)
                    {
                        TweakUndoEntry e = store.Entries[i];
                        if (e.Status != "Recorded" && e.TimestampUtc < oldest)
                        {
                            oldest = e.TimestampUtc;
                            drop = i;
                        }
                    }
                    if (drop < 0) drop = 0;
                    store.Entries.RemoveAt(drop);
                }
                return WriteStoreLocked(store);
            }
        }

        static StoreFile ReadStoreLocked()
        {
            try
            {
                if (!File.Exists(StorePath)) return new StoreFile();
                string json = File.ReadAllText(StorePath, Encoding.UTF8);
                StoreFile store = JsonConvert.DeserializeObject<StoreFile>(json);
                if (store == null) return new StoreFile();
                if (store.Entries == null) store.Entries = new List<TweakUndoEntry>();
                return store;
            }
            catch (Exception ex)
            {
                Logger.LogError("TweakUndoHelper.ReadStore",
                    "Undo history could not be read; starting from an empty history view.", ex.GetType().Name);
                return new StoreFile();
            }
        }

        static bool WriteStoreLocked(StoreFile store)
        {
            try
            {
                Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
                string path = StorePath;
                string json = JsonConvert.SerializeObject(store, Formatting.Indented);
                string tempFile = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    byte[] bytes = new UTF8Encoding(false).GetBytes(json);
                    using (FileStream fs = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write,
                               FileShare.None, 4096, FileOptions.WriteThrough))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(tempFile, path, null);
                    else File.Move(tempFile, path);
                }
                finally
                {
                    if (File.Exists(tempFile)) File.Delete(tempFile);
                }
                return true;
            }
            catch (Exception ex)
            {
                // Recording must never break the tweak change itself; the caller
                // surfaces the false result in the status line / log.
                Logger.LogError("TweakUndoHelper.WriteStore",
                    "Undo history could not be written.", ex.GetType().Name);
                return false;
            }
        }

        // ===== Windows System Restore Points (root\default SystemRestore) =====

        /// <summary>
        /// Lists restore points by enumerating SystemRestore instances
        /// (the same objects Get-ComputerRestorePoint returns). Read-only.
        /// </summary>
        internal static List<RestorePointInfo> ListRestorePoints(out string error)
        {
            error = string.Empty;
            List<RestorePointInfo> points = new List<RestorePointInfo>();
            try
            {
                ManagementScope scope = new ManagementScope(@"\\localhost\root\default");
                ObjectQuery query = new ObjectQuery(
                    "SELECT CreationTime, Description, SequenceNumber, EventType, RestorePointType FROM SystemRestore");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject item in results)
                    {
                        using (item)
                        {
                            RestorePointInfo info = new RestorePointInfo();
                            object creation = item["CreationTime"];
                            if (creation != null)
                            {
                                info.CreationTimeLocal =
                                    ManagementDateTimeConverter.ToDateTime(creation.ToString());
                            }
                            object description = item["Description"];
                            info.Description = description == null ? string.Empty : description.ToString();
                            info.SequenceNumber = ToUInt32(item["SequenceNumber"]);
                            info.EventType = ToUInt32(item["EventType"]);
                            info.RestorePointType = ToUInt32(item["RestorePointType"]);
                            points.Add(info);
                        }
                    }
                }
                points.Sort((a, b) => b.CreationTimeLocal.CompareTo(a.CreationTimeLocal));
                return points;
            }
            catch (ManagementException ex)
            {
                Logger.LogError("TweakUndoHelper.ListRestorePoints", ex.Message, ex.StackTrace);
                error = "Windows could not list restore points (WMI): " + ex.Message +
                        " System Protection may be turned off, or this Windows edition may not support System Restore.";
                return points;
            }
            catch (Exception ex)
            {
                Logger.LogError("TweakUndoHelper.ListRestorePoints", ex.Message, ex.StackTrace);
                error = "Could not list restore points: " + ex.Message;
                return points;
            }
        }

        /// <summary>
        /// Creates a restore point through RestorePointHelper (preflight,
        /// detailed Windows result, verification by a sequence number that
        /// was absent before the call). A skipped 24-hour creation is
        /// reported honestly instead of as success.
        /// </summary>
        internal static bool CreateRestorePointVerified(string description, out string message)
        {
            RestorePointCreateResult result = RestorePointHelper.CreateVerified(description);
            message = result.Message;
            RecordAudit("RestorePoint", result.Success ? "Info" : "Failed",
                result.Success && result.VerifiedPoint != null
                    ? "Created and verified restore point sequence " +
                      result.VerifiedPoint.SequenceNumber.ToString(CultureInfo.InvariantCulture) + "."
                    : "Create restore point not verified: " +
                      (result.ReturnCode.HasValue
                          ? "return code " + result.ReturnCode.Value.ToString(CultureInfo.InvariantCulture)
                          : result.NeedsEnable ? "System Protection needs enabling" : "preflight/verification failed") + ".");
            return result.Success;
        }

        static uint ToUInt32(object value)
        {
            if (value == null) return 0;
            try
            {
                return Convert.ToUInt32(value, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                return 0;
            }
            catch (OverflowException)
            {
                return 0;
            }
            catch (InvalidCastException)
            {
                return 0;
            }
        }
    }
}
