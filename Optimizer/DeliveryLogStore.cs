using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Persistent delivery log + offline retry queue (Batch B, item 5).
    ///
    /// Stored as JSON in the per-user app-data folder
    /// (%APPDATA%\AIO_Tools_ITHelpdesk\delivery-log.json) so it survives
    /// restarts. Entries record channel / time / status / sanitized error and
    /// enough report metadata to retry — but NEVER secrets and NEVER the full
    /// report body. A retry re-reads the HTML artifact from its local path;
    /// if that file was deleted the retry fails honestly and stays listed.
    ///
    /// Retry policy: a failed real report send is queued with exponential
    /// backoff (1, 2, 4, 8 minutes, capped at 60) up to 5 attempts, then it is
    /// marked Failed (exhausted) and only a manual retry will try again.
    /// Test sends are logged but never queued (a stale test message arriving
    /// later would only confuse the channel).
    /// </summary>
    internal sealed class DeliveryLogEntry {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        [JsonProperty("channelKey")]
        public string ChannelKey { get; set; } = string.Empty;

        [JsonProperty("channelName")]
        public string ChannelName { get; set; } = string.Empty;

        // "Report" or "Test"
        [JsonProperty("kind")]
        public string Kind { get; set; } = "Report";

        // "Succeeded", "Queued", or "Failed"
        [JsonProperty("status")]
        public string Status { get; set; } = "Failed";

        [JsonProperty("createdUtc")]
        public DateTime CreatedUtc { get; set; }

        [JsonProperty("lastAttemptUtc")]
        public DateTime LastAttemptUtc { get; set; }

        [JsonProperty("nextRetryUtc")]
        public DateTime? NextRetryUtc { get; set; }

        [JsonProperty("claimedUntilUtc")]
        public DateTime? ClaimedUntilUtc { get; set; }

        [JsonProperty("attempts")]
        public int Attempts { get; set; }

        [JsonProperty("detail")]
        public string Detail { get; set; } = string.Empty;

        [JsonProperty("reportId")]
        public string ReportId { get; set; } = string.Empty;

        [JsonProperty("reportFilePath")]
        public string ReportFilePath { get; set; } = string.Empty;

        [JsonProperty("sha256Digest")]
        public string Sha256Digest { get; set; } = string.Empty;

        [JsonProperty("organization")]
        public string Organization { get; set; } = string.Empty;

        [JsonProperty("hostName")]
        public string HostName { get; set; } = string.Empty;

        [JsonProperty("operatorName")]
        public string OperatorName { get; set; } = string.Empty;

        [JsonProperty("osSummary")]
        public string OsSummary { get; set; } = string.Empty;

        [JsonProperty("activeControlsCount")]
        public int ActiveControlsCount { get; set; }

        [JsonProperty("exceptionsCount")]
        public int ExceptionsCount { get; set; }

        [JsonProperty("generatedUtc")]
        public DateTime GeneratedUtc { get; set; }
    }

    internal static class DeliveryLogStore {
        // GUI and the silent scheduled process share delivery-log.json.
        // A named mutex (per Windows user session) serializes the
        // read-modify-write across processes; the in-process Gate alone
        // allowed lost updates and duplicate retries.
        sealed class CrossProcessGuard : IDisposable {
            Mutex _mutex;
            bool _held;
            internal static CrossProcessGuard Acquire()
            {
                CrossProcessGuard guard = new CrossProcessGuard();
                try
                {
                    guard._mutex = new Mutex(false, "AIO_Tools_ITHelpdesk.DeliveryLog.v1");
                    try { guard._held = guard._mutex.WaitOne(10000); }
                    catch (AbandonedMutexException) { guard._held = true; }
                    if (!guard._held)
                        Logger.LogError("DeliveryLogStore.Lock",
                            "Cross-process delivery-log lock timed out; proceeding unlocked.", string.Empty);
                }
                catch (Exception ex)
                {
                    Logger.LogError("DeliveryLogStore.Lock",
                        "Cross-process delivery-log lock unavailable: " + ex.GetType().Name, string.Empty);
                }
                return guard;
            }
            public void Dispose()
            {
                try { if (_held && _mutex != null) _mutex.ReleaseMutex(); } catch { }
                try { if (_mutex != null) _mutex.Dispose(); } catch { }
            }
        }

        internal const int MaxAttempts = 5;
        const int MaxEntries = 200;
        static readonly object Gate = new object();

        internal static string StorePath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "delivery-log.json"); }
        }

        sealed class StoreFile {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("entries")]
            public List<DeliveryLogEntry> Entries { get; set; } = new List<DeliveryLogEntry>();
        }

        internal static List<DeliveryLogEntry> LoadAll()
        {
            using (CrossProcessGuard.Acquire()) lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                List<DeliveryLogEntry> copy = new List<DeliveryLogEntry>(store.Entries);
                copy.Sort((a, b) => b.LastAttemptUtc.CompareTo(a.LastAttemptUtc));
                return copy;
            }
        }

        internal static DeliveryLogEntry Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            using (CrossProcessGuard.Acquire()) lock (Gate)
            {
                foreach (DeliveryLogEntry e in ReadStoreLocked().Entries)
                {
                    if (string.Equals(e.Id, id, StringComparison.Ordinal)) return e;
                }
                return null;
            }
        }

        internal static List<DeliveryLogEntry> DueEntries(DateTime utcNow)
        {
            List<DeliveryLogEntry> due = new List<DeliveryLogEntry>();
            foreach (DeliveryLogEntry e in LoadAll())
            {
                if (e.Status == "Queued" && e.NextRetryUtc.HasValue && e.NextRetryUtc.Value <= utcNow)
                    due.Add(e);
            }
            return due;
        }

        internal static int QueuedCount()
        {
            int n = 0;
            foreach (DeliveryLogEntry e in LoadAll())
            {
                if (e.Status == "Queued") n++;
            }
            return n;
        }

        /// <summary>Records the first attempt of a send (real report or test).</summary>
        internal static DeliveryLogEntry RecordAttempt(
            string channelKey, ChannelDeliveryResult result, GeneratedAuditReport report, bool isTest)
        {
            using (CrossProcessGuard.Acquire()) lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                DateTime now = DateTime.UtcNow;
                DeliveryLogEntry entry = new DeliveryLogEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    ChannelKey = channelKey ?? string.Empty,
                    ChannelName = result != null ? (result.ChannelName ?? channelKey) : channelKey,
                    Kind = isTest ? "Test" : "Report",
                    CreatedUtc = now,
                    LastAttemptUtc = now,
                    Attempts = 1,
                    Detail = SanitizeDetail(result != null ? result.Message : "Unknown result."),
                    ReportId = report != null ? (report.ReportId ?? string.Empty) : string.Empty,
                    ReportFilePath = (!isTest && report != null) ? (report.FilePath ?? string.Empty) : string.Empty,
                    Sha256Digest = report != null ? (report.Sha256Digest ?? string.Empty) : string.Empty,
                    Organization = report != null ? (report.Organization ?? string.Empty) : string.Empty,
                    HostName = report != null ? (report.HostName ?? string.Empty) : string.Empty,
                    OperatorName = report != null ? (report.OperatorName ?? string.Empty) : string.Empty,
                    OsSummary = report != null ? (report.OsSummary ?? string.Empty) : string.Empty,
                    ActiveControlsCount = report != null ? report.ActiveControlsCount : 0,
                    ExceptionsCount = report != null ? report.ExceptionsCount : 0,
                    GeneratedUtc = report != null ? report.GeneratedUtc : now
                };
                ApplyOutcome(entry, result != null && result.Success, now);
                store.Entries.Add(entry);
                TrimLocked(store);
                WriteStoreLocked(store);
                return entry;
            }
        }

        /// <summary>Claims a retry lease (15 min) so GUI + silent process
        /// cannot both resend the same entry. False = already claimed or
        /// already succeeded; caller must NOT send.</summary>
        internal static bool TryClaimRetry(string entryId)
        {
            using (CrossProcessGuard.Acquire()) lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                foreach (DeliveryLogEntry e in store.Entries)
                {
                    if (!string.Equals(e.Id, entryId, StringComparison.Ordinal)) continue;
                    if (e.Status == "Succeeded") return false;
                    DateTime now = DateTime.UtcNow;
                    if (e.ClaimedUntilUtc.HasValue && e.ClaimedUntilUtc.Value > now) return false;
                    e.ClaimedUntilUtc = now.AddMinutes(15);
                    WriteStoreLocked(store);
                    return true;
                }
                return false;
            }
        }

        /// <summary>Updates an existing queued entry after a retry attempt.</summary>
        internal static DeliveryLogEntry RecordRetryOutcome(string entryId, ChannelDeliveryResult result)
        {
            using (CrossProcessGuard.Acquire()) lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                DeliveryLogEntry entry = null;
                foreach (DeliveryLogEntry e in store.Entries)
                {
                    if (string.Equals(e.Id, entryId, StringComparison.Ordinal)) { entry = e; break; }
                }
                if (entry == null) return null;

                DateTime now = DateTime.UtcNow;
                entry.ClaimedUntilUtc = null;
                entry.Attempts = entry.Attempts + 1;
                entry.LastAttemptUtc = now;
                entry.Detail = SanitizeDetail(result != null ? result.Message : "Unknown result.");
                ApplyOutcome(entry, result != null && result.Success, now);
                WriteStoreLocked(store);
                return entry;
            }
        }

        static void ApplyOutcome(DeliveryLogEntry entry, bool success, DateTime utcNow)
        {
            if (success)
            {
                entry.Status = "Succeeded";
                entry.NextRetryUtc = null;
                return;
            }
            if (entry.Kind == "Report" && entry.Attempts < MaxAttempts)
            {
                entry.Status = "Queued";
                entry.NextRetryUtc = utcNow.AddMinutes(BackoffMinutes(entry.Attempts));
            }
            else
            {
                entry.Status = "Failed";
                entry.NextRetryUtc = null;
            }
        }

        // 1, 2, 4, 8 minutes for attempts 1-4; hard cap 60 minutes.
        internal static double BackoffMinutes(int attempts)
        {
            double minutes = Math.Pow(2, Math.Max(0, attempts - 1));
            return Math.Min(60.0, minutes);
        }

        internal static void ClearFinished()
        {
            using (CrossProcessGuard.Acquire()) lock (Gate)
            {
                StoreFile store = ReadStoreLocked();
                store.Entries.RemoveAll(e => e.Status == "Succeeded" || e.Status == "Failed");
                WriteStoreLocked(store);
            }
        }

        internal static void ClearAll()
        {
            using (CrossProcessGuard.Acquire()) lock (Gate)
            {
                WriteStoreLocked(new StoreFile());
            }
        }

        // Defense in depth: even though dispatch messages are already
        // secret-redacted, never persist a URL (webhooks embed secrets) or an
        // over-long blob in the delivery log.
        internal static string SanitizeDetail(string detail)
        {
            if (string.IsNullOrWhiteSpace(detail)) return "No detail.";
            string clean = Regex.Replace(detail, @"https?://\S+", "[url redacted]");
            clean = clean.Replace("\r", " ").Replace("\n", " ").Trim();
            if (clean.Length > 500) clean = clean.Substring(0, 500) + "...";
            return clean;
        }

        static void TrimLocked(StoreFile store)
        {
            while (store.Entries.Count > MaxEntries)
            {
                // Drop the oldest finished entry first; keep queued work.
                int drop = -1;
                DateTime oldest = DateTime.MaxValue;
                for (int i = 0; i < store.Entries.Count; i++)
                {
                    DeliveryLogEntry e = store.Entries[i];
                    if (e.Status != "Queued" && e.LastAttemptUtc < oldest)
                    {
                        oldest = e.LastAttemptUtc;
                        drop = i;
                    }
                }
                if (drop < 0) drop = 0;
                store.Entries.RemoveAt(drop);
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
                if (store.Entries == null) store.Entries = new List<DeliveryLogEntry>();
                return store;
            }
            catch (Exception ex)
            {
                Logger.LogError("DeliveryLogStore.ReadStore",
                    "Delivery log could not be read; starting from an empty log view.", ex.GetType().Name);
                return new StoreFile();
            }
        }

        static void WriteStoreLocked(StoreFile store)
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
            }
            catch (Exception ex)
            {
                // Logging must never break the actual dispatch result.
                Logger.LogError("DeliveryLogStore.WriteStore",
                    "Delivery log could not be written.", ex.GetType().Name);
            }
        }
    }
}
