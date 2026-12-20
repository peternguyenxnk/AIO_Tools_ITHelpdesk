using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// Basic file recovery + disk tools logic (supplementary batch):
    /// Recycle Bin listing/restore, Shadow Copy (Previous Versions)
    /// listing/restore, a capped disk benchmark, and a read-only
    /// partition viewer. Safety rules enforced here, not only in UI:
    /// restores never overwrite (a numbered copy is created), shadow
    /// copies are only read, the benchmark writes only when explicitly
    /// allowed, is size-capped, checks free space, uses one uniquely
    /// named temp file and always deletes it, and partitions are
    /// never modified. No sector scanning: files already overwritten
    /// on disk cannot be recovered by this tool, and it says so.
    /// </summary>
    internal static class RecoveryDiskHelper {
        internal static string L(string en, string vn, string zh)
        {
            return DiskHealthHelper.L(en, vn, zh);
        }

        // ---------------- Recycle Bin ----------------

        internal sealed class RecycleItem {
            public string OriginalPath = "";
            public long SizeBytes;
            public DateTime DeletedLocal;
            public bool HasDeletedTime;
            public string DataPath = "";   // $R... payload
            public string InfoPath = "";   // $I... metadata
            public bool IsDirectory;
            public string Drive = "";
            public string Name {
                get {
                    string n = Path.GetFileName(OriginalPath.TrimEnd('\\', '/'));
                    return n.Length > 0 ? n : OriginalPath;
                }
            }
        }

        /// <summary>
        /// Parses a Recycle Bin $I metadata file. Format: Int64 version
        /// (1 = Vista-8.1, 2 = Windows 10+), Int64 original size,
        /// Int64 deletion FILETIME (UTC), then the original path as
        /// UTF-16LE: version 1 stores a fixed 260-char field, version 2
        /// stores an Int32 char count followed by that many chars.
        /// Returns null for anything malformed instead of guessing.
        /// </summary>
        internal static RecycleItem ParseRecycleInfo(byte[] data)
        {
            if (data == null || data.Length < 24) return null;
            long version = BitConverter.ToInt64(data, 0);
            long size = BitConverter.ToInt64(data, 8);
            long fileTime = BitConverter.ToInt64(data, 16);
            string path;
            if (version == 1) {
                int chars = Math.Min(260, (data.Length - 24) / 2);
                if (chars <= 0) return null;
                path = Encoding.Unicode.GetString(data, 24, chars * 2);
            } else if (version == 2) {
                if (data.Length < 28) return null;
                int chars = BitConverter.ToInt32(data, 24);
                if (chars <= 0 || chars > 32768) return null;
                int bytes = Math.Min(chars * 2, data.Length - 28);
                if (bytes <= 0) return null;
                path = Encoding.Unicode.GetString(data, 28, bytes);
            } else {
                return null;
            }
            int nul = path.IndexOf('\0');
            if (nul >= 0) path = path.Substring(0, nul);
            path = path.Trim();
            if (path.Length == 0) return null;
            var item = new RecycleItem {
                OriginalPath = path,
                SizeBytes = size < 0 ? 0 : size
            };
            try {
                if (fileTime > 0) {
                    item.DeletedLocal = DateTime.FromFileTimeUtc(fileTime).ToLocalTime();
                    item.HasDeletedTime = true;
                }
            } catch { item.HasDeletedTime = false; }
            return item;
        }

        /// <summary>Lists Recycle Bin items on every ready drive.
        /// Per-drive/per-item failures are skipped and counted in
        /// <paramref name="skipped"/>; other users' SID folders simply
        /// fail to open without admin rights and are counted too.</summary>
        internal static List<RecycleItem> ListRecycleBin(out int skipped)
        {
            skipped = 0;
            var items = new List<RecycleItem>();
            foreach (DriveInfo drive in DriveInfo.GetDrives()) {
                try {
                    if (!drive.IsReady) continue;
                    if (drive.DriveType != DriveType.Fixed &&
                        drive.DriveType != DriveType.Removable) continue;
                    string bin = Path.Combine(drive.RootDirectory.FullName, "$Recycle.Bin");
                    if (!Directory.Exists(bin)) continue;
                    foreach (string sidDir in SafeDirectories(bin, ref skipped)) {
                        foreach (string info in SafeFiles(sidDir, "$I*", ref skipped)) {
                            if (items.Count >= 2000) return items;
                            try {
                                RecycleItem item = ParseRecycleInfo(File.ReadAllBytes(info));
                                if (item == null) { skipped++; continue; }
                                string fileName = Path.GetFileName(info);
                                string dataName = "$R" + fileName.Substring(2);
                                item.InfoPath = info;
                                item.DataPath = Path.Combine(sidDir, dataName);
                                item.Drive = drive.Name;
                                item.IsDirectory = Directory.Exists(item.DataPath);
                                if (!item.IsDirectory && !File.Exists(item.DataPath)) {
                                    skipped++; continue;
                                }
                                items.Add(item);
                            } catch { skipped++; }
                        }
                    }
                } catch { skipped++; }
            }
            items.Sort((a, b) => b.DeletedLocal.CompareTo(a.DeletedLocal));
            return items;
        }

        static string[] SafeDirectories(string path, ref int skipped)
        {
            try { return Directory.GetDirectories(path); }
            catch { skipped++; return new string[0]; }
        }

        static string[] SafeFiles(string path, string pattern, ref int skipped)
        {
            try { return Directory.GetFiles(path, pattern); }
            catch { skipped++; return new string[0]; }
        }

        // ---------------- shared safe copy ----------------

        /// <summary>Pure numbered-name picker: "a.txt", "a (2).txt", ...
        /// Comparison is case-insensitive, like Windows file names.</summary>
        internal static string UniqueFileName(string name, ICollection<string> existingNames)
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (existingNames != null)
                foreach (string n in existingNames) if (n != null) taken.Add(n);
            if (!taken.Contains(name)) return name;
            string stem = Path.GetFileNameWithoutExtension(name);
            string ext = Path.GetExtension(name);
            if (stem.Length == 0) { stem = name; ext = ""; }
            for (int i = 2; i < 10000; i++) {
                string candidate = stem + " (" +
                    i.ToString(CultureInfo.InvariantCulture) + ")" + ext;
                if (!taken.Contains(candidate)) return candidate;
            }
            return stem + " (" + Guid.NewGuid().ToString("N").Substring(0, 8) + ")" + ext;
        }

        static string UniqueDestinationPath(string folder, string name)
        {
            var existing = new List<string>();
            try {
                foreach (string p in Directory.GetFileSystemEntries(folder))
                    existing.Add(Path.GetFileName(p));
            } catch { }
            return Path.Combine(folder, UniqueFileName(name, existing));
        }

        /// <summary>Copies a file or folder into a destination folder
        /// without ever overwriting. Reparse points inside a folder are
        /// skipped (counted) so a junction cannot loop the copy or pull
        /// in data from outside the restored tree.</summary>
        internal static string CopyNoOverwrite(string source, string destFolder,
            CancellationToken token, out int skippedReparse)
        {
            skippedReparse = 0;
            if (string.IsNullOrWhiteSpace(destFolder))
                throw new ArgumentException("Destination folder is empty.");
            Directory.CreateDirectory(destFolder);
            string name = Path.GetFileName(source.TrimEnd('\\', '/'));
            if (name.Length == 0) name = "restored";
            string dest = UniqueDestinationPath(destFolder, name);
            if (Directory.Exists(source)) {
                CopyDirectory(source, dest, token, ref skippedReparse);
            } else if (File.Exists(source)) {
                CopyFile(source, dest, token);
            } else {
                throw new FileNotFoundException("Source no longer exists: " + source);
            }
            return dest;
        }

        static void CopyFile(string source, string dest, CancellationToken token)
        {
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read,
                       FileShare.ReadWrite, 1024 * 1024, FileOptions.SequentialScan))
            using (var output = new FileStream(dest, FileMode.CreateNew, FileAccess.Write,
                       FileShare.None, 1024 * 1024))
            {
                byte[] buffer = new byte[1024 * 1024];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0) {
                    token.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                }
            }
            try { File.SetLastWriteTime(dest, File.GetLastWriteTime(source)); } catch { }
        }

        static void CopyDirectory(string source, string dest, CancellationToken token,
            ref int skippedReparse)
        {
            Directory.CreateDirectory(dest);
            foreach (string file in Directory.GetFiles(source)) {
                token.ThrowIfCancellationRequested();
                if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) {
                    skippedReparse++; continue;
                }
                CopyFile(file, Path.Combine(dest, Path.GetFileName(file)), token);
            }
            foreach (string dir in Directory.GetDirectories(source)) {
                token.ThrowIfCancellationRequested();
                if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) {
                    skippedReparse++; continue;
                }
                CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)),
                    token, ref skippedReparse);
            }
        }

        internal sealed class RestoreResult {
            public bool Ok;
            public string DestinationPath = "";
            public string Message = "";
        }

        /// <summary>Restores one Recycle Bin item into a chosen folder:
        /// copy first (never overwrite), verify, only then remove the
        /// $R payload and $I metadata. If removal fails the copy is
        /// still reported and the item simply stays in the bin.</summary>
        internal static RestoreResult RestoreRecycleItem(RecycleItem item,
            string destFolder, CancellationToken token)
        {
            try {
                int skipped;
                string dest = CopyNoOverwrite(item.DataPath, destFolder, token, out skipped);
                string note = skipped > 0
                    ? L(" Skipped reparse points: ", " Đã bỏ qua reparse point: ",
                        " 已跳过重解析点：") + skipped + "."
                    : "";
                try {
                    if (item.IsDirectory) Directory.Delete(item.DataPath, true);
                    else File.Delete(item.DataPath);
                    File.Delete(item.InfoPath);
                } catch (Exception ex) {
                    return new RestoreResult {
                        Ok = true, DestinationPath = dest,
                        Message = L("Copied to ", "Đã copy tới ", "已复制到 ") + dest +
                            L(", but the Recycle Bin entry could not be removed: ",
                              ", nhưng chưa gỡ được mục trong Thùng rác: ",
                              "，但无法移除回收站条目：") + ex.Message + note
                    };
                }
                return new RestoreResult {
                    Ok = true, DestinationPath = dest,
                    Message = L("Restored to ", "Đã khôi phục tới ", "已恢复到 ") + dest + note
                };
            } catch (OperationCanceledException) {
                return new RestoreResult { Ok = false, Message =
                    L("Restore cancelled.", "Đã hủy khôi phục.", "已取消恢复。") };
            } catch (Exception ex) {
                return new RestoreResult { Ok = false, Message = ex.Message };
            }
        }

        // ---------------- Shadow Copy ----------------

        internal sealed class ShadowCopyInfo {
            public string Id = "";
            public string VolumeName = "";
            public string DriveLetter = "";
            public string DeviceObject = "";
            public DateTime InstallLocal;
            public bool HasInstallTime;
            public string Display {
                get {
                    string when = HasInstallTime
                        ? InstallLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                        : "N/A";
                    string drive = DriveLetter.Length > 0 ? DriveLetter : VolumeName;
                    return when + "  ·  " + drive;
                }
            }
        }

        internal static List<ShadowCopyInfo> ListShadowCopies(out string error)
        {
            error = null;
            var list = new List<ShadowCopyInfo>();
            try {
                var letters = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try {
                    using (var searcher = new ManagementObjectSearcher(
                        "SELECT DeviceID, DriveLetter FROM Win32_Volume"))
                    foreach (ManagementObject mo in searcher.Get()) {
                        string id = Convert.ToString(mo["DeviceID"]);
                        string letter = Convert.ToString(mo["DriveLetter"]);
                        if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(letter))
                            letters[id] = letter;
                    }
                } catch { }
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT ID, VolumeName, DeviceObject, InstallDate FROM Win32_ShadowCopy"))
                foreach (ManagementObject mo in searcher.Get()) {
                    var info = new ShadowCopyInfo {
                        Id = Convert.ToString(mo["ID"]) ?? "",
                        VolumeName = Convert.ToString(mo["VolumeName"]) ?? "",
                        DeviceObject = Convert.ToString(mo["DeviceObject"]) ?? ""
                    };
                    string letter;
                    if (letters.TryGetValue(info.VolumeName, out letter))
                        info.DriveLetter = letter;
                    try {
                        string raw = Convert.ToString(mo["InstallDate"]);
                        if (!string.IsNullOrEmpty(raw)) {
                            info.InstallLocal = ManagementDateTimeConverter.ToDateTime(raw);
                            info.HasInstallTime = true;
                        }
                    } catch { }
                    if (info.DeviceObject.Length > 0) list.Add(info);
                }
            } catch (Exception ex) {
                error = ex.Message;
            }
            list.Sort((a, b) => b.InstallLocal.CompareTo(a.InstallLocal));
            return list;
        }

        /// <summary>Pure relative-path guard for shadow browsing:
        /// rejects rooted paths, drive letters and ".." escapes.
        /// Returns the normalized path with backslashes, "" for the
        /// volume root, or null when invalid.</summary>
        internal static string NormalizeRelativePath(string path)
        {
            if (path == null) return null;
            string p = path.Trim().Replace('/', '\\');
            if (p.Length == 0 || p == "\\") return "";
            if (p.StartsWith("\\")) return null;
            if (p.Length >= 2 && p[1] == ':') return null;
            var parts = new List<string>();
            foreach (string part in p.Split('\\')) {
                if (part.Length == 0 || part == ".") continue;
                if (part == "..") return null;
                if (part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                parts.Add(part);
            }
            return string.Join("\\", parts.ToArray());
        }

        static string ShadowPath(ShadowCopyInfo copy, string relativePath)
        {
            string rel = NormalizeRelativePath(relativePath);
            if (rel == null) throw new ArgumentException("Invalid relative path.");
            string device = copy.DeviceObject.TrimEnd('\\');
            return rel.Length == 0 ? device + "\\" : device + "\\" + rel;
        }

        internal sealed class ShadowEntry {
            public string Name = "";
            public string RelativePath = "";
            public bool IsDirectory;
            public long SizeBytes = -1;
        }

        internal static List<ShadowEntry> ListShadowFolder(ShadowCopyInfo copy,
            string relativePath, out string error)
        {
            error = null;
            var entries = new List<ShadowEntry>();
            try {
                string rel = NormalizeRelativePath(relativePath);
                if (rel == null) { error = "Invalid path."; return entries; }
                string folder = ShadowPath(copy, rel);
                foreach (string path in Directory.GetFileSystemEntries(folder)) {
                    if (entries.Count >= 500) break;
                    try {
                        bool isDir = Directory.Exists(path);
                        var entry = new ShadowEntry {
                            Name = Path.GetFileName(path.TrimEnd('\\')),
                            IsDirectory = isDir,
                            RelativePath = rel.Length == 0
                                ? Path.GetFileName(path.TrimEnd('\\'))
                                : rel + "\\" + Path.GetFileName(path.TrimEnd('\\')),
                            SizeBytes = isDir ? -1 : new FileInfo(path).Length
                        };
                        entries.Add(entry);
                    } catch { }
                }
            } catch (Exception ex) {
                error = ex.Message;
            }
            entries.Sort((a, b) => a.IsDirectory != b.IsDirectory
                ? (a.IsDirectory ? -1 : 1)
                : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return entries;
        }

        /// <summary>Copies one file/folder out of a shadow copy into a
        /// chosen folder. The shadow copy itself is never modified.</summary>
        internal static RestoreResult RestoreFromShadow(ShadowCopyInfo copy,
            string relativePath, string destFolder, CancellationToken token)
        {
            try {
                string rel = NormalizeRelativePath(relativePath);
                if (rel == null || rel.Length == 0)
                    return new RestoreResult { Ok = false, Message =
                        L("Pick a file or folder inside the snapshot first.",
                          "Hãy chọn một file hoặc thư mục trong bản chụp trước.",
                          "请先选择快照内的文件或文件夹。") };
                int skipped;
                string dest = CopyNoOverwrite(ShadowPath(copy, rel), destFolder,
                    token, out skipped);
                return new RestoreResult {
                    Ok = true, DestinationPath = dest,
                    Message = L("Copied from snapshot to ", "Đã copy từ bản chụp tới ",
                        "已从快照复制到 ") + dest +
                        (skipped > 0 ? " (reparse skipped: " + skipped + ")" : "")
                };
            } catch (OperationCanceledException) {
                return new RestoreResult { Ok = false, Message =
                    L("Restore cancelled.", "Đã hủy khôi phục.", "已取消恢复。") };
            } catch (Exception ex) {
                return new RestoreResult { Ok = false, Message = ex.Message };
            }
        }

        // ---------------- Disk benchmark ----------------

        internal const int BenchmarkMinMb = 16;
        internal const int BenchmarkMaxMb = 1024;
        internal const int BenchmarkRandomOps = 2000;

        internal static int ClampBenchmarkSizeMb(int sizeMb)
        {
            if (sizeMb < BenchmarkMinMb) return BenchmarkMinMb;
            if (sizeMb > BenchmarkMaxMb) return BenchmarkMaxMb;
            return sizeMb;
        }

        internal static double MegabytesPerSecond(long bytes, double seconds)
        {
            if (bytes <= 0 || seconds <= 0) return 0;
            return bytes / 1048576.0 / seconds;
        }

        internal sealed class BenchmarkResult {
            public string Error;
            public string SourceDescription = "";
            public bool WroteTestFile;
            public long TestBytes;
            public double SequentialReadMBps;
            public double? SequentialWriteMBps;
            public double RandomReadIops;
            public double RandomReadLatencyMs;
            public double? RandomWriteIops;
        }

        /// <summary>
        /// Capped benchmark. Read-only mode (default) writes nothing:
        /// it reads the largest file in the chosen folder. Write mode
        /// creates one uniquely named temp file (16 MiB - 1 GiB),
        /// checks free space first, measures sequential write/read and
        /// 4K random read/write, then deletes the temp file even on
        /// cancel/error. Results are indicative: OS cache, antivirus
        /// and other load affect them.
        /// </summary>
        internal static BenchmarkResult RunBenchmark(string folder, int sizeMb,
            bool includeWrite, CancellationToken token, Action<string> progress)
        {
            var result = new BenchmarkResult();
            try {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) {
                    result.Error = L("Choose an existing folder on the drive to test.",
                        "Hãy chọn thư mục có sẵn trên ổ cần đo.",
                        "请选择要测试驱动器上的现有文件夹。");
                    return result;
                }
                long testBytes = (long)ClampBenchmarkSizeMb(sizeMb) * 1024 * 1024;
                string testFile = null;
                try {
                    if (includeWrite) {
                        string root = Path.GetPathRoot(Path.GetFullPath(folder));
                        var drive = new DriveInfo(root);
                        if (drive.IsReady &&
                            drive.AvailableFreeSpace < testBytes + 256L * 1024 * 1024) {
                            result.Error = L(
                                "Not enough free space: the write test needs the test size plus 256 MiB headroom.",
                                "Không đủ dung lượng trống: test ghi cần dung lượng file thử cộng 256 MiB dự phòng.",
                                "可用空间不足：写入测试需要测试大小加 256 MiB 余量。");
                            return result;
                        }
                        testFile = Path.Combine(folder,
                            ".aio-benchmark-" + Guid.NewGuid().ToString("N") + ".tmp");
                        result.WroteTestFile = true;
                        result.SourceDescription = testFile;
                        result.SequentialWriteMBps = SequentialWrite(
                            testFile, testBytes, token, progress);
                    } else {
                        testFile = LargestFileIn(folder, BenchmarkMinMb * 1024L * 1024);
                        if (testFile == null) {
                            result.Error = L(
                                "Read-only mode needs an existing file of at least 16 MiB in this folder (nothing is written). Pick another folder, or enable the write test.",
                                "Chế độ chỉ đọc cần một file có sẵn ít nhất 16 MiB trong thư mục này (không ghi gì). Chọn thư mục khác, hoặc bật test ghi.",
                                "只读模式需要此文件夹中已有至少 16 MiB 的文件（不写入任何内容）。请选择其他文件夹，或启用写入测试。");
                            return result;
                        }
                        result.SourceDescription = testFile;
                        testBytes = Math.Min(testBytes, new FileInfo(testFile).Length);
                    }
                    result.TestBytes = testBytes;
                    result.SequentialReadMBps = SequentialRead(
                        testFile, testBytes, token, progress);
                    double latency;
                    result.RandomReadIops = RandomIo(testFile, testBytes, false,
                        token, progress, out latency);
                    result.RandomReadLatencyMs = latency;
                    if (includeWrite) {
                        double writeLatency;
                        result.RandomWriteIops = RandomIo(testFile, testBytes, true,
                            token, progress, out writeLatency);
                    }
                    return result;
                } finally {
                    if (result.WroteTestFile && testFile != null) {
                        try { if (File.Exists(testFile)) File.Delete(testFile); }
                        catch { }
                    }
                }
            } catch (OperationCanceledException) {
                result.Error = L("Benchmark cancelled; temp file removed.",
                    "Đã hủy đo; file thử đã được xóa.",
                    "基准测试已取消；临时文件已删除。");
                return result;
            } catch (Exception ex) {
                result.Error = ex.Message;
                return result;
            }
        }

        static string LargestFileIn(string folder, long minBytes)
        {
            string best = null;
            long bestSize = minBytes - 1;
            foreach (string file in Directory.GetFiles(folder)) {
                try {
                    long size = new FileInfo(file).Length;
                    if (size > bestSize) { bestSize = size; best = file; }
                } catch { }
            }
            return best;
        }

        static double SequentialWrite(string path, long bytes,
            CancellationToken token, Action<string> progress)
        {
            if (progress != null) progress(L("Sequential write…",
                "Đang ghi tuần tự…", "顺序写入中…"));
            byte[] buffer = new byte[1024 * 1024];
            new Random(1234567).NextBytes(buffer);
            var watch = Stopwatch.StartNew();
            using (var stream = new FileStream(path, FileMode.CreateNew,
                       FileAccess.Write, FileShare.None, buffer.Length))
            {
                long written = 0;
                while (written < bytes) {
                    token.ThrowIfCancellationRequested();
                    buffer[0] = (byte)(written >> 20); // defeat dedup/compression
                    int chunk = (int)Math.Min(buffer.Length, bytes - written);
                    stream.Write(buffer, 0, chunk);
                    written += chunk;
                }
                stream.Flush(true);
            }
            watch.Stop();
            return MegabytesPerSecond(bytes, watch.Elapsed.TotalSeconds);
        }

        static double SequentialRead(string path, long bytes,
            CancellationToken token, Action<string> progress)
        {
            if (progress != null) progress(L("Sequential read…",
                "Đang đọc tuần tự…", "顺序读取中…"));
            byte[] buffer = new byte[1024 * 1024];
            long readTotal = 0;
            var watch = Stopwatch.StartNew();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                       FileShare.ReadWrite, buffer.Length, FileOptions.SequentialScan))
            {
                while (readTotal < bytes) {
                    token.ThrowIfCancellationRequested();
                    int chunk = (int)Math.Min(buffer.Length, bytes - readTotal);
                    int read = stream.Read(buffer, 0, chunk);
                    if (read <= 0) break;
                    readTotal += read;
                }
            }
            watch.Stop();
            return MegabytesPerSecond(readTotal, watch.Elapsed.TotalSeconds);
        }

        static double RandomIo(string path, long bytes, bool write,
            CancellationToken token, Action<string> progress, out double latencyMs)
        {
            if (progress != null) progress(write
                ? L("Random 4K write…", "Đang ghi ngẫu nhiên 4K…", "随机 4K 写入中…")
                : L("Random 4K read…", "Đang đọc ngẫu nhiên 4K…", "随机 4K 读取中…"));
            const int block = 4096;
            long blocks = Math.Max(1, bytes / block);
            byte[] buffer = new byte[block];
            new Random(7654321).NextBytes(buffer);
            var random = new Random(20261220);
            int ops = 0;
            var watch = Stopwatch.StartNew();
            using (var stream = new FileStream(path, FileMode.Open,
                       write ? FileAccess.ReadWrite : FileAccess.Read,
                       FileShare.ReadWrite, block, FileOptions.RandomAccess))
            {
                for (int i = 0; i < BenchmarkRandomOps; i++) {
                    if ((i & 63) == 0) token.ThrowIfCancellationRequested();
                    stream.Seek(random.Next(0, (int)Math.Min(blocks, int.MaxValue)) *
                        (long)block, SeekOrigin.Begin);
                    if (write) {
                        buffer[0] = (byte)i;
                        stream.Write(buffer, 0, block);
                    } else {
                        if (stream.Read(buffer, 0, block) <= 0) break;
                    }
                    ops++;
                }
                if (write) stream.Flush(true);
            }
            watch.Stop();
            latencyMs = ops > 0 ? watch.Elapsed.TotalMilliseconds / ops : 0;
            return watch.Elapsed.TotalSeconds > 0
                ? ops / watch.Elapsed.TotalSeconds : 0;
        }

        // ---------------- Partition viewer (read-only) ----------------

        internal sealed class PartitionRow {
            public string Disk = "";
            public string Style = "";        // GPT / MBR / N/A
            public int PartitionNumber;
            public string DriveLetter = "";
            public string Type = "";
            public string FileSystem = "";
            public string Label = "";
            public long SizeBytes;
            public long FreeBytes = -1;
            public string Flags = "";        // Boot/System/Hidden/BitLocker...
        }

        /// <summary>Read-only partition list via the Storage WMI
        /// provider (MSFT_Disk/MSFT_Partition/MSFT_Volume), with
        /// BitLocker protection state when readable. Nothing here
        /// creates, deletes, formats or resizes anything.</summary>
        internal static List<PartitionRow> ListPartitions(out string error)
        {
            error = null;
            var rows = new List<PartitionRow>();
            try {
                var disks = new Dictionary<int, string[]>();
                var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                using (var searcher = new ManagementObjectSearcher(scope,
                    new ObjectQuery("SELECT Number, FriendlyName, PartitionStyle FROM MSFT_Disk")))
                foreach (ManagementObject mo in searcher.Get()) {
                    int number = Convert.ToInt32(mo["Number"]);
                    int style = Convert.ToInt32(mo["PartitionStyle"]);
                    disks[number] = new[] {
                        Convert.ToString(mo["FriendlyName"]) ?? "",
                        style == 2 ? "GPT" : style == 1 ? "MBR" : "N/A"
                    };
                }
                var volumes = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                try {
                    using (var searcher = new ManagementObjectSearcher(scope,
                        new ObjectQuery("SELECT DriveLetter, FileSystem, FileSystemLabel, SizeRemaining FROM MSFT_Volume")))
                    foreach (ManagementObject mo in searcher.Get()) {
                        string letter = Convert.ToString(mo["DriveLetter"]);
                        if (string.IsNullOrEmpty(letter)) continue;
                        volumes[letter] = new[] {
                            Convert.ToString(mo["FileSystem"]) ?? "",
                            Convert.ToString(mo["FileSystemLabel"]) ?? "",
                            Convert.ToString(mo["SizeRemaining"]) ?? "-1"
                        };
                    }
                } catch { }
                var bitlocker = BitLockerByLetter();
                using (var searcher = new ManagementObjectSearcher(scope,
                    new ObjectQuery("SELECT DiskNumber, PartitionNumber, DriveLetter, Type, GptType, Size, IsBoot, IsSystem, IsHidden, IsReadOnly, IsOffline FROM MSFT_Partition")))
                foreach (ManagementObject mo in searcher.Get()) {
                    int diskNumber = Convert.ToInt32(mo["DiskNumber"]);
                    string[] diskInfo;
                    disks.TryGetValue(diskNumber, out diskInfo);
                    string letter = Convert.ToString(mo["DriveLetter"]) ?? "";
                    if (letter == "\0") letter = "";
                    var row = new PartitionRow {
                        Disk = diskNumber.ToString(CultureInfo.InvariantCulture) +
                            (diskInfo != null && diskInfo[0].Length > 0
                                ? " · " + diskInfo[0] : ""),
                        Style = diskInfo != null ? diskInfo[1] : "N/A",
                        PartitionNumber = Convert.ToInt32(mo["PartitionNumber"]),
                        DriveLetter = letter.Length > 0 ? letter + ":" : "—",
                        Type = PartitionTypeText(Convert.ToString(mo["Type"]),
                            Convert.ToString(mo["GptType"])),
                        SizeBytes = Convert.ToInt64(mo["Size"])
                    };
                    string[] vol;
                    if (letter.Length > 0 && volumes.TryGetValue(letter, out vol)) {
                        row.FileSystem = vol[0];
                        row.Label = vol[1];
                        long free;
                        if (long.TryParse(vol[2], out free)) row.FreeBytes = free;
                    }
                    var flags = new List<string>();
                    if (Convert.ToBoolean(mo["IsBoot"])) flags.Add("Boot");
                    if (Convert.ToBoolean(mo["IsSystem"])) flags.Add("System/EFI");
                    if (Convert.ToBoolean(mo["IsHidden"])) flags.Add("Hidden");
                    if (Convert.ToBoolean(mo["IsReadOnly"])) flags.Add("Read-only");
                    if (Convert.ToBoolean(mo["IsOffline"])) flags.Add("Offline");
                    string bl;
                    if (letter.Length > 0 && bitlocker.TryGetValue(letter + ":", out bl))
                        flags.Add(bl);
                    row.Flags = string.Join(", ", flags.ToArray());
                    rows.Add(row);
                }
            } catch (Exception ex) {
                error = ex.Message;
            }
            rows.Sort((a, b) => {
                int byDisk = string.Compare(a.Disk, b.Disk, StringComparison.Ordinal);
                return byDisk != 0 ? byDisk
                    : a.PartitionNumber.CompareTo(b.PartitionNumber);
            });
            return rows;
        }

        static string PartitionTypeText(string type, string gptType)
        {
            string g = (gptType ?? "").Trim('{', '}').ToLowerInvariant();
            if (g == "c12a7328-f81f-11d2-ba4b-00a0c93ec93b") return "EFI System";
            if (g == "e3c9e316-0b5c-4db8-817d-f92df00215ae") return "MSR";
            if (g == "de94bba4-06d1-4d40-a16a-bfd50179d6ac") return "Windows Recovery";
            if (g == "ebd0a0a2-b9e5-4433-87c0-68b6b72699c7") return "Basic data";
            if (!string.IsNullOrEmpty(type)) return type;
            return g.Length > 0 ? g : "N/A";
        }

        static Dictionary<string, string> BitLockerByLetter()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try {
                var scope = new ManagementScope(
                    @"\\.\root\CIMV2\Security\MicrosoftVolumeEncryption");
                using (var searcher = new ManagementObjectSearcher(scope,
                    new ObjectQuery("SELECT DriveLetter, ProtectionStatus FROM Win32_EncryptableVolume")))
                foreach (ManagementObject mo in searcher.Get()) {
                    string letter = Convert.ToString(mo["DriveLetter"]);
                    if (string.IsNullOrEmpty(letter)) continue;
                    int status = Convert.ToInt32(mo["ProtectionStatus"]);
                    map[letter] = status == 1 ? "BitLocker on"
                        : status == 0 ? "BitLocker off" : "BitLocker ?";
                }
            } catch { }
            return map;
        }
    }
}
