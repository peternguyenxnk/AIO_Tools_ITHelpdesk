using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// Streaming file hashes and duplicate detection for the Utilities
    /// "Hash &amp; Duplicates" tool. Read-only: nothing here deletes,
    /// moves or modifies files. Reparse points are never followed.
    /// </summary>
    internal static class FileHashHelper {
        internal sealed class HashResult {
            internal string Sha256;
            internal string Sha1;
            internal string Md5;
            internal long Size;
        }

        internal sealed class DuplicateGroup {
            internal string Sha256;
            internal long Size;
            internal readonly List<string> Files = new List<string>();
            internal long Reclaimable { get { return Size * (Files.Count - 1); } }
        }

        internal sealed class DuplicateScanResult {
            internal readonly List<DuplicateGroup> Groups = new List<DuplicateGroup>();
            internal int FilesSeen;
            internal int FilesHashed;
            internal int Errors;
            internal long ReclaimableBytes;
        }

        static string Hex(byte[] bytes)
        {
            StringBuilder sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        // One streaming pass computes SHA-256 + SHA-1 + MD5, so large
        // files are read once. Locked files are opened with shared
        // access; a file that still cannot be read throws honestly.
        internal static HashResult ComputeHashes(string path, CancellationToken token,
            Action<long> progress)
        {
            using (SHA256 sha256 = SHA256.Create())
            using (SHA1 sha1 = SHA1.Create())
            using (MD5 md5 = MD5.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 1024 * 1024, FileOptions.SequentialScan))
            {
                byte[] buffer = new byte[1024 * 1024];
                long total = 0;
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    sha256.TransformBlock(buffer, 0, read, null, 0);
                    sha1.TransformBlock(buffer, 0, read, null, 0);
                    md5.TransformBlock(buffer, 0, read, null, 0);
                    total += read;
                    if (progress != null) progress(total);
                }
                sha256.TransformFinalBlock(new byte[0], 0, 0);
                sha1.TransformFinalBlock(new byte[0], 0, 0);
                md5.TransformFinalBlock(new byte[0], 0, 0);
                return new HashResult {
                    Sha256 = Hex(sha256.Hash),
                    Sha1 = Hex(sha1.Hash),
                    Md5 = Hex(md5.Hash),
                    Size = total
                };
            }
        }

        internal static string ComputeSha256(string path, CancellationToken token)
        {
            using (SHA256 sha256 = SHA256.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 1024 * 1024, FileOptions.SequentialScan))
            {
                byte[] buffer = new byte[1024 * 1024];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    token.ThrowIfCancellationRequested();
                    sha256.TransformBlock(buffer, 0, read, null, 0);
                }
                sha256.TransformFinalBlock(new byte[0], 0, 0);
                return Hex(sha256.Hash);
            }
        }

        // Size first (cheap), SHA-256 only for same-size candidates.
        // Empty files are ignored (all identical, nothing to reclaim).
        internal static DuplicateScanResult FindDuplicates(string root, CancellationToken token,
            Action<string> progress)
        {
            DuplicateScanResult result = new DuplicateScanResult();
            Dictionary<long, List<string>> bySize = new Dictionary<long, List<string>>();
            Stack<string> pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string dir = pending.Pop();
                string[] files;
                string[] dirs;
                try
                {
                    files = Directory.GetFiles(dir);
                    dirs = Directory.GetDirectories(dir);
                }
                catch { result.Errors++; continue; }
                foreach (string sub in dirs)
                {
                    try
                    {
                        if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                    }
                    catch { result.Errors++; continue; }
                    pending.Push(sub);
                }
                foreach (string file in files)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        FileInfo info = new FileInfo(file);
                        if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        result.FilesSeen++;
                        if (info.Length == 0) continue;
                        List<string> list;
                        if (!bySize.TryGetValue(info.Length, out list))
                        {
                            list = new List<string>();
                            bySize[info.Length] = list;
                        }
                        list.Add(file);
                    }
                    catch { result.Errors++; }
                }
                if (progress != null)
                    progress(result.FilesSeen.ToString("N0") + " files scanned...");
            }

            Dictionary<string, DuplicateGroup> byHash =
                new Dictionary<string, DuplicateGroup>(StringComparer.Ordinal);
            foreach (KeyValuePair<long, List<string>> pair in bySize)
            {
                if (pair.Value.Count < 2) continue;
                foreach (string file in pair.Value)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        string hash = ComputeSha256(file, token);
                        result.FilesHashed++;
                        string key = pair.Key + ":" + hash;
                        DuplicateGroup group;
                        if (!byHash.TryGetValue(key, out group))
                        {
                            group = new DuplicateGroup { Sha256 = hash, Size = pair.Key };
                            byHash[key] = group;
                        }
                        group.Files.Add(file);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { result.Errors++; }
                    if (progress != null)
                        progress(result.FilesHashed.ToString("N0") + " candidate files hashed...");
                }
            }

            foreach (DuplicateGroup group in byHash.Values)
            {
                if (group.Files.Count < 2) continue;
                group.Files.Sort(StringComparer.OrdinalIgnoreCase);
                result.Groups.Add(group);
                result.ReclaimableBytes += group.Reclaimable;
            }
            result.Groups.Sort((a, b) => b.Reclaimable.CompareTo(a.Reclaimable));
            return result;
        }
    }
}
