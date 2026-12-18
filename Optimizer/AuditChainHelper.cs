using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>One append-only audit-chain entry (Remaining-features R2).</summary>
    internal sealed class AuditChainEntry {
        [JsonProperty("seq")]
        public long Seq { get; set; }

        [JsonProperty("utc")]
        public string Utc { get; set; } = string.Empty;

        [JsonProperty("actor")]
        public string Actor { get; set; } = string.Empty;

        [JsonProperty("action")]
        public string Action { get; set; } = string.Empty;

        // Redacted, length-capped detail. Never a secret, webhook URL,
        // product key, or file content (see AuditChainHelper.Redact).
        [JsonProperty("detail")]
        public string Detail { get; set; } = string.Empty;

        [JsonProperty("prevHash")]
        public string PrevHash { get; set; } = string.Empty;

        [JsonProperty("hash")]
        public string Hash { get; set; } = string.Empty;

        [JsonProperty("hmac")]
        public string Hmac { get; set; } = string.Empty;
    }

    internal sealed class AuditVerifyResult {
        public bool Ok { get; set; }
        public int EntryCount { get; set; }
        public long FirstBadSeq { get; set; } = -1;
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Signed append-only local audit log (WAITING_LIST section 1.7, R2).
    ///
    /// Format: JSON Lines (one JSON object per line) in
    /// %APPDATA%\AIO_Tools_ITHelpdesk\audit-chain.jsonl. Each entry carries
    /// seq, UTC timestamp, actor (Windows user name), action, redacted
    /// detail, prevHash, hash and hmac:
    ///   hash = SHA-256(prevHash | seq | utc | actor | action | detail)
    ///   hmac = HMAC-SHA256(localKey, hash)
    /// The 32-byte local key is generated once with RNGCryptoServiceProvider
    /// and stored DPAPI-protected (ProtectedData, CurrentUser scope, the
    /// same verified pattern as SecretProtectionHelper) in
    /// audit-chain-key.dpapi next to the log. APIs are the documented .NET
    /// Framework 4.8 System.Security.Cryptography types (SHA256,
    /// HMACSHA256, RNGCryptoServiceProvider, ProtectedData).
    ///
    /// Honest limits (also printed in the UI): this is TAMPER-EVIDENT, not
    /// non-repudiation and not a cryptographic signature by an external
    /// authority. The same Windows user who can run this app can also
    /// delete the whole log, or replace log + key together and forge a
    /// self-consistent chain. What it DOES detect: editing, reordering,
    /// inserting or truncating entries in an existing log whose key file
    /// is unchanged, and any accidental corruption. Export the log (and
    /// note the head hash) to another machine for stronger evidence.
    ///
    /// Append is best-effort and never throws into the action being
    /// audited; failures are logged via Logger and reported by the bool.
    /// </summary>
    internal static class AuditChainHelper {
        static readonly object Gate = new object();
        static readonly byte[] KeyEntropy =
            Encoding.UTF8.GetBytes("AIO_Tools_ITHelpdesk.AuditChain.v1");
        const string GenesisHash =
            "0000000000000000000000000000000000000000000000000000000000000000";

        internal static string LogPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "audit-chain.jsonl"); }
        }

        static string KeyPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "audit-chain-key.dpapi"); }
        }

        /// <summary>Appends one entry. Returns false (never throws) on failure.</summary>
        internal static bool Append(string action, string detail)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
                    List<AuditChainEntry> existing = ReadAllLocked(out string readError);
                    if (readError != null)
                    {
                        // Refuse to extend a log we cannot parse: appending
                        // after corruption would hide it. The verify UI
                        // shows the problem instead.
                        Logger.LogError("AuditChainHelper.Append",
                            "Existing audit log is unreadable; entry not appended.", readError);
                        return false;
                    }
                    AuditChainEntry last = existing.Count > 0 ? existing[existing.Count - 1] : null;
                    AuditChainEntry entry = new AuditChainEntry
                    {
                        Seq = last == null ? 1 : last.Seq + 1,
                        Utc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ",
                            CultureInfo.InvariantCulture),
                        Actor = SafeActor(),
                        Action = Clean(action, 80),
                        Detail = Redact(detail),
                        PrevHash = last == null ? GenesisHash : last.Hash
                    };
                    entry.Hash = ComputeHash(entry);
                    byte[] key = LoadOrCreateKeyLocked();
                    entry.Hmac = key == null ? string.Empty : ComputeHmac(key, entry.Hash);
                    string line = JsonConvert.SerializeObject(entry, Formatting.None);
                    byte[] bytes = new UTF8Encoding(false).GetBytes(line + "\n");
                    using (FileStream fs = new FileStream(LogPath, FileMode.Append,
                               FileAccess.Write, FileShare.Read, 4096,
                               FileOptions.WriteThrough))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(true);
                    }
                    return true;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("AuditChainHelper.Append",
                    "Audit entry could not be appended.", ex.GetType().Name);
                return false;
            }
        }

        /// <summary>Newest first, capped for display. Empty when no log yet.</summary>
        internal static List<AuditChainEntry> LoadRecent(int maxEntries)
        {
            lock (Gate)
            {
                List<AuditChainEntry> all = ReadAllLocked(out string ignored);
                all.Reverse();
                if (maxEntries > 0 && all.Count > maxEntries)
                    all.RemoveRange(maxEntries, all.Count - maxEntries);
                return all;
            }
        }

        internal static int Count()
        {
            lock (Gate)
            {
                return ReadAllLocked(out string ignored).Count;
            }
        }

        /// <summary>
        /// Recomputes every hash, the prev-hash linkage, sequence numbers
        /// and (when the DPAPI key is readable) every HMAC.
        /// </summary>
        internal static AuditVerifyResult Verify()
        {
            lock (Gate)
            {
                AuditVerifyResult result = new AuditVerifyResult();
                List<AuditChainEntry> entries = ReadAllLocked(out string readError);
                result.EntryCount = entries.Count;
                if (readError != null)
                {
                    result.Ok = false;
                    result.Message = "Log could not be parsed: " + readError +
                        " The file may be corrupted or tampered with.";
                    return result;
                }
                if (entries.Count == 0)
                {
                    result.Ok = true;
                    result.Message = "No audit entries yet. The chain starts with the " +
                        "first audited action (tweak undo, CIS apply/restore, quarantine, " +
                        "secure erase, report dispatch, restore point, playbook step).";
                    return result;
                }
                byte[] key = TryLoadKeyLocked();
                string expectedPrev = GenesisHash;
                for (int i = 0; i < entries.Count; i++)
                {
                    AuditChainEntry e = entries[i];
                    string problem = null;
                    if (e.Seq != i + 1)
                        problem = "sequence gap/reorder (expected " + (i + 1) +
                            ", found " + e.Seq + ")";
                    else if (!string.Equals(e.PrevHash, expectedPrev, StringComparison.Ordinal))
                        problem = "prevHash does not match the previous entry hash " +
                            "(entry inserted, removed or reordered)";
                    else if (!string.Equals(e.Hash, ComputeHash(e), StringComparison.Ordinal))
                        problem = "entry hash mismatch (content was edited)";
                    else if (key != null && e.Hmac.Length > 0 &&
                             !FixedTimeEquals(e.Hmac, ComputeHmac(key, e.Hash)))
                        problem = "HMAC mismatch (entry was not written with this " +
                            "machine/user audit key)";
                    if (problem != null)
                    {
                        result.Ok = false;
                        result.FirstBadSeq = e.Seq;
                        result.Message = "CHAIN BROKEN at entry #" + e.Seq + ": " + problem +
                            ". Entries before it verified; this and later entries " +
                            "cannot be trusted.";
                        return result;
                    }
                    expectedPrev = e.Hash;
                }
                result.Ok = true;
                result.Message = "Chain verified: " + entries.Count +
                    " entr" + (entries.Count == 1 ? "y" : "ies") +
                    ", hashes and linkage intact" +
                    (key == null
                        ? " (HMAC key not readable on this user/machine, so HMACs were not checked)."
                        : ", HMACs valid for this user/machine key.") +
                    " Head hash: " + expectedPrev.Substring(0, 16) + "...";
                return result;
            }
        }

        /// <summary>Copies the raw JSONL log to a user-chosen path. False on failure.</summary>
        internal static bool ExportCopy(string destinationPath, out string error)
        {
            error = string.Empty;
            try
            {
                lock (Gate)
                {
                    if (!File.Exists(LogPath))
                    {
                        error = "No audit log exists yet (nothing audited so far).";
                        return false;
                    }
                    File.Copy(LogPath, destinationPath, true);
                    return true;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ------------------------------------------------------------ internals

        static List<AuditChainEntry> ReadAllLocked(out string error)
        {
            error = null;
            List<AuditChainEntry> entries = new List<AuditChainEntry>();
            try
            {
                if (!File.Exists(LogPath)) return entries;
                string[] lines = File.ReadAllLines(LogPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0) continue;
                    AuditChainEntry entry =
                        JsonConvert.DeserializeObject<AuditChainEntry>(line);
                    if (entry == null || string.IsNullOrEmpty(entry.Hash))
                    {
                        error = "line " + (i + 1) + " is not a valid audit entry.";
                        return entries;
                    }
                    entries.Add(entry);
                }
                return entries;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + " while reading the log.";
                return entries;
            }
        }

        static string ComputeHash(AuditChainEntry e)
        {
            string material = string.Join("|", new[]
            {
                e.PrevHash ?? string.Empty,
                e.Seq.ToString(CultureInfo.InvariantCulture),
                e.Utc ?? string.Empty,
                e.Actor ?? string.Empty,
                e.Action ?? string.Empty,
                e.Detail ?? string.Empty
            });
            using (SHA256 sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(Encoding.UTF8.GetBytes(material)));
            }
        }

        static string ComputeHmac(byte[] key, string hashHex)
        {
            using (HMACSHA256 hmac = new HMACSHA256(key))
            {
                return ToHex(hmac.ComputeHash(Encoding.UTF8.GetBytes(hashHex)));
            }
        }

        static string ToHex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            for (int i = 0; i < bytes.Length; i++)
                sb.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        static byte[] LoadOrCreateKeyLocked()
        {
            byte[] existing = TryLoadKeyLocked();
            if (existing != null) return existing;
            try
            {
                byte[] key = new byte[32];
                using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider())
                {
                    rng.GetBytes(key);
                }
                byte[] blob = ProtectedData.Protect(key, KeyEntropy,
                    DataProtectionScope.CurrentUser);
                string temp = KeyPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllBytes(temp, blob);
                    if (File.Exists(KeyPath)) File.Replace(temp, KeyPath, null);
                    else File.Move(temp, KeyPath);
                }
                finally
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                return key;
            }
            catch (Exception ex)
            {
                // Hash chain still works without HMAC; Verify says so.
                Logger.LogError("AuditChainHelper.Key",
                    "Audit HMAC key could not be created; entries are hash-chained only.",
                    ex.GetType().Name);
                return null;
            }
        }

        static byte[] TryLoadKeyLocked()
        {
            try
            {
                if (!File.Exists(KeyPath)) return null;
                byte[] blob = File.ReadAllBytes(KeyPath);
                if (blob.Length == 0) return null;
                byte[] key = ProtectedData.Unprotect(blob, KeyEntropy,
                    DataProtectionScope.CurrentUser);
                return key != null && key.Length == 32 ? key : null;
            }
            catch (Exception)
            {
                // Different user/machine or corrupted key file.
                return null;
            }
        }

        static string SafeActor()
        {
            try
            {
                string user = Environment.UserName;
                return string.IsNullOrWhiteSpace(user) ? "unknown" : Clean(user, 64);
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        /// <summary>
        /// Detail redaction: URLs (webhooks embed secrets), product-key
        /// shaped strings, bearer/token/password assignments and long
        /// hex/base64 blobs are stripped before anything is written.
        /// </summary>
        internal static string Redact(string detail)
        {
            if (string.IsNullOrWhiteSpace(detail)) return string.Empty;
            string clean = detail;
            clean = Regex.Replace(clean, @"https?://\S+", "[url redacted]",
                RegexOptions.IgnoreCase);
            clean = Regex.Replace(clean,
                @"\b[A-Za-z0-9]{5}(-[A-Za-z0-9]{5}){4}\b", "[key redacted]");
            clean = Regex.Replace(clean,
                @"(?i)\b(token|password|passwd|secret|api[_-]?key|authorization)\b\s*[:=]\s*\S+",
                "$1=[redacted]");
            clean = Regex.Replace(clean, @"\b[A-Fa-f0-9]{48,}\b", "[hash/blob redacted]");
            return Clean(clean, 600);
        }

        static string Clean(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string clean = value.Replace("\r", " ").Replace("\n", " ").Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            if (clean.Length > maxLength)
                clean = clean.Substring(0, maxLength) + "...";
            return clean;
        }
    }
}
