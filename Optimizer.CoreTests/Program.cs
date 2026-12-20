using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Optimizer.CoreTests {
    /// <summary>
    /// Deterministic core tests for the pure-logic helpers: PdfEngine
    /// merge/page operations on generated PDFs, FileHashHelper hashing
    /// and duplicate detection, SnapshotDiffHelper diffing, and
    /// ReportRedactionHelper masking.
    ///
    /// No test framework and no extra packages: this console harness is
    /// part of the solution and runs as a post-build step of its own
    /// project (see the RunCoreTests target in the csproj), so the
    /// existing solution build in CI executes it and a failing test
    /// fails the build. Tests use only a fresh temp folder: no network,
    /// no admin rights, no user profile data. Exit code 0 = all pass.
    /// </summary>
    internal static class Program {
        static int passed;
        static int failed;
        static string root;

        static int Main()
        {
            root = Path.Combine(Path.GetTempPath(),
                "OptimizerCoreTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                Run("PdfEngine.ParsePages ranges and order", TestParsePages);
                Run("PdfEngine.ParsePages rejects invalid input", TestParsePagesInvalid);
                Run("PdfEngine.MergePdfs merges in order, originals untouched", TestMerge);
                Run("PdfEngine.MergePdfs rejects bad inputs", TestMergeInvalid);
                Run("PdfEngine.ExtractPages selects pages", TestExtract);
                Run("PdfEngine.ReorderPages reorders pages", TestReorder);
                Run("PdfEngine.DeletePages removes pages", TestDelete);
                Run("PdfEngine.DeletePages refuses to delete every page", TestDeleteAll);
                Run("PdfEngine.SplitPdf one file per page", TestSplitPerPage);
                Run("PdfEngine.SplitPdf by ranges", TestSplitRanges);
                Run("PdfEngine.RotatePages rotates selected pages", TestRotate);
                Run("PdfEngine.RotatePages rejects invalid angle", TestRotateInvalid);
                Run("PdfEngine metadata edit and read round-trip", TestMetadata);
                Run("PdfEngine protect/unlock input validation", TestProtectUnlock);
                Run("FileHashHelper known hash vectors", TestHashVectors);
                Run("FileHashHelper empty file and large file streaming", TestHashStreaming);
                Run("FileHashHelper missing file and cancellation", TestHashErrors);
                Run("FileHashHelper duplicate detection", TestDuplicates);
                Run("SnapshotDiffHelper added/removed/changed", TestSnapshotDiff);
                Run("SnapshotDiffHelper identical and null snapshots", TestSnapshotDiffEmpty);
                Run("SnapshotDiffHelper text and HTML rendering", TestSnapshotDiffRender);
                Run("ReportRedactionHelper masks IPs", TestRedactIps);
                Run("ReportRedactionHelper masks Wi-Fi values", TestRedactWifi);
                Run("ReportRedactionHelper masks serials and MACs", TestRedactSerials);
                Run("ReportRedactionHelper masks usernames and paths", TestRedactUsernames);
                Run("ReportRedactionHelper toggles and defaults", TestRedactToggles);
                Run("ReportRedactionHelper leaves plain text alone", TestRedactPlainText);
                Run("RecoveryDiskHelper parses Recycle Bin $I v1/v2", TestRecycleInfoParse);
                Run("RecoveryDiskHelper rejects malformed $I", TestRecycleInfoInvalid);
                Run("RecoveryDiskHelper shadow path guard", TestShadowPathGuard);
                Run("RecoveryDiskHelper unique restore names", TestUniqueFileName);
                Run("RecoveryDiskHelper benchmark limits and math", TestBenchmarkLimits);
                Run("PortableAppsCatalog official link entries", TestOfficialLinkCatalog);
            }
            finally
            {
                try { Directory.Delete(root, true); }
                catch { /* best-effort temp cleanup */ }
            }

            Console.WriteLine("Core tests: " + passed + " passed, " +
                              failed + " failed.");
            return failed == 0 ? 0 : 1;
        }

        static void Run(string name, Action test)
        {
            try
            {
                test();
                passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                failed++;
                Console.WriteLine("[FAIL] " + name + ": " +
                                  ex.GetType().Name + ": " + ex.Message);
            }
        }

        // ------------------------------------------------------ assertions

        static void True(bool condition, string what)
        {
            if (!condition) throw new Exception("Expected true: " + what);
        }

        static void Equal<T>(T expected, T actual, string what)
        {
            if (!object.Equals(expected, actual))
                throw new Exception(what + ": expected <" + expected +
                                    "> but got <" + actual + ">");
        }

        static void SeqEqual(int[] expected, IList<int> actual, string what)
        {
            Equal(expected.Length, actual.Count, what + " count");
            for (int i = 0; i < expected.Length; i++)
                Equal(expected[i], actual[i], what + "[" + i + "]");
        }

        static void Contains(string text, string needle, string what)
        {
            True(text != null && text.IndexOf(needle, StringComparison.Ordinal) >= 0,
                what + " contains <" + needle + "> (actual: " + text + ")");
        }

        static void NotContains(string text, string needle, string what)
        {
            True(text == null || text.IndexOf(needle, StringComparison.Ordinal) < 0,
                what + " must not contain <" + needle + "> (actual: " + text + ")");
        }

        static void Throws<T>(Action action, string what) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new Exception(what + ": expected " + typeof(T).Name);
        }

        // ------------------------------------------------------ PDF helpers

        static string Sub(string name)
        {
            string dir = Path.Combine(root, name);
            Directory.CreateDirectory(dir);
            return dir;
        }

        // Pages get distinct widths so page identity and order can be
        // verified after an operation without needing fonts or text.
        static string MakePdf(string dir, string fileName, string title,
            params int[] pageWidths)
        {
            string path = Path.Combine(dir, fileName);
            using (PdfDocument doc = new PdfDocument())
            {
                doc.Info.Title = title;
                foreach (int width in pageWidths)
                {
                    PdfPage page = doc.AddPage();
                    page.Width = XUnit.FromPoint(width);
                    page.Height = XUnit.FromPoint(800);
                }
                doc.Save(path);
            }
            return path;
        }

        static List<int> PageWidths(string path)
        {
            List<int> widths = new List<int>();
            using (PdfDocument doc = PdfReader.Open(path, PdfDocumentOpenMode.Import))
            {
                foreach (PdfPage page in doc.Pages)
                    widths.Add((int)Math.Round(page.Width.Point));
            }
            return widths;
        }

        static List<int> PageRotations(string path)
        {
            List<int> rotations = new List<int>();
            using (PdfDocument doc = PdfReader.Open(path, PdfDocumentOpenMode.Import))
            {
                foreach (PdfPage page in doc.Pages)
                    rotations.Add(page.Rotate);
            }
            return rotations;
        }

        static void NoError(string error, string what)
        {
            True(error == null, what + " error is null (actual: " + error + ")");
        }

        // ------------------------------------------------------ PdfEngine

        static void TestParsePages()
        {
            List<int> pages;
            NoError(PdfEngine.ParsePages("1-3,5", 6, out pages), "ParsePages 1-3,5");
            SeqEqual(new[] { 0, 1, 2, 4 }, pages, "1-3,5");

            NoError(PdfEngine.ParsePages("3-1", 6, out pages), "ParsePages 3-1");
            SeqEqual(new[] { 2, 1, 0 }, pages, "3-1 reverse range");

            NoError(PdfEngine.ParsePages("4-", 6, out pages), "ParsePages 4-");
            SeqEqual(new[] { 3, 4, 5 }, pages, "4- open end");

            NoError(PdfEngine.ParsePages("-2", 6, out pages), "ParsePages -2");
            SeqEqual(new[] { 0, 1 }, pages, "-2 open start");

            NoError(PdfEngine.ParsePages(" 2 , 2 ", 6, out pages), "ParsePages repeats");
            SeqEqual(new[] { 1, 1 }, pages, "repeats kept");
        }

        static void TestParsePagesInvalid()
        {
            List<int> pages;
            True(PdfEngine.ParsePages("", 6, out pages) != null, "empty expression");
            True(PdfEngine.ParsePages(null, 6, out pages) != null, "null expression");
            True(PdfEngine.ParsePages("0", 6, out pages) != null, "page 0");
            True(PdfEngine.ParsePages("7", 6, out pages) != null, "page past end");
            True(PdfEngine.ParsePages("x", 6, out pages) != null, "not a number");
            True(PdfEngine.ParsePages("1,,2", 6, out pages) != null, "empty item");
            True(PdfEngine.ParsePages("1", 0, out pages) != null, "no pages in PDF");
        }

        static void TestMerge()
        {
            string dir = Sub("merge");
            string a = MakePdf(dir, "a.pdf", "A", 300, 310);
            string b = MakePdf(dir, "b.pdf", "B", 320, 330, 340);
            string hashA = FileHashHelper.ComputeSha256(a, CancellationToken.None);
            string hashB = FileHashHelper.ComputeSha256(b, CancellationToken.None);

            string output = Path.Combine(dir, "merged.pdf");
            PdfEngine.MergeResult result = PdfEngine.MergePdfs(
                new List<string> { a, b }, output, CancellationToken.None, null);

            NoError(result.Error, "MergePdfs");
            Equal(2, result.InputFiles, "merged input count");
            Equal(5, result.Pages, "merged page count");
            SeqEqual(new[] { 300, 310, 320, 330, 340 },
                PageWidths(output), "merged page order");
            Equal(hashA, FileHashHelper.ComputeSha256(a, CancellationToken.None),
                "first original unchanged");
            Equal(hashB, FileHashHelper.ComputeSha256(b, CancellationToken.None),
                "second original unchanged");
        }

        static void TestMergeInvalid()
        {
            string dir = Sub("merge-invalid");
            string a = MakePdf(dir, "a.pdf", "A", 300);
            string output = Path.Combine(dir, "out.pdf");

            PdfEngine.MergeResult single = PdfEngine.MergePdfs(
                new List<string> { a }, output, CancellationToken.None, null);
            True(single.Error != null, "single input rejected");
            True(!File.Exists(output), "no output for single input");

            PdfEngine.MergeResult missing = PdfEngine.MergePdfs(
                new List<string> { a, Path.Combine(dir, "nope.pdf") },
                output, CancellationToken.None, null);
            True(missing.Error != null, "missing input rejected");
            True(!File.Exists(output), "no output for missing input");

            File.WriteAllText(output, "keep me");
            string b = MakePdf(dir, "b.pdf", "B", 310);
            PdfEngine.MergeResult exists = PdfEngine.MergePdfs(
                new List<string> { a, b }, output, CancellationToken.None, null);
            True(exists.Error != null, "existing output rejected");
            Equal("keep me", File.ReadAllText(output), "existing output untouched");
        }

        static void TestExtract()
        {
            string dir = Sub("extract");
            string input = MakePdf(dir, "in.pdf", "In", 300, 310, 320, 330, 340);
            string output = Path.Combine(dir, "out.pdf");
            PdfEngine.PageResult result = PdfEngine.ExtractPages(
                input, output, "2,4", CancellationToken.None, null);
            NoError(result.Error, "ExtractPages");
            Equal(2, result.Pages, "extracted page count");
            SeqEqual(new[] { 310, 330 }, PageWidths(output), "extracted pages");
        }

        static void TestReorder()
        {
            string dir = Sub("reorder");
            string input = MakePdf(dir, "in.pdf", "In", 300, 310, 320);
            string output = Path.Combine(dir, "out.pdf");
            PdfEngine.PageResult result = PdfEngine.ReorderPages(
                input, output, "3,1,2", CancellationToken.None, null);
            NoError(result.Error, "ReorderPages");
            SeqEqual(new[] { 320, 300, 310 }, PageWidths(output), "reordered pages");
        }

        static void TestDelete()
        {
            string dir = Sub("delete");
            string input = MakePdf(dir, "in.pdf", "In", 300, 310, 320, 330, 340);
            string output = Path.Combine(dir, "out.pdf");
            PdfEngine.PageResult result = PdfEngine.DeletePages(
                input, output, "2,4", CancellationToken.None, null);
            NoError(result.Error, "DeletePages");
            Equal(3, result.Pages, "remaining page count");
            SeqEqual(new[] { 300, 320, 340 }, PageWidths(output), "remaining pages");
        }

        static void TestDeleteAll()
        {
            string dir = Sub("delete-all");
            string input = MakePdf(dir, "in.pdf", "In", 300, 310);
            string output = Path.Combine(dir, "out.pdf");
            PdfEngine.PageResult result = PdfEngine.DeletePages(
                input, output, "1-2", CancellationToken.None, null);
            True(result.Error != null, "deleting every page rejected");
            True(!File.Exists(output), "no output when deleting every page");
        }

        static void TestSplitPerPage()
        {
            string dir = Sub("split-per-page");
            string input = MakePdf(dir, "in.pdf", "In", 300, 310, 320);
            string outDir = Sub("split-per-page-out");
            PdfEngine.PageResult result = PdfEngine.SplitPdf(
                input, outDir, "", CancellationToken.None, null);
            NoError(result.Error, "SplitPdf per page");
            Equal(3, result.OutputPaths.Count, "split file count");
            Equal(3, result.Pages, "split total pages");
            int[] expected = { 300, 310, 320 };
            for (int i = 0; i < expected.Length; i++)
                SeqEqual(new[] { expected[i] },
                    PageWidths(result.OutputPaths[i]), "split part " + (i + 1));
        }

        static void TestSplitRanges()
        {
            string dir = Sub("split-ranges");
            string input = MakePdf(dir, "in.pdf", "In", 300, 310, 320, 330, 340);
            string outDir = Sub("split-ranges-out");
            PdfEngine.PageResult result = PdfEngine.SplitPdf(
                input, outDir, "1-2,4-5", CancellationToken.None, null);
            NoError(result.Error, "SplitPdf ranges");
            Equal(2, result.OutputPaths.Count, "split range file count");
            Equal(4, result.Pages, "split range total pages");
            SeqEqual(new[] { 300, 310 }, PageWidths(result.OutputPaths[0]),
                "first range pages");
            SeqEqual(new[] { 330, 340 }, PageWidths(result.OutputPaths[1]),
                "second range pages");
        }

        static void TestRotate()
        {
            string dir = Sub("rotate");
            string input = MakePdf(dir, "in.pdf", "In", 300, 310, 320);
            string output = Path.Combine(dir, "out.pdf");
            PdfEngine.PageResult result = PdfEngine.RotatePages(
                input, output, "2", 90, CancellationToken.None, null);
            NoError(result.Error, "RotatePages");
            SeqEqual(new[] { 0, 90, 0 }, PageRotations(output),
                "only selected page rotated");

            string allOutput = Path.Combine(dir, "all.pdf");
            PdfEngine.PageResult all = PdfEngine.RotatePages(
                input, allOutput, "", 180, CancellationToken.None, null);
            NoError(all.Error, "RotatePages all");
            SeqEqual(new[] { 180, 180, 180 }, PageRotations(allOutput),
                "empty expression rotates all pages");
        }

        static void TestRotateInvalid()
        {
            string dir = Sub("rotate-invalid");
            string input = MakePdf(dir, "in.pdf", "In", 300);
            string output = Path.Combine(dir, "out.pdf");
            PdfEngine.PageResult result = PdfEngine.RotatePages(
                input, output, "1", 45, CancellationToken.None, null);
            True(result.Error != null, "45 degrees rejected");
            True(!File.Exists(output), "no output for invalid rotation");
        }

        static void TestMetadata()
        {
            string dir = Sub("metadata");
            string input = MakePdf(dir, "in.pdf", "Original", 300, 310);
            string output = Path.Combine(dir, "out.pdf");
            PdfEngine.PdfMetadata edit = new PdfEngine.PdfMetadata
            {
                Title = "Core Test Title",
                Author = "Core Tests",
                Subject = "Metadata round-trip",
                Keywords = "alpha,beta"
            };
            PdfEngine.PageResult result = PdfEngine.EditMetadata(
                input, output, edit, CancellationToken.None, null);
            NoError(result.Error, "EditMetadata");

            PdfEngine.PdfMetadata read = PdfEngine.ReadMetadata(output);
            NoError(read.Error, "ReadMetadata");
            Equal(2, read.Pages, "metadata page count");
            Equal("Core Test Title", read.Title, "title round-trip");
            Equal("Core Tests", read.Author, "author round-trip");
            Equal("Metadata round-trip", read.Subject, "subject round-trip");
            Equal("alpha,beta", read.Keywords, "keywords round-trip");

            PdfEngine.PdfMetadata missing =
                PdfEngine.ReadMetadata(Path.Combine(dir, "nope.pdf"));
            True(missing.Error != null, "missing file metadata error reported");
        }

        static void TestProtectUnlock()
        {
            string dir = Sub("protect");
            string input = MakePdf(dir, "in.pdf", "Secret", 300, 310);

            string noPasswordPath = Path.Combine(dir, "nopassword.pdf");
            PdfEngine.PageResult noPassword = PdfEngine.ProtectPdf(
                input, noPasswordPath, new PdfEngine.ProtectOptions(),
                CancellationToken.None, null);
            True(noPassword.Error != null, "protect without passwords rejected");
            True(!File.Exists(noPasswordPath),
                "no output when protect has no passwords");

            string unlockedPath = Path.Combine(dir, "unlocked.pdf");
            PdfEngine.PageResult emptyPassword = PdfEngine.UnlockPdf(
                input, unlockedPath, "",
                CancellationToken.None, null);
            True(emptyPassword.Error != null, "unlock without password rejected");
            True(!File.Exists(unlockedPath),
                "no output when unlock has no password");

            PdfEngine.PageResult missing = PdfEngine.UnlockPdf(
                Path.Combine(dir, "nope.pdf"), unlockedPath, "whatever",
                CancellationToken.None, null);
            True(missing.Error != null, "unlock of missing file rejected");
        }

        // ------------------------------------------------------ FileHashHelper

        static string WriteBytes(string dir, string name, byte[] bytes)
        {
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        static void TestHashVectors()
        {
            string dir = Sub("hash-vectors");
            string path = WriteBytes(dir, "abc.bin",
                Encoding.ASCII.GetBytes("abc"));
            FileHashHelper.HashResult result = FileHashHelper.ComputeHashes(
                path, CancellationToken.None, null);
            Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
                result.Sha256, "SHA-256 of abc");
            Equal("a9993e364706816aba3e25717850c26c9cd0d89d",
                result.Sha1, "SHA-1 of abc");
            Equal("900150983cd24fb0d6963f7d28e17f72",
                result.Md5, "MD5 of abc");
            Equal(3L, result.Size, "size of abc");
            Equal(result.Sha256,
                FileHashHelper.ComputeSha256(path, CancellationToken.None),
                "ComputeSha256 agrees with ComputeHashes");
        }

        static void TestHashStreaming()
        {
            string dir = Sub("hash-streaming");
            string empty = WriteBytes(dir, "empty.bin", new byte[0]);
            FileHashHelper.HashResult emptyResult = FileHashHelper.ComputeHashes(
                empty, CancellationToken.None, null);
            Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855",
                emptyResult.Sha256, "SHA-256 of empty file");
            Equal(0L, emptyResult.Size, "empty file size");

            // Larger than the 1 MB streaming buffer, deterministic bytes.
            byte[] data = new byte[2500000];
            for (int i = 0; i < data.Length; i++) data[i] = (byte)(i % 251);
            string big = WriteBytes(dir, "big.bin", data);
            string expected;
            using (SHA256 sha = SHA256.Create())
            {
                StringBuilder sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(data))
                    sb.Append(b.ToString("x2"));
                expected = sb.ToString();
            }
            FileHashHelper.HashResult bigResult = FileHashHelper.ComputeHashes(
                big, CancellationToken.None, null);
            Equal(expected, bigResult.Sha256, "streamed SHA-256 matches one-shot");
            Equal(2500000L, bigResult.Size, "streamed size");
        }

        static void TestHashErrors()
        {
            string dir = Sub("hash-errors");
            Throws<FileNotFoundException>(
                delegate
                {
                    FileHashHelper.ComputeHashes(
                        Path.Combine(dir, "nope.bin"),
                        CancellationToken.None, null);
                },
                "missing file throws");

            string path = WriteBytes(dir, "data.bin",
                Encoding.ASCII.GetBytes("some data"));
            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                cts.Cancel();
                Throws<OperationCanceledException>(
                    delegate
                    {
                        FileHashHelper.ComputeHashes(path, cts.Token, null);
                    },
                    "cancelled token throws");
            }
        }

        static void TestDuplicates()
        {
            string dir = Sub("duplicates");
            string sub = Path.Combine(dir, "sub");
            Directory.CreateDirectory(sub);
            byte[] dupContent = new byte[1000];
            byte[] otherContent = new byte[1000];
            for (int i = 0; i < dupContent.Length; i++)
            {
                dupContent[i] = (byte)(i % 97);
                otherContent[i] = (byte)(255 - (i % 97));
            }
            WriteBytes(dir, "dup1.bin", dupContent);
            WriteBytes(sub, "dup2.bin", dupContent);
            WriteBytes(dir, "unique-same-size.bin", otherContent);
            WriteBytes(dir, "empty1.bin", new byte[0]);
            WriteBytes(dir, "empty2.bin", new byte[0]);
            WriteBytes(dir, "small.txt", Encoding.ASCII.GetBytes("small"));

            FileHashHelper.DuplicateScanResult result =
                FileHashHelper.FindDuplicates(dir, CancellationToken.None, null);
            Equal(6, result.FilesSeen, "files seen");
            Equal(3, result.FilesHashed, "only same-size candidates hashed");
            Equal(0, result.Errors, "scan errors");
            Equal(1, result.Groups.Count, "one duplicate group");
            Equal(2, result.Groups[0].Files.Count, "group file count");
            Equal(1000L, result.Groups[0].Size, "group size");
            Equal(1000L, result.ReclaimableBytes, "reclaimable bytes");
        }

        // ------------------------------------------------------ SnapshotDiffHelper

        static SnapshotDiffHelper.Snapshot MakeSnapshot(string name,
            Dictionary<string, Dictionary<string, string>> groups)
        {
            return new SnapshotDiffHelper.Snapshot
            {
                Name = name,
                CreatedLocal = "2026-01-01 00:00:00",
                Groups = groups
            };
        }

        static Dictionary<string, string> Group(params string[] keyValues)
        {
            Dictionary<string, string> group = new Dictionary<string, string>();
            for (int i = 0; i < keyValues.Length; i += 2)
                group[keyValues[i]] = keyValues[i + 1];
            return group;
        }

        static SnapshotDiffHelper.DiffLine FindLine(
            List<SnapshotDiffHelper.DiffLine> lines, string category, string key)
        {
            foreach (SnapshotDiffHelper.DiffLine line in lines)
            {
                if (line.Category == category && line.Key == key)
                    return line;
            }
            throw new Exception("Diff line not found: " + category + "/" + key);
        }

        static void TestSnapshotDiff()
        {
            SnapshotDiffHelper.Snapshot before = MakeSnapshot("Before",
                new Dictionary<string, Dictionary<string, string>>
                {
                    { "Services", Group("wuauserv", "Running", "BITS", "Stopped") },
                    { "Health", Group("Score", "90") }
                });
            SnapshotDiffHelper.Snapshot after = MakeSnapshot("After",
                new Dictionary<string, Dictionary<string, string>>
                {
                    { "Services", Group("wuauserv", "Stopped", "Spooler", "Running") },
                    { "Health", Group("Score", "90") },
                    { "Network", Group("Ethernet", "up") }
                });

            List<SnapshotDiffHelper.DiffLine> lines =
                SnapshotDiffHelper.Diff(before, after);
            Equal(4, lines.Count, "diff line count");
            Equal("Network", lines[0].Category,
                "categories sorted alphabetically");

            SnapshotDiffHelper.DiffLine changed =
                FindLine(lines, "Services", "wuauserv");
            Equal("Changed", changed.Kind, "changed kind");
            Equal("Running", changed.Before, "changed before value");
            Equal("Stopped", changed.After, "changed after value");

            SnapshotDiffHelper.DiffLine removed =
                FindLine(lines, "Services", "BITS");
            Equal("Removed", removed.Kind, "removed kind");
            Equal("Stopped", removed.Before, "removed before value");
            Equal("-", removed.After, "removed after placeholder");

            SnapshotDiffHelper.DiffLine added =
                FindLine(lines, "Services", "Spooler");
            Equal("Added", added.Kind, "added kind");
            Equal("-", added.Before, "added before placeholder");
            Equal("Running", added.After, "added after value");

            SnapshotDiffHelper.DiffLine newCategory =
                FindLine(lines, "Network", "Ethernet");
            Equal("Added", newCategory.Kind, "new category entries are added");
        }

        static void TestSnapshotDiffEmpty()
        {
            Dictionary<string, Dictionary<string, string>> groups =
                new Dictionary<string, Dictionary<string, string>>
                {
                    { "Health", Group("Score", "90") }
                };
            SnapshotDiffHelper.Snapshot a = MakeSnapshot("A", groups);
            SnapshotDiffHelper.Snapshot b = MakeSnapshot("B",
                new Dictionary<string, Dictionary<string, string>>
                {
                    { "Health", Group("Score", "90") }
                });
            Equal(0, SnapshotDiffHelper.Diff(a, b).Count,
                "identical snapshots have no diff");
            Equal(0, SnapshotDiffHelper.Diff(null, b).Count,
                "null before snapshot");
            Equal(0, SnapshotDiffHelper.Diff(a, null).Count,
                "null after snapshot");
        }

        static void TestSnapshotDiffRender()
        {
            SnapshotDiffHelper.Snapshot before = MakeSnapshot("Before",
                new Dictionary<string, Dictionary<string, string>>
                {
                    { "Services", Group("wuauserv", "Running") }
                });
            SnapshotDiffHelper.Snapshot after = MakeSnapshot("After",
                new Dictionary<string, Dictionary<string, string>>
                {
                    { "Services", Group("wuauserv", "<b>Stopped</b> & gone") }
                });
            List<SnapshotDiffHelper.DiffLine> lines =
                SnapshotDiffHelper.Diff(before, after);

            string text = SnapshotDiffHelper.DiffText(before, after, lines);
            Contains(text, "Differences: 1", "diff text count");
            Contains(text, "[Changed] wuauserv: Running  ->  <b>Stopped</b> & gone",
                "diff text line");

            string noDiff = SnapshotDiffHelper.DiffText(before, before,
                SnapshotDiffHelper.Diff(before, before));
            Contains(noDiff, "No differences", "diff text empty state");

            string html = SnapshotDiffHelper.DiffHtml(before, after, lines);
            Contains(html, "&lt;b&gt;Stopped&lt;/b&gt; &amp; gone",
                "diff HTML escapes values");
            NotContains(html, "<b>Stopped</b>", "diff HTML has no raw markup");
        }

        // ------------------------------------------------------ ReportRedactionHelper

        static string RedactAll(string text)
        {
            return ReportRedactionHelper.Redact(text,
                new ReportRedactionOptions());
        }

        static void TestRedactIps()
        {
            string result = RedactAll(
                "Server 192.168.10.25, DNS 8.8.8.8, " +
                "v6 2001:0db8:85a3:0000:0000:8a2e:0370:7334, link fe80::1ff:fe23:4567");
            NotContains(result, "192.168.10.25", "IPv4 masked");
            NotContains(result, "8.8.8.8", "DNS IPv4 masked");
            NotContains(result, "2001:0db8", "IPv6 masked");
            NotContains(result, "fe80", "compressed IPv6 masked");
            Contains(result, "[IP redacted]", "IP placeholder present");
        }

        static void TestRedactWifi()
        {
            string result = RedactAll(
                "SSID: HomeNet5G\nWi-Fi password: secret123\npassword: hunter2");
            NotContains(result, "HomeNet5G", "SSID masked");
            NotContains(result, "secret123", "Wi-Fi password masked");
            NotContains(result, "hunter2", "generic password masked");
            Contains(result, "[Wi-Fi redacted]", "Wi-Fi placeholder present");
            Contains(result, "[redacted]", "password placeholder present");
        }

        static void TestRedactSerials()
        {
            string result = RedactAll(
                "Serial Number: ABC12345\nMAC 00:1A:2B:3C:4D:5E");
            NotContains(result, "ABC12345", "serial masked");
            NotContains(result, "00:1A:2B:3C:4D:5E", "MAC masked");
            Contains(result, "[serial redacted]", "serial placeholder present");
            Contains(result, "[MAC redacted]", "MAC placeholder present");
        }

        static void TestRedactUsernames()
        {
            string path = RedactAll(@"Profile C:\Users\alice\Documents\report.txt");
            NotContains(path, "alice", "profile path username masked");
            Contains(path, @"C:\Users\[user redacted]\Documents",
                "profile path placeholder");

            string domain = RedactAll("Operator CONTOSO\\jdoe signed in");
            NotContains(domain, "jdoe", "domain user masked");
            NotContains(domain, "CONTOSO", "domain name masked");
            Contains(domain, "[user redacted]", "user placeholder present");
        }

        static void TestRedactToggles()
        {
            ReportRedactionOptions defaults = new ReportRedactionOptions();
            True(defaults.MaskIpAddresses, "IP masking on by default");
            True(defaults.MaskUsernames, "username masking on by default");
            True(defaults.MaskWifi, "Wi-Fi masking on by default");
            True(defaults.MaskSerials, "serial masking on by default");
            Contains(defaults.Describe(), "IPs masked", "describe defaults");

            ReportRedactionOptions ipShown = new ReportRedactionOptions
            {
                MaskIpAddresses = false
            };
            Contains(ReportRedactionHelper.Redact("Server 192.168.10.25", ipShown),
                "192.168.10.25", "IP shown when toggle off");
            Contains(ipShown.Describe(), "IPs shown", "describe toggle off");

            ReportRedactionOptions allOff = new ReportRedactionOptions
            {
                MaskIpAddresses = false,
                MaskUsernames = false,
                MaskWifi = false,
                MaskSerials = false
            };
            string original = "Server 192.168.10.25 SSID: HomeNet5G";
            Equal(original, ReportRedactionHelper.Redact(original, allOff),
                "all toggles off leaves text unchanged");

            Equal(string.Empty,
                ReportRedactionHelper.Redact(null, defaults), "null text");
            Equal("plain",
                ReportRedactionHelper.Redact("plain", null), "null options");
        }

        static void TestRedactPlainText()
        {
            string original = "Build finished with 3 warnings in 12 seconds.";
            Equal(original, RedactAll(original),
                "non-sensitive text unchanged");
        }

        // ------------------------------------------------------ RecoveryDiskHelper

        static byte[] RecycleInfoBytes(long version, long size, string path)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(ms))
            {
                writer.Write(version);
                writer.Write(size);
                writer.Write(DateTime.UtcNow.ToFileTimeUtc());
                if (version == 2) writer.Write(path.Length + 1);
                writer.Write(Encoding.Unicode.GetBytes(path + "\0"));
                if (version == 1)
                {
                    int remaining = 260 - (path.Length + 1);
                    if (remaining > 0) writer.Write(new byte[remaining * 2]);
                }
                writer.Flush();
                return ms.ToArray();
            }
        }

        static void TestRecycleInfoParse()
        {
            RecoveryDiskHelper.RecycleItem v2 = RecoveryDiskHelper.ParseRecycleInfo(
                RecycleInfoBytes(2, 12345, @"C:\Users\alice\Documents\report.docx"));
            True(v2 != null, "v2 parses");
            Equal(@"C:\Users\alice\Documents\report.docx", v2.OriginalPath, "v2 path");
            Equal(12345L, v2.SizeBytes, "v2 size");
            Equal("report.docx", v2.Name, "v2 name");
            True(v2.HasDeletedTime, "v2 deletion time");

            RecoveryDiskHelper.RecycleItem v1 = RecoveryDiskHelper.ParseRecycleInfo(
                RecycleInfoBytes(1, 7, @"D:\old\photo.jpg"));
            True(v1 != null, "v1 parses");
            Equal(@"D:\old\photo.jpg", v1.OriginalPath, "v1 path");
            Equal(7L, v1.SizeBytes, "v1 size");
        }

        static void TestRecycleInfoInvalid()
        {
            True(RecoveryDiskHelper.ParseRecycleInfo(null) == null, "null rejected");
            True(RecoveryDiskHelper.ParseRecycleInfo(new byte[10]) == null, "short rejected");
            True(RecoveryDiskHelper.ParseRecycleInfo(
                RecycleInfoBytes(99, 1, @"C:\x.txt")) == null, "unknown version rejected");
            True(RecoveryDiskHelper.ParseRecycleInfo(
                RecycleInfoBytes(2, 1, "")) == null, "empty path rejected");
        }

        static void TestShadowPathGuard()
        {
            Equal("", RecoveryDiskHelper.NormalizeRelativePath(""), "root");
            Equal(@"Users\alice\Documents",
                RecoveryDiskHelper.NormalizeRelativePath("Users/alice/Documents"),
                "slashes normalized");
            Equal(@"Users\alice",
                RecoveryDiskHelper.NormalizeRelativePath(@"Users\.\alice\"),
                "dot segments dropped");
            True(RecoveryDiskHelper.NormalizeRelativePath(@"..\Windows") == null,
                "parent escape rejected");
            True(RecoveryDiskHelper.NormalizeRelativePath(@"Users\..\..\Windows") == null,
                "nested escape rejected");
            True(RecoveryDiskHelper.NormalizeRelativePath(@"C:\Windows") == null,
                "drive path rejected");
            True(RecoveryDiskHelper.NormalizeRelativePath(@"\server\share") == null,
                "UNC path rejected");
            True(RecoveryDiskHelper.NormalizeRelativePath(null) == null, "null rejected");
        }

        static void TestUniqueFileName()
        {
            Equal("a.txt", RecoveryDiskHelper.UniqueFileName("a.txt", new string[0]),
                "free name kept");
            Equal("a (2).txt", RecoveryDiskHelper.UniqueFileName("a.txt",
                new[] { "A.TXT" }), "case-insensitive clash numbered");
            Equal("a (3).txt", RecoveryDiskHelper.UniqueFileName("a.txt",
                new[] { "a.txt", "a (2).txt" }), "next free number");
            Equal("folder (2)", RecoveryDiskHelper.UniqueFileName("folder",
                new[] { "folder" }), "extensionless name numbered");
        }

        static void TestBenchmarkLimits()
        {
            Equal(RecoveryDiskHelper.BenchmarkMinMb,
                RecoveryDiskHelper.ClampBenchmarkSizeMb(1), "size floor");
            Equal(RecoveryDiskHelper.BenchmarkMaxMb,
                RecoveryDiskHelper.ClampBenchmarkSizeMb(100000), "size cap");
            Equal(256, RecoveryDiskHelper.ClampBenchmarkSizeMb(256), "size kept");
            Equal(100.0, RecoveryDiskHelper.MegabytesPerSecond(
                100L * 1048576, 1.0), "MiB/s math");
            Equal(0.0, RecoveryDiskHelper.MegabytesPerSecond(100, 0), "zero time safe");
        }

        static void TestOfficialLinkCatalog()
        {
            string[] ids = { "rufus-win", "sumatrapdf-win", "notepadpp-win",
                "vlc-win", "everything-win", "cpuz-win", "hwinfo-win",
                "malwarebytes-win", "eset-online-win", "macrium-win" };
            foreach (string id in ids)
            {
                PortableAppsCatalog.Entry found = null;
                foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
                    if (entry.Id == id) found = entry;
                True(found != null, "catalog has " + id);
                Equal(PortableAppsCatalog.Kind.Link, found.Kind, id + " is link-only");
                True(found.OfficialPage != null &&
                     found.OfficialPage.StartsWith("https://"), id + " official https page");
                True(!string.IsNullOrEmpty(found.DescriptionVi) &&
                     !string.IsNullOrEmpty(found.DescriptionZh) &&
                     !string.IsNullOrEmpty(found.NoteVi) &&
                     !string.IsNullOrEmpty(found.NoteZh), id + " trilingual text");
                True(!PortableAppsCatalog.IsCopyable(found), id + " never copied offline");
            }
            // No duplicate catalog ids anywhere.
            var seen = new HashSet<string>();
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
                True(seen.Add(entry.Id), "unique catalog id " + entry.Id);
        }
    }
}
