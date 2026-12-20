using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>One unified scan/test/report timeline entry (Batch R1).</summary>
    internal sealed class ScanHistoryEntry {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;

        // "Diagnostic", "YARA", or "Report".
        [JsonProperty("kind")]
        public string Kind { get; set; } = string.Empty;

        [JsonProperty("title")]
        public string Title { get; set; } = string.Empty;

        // Free-form classified outcome, e.g. "6 pass · 1 warn · 0 fail",
        // "3 match(es)", "generated". Never a secret or file content.
        [JsonProperty("status")]
        public string Status { get; set; } = string.Empty;

        [JsonProperty("detail")]
        public string Detail { get; set; } = string.Empty;

        [JsonProperty("createdUtc")]
        public DateTime CreatedUtc { get; set; }
    }

    /// <summary>
    /// Unified local scan-history timeline store (Remaining-features R1).
    /// Persists diagnostic runs, YARA scans, and report generations as JSON
    /// in %APPDATA%\AIO_Tools_ITHelpdesk\scan-history.json (same folder and
    /// atomic-write pattern as DeliveryLogStore). Recording is best-effort:
    /// a store failure must never break the scan/test/report that produced
    /// the event, so Record swallows its own errors after logging.
    /// Entries hold titles/counts only - no secrets, no file contents, no
    /// report bodies. Capped at 1000 entries, oldest dropped first.
    /// </summary>
    internal static class ScanHistoryStore {
        const int MaxEntries = 1000;
        static readonly object Gate = new object();

        internal static string StorePath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "scan-history.json"); }
        }

        sealed class StoreFile {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("entries")]
            public List<ScanHistoryEntry> Entries { get; set; } = new List<ScanHistoryEntry>();
        }

        internal static void Record(string kind, string title, string status, string detail)
        {
            try
            {
                lock (Gate)
                {
                    StoreFile store = ReadStoreLocked();
                    store.Entries.Add(new ScanHistoryEntry
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Kind = Clean(kind, 40),
                        Title = Clean(title, 200),
                        Status = Clean(status, 200),
                        Detail = Clean(detail, 500),
                        CreatedUtc = DateTime.UtcNow
                    });
                    while (store.Entries.Count > MaxEntries)
                        store.Entries.RemoveAt(0);
                    WriteStoreLocked(store);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ScanHistoryStore.Record",
                    "Scan-history entry could not be recorded.", ex.GetType().Name);
            }
        }

        /// <summary>Newest first. Empty list when nothing recorded yet.</summary>
        internal static List<ScanHistoryEntry> LoadAll()
        {
            lock (Gate)
            {
                List<ScanHistoryEntry> copy =
                    new List<ScanHistoryEntry>(ReadStoreLocked().Entries);
                copy.Sort((a, b) => b.CreatedUtc.CompareTo(a.CreatedUtc));
                return copy;
            }
        }

        // Defense in depth, mirroring DeliveryLogStore.SanitizeDetail:
        // strip URLs (webhooks embed secrets) and cap length.
        static string Clean(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string clean = Regex.Replace(value, @"https?://\S+", "[url redacted]");
            clean = clean.Replace("\r", " ").Replace("\n", " ").Trim();
            if (clean.Length > maxLength) clean = clean.Substring(0, maxLength) + "...";
            return clean;
        }

        static StoreFile ReadStoreLocked()
        {
            try
            {
                if (!File.Exists(StorePath)) return new StoreFile();
                string json = File.ReadAllText(StorePath, Encoding.UTF8);
                StoreFile store = JsonConvert.DeserializeObject<StoreFile>(json);
                if (store == null) return new StoreFile();
                if (store.Entries == null) store.Entries = new List<ScanHistoryEntry>();
                return store;
            }
            catch (Exception ex)
            {
                Logger.LogError("ScanHistoryStore.ReadStore",
                    "Scan history could not be read; starting from an empty view.",
                    ex.GetType().Name);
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
                    using (FileStream fs = new FileStream(tempFile, FileMode.CreateNew,
                               FileAccess.Write, FileShare.None, 4096,
                               FileOptions.WriteThrough))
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
                Logger.LogError("ScanHistoryStore.WriteStore",
                    "Scan history could not be written.", ex.GetType().Name);
            }
        }
    }
}
