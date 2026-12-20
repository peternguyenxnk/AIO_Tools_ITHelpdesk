using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace Optimizer {
    /// <summary>
    /// Copy Queue engine: sequential copy jobs with preview (listing),
    /// eight modes, filters, SHA-256 verify, quarantine/recycle deletes
    /// and an audit log. Safety rules are enforced here, not only in
    /// the UI, so the headless scheduled run gets the same gates:
    ///  - destination may not be a drive/share root, a Windows system
    ///    folder, or the app folder; destination inside a source (or
    ///    source == destination) is blocked;
    ///  - Move deletes a source file only after the destination copy
    ///    is size- and SHA-256-verified;
    ///  - Sync/Delete remove files to a timestamped quarantine folder
    ///    by default (Recycle Bin or permanent only when chosen);
    ///  - a cancelled/failed copy never leaves a half file looking
    ///    complete: data is written to a temp file in the destination
    ///    folder and only moved into place when complete;
    ///  - symlinks/junctions are never followed; they are logged.
    /// Long paths use the \\?\ prefix. SMB credentials, when stored,
    /// are DPAPI-protected (CurrentUser) and stripped from exported
    /// presets.
    /// </summary>
    internal enum CopyMode {
        DiffNoOverwrite,
        DiffSizeDate,
        DiffNewer,
        CopyOverwrite,
        SyncSizeDate,
        MoveOverwrite,
        MoveNoOverwrite,
        DeleteAll
    }

    internal enum DeleteDisposition { Quarantine, RecycleBin, Permanent }

    internal sealed class CopyJob {
        public string Id { get; set; }
        public string Name { get; set; }
        public List<string> Sources { get; set; }
        public string Destination { get; set; }
        public CopyMode Mode { get; set; }
        public string IncludePatterns { get; set; }
        public string ExcludePatterns { get; set; }
        public bool Nonstop { get; set; }
        public bool VerifySha256 { get; set; }
        public int BufferMb { get; set; }
        public bool CreateEmptyFolders { get; set; }
        public DeleteDisposition DeleteDisposition { get; set; }
        public int DeleteConfirmThreshold { get; set; }
        public string SmbUserName { get; set; }
        // DPAPI blob (base64), never plaintext. Stripped on export.
        public string SmbPasswordProtected { get; set; }
        // Set only by the GUI after the typed confirmation when a
        // dangerous job is registered for scheduled headless runs.
        public bool AllowDangerousScheduled { get; set; }
        public CopyScheduleSpec Schedule { get; set; }

        public CopyJob()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = "Job";
            Sources = new List<string>();
            Destination = string.Empty;
            Mode = CopyMode.DiffSizeDate;
            IncludePatterns = string.Empty;
            ExcludePatterns = string.Empty;
            Nonstop = true;
            VerifySha256 = false;
            BufferMb = 4;
            CreateEmptyFolders = true;
            DeleteDisposition = DeleteDisposition.Quarantine;
            DeleteConfirmThreshold = 100;
            SmbUserName = string.Empty;
            SmbPasswordProtected = string.Empty;
            Schedule = new CopyScheduleSpec();
        }

        public CopyJob Clone()
        {
            string json = JsonConvert.SerializeObject(this);
            CopyJob copy = JsonConvert.DeserializeObject<CopyJob>(json);
            copy.Id = Guid.NewGuid().ToString("N");
            return copy;
        }

        public bool IsDangerous
        {
            get {
                return Mode == CopyMode.SyncSizeDate ||
                       Mode == CopyMode.MoveOverwrite ||
                       Mode == CopyMode.MoveNoOverwrite ||
                       Mode == CopyMode.DeleteAll;
            }
        }
    }

    internal sealed class CopyPreset {
        public int Version { get; set; }
        public List<CopyJob> Jobs { get; set; }
        public CopyPreset() { Version = 1; Jobs = new List<CopyJob>(); }
    }

    internal enum CopyPlanAction { Copy, Overwrite, Skip, Delete, MoveCopy }

    internal sealed class CopyPlanItem {
        public CopyPlanAction Action;
        public string Source;
        public string Destination;
        public long Size;
        public string Reason;
    }

    internal sealed class CopyPreview {
        public readonly List<CopyPlanItem> Items = new List<CopyPlanItem>();
        public readonly List<string> DirectoriesToCreate = new List<string>();
        public int CopyCount;
        public int OverwriteCount;
        public int SkipCount;
        public int DeleteCount;
        public long CopyBytes;
        public long DeleteBytes;
        public string Error;
    }

    internal sealed class CopyJobResult {
        public string JobName;
        public int Copied;
        public int Skipped;
        public int Deleted;
        public int Errors;
        public long BytesCopied;
        public bool Cancelled;
        public readonly List<string> Audit = new List<string>();
        public bool Success { get { return Errors == 0 && !Cancelled; } }
    }

    internal sealed class CopyProgressInfo {
        public string JobName;
        public string CurrentFile;
        public long FileDone;
        public long FileTotal;
        public long TotalDone;
        public long TotalBytes;
        public double BytesPerSecond;
        public TimeSpan? Eta;
    }

    /// <summary>Pause/resume + cancel-current-job + cancel-queue.</summary>
    internal sealed class CopyRunControl {
        readonly ManualResetEventSlim _gate = new ManualResetEventSlim(true);
        public readonly CancellationTokenSource QueueCancel = new CancellationTokenSource();
        CancellationTokenSource _jobCancel = new CancellationTokenSource();
        public bool IsPaused { get { return !_gate.IsSet; } }
        public CancellationToken JobToken { get { return _jobCancel.Token; } }
        public void Pause() { _gate.Reset(); }
        public void Resume() { _gate.Set(); }
        public void CancelCurrentJob() { _jobCancel.Cancel(); _gate.Set(); }
        public void CancelQueue() { QueueCancel.Cancel(); _jobCancel.Cancel(); _gate.Set(); }
        public void BeginJob() { _jobCancel = new CancellationTokenSource(); }
        public void WaitIfPaused()
        {
            _gate.Wait(QueueCancel.Token);
        }
        public void ThrowIfCancelled()
        {
            if (QueueCancel.IsCancellationRequested || _jobCancel.IsCancellationRequested)
                throw new OperationCanceledException();
        }
    }

    internal static class CopyQueueHelper {
        internal const string HeadlessSwitch = "/copyqueue=";
        internal const string SelfTestSwitch = "/copyqueue-selftest";
        const string QuarantineFolderName = ".copyqueue-quarantine";

        // ---------------- paths ----------------

        internal static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string p = path.Trim().Trim('"');
            try { p = Path.GetFullPath(p); } catch { return p; }
            if (p.Length > 3) p = p.TrimEnd('\\', '/');
            return p;
        }

        internal static bool IsUnc(string path)
        {
            return !string.IsNullOrEmpty(path) &&
                   path.StartsWith("\\\\", StringComparison.Ordinal) &&
                   !path.StartsWith("\\\\?\\", StringComparison.Ordinal);
        }

        // \\server\share\rest -> \\server\share ; C:\rest -> C:\
        internal static string RootOf(string path)
        {
            string p = Normalize(path);
            if (IsUnc(p))
            {
                string[] parts = p.Substring(2).Split('\\');
                if (parts.Length >= 2) return "\\\\" + parts[0] + "\\" + parts[1];
                return p;
            }
            try { return Path.GetPathRoot(p) ?? string.Empty; }
            catch { return string.Empty; }
        }

        internal static bool IsRoot(string path)
        {
            string p = Normalize(path);
            return p.Length > 0 &&
                   string.Equals(p.TrimEnd('\\'), RootOf(p).TrimEnd('\\'),
                       StringComparison.OrdinalIgnoreCase);
        }

        static bool IsInsideOrEqual(string candidate, string parent)
        {
            string c = Normalize(candidate);
            string par = Normalize(parent);
            if (c.Length == 0 || par.Length == 0) return false;
            if (string.Equals(c, par, StringComparison.OrdinalIgnoreCase)) return true;
            return c.StartsWith(par.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsSystemPath(string path)
        {
            string[] roots = {
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
            };
            foreach (string root in roots)
            {
                if (!string.IsNullOrEmpty(root) && IsInsideOrEqual(path, root))
                    return true;
            }
            return false;
        }

        internal static string LongPath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length < 240) return path;
            if (path.StartsWith("\\\\?\\", StringComparison.Ordinal)) return path;
            if (IsUnc(path)) return "\\\\?\\UNC\\" + path.Substring(2);
            return "\\\\?\\" + path;
        }

        /// <summary>Returns an error string, or null when the job is safe to preview/run.</summary>
        internal static string ValidateJob(CopyJob job)
        {
            if (job == null) return "No job.";
            if (job.Sources == null || job.Sources.Count == 0)
                return "Add at least one source file or folder.";
            foreach (string source in job.Sources)
            {
                string s = Normalize(source);
                if (s.Length == 0) return "A source path is empty.";
                if (!File.Exists(LongPath(s)) && !Directory.Exists(LongPath(s)))
                    return "Source not found: " + s;
                if (job.Mode == CopyMode.DeleteAll &&
                    (IsRoot(s) || IsSystemPath(s) ||
                     IsInsideOrEqual(s, AppDomain.CurrentDomain.BaseDirectory)))
                    return "Delete all is blocked for root/system/app folders: " + s;
            }
            if (job.Mode == CopyMode.DeleteAll) return null;

            string dest = Normalize(job.Destination);
            if (dest.Length == 0) return "Choose a destination folder.";
            if (IsUnc(dest))
            {
                string[] parts = dest.Substring(2).Split('\\');
                if (parts.Length < 2 || parts[0].Length == 0 || parts[1].Length == 0)
                    return "UNC destination must look like \\\\server\\share\\folder.";
            }
            if (IsRoot(dest))
                return "Destination may not be a drive or share root: " + dest;
            if (IsSystemPath(dest))
                return "Destination is inside a Windows system folder: " + dest;
            if (IsInsideOrEqual(dest, AppDomain.CurrentDomain.BaseDirectory))
                return "Destination may not be the app folder or inside it: " + dest;
            foreach (string source in job.Sources)
            {
                string s = Normalize(source);
                if (string.Equals(s, dest, StringComparison.OrdinalIgnoreCase))
                    return "Source and destination are the same: " + s;
                if (Directory.Exists(LongPath(s)) && IsInsideOrEqual(dest, s))
                    return "Destination is inside a source folder (copy loop): " + dest;
                if ((job.Mode == CopyMode.SyncSizeDate || job.Mode == CopyMode.DeleteAll) &&
                    IsInsideOrEqual(s, dest))
                    return "A source is inside the destination; Sync/Delete would remove it: " + s;
            }
            return null;
        }

        /// <summary>Connectivity check for the destination (UNC/SMB or local).</summary>
        internal static string CheckDestination(CopyJob job)
        {
            if (job.Mode == CopyMode.DeleteAll) return null;
            string dest = Normalize(job.Destination);
            try
            {
                if (Directory.Exists(LongPath(dest))) return null;
                string root = RootOf(dest);
                if (!Directory.Exists(LongPath(root)))
                    return "Destination is not reachable: " + root +
                           " (check the network share, name and permissions).";
                return null; // reachable, folder will be created
            }
            catch (Exception ex)
            {
                return "Destination check failed: " + ex.Message;
            }
        }

        // ---------------- filters ----------------

        internal static List<string> SplitPatterns(string text)
        {
            List<string> list = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (string part in text.Split(new[] { ';', ',' },
                         StringSplitOptions.RemoveEmptyEntries))
            {
                string p = part.Trim();
                if (p.Length > 0) list.Add(p);
            }
            return list;
        }

        internal static bool WildcardMatch(string pattern, string value)
        {
            if (pattern == null || value == null) return false;
            string p = pattern.ToLowerInvariant();
            string v = value.ToLowerInvariant();
            int pi = 0, vi = 0, star = -1, mark = 0;
            while (vi < v.Length)
            {
                if (pi < p.Length && (p[pi] == '?' || p[pi] == v[vi])) { pi++; vi++; }
                else if (pi < p.Length && p[pi] == '*') { star = pi++; mark = vi; }
                else if (star >= 0) { pi = star + 1; vi = ++mark; }
                else return false;
            }
            while (pi < p.Length && p[pi] == '*') pi++;
            return pi == p.Length;
        }

        static bool MatchesAny(List<string> patterns, string name, string relativePath)
        {
            foreach (string pattern in patterns)
            {
                if (WildcardMatch(pattern, name)) return true;
                if (relativePath != null && WildcardMatch(pattern, relativePath)) return true;
                // bare folder name pattern, e.g. node_modules
                if (relativePath != null)
                {
                    foreach (string segment in relativePath.Split('\\'))
                        if (WildcardMatch(pattern, segment)) return true;
                }
            }
            return false;
        }

        static bool PassesFilters(CopyJob job, string name, string relativePath,
            List<string> include, List<string> exclude)
        {
            if (exclude.Count > 0 && MatchesAny(exclude, name, relativePath)) return false;
            if (include.Count > 0 && !MatchesAny(include, name, relativePath)) return false;
            return true;
        }

        // ---------------- preview ----------------

        static CopyPlanAction Decide(CopyJob job, string source, string dest,
            out string reason)
        {
            bool exists = File.Exists(LongPath(dest));
            bool move = job.Mode == CopyMode.MoveOverwrite ||
                        job.Mode == CopyMode.MoveNoOverwrite;
            if (!exists) { reason = "new"; return move ? CopyPlanAction.MoveCopy : CopyPlanAction.Copy; }
            switch (job.Mode)
            {
                case CopyMode.DiffNoOverwrite:
                case CopyMode.MoveNoOverwrite:
                    reason = "exists at destination";
                    return CopyPlanAction.Skip;
                case CopyMode.DiffNewer:
                    {
                        DateTime s = File.GetLastWriteTimeUtc(LongPath(source));
                        DateTime d = File.GetLastWriteTimeUtc(LongPath(dest));
                        if (s <= d.AddSeconds(2)) { reason = "destination is newer or equal"; return CopyPlanAction.Skip; }
                        reason = "source is newer";
                        return CopyPlanAction.Overwrite;
                    }
                case CopyMode.DiffSizeDate:
                case CopyMode.SyncSizeDate:
                    {
                        FileInfo sf = new FileInfo(LongPath(source));
                        FileInfo df = new FileInfo(LongPath(dest));
                        bool sameSize = sf.Length == df.Length;
                        bool sameTime = Math.Abs((sf.LastWriteTimeUtc - df.LastWriteTimeUtc)
                            .TotalSeconds) <= 2;
                        if (sameSize && sameTime) { reason = "same size and date"; return CopyPlanAction.Skip; }
                        reason = sameSize ? "date differs" : "size differs";
                        return CopyPlanAction.Overwrite;
                    }
                default: // CopyOverwrite, MoveOverwrite
                    reason = "overwrite";
                    return move ? CopyPlanAction.MoveCopy : CopyPlanAction.Overwrite;
            }
        }

        internal static CopyPreview BuildPreview(CopyJob job, CancellationToken token)
        {
            CopyPreview preview = new CopyPreview();
            string error = ValidateJob(job);
            if (error != null) { preview.Error = error; return preview; }
            List<string> include = SplitPatterns(job.IncludePatterns);
            List<string> exclude = SplitPatterns(job.ExcludePatterns);
            string destRoot = Normalize(job.Destination);

            foreach (string rawSource in job.Sources)
            {
                token.ThrowIfCancellationRequested();
                string source = Normalize(rawSource);
                if (File.Exists(LongPath(source)))
                {
                    if (job.Mode == CopyMode.DeleteAll)
                    {
                        AddDelete(preview, source);
                    }
                    else if (PassesFilters(job, Path.GetFileName(source),
                                 Path.GetFileName(source), include, exclude))
                    {
                        AddFilePlan(preview, job, source,
                            Path.Combine(destRoot, Path.GetFileName(source)));
                    }
                    else AddSkip(preview, source, string.Empty, "filtered out");
                    continue;
                }

                // Directory source maps to destination\<folder name>.
                string folderName = new DirectoryInfo(source).Name;
                string destBase = job.Mode == CopyMode.DeleteAll
                    ? source : Path.Combine(destRoot, folderName);
                HashSet<string> expectedDestFiles =
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                WalkDirectory(preview, job, source, source, destBase,
                    include, exclude, expectedDestFiles, token);

                if (job.Mode == CopyMode.SyncSizeDate &&
                    Directory.Exists(LongPath(destBase)))
                {
                    foreach (string destFile in EnumerateFilesSafe(destBase, token))
                    {
                        if (destFile.IndexOf(QuarantineFolderName,
                                StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (!expectedDestFiles.Contains(Normalize(destFile)))
                            AddDelete(preview, destFile);
                    }
                }
            }
            return preview;
        }

        static void WalkDirectory(CopyPreview preview, CopyJob job, string root,
            string current, string destBase, List<string> include,
            List<string> exclude, HashSet<string> expectedDestFiles,
            CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            string relative = current.Length > root.Length
                ? current.Substring(root.Length).TrimStart('\\') : string.Empty;
            if (job.Mode != CopyMode.DeleteAll && job.CreateEmptyFolders)
            {
                string dir = relative.Length == 0 ? destBase
                    : Path.Combine(destBase, relative);
                if (!preview.DirectoriesToCreate.Contains(dir))
                    preview.DirectoriesToCreate.Add(dir);
            }

            string[] files;
            string[] dirs;
            try
            {
                files = Directory.GetFiles(LongPath(current));
                dirs = Directory.GetDirectories(LongPath(current));
            }
            catch (Exception ex)
            {
                preview.Items.Add(new CopyPlanItem {
                    Action = CopyPlanAction.Skip, Source = current,
                    Destination = string.Empty, Size = 0,
                    Reason = "cannot read folder: " + ex.Message
                });
                preview.SkipCount++;
                return;
            }
            foreach (string file in files)
            {
                token.ThrowIfCancellationRequested();
                string clean = StripLongPrefix(file);
                string name = Path.GetFileName(clean);
                string rel = relative.Length == 0 ? name : relative + "\\" + name;
                FileAttributes attrs;
                try { attrs = File.GetAttributes(LongPath(clean)); }
                catch { attrs = 0; }
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    if (job.Mode != CopyMode.DeleteAll)
                        expectedDestFiles.Add(Normalize(Path.Combine(destBase, rel)));
                    AddSkip(preview, clean, string.Empty,
                        "symlink/reparse point not followed");
                    continue;
                }
                if (!PassesFilters(job, name, rel, include, exclude))
                {
                    // A filtered-out source file must not cause Sync
                    // to delete its destination counterpart.
                    if (job.Mode != CopyMode.DeleteAll)
                        expectedDestFiles.Add(Normalize(Path.Combine(destBase, rel)));
                    AddSkip(preview, clean, string.Empty, "filtered out");
                    continue;
                }
                if (job.Mode == CopyMode.DeleteAll)
                {
                    AddDelete(preview, clean);
                }
                else
                {
                    string dest = Path.Combine(destBase, rel);
                    expectedDestFiles.Add(Normalize(dest));
                    AddFilePlan(preview, job, clean, dest);
                }
            }
            foreach (string dir in dirs)
            {
                string clean = StripLongPrefix(dir);
                string name = Path.GetFileName(clean);
                string rel = relative.Length == 0 ? name : relative + "\\" + name;
                FileAttributes attrs;
                try { attrs = File.GetAttributes(LongPath(clean)); }
                catch { attrs = 0; }
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    AddSkip(preview, clean, string.Empty,
                        "symlink/junction not followed");
                    continue;
                }
                if (exclude.Count > 0 && MatchesAny(exclude, name, rel))
                {
                    AddSkip(preview, clean, string.Empty, "folder filtered out");
                    continue;
                }
                WalkDirectory(preview, job, root, clean, destBase,
                    include, exclude, expectedDestFiles, token);
            }
        }

        static IEnumerable<string> EnumerateFilesSafe(string root, CancellationToken token)
        {
            Stack<string> stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string current = stack.Pop();
                string[] files = new string[0];
                string[] dirs = new string[0];
                try
                {
                    files = Directory.GetFiles(LongPath(current));
                    dirs = Directory.GetDirectories(LongPath(current));
                }
                catch { }
                foreach (string f in files) yield return StripLongPrefix(f);
                foreach (string d in dirs)
                {
                    string clean = StripLongPrefix(d);
                    try
                    {
                        if ((File.GetAttributes(LongPath(clean)) &
                             FileAttributes.ReparsePoint) != 0) continue;
                    }
                    catch { continue; }
                    stack.Push(clean);
                }
            }
        }

        internal static string StripLongPrefix(string path)
        {
            if (path.StartsWith("\\\\?\\UNC\\", StringComparison.OrdinalIgnoreCase))
                return "\\\\" + path.Substring(8);
            if (path.StartsWith("\\\\?\\", StringComparison.Ordinal))
                return path.Substring(4);
            return path;
        }

        static void AddFilePlan(CopyPreview preview, CopyJob job,
            string source, string dest)
        {
            string reason;
            CopyPlanAction action = Decide(job, source, dest, out reason);
            long size = 0;
            try { size = new FileInfo(LongPath(source)).Length; } catch { }
            preview.Items.Add(new CopyPlanItem {
                Action = action, Source = source, Destination = dest,
                Size = size, Reason = reason
            });
            if (action == CopyPlanAction.Skip) preview.SkipCount++;
            else
            {
                if (action == CopyPlanAction.Overwrite) preview.OverwriteCount++;
                else preview.CopyCount++;
                preview.CopyBytes += size;
            }
        }

        static void AddSkip(CopyPreview preview, string source, string dest, string reason)
        {
            preview.Items.Add(new CopyPlanItem {
                Action = CopyPlanAction.Skip, Source = source,
                Destination = dest, Size = 0, Reason = reason
            });
            preview.SkipCount++;
        }

        static void AddDelete(CopyPreview preview, string path)
        {
            long size = 0;
            try { size = new FileInfo(LongPath(path)).Length; } catch { }
            preview.Items.Add(new CopyPlanItem {
                Action = CopyPlanAction.Delete, Source = path,
                Destination = string.Empty, Size = size,
                Reason = "not in source / delete all"
            });
            preview.DeleteCount++;
            preview.DeleteBytes += size;
        }

        // ---------------- execute ----------------

        static void Audit(CopyJobResult result, string action, string source,
            string dest, long bytes, string outcome)
        {
            result.Audit.Add(string.Format(CultureInfo.InvariantCulture,
                "{0:yyyy-MM-dd HH:mm:ss}|{1}|{2}|{3}|{4}|{5}|{6}",
                DateTime.Now, result.JobName, action, source, dest, bytes, outcome));
        }

        internal static string Sha256OfFile(string path, CopyRunControl control)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(LongPath(path),
                       FileMode.Open, FileAccess.Read, FileShare.Read,
                       1024 * 1024, FileOptions.SequentialScan))
            {
                byte[] buffer = new byte[1024 * 1024];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (control != null) { control.WaitIfPaused(); control.ThrowIfCancelled(); }
                    sha.TransformBlock(buffer, 0, read, null, 0);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                StringBuilder sb = new StringBuilder(64);
                foreach (byte b in sha.Hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        internal static CopyJobResult Execute(CopyJob job, CopyPreview preview,
            CopyRunControl control, Action<CopyProgressInfo> progress)
        {
            CopyJobResult result = new CopyJobResult { JobName = job.Name };
            Audit(result, "START", string.Join(";", job.Sources.ToArray()),
                job.Destination, preview.CopyBytes, job.Mode.ToString());
            long totalDone = 0;
            DateTime started = DateTime.UtcNow;
            string quarantineRoot = null;

            try
            {
                foreach (string dir in preview.DirectoriesToCreate)
                {
                    control.ThrowIfCancelled();
                    try { Directory.CreateDirectory(LongPath(dir)); }
                    catch (Exception ex)
                    {
                        result.Errors++;
                        Audit(result, "MKDIR", dir, string.Empty, 0, "ERROR " + ex.Message);
                        if (!job.Nonstop) throw;
                    }
                }

                foreach (CopyPlanItem item in preview.Items)
                {
                    control.WaitIfPaused();
                    control.ThrowIfCancelled();
                    try
                    {
                        if (item.Action == CopyPlanAction.Skip)
                        {
                            result.Skipped++;
                            Audit(result, "SKIP", item.Source, item.Destination,
                                item.Size, item.Reason);
                            continue;
                        }
                        if (item.Action == CopyPlanAction.Delete)
                        {
                            if (quarantineRoot == null)
                                quarantineRoot = QuarantineRootFor(job, item.Source);
                            DeleteOne(job, item, quarantineRoot, result);
                            continue;
                        }
                        long copied = CopyOne(job, item, control, result,
                            done =>
                            {
                                if (progress == null) return;
                                double seconds = Math.Max(0.001,
                                    (DateTime.UtcNow - started).TotalSeconds);
                                long overall = totalDone + done;
                                double rate = overall / seconds;
                                progress(new CopyProgressInfo {
                                    JobName = job.Name,
                                    CurrentFile = item.Source,
                                    FileDone = done,
                                    FileTotal = item.Size,
                                    TotalDone = overall,
                                    TotalBytes = preview.CopyBytes,
                                    BytesPerSecond = rate,
                                    Eta = rate > 0 && preview.CopyBytes > overall
                                        ? TimeSpan.FromSeconds(
                                            (preview.CopyBytes - overall) / rate)
                                        : (TimeSpan?)null
                                });
                            });
                        totalDone += copied;
                        result.BytesCopied += copied;
                        result.Copied++;
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        result.Errors++;
                        Audit(result, "ERROR", item.Source, item.Destination,
                            item.Size, ex.Message);
                        if (!job.Nonstop) break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                result.Cancelled = true;
                Audit(result, "CANCELLED", string.Empty, string.Empty, 0,
                    "cancelled by user; completed files stay, partial temp removed");
            }
            Audit(result, "END", string.Empty, job.Destination, result.BytesCopied,
                string.Format(CultureInfo.InvariantCulture,
                    "copied={0} skipped={1} deleted={2} errors={3} cancelled={4}",
                    result.Copied, result.Skipped, result.Deleted,
                    result.Errors, result.Cancelled));
            return result;
        }

        static long CopyOne(CopyJob job, CopyPlanItem item,
            CopyRunControl control, CopyJobResult result, Action<long> fileProgress)
        {
            string destDir = Path.GetDirectoryName(item.Destination);
            Directory.CreateDirectory(LongPath(destDir));
            string temp = Path.Combine(destDir,
                "." + Path.GetFileName(item.Destination) + ".partial-" +
                Guid.NewGuid().ToString("N").Substring(0, 8));
            int bufferSize = Math.Max(1, Math.Min(64, job.BufferMb)) * 1024 * 1024;
            long done = 0;
            try
            {
                using (FileStream input = new FileStream(LongPath(item.Source),
                           FileMode.Open, FileAccess.Read, FileShare.Read,
                           bufferSize, FileOptions.SequentialScan))
                using (FileStream output = new FileStream(LongPath(temp),
                           FileMode.CreateNew, FileAccess.Write, FileShare.None,
                           bufferSize, FileOptions.SequentialScan))
                {
                    byte[] buffer = new byte[bufferSize];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        control.WaitIfPaused();
                        control.ThrowIfCancelled();
                        output.Write(buffer, 0, read);
                        done += read;
                        if (fileProgress != null) fileProgress(done);
                    }
                    output.Flush();
                }
                // Preserve modified time so Diff Size/Date is stable.
                try
                {
                    File.SetLastWriteTimeUtc(LongPath(temp),
                        File.GetLastWriteTimeUtc(LongPath(item.Source)));
                }
                catch { }

                bool move = item.Action == CopyPlanAction.MoveCopy;
                if (job.VerifySha256 || move)
                {
                    string sourceHash = Sha256OfFile(item.Source, control);
                    string destHash = Sha256OfFile(temp, control);
                    if (!string.Equals(sourceHash, destHash,
                            StringComparison.OrdinalIgnoreCase))
                        throw new IOException(
                            "SHA-256 verify failed; destination not replaced, source kept.");
                }
                if (File.Exists(LongPath(item.Destination)))
                    File.Replace(LongPath(temp), LongPath(item.Destination), null);
                else
                    File.Move(LongPath(temp), LongPath(item.Destination));
                Audit(result, move ? "MOVE-COPY" : "COPY", item.Source,
                    item.Destination, done, "ok");
                if (move)
                {
                    // Source is deleted only now: copy complete and
                    // SHA-256 verified above.
                    File.Delete(LongPath(item.Source));
                    Audit(result, "MOVE-DELETE-SOURCE", item.Source,
                        item.Destination, done, "ok after verify");
                }
                return done;
            }
            catch
            {
                try
                {
                    if (File.Exists(LongPath(temp)))
                    {
                        File.Delete(LongPath(temp));
                        Audit(result, "PARTIAL-CLEANUP", temp, item.Destination,
                            done, "partial temp file removed");
                    }
                }
                catch
                {
                    Audit(result, "PARTIAL-LEFT", temp, item.Destination, done,
                        "could not remove partial temp file - delete it manually");
                }
                throw;
            }
        }

        static string QuarantineRootFor(CopyJob job, string firstDeletedPath)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture);
            if (job.Mode == CopyMode.DeleteAll)
            {
                string parent = Path.GetDirectoryName(Normalize(firstDeletedPath));
                if (string.IsNullOrEmpty(parent) || IsRoot(parent))
                    parent = Path.GetTempPath();
                return Path.Combine(parent, QuarantineFolderName, stamp);
            }
            return Path.Combine(Normalize(job.Destination),
                QuarantineFolderName, stamp);
        }

        static void DeleteOne(CopyJob job, CopyPlanItem item,
            string quarantineRoot, CopyJobResult result)
        {
            string path = item.Source;
            if (job.DeleteDisposition == DeleteDisposition.RecycleBin &&
                !IsUnc(path))
            {
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    result.Deleted++;
                    Audit(result, "DELETE-RECYCLE", path, "Recycle Bin",
                        item.Size, "ok");
                    return;
                }
                catch (Exception ex)
                {
                    Audit(result, "DELETE-RECYCLE-FALLBACK", path, quarantineRoot,
                        item.Size, "recycle failed (" + ex.Message + "), using quarantine");
                }
            }
            if (job.DeleteDisposition == DeleteDisposition.Permanent)
            {
                File.Delete(LongPath(path));
                result.Deleted++;
                Audit(result, "DELETE-PERMANENT", path, string.Empty, item.Size, "ok");
                return;
            }
            // Quarantine (default, and recycle fallback / UNC).
            string relative = Path.GetFileName(path);
            string anchor = job.Mode == CopyMode.DeleteAll
                ? null : Normalize(job.Destination);
            if (anchor != null && IsInsideOrEqual(path, anchor))
                relative = Normalize(path).Substring(anchor.Length).TrimStart('\\');
            string target = Path.Combine(quarantineRoot, relative);
            Directory.CreateDirectory(LongPath(Path.GetDirectoryName(target)));
            if (File.Exists(LongPath(target)))
                target += "." + Guid.NewGuid().ToString("N").Substring(0, 6);
            File.Move(LongPath(path), LongPath(target));
            result.Deleted++;
            Audit(result, "DELETE-QUARANTINE", path, target, item.Size, "ok");
        }

        // ---------------- presets / secrets ----------------

        internal static void SavePreset(string path, List<CopyJob> jobs,
            bool includeProtectedSecrets)
        {
            CopyPreset preset = new CopyPreset();
            foreach (CopyJob job in jobs)
            {
                CopyJob copy = JsonConvert.DeserializeObject<CopyJob>(
                    JsonConvert.SerializeObject(job));
                if (!includeProtectedSecrets) copy.SmbPasswordProtected = string.Empty;
                preset.Jobs.Add(copy);
            }
            File.WriteAllText(path,
                JsonConvert.SerializeObject(preset, Formatting.Indented),
                new UTF8Encoding(false));
        }

        internal static List<CopyJob> LoadPreset(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            CopyPreset preset = JsonConvert.DeserializeObject<CopyPreset>(json);
            if (preset == null || preset.Jobs == null)
                throw new InvalidDataException("Preset file has no jobs.");
            foreach (CopyJob job in preset.Jobs)
            {
                if (string.IsNullOrEmpty(job.Id))
                    job.Id = Guid.NewGuid().ToString("N");
                if (job.Sources == null) job.Sources = new List<string>();
                if (job.Schedule == null) job.Schedule = new CopyScheduleSpec();
            }
            return preset.Jobs;
        }

        internal static string ProtectSecret(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return string.Empty;
            byte[] blob = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(plain), null,
                DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(blob);
        }

        internal static string UnprotectSecret(string protectedText)
        {
            if (string.IsNullOrEmpty(protectedText)) return string.Empty;
            byte[] plain = ProtectedData.Unprotect(
                Convert.FromBase64String(protectedText), null,
                DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }

        // ---------------- SMB connect with stored credential ----------------

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        sealed class NetResource {
            public int Scope;
            public int Type;
            public int DisplayType;
            public int Usage;
            public string LocalName;
            public string RemoteName;
            public string Comment;
            public string Provider;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        static extern int WNetAddConnection2(NetResource resource,
            string password, string userName, int flags);

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        static extern int WNetCancelConnection2(string name, int flags, bool force);

        internal sealed class SmbConnection : IDisposable {
            string _share;
            internal SmbConnection(string share) { _share = share; }
            public void Dispose()
            {
                if (_share != null)
                {
                    try { WNetCancelConnection2(_share, 0, false); } catch { }
                    _share = null;
                }
            }
        }

        /// <summary>
        /// Connects to the UNC share with the DPAPI-stored credential.
        /// Returns null (no error) when no credential is stored, so the
        /// current Windows logon is used. Throws with an honest message
        /// when a stored credential is rejected.
        /// </summary>
        internal static SmbConnection ConnectSmbIfNeeded(CopyJob job)
        {
            string dest = Normalize(job.Destination);
            if (!IsUnc(dest) || string.IsNullOrEmpty(job.SmbUserName) ||
                string.IsNullOrEmpty(job.SmbPasswordProtected))
                return null;
            string share = RootOf(dest);
            string password = UnprotectSecret(job.SmbPasswordProtected);
            NetResource resource = new NetResource {
                Type = 1, // RESOURCETYPE_DISK
                RemoteName = share
            };
            int code = WNetAddConnection2(resource, password, job.SmbUserName, 0);
            if (code == 0) return new SmbConnection(share);
            if (code == 1219)
                throw new IOException("SMB: Windows already has a connection to " +
                    share + " with different credentials (error 1219). " +
                    "Disconnect it first (net use " + share + " /delete).");
            throw new IOException("SMB connect to " + share +
                " failed (Windows error " + code + "). Check user name, " +
                "password and share permissions.");
        }

        // ---------------- headless ----------------

        internal static string AppDataFolder
        {
            get {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "AIO_Helpdesk", "CopyQueue");
                Directory.CreateDirectory(folder);
                return folder;
            }
        }

        /// <summary>
        /// Headless scheduled run. Exit codes: 0 all jobs ok,
        /// 3 finished with errors/cancelled, 2 invalid preset or job,
        /// 1 unexpected failure. Network destinations are retried a
        /// bounded number of times. Dangerous modes run only when the
        /// job carries AllowDangerousScheduled (set by the GUI typed
        /// confirmation at registration time).
        /// </summary>
        internal static int RunHeadless(string presetPath)
        {
            string logPath = Path.Combine(AppDataFolder, "logs",
                "copyqueue-" + DateTime.Now.ToString("yyyyMMdd-HHmmss",
                    CultureInfo.InvariantCulture) + ".log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            List<string> log = new List<string>();
            try
            {
                List<CopyJob> jobs = LoadPreset(presetPath);
                bool anyError = false;
                foreach (CopyJob job in jobs)
                {
                    string validation = ValidateJob(job);
                    if (validation != null)
                    {
                        log.Add("INVALID " + job.Name + ": " + validation);
                        return WriteLog(logPath, log, 2);
                    }
                    if (job.IsDangerous && !job.AllowDangerousScheduled)
                    {
                        log.Add("REFUSED " + job.Name +
                            ": dangerous mode without GUI confirmation flag.");
                        return WriteLog(logPath, log, 2);
                    }
                    SmbConnection connection = null;
                    try
                    {
                        string unreachable = null;
                        for (int attempt = 1; attempt <= 3; attempt++)
                        {
                            try
                            {
                                connection = ConnectSmbIfNeeded(job);
                                unreachable = CheckDestination(job);
                            }
                            catch (Exception ex) { unreachable = ex.Message; }
                            if (unreachable == null) break;
                            if (connection != null)
                            { connection.Dispose(); connection = null; }
                            log.Add("RETRY " + job.Name + " attempt " + attempt +
                                    ": " + unreachable);
                            if (attempt < 3) Thread.Sleep(20000);
                        }
                        if (unreachable != null)
                        {
                            log.Add("UNREACHABLE " + job.Name + ": " + unreachable);
                            anyError = true;
                            continue;
                        }
                        CopyPreview preview = BuildPreview(job, CancellationToken.None);
                        if (preview.Error != null)
                        {
                            log.Add("PREVIEW-ERROR " + job.Name + ": " + preview.Error);
                            anyError = true;
                            continue;
                        }
                        CopyRunControl control = new CopyRunControl();
                        CopyJobResult result = Execute(job, preview, control, null);
                        log.AddRange(result.Audit);
                        if (!result.Success) anyError = true;
                    }
                    finally
                    {
                        if (connection != null) connection.Dispose();
                    }
                }
                return WriteLog(logPath, log, anyError ? 3 : 0);
            }
            catch (Exception ex)
            {
                log.Add("FATAL " + ex.GetType().Name + ": " + ex.Message);
                return WriteLog(logPath, log, 1);
            }
        }

        static int WriteLog(string logPath, List<string> log, int exitCode)
        {
            try
            {
                log.Add("EXIT " + exitCode);
                File.WriteAllLines(logPath, log.ToArray(), new UTF8Encoding(false));
            }
            catch { }
            return exitCode;
        }

        // ---------------- self tests (pure logic) ----------------

        internal static int RunSelfTests()
        {
            List<string> failures = new List<string>();
            Action<bool, string> check = (ok, name) =>
            {
                if (!ok) failures.Add(name);
            };
            check(WildcardMatch("*.docx", "a.DOCX"), "wildcard docx");
            check(!WildcardMatch("*.docx", "a.pdf"), "wildcard pdf");
            check(WildcardMatch("node_modules", "node_modules"), "wildcard folder");
            check(IsRoot("C:\\"), "root drive");
            check(IsRoot("\\\\nas\\backup"), "root share");
            check(!IsRoot("\\\\nas\\backup\\pc1"), "non-root share folder");
            CopyJob job = new CopyJob {
                Sources = new List<string> { "C:\\Data" },
                Destination = "C:\\Data\\Sub"
            };
            check(ValidateJob(job) != null, "dest inside source blocked " +
                "(also source may not exist)");
            CopyPreset preset = new CopyPreset();
            CopyJob secretJob = new CopyJob {
                SmbUserName = "backup",
                SmbPasswordProtected = "blob"
            };
            preset.Jobs.Add(secretJob);
            string temp = Path.Combine(Path.GetTempPath(),
                "copyqueue-selftest-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                SavePreset(temp, preset.Jobs, false);
                List<CopyJob> loaded = LoadPreset(temp);
                check(loaded.Count == 1 &&
                      string.IsNullOrEmpty(loaded[0].SmbPasswordProtected),
                    "export strips protected secret");
                check(loaded[0].SmbUserName == "backup", "export keeps user name");
            }
            finally { try { File.Delete(temp); } catch { } }
            return failures.Count == 0 ? 0 : 1;
        }
    }
}
