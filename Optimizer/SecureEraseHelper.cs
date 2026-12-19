using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// Secure Erase / Media Sanitization logic (v1.0.3 Batch 4, ROADMAP section 6
    /// item 4, WAITING_LIST section 1.8). UI lives in Controls/SecureErasePanel.cs.
    ///
    /// Standards basis: NIST SP 800-88 Rev. 2, Guidelines for Media
    /// Sanitization (Rev. 1 was withdrawn 2025-09-26 and superseded by
    /// Rev. 2; the Clear/Purge/Destroy categories carry over). It defines:
    ///  - Clear: logical techniques applied through the standard read/write
    ///    interface to all user-addressable locations, protecting against simple
    ///    non-invasive recovery (e.g. overwriting with a fixed value).
    ///  - Purge: physical or logical techniques that render target-data recovery
    ///    infeasible using state-of-the-art laboratory techniques (e.g. ATA/NVMe
    ///    Secure Erase / Sanitize commands, cryptographic erase, degaussing of
    ///    magnetic media).
    ///  - Destroy: renders recovery infeasible with laboratory techniques AND
    ///    makes the media unusable for storage (shred, disintegrate, incinerate).
    /// SP 800-88 requires verification (full or representative sampled
    /// read-back) and documentation of the sanitization. For magnetic media a
    /// single overwrite pass with a fixed pattern such as binary zeros is the
    /// documented Clear technique; extra passes are offered only as an option
    /// and are not claimed to add NIST assurance.
    ///
    /// What this helper EXECUTES (and nothing more):
    ///  (a) File/folder Clear overwrite: overwrite the logical content of the
    ///      selected files (zero or random pattern, 1 or 3 passes), Flush(true)
    ///      to disk, sampled read-back verification, then rename + truncate +
    ///      delete. Alternate data streams found at preview are overwritten
    ///      and verified the same way before the file is deleted. This is
    ///      file-level Clear only. It does NOT sanitize free space,
    ///      file-system metadata/journals, shadow copies / restore points,
    ///      cloud-sync copies, or (on SSD/NVMe/USB flash) over-provisioned /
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
    internal sealed class SecureEraseStreamInfo {
        public string Name { get; set; } = string.Empty; // e.g. "hidden" (no colons)
        public long Length { get; set; }
    }

    internal sealed class SecureErasePreviewFile {
        public string Path { get; set; } = string.Empty;
        public long Length { get; set; }
        public List<SecureEraseStreamInfo> AlternateStreams { get; set; } = new List<SecureEraseStreamInfo>();
        public bool IsSparse { get; set; }
        public bool IsCompressed { get; set; }
        public bool IsEncrypted { get; set; }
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
        public int SparseFiles { get; set; }
        public int CompressedFiles { get; set; }
        public int EncryptedFiles { get; set; }
        public int AlternateStreamFiles { get; set; }
        public int AlternateStreams { get; set; }
        public long AlternateStreamBytes { get; set; }
        public int LongPathFiles { get; set; }
        public List<string> Warnings { get; set; } = new List<string>();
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
        public int AlternateStreamsErased { get; set; }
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
        // Attested Purge/Destroy detail (Phase B/C). DefaultValueHandling
        // .Ignore + [DefaultValue("")] keeps these out of the serialized
        // JSON while empty, so records saved before these fields existed
        // keep the exact canonical form their hash chain was computed
        // over; populated fields are serialized and hash-covered.
        [JsonProperty("witness", DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue("")] public string Witness { get; set; } = string.Empty;
        [JsonProperty("vendor", DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue("")] public string Vendor { get; set; } = string.Empty;
        [JsonProperty("certificateNumber", DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue("")] public string CertificateNumber { get; set; } = string.Empty;
        [JsonProperty("chainOfCustody", DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue("")] public string ChainOfCustody { get; set; } = string.Empty;
        [JsonProperty("datePerformed", DefaultValueHandling = DefaultValueHandling.Ignore)]
        [DefaultValue("")] public string DatePerformed { get; set; } = string.Empty;
        // Hash chain: SHA-256 of the previous record in the store ("" for
        // the first / legacy records), included in this record's own hash,
        // so editing or deleting an earlier record breaks verification.
        [JsonProperty("previousRecordSha256")] public string PreviousRecordSha256 { get; set; } = string.Empty;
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

        /// <summary>Extended-length path for Win32/.NET file APIs when the
        /// path approaches MAX_PATH. Display/record paths stay normal.</summary>
        internal static string LongPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 240) return path;
            if (path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path;
            if (path.StartsWith("\\", StringComparison.Ordinal))
                return @"\\?\UNC\" + path.Substring(2);
            return @"\\?\" + path;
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
            if (trimmed.StartsWith("\\", StringComparison.Ordinal))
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
            try { return (File.GetAttributes(LongPath(path)) & FileAttributes.ReparsePoint) != 0; }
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
                        files = Directory.GetFiles(LongPath(dir));
                        subdirs = Directory.GetDirectories(LongPath(dir));
                        // Strip any extended-length prefix for display/records.
                        for (int i = 0; i < files.Length; i++) files[i] = StripLongPrefix(files[i]);
                        for (int i = 0; i < subdirs.Length; i++) subdirs[i] = StripLongPrefix(subdirs[i]);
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
                    " file(s) are NTFS-encrypted/compressed/sparse (" +
                    preview.EncryptedFiles.ToString(CultureInfo.InvariantCulture) + " EFS, " +
                    preview.CompressedFiles.ToString(CultureInfo.InvariantCulture) + " compressed, " +
                    preview.SparseFiles.ToString(CultureInfo.InvariantCulture) + " sparse): sparse/compressed " +
                    "flags are cleared before overwrite where Windows allows; EFS content is overwritten in " +
                    "encrypted form and never decrypted by this app. Clear claims remain weaker - prefer Purge " +
                    "for sensitive media.");
            if (preview.AlternateStreams > 0)
                preview.Notes.Add(preview.AlternateStreams.ToString(CultureInfo.InvariantCulture) +
                    " alternate data stream(s) on " +
                    preview.AlternateStreamFiles.ToString(CultureInfo.InvariantCulture) + " file(s), " +
                    FormatBytes(preview.AlternateStreamBytes) +
                    ": each stream is overwritten and verified before its file is deleted.");
            if (preview.LongPathFiles > 0)
                preview.Notes.Add(preview.LongPathFiles.ToString(CultureInfo.InvariantCulture) +
                    " file(s) have paths near/over MAX_PATH; extended-length paths are used for file access.");
            if (preview.SkippedReparse > 0)
                preview.Notes.Add(preview.SkippedReparse.ToString(CultureInfo.InvariantCulture) +
                    " link(s)/junction(s) were skipped and NOT followed, so their targets are untouched. " +
                    "Erase stays blocked; remove the links or select the real target explicitly.");
            preview.Warnings.AddRange(BuildWarnings(full));
            if (!preview.IsComplete)
                preview.Notes.Add("Preview is INCOMPLETE (links or inaccessible folders were skipped). " +
                    "Erase stays blocked until the selection contains only regular, readable files.");
            error = null;
            return true;
        }

        static string StripLongPrefix(string path)
        {
            if (path != null && path.StartsWith(@"\\?\UNC\", StringComparison.Ordinal))
                return @"\\" + path.Substring(8);
            if (path != null && path.StartsWith(@"\\?\", StringComparison.Ordinal))
                return path.Substring(4);
            return path;
        }

        static void AddPreviewFile(SecureErasePreview preview, string path)
        {
            try
            {
                FileInfo info = new FileInfo(LongPath(path));
                SecureErasePreviewFile entry = new SecureErasePreviewFile
                {
                    Path = path,
                    Length = info.Length
                };
                FileAttributes attrs = info.Attributes;
                entry.IsSparse = (attrs & FileAttributes.SparseFile) != 0;
                entry.IsCompressed = (attrs & FileAttributes.Compressed) != 0;
                entry.IsEncrypted = (attrs & FileAttributes.Encrypted) != 0;
                if (entry.IsSparse) preview.SparseFiles++;
                if (entry.IsCompressed) preview.CompressedFiles++;
                if (entry.IsEncrypted) preview.EncryptedFiles++;
                if (entry.IsSparse || entry.IsCompressed || entry.IsEncrypted)
                    preview.EncryptedOrCompressed++;
                if (path.Length >= 240) preview.LongPathFiles++;
                List<SecureEraseStreamInfo> streams = ListAlternateStreams(path);
                if (streams.Count > 0)
                {
                    entry.AlternateStreams = streams;
                    preview.AlternateStreamFiles++;
                    foreach (SecureEraseStreamInfo stream in streams)
                    {
                        preview.AlternateStreams++;
                        preview.AlternateStreamBytes += stream.Length;
                        preview.TotalBytes += stream.Length;
                    }
                }
                preview.Files.Add(entry);
                preview.TotalBytes += info.Length;
            }
            catch (Exception ex)
            {
                preview.Inaccessible++;
                preview.Notes.Add("Unreadable file skipped: " + path + " (" + ex.GetType().Name + ")");
            }
        }

        // ------------------------------------------------------------------
        // Alternate data streams (NTFS) via FindFirstStreamW
        // ------------------------------------------------------------------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Win32FindStreamData
        {
            public long StreamSize;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 296)]
            public string StreamName;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstStreamW(string fileName, int infoLevel,
            out Win32FindStreamData findStreamData, int flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool FindNextStreamW(IntPtr findStream, out Win32FindStreamData findStreamData);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool FindClose(IntPtr findFile);

        static readonly IntPtr InvalidHandle = new IntPtr(-1);

        /// <summary>Named NTFS streams other than the default ::$DATA.
        /// Empty on non-NTFS / when enumeration is unavailable.</summary>
        static List<SecureEraseStreamInfo> ListAlternateStreams(string path)
        {
            List<SecureEraseStreamInfo> streams = new List<SecureEraseStreamInfo>();
            IntPtr handle = InvalidHandle;
            try
            {
                Win32FindStreamData data;
                handle = FindFirstStreamW(LongPath(path), 0, out data, 0);
                if (handle == InvalidHandle) return streams;
                do
                {
                    string name = data.StreamName ?? string.Empty;
                    // Format ":streamname:$DATA"; default stream is "::$DATA".
                    if (name.StartsWith(":", StringComparison.Ordinal) &&
                        !name.StartsWith("::$", StringComparison.Ordinal))
                    {
                        int end = name.IndexOf(':', 1);
                        if (end > 1)
                            streams.Add(new SecureEraseStreamInfo
                            {
                                Name = name.Substring(1, end - 1),
                                Length = Math.Max(0, data.StreamSize)
                            });
                    }
                } while (FindNextStreamW(handle, out data));
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.ListAlternateStreams",
                    "Stream enumeration unavailable.", ex.GetType().Name);
            }
            finally
            {
                if (handle != InvalidHandle) FindClose(handle);
            }
            return streams;
        }

        // ------------------------------------------------------------------
        // Pre-erase warnings (best effort, read-only)
        // ------------------------------------------------------------------
        static List<string> BuildWarnings(string targetPath)
        {
            List<string> warnings = new List<string>();
            try
            {
                string full = Normalize(targetPath);
                // Cloud-sync folders: a synced copy may survive locally and
                // in the cloud/recycle bin even after a perfect local Clear.
                string[] syncRoots =
                {
                    Environment.GetEnvironmentVariable("OneDrive"),
                    Environment.GetEnvironmentVariable("OneDriveConsumer"),
                    Environment.GetEnvironmentVariable("OneDriveCommercial")
                };
                bool cloud = false;
                foreach (string root in syncRoots)
                    if (!string.IsNullOrEmpty(root) && IsSameOrUnder(full, root)) cloud = true;
                string[] segments = full.Split(Path.DirectorySeparatorChar);
                foreach (string segment in segments)
                {
                    if (string.Equals(segment, "Dropbox", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(segment, "Google Drive", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(segment, "iCloudDrive", StringComparison.OrdinalIgnoreCase) ||
                        segment.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
                        cloud = true;
                }
                if (cloud)
                    warnings.Add("CLOUD SYNC: the target appears to be inside a synced folder (OneDrive/Dropbox/" +
                        "Google Drive/iCloud). Copies may remain in the cloud, other devices, version history " +
                        "and the cloud recycle bin. Pause sync and delete cloud copies separately if needed.");

                string driveRoot = Path.GetPathRoot(full);
                int shadowCopies = CountShadowCopies(driveRoot);
                if (shadowCopies > 0)
                    warnings.Add("SHADOW COPIES: " + shadowCopies.ToString(CultureInfo.InvariantCulture) +
                        " Volume Shadow Copy snapshot(s) exist on " + driveRoot +
                        ". Earlier versions of these files may be recoverable from System Restore / Previous " +
                        "Versions; this app does not delete shadow copies.");
                else
                    warnings.Add("SHADOW COPIES: System Restore / Previous Versions snapshots (if any) are not " +
                        "erased by file Clear and may retain earlier copies.");

                string media = DetectMediaKind(driveRoot);
                if (media == "SSD")
                    warnings.Add("SSD/NVMe: wear-leveling and over-provisioning mean overwritten logical blocks " +
                        "may not reach the original flash cells. File Clear is best-effort on flash; for " +
                        "sensitive data use Purge guidance (manufacturer/BIOS Secure Erase or crypto-erase).");
                else if (media == "Unknown")
                    warnings.Add("MEDIA: if this volume is on SSD/NVMe/USB flash, wear-leveling/over-provisioning " +
                        "weakens file overwrite. Prefer Purge guidance for sensitive data on flash.");

                warnings.Add("OTHER COPIES: Recycle Bin copies, thumbnail caches, search index, temp files and " +
                    "app backups are not erased by this operation.");
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.BuildWarnings", "Warnings unavailable.", ex.GetType().Name);
            }
            return warnings;
        }

        static int CountShadowCopies(string driveRoot)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT ID FROM Win32_ShadowCopy"))
                {
                    searcher.Options.Timeout = TimeSpan.FromSeconds(5);
                    int count = 0;
                    foreach (ManagementObject item in searcher.Get())
                    {
                        count++;
                        item.Dispose();
                    }
                    return count;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.CountShadowCopies",
                    "Shadow copy query unavailable.", ex.GetType().Name);
                return -1;
            }
        }

        /// <summary>"SSD", "HDD" or "Unknown" for the physical disk behind a
        /// drive letter, via MSFT_PhysicalDisk (best effort).</summary>
        static string DetectMediaKind(string driveRoot)
        {
            try
            {
                if (string.IsNullOrEmpty(driveRoot) || driveRoot.Length < 2) return "Unknown";
                string letter = driveRoot.Substring(0, 1);
                ManagementScope scope = new ManagementScope(
                    @"\\.\root\Microsoft\Windows\Storage");
                scope.Options.Timeout = TimeSpan.FromSeconds(5);
                scope.Connect();
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope,
                    new ObjectQuery("SELECT MediaType FROM MSFT_PhysicalDisk")))
                {
                    searcher.Options.Timeout = TimeSpan.FromSeconds(5);
                    foreach (ManagementObject disk in searcher.Get())
                    {
                        object value = disk["MediaType"];
                        disk.Dispose();
                        if (value == null) continue;
                        int mediaType = Convert.ToInt32(value, CultureInfo.InvariantCulture);
                        if (mediaType == 4) return "SSD"; // 4 = SSD, 3 = HDD
                        if (mediaType == 3) return "HDD";
                    }
                }
                GC.KeepAlive(letter);
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.DetectMediaKind",
                    "Media type query unavailable.", ex.GetType().Name);
            }
            return "Unknown";
        }

        // ------------------------------------------------------------------
        // (a) File/folder Clear overwrite
        // ------------------------------------------------------------------
        internal static SecureEraseResult EraseFiles(SecureErasePreview preview, int passes, bool randomPattern,
            Action<int, string> progress, CancellationToken token)
        {
            return EraseFiles(preview, passes, randomPattern, false, progress, token);
        }

        /// <param name="fullVerification">true = read back and compare every
        /// byte; false = representative sampled blocks (SP 800-88 allows
        /// either). Full verification is slower on large files.</param>
        internal static SecureEraseResult EraseFiles(SecureErasePreview preview, int passes, bool randomPattern,
            bool fullVerification, Action<int, string> progress, CancellationToken token)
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
                if (!File.Exists(LongPath(file.Path)))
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
                    long length = new FileInfo(LongPath(file.Path)).Length;
                    byte[] lastBuffer = null;
                    ClearReadOnly(file.Path);
                    if (file.IsSparse || file.IsCompressed)
                    {
                        string flagNote;
                        if (!TryClearSparseAndCompression(file.Path, out flagNote))
                            result.Messages.Add("Sparse/compressed flag could not be cleared for " +
                                file.Path + " (" + flagNote + "); logical content is still overwritten " +
                                "and verified, but physical-cluster assurance is weaker.");
                    }
                    if (file.IsEncrypted)
                        result.Messages.Add("EFS-encrypted file overwritten in encrypted form (never decrypted): " +
                            file.Path);
                    using (FileStream stream = new FileStream(LongPath(file.Path), FileMode.Open, FileAccess.ReadWrite,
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
                            bool verified = fullVerification
                                ? VerifyFull(stream, length, lastBuffer, token, out sampled)
                                : VerifySample(stream, length, lastBuffer, out sampled);
                            result.VerifiedSampleBytes += sampled;
                            if (token.IsCancellationRequested) cancelled = true;
                            else if (!verified)
                            {
                                result.FilesFailed++;
                                result.Messages.Add("Verification FAILED, file kept for investigation: " + file.Path);
                                continue;
                            }
                            else result.VerifiedFiles++;
                        }
                    }
                    if (!cancelled && file.AlternateStreams.Count > 0)
                    {
                        string adsError;
                        long adsVerified;
                        bool adsOk = OverwriteAlternateStreams(file, passes, randomPattern,
                            fullVerification, token, result, out adsVerified, out adsError);
                        result.VerifiedSampleBytes += adsVerified;
                        if (token.IsCancellationRequested) cancelled = true;
                        else if (!adsOk)
                        {
                            result.FilesFailed++;
                            result.Messages.Add("Alternate data stream erase FAILED, file kept: " +
                                file.Path + " (" + adsError + ")");
                            continue;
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
                    string holders = DescribeLockHolders(file.Path);
                    result.Messages.Add("Locked or I/O error, not erased: " + file.Path + " (" + ex.Message + ")" +
                        (holders.Length > 0
                            ? " Held by: " + holders + ". Close that app and retry; this app never force-closes processes."
                            : string.Empty));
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
                " file(s) " + (fullVerification ? "FULLY" : "sample-") + "verified, " +
                result.VerifiedSampleBytes.ToString("N0", CultureInfo.InvariantCulture) +
                " byte(s) read back and matched the overwrite pattern" +
                (fullVerification ? " (every byte)." : " (sampled blocks incl. start/middle/end).") +
                " Alternate data streams erased: " +
                result.AlternateStreamsErased.ToString(CultureInfo.InvariantCulture) + ".";
            Report(progress, cancelled ? doneWork : totalWork, totalWork, "Finished: " + result.Status);

            SanitizationRecord record = NewRecord();
            record.TargetDescription = (preview.IsFolder ? "Folder: " : "File: ") + preview.TargetPath +
                " (" + preview.Files.Count.ToString(CultureInfo.InvariantCulture) + " file(s), " +
                preview.TotalBytes.ToString("N0", CultureInfo.InvariantCulture) + " byte(s) at preview)";
            record.MediaDescription = DescribeVolume(preview.TargetPath);
            record.Serial = "N/A (file-level Clear; physical disk serial not collected)";
            record.MethodClass = "Clear";
            record.Method = "File/folder overwrite through the standard read/write interface (including " +
                "alternate data streams found at preview), Flush(true), " +
                (fullVerification ? "full" : "sampled") +
                " read-back verification, rename + truncate + delete (NIST SP 800-88 Rev. 2 Clear). " +
                "Does not sanitize free space, metadata/journals, shadow copies/restore points, cloud-sync " +
                "copies, or flash over-provisioned cells. Warnings shown at preview: " +
                string.Join(" ", preview.Warnings.ToArray());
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
                FileAttributes attrs = File.GetAttributes(LongPath(path));
                if ((attrs & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(LongPath(path), attrs & ~FileAttributes.ReadOnly);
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


        /// <summary>Full read-back: compare every byte with the pattern.</summary>
        static bool VerifyFull(FileStream stream, long length, byte[] expectedBuffer,
            CancellationToken token, out long verifiedBytes)
        {
            verifiedBytes = 0;
            if (length == 0 || expectedBuffer == null) return true;
            byte[] read = new byte[BufferSize];
            stream.Position = 0;
            long offset = 0;
            while (offset < length)
            {
                if (token.IsCancellationRequested) return false;
                int want = (int)Math.Min(BufferSize, length - offset);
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
                offset += want;
                verifiedBytes += want;
            }
            return true;
        }

        /// <summary>Overwrite + verify each named NTFS stream, then truncate
        /// it. The stream disappears with the file delete that follows.</summary>
        static bool OverwriteAlternateStreams(SecureErasePreviewFile file, int passes,
            bool randomPattern, bool fullVerification, CancellationToken token,
            SecureEraseResult result, out long verifiedBytes, out string error)
        {
            verifiedBytes = 0;
            error = null;
            foreach (SecureEraseStreamInfo info in file.AlternateStreams)
            {
                if (token.IsCancellationRequested) { error = "cancelled"; return false; }
                string streamPath = LongPath(file.Path) + ":" + info.Name;
                try
                {
                    using (FileStream stream = new FileStream(streamPath, FileMode.Open,
                               FileAccess.ReadWrite, FileShare.None, BufferSize,
                               FileOptions.WriteThrough))
                    {
                        long length = stream.Length;
                        byte[] lastBuffer = null;
                        for (int pass = 1; pass <= passes; pass++)
                        {
                            byte[] buffer = MakeBuffer(randomPattern);
                            lastBuffer = buffer;
                            stream.Position = 0;
                            long remaining = length;
                            while (remaining > 0)
                            {
                                if (token.IsCancellationRequested) { error = "cancelled"; return false; }
                                int chunk = (int)Math.Min(BufferSize, remaining);
                                stream.Write(buffer, 0, chunk);
                                remaining -= chunk;
                                result.BytesOverwritten += chunk;
                            }
                            stream.Flush(true);
                        }
                        long verified;
                        bool ok = fullVerification
                            ? VerifyFull(stream, length, lastBuffer, token, out verified)
                            : VerifySample(stream, length, lastBuffer, out verified);
                        verifiedBytes += verified;
                        if (!ok) { error = "verification failed for stream :" + info.Name; return false; }
                        stream.SetLength(0);
                        stream.Flush(true);
                    }
                    result.AlternateStreamsErased++;
                }
                catch (Exception ex)
                {
                    error = "stream :" + info.Name + " - " + ex.GetType().Name + ": " + ex.Message;
                    return false;
                }
            }
            return true;
        }

        // Sparse/compressed flags: writing zeros into a sparse hole may not
        // allocate/write physical clusters, so clear the flags first.
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateFileW(string fileName, uint desiredAccess,
            uint shareMode, IntPtr securityAttributes, uint creationDisposition,
            uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool DeviceIoControl(IntPtr device, uint ioControlCode,
            ref short inBuffer, int inBufferSize, IntPtr outBuffer,
            int outBufferSize, out int bytesReturned, IntPtr overlapped);

        static bool TryClearSparseAndCompression(string path, out string note)
        {
            note = string.Empty;
            const uint GenericReadWrite = 0xC0000000;
            const uint OpenExisting = 3;
            const uint FsctlSetSparse = 0x000900C4;
            const uint FsctlSetCompression = 0x0009C040;
            IntPtr handle = CreateFileW(LongPath(path), GenericReadWrite, 0,
                IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (handle == InvalidHandle)
            {
                note = "CreateFile failed, Win32 " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture);
                return false;
            }
            try
            {
                short value = 0; // sparse off / COMPRESSION_FORMAT_NONE
                int returned;
                bool sparseOk = DeviceIoControl(handle, FsctlSetSparse, ref value,
                    sizeof(short), IntPtr.Zero, 0, out returned, IntPtr.Zero);
                value = 0;
                bool compressionOk = DeviceIoControl(handle, FsctlSetCompression, ref value,
                    sizeof(short), IntPtr.Zero, 0, out returned, IntPtr.Zero);
                if (!sparseOk || !compressionOk)
                {
                    note = "FSCTL result sparse=" + sparseOk + ", compression=" + compressionOk +
                           ", Win32 " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture);
                    return false;
                }
                return true;
            }
            finally { FindClose(handle); }
        }

        // Locked-file holder identification via Restart Manager (read-only;
        // never ends or restarts the holding process).
        [StructLayout(LayoutKind.Sequential)]
        struct RmUniqueProcess
        {
            public int ProcessId;
            public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct RmProcessInfo
        {
            public RmUniqueProcess Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string AppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string ServiceShortName;
            public int ApplicationType;
            public uint AppStatus;
            public uint TerminalSessionId;
            [MarshalAs(UnmanagedType.Bool)]
            public bool Restartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmStartSession(out uint sessionHandle, int sessionFlags,
            StringBuilder sessionKey);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmRegisterResources(uint sessionHandle, uint fileCount,
            string[] fileNames, uint applicationCount, RmUniqueProcess[] applications,
            uint serviceCount, string[] serviceNames);

        [DllImport("rstrtmgr.dll")]
        static extern int RmGetList(uint sessionHandle, out uint procInfoNeeded,
            ref uint procInfo, [In, Out] RmProcessInfo[] affectedApps,
            ref uint rebootReasons);

        [DllImport("rstrtmgr.dll")]
        static extern int RmEndSession(uint sessionHandle);

        static string DescribeLockHolders(string path)
        {
            uint session;
            StringBuilder key = new StringBuilder(64);
            if (RmStartSession(out session, 0, key) != 0) return string.Empty;
            try
            {
                if (RmRegisterResources(session, 1, new[] { path }, 0, null, 0, null) != 0)
                    return string.Empty;
                uint needed;
                uint count = 0;
                uint reasons = 0;
                const int ErrorMoreData = 234;
                int rc = RmGetList(session, out needed, ref count, null, ref reasons);
                if (rc != ErrorMoreData || needed == 0) return string.Empty;
                RmProcessInfo[] infos = new RmProcessInfo[needed];
                count = needed;
                rc = RmGetList(session, out needed, ref count, infos, ref reasons);
                if (rc != 0 || count == 0) return string.Empty;
                List<string> holders = new List<string>();
                for (int i = 0; i < count; i++)
                {
                    string name = string.IsNullOrWhiteSpace(infos[i].AppName)
                        ? "unknown app" : infos[i].AppName.Trim();
                    holders.Add(name + " (PID " +
                        infos[i].Process.ProcessId.ToString(CultureInfo.InvariantCulture) + ")");
                }
                return string.Join(", ", holders.ToArray());
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.DescribeLockHolders",
                    "Restart Manager query unavailable.", ex.GetType().Name);
                return string.Empty;
            }
            finally { RmEndSession(session); }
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
                File.Move(LongPath(path), LongPath(renamed));
            }
            catch (Exception ex)
            {
                result.Messages.Add("Rename before delete failed (" + ex.GetType().Name +
                    "); deleting the overwritten file under its original name: " + path);
                File.Delete(LongPath(path));
                return;
            }
            try
            {
                using (FileStream stream = new FileStream(LongPath(renamed), FileMode.Open, FileAccess.Write,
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
            File.Delete(LongPath(renamed));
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
                "Flush(true), then deletion of the filler files (NIST SP 800-88 Rev. 2 Clear level). " +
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
                     "Media leaving your control forever with no reuse is the Destroy case in NIST SP 800-88 Rev. 2.";
                vn = "Khuyến nghị: DESTROY (chỉ hướng dẫn), hoặc PURGE trước nếu quy định yêu cầu. " +
                     "Media rời khỏi kiểm soát vĩnh viễn và không tái sử dụng là trường hợp Destroy theo NIST SP 800-88 Rev. 2.";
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

        // Extended decision tree (Phase C): media 0 HDD, 1 SSD, 2 NVMe,
        // 3 USB, 4 SD card, 5 optical, 6 tape. Pure guidance.
        internal static string RecommendDecision(int media, bool reuse, bool sensitive,
            bool working, bool legalHold)
        {
            bool vn = OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            string en;
            string vnText;
            if (legalHold)
            {
                en = "Recommendation: STOP - legal hold. Erase nothing, do not power-cycle or " +
                     "reformat the media, preserve chain of custody, and escalate to whoever owns " +
                     "the hold/investigation. Sanitization resumes only after written release.";
                vnText = "Khuyến nghị: DỪNG - đang bị giữ pháp lý. Không xóa gì, không format, giữ " +
                     "chuỗi bàn giao và báo cấp phụ trách vụ giữ/điều tra. Chỉ sanitize lại sau khi có văn bản gỡ giữ.";
            }
            else if (media == 5)
            {
                en = "Recommendation: DESTROY (guidance only) - optical media (CD/DVD/Blu-ray) " +
                     "cannot be Cleared or Purged reliably. Shred/disintegrate with a device rated " +
                     "for optical media; breaking by hand is not sufficient for sensitive data.";
                vnText = "Khuyến nghị: DESTROY (chỉ hướng dẫn) - đĩa quang (CD/DVD/Blu-ray) không " +
                     "Clear/Purge tin cậy được. Hủy cắt/nghiền bằng máy đúng loại đĩa quang; bẻ tay không đủ cho dữ liệu nhạy cảm.";
            }
            else if (media == 6)
            {
                en = "Recommendation: " + (reuse
                    ? "PURGE by degaussing with a degausser rated for the tape coercivity (degaussed tape is usually unusable afterwards), or overwrite per your backup policy if the tape stays in your control."
                    : "DESTROY by incineration/shredding via a certified vendor, or degauss first if policy requires it.") +
                     " Record cartridge barcode/serial either way.";
                vnText = "Khuyến nghị: " + (reuse
                    ? "PURGE bằng khử từ với máy đúng lực kháng từ của băng (băng đã khử từ thường không dùng lại được), hoặc ghi đè theo chính sách sao lưu nếu băng vẫn trong kiểm soát của bạn."
                    : "DESTROY bằng đốt/hủy cắt qua nhà cung cấp chứng nhận, hoặc khử từ trước nếu quy định yêu cầu.") +
                     " Ghi mã vạch/serial của hộp băng trong mọi trường hợp.";
            }
            else if (!working)
            {
                en = "Recommendation: DESTROY (guidance only). A drive that does not spin up / is not " +
                     "detected cannot be Cleared or Purged reliably. For SSD/NVMe/USB/SD the flash chips " +
                     "themselves must be destroyed (shred/disintegrate to your policy particle size), " +
                     "not just the case. Keep the serial + destruction certificate.";
                vnText = "Khuyến nghị: DESTROY (chỉ hướng dẫn). Ổ không quay/không nhận diện được thì không " +
                     "Clear/Purge tin cậy được. Với SSD/NVMe/USB/SD phải hủy chính chip flash (hủy cắt/nghiền " +
                     "đúng kích thước hạt theo quy định), không chỉ vỏ. Giữ serial + chứng nhận hủy.";
            }
            else if (!reuse)
            {
                en = "Recommendation: DESTROY (guidance only), or PURGE first if policy requires it. " +
                     "Media leaving your control forever with no reuse is the Destroy case in NIST SP 800-88 Rev. 2. " +
                     (sensitive
                        ? "Sensitive data: use a certified vendor or rated shredder/disintegrator, witness the process, and keep the certificate listing serials."
                        : "Low sensitivity: still record serial, method, operator and date in an attested record.");
                vnText = "Khuyến nghị: DESTROY (chỉ hướng dẫn), hoặc PURGE trước nếu quy định yêu cầu. " +
                     "Media rời khỏi kiểm soát vĩnh viễn và không tái sử dụng là trường hợp Destroy theo NIST SP 800-88 Rev. 2. " +
                     (sensitive
                        ? "Dữ liệu nhạy cảm: dùng nhà cung cấp chứng nhận hoặc máy hủy đúng chuẩn, có người chứng kiến, giữ chứng nhận kèm serial."
                        : "Ít nhạy cảm: vẫn ghi serial, phương pháp, người thực hiện và ngày vào biên bản attested.");
            }
            else if (media == 3 || media == 4)
            {
                en = "Recommendation: " + (sensitive
                    ? "DESTROY is often the honest option for sensitive USB/SD media - most sticks/cards have no reliable sanitize command and wear-leveling hides cells from overwrite. If it must be reused, full-overwrite Clear and accept the residual risk in writing."
                    : "CLEAR by full overwrite is reasonable for low-sensitivity USB/SD media staying in your control; Purge support on sticks/cards is unreliable. Escalate to Destroy if sensitivity rises.");
                vnText = "Khuyến nghị: " + (sensitive
                    ? "DESTROY thường là lựa chọn trung thực cho USB/SD nhạy cảm - đa số USB/thẻ không có lệnh sanitize tin cậy và wear-leveling giấu ô khỏi ghi đè. Nếu bắt buộc tái sử dụng, Clear ghi đè toàn bộ và chấp nhận rủi ro còn lại bằng văn bản."
                    : "CLEAR ghi đè toàn bộ là hợp lý cho USB/SD ít nhạy cảm còn trong kiểm soát của bạn; Purge trên USB/thẻ không tin cậy. Nâng lên Destroy nếu độ nhạy cảm tăng.");
            }
            else if (media == 1 || media == 2)
            {
                en = "Recommendation: PURGE (guidance only) via the manufacturer tool / BIOS-UEFI Secure " +
                     "Erase / NVMe Sanitize, or guided BitLocker crypto-erase (tab 4) if the volume was " +
                     "encrypted before sensitive data was written. File overwrite (Clear) on flash is " +
                     "weakened by wear-leveling and over-provisioning and adds wear; use Clear only for " +
                     "low-sensitivity file cleanup.";
                vnText = "Khuyến nghị: PURGE (chỉ hướng dẫn) bằng công cụ hãng / BIOS-UEFI Secure Erase / " +
                     "NVMe Sanitize, hoặc crypto-erase BitLocker có hướng dẫn (tab 4) nếu volume đã mã hóa " +
                     "trước khi ghi dữ liệu nhạy cảm. Ghi đè file (Clear) trên flash bị yếu đi do wear-leveling/" +
                     "over-provisioning và gây mòn; chỉ dùng Clear cho file ít nhạy cảm.";
            }
            else if (sensitive)
            {
                en = "Recommendation: PURGE (guidance only) for a sensitive HDD that will be reused/" +
                     "transferred (ATA Secure Erase via manufacturer/BIOS tool, or guided BitLocker " +
                     "crypto-erase on tab 4 if its precondition is met), then verify + document. " +
                     "Clear overwrite protects against simple recovery only.";
                vnText = "Khuyến nghị: PURGE (chỉ hướng dẫn) cho HDD nhạy cảm sẽ tái sử dụng/chuyển giao " +
                     "(ATA Secure Erase qua công cụ hãng/BIOS, hoặc crypto-erase BitLocker có hướng dẫn ở tab 4 " +
                     "nếu đủ điều kiện), rồi kiểm chứng + lập hồ sơ. Clear chỉ chống khôi phục đơn giản.";
            }
            else
            {
                en = "Recommendation: CLEAR is reasonable for a working HDD staying in your control with " +
                     "low-sensitivity data: single-pass overwrite (this panel, file/folder or free-space), " +
                     "sampled verification, and a sanitization record. Escalate to Purge if the drive leaves your control.";
                vnText = "Khuyến nghị: CLEAR hợp lý cho HDD còn tốt, ở trong kiểm soát của bạn, dữ liệu ít nhạy cảm: " +
                     "ghi đè một lượt (panel này), kiểm chứng lấy mẫu và lập biên bản. Nâng lên Purge nếu ổ rời khỏi kiểm soát.";
            }
            return vn ? vnText : en;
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
            return CreateAttestedRecord(methodClass, mediaDescription, serial, method,
                verification, notes, string.Empty, string.Empty, string.Empty,
                string.Empty, string.Empty, string.Empty);
        }

        // Attested Purge/Destroy record with Phase C detail. Destroy
        // requires a serial (a certificate without one identifies
        // nothing); witness/vendor/certificate/chain-of-custody are
        // recorded when provided. Never executed by this app.
        internal static SecureEraseResult CreateAttestedRecord(string methodClass, string mediaDescription,
            string serial, string method, string verification, string notes,
            string operatorName, string witness, string vendor,
            string certificateNumber, string chainOfCustody, string datePerformed)
        {
            SecureEraseResult result = new SecureEraseResult();
            if (string.Equals(methodClass, "Destroy", StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrWhiteSpace(serial))
            {
                result.Status = "Failed";
                result.VerificationText = "Not run.";
                result.Messages.Add("Destroy record refused: a serial number is required for Destroy attestation.");
                return result;
            }
            SanitizationRecord record = NewRecord();
            if (!string.IsNullOrWhiteSpace(operatorName))
                record.Operator = operatorName.Trim();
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
            record.Witness = (witness ?? string.Empty).Trim();
            record.Vendor = (vendor ?? string.Empty).Trim();
            record.CertificateNumber = (certificateNumber ?? string.Empty).Trim();
            record.ChainOfCustody = (chainOfCustody ?? string.Empty).Trim();
            record.DatePerformed = (datePerformed ?? string.Empty).Trim();
            result.Status = "Completed";
            result.VerificationText = record.Verification;
            FinishWithRecord(result, record, "SecureEraseAttested");
            return result;
        }

        // Guided BitLocker crypto-erase record. The operator executed
        // the steps outside this app (manage-bde / Disk Management), so
        // executedByThisApp stays false and the result is attested -
        // including an honest Failed record when the operator reports
        // the steps failed or verification still found readable data.
        internal static SecureEraseResult CreateGuidedPurgeRecord(
            string mediaDescription, string serial, string methodDetail,
            string verification, bool completed, string notes)
        {
            SecureEraseResult result = new SecureEraseResult();
            SanitizationRecord record = NewRecord();
            record.TargetDescription = "Secondary drive (guided BitLocker crypto-erase): " +
                (mediaDescription ?? string.Empty);
            record.MediaDescription = mediaDescription ?? string.Empty;
            record.Serial = (serial ?? string.Empty).Trim();
            record.MethodClass = "Purge";
            record.Method = methodDetail ?? string.Empty;
            record.Passes = 0;
            record.Pattern = "N/A (cryptographic erase; keys destroyed by operator outside this app)";
            record.Verification = string.IsNullOrWhiteSpace(verification)
                ? "Not recorded by operator." : verification.Trim();
            record.Result = completed
                ? "Operator-attested guided Purge completed - NOT executed or verified by this app."
                : "FAILED / not completed (operator-reported) - treat this drive as NOT sanitized.";
            record.ExecutedByThisApp = false;
            record.Notes = notes ?? string.Empty;
            result.Status = completed ? "Completed" : "Failed";
            result.VerificationText = record.Verification;
            if (!completed)
                result.Messages.Add("Guided Purge recorded as FAILED. Treat the drive as NOT sanitized; use the manufacturer tool or Destroy.");
            FinishWithRecord(result, record, "SecureEraseGuidedPurge");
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
            // Hash chain: link to the newest existing record before hashing,
            // so this record's hash covers the previous record's hash.
            record.PreviousRecordSha256 = LatestRecordHash();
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


        static string LatestRecordHash()
        {
            try
            {
                if (!Directory.Exists(RecordFolder)) return string.Empty;
                string[] files = Directory.GetFiles(RecordFolder, "sanitization-*.json");
                if (files.Length == 0) return string.Empty;
                Array.Sort(files, (a, b) => string.Compare(b, a, StringComparison.OrdinalIgnoreCase));
                SanitizationRecord latest = JsonConvert.DeserializeObject<SanitizationRecord>(
                    File.ReadAllText(files[0], Encoding.UTF8));
                return latest != null && latest.RecordSha256 != null
                    ? latest.RecordSha256 : string.Empty;
            }
            catch (Exception ex)
            {
                Logger.LogError("SecureEraseHelper.LatestRecordHash",
                    "Previous record unreadable; chain starts unlinked.", ex.GetType().Name);
                return string.Empty;
            }
        }

        /// <summary>Recompute every record hash and check the chain links.
        /// Returns a human-readable report; never modifies records.</summary>
        internal static string VerifyRecordChain()
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                if (!Directory.Exists(RecordFolder))
                    return "No sanitization records yet.";
                string[] files = Directory.GetFiles(RecordFolder, "sanitization-*.json");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase); // oldest first (timestamped names)
                if (files.Length == 0) return "No sanitization records yet.";
                string expectedPrevious = null; // null = first record, any link accepted as chain start
                int ok = 0;
                int broken = 0;
                foreach (string file in files)
                {
                    string name = Path.GetFileName(file);
                    SanitizationRecord record;
                    try
                    {
                        record = JsonConvert.DeserializeObject<SanitizationRecord>(
                            File.ReadAllText(file, Encoding.UTF8));
                    }
                    catch (Exception ex)
                    {
                        broken++;
                        sb.AppendLine("BROKEN (unreadable JSON): " + name + " (" + ex.GetType().Name + ")");
                        expectedPrevious = null;
                        continue;
                    }
                    if (record == null)
                    {
                        broken++;
                        sb.AppendLine("BROKEN (empty record): " + name);
                        expectedPrevious = null;
                        continue;
                    }
                    string storedHash = record.RecordSha256 ?? string.Empty;
                    string storedPrevious = record.PreviousRecordSha256 ?? string.Empty;
                    record.RecordSha256 = string.Empty;
                    string recomputed = Sha256Hex(new UTF8Encoding(false).GetBytes(
                        JsonConvert.SerializeObject(record, Formatting.None)));
                    bool hashOk = string.Equals(recomputed, storedHash,
                        StringComparison.OrdinalIgnoreCase);
                    bool linkOk = expectedPrevious == null ||
                        string.Equals(storedPrevious, expectedPrevious,
                            StringComparison.OrdinalIgnoreCase);
                    if (hashOk && linkOk)
                    {
                        ok++;
                        sb.AppendLine("OK: " + name + " (" + record.MethodClass + ", " +
                            record.Result + ")");
                    }
                    else
                    {
                        broken++;
                        sb.AppendLine("BROKEN: " + name +
                            (hashOk ? string.Empty : " [record content was modified after saving]") +
                            (linkOk ? string.Empty : " [chain link mismatch - an earlier record may be missing/edited]"));
                    }
                    expectedPrevious = storedHash;
                }
                sb.Insert(0, "Record chain verification: " + ok.ToString(CultureInfo.InvariantCulture) +
                    " OK, " + broken.ToString(CultureInfo.InvariantCulture) + " broken, " +
                    files.Length.ToString(CultureInfo.InvariantCulture) + " record(s) total." +
                    Environment.NewLine +
                    "Each record hash covers its content and the previous record hash; " +
                    "editing or deleting an earlier record breaks later links." + Environment.NewLine);
                return sb.ToString();
            }
            catch (Exception ex)
            {
                return "Record chain verification failed: " + ex.GetType().Name + ": " + ex.Message;
            }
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
            sb.AppendLine("SANITIZATION RECORD / CERTIFICATE (NIST SP 800-88 Rev. 2 categories)");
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
            if (!string.IsNullOrEmpty(r.Witness)) AppendField(sb, "Witness", r.Witness);
            if (!string.IsNullOrEmpty(r.Vendor)) AppendField(sb, "Vendor", r.Vendor);
            if (!string.IsNullOrEmpty(r.CertificateNumber)) AppendField(sb, "Certificate number", r.CertificateNumber);
            if (!string.IsNullOrEmpty(r.ChainOfCustody)) AppendField(sb, "Chain of custody", r.ChainOfCustody);
            if (!string.IsNullOrEmpty(r.DatePerformed)) AppendField(sb, "Date performed", r.DatePerformed);
            AppendField(sb, "Previous record SHA-256",
                string.IsNullOrEmpty(r.PreviousRecordSha256) ? "(none - chain start)" : r.PreviousRecordSha256);
            AppendField(sb, "Record SHA-256", r.RecordSha256 +
                " (hash of the JSON record without this field; covers the previous-record hash)");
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
                      "table{border-collapse:collapse;width:100%}td,th{border:1px solid #999;padding:6px 10px;text-align:left;vertical-align:top;word-break:break-word}" +
                      "th{background:#eee;width:220px}@page{margin:14mm}@media print{body{margin:0}h1{font-size:18px}}</style></head><body>");
            sb.Append("<h1>Sanitization Record (self-issued record, not an independent certificate)</h1>");
            sb.Append("<p>NIST SP 800-88 Rev. 2 categories: Clear / Purge / Destroy. " +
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
            if (!string.IsNullOrEmpty(r.Witness)) AppendRow(sb, "Witness", r.Witness);
            if (!string.IsNullOrEmpty(r.Vendor)) AppendRow(sb, "Vendor", r.Vendor);
            if (!string.IsNullOrEmpty(r.CertificateNumber)) AppendRow(sb, "Certificate number", r.CertificateNumber);
            if (!string.IsNullOrEmpty(r.ChainOfCustody)) AppendRow(sb, "Chain of custody", r.ChainOfCustody);
            if (!string.IsNullOrEmpty(r.DatePerformed)) AppendRow(sb, "Date performed", r.DatePerformed);
            AppendRow(sb, "Previous record SHA-256",
                string.IsNullOrEmpty(r.PreviousRecordSha256) ? "(none - chain start)" : r.PreviousRecordSha256);
            AppendRow(sb, "Record SHA-256", r.RecordSha256 +
                " (hash of the JSON record without this field; covers the previous-record hash)");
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
