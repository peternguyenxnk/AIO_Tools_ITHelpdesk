using Newtonsoft.Json;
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
            get
            {
                // Values verified against Microsoft Learn RESTOREPOINTINFO.
                switch (RestorePointType)
                {
                    case 0: return "Application install";
                    case 1: return "Application uninstall";
                    case 10: return "Device driver install";
                    case 12: return "Modify settings";
                    case 13: return "Cancelled operation";
                    default: return "Type " + RestorePointType.ToString(CultureInfo.InvariantCulture);
                }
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
            if (!state.HasValue) return "-";
            return state.Value ? "ON" : "OFF";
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
        /// Creates a restore point through the existing CIS helper (single
        /// implementation), then verifies a matching new point actually appears.
        /// Windows may skip creation inside the 24-hour window while reporting
        /// success; that case is reported honestly instead of as success.
        /// </summary>
        internal static bool CreateRestorePointVerified(string description, out string message)
        {
            string name = string.IsNullOrWhiteSpace(description)
                ? "AIO Tools IT Helpdesk - Before changes"
                : description.Trim();
            DateTime startedLocal = DateTime.Now;

            string createMessage;
            bool created = CisBenchmarkHelper.CreateSystemRestorePoint(name, out createMessage);
            if (!created)
            {
                message = createMessage +
                    " Check that System Protection is turned on for the system drive " +
                    "(search Windows for 'Create a restore point'), then try again.";
                RecordAudit("RestorePoint", "Failed", "Create restore point failed: " + createMessage);
                return false;
            }

            string listError;
            List<RestorePointInfo> points = ListRestorePoints(out listError);
            if (!string.IsNullOrEmpty(listError))
            {
                // Unverified is NOT success: callers gate risky changes on
                // this result, so a false "verified" would be dangerous.
                message = "Windows reported the restore point was created, but the list could not be " +
                          "read back to verify it: " + listError +
                          " Treat this as NOT verified before making big changes.";
                RecordAudit("RestorePoint", "Failed", "Create reported success; verification list failed (not verified).");
                return false;
            }

            foreach (RestorePointInfo point in points)
            {
                // Only a point created at/after this call started counts;
                // a same-named point from minutes earlier must not verify
                // a creation Windows actually skipped (24h throttle).
                if (string.Equals(point.Description, name, StringComparison.Ordinal) &&
                    point.CreationTimeLocal >= startedLocal.AddSeconds(-5))
                {
                    message = "Restore point created and verified in the list: \"" + name + "\" (" +
                              point.CreationTimeLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ").";
                    RecordAudit("RestorePoint", "Info", "Created and verified restore point \"" + name + "\".");
                    return true;
                }
            }

            message = "Windows reported success but no new restore point appeared in the list. " +
                      "Since Windows 8, a new point is normally skipped if one was already created " +
                      "within the past 24 hours. The existing recent point still protects you; " +
                      "check the list dates before making big changes.";
            RecordAudit("RestorePoint", "Info",
                "Create reported success but no new point appeared (likely 24-hour throttle).");
            return false;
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
