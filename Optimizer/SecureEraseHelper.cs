using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// Secure Erase / Media Sanitization logic (v1.0.3 Batch 4, ROADMAP section 6
    /// item 4, WAITING_LIST section 1.8). UI lives in Controls/SecureErasePanel.cs.
    ///
    /// Standards basis (verified against the NIST primary source, 2026-12-19):
    /// NIST SP 800-88 Rev. 1, Guidelines for Media Sanitization
    /// (https://csrc.nist.gov/pubs/sp/800/88/r1/final) defines three categories:
    ///  - Clear: logical techniques applied through the standard read/write
    ///    interface to all user-addressable locations, protecting against simple
    ///    non-invasive recovery (e.g. overwriting with a fixed value).
    ///  - Purge: physical or logical techniques that render target-data recovery
    ///    infeasible using state-of-the-art laboratory techniques (e.g. ATA/NVMe
    ///    Secure Erase / Sanitize commands, cryptographic erase, degaussing of
    ///    magnetic media).
    ///  - Destroy: renders recovery infeasible with laboratory techniques AND
    ///    makes the media unusable for storage (shred, disintegrate, incinerate).
    /// Rev. 1 also requires verification (full or representative sampled
    /// read-back) and documentation of the sanitization. For magnetic media a
    /// single overwrite pass with a fixed pattern such as binary zeros is the
    /// documented Clear technique; extra passes are offered only as an option
    /// and are not claimed to add NIST assurance. NOTE: NIST withdrew Rev. 1 on
    /// 2025-09-26 and superseded it with SP 800-88 Rev. 2; the
    /// Clear/Purge/Destroy categories carry over, and this panel keeps the
    /// Rev. 1 wording the owner approved while stating the supersession.
    ///
    /// What this helper EXECUTES (and nothing more):
    ///  (a) File/folder Clear overwrite: overwrite the logical content of the
    ///      selected files (zero or random pattern, 1 or 3 passes), Flush(true)
    ///      to disk, sampled read-back verification, then rename + truncate +
    ///      delete. This is file-level Clear only. It does NOT sanitize free
    ///      space, file-system metadata/journals, alternate data streams,
    ///      shadow copies, or (on SSD/NVMe/USB flash) over-provisioned /
    ///      wear-levelled cells the controller no longer maps to the file.
    ///  (b) Bounded free-space wipe on a NON-system drive: fill a new private
    ///      subfolder with pattern files until only a reserve margin remains,
    ///      then delete them (cleanup in finally, also on cancel/failure).
    /// Purge (manufacturer/BIOS Secure Erase, BitLocker crypto-erase) and
    /// Destroy are GUIDANCE ONLY here - no code path in this app issues a
    /// drive sanitize command or erases a disk/partition, and the system
    /// drive is refused for free-space filling while Windows is running.
    /// An operator-attested record can document a Purge/Destroy performed
    /// outside this app; it is labelled as attested, never as app-verified.
    ///
    /// Windows/.NET APIs (Microsoft Learn, checked 2026-12-19):
    /// FileStream.Flush(Boolean) flushes intermediate buffers to disk;
    /// FileOptions.WriteThrough writes through the OS cache; DriveInfo
    /// AvailableFreeSpace accounts for quotas, TotalSize/DriveType/IsReady
    /// describe the volume; RandomNumberGenerator is the cryptographic RNG.
    /// </summary>
    internal sealed class SecureErasePreviewFile {
        public string Path { get; set; } = string.Empty;
        public long Length { get; set; }
    }

    internal sealed class SecureErasePreview {
        public string TargetPath { get; set; } = string.Empty;
        public bool IsFolder { get; set; }
        public List<SecureErasePreviewFile> Files { get; set; } = new List<SecureErasePreviewFile>();
        public List<string> Directories { get; set; } = new List<string>();
        public long TotalBytes { get; set; }
        public int SkippedReparse { get; set; }
        public int Inaccessible { get; set; }
        public int EncryptedOrCompressed { get; set; }
        public List<string> Notes { get; set; } = new List<string>();
        public bool IsComplete { get { return SkippedReparse == 0 && Inaccessible == 0; } }
    }

    internal sealed class FreeSpacePreview {
        public string FolderPath { get; set; } = string.Empty;
        public string DriveRoot { get; set; } = string.Empty;
        public string DriveLabel { get; set; } = string.Empty;
        public string DriveFormat { get; set; } = string.Empty;
        public long TotalBytes { get; set; }
        public long AvailableBytes { get; set; }
        public long ReserveBytes { get; set; }
        public long TargetBytes { get; set; }
    }

    internal sealed class SecureEraseResult {
        public string Status { get; set; } = "Failed"; // Completed / Partial / Cancelled / Failed
        public int FilesErased { get; set; }
        public int FilesFailed { get; set; }
        public long BytesOverwritten { get; set; }
        public int VerifiedFiles { get; set; }
        public long VerifiedSampleBytes { get; set; }
        public string VerificationText { get; set; } = "Not run.";
        public List<string> Messages { get; set; } = new List<string>();
        public SanitizationRecord Record { get; set; }
        public string RecordJsonPath { get; set; } = string.Empty;
        public string RecordTextPath { get; set; } = string.Empty;
        public string RecordHtmlPath { get; set; } = string.Empty;
    }

    internal sealed class SanitizationRecord {
        [JsonProperty("recordId")] public string RecordId { get; set; } = string.Empty;
        [JsonProperty("timestampUtc")] public DateTime TimestampUtc { get; set; }
        [JsonProperty("operator")] public string Operator { get; set; } = string.Empty;
        [JsonProperty("machine")] public string Machine { get; set; } = string.Empty;
        [JsonProperty("targetDescription")] public string TargetDescription { get; set; } = string.Empty;
        [JsonProperty("mediaDescription")] public string MediaDescription { get; set; } = string.Empty;
        [JsonProperty("serial")] public string Serial { get; set; } = string.Empty;
        [JsonProperty("methodClass")] public string MethodClass { get; set; } = string.Empty; // Clear / Purge / Destroy
        [JsonProperty("method")] public string Method { get; set; } = string.Empty;
        [JsonProperty("passes")] public int Passes { get; set; }
        [JsonProperty("pattern")] public string Pattern { get; set; } = string.Empty;
        [JsonProperty("verification")] public string Verification { get; set; } = string.Empty;
        [JsonProperty("result")] public string Result { get; set; } = string.Empty;
        [JsonProperty("executedByThisApp")] public bool ExecutedByThisApp { get; set; }
        [JsonProperty("notes")] public string Notes { get; set; } = string.Empty;
        // SHA-256 of this record serialized WITHOUT this field (see SaveRecord).
        [JsonProperty("recordSha256")] public string RecordSha256 { get; set; } = string.Empty;
    }

    internal static class SecureEraseHelper {
        const int BufferSize = 1024 * 1024;
        const int MaxPreviewFiles = 50000;
        const long FreeSpaceChunkBytes = 256L * 1024 * 1024;
        const long MinFreeSpaceTargetBytes = 16L * 1024 * 1024;

        internal static string RecordFolder
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "secure-erase"); }
        }

        // ------------------------------------------------------------------
        // Protected-path refusal (checked at preview AND again per file)
        // ------------------------------------------------------------------
        static string Normalize(string path)
        {
            string full = Path.GetFullPath(path);
            string root = Path.GetPathRoot(full);
            if (full.Length > root.Length)
                full = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return full;
        }

        static bool IsSameOrUnder(string path, string root)
        {
            if (string.IsNullOrEmpty(root)) return false;
            string p = Normalize(path);
            string r = Normalize(root);
            if (string.Equals(p, r, StringComparison.OrdinalIgnoreCase)) return true;
            return p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        static List<string> ProtectedRoots()
        {
            List<string> roots = new List<string>();
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.System));
            AddRoot(roots, Environment.GetEnvironmentVariable("windir"));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles));
            AddRoot(roots, Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFilesX86));
            AddRoot(roots, AppDomain.CurrentDomain.BaseDirectory);
            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exe)) AddRoot(roots, Path.GetDirectoryName(exe));
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.ProtectedRoots",
                    "Executing assembly location unavailable.", ex.GetType().Name);
            }
            AddRoot(roots, RecordFolder);
            AddRoot(roots, SecretProtectionHelper.AppDataFolder);
            return roots;
        }

        static void AddRoot(List<string> roots, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string n = Normalize(path);
                foreach (string existing in roots)
                    if (string.Equals(existing, n, StringComparison.OrdinalIgnoreCase)) return;
                roots.Add(n);
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.AddRoot",
                    "Protected root could not be normalized.", ex.GetType().Name);
            }
        }

        /// <summary>Returns a refusal reason, or null when the target is allowed.</summary>
        internal static string RefusalReason(string targetPath)
        {
            if (string.IsNullOrWhiteSpace(targetPath)) return "No target selected.";
            string trimmed = targetPath.Trim();
            if (trimmed.StartsWith("\\\\", StringComparison.Ordinal))
                return "Network (UNC) paths are refused: overwrite guarantees do not hold over a network share.";
            string full;
            try { full = Normalize(trimmed); }
            catch (Exception ex) { return "Invalid path: " + ex.Message; }
            string root = Path.GetPathRoot(full);
            if (string.Equals(full, Normalize(root), StringComparison.OrdinalIgnoreCase))
                return "A whole drive root is refused. This app never erases a disk or partition; see Purge/Destroy guidance.";
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile) &&
                string.Equals(full, Normalize(profile), StringComparison.OrdinalIgnoreCase))
                return "Your whole user profile folder is refused. Select a specific file or subfolder instead.";
            foreach (string protectedRoot in ProtectedRoots())
            {
                if (IsSameOrUnder(full, protectedRoot))
                    return "Refused: the target is inside a protected location (" + protectedRoot +
                           ") - Windows, Program Files, this app, or its records are never erased.";
                if (IsSameOrUnder(protectedRoot, full))
                    return "Refused: the target folder contains a protected location (" + protectedRoot +
                           "). Select a narrower folder.";
            }
            return null;
        }

        static bool IsReparse(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.IsReparse", "Attributes unreadable.", ex.GetType().Name);
                return true; // unknown -> treat as link, never follow blindly
            }
        }

        // ------------------------------------------------------------------
        // Preview (read-only)
        // ------------------------------------------------------------------
        internal static bool TryPreview(string targetPath, out SecureErasePreview preview, out string error)
        {
            preview = null;
            error = RefusalReason(targetPath);
            if (error != null) return false;
            string full = Normalize(targetPath.Trim());
            bool isFile = File.Exists(full);
            bool isFolder = Directory.Exists(full);
            if (!isFile && !isFolder) { error = "Target does not exist: " + full; return false; }
            if (IsReparse(full))
            {
                error = "The target is a link/junction (reparse point) and is refused. " +
                        "Select the real file/folder so nothing outside the selection is touched.";
                return false;
            }
            preview = new SecureErasePreview { TargetPath = full, IsFolder = isFolder };
            if (isFile)
            {
                AddPreviewFile(preview, full);
            }
            else
            {
                Stack<string> stack = new Stack<string>();
                stack.Push(full);
                while (stack.Count > 0)
                {
                    string dir = stack.Pop();
                    preview.Directories.Add(dir);
                    string[] files;
                    string[] subdirs;
                    try
                    {
                        files = Directory.GetFiles(dir);
                        subdirs = Directory.GetDirectories(dir);
                    }
                    catch (Exception ex)
                    {
                        preview.Inaccessible++;
                        preview.Notes.Add("Inaccessible folder skipped: " + dir + " (" + ex.GetType().Name + ")");
                        continue;
                    }
                    foreach (string file in files)
                    {
                        if (preview.Files.Count >= MaxPreviewFiles)
                        {
                            error = "More than " + MaxPreviewFiles.ToString("N0", CultureInfo.InvariantCulture) +
                                    " files. Select a smaller folder so the preview stays reviewable.";
                            preview = null;
                            return false;
                        }
                        if (IsReparse(file)) { preview.SkippedReparse++; continue; }
                        AddPreviewFile(preview, file);
                    }
                    foreach (string sub in subdirs)
                    {
                        if (IsReparse(sub)) { preview.SkippedReparse++; continue; }
                        stack.Push(sub);
                    }
                }
            }
            if (preview.Files.Count == 0 && !isFolder)
            {
                error = "No files found in the selected folder.";
                preview = null;
                return false;
            }
            if (preview.EncryptedOrCompressed > 0)
                preview.Notes.Add(preview.EncryptedOrCompressed.ToString(CultureInfo.InvariantCulture) +
                    " file(s) are NTFS-encrypted/compressed/sparse: logical content is overwritten, " +
                    "but Clear claims are weaker - prefer Purge for sensitive media.");
            if (!preview.IsComplete)
                preview.Notes.Add("Preview is INCOMPLETE (links or inaccessible folders were skipped). " +
                    "Erase stays blocked until the selection contains only regular, readable files.");
            error = null;
            return true;
        }

        static void AddPreviewFile(SecureErasePreview preview, string path)
        {
            try
            {
                FileInfo info = new FileInfo(path);
                preview.Files.Add(new SecureErasePreviewFile { Path = path, Length = info.Length });
                preview.TotalBytes += info.Length;
                FileAttributes attrs = info.Attributes;
                if ((attrs & (FileAttributes.Encrypted | FileAttributes.Compressed | FileAttributes.SparseFile)) != 0)
                    preview.EncryptedOrCompressed++;
            }
            catch (Exception ex)
            {
                preview.Inaccessible++;
                preview.Notes.Add("Unreadable file skipped: " + path + " (" + ex.GetType().Name + ")");
            }
        }

        // ------------------------------------------------------------------
        // (a) File/folder Clear overwrite
        // ------------------------------------------------------------------
        internal static SecureEraseResult EraseFiles(SecureErasePreview preview, int passes, bool randomPattern,
            Action<int, string> progress, CancellationToken token)
        {
            SecureEraseResult result = new SecureEraseResult();
            if (preview == null || preview.Files.Count == 0)
            {
                result.Messages.Add("Nothing to erase (empty preview).");
                return result;
            }
            if (!preview.IsComplete)
            {
                result.Messages.Add("Erase refused: preview was incomplete (links/inaccessible items).");
                return result;
            }
            if (passes != 1 && passes != 3) passes = 1;
            long totalWork = Math.Max(1, preview.TotalBytes * passes);
            long doneWork = 0;
            bool cancelled = false;

            foreach (SecureErasePreviewFile file in preview.Files)
            {
                if (token.IsCancellationRequested) { cancelled = true; break; }
                string refusal = RefusalReason(file.Path);
                if (refusal != null)
                {
                    result.FilesFailed++;
                    result.Messages.Add("Refused at erase time: " + file.Path + " - " + refusal);
                    continue;
                }
                if (!File.Exists(file.Path))
                {
                    result.FilesFailed++;
                    result.Messages.Add("Missing at erase time (not erased by this run): " + file.Path);
                    continue;
                }
                if (IsReparse(file.Path))
                {
                    result.FilesFailed++;
                    result.Messages.Add("Became a link since preview, skipped: " + file.Path);
                    continue;
                }
                try
                {
                    long length = new FileInfo(file.Path).Length;
                    byte[] lastBuffer = null;
                    ClearReadOnly(file.Path);
                    using (FileStream stream = new FileStream(file.Path, FileMode.Open, FileAccess.ReadWrite,
                               FileShare.None, BufferSize, FileOptions.WriteThrough))
                    {
                        for (int pass = 1; pass <= passes; pass++)
                        {
                            byte[] buffer = MakeBuffer(randomPattern);
                            lastBuffer = buffer;
                            stream.Position = 0;
                            long remaining = length;
                            while (remaining > 0)
                            {
                                if (token.IsCancellationRequested) { cancelled = true; break; }
                                int chunk = (int)Math.Min(BufferSize, remaining);
                                stream.Write(buffer, 0, chunk);
                                remaining -= chunk;
                                doneWork += chunk;
                                result.BytesOverwritten += chunk;
                                Report(progress, doneWork, totalWork,
                                    "Overwriting " + Path.GetFileName(file.Path) +
                                    " (pass " + pass.ToString(CultureInfo.InvariantCulture) + "/" +
                                    passes.ToString(CultureInfo.InvariantCulture) + ")");
                            }
                            stream.Flush(true);
                            if (cancelled) break;
                        }
                        if (!cancelled)
                        {
                            long sampled;
                            bool verified = VerifySample(stream, length, lastBuffer, out sampled);
                            result.VerifiedSampleBytes += sampled;
                            if (!verified)
                            {
                                result.FilesFailed++;
                                result.Messages.Add("Verification FAILED, file kept for investigation: " + file.Path);
                                continue;
                            }
                            result.VerifiedFiles++;
                        }
                    }
                    if (cancelled)
                    {
                        result.Messages.Add("Cancelled during " + file.Path +
                            " - that file may be PARTIALLY overwritten and was NOT deleted.");
                        break;
                    }
                    RenameTruncateDelete(file.Path, result);
                    result.FilesErased++;
                }
                catch (IOException ex)
                {
                    result.FilesFailed++;
                    result.Messages.Add("Locked or I/O error, not erased: " + file.Path + " (" + ex.Message + ")");
                }
                catch (UnauthorizedAccessException ex)
                {
                    result.FilesFailed++;
                    result.Messages.Add("Access denied, not erased: " + file.Path + " (" + ex.Message + ")");
                }
                catch (Exception ex)
                {
                    result.FilesFailed++;
                    result.Messages.Add("Failed, not erased: " + file.Path + " (" +
                        ex.GetType().Name + ": " + ex.Message + ")");
                }
            }

            if (!cancelled && preview.IsFolder)
                RemoveEmptyDirectories(preview, result);

            result.Status = cancelled ? "Cancelled"
                : result.FilesFailed == 0 ? "Completed"
                : result.FilesErased > 0 ? "Partial" : "Failed";
            result.VerificationText = result.VerifiedFiles.ToString(CultureInfo.InvariantCulture) +
                " file(s) sample-verified, " +
                result.VerifiedSampleBytes.ToString("N0", CultureInfo.InvariantCulture) +
                " byte(s) read back and matched the overwrite pattern (sampled blocks incl. start/middle/end).";
            Report(progress, cancelled ? doneWork : totalWork, totalWork, "Finished: " + result.Status);

            SanitizationRecord record = NewRecord();
            record.TargetDescription = (preview.IsFolder ? "Folder: " : "File: ") + preview.TargetPath +
                " (" + preview.Files.Count.ToString(CultureInfo.InvariantCulture) + " file(s), " +
                preview.TotalBytes.ToString("N0", CultureInfo.InvariantCulture) + " byte(s) at preview)";
            record.MediaDescription = DescribeVolume(preview.TargetPath);
            record.Serial = "N/A (file-level Clear; physical disk serial not collected)";
            record.MethodClass = "Clear";
            record.Method = "File/folder overwrite through the standard read/write interface, " +
                "Flush(true), sampled read-back verification, rename + truncate + delete (NIST SP 800-88 Clear). " +
                "Does not sanitize free space, metadata/journals, alternate data streams, shadow copies, " +
                "or flash over-provisioned cells.";
            record.Passes = passes;
            record.Pattern = randomPattern ? "Random (cryptographic RNG buffer, repeated)" : "Fixed zeros";
            record.Verification = result.VerificationText;
            record.Result = result.Status + ": " + result.FilesErased.ToString(CultureInfo.InvariantCulture) +
                " erased, " + result.FilesFailed.ToString(CultureInfo.InvariantCulture) + " failed/refused.";
            record.ExecutedByThisApp = true;
            record.Notes = string.Join(" ", result.Messages.ToArray());
            FinishWithRecord(result, record, "SecureEraseClear");
            return result;
        }

        static void ClearReadOnly(string path)
        {
            try
            {
                FileAttributes attrs = File.GetAttributes(path);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.ClearReadOnly", "Read-only flag not cleared.", ex.GetType().Name);
            }
        }

        static byte[] MakeBuffer(bool randomPattern)
        {
            byte[] buffer = new byte[BufferSize];
            if (randomPattern)
            {
                using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                {
                    rng.GetBytes(buffer);
                }
            }
            return buffer; // zero-filled when not random
        }

        /// <summary>Sampled read-back: up to 16 blocks of 64 KiB incl. start/middle/end.</summary>
        static bool VerifySample(FileStream stream, long length, byte[] expectedBuffer, out long sampledBytes)
        {
            sampledBytes = 0;
            if (length == 0 || expectedBuffer == null) return true;
            const int block = 64 * 1024;
            List<long> offsets = new List<long>();
            offsets.Add(0);
            if (length > block) offsets.Add(length - block);
            if (length > block * 2) offsets.Add(length / 2);
            for (int i = 1; i <= 13; i++)
            {
                long offset = length * i / 14;
                if (offset + block > length) offset = Math.Max(0, length - block);
                if (!offsets.Contains(offset)) offsets.Add(offset);
            }
            byte[] read = new byte[block];
            foreach (long offset in offsets)
            {
                int want = (int)Math.Min(block, length - offset);
                stream.Position = offset;
                int got = 0;
                while (got < want)
                {
                    int n = stream.Read(read, got, want - got);
                    if (n <= 0) return false;
                    got += n;
                }
                for (int i = 0; i < want; i++)
                {
                    byte expected = expectedBuffer[(offset + i) % expectedBuffer.Length];
                    if (read[i] != expected) return false;
                }
                sampledBytes += want;
            }
            return true;
        }

        static void RenameTruncateDelete(string path, SecureEraseResult result)
        {
            string dir = Path.GetDirectoryName(path);
            string renamed = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".erasedtmp");
            try
            {
                File.Move(path, renamed);
            }
            catch (Exception ex)
            {
                result.Messages.Add("Rename before delete failed (" + ex.GetType().Name +
                    "); deleting the overwritten file under its original name: " + path);
                File.Delete(path);
                return;
            }
            try
            {
                using (FileStream stream = new FileStream(renamed, FileMode.Open, FileAccess.Write,
                           FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.SetLength(0);
                    stream.Flush(true);
                }
            }
            catch (Exception ex)
            {
                result.Messages.Add("Truncate after rename failed (" + ex.GetType().Name +
                    "); the renamed overwritten file is still deleted next.");
            }
            File.Delete(renamed);
        }

        static void RemoveEmptyDirectories(SecureErasePreview preview, SecureEraseResult result)
        {
            List<string> dirs = new List<string>(preview.Directories);
            dirs.Sort((a, b) => b.Length.CompareTo(a.Length)); // deepest first
            foreach (string dir in dirs)
            {
                if (RefusalReason(dir) != null) continue;
                try
                {
                    if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0)
                        Directory.Delete(dir, false);
                }
                catch (Exception ex)
                {
                    result.Messages.Add("Empty folder could not be removed: " + dir +
                        " (" + ex.GetType().Name + ")");
                }
            }
        }

        // ------------------------------------------------------------------
        // (b) Bounded free-space wipe (non-system drive only)
        // ------------------------------------------------------------------
        internal static bool TryPreviewFreeSpace(string folderPath, out FreeSpacePreview preview, out string error)
        {
            preview = null;
            error = RefusalReason(folderPath);
            if (error != null) return false;
            string full = Normalize(folderPath.Trim());
            if (!Directory.Exists(full)) { error = "Folder does not exist: " + full; return false; }
            if (IsReparse(full)) { error = "The folder is a link/junction and is refused."; return false; }
            string root = Path.GetPathRoot(full);
            string systemRoot = Path.GetPathRoot(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            if (!string.IsNullOrEmpty(systemRoot) &&
                string.Equals(Normalize(root), Normalize(systemRoot), StringComparison.OrdinalIgnoreCase))
            {
                error = "Refused: free-space filling on the running Windows system drive (" + root +
                        ") can starve Windows and running apps. Use a non-system drive, or Purge guidance " +
                        "for the system disk from manufacturer/BIOS tools while booted elsewhere.";
                return false;
            }
            DriveInfo drive;
            try { drive = new DriveInfo(root); }
            catch (Exception ex) { error = "Drive unavailable: " + ex.Message; return false; }
            if (!drive.IsReady) { error = "Drive is not ready: " + root; return false; }
            if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
            {
                error = "Only fixed/removable local drives are supported (this is " + drive.DriveType + ").";
                return false;
            }
            long reserve = Math.Max(1024L * 1024 * 1024, drive.TotalSize / 20); // >=1 GiB or 5%
            long available = drive.AvailableFreeSpace;
            long target = available - reserve;
            if (target < MinFreeSpaceTargetBytes)
            {
                error = "Not enough free space above the safety reserve (" +
                        FormatBytes(reserve) + " is always kept free). Available: " + FormatBytes(available) + ".";
                return false;
            }
            preview = new FreeSpacePreview
            {
                FolderPath = full,
                DriveRoot = root,
                DriveLabel = SafeDriveText(() => drive.VolumeLabel),
                DriveFormat = SafeDriveText(() => drive.DriveFormat),
                TotalBytes = drive.TotalSize,
                AvailableBytes = available,
                ReserveBytes = reserve,
                TargetBytes = target
            };
            error = null;
            return true;
        }

        static string SafeDriveText(Func<string> read)
        {
            try { return read() ?? string.Empty; }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.SafeDriveText", "Drive text unavailable.", ex.GetType().Name);
                return string.Empty;
            }
        }

        internal static SecureEraseResult WipeFreeSpace(FreeSpacePreview preview, bool randomPattern,
            Action<int, string> progress, CancellationToken token)
        {
            SecureEraseResult result = new SecureEraseResult();
            if (preview == null)
            {
                result.Messages.Add("No free-space preview.");
                return result;
            }
            // Re-validate at run time; the drive state may have changed.
            FreeSpacePreview fresh;
            string error;
            if (!TryPreviewFreeSpace(preview.FolderPath, out fresh, out error))
            {
                result.Messages.Add("Refused at run time: " + error);
                return result;
            }
            string workFolder = Path.Combine(fresh.FolderPath,
                "AIO_FreeSpaceWipe_" + Guid.NewGuid().ToString("N"));
            List<string> created = new List<string>();
            bool cancelled = false;
            string failure = null;
            long written = 0;
            try
            {
                Directory.CreateDirectory(workFolder);
                int index = 0;
                while (written < fresh.TargetBytes)
                {
                    if (token.IsCancellationRequested) { cancelled = true; break; }
                    DriveInfo drive = new DriveInfo(fresh.DriveRoot);
                    if (!drive.IsReady || drive.AvailableFreeSpace <= fresh.ReserveBytes)
                    {
                        result.Messages.Add("Stopped: free space reached the safety reserve.");
                        break;
                    }
                    long chunkBytes = Math.Min(FreeSpaceChunkBytes, fresh.TargetBytes - written);
                    chunkBytes = Math.Min(chunkBytes, drive.AvailableFreeSpace - fresh.ReserveBytes);
                    if (chunkBytes < 1024 * 1024) break;
                    string file = Path.Combine(workFolder,
                        "wipe_" + index.ToString("D4", CultureInfo.InvariantCulture) + ".tmp");
                    index++;
                    created.Add(file);
                    byte[] buffer = MakeBuffer(randomPattern);
                    using (FileStream stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write,
                               FileShare.None, BufferSize, FileOptions.WriteThrough))
                    {
                        long remaining = chunkBytes;
                        while (remaining > 0)
                        {
                            if (token.IsCancellationRequested) { cancelled = true; break; }
                            int chunk = (int)Math.Min(BufferSize, remaining);
                            stream.Write(buffer, 0, chunk);
                            remaining -= chunk;
                            written += chunk;
                            result.BytesOverwritten += chunk;
                            Report(progress, written, fresh.TargetBytes,
                                "Filling free space on " + fresh.DriveRoot + " (" +
                                FormatBytes(written) + " / " + FormatBytes(fresh.TargetBytes) + ")");
                        }
                        stream.Flush(true);
                    }
                    if (cancelled) break;
                }
            }
            catch (IOException ex) { failure = "I/O error (disk may have filled from other activity): " + ex.Message; }
            catch (UnauthorizedAccessException ex) { failure = "Access denied: " + ex.Message; }
            catch (Exception ex) { failure = ex.GetType().Name + ": " + ex.Message; }
            finally
            {
                // Cleanup ALWAYS runs: cancel, failure, or success.
                foreach (string file in created)
                {
                    try { if (File.Exists(file)) File.Delete(file); }
                    catch (Exception ex)
                    {
                        result.Messages.Add("CLEANUP FAILED - delete manually: " + file +
                            " (" + ex.GetType().Name + ")");
                    }
                }
                try
                {
                    if (Directory.Exists(workFolder) &&
                        Directory.GetFileSystemEntries(workFolder).Length == 0)
                        Directory.Delete(workFolder, false);
                    else if (Directory.Exists(workFolder))
                        result.Messages.Add("CLEANUP INCOMPLETE - folder remains, delete manually: " + workFolder);
                }
                catch (Exception ex)
                {
                    result.Messages.Add("CLEANUP FAILED - folder remains, delete manually: " +
                        workFolder + " (" + ex.GetType().Name + ")");
                }
            }
            if (failure != null) result.Messages.Add(failure);
            result.FilesErased = created.Count;
            result.VerificationText = "No read-back verification is possible for deleted free-space " +
                "filler files; assurance is limited to bytes written + Flush(true) before deletion. " +
                "This is Clear-level free-space overwriting only and does not reach flash " +
                "over-provisioned cells, metadata, or shadow copies.";
            bool cleanupFailed = result.Messages.Exists(m =>
                m.IndexOf("CLEANUP FAILED", StringComparison.Ordinal) >= 0 ||
                m.IndexOf("CLEANUP INCOMPLETE", StringComparison.Ordinal) >= 0);
            bool shortWrite = fresh.TargetBytes > 0 && written < fresh.TargetBytes * 0.95;
            if (shortWrite && !cancelled && failure == null)
                result.Messages.Add("Only " + FormatBytes(written) + " of the " +
                    FormatBytes(fresh.TargetBytes) + " target was written (reserve/other activity), so this is Partial, not Completed.");
            result.Status = cancelled ? "Cancelled"
                : failure != null || cleanupFailed || shortWrite
                    ? (written > 0 ? "Partial" : "Failed") : "Completed";
            Report(progress, written, Math.Max(1, fresh.TargetBytes), "Finished: " + result.Status);

            SanitizationRecord record = NewRecord();
            record.TargetDescription = "Free space on " + fresh.DriveRoot + " via folder " + fresh.FolderPath +
                " (target " + FormatBytes(fresh.TargetBytes) + ", reserve kept " +
                FormatBytes(fresh.ReserveBytes) + ", written " + FormatBytes(written) + ")";
            record.MediaDescription = DescribeVolume(fresh.FolderPath);
            record.Serial = "N/A (volume-level free-space Clear; physical disk serial not collected)";
            record.MethodClass = "Clear";
            record.Method = "Bounded free-space fill with pattern files on a non-system drive, " +
                "Flush(true), then deletion of the filler files (NIST SP 800-88 Clear level). " +
                "Not a whole-disk sanitization.";
            record.Passes = 1;
            record.Pattern = randomPattern ? "Random (cryptographic RNG buffer, repeated)" : "Fixed zeros";
            record.Verification = result.VerificationText;
            record.Result = result.Status + ": " + FormatBytes(written) + " written in " +
                created.Count.ToString(CultureInfo.InvariantCulture) + " filler file(s), then deleted.";
            record.ExecutedByThisApp = true;
            record.Notes = string.Join(" ", result.Messages.ToArray());
            FinishWithRecord(result, record, "SecureEraseFreeSpace");
            return result;
        }

        // ------------------------------------------------------------------
        // Decision helper (pure guidance, executes nothing)
        // ------------------------------------------------------------------
        internal static string Recommend(string media, bool reuse, bool sensitive, bool working)
        {
            string en;
            string vn;
            if (!working)
            {
                en = "Recommendation: DESTROY (guidance only). A drive that does not spin up / is not " +
                     "detected cannot be Cleared or Purged reliably. Use a certified destruction service " +
                     "or shredder rated for the media, keep the serial + destruction certificate.";
                vn = "Khuyến nghị: DESTROY (chỉ hướng dẫn). Ổ không quay/không nhận diện được thì không " +
                     "Clear/Purge tin cậy được. Dùng dịch vụ hủy chứng nhận/máy hủy đúng loại media, giữ serial + chứng nhận hủy.";
            }
            else if (!reuse)
            {
                en = "Recommendation: DESTROY (guidance only), or PURGE first if policy requires it. " +
                     "Media leaving your control forever with no reuse is the Destroy case in NIST SP 800-88.";
                vn = "Khuyến nghị: DESTROY (chỉ hướng dẫn), hoặc PURGE trước nếu quy định yêu cầu. " +
                     "Media rời khỏi kiểm soát vĩnh viễn và không tái sử dụng là trường hợp Destroy theo NIST SP 800-88.";
            }
            else if (media == "SSD" || media == "NVMe" || media == "USB")
            {
                en = "Recommendation: PURGE (guidance only) via the manufacturer tool / BIOS-UEFI Secure " +
                     "Erase / NVMe Sanitize, or BitLocker crypto-erase if the volume was encrypted from " +
                     "the start. File overwrite (Clear) on flash is weakened by wear-leveling and " +
                     "over-provisioning and adds wear; use Clear only for low-sensitivity file cleanup.";
                vn = "Khuyến nghị: PURGE (chỉ hướng dẫn) bằng công cụ hãng / BIOS-UEFI Secure Erase / " +
                     "NVMe Sanitize, hoặc crypto-erase BitLocker nếu volume đã mã hóa từ đầu. Ghi đè file " +
                     "(Clear) trên flash bị yếu đi do wear-leveling/over-provisioning và gây mòn; chỉ dùng Clear cho file ít nhạy cảm.";
            }
            else if (sensitive)
            {
                en = "Recommendation: PURGE (guidance only) for a sensitive HDD that will be reused/" +
                     "transferred (ATA Secure Erase via manufacturer/BIOS tool), then verify + document. " +
                     "Clear overwrite protects against simple recovery only.";
                vn = "Khuyến nghị: PURGE (chỉ hướng dẫn) cho HDD nhạy cảm sẽ tái sử dụng/chuyển giao " +
                     "(ATA Secure Erase qua công cụ hãng/BIOS), rồi kiểm chứng + lập hồ sơ. Clear chỉ chống khôi phục đơn giản.";
            }
            else
            {
                en = "Recommendation: CLEAR is reasonable for a working HDD staying in your control with " +
                     "low-sensitivity data: single-pass overwrite (this panel, file/folder or free-space), " +
                     "sampled verification, and a sanitization record. Escalate to Purge if the drive leaves your control.";
                vn = "Khuyến nghị: CLEAR hợp lý cho HDD còn tốt, ở trong kiểm soát của bạn, dữ liệu ít nhạy cảm: " +
                     "ghi đè một lượt (panel này), kiểm chứng lấy mẫu và lập biên bản. Nâng lên Purge nếu ổ rời khỏi kiểm soát.";
            }
            return OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN ? vn : en;
        }

        // ------------------------------------------------------------------
        // Sanitization record / certificate store (%APPDATA%)
        // ------------------------------------------------------------------
        static SanitizationRecord NewRecord()
        {
            return new SanitizationRecord
            {
                RecordId = Guid.NewGuid().ToString("N"),
                TimestampUtc = DateTime.UtcNow,
                Operator = Environment.UserName,
                Machine = Environment.MachineName
            };
        }

        internal static SecureEraseResult CreateAttestedRecord(string methodClass, string mediaDescription,
            string serial, string method, string verification, string notes)
        {
            SecureEraseResult result = new SecureEraseResult();
            SanitizationRecord record = NewRecord();
            record.TargetDescription = "External media (operator-attested): " + (mediaDescription ?? string.Empty);
            record.MediaDescription = mediaDescription ?? string.Empty;
            record.Serial = string.IsNullOrWhiteSpace(serial) ? "Not recorded by operator" : serial.Trim();
            record.MethodClass = methodClass;
            record.Method = method ?? string.Empty;
            record.Passes = 0;
            record.Pattern = "N/A (performed outside this app)";
            record.Verification = string.IsNullOrWhiteSpace(verification)
                ? "Not recorded by operator." : verification.Trim();
            record.Result = "Operator-attested - NOT executed or verified by this app.";
            record.ExecutedByThisApp = false;
            record.Notes = notes ?? string.Empty;
            result.Status = "Completed";
            result.VerificationText = record.Verification;
            FinishWithRecord(result, record, "SecureEraseAttested");
            return result;
        }

        static void FinishWithRecord(SecureEraseResult result, SanitizationRecord record, string auditKind)
        {
            result.Record = record;
            try
            {
                string jsonPath; string textPath; string htmlPath;
                SaveRecord(record, out jsonPath, out textPath, out htmlPath);
                result.RecordJsonPath = jsonPath;
                result.RecordTextPath = textPath;
                result.RecordHtmlPath = htmlPath;
            }
            catch (Exception ex)
            {
                result.Messages.Add("Sanitization record could not be saved: " +
                    ex.GetType().Name + ": " + ex.Message);
                Logger.LogError("SecureEraseHelper.SaveRecord", "Record save failed.", ex.GetType().Name);
            }
            // Audit entry via the Batch 1 history store (no file contents/secrets).
            TweakUndoHelper.RecordAudit(auditKind,
                result.Status == "Completed" ? "Info" : "Failed",
                record.MethodClass + " " + result.Status + " - " + record.Result +
                " Record " + record.RecordId + ".");
        }

        static void SaveRecord(SanitizationRecord record, out string jsonPath, out string textPath, out string htmlPath)
        {
            Directory.CreateDirectory(RecordFolder);
            // Hash the canonical record without the hash field, then stamp it.
            record.RecordSha256 = string.Empty;
            string canonical = JsonConvert.SerializeObject(record, Formatting.None);
            record.RecordSha256 = Sha256Hex(new UTF8Encoding(false).GetBytes(canonical));
            string stamp = record.TimestampUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string baseName = "sanitization-" + stamp + "-" + record.RecordId.Substring(0, 8);
            jsonPath = Path.Combine(RecordFolder, baseName + ".json");
            textPath = Path.Combine(RecordFolder, baseName + ".txt");
            htmlPath = Path.Combine(RecordFolder, baseName + ".html");
            WriteNewFile(jsonPath, JsonConvert.SerializeObject(record, Formatting.Indented));
            WriteNewFile(textPath, RecordText(record));
            WriteNewFile(htmlPath, RecordHtml(record));
        }

        static void WriteNewFile(string path, string content)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write,
                           FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch (Exception ex)
                {
                    Logger.LogError("SecureEraseHelper.WriteNewFile", "Temp cleanup failed.", ex.GetType().Name);
                }
            }
        }

        static string Sha256Hex(byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        internal static string RecordText(SanitizationRecord r)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("SANITIZATION RECORD / CERTIFICATE (NIST SP 800-88 categories)");
            sb.AppendLine("==============================================================");
            AppendField(sb, "Record ID", r.RecordId);
            AppendField(sb, "Timestamp (UTC)", r.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            AppendField(sb, "Operator", r.Operator);
            AppendField(sb, "Machine", r.Machine);
            AppendField(sb, "Target", r.TargetDescription);
            AppendField(sb, "Media / volume", r.MediaDescription);
            AppendField(sb, "Serial", r.Serial);
            AppendField(sb, "Method class", r.MethodClass);
            AppendField(sb, "Method", r.Method);
            AppendField(sb, "Passes", r.Passes.ToString(CultureInfo.InvariantCulture));
            AppendField(sb, "Pattern", r.Pattern);
            AppendField(sb, "Verification", r.Verification);
            AppendField(sb, "Result", r.Result);
            AppendField(sb, "Executed by this app", r.ExecutedByThisApp ? "Yes" : "No - operator-attested external action");
            AppendField(sb, "Notes", r.Notes);
            AppendField(sb, "Record SHA-256", r.RecordSha256 +
                " (hash of the JSON record without this field)");
            sb.AppendLine();
            sb.AppendLine("Clear = logical overwrite via standard read/write (simple-recovery protection).");
            sb.AppendLine("Purge = laboratory-resistant technique (Secure Erase/Sanitize/crypto-erase/degauss).");
            sb.AppendLine("Destroy = laboratory-resistant and media unusable afterwards.");
            sb.AppendLine("This record documents what was done; it is not a NIST certification.");
            return sb.ToString();
        }

        static void AppendField(StringBuilder sb, string name, string value)
        {
            sb.Append(name).Append(": ").AppendLine(value ?? string.Empty);
        }

        static string RecordHtml(SanitizationRecord r)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.Append("<title>Sanitization Record ").Append(WebUtility.HtmlEncode(r.RecordId)).Append("</title>");
            sb.Append("<style>body{font-family:Segoe UI,Arial,sans-serif;margin:32px;color:#111}" +
                      "table{border-collapse:collapse}td,th{border:1px solid #999;padding:6px 10px;text-align:left;vertical-align:top}" +
                      "th{background:#eee}@media print{body{margin:12px}}</style></head><body>");
            sb.Append("<h1>Sanitization Record (self-issued record, not an independent certificate)</h1>");
            sb.Append("<p>NIST SP 800-88 categories: Clear / Purge / Destroy. " +
                      "This record documents what was done; it is not a NIST certification.</p><table>");
            AppendRow(sb, "Record ID", r.RecordId);
            AppendRow(sb, "Timestamp (UTC)", r.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            AppendRow(sb, "Operator", r.Operator);
            AppendRow(sb, "Machine", r.Machine);
            AppendRow(sb, "Target", r.TargetDescription);
            AppendRow(sb, "Media / volume", r.MediaDescription);
            AppendRow(sb, "Serial", r.Serial);
            AppendRow(sb, "Method class", r.MethodClass);
            AppendRow(sb, "Method", r.Method);
            AppendRow(sb, "Passes", r.Passes.ToString(CultureInfo.InvariantCulture));
            AppendRow(sb, "Pattern", r.Pattern);
            AppendRow(sb, "Verification", r.Verification);
            AppendRow(sb, "Result", r.Result);
            AppendRow(sb, "Executed by this app", r.ExecutedByThisApp ? "Yes" : "No - operator-attested external action");
            AppendRow(sb, "Notes", r.Notes);
            AppendRow(sb, "Record SHA-256", r.RecordSha256 + " (hash of the JSON record without this field)");
            sb.Append("</table></body></html>");
            return sb.ToString();
        }

        static void AppendRow(StringBuilder sb, string name, string value)
        {
            sb.Append("<tr><th>").Append(WebUtility.HtmlEncode(name)).Append("</th><td>")
              .Append(WebUtility.HtmlEncode(value ?? string.Empty)).Append("</td></tr>");
        }

        internal static List<string> ListRecordTextFiles()
        {
            List<string> files = new List<string>();
            try
            {
                if (Directory.Exists(RecordFolder))
                    files.AddRange(Directory.GetFiles(RecordFolder, "sanitization-*.txt"));
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.ListRecords", "Record list failed.", ex.GetType().Name);
            }
            files.Sort((a, b) => string.Compare(b, a, StringComparison.OrdinalIgnoreCase));
            return files;
        }

        static string DescribeVolume(string path)
        {
            try
            {
                string root = Path.GetPathRoot(Normalize(path));
                DriveInfo drive = new DriveInfo(root);
                if (!drive.IsReady) return root + " (drive not ready)";
                return root + " label '" + SafeDriveText(() => drive.VolumeLabel) + "', " +
                       SafeDriveText(() => drive.DriveFormat) + ", " + drive.DriveType + ", total " +
                       FormatBytes(drive.TotalSize);
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.DescribeVolume", "Volume describe failed.", ex.GetType().Name);
                return "Volume description unavailable.";
            }
        }

        static void Report(Action<int, string> progress, long done, long total, string message)
        {
            if (progress == null) return;
            int percent = total <= 0 ? 100 : (int)Math.Min(100, done * 100 / total);
            progress(percent, message);
        }

        internal static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "N/A";
            string[] units = { "B", "KiB", "MiB", "GiB", "TiB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
            return value.ToString(unit == 0 ? "0" : "0.0", CultureInfo.InvariantCulture) + " " + units[unit];
        }
    }
}
