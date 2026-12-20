using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Quarantine for YARA findings (Batch D, item 11). Data/file layer only;
    /// YaraScannerPanel owns confirmation dialogs.
    ///
    /// Safety design:
    ///  - A YARA match is an indicator for investigation, not proof of
    ///    malware. Quarantine is therefore always user-confirmed in the UI
    ///    and fully reversible (restore) until the user permanently deletes.
    ///  - Files live in %APPDATA%\AIO_Tools_ITHelpdesk\quarantine with a
    ///    ".quarantine" suffix (so they cannot be double-clicked/launched by
    ///    association) plus a JSON sidecar (original path, SHA-256, rule,
    ///    time, size). An existing quarantine item is never overwritten.
    ///  - System locations are refused outright: the Windows folder, System32,
    ///    Program Files (both), the running executable itself, and anything
    ///    already inside the quarantine folder. Moving those could break
    ///    Windows or the app; a match there needs expert handling, not a move.
    ///  - Move = copy, verify SHA-256 of the copy, write metadata, then
    ///    delete the original. If the original is locked (in use) the copy
    ///    is rolled back and the error is reported honestly; no process is
    ///    ever force-killed. Restore verifies the hash again and refuses to
    ///    overwrite an existing file at the original path.
    ///  - Every action appends to quarantine-audit.json (local only, capped,
    ///    no secrets, no file contents).
    /// </summary>
    internal sealed class QuarantineEntry {
        [JsonProperty("id")]
        public string Id { get; set; } = string.Empty;
        [JsonProperty("originalPath")]
        public string OriginalPath { get; set; } = string.Empty;
        [JsonProperty("quarantinePath")]
        public string QuarantinePath { get; set; } = string.Empty;
        [JsonProperty("sha256")]
        public string Sha256 { get; set; } = string.Empty;
        [JsonProperty("ruleName")]
        public string RuleName { get; set; } = string.Empty;
        [JsonProperty("sizeBytes")]
        public long SizeBytes { get; set; }
        [JsonProperty("quarantinedUtc")]
        public DateTime QuarantinedUtc { get; set; }
        [JsonIgnore]
        public bool MetadataMissing { get; set; }
    }

    internal sealed class QuarantineResult {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public QuarantineEntry Entry { get; set; }
    }

    internal static class YaraQuarantineHelper {
        static readonly object Gate = new object();
        const int MaxAuditEntries = 500;

        internal static string QuarantineFolder
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "quarantine"); }
        }

        static string AuditPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "quarantine-audit.json"); }
        }

        /// <summary>Returns a refusal reason for protected paths, or null when quarantine is allowed.</summary>
        internal static string ProtectedPathReason(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "No file path was given.";
            string full;
            try { full = Path.GetFullPath(path.Trim()); }
            catch { return "The path is not a valid file path: " + path; }

            if (IsUnder(full, QuarantineFolder))
                return "This file is already in the quarantine folder.";
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (IsUnder(full, windows))
                return "Refused: this file is inside the Windows folder (" + windows + "). " +
                       "Quarantining system files can break Windows. A match here needs expert " +
                       "review (for example Windows Security / SFC), not a move by this tool.";
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (IsUnder(full, programFiles) || IsUnder(full, programFilesX86))
                return "Refused: this file is inside Program Files. Moving an installed program's " +
                       "files can break the application. Uninstall or repair the program instead, " +
                       "and treat the match as an indicator to investigate first.";
            try
            {
                using (Process current = Process.GetCurrentProcess())
                {
                    if (current.MainModule != null &&
                        string.Equals(full, Path.GetFullPath(current.MainModule.FileName),
                                      StringComparison.OrdinalIgnoreCase))
                        return "Refused: this is the running AIO Tools executable itself.";
                }
            }
            catch { /* cannot identify own exe: the folder checks above still apply */ }
            return null;
        }

        static bool IsUnder(string fullPath, string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return false;
            string root;
            try { root = Path.GetFullPath(folder.Trim()); }
            catch { return false; }
            if (!root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                root += Path.DirectorySeparatorChar;
            return (fullPath + Path.DirectorySeparatorChar)
                .StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        internal static QuarantineResult Quarantine(YaraScannerHelper.Finding finding)
        {
            if (finding == null || string.IsNullOrWhiteSpace(finding.Target))
                return Fail("Select a matched file first (process-memory matches cannot be quarantined).");
            string source = finding.Target.Trim();
            string refusal = ProtectedPathReason(source);
            if (refusal != null) { Audit("quarantine-refused", source, finding.RuleName, refusal); return Fail(refusal); }
            if (!File.Exists(source))
                return Fail("The matched file no longer exists:\n" + source);

            string hashBefore = YaraScannerHelper.ComputeSha256(source);
            if (string.IsNullOrEmpty(hashBefore))
                return Fail("Could not read the file to verify its SHA-256 (it may be locked or " +
                            "access-denied). Nothing was moved:\n" + source);
            long size;
            try { size = new FileInfo(source).Length; }
            catch (Exception ex) { return Fail("Could not inspect the file (" + ex.GetType().Name + "). Nothing was moved."); }

            Directory.CreateDirectory(QuarantineFolder);
            string id = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) +
                        "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            string safeName = SanitizeFileName(Path.GetFileName(source));
            string destination = Path.Combine(QuarantineFolder, id + "_" + safeName + ".quarantine");
            if (File.Exists(destination) || File.Exists(destination + ".json"))
                return Fail("A quarantine item with the same generated name already exists; nothing was overwritten. Try again.");

            QuarantineEntry entry = new QuarantineEntry
            {
                Id = id,
                OriginalPath = Path.GetFullPath(source),
                QuarantinePath = destination,
                Sha256 = hashBefore,
                RuleName = finding.RuleName ?? string.Empty,
                SizeBytes = size,
                QuarantinedUtc = DateTime.UtcNow
            };

            try
            {
                // Copy (never overwrite), verify, write metadata, then delete
                // the original. Any failure before the delete rolls the copy
                // back so the file exists in exactly one place.
                File.Copy(source, destination, false);
                string hashAfter = YaraScannerHelper.ComputeSha256(destination);
                if (!string.Equals(hashBefore, hashAfter, StringComparison.OrdinalIgnoreCase))
                {
                    TryDelete(destination);
                    Audit("quarantine-failed", source, entry.RuleName, "SHA-256 mismatch after copy; copy removed.");
                    return Fail("SHA-256 of the quarantine copy did not match the original, so the copy " +
                                "was removed and the original was left untouched.");
                }
                File.WriteAllText(destination + ".json",
                    JsonConvert.SerializeObject(entry, Formatting.Indented), new UTF8Encoding(false));
            }
            catch (UnauthorizedAccessException)
            {
                TryDelete(destination); TryDelete(destination + ".json");
                return Fail("Access denied while copying the file to quarantine. Nothing was moved:\n" + source);
            }
            catch (IOException ex)
            {
                TryDelete(destination); TryDelete(destination + ".json");
                return Fail("Could not copy the file to quarantine (" + ex.Message + "). Nothing was moved.");
            }

            try
            {
                File.Delete(source);
            }
            catch (Exception ex)
            {
                // Locked / in-use original: roll back, never force-kill.
                TryDelete(destination); TryDelete(destination + ".json");
                Audit("quarantine-failed", source, entry.RuleName,
                      "Original locked or undeletable (" + ex.GetType().Name + "); copy rolled back.");
                return Fail("The file could not be removed from its original location - it is probably " +
                            "open or running (" + ex.GetType().Name + "). The quarantine copy was rolled " +
                            "back and nothing was force-closed. Close the program using it and try again:\n" + source);
            }

            Audit("quarantined", entry.OriginalPath, entry.RuleName,
                  "SHA-256 " + entry.Sha256 + " -> " + destination);
            return new QuarantineResult
            {
                Success = true,
                Entry = entry,
                Message = "Quarantined:\n" + entry.OriginalPath + "\n-> " + destination +
                          "\nSHA-256 verified before and after the move. You can restore it from the Quarantine tab."
            };
        }

        internal static List<QuarantineEntry> ListEntries()
        {
            List<QuarantineEntry> entries = new List<QuarantineEntry>();
            if (!Directory.Exists(QuarantineFolder)) return entries;
            string[] files;
            try { files = Directory.GetFiles(QuarantineFolder, "*.quarantine"); }
            catch { return entries; }
            foreach (string file in files)
            {
                QuarantineEntry entry = ReadMetadata(file);
                if (entry == null)
                {
                    entry = new QuarantineEntry
                    {
                        Id = Path.GetFileName(file),
                        OriginalPath = "(metadata missing)",
                        QuarantinePath = file,
                        MetadataMissing = true
                    };
                    try
                    {
                        FileInfo info = new FileInfo(file);
                        entry.SizeBytes = info.Length;
                        entry.QuarantinedUtc = info.LastWriteTimeUtc;
                    }
                    catch { }
                }
                entries.Add(entry);
            }
            entries.Sort((a, b) => b.QuarantinedUtc.CompareTo(a.QuarantinedUtc));
            return entries;
        }

        static QuarantineEntry ReadMetadata(string quarantineFile)
        {
            try
            {
                string sidecar = quarantineFile + ".json";
                if (!File.Exists(sidecar)) return null;
                QuarantineEntry entry = JsonConvert.DeserializeObject<QuarantineEntry>(
                    File.ReadAllText(sidecar, Encoding.UTF8));
                if (entry == null) return null;
                entry.QuarantinePath = quarantineFile;
                return entry;
            }
            catch { return null; }
        }

        internal static QuarantineResult Restore(QuarantineEntry entry)
        {
            string guard = GuardEntry(entry);
            if (guard != null) return Fail(guard);
            if (entry.MetadataMissing || string.IsNullOrWhiteSpace(entry.OriginalPath) ||
                entry.OriginalPath.StartsWith("(", StringComparison.Ordinal))
                return Fail("This item has no metadata, so its original location is unknown and it cannot " +
                            "be restored automatically. It stays in quarantine; delete it permanently only " +
                            "if you are sure it is not needed.");
            string hashNow = YaraScannerHelper.ComputeSha256(entry.QuarantinePath);
            if (!string.IsNullOrEmpty(entry.Sha256) &&
                !string.Equals(hashNow, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                return Fail("SHA-256 of the quarantined file no longer matches its metadata, so it was " +
                            "NOT restored. The file may have been changed inside quarantine.");
            if (File.Exists(entry.OriginalPath))
                return Fail("A file already exists at the original location, and restore never overwrites:\n" +
                            entry.OriginalPath + "\nMove or rename that file first, then restore again.");
            try
            {
                string folder = Path.GetDirectoryName(entry.OriginalPath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.Copy(entry.QuarantinePath, entry.OriginalPath, false);
                string hashRestored = YaraScannerHelper.ComputeSha256(entry.OriginalPath);
                if (!string.IsNullOrEmpty(entry.Sha256) &&
                    !string.Equals(hashRestored, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    TryDelete(entry.OriginalPath);
                    return Fail("SHA-256 after restore did not match; the restored copy was removed and " +
                                "the quarantine item was kept.");
                }
                File.Delete(entry.QuarantinePath);
                TryDelete(entry.QuarantinePath + ".json");
            }
            catch (UnauthorizedAccessException)
            {
                return Fail("Access denied while restoring to:\n" + entry.OriginalPath);
            }
            catch (IOException ex)
            {
                return Fail("Restore failed (" + ex.Message + "). The quarantine item was kept if possible.");
            }
            Audit("restored", entry.OriginalPath, entry.RuleName, "SHA-256 " + entry.Sha256);
            return new QuarantineResult
            {
                Success = true,
                Entry = entry,
                Message = "Restored to its original location (SHA-256 verified):\n" + entry.OriginalPath
            };
        }

        internal static QuarantineResult DeletePermanently(QuarantineEntry entry)
        {
            string guard = GuardEntry(entry);
            if (guard != null) return Fail(guard);
            try
            {
                if (File.Exists(entry.QuarantinePath)) File.Delete(entry.QuarantinePath);
                TryDelete(entry.QuarantinePath + ".json");
            }
            catch (Exception ex)
            {
                return Fail("Permanent delete failed (" + ex.GetType().Name + "): " + ex.Message);
            }
            Audit("deleted-permanently", entry.OriginalPath, entry.RuleName, "SHA-256 " + entry.Sha256);
            return new QuarantineResult
            {
                Success = true,
                Entry = entry,
                Message = "Permanently deleted from quarantine:\n" + entry.OriginalPath
            };
        }

        // Only files directly inside the quarantine folder may be restored or
        // deleted through this helper (path-traversal guard for UI tags).
        static string GuardEntry(QuarantineEntry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.QuarantinePath))
                return "Select a quarantine item first.";
            string full;
            try { full = Path.GetFullPath(entry.QuarantinePath); }
            catch { return "The quarantine path is invalid."; }
            string folder = Path.GetFullPath(QuarantineFolder);
            if (!string.Equals(Path.GetDirectoryName(full), folder, StringComparison.OrdinalIgnoreCase) ||
                !full.EndsWith(".quarantine", StringComparison.OrdinalIgnoreCase))
                return "Refused: that path is not a quarantine item managed by this tool.";
            if (!File.Exists(full)) return "The quarantined file no longer exists:\n" + full;
            entry.QuarantinePath = full;
            return null;
        }

        static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "file";
            StringBuilder sb = new StringBuilder();
            foreach (char c in name)
                sb.Append(Array.IndexOf(Path.GetInvalidFileNameChars(), c) >= 0 ? '_' : c);
            string safe = sb.ToString().Trim();
            if (safe.Length > 80) safe = safe.Substring(0, 80);
            return safe.Length == 0 ? "file" : safe;
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        static QuarantineResult Fail(string message)
        {
            return new QuarantineResult { Success = false, Message = message };
        }

        sealed class AuditEntry {
            [JsonProperty("utc")] public DateTime Utc { get; set; }
            [JsonProperty("action")] public string Action { get; set; } = string.Empty;
            [JsonProperty("originalPath")] public string OriginalPath { get; set; } = string.Empty;
            [JsonProperty("ruleName")] public string RuleName { get; set; } = string.Empty;
            [JsonProperty("detail")] public string Detail { get; set; } = string.Empty;
        }

        static void Audit(string action, string originalPath, string ruleName, string detail)
        {
            lock (Gate)
            {
                try
                {
                    List<AuditEntry> entries = new List<AuditEntry>();
                    if (File.Exists(AuditPath))
                    {
                        List<AuditEntry> loaded = JsonConvert.DeserializeObject<List<AuditEntry>>(
                            File.ReadAllText(AuditPath, Encoding.UTF8));
                        if (loaded != null) entries = loaded;
                    }
                    entries.Add(new AuditEntry
                    {
                        Utc = DateTime.UtcNow,
                        Action = action ?? string.Empty,
                        OriginalPath = originalPath ?? string.Empty,
                        RuleName = ruleName ?? string.Empty,
                        Detail = detail ?? string.Empty
                    });
                    while (entries.Count > MaxAuditEntries) entries.RemoveAt(0);
                    Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
                    string temp = AuditPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    File.WriteAllText(temp, JsonConvert.SerializeObject(entries, Formatting.Indented),
                                      new UTF8Encoding(false));
                    if (File.Exists(AuditPath)) File.Replace(temp, AuditPath, null);
                    else File.Move(temp, AuditPath);
                }
                catch { /* audit failure must not undo a completed quarantine action */ }
            }
            // R2: mirror quarantine actions into the hash-chained audit log.
            // File name only (no full path) to keep the chain shareable.
            AuditChainHelper.Append("Quarantine:" + (action ?? string.Empty),
                System.IO.Path.GetFileName(originalPath ?? string.Empty) +
                " rule=" + (ruleName ?? string.Empty) + " " + (detail ?? string.Empty));
        }
    }
}
