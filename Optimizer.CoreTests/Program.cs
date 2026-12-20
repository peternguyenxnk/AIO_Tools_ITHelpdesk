using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;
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
                Run("TinyToolsHelper activation channel and masking", TestActivationParsing);
                Run("TinyToolsHelper hex page formatting", TestHexFormatting);
                Run("TinyToolsHelper offset and pattern parsing", TestHexParsing);
                Run("TinyToolsHelper streaming search", TestHexSearch);
                Run("SoftwareCatalogHelper diacritic search and filters", TestSoftwareSearch);
                Run("SoftwareCatalogHelper export formats and redaction", TestSoftwareExport);
                Run("SoftwareCatalogHelper notes round-trip", TestSoftwareNotes);
                Run("DriverBackupHelper INF preview parsing", TestDriverInfPreview);
                Run("DriverBackupHelper pnputil arguments and manifest", TestDriverBackupArgs);
                Run("SuppC autoruns protection rules", TestSuppCProtection);
                Run("SuppC wifi channel congestion", TestSuppCChannels);
                Run("SuppC file search folding and filters", TestSuppCSearch);
                Run("SuppC csv splitting", TestSuppCCsv);
                Run("RecoveryDiskHelper parses Recycle Bin $I v1/v2", TestRecycleInfoParse);
                Run("RecoveryDiskHelper rejects malformed $I", TestRecycleInfoInvalid);
                Run("RecoveryDiskHelper shadow path guard", TestShadowPathGuard);
                Run("RecoveryDiskHelper unique restore names", TestUniqueFileName);
                Run("RecoveryDiskHelper benchmark limits and math", TestBenchmarkLimits);
                Run("PortableAppsCatalog official link entries", TestOfficialLinkCatalog);
                Run("PortableAppsCatalog links-only for every entry", TestPortableLinksOnly);
                Run("FileCompressor TAR and TAR.GZIP round-trip", TestTarGzip);
                Run("FileCompressor estimate before run", TestCompressorEstimate);
                Run("FileCompressor parallel batch unique outputs", TestCompressorParallel);
                Run("Navigation grouping and Ctrl+K text rules", TestNavigationTextRules);
                Run("Approved 10-group navigation mapping", TestTenGroupNavigation);
                Run("Browser Quick Inspection safety and heuristics", TestBrowserQuickInspection);
                Run("URL/File Check offline and About audit", TestUrlFileCheckAndAboutAudit);
                Run("UI Variant A short tab names, no ellipsis", TestUiShortTabs);
                Run("UI compact banner description not red", TestUiBanner);
                Run("Startup MoonTabs resize no feedback loop", TestMoonTabsResizeStable);
                Run("PrinterHelper port host and job name parsing", TestPrinterParsing);
                Run("PrinterHelper status text mapping", TestPrinterStatus);
                Run("Microsoft365Helper email masking everywhere", TestM365Masking);
                Run("Microsoft365Helper cache backup selection", TestM365BackupSelection);
                Run("AppInstallControl policy backup merge incl unset", TestAppInstallBackupMerge);
                Run("AppInstallControl restore plan allowlist", TestAppInstallRestorePlan);
                Run("AppInstallControl AppLocker AuditOnly export", TestAppLockerAuditOnly);
                Run("Phase B placement, lazy, safety text rules", TestPhaseBTextRules);
                Run("Monitoring HTTPS URL validation", TestMonitoringUrlValidation);
                Run("Monitoring masking, default off, no token in payload", TestMonitoringMaskingDefaults);
                Run("Phase C placement, lazy, safety and rename text rules", TestPhaseCTextRules);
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


        // ------------------------------------------------ tiny tools

        static void TestActivationParsing()
        {
            Equal("Retail", TinyToolsHelper.ParseChannel(
                "Windows(R) Operating System, RETAIL channel"), "retail channel");
            Equal("OEM", TinyToolsHelper.ParseChannel(
                "Windows(R) Operating System, OEM_DM channel"), "oem channel");
            Equal("Volume (KMS client)", TinyToolsHelper.ParseChannel(
                "Windows(R) Operating System, VOLUME_KMSCLIENT channel"),
                "kms client channel");
            Equal("Volume (MAK)", TinyToolsHelper.ParseChannel(
                "Windows(R) Operating System, VOLUME_MAK channel"), "mak channel");
            Equal("Unknown", TinyToolsHelper.ParseChannel(""), "empty channel");
            Equal("Unknown", TinyToolsHelper.ParseChannel(null), "null channel");
            Equal("XXXXX-XXXXX-XXXXX-XXXXX-ABCDE",
                TinyToolsHelper.MaskPartialKey("abcde"), "partial key masked");
            Equal(string.Empty, TinyToolsHelper.MaskPartialKey(""),
                "empty partial key");
            Equal(string.Empty, TinyToolsHelper.MaskPartialKey(null),
                "null partial key");
            // A full key passed by mistake is still only shown masked.
            Equal("XXXXX-XXXXX-XXXXX-XXXXX-VWXYZ",
                TinyToolsHelper.MaskPartialKey("ABCDE-FGHIJ-KLMNO-PQRST-VWXYZ"),
                "full key never shown");
            True(TinyToolsHelper.IsIsoPath(@"C:\Images\win.iso"), "iso path");
            True(TinyToolsHelper.IsIsoPath("WIN.ISO"), "iso path uppercase");
            True(!TinyToolsHelper.IsIsoPath("win.img"), "img is not iso");
            True(!TinyToolsHelper.IsIsoPath(""), "empty path is not iso");
            Equal("'a''b.iso'", TinyToolsHelper.QuotePowerShell("a'b.iso"),
                "powershell quote escaping");
        }

        static void TestHexFormatting()
        {
            byte[] data = new byte[]
            {
                0x4D, 0x5A, 0x90, 0x00, 0x41, 0x42, 0x7E, 0x7F,
                0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0xFF
            };
            string text = TinyToolsHelper.FormatHexPage(data, 0x100);
            string[] lines = text.Split(new[] { "\r\n" },
                StringSplitOptions.None);
            Equal(2, lines.Length, "17 bytes = 2 lines");
            True(lines[0].StartsWith("00000100  4D 5A 90 00"),
                "offset and first bytes");
            Contains(lines[0], "|MZ..AB~.........|", "ascii gutter printable only");
            True(lines[1].StartsWith("00000110  FF"), "second line offset");
            Equal(string.Empty, TinyToolsHelper.FormatHexPage(new byte[0], 0),
                "empty page");
            Equal(string.Empty, TinyToolsHelper.FormatHexPage(null, 0),
                "null page");
        }

        static void TestHexParsing()
        {
            long offset;
            True(TinyToolsHelper.TryParseOffset("4096", 100000, out offset),
                "decimal offset parses");
            Equal(4096L, offset, "decimal offset value");
            True(TinyToolsHelper.TryParseOffset("0x1000", 100000, out offset),
                "hex offset parses");
            Equal(4096L, offset, "hex offset value");
            True(TinyToolsHelper.TryParseOffset("1000h", 100000, out offset),
                "h-suffix offset parses");
            Equal(4096L, offset, "h-suffix offset value");
            True(TinyToolsHelper.TryParseOffset("999999", 1000, out offset),
                "offset past end parses");
            Equal(1000L, offset, "offset clamped to file length");
            True(!TinyToolsHelper.TryParseOffset("-5", 1000, out offset),
                "negative offset rejected");
            True(!TinyToolsHelper.TryParseOffset("xyz", 1000, out offset),
                "garbage offset rejected");
            True(!TinyToolsHelper.TryParseOffset("", 1000, out offset),
                "empty offset rejected");

            byte[] pattern = TinyToolsHelper.ParseHexPattern("4D 5A 90");
            Equal(3, pattern.Length, "pattern length");
            Equal((byte)0x4D, pattern[0], "pattern byte 0");
            Equal((byte)0x90, pattern[2], "pattern byte 2");
            Equal(2, TinyToolsHelper.ParseHexPattern("4d5a").Length,
                "compact lowercase pattern");
            True(TinyToolsHelper.ParseHexPattern("4D5") == null,
                "odd nibble count rejected");
            True(TinyToolsHelper.ParseHexPattern("ZZ") == null,
                "non-hex pattern rejected");
            True(TinyToolsHelper.ParseHexPattern("") == null,
                "empty pattern rejected");
        }

        static void TestHexSearch()
        {
            string path = Path.Combine(root, "hex-search.bin");
            byte[] data = new byte[3000];
            for (int i = 0; i < data.Length; i++) data[i] = 0x2E;
            byte[] needle = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF };
            Array.Copy(needle, 0, data, 1234, needle.Length);
            Array.Copy(needle, 0, data, 2996, needle.Length);
            File.WriteAllBytes(path, data);
            Equal(1234L, TinyToolsHelper.SearchFile(path, needle, 0,
                CancellationToken.None), "first match offset");
            Equal(2996L, TinyToolsHelper.SearchFile(path, needle, 1235,
                CancellationToken.None), "match at end of file");
            Equal(-1L, TinyToolsHelper.SearchFile(path,
                new byte[] { 0x01, 0x02 }, 0, CancellationToken.None),
                "absent pattern");
            Equal(-1L, TinyToolsHelper.SearchFile(path, needle, 3000,
                CancellationToken.None), "start past end");
            byte[] page = TinyToolsHelper.ReadHexPage(path, 2990, 4096);
            Equal(10, page.Length, "last page is short, not padded");
            Equal(0, TinyToolsHelper.ReadHexPage(path, 99999, 16).Length,
                "page past end is empty");
        }

        static void TestRedactPlainText()
        {
            string original = "Build finished with 3 warnings in 12 seconds.";
            Equal(original, RedactAll(original),
                "non-sensitive text unchanged");
        }

        static InstalledSoftware SampleSoftware()
        {
            return new InstalledSoftware
            {
                Name = "Phần mềm Kế toán, \"Pro\"",
                Publisher = "Contoso <Ltd>",
                Version = "1.2",
                InstalledOn = new DateTime(2026, 1, 2),
                SizeBytes = 1048576,
                Purpose = "Accounting",
                Source = SoftwareSource.Desktop,
                Architecture = "64-bit",
                Scope = "Machine",
                InstallLocation = @"C:\Users\alice\Apps\KeToan",
                Website = "https://example.invalid/",
                RegistryKeyPath = @"LocalMachine\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\KeToan"
            };
        }

        static void TestSoftwareSearch()
        {
            InstalledSoftware entry = SampleSoftware();
            var notes = new Dictionary<string, SoftwareNote>
            {
                { SoftwareCatalogHelper.StableKey(entry),
                  new SoftwareNote { Group = "Keep", Note = "Máy kế toán" } }
            };
            Equal("phan mem ke toan", SoftwareCatalogHelper.NormalizeForSearch("Phần mềm Kế toán"), "diacritics stripped");
            True(SoftwareCatalogHelper.Matches(entry, "phan mem", "All", "All", notes), "diacritic-free query matches");
            True(SoftwareCatalogHelper.Matches(entry, "ke toan", "Desktop", "Keep", notes), "source+group filter matches");
            True(!SoftwareCatalogHelper.Matches(entry, "ke toan", "UWP", "All", notes), "wrong source filtered out");
            True(!SoftwareCatalogHelper.Matches(entry, "khong co", "All", "All", notes), "non-matching query filtered out");
        }

        static void TestSoftwareExport()
        {
            InstalledSoftware entry = SampleSoftware();
            var rows = new List<InstalledSoftware> { entry };
            var notes = new Dictionary<string, SoftwareNote>
            {
                { SoftwareCatalogHelper.StableKey(entry),
                  new SoftwareNote { Group = "Keep", Note = "alice note" } }
            };
            DateTime stamp = new DateTime(2026, 12, 20, 3, 0, 0, DateTimeKind.Utc);
            string csv = SoftwareCatalogHelper.BuildExport(SoftwareExportFormat.Csv,
                rows, notes, stamp, "PC-ALICE", true, "alice");
            Contains(csv, "\"Phần mềm Kế toán, \"\"Pro\"\"\"", "csv quoting");
            NotContains(csv, "alice", "csv redacts user");
            string xml = SoftwareCatalogHelper.BuildExport(SoftwareExportFormat.Xml,
                rows, notes, stamp, "PC-ALICE", true, "alice");
            Contains(xml, "Contoso &lt;Ltd&gt;", "xml escaping");
            Contains(xml, "count=\"1\"", "xml count");
            string html = SoftwareCatalogHelper.BuildExport(SoftwareExportFormat.Html,
                rows, notes, stamp, "PC-ALICE", false, "alice");
            Contains(html, "<table>", "html table");
            Contains(html, "PC-ALICE", "html machine shown when not redacted");
            string excel = SoftwareCatalogHelper.BuildExport(SoftwareExportFormat.Excel,
                rows, notes, stamp, "PC-ALICE", true, "alice");
            Contains(excel, "ExcelWorkbook", "excel-compatible workbook marker");
            Equal(".xls", SoftwareCatalogHelper.ExtensionFor(SoftwareExportFormat.Excel), "excel extension");
            string txt = SoftwareCatalogHelper.BuildExport(SoftwareExportFormat.Txt,
                rows, notes, stamp, "PC-ALICE", true, "alice");
            Contains(txt, "Group: Keep", "txt group");
            NotContains(txt, "PC-ALICE", "txt redacts machine");
        }

        static void TestSoftwareNotes()
        {
            var notes = new Dictionary<string, SoftwareNote>
            {
                { "reg|a\tb", new SoftwareNote { Group = "Nhóm\t1", Note = "dòng 1\ndòng 2" } },
                { "reg|empty", new SoftwareNote() }
            };
            Dictionary<string, SoftwareNote> parsed =
                SoftwareCatalogHelper.ParseNotes(SoftwareCatalogHelper.SerializeNotes(notes));
            Equal(1, parsed.Count, "empty note dropped");
            Equal("Nhóm\t1", parsed["reg|a\tb"].Group, "group round-trip");
            Equal("dòng 1\ndòng 2", parsed["reg|a\tb"].Note, "note round-trip");
            Equal(0, SoftwareCatalogHelper.ParseNotes("not-a-note").Count, "garbage ignored");
        }

        static void TestDriverInfPreview()
        {
            var preview = new InfPackagePreview();
            DriverBackupHelper.ParseInfVersion(
                "; comment\r\n[Version]\r\nProvider = Contoso ; trailing\r\n" +
                "Class = Net\r\nDriverVer = 01/02/2026,1.2.3.4\r\n" +
                "CatalogFile = contoso.cat\r\n[Manufacturer]\r\nProvider = Wrong\r\n",
                preview);
            Equal("Contoso", preview.Provider, "inf provider");
            Equal("Net", preview.ClassName, "inf class");
            Equal("01/02/2026,1.2.3.4", preview.DriverVer, "inf driverver");
            Equal("contoso.cat", preview.CatalogFile, "inf catalog");

            string dir = Path.Combine(root, "drivers");
            Directory.CreateDirectory(Path.Combine(dir, "net"));
            File.WriteAllText(Path.Combine(dir, "net", "a.inf"),
                "[Version]\nProvider=Contoso\nClass=Net\nCatalogFile=a.cat\n");
            File.WriteAllText(Path.Combine(dir, "net", "a.cat"), "x");
            File.WriteAllText(Path.Combine(dir, "readme.txt"), "x");
            List<InfPackagePreview> found = DriverBackupHelper.ScanInfPackages(dir);
            Equal(1, found.Count, "one inf package found");
            True(found[0].HasCatalog, "catalog present");
            Contains(DriverBackupHelper.PreviewText(found, 25), "Provider: Contoso", "preview text");
            Equal(0, DriverBackupHelper.ScanInfPackages(Path.Combine(root, "missing")).Count,
                "missing folder previews empty");
        }

        static void TestDriverBackupArgs()
        {
            Equal("/export-driver * \"C:\\Backup\"",
                DriverBackupHelper.ExportArguments(@"C:\Backup"), "export args");
            Equal("/add-driver \"C:\\Backup\\*.inf\" /subdirs /install",
                DriverBackupHelper.AddArguments(@"C:\Backup"), "add args");
            Equal(null, DriverBackupHelper.ExportArguments("C:\\Bad\"Path"), "quote refused");
            Equal(null, DriverBackupHelper.AddArguments(""), "empty refused");
            string manifest = DriverBackupHelper.BuildManifestText(
                new List<InfPackagePreview>(), new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
                "PC1", 3, 2048);
            Contains(manifest, "pnputil /export-driver *", "manifest method");
            Contains(manifest, "2.0 KiB", "manifest size");
        }

        // ------------------------------------------------------ SuppC

        static void TestSuppCProtection()
        {
            True(SuppCHelpers.IsProtected("WinDefend",
                @"C:\Program Files\Windows Defender\MsMpEng.exe"), "defender protected");
            True(SuppCHelpers.IsProtected("Something",
                @"C:\Windows\System32\svchost.exe -k netsvcs"), "system32 protected");
            True(SuppCHelpers.IsProtected("MyDriver",
                @"system32\drivers\mydriver.sys"), "driver protected");
            True(!SuppCHelpers.IsProtected("ChatApp",
                @"C:\Users\me\AppData\Local\ChatApp\chat.exe"), "user app toggleable");
            True(!SuppCHelpers.IsProtected(null, null), "empty not protected");
        }

        static void TestSuppCChannels()
        {
            var busy = new List<KeyValuePair<int, int>> {
                new KeyValuePair<int, int>(1, 90),
                new KeyValuePair<int, int>(2, 80),
                new KeyValuePair<int, int>(6, 70)
            };
            var advice = SuppCHelpers.ScoreChannels(busy, true);
            Equal(11, advice[0].Channel, "empty channel 11 wins on 2.4 GHz");
            Equal(3, advice.Count, "2.4 GHz candidates are 1/6/11");
            var five = SuppCHelpers.ScoreChannels(new List<KeyValuePair<int, int>> {
                new KeyValuePair<int, int>(36, 90),
                new KeyValuePair<int, int>(149, 50)
            }, false);
            True(five[0].Score == 0, "empty 5 GHz channel scores zero");
            True(SuppCHelpers.IsWeakSecurity("Open"), "open is weak");
            True(SuppCHelpers.IsWeakSecurity("WEP"), "wep is weak");
            True(SuppCHelpers.IsWeakSecurity("WPA-Personal"), "wpa1 is weak");
            True(!SuppCHelpers.IsWeakSecurity("WPA2-Personal"), "wpa2 ok");
            True(!SuppCHelpers.IsWeakSecurity("WPA3-Personal"), "wpa3 ok");
        }

        static void TestSuppCSearch()
        {
            Equal("bao cao thang 12.pdf",
                SuppCHelpers.Fold("Báo cáo tháng 12.pdf"), "fold vietnamese");
            Equal("duong dan", SuppCHelpers.Fold("Đường dẫn"), "fold d-stroke");
            True(SuppCHelpers.NameMatches("Báo cáo.pdf", "bao cao"), "accent-free match");
            True(!SuppCHelpers.NameMatches("notes.txt", "bao"), "no false match");

            string dir = Sub("suppc-search");
            File.WriteAllText(Path.Combine(dir, "Báo cáo.pdf"), "x");
            File.WriteAllText(Path.Combine(dir, "notes.txt"), "hello world");
            string nested = Path.Combine(dir, "sub");
            Directory.CreateDirectory(nested);
            File.WriteAllText(Path.Combine(nested, "bao-cao-2.pdf"), "y");

            var result = SuppCHelpers.Search(new SuppCHelpers.SearchOptions {
                Root = dir, Query = "bao cao", Extension = ".pdf", Limit = 500
            }, CancellationToken.None, null);
            Equal(1, result.Hits.Count, "accent query + extension filter");
            Equal(3, result.Scanned, "all files scanned");

            var limited = SuppCHelpers.Search(new SuppCHelpers.SearchOptions {
                Root = dir, Query = "", Limit = 2
            }, CancellationToken.None, null);
            Equal(2, limited.Hits.Count, "limit caps hits");
            True(limited.LimitReached, "limit flag set");

            var missing = SuppCHelpers.Search(new SuppCHelpers.SearchOptions {
                Root = Path.Combine(dir, "nope")
            }, CancellationToken.None, null);
            Equal(0, missing.Hits.Count, "missing root is empty, not a crash");
        }

        static void TestSuppCCsv()
        {
            string[] cols = SuppCHelpers.SplitCsv(
                "\"\\My Task\",\"Ready\",\"At logon time\",\"C:\\a,b.exe\"");
            Equal(4, cols.Length, "csv column count");
            Equal(@"\My Task", cols[0], "csv quoted name");
            Equal(@"C:\a,b.exe", cols[3], "csv comma inside quotes");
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
            string[] ids = { "unikey-win", "7zip-win",
                "rufus-win", "sumatrapdf-win", "notepadpp-win",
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

        static void TestPortableLinksOnly()
        {
            True(PortableAppsCatalog.Entries.Length >= 15, "catalog size");
            foreach (PortableAppsCatalog.Entry entry in PortableAppsCatalog.Entries)
            {
                True(entry.Kind == PortableAppsCatalog.Kind.Link ||
                     entry.Kind == PortableAppsCatalog.Kind.Guide,
                    entry.Id + " link/guide only");
                True(entry.OfficialPage != null &&
                     entry.OfficialPage.StartsWith("https://"),
                    entry.Id + " official https page");
                True(!PortableAppsCatalog.IsCopyable(entry) &&
                     !PortableAppsCatalog.IsDownloadable(entry),
                    entry.Id + " never copied/downloaded");
            }
        }

        static string MakeTextFolder(string name)
        {
            string folder = Path.Combine(root, name);
            Directory.CreateDirectory(Path.Combine(folder, "sub"));
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < 4000; i++)
                text.Append("helpdesk log line with repeated words 0123456789\r\n");
            File.WriteAllText(Path.Combine(folder, "a.log"), text.ToString());
            File.WriteAllText(Path.Combine(folder, "sub", "b.txt"),
                text.ToString());
            return folder;
        }

        static void TestTarGzip()
        {
            string folder = MakeTextFolder("tar-src");
            string outDir = Path.Combine(root, "tar-out");
            var tarOptions = new FileCompressorHelper.Options {
                Format = FileCompressorHelper.ArchiveFormat.Tar };
            var tarResults = FileCompressorHelper.CompressBatch(
                new[] { folder }, outDir, tarOptions,
                CancellationToken.None, null, null);
            Equal("OK", tarResults[0].Status, "tar status " + tarResults[0].Detail);
            True(tarResults[0].OutputPath.EndsWith(".tar"), "tar extension");
            Equal(null, FileCompressorHelper.VerifyOutput(
                tarResults[0].OutputPath), "tar verifies");
            using (FileStream fs = File.OpenRead(tarResults[0].OutputPath))
            {
                string error;
                int entries = FileCompressorHelper.VerifyTarStream(fs, out error);
                Equal(2, entries, "tar entry count");
                Equal(null, error, "tar verify error");
            }
            var gzOptions = new FileCompressorHelper.Options {
                Format = FileCompressorHelper.ArchiveFormat.TarGzip };
            var gzResults = FileCompressorHelper.CompressBatch(
                new[] { folder }, outDir, gzOptions,
                CancellationToken.None, null, null);
            Equal("OK", gzResults[0].Status, "tar.gz status " + gzResults[0].Detail);
            True(gzResults[0].OutputPath.EndsWith(".tar.gz"), "tar.gz extension");
            True(gzResults[0].AfterBytes < gzResults[0].BeforeBytes,
                "tar.gz smaller for repetitive text");
            Equal(null, FileCompressorHelper.VerifyOutput(
                gzResults[0].OutputPath), "tar.gz verifies");
            // Originals untouched.
            True(File.Exists(Path.Combine(folder, "a.log")), "source kept");
        }

        static void TestCompressorEstimate()
        {
            string folder = MakeTextFolder("estimate-src");
            var tar = FileCompressorHelper.EstimateBatch(new[] { folder },
                new FileCompressorHelper.Options {
                    Format = FileCompressorHelper.ArchiveFormat.Tar },
                CancellationToken.None)[0];
            True(tar.BeforeBytes > 0, "estimate before");
            True(tar.EstimatedAfterBytes >= tar.BeforeBytes,
                "tar estimate includes headers");
            var gz = FileCompressorHelper.EstimateBatch(new[] { folder },
                new FileCompressorHelper.Options {
                    Format = FileCompressorHelper.ArchiveFormat.TarGzip },
                CancellationToken.None)[0];
            True(gz.EstimatedAfterBytes > 0 &&
                 gz.EstimatedAfterBytes < gz.BeforeBytes,
                "tar.gz estimate smaller for repetitive text");
            string pdf = Path.Combine(root, "estimate.pdf");
            File.WriteAllBytes(pdf, new byte[] { 37, 80, 68, 70 });
            var pdfEstimate = FileCompressorHelper.EstimateBatch(
                new[] { pdf }, new FileCompressorHelper.Options(),
                CancellationToken.None)[0];
            Equal(-1L, pdfEstimate.EstimatedAfterBytes,
                "pdf estimate honestly unknown");
        }

        static void TestCompressorParallel()
        {
            string outDir = Path.Combine(root, "parallel-out");
            var sources = new List<string>();
            for (int i = 0; i < 6; i++)
            {
                string dir = Path.Combine(root, "parallel-" + i);
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "same-name.log");
                StringBuilder text = new StringBuilder();
                for (int j = 0; j < 2000; j++)
                    text.Append("parallel batch line ").Append(i).Append("\r\n");
                File.WriteAllText(file, text.ToString());
                sources.Add(file);
            }
            var results = FileCompressorHelper.CompressBatch(sources,
                outDir, new FileCompressorHelper.Options { MaxParallel = 3 },
                CancellationToken.None, null, null);
            Equal(6, results.Count, "parallel result count");
            var outputs = new HashSet<string>();
            foreach (var result in results)
            {
                Equal("OK", result.Status, "parallel status " + result.Detail);
                True(outputs.Add(result.OutputPath),
                    "unique output " + result.OutputPath);
                Equal(null, FileCompressorHelper.VerifyOutput(
                    result.OutputPath), "parallel output verifies");
            }
            Equal(3, FileCompressorHelper.EffectiveParallelism(
                new FileCompressorHelper.Options { MaxParallel = 3 }),
                "parallelism honoured");
            Equal(8, FileCompressorHelper.EffectiveParallelism(
                new FileCompressorHelper.Options { MaxParallel = 99 }),
                "parallelism clamped");
        }


        // ------------------------------------------------------ Phase B

        static void TestPrinterParsing()
        {
            Equal("192.168.1.50",
                PrinterHelper.HostFromPort("IP_192.168.1.50"), "IP_ port");
            Equal("192.168.1.50",
                PrinterHelper.HostFromPort("IP_192.168.1.50_1"),
                "duplicate IP port suffix");
            Equal("printer-host",
                PrinterHelper.HostFromPort("printer-host"), "hostname port");
            Equal(null, PrinterHelper.HostFromPort("USB001"), "USB no host");
            Equal(null, PrinterHelper.HostFromPort("WSD-abc"), "WSD no host");
            Equal(null, PrinterHelper.HostFromPort("LPT1"), "LPT no host");
            Equal(null, PrinterHelper.HostFromPort("FILE:"), "FILE no host");
            Equal(null, PrinterHelper.HostFromPort(""), "empty port");
            Equal("HP LaserJet",
                PrinterHelper.PrinterNameFromJobName("HP LaserJet, 12"),
                "job name printer");
            Equal("Office, Floor 2 Printer",
                PrinterHelper.PrinterNameFromJobName(
                    "Office, Floor 2 Printer, 7"),
                "printer name with comma");
            Equal("", PrinterHelper.PrinterNameFromJobName(""),
                "empty job name");
        }

        static void TestPrinterStatus()
        {
            Equal("Idle", PrinterHelper.StatusText(3, 0, false), "idle");
            Equal("Printing", PrinterHelper.StatusText(4, 0, false),
                "printing");
            Contains(PrinterHelper.StatusText(3, 8, false), "Paper jam",
                "error state appended");
            Contains(PrinterHelper.StatusText(3, 0, true), "offline",
                "offline flag appended");
            Equal("Offline", PrinterHelper.StatusText(7, 0, true),
                "offline not duplicated");
            Equal("", PrinterHelper.ErrorStateText(0), "no error");
            Equal("No paper", PrinterHelper.ErrorStateText(4), "no paper");
        }

        static void TestM365Masking()
        {
            Equal("p***@example.com",
                Microsoft365Helper.MaskEmail("peter.nguyen@example.com"),
                "mask keeps first char and domain");
            Equal("a***@example.com",
                Microsoft365Helper.MaskEmail("a@example.com"),
                "single char local part");
            Equal("***", Microsoft365Helper.MaskEmail("not-an-email"),
                "malformed masked fully");
            Equal("", Microsoft365Helper.MaskEmail(""), "empty email");
            string report = "Accounts: peter@example.com, " +
                "admin@contoso.co.uk\r\n" +
                "C:\\Users\\<user>\\AppData\\peter@example.com.ost";
            string masked = Microsoft365Helper.MaskEmails(report);
            NotContains(masked, "peter@example.com",
                "report has no full address");
            NotContains(masked, "admin@contoso.co.uk",
                "report has no full admin address");
            Contains(masked, "p***@example.com", "masked form present");
            Contains(masked, "a***@contoso.co.uk", "masked admin present");
            Equal("no addresses here",
                Microsoft365Helper.MaskEmails("no addresses here"),
                "plain text untouched");
        }

        static void TestM365BackupSelection()
        {
            string dir = Sub("m365cache");
            Directory.CreateDirectory(Path.Combine(dir, "Cache"));
            Directory.CreateDirectory(
                Path.Combine(dir, "Cache.bak-20260101-100000"));
            Directory.CreateDirectory(
                Path.Combine(dir, "Cache.bak-20261220-120000"));
            Directory.CreateDirectory(
                Path.Combine(dir, "Other.bak-20261221-120000"));
            string latest = Microsoft365Helper.LatestBackupFolder(
                dir, "Cache");
            True(latest != null &&
                 latest.EndsWith("Cache.bak-20261220-120000",
                     StringComparison.Ordinal),
                "latest timestamped backup chosen: " + latest);
            Equal(null, Microsoft365Helper.LatestBackupFolder(
                dir, "Missing"), "no backup is null");
            Equal(Path.Combine("sub", "sig.htm"),
                Microsoft365Helper.RelativePath(dir,
                    Path.Combine(dir, "sub", "sig.htm")),
                "relative signature path");
        }

        static void TestAppInstallBackupMerge()
        {
            JObject root = new JObject();
            string key = @"SOFTWARE\Policies\Microsoft\Windows\Installer";
            True(AppInstallControlHelper.MergeBackupEntry(
                root, key, "DisableMSI", null), "first merge changes");
            Equal(JTokenType.Null,
                root[key + "\\DisableMSI"].Type,
                "unset recorded as explicit null");
            True(!AppInstallControlHelper.MergeBackupEntry(
                root, key, "DisableMSI", 1),
                "first value wins over later change");
            Equal(JTokenType.Null,
                root[key + "\\DisableMSI"].Type,
                "original unset preserved");
            JObject root2 = new JObject();
            AppInstallControlHelper.MergeBackupEntry(
                root2, key, "DisableMSI", 2);
            Equal(2, root2[key + "\\DisableMSI"].Value<int>(),
                "previous dword recorded");
        }

        static void TestAppInstallRestorePlan()
        {
            JObject backup = JObject.Parse(
                "{\"savedUtc\":\"2026-12-20T00:00:00Z\"," +
                "\"SOFTWARE\\\\Policies\\\\Microsoft\\\\Windows\\\\Installer\\\\DisableMSI\":null," +
                "\"SOFTWARE\\\\Policies\\\\Microsoft\\\\WindowsStore\\\\RemoveWindowsStore\":1," +
                "\"SOFTWARE\\\\Policies\\\\Microsoft\\\\Windows\\\\WindowsUpdate\\\\DisableWindowsUpdateAccess\":1," +
                "\"SOFTWARE\\\\Evil\\\\Run\":1," +
                "\"malformed\":1}");
            List<string> rejected;
            List<AppInstallControlHelper.PolicyValue> plan =
                AppInstallControlHelper.ParseBackup(backup, out rejected);
            Equal(2, plan.Count, "only known policies planned");
            Equal(3, rejected.Count,
                "windows update, unknown key and malformed rejected");
            bool sawUnset = false;
            foreach (AppInstallControlHelper.PolicyValue entry in plan)
                if (entry.ValueName == "DisableMSI")
                    sawUnset = !entry.Value.HasValue;
            True(sawUnset, "unset restores as delete (null value)");
            True(!AppInstallControlHelper.IsKnownPolicy(
                @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate",
                "DisableWindowsUpdateAccess"),
                "windows update blocking not a known policy");
            True(AppInstallControlHelper.IsKnownPolicy(
                @"SOFTWARE\Policies\Microsoft\Windows\AppInstaller",
                "EnableAppInstaller"), "winget policy known");
        }

        static void TestAppLockerAuditOnly()
        {
            string xml = AppInstallControlHelper.BuildAppLockerPolicy();
            Contains(xml, "<AppLockerPolicy", "applocker root");
            int collections = 0;
            int at = 0;
            while ((at = xml.IndexOf("EnforcementMode=",
                       at, StringComparison.Ordinal)) >= 0)
            {
                collections++;
                True(xml.Substring(at).StartsWith(
                    "EnforcementMode=\"AuditOnly\"",
                    StringComparison.Ordinal),
                    "every collection AuditOnly at " + at);
                at++;
            }
            True(collections >= 4, "exe/msi/script/appx collections");
            NotContains(xml, "Enforce\"", "never enforces");
            Equal("Allowed", AppInstallControlHelper.MsiStatus(null),
                "msi absent allowed");
            Contains(AppInstallControlHelper.EnforcementName(0),
                "AuditOnly", "mode 0 audit");
            Contains(AppInstallControlHelper.EnforcementName(1),
                "Enforce", "mode 1 enforce");
        }

        static void TestPhaseBTextRules()
        {
            string modern = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.ModernTabs.cs"));
            Contains(modern, "MakeLazyPage(\"printerTab\"",
                "printer lazy page");
            Contains(modern, "MakeLazyPage(\"microsoft365Tab\"",
                "m365 lazy page");
            Contains(modern, "MakeLazyPage(\"appInstallControlTab\"",
                "app install lazy page");
            Contains(modern, "AddPrinterTab(_printerTab)",
                "printer in Devices & Drivers");
            Contains(modern, "AddAppInstallTab(_appInstallTab)",
                "app install in Execution Control");
            Contains(modern, "apps.Add(_microsoft365Tab)",
                "m365 in Software group");
            Contains(modern, "AddPhaseBPaletteEntries",
                "ctrl+k deep entries");

            string appHelper = RepoFile(Path.Combine(
                "Optimizer", "AppInstallControlHelper.cs"));
            NotContains(appHelper, "SetWindowsUpdateBlocked",
                "no windows update blocking in first version");
            Contains(appHelper, "IsKnownPolicy",
                "restore allowlist present");
            Contains(appHelper, "SaveBackupEntry",
                "backup before policy change");

            string m365 = RepoFile(Path.Combine(
                "Optimizer", "Microsoft365Helper.cs"));
            Contains(m365, "MaskEmails(item.Detail)",
                "report masks emails at boundary");
            Contains(m365, "OutlookAccountEmails",
                "masked accounts source");

            string printerPanel = RepoFile(Path.Combine(
                "Optimizer", "Controls", "PrinterPanel.cs"));
            Contains(printerPanel, "Cancel every queued job",
                "cancel jobs confirms");
            Contains(printerPanel, "Restart the Print Spooler",
                "restart spooler confirms");

            string about = RepoFile(Path.Combine(
                "Optimizer", "AboutContent.PhaseB.cs"));
            Contains(about, "\"deviceDriverTab\"", "printer about host");
            Contains(about, "\"microsoft365Tab\"", "m365 about host");
            Contains(about, "\"executionControlTab\"",
                "app install about host");

            string csproj = RepoFile(Path.Combine(
                "Optimizer", "Optimizer.csproj"));
            foreach (string file in new[] { "PrinterHelper.cs",
                "Controls\\PrinterPanel.cs", "Microsoft365Helper.cs",
                "Controls\\Microsoft365Panel.cs",
                "AppInstallControlHelper.cs",
                "Controls\\AppInstallControlPanel.cs",
                "Controls\\GroupedPanelUi.cs",
                "AboutContent.PhaseB.cs" })
            {
                string needle = "Compile Include=\"" + file + "\"";
                int first = csproj.IndexOf(needle,
                    StringComparison.Ordinal);
                True(first >= 0, "csproj has " + file);
                True(csproj.IndexOf(needle, first + 1,
                    StringComparison.Ordinal) < 0,
                    "csproj unique " + file);
            }
        }

        static void TestMonitoringUrlValidation()
        {
            string error;
            True(MonitoringHelper.ValidateHttpsUrl(
                "https://monitor.example.com/api/v1/inventory",
                out error), "https endpoint accepted");
            True(MonitoringHelper.ValidateHttpsUrl(
                "https://192.0.2.10:8443/api/v1/inventory",
                out error), "https IP endpoint accepted");
            foreach (string bad in new[] {
                "http://monitor.example.com/api/v1/inventory",
                "http://localhost:8088/api/v1/inventory",
                "http://127.0.0.1:8088/api/v1/inventory",
                "ftp://monitor.example.com/inventory",
                "monitor.example.com/api/v1/inventory",
                "https://user:pass@monitor.example.com/inventory",
                "https://monitor.example.com/inventory#frag",
                "", "   ", null })
            {
                True(!MonitoringHelper.ValidateHttpsUrl(bad, out error),
                    "rejected: " + (bad ?? "<null>"));
                True(!string.IsNullOrEmpty(error),
                    "honest error for: " + (bad ?? "<null>"));
            }
            True(MonitoringHelper.SendTimeoutSeconds > 0 &&
                 MonitoringHelper.SendTimeoutSeconds <= 60,
                "bounded send timeout");
        }

        static void TestMonitoringMaskingDefaults()
        {
            MonitoringHelper.Settings d =
                MonitoringHelper.DefaultSettings();
            Equal("", d.Endpoint, "blank default endpoint");
            Equal("", d.GrafanaUrl, "blank default grafana");
            True(!d.Enabled, "monitoring default off");
            True(string.IsNullOrEmpty(d.TokenProtected),
                "no default token");

            Equal("****3456",
                MonitoringHelper.MaskSerial("ABC123456"),
                "serial keeps last 4");
            Equal("****", MonitoringHelper.MaskSerial("AB12"),
                "short serial fully masked");
            Equal(null, MonitoringHelper.MaskSerial(""),
                "empty serial stays empty");
            Equal(null, MonitoringHelper.MaskSerial(null),
                "null serial stays null");
            Equal("192.168.1.*", MonitoringHelper.MaskIp("192.168.1.50"),
                "ipv4 last octet masked");
            Equal("10.0.0.*", MonitoringHelper.MaskIp("10.0.0.5"),
                "ipv4 masked shape");
            NotContains(MonitoringHelper.MaskIp("2001:db8:85a3::1"),
                "85a3", "ipv6 groups masked");
            Equal("***", MonitoringHelper.MaskIp("not-an-ip"),
                "invalid ip masked");

            // Payload skeleton (what Preview shows and Send posts)
            // never carries a token, even if one is saved.
            d.TokenProtected = "SENTINEL-PROTECTED-TOKEN";
            string payload = MonitoringHelper.SkeletonPayload(d)
                .ToString();
            NotContains(payload, "SENTINEL-PROTECTED-TOKEN",
                "token not in payload preview");
            NotContains(payload.ToLowerInvariant(), "\"token\"",
                "no token field in payload");
            NotContains(payload, "192.168.1.50",
                "no unmasked ip in payload");

            Equal("server said *** ok",
                MonitoringHelper.Redact(
                    "server said SECRET-TOKEN ok", "SECRET-TOKEN"),
                "token redacted from server text");
            Equal("plain", MonitoringHelper.Redact("plain", null),
                "redact without secret is identity");
        }

        static void TestPhaseCTextRules()
        {
            string modern = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.ModernTabs.cs"));
            Contains(modern, "MakeLazyPage(\"monitoringTab\"",
                "monitoring lazy page");
            Contains(modern, "AttachMonitoringTab",
                "monitoring attached to existing host");
            Contains(modern, "ShowMonitoringSubTab",
                "monitoring ctrl+k routing");
            string reports = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.ReportsAlerts.cs"));
            Contains(reports, "AttachMonitoringTab();",
                "monitoring in Reports, Alerts & Audit host");

            string helper = RepoFile(Path.Combine(
                "Optimizer", "MonitoringHelper.cs"));
            string panel = RepoFile(Path.Combine(
                "Optimizer", "Controls", "MonitoringPanel.cs"));
            foreach (string text in new[] { helper, panel })
            {
                NotContains(text, "10.10.10.10",
                    "no hardcoded internal address");
                NotContains(text, "http://",
                    "no plain-http address or example");
            }
            Contains(helper, "Uri.UriSchemeHttps",
                "https required");
            Contains(helper, "DataProtectionScope.CurrentUser",
                "token DPAPI current user");
            Contains(helper, "DeleteConfig",
                "delete configuration supported");
            Contains(helper, "MaskSerial(Text(o, \"SerialNumber\"))",
                "bios serial masked in payload");
            Contains(helper, "MaskIp(ip.Address.ToString())",
                "ip masked in payload");
            Contains(panel, "Delete Configuration",
                "delete config button");
            Contains(panel, "Preview Payload",
                "preview payload button");
            Contains(panel, "if (!Save()) return;",
                "failed save never falls through to send");
            Contains(panel, "Confirm(string.Format(",
                "confirm before send");
            NotContains(panel, "_enabled",
                "no auto-send toggle");
            NotContains(helper, "AuditChainHelper.Append(\"MonitoringSend\",\n                            token",
                "token never audit-logged");

            string about = RepoFile(Path.Combine(
                "Optimizer", "AboutContent.PhaseC.cs"));
            Contains(about, "\"applicationConfigTab\"",
                "monitoring about in reports workspace");
            Contains(about, "集中监控", "monitoring about zh-Hans");

            string csproj = RepoFile(Path.Combine(
                "Optimizer", "Optimizer.csproj"));
            foreach (string file in new[] { "MonitoringHelper.cs",
                "Controls\\MonitoringPanel.cs",
                "AboutContent.PhaseC.cs" })
            {
                string needle = "Compile Include=\"" + file + "\"";
                int first = csproj.IndexOf(needle,
                    StringComparison.Ordinal);
                True(first >= 0, "csproj has " + file);
                True(csproj.IndexOf(needle, first + 1,
                    StringComparison.Ordinal) < 0,
                    "csproj unique " + file);
            }

            // Rename: Utilities & Files everywhere user-visible,
            // internal host name may stay.
            string main = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.cs"));
            foreach (string text in new[] { modern, main, reports })
                NotContains(text, "Cleanup & Files",
                    "old group name gone from UI/Ctrl+K");
            Contains(modern, "Utilities & Files",
                "new group name in navigation");
            Contains(modern, "Tiện ích & Tệp", "new group name VI");
            Contains(modern, "实用工具与文件", "new group name zh-Hans");
            Contains(modern, "cleanupFilesHostTab",
                "internal host name unchanged");
        }

        static string RepoFile(string relative)
        {
            DirectoryInfo dir = new DirectoryInfo(
                AppDomain.CurrentDomain.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, relative);
                if (File.Exists(candidate)) return File.ReadAllText(candidate);
                dir = dir.Parent;
            }
            throw new Exception("source file not found: " + relative);
        }

        static void TestNavigationTextRules()
        {
            string main = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.cs"));
            int portable = main.IndexOf(
                "SafeInit(\"InitPortableAppsTab\"", StringComparison.Ordinal);
            int combine = main.IndexOf(
                "SafeInit(\"CombineNavigationWorkspaces\"",
                StringComparison.Ordinal);
            int supp = main.IndexOf("SafeInit(\"InitSuppC\"",
                StringComparison.Ordinal);
            int setup = main.IndexOf("SafeInit(\"SetupNavigation\"",
                StringComparison.Ordinal);
            int about = main.IndexOf("SafeInit(\"InitAboutTabs\"",
                StringComparison.Ordinal);
            True(portable >= 0 && combine > portable,
                "grouping after Portable/License/Secure/Utilities exist");
            True(supp > combine && setup > supp && about > setup,
                "grouping before SuppC/SetupNavigation/About");
            string modern = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.ModernTabs.cs"));
            int initModern = modern.IndexOf("void InitModernTabs()",
                StringComparison.Ordinal);
            int initEnd = modern.IndexOf("TabPage _cleanupFilesHostTab;",
                StringComparison.Ordinal);
            True(initModern >= 0 && initEnd > initModern &&
                 modern.Substring(initModern, initEnd - initModern)
                     .IndexOf("SafeInit(\"CombineNavigationWorkspaces\"",
                         StringComparison.Ordinal) < 0,
                "grouping not inside InitModernTabs");
            Contains(main, "SelectWorkspacePage(diagnosticsTab)",
                "Ctrl+K commands/errors nested routing");
            Contains(main, "AddDeepPaletteEntries(entries)",
                "Ctrl+K deep entries registered");
            string pdfPanel = RepoFile(Path.Combine(
                "Optimizer", "Controls", "PdfToolsPanel.cs"));
            int build = pdfPanel.IndexOf("void BuildUi()",
                StringComparison.Ordinal);
            int hover = pdfPanel.IndexOf("void Hover(Control",
                StringComparison.Ordinal);
            string buildUi = pdfPanel.Substring(build, hover - build);
            foreach (string kept in new[] { "Merge PDFs...",
                "Extract Pages...", "Split PDF...", "Delete Pages...",
                "Rotate Pages...", "Reorder Pages...", "Edit Metadata..." })
                Contains(buildUi, kept, "PDF basic keeps " + kept);
            foreach (string removed in new[] { "Visual Editor...",
                "Protect PDF...", "Unlock PDF...", "Watermark...",
                "Page Numbers...", "Compress PDF...", "Add Text...",
                "Signature Stamp..." })
                True(buildUi.IndexOf(removed, StringComparison.Ordinal) < 0,
                    "PDF basic hides " + removed);
            string portablePanel = RepoFile(Path.Combine(
                "Optimizer", "Controls", "PortableAppsPanel.cs"));
            True(portablePanel.IndexOf("Copy Offline",
                    StringComparison.Ordinal) < 0 &&
                 portablePanel.IndexOf("portable_apps",
                    StringComparison.Ordinal) < 0,
                "Portable panel links-only");
            Contains(portablePanel, "Official Page",
                "Portable official page button");
            string packageScript = RepoFile(Path.Combine(
                "scripts", "package-release.ps1"));
            foreach (string removed in new[] { "IncludePortable",
                "portable.txt", "README-PORTABLE", "_portable.zip" })
                True(packageScript.IndexOf(removed,
                    StringComparison.Ordinal) < 0,
                    "no portable ZIP packaging: " + removed);
            string coreHelper = RepoFile(Path.Combine(
                "Optimizer", "CoreHelper.cs"));
            True(coreHelper.IndexOf("PortableMode",
                    StringComparison.Ordinal) < 0,
                "no portable data mode");
            string diagnostics = RepoFile(Path.Combine(
                "Optimizer", "Controls", "DiagnosticsPanel.cs"));
            Contains(diagnostics, "Lệnh hữu ích",
                "Useful Commands tab visible");
            Contains(diagnostics, "Useful Commands",
                "Useful Commands EN tab");
        }

        static void TestTenGroupNavigation()
        {
            string main = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.cs"));
            string modern = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.ModernTabs.cs"));
            string about = RepoFile(Path.Combine(
                "Optimizer", "AboutContent.cs"));
            string sidebar = RepoFile(Path.Combine(
                "Optimizer", "Controls", "SidebarNav.cs"));

            // Exactly ten sidebar groups, approved sample order.
            string[] groups = { "overviewTab", "securityHostTab",
                "appsHostTab", "cleanupFilesHostTab", "pingerTab",
                "indiciumTab", "deviceDriverTab", "restoreUndoTab",
                "applicationConfigTab", "optionsTab", "projectAboutTab" };
            int orderAt = main.IndexOf("Approved 10 groups; Security right after Overview",
                StringComparison.Ordinal);
            True(orderAt >= 0, "10-group order present");
            int cursor = orderAt;
            foreach (string group in groups)
            {
                int at = main.IndexOf("\"" + group + "\"", cursor,
                    StringComparison.Ordinal);
                True(at > cursor, "group order contains " + group);
                cursor = at;
            }
            Contains(main, "ShowGroupHeaders = false",
                "sidebar entries are the groups, no module headers");
            Contains(sidebar, "ShowGroupHeaders",
                "sidebar header switch exists");
            // Sidebar mirrors TabPages (approved order), never
            // Controls creation order (orphans below Options bug).
            Contains(sidebar, "foreach (TabPage p in _tabs.TabPages)",
                "sidebar uses TabPages order");
            True(!sidebar.Contains("foreach (Control c in _tabs.Controls)"),
                "sidebar never uses Controls order");
            Contains(main, "never below Options",
                "orphan pages inserted before About/Options");
            // Main About page before Options: in-app README with
            // every group, admin intro and support links, 3 langs.
            string projectAbout = RepoFile(Path.Combine(
                "Optimizer", "Controls", "ProjectAboutPanel.cs"));
            foreach (string marker in new[] {
                "About the project and its admin",
                "Về dự án và người quản trị",
                "Feature tree and architecture",
                "1 · Overview", "2 · Security", "3 · Software",
                "4 · Utilities & Files", "5 · Network",
                "6 · Hardware & Diagnostics", "7 · Devices & Driver",
                "8 · History & Recovery", "9 · Reports",
                "10 · Options, About and Ctrl+K",
                "Safety by design", "SUPPORT_WHATSAPP_URL",
                "SUPPORT_TELEGRAM_URL", "SUPPORT_EMAIL_URL",
                "GITHUB_REPO" })
                Contains(projectAbout, marker,
                    "main About contains " + marker);
            Contains(main, "InitProjectAboutTab",
                "main About tab created before navigation");
            // Approved sample: main About LAST below Options, ISO
            // vertical About, balanced Portable grid, main features.
            Contains(projectAbout, "IsoSections", "ISO vertical About");
            Contains(projectAbout, "chapter.feature",
                "hierarchical About numbering");
            Contains(projectAbout, "\"Contents\"", "About contents TOC");
            Contains(projectAbout, "below Options", "About below Options");
            string portable = RepoFile(Path.Combine(
                "Optimizer", "Controls", "PortableAppsPanel.cs"));
            Contains(portable, "Draw.SI(1240) ? 3", "Portable 3 columns");
            Contains(portable, "MatchesChip", "Portable filter chips");
            Contains(portable, "Short card (approved sample)",
                "Portable short cards, details on hover");
            True(portable.IndexOf("Label desc = WrapLabel",
                StringComparison.Ordinal) < 0,
                "Portable cards carry no long description");
            // Production matches approved sample tokens/geometry.
            string palette = RepoFile(Path.Combine(
                "Optimizer", "Theme", "Palette.cs"));
            foreach (string token in new[] { "#F6F8FC", "#EEF3FB",
                "#DDE6F4", "#2F6BFF", "CardRadius = 14",
                "ControlRadius = 10" })
                Contains(palette, token, "approved sample token " + token);
            string moonTabs = RepoFile(Path.Combine(
                "Optimizer", "Controls", "MoonTabs.cs"));
            Contains(moonTabs, "selected filled accent with white text",
                "approved sample selected tab");
            Contains(sidebar, "_expandedWidth = 225",
                "approved sample sidebar width");
            string overview = RepoFile(Path.Combine(
                "Optimizer", "Controls", "OverviewPanel.cs"));
            // Owner 2026-12-20: Security shortcut removed; action
            // cluster spreads full width (6 equal columns, 3 narrow).
            True(!overview.Contains("Navigate(\"security\")"),
                "Overview Security button removed");
            Contains(overview, "overview-actions-fullwidth",
                "Overview actions full width");
            Contains(overview, "mode == 0 ? 3 : 6",
                "Overview actions equal columns");
            Contains(main, "OpenHelpdeskQuickTools",
                "main Quick Tools wired");
            Contains(main, "IT Quick Tools & Support Bundle",
                "main Quick Tools entry");

            // Grouping runs after SuppC, before navigation + About.
            int supp = main.IndexOf("SafeInit(\"InitSuppC\"",
                StringComparison.Ordinal);
            int ten = main.IndexOf("SafeInit(\"CombineTenGroups\"",
                StringComparison.Ordinal);
            int setup = main.IndexOf("SafeInit(\"SetupNavigation\"",
                StringComparison.Ordinal);
            int aboutAt = main.IndexOf("SafeInit(\"InitAboutTabs\"",
                StringComparison.Ordinal);
            True(supp >= 0 && ten > supp && setup > ten &&
                 aboutAt > setup,
                "10-group pass order SuppC -> groups -> nav -> About");

            // Inventory mapping: every moved workspace has a home.
            foreach (string moved in new[] {
                "MovePageToGroup(_cleanupFilesHostTab, registryFixerTab",
                "MovePageToGroup(_cleanupFilesHostTab, integratorTab",
                "MovePageToGroup(applicationConfigTab, cloudTab",
                "_hardwareTabs.TabPages.Add(diskActivityTab)",
                "universalTab, advancedTab, executionControlTab",
                "cisBenchmarkTab, browserAccountTab, yaraScannerTab",
                "playbooksTab" })
                Contains(modern, moved, "inventory mapping " + moved);

            // Group titles EN/VI/zh-Hans, short, no ellipsis.
            foreach (string title in new[] {
                "Hardware & Diagnostics", "Phần cứng & Chẩn đoán",
                "硬件与诊断", "Devices & Driver", "Thiết bị & Driver",
                "设备与驱动", "Security", "Bảo mật", "安全",
                "History & Recovery", "Lịch sử & Khôi phục", "历史与恢复",
                "Reports", "Báo cáo", "报告", "Network", "Mạng", "网络" })
            {
                Contains(modern, title, "group title " + title);
                True(title.Length <= 24 && !title.Contains("...") &&
                     !title.Contains("\u2026"),
                    "group title short, no ellipsis: " + title);
            }

            // About constituents merge into one About per host.
            foreach (string host in new[] { "securityHostTab",
                "cleanupFilesHostTab", "indiciumTab",
                "applicationConfigTab" })
                Contains(about, "\"" + host + "\"",
                    "about constituents for " + host);
            Contains(about, "\"registryFixerTab\", \"integratorTab\"",
                "registry/integrator about merged");
            Contains(about, "\"diskActivityTab\"",
                "folder activity about merged");
            Contains(about, "\"cloudTab\"", "cloud about merged");

            // Ctrl+K deep entries for moved pages + nested removal.
            foreach (string entry in new[] { "General Tweaks",
                "Advanced Tweaks", "Execution Control", "CIS Benchmark",
                "YARA Scanner", "Playbooks", "Registry Fixer",
                "Integrator", "Folder Activity", "Cloud Readiness" })
                Contains(main, entry, "Ctrl+K entry " + entry);
            foreach (string removal in new[] {
                "RemoveWorkspacePage(universalTab)",
                "RemoveWorkspacePage(integratorTab)",
                "RemoveWorkspacePage(advancedTab)" })
                Contains(main, removal, "nested removal " + removal);
            Contains(modern, "return tabCollection;",
                "main strip is always the sidebar strip");
            Contains(modern, "securityInner.SelectedIndexChanged",
                "security inner selection refreshes title/filter");
        }

        static void TestBrowserQuickInspection()
        {
            // URL heuristics: HTTPS clean, HTTP/shortlink/IP/brand flagged.
            UrlVerdict clean = BrowserQuickInspectionHelper.EvaluateUrl(
                "https://www.google.com/search?q=test", null);
            Equal("LOW", clean.Level, "https known domain low");
            True(BrowserQuickInspectionHelper.EvaluateUrl(
                "http://example.com/login", null).Score >= 30,
                "plain http flagged");
            True(BrowserQuickInspectionHelper.EvaluateUrl(
                "https://bit.ly/abc123", null).Score >= 30,
                "shortlink flagged");
            True(BrowserQuickInspectionHelper.EvaluateUrl(
                "https://192.168.1.50/login", null).Score >= 30,
                "ip host flagged");
            True(BrowserQuickInspectionHelper.EvaluateUrl(
                "https://paypal-secure.example.xyz/login", null)
                    .Score >= 60,
                "brand look-alike high attention");
            Equal("HIGH-ATTENTION", BrowserQuickInspectionHelper
                .EvaluateUrl("javascript:alert(1)", null).Level,
                "non-http scheme rejected");

            // Local allow/block policy wins over heuristics.
            UrlPolicy policy = new UrlPolicy();
            policy.Block.Add("evil.example.com");
            policy.Allow.Add("intranet.example.com");
            Equal("BLOCKED", BrowserQuickInspectionHelper.EvaluateUrl(
                "https://login.evil.example.com/", policy).Level,
                "block policy matches subdomain");
            Equal("ALLOWED", BrowserQuickInspectionHelper.EvaluateUrl(
                "http://intranet.example.com/", policy).Level,
                "allow policy matches subdomain");
            Equal("example.com", BrowserQuickInspectionHelper
                .NormalizeDomain("https://www.example.com/path"),
                "normalize domain from url");
            Equal("example.com.vn", BrowserQuickInspectionHelper
                .RegistrableDomain("login.example.com.vn"),
                "registrable domain com.vn");

            // Bookmark export escapes and drops unsafe schemes;
            // import preview dedupes without changing anything.
            List<BookmarkItem> items = new List<BookmarkItem> {
                new BookmarkItem { Title = "A <b>", Url =
                    "https://example.com/?a=1&b=2" },
                new BookmarkItem { Title = "Bad", Url =
                    "javascript:alert(1)" }
            };
            string html = BrowserQuickInspectionHelper
                .ExportBookmarksHtml(items);
            Contains(html, "https://example.com/?a=1&amp;b=2",
                "bookmark export escapes url");
            NotContains(html, "javascript:",
                "bookmark export drops unsafe scheme");
            string file = Path.Combine(root, "bookmarks.html");
            File.WriteAllText(file, html);
            List<BookmarkItem> parsed = BrowserQuickInspectionHelper
                .ParseBookmarkFile(file);
            Equal(1, parsed.Count, "bookmark html parse count");

            // Hard safety boundary in source: metadata columns only,
            // never password tables or cookie values/tokens.
            string helper = RepoFile(Path.Combine(
                "Optimizer", "BrowserQuickInspectionHelper.cs"));
            foreach (string forbidden in new[] {
                "encrypted_value", "FROM logins", "moz_logins",
                "password_value", "SELECT value", "value FROM cookies",
                "value FROM moz_cookies" })
                NotContains(helper, forbidden,
                    "never reads secrets: " + forbidden);
            Contains(helper, "host_key, expires_utc, is_secure",
                "chromium cookie metadata only");
            Contains(helper, "host, expiry, isSecure, isHttpOnly",
                "firefox cookie metadata only");
            Contains(helper, "IsBrowserRunning(profile)",
                "writes require browser closed");
            Contains(helper, "BackupFile(dbPath, profile)",
                "cookie delete backs up first");
            string panel = RepoFile(Path.Combine(
                "Optimizer", "Controls",
                "BrowserQuickInspectionPanel.cs"));
            Contains(panel, "Confirm cookie deletion",
                "cookie delete confirms");
            Contains(panel, "Import preview",
                "bookmark import preview");
            string browserPanel = RepoFile(Path.Combine(
                "Optimizer", "Controls",
                "BrowserAccountSecurityPanel.cs"));
            Contains(browserPanel, "_quickLoadedOnce",
                "quick inspection lazy");
            Contains(browserPanel, "SelectQuickInspectionTab",
                "ctrl+k target exists");
            string main = RepoFile(Path.Combine(
                "Optimizer", "Forms", "MainForm.cs"));
            Contains(main, "Browser Quick Inspection",
                "ctrl+k entry registered");
            string about = RepoFile(Path.Combine(
                "Optimizer", "AboutContent.Hardening.cs"));
            Contains(about, "Browser Quick Inspection",
                "about section EN");
            Contains(about, "Kiểm tra nhanh trình duyệt",
                "about section VI");
            Contains(about, "浏览器快速检查", "about section zh-Hans");
            string csproj = RepoFile(Path.Combine(
                "Optimizer", "Optimizer.csproj"));
            foreach (string fileName in new[] {
                "BrowserQuickInspectionHelper.cs",
                "Controls\\BrowserQuickInspectionPanel.cs" })
            {
                string needle = "Compile Include=\"" + fileName + "\"";
                int first = csproj.IndexOf(needle,
                    StringComparison.Ordinal);
                True(first >= 0, "csproj has " + fileName);
                True(csproj.IndexOf(needle, first + 1,
                    StringComparison.Ordinal) < 0,
                    "csproj unique " + fileName);
            }
        }

        static void TestUiShortTabs()
        {
            string[] samples = { "1 \u00b7 Browser & Extensions", "2 \u00b7 Trình duyệt & Tiện ích",
                "9 \u00b7 Lệnh hữu ích", "10 \u00b7 Thông báo lỗi & Khắc phục", "Giới thiệu" };
            foreach (string sample in samples)
            {
                string shortText = MoonTabs.ShortTabText(sample);
                if (string.IsNullOrEmpty(shortText) || shortText.Contains("...") || shortText.Contains("\u2026"))
                    throw new Exception("ellipsis/empty tab: " + sample);
                if (shortText.Length > 22) throw new Exception("tab too long: " + shortText);
            }
        }

        static void TestMoonTabsResizeStable()
        {
            // Build 166 startup hang guard: repeated resize +
            // UpdateTabItemSize must settle, never feedback-loop.
            using (MoonTabs tabs = new MoonTabs())
            {
                for (int i = 1; i <= 9; i++)
                    tabs.TabPages.Add(new System.Windows.Forms.TabPage(i + " \u00b7 Tab " + i));
                tabs.Width = 800;
                tabs.UpdateTabItemSize();
                System.Drawing.Size first = tabs.ItemSize;
                for (int i = 0; i < 50; i++)
                {
                    tabs.Width = 800 + (i % 2);
                    tabs.UpdateTabItemSize();
                }
                tabs.Width = 800;
                tabs.UpdateTabItemSize();
                if (tabs.ItemSize != first)
                    throw new Exception("ItemSize not stable: " + first + " -> " + tabs.ItemSize);
                if (!tabs.Multiline) throw new Exception("tabs must stay multiline");
            }
        }

        static void TestUiBanner()
        {
            using (System.Windows.Forms.Panel header = PanelUi.Header("Cat", "Title", "Description text wraps"))
            {
                foreach (System.Windows.Forms.Control c in header.Controls)
                {
                    System.Windows.Forms.Label label = c as System.Windows.Forms.Label;
                    if (label != null && label.ForeColor == ThemeManager.Current.Danger)
                        throw new Exception("description must not be red");
                    if (label != null && label.AutoEllipsis)
                        throw new Exception("description must not ellipsis");
                }
            }
        }

        static void TestUrlFileCheckAndAboutAudit()
        {
            Equal("bad.example.com", UrlFileCheckHelper.ParseHostLine("0.0.0.0 bad.example.com"), "hostfile parse");
            True(UrlFileCheckHelper.ParseHostLine("# comment").Length == 0, "hostfile comment");
            True(UrlFileCheckHelper.ParseHostLine("127.0.0.1 localhost").Length == 0, "hostfile localhost skipped");
            string vt = UrlFileCheckHelper.VirusTotalSearchUrl("abc def");
            True(vt.StartsWith("https://www.virustotal.com/gui/search/") && vt.Contains("abc%20def"), "VT manual link");
            Equal("PE executable (MZ)", UrlFileCheckHelper.DetectType(new byte[] { 0x4D, 0x5A, 0x90, 0 }), "magic PE");
            Equal("PDF document", UrlFileCheckHelper.DetectType(new byte[] { 0x25, 0x50, 0x44, 0x46 }), "magic PDF");
            True(UrlFileCheckHelper.IsExecutableExtension(".exe") && !UrlFileCheckHelper.IsExecutableExtension(".pdf"), "exec ext");
            string disguised = Path.Combine(root, "invoice.pdf.exe");
            File.WriteAllBytes(disguised, new byte[] { 0x4D, 0x5A, 1, 2, 3 });
            var r = UrlFileCheckHelper.CheckFile(disguised, false, false, CancellationToken.None);
            True(r.Score >= 30 && r.Findings.Count > 0, "double-extension disguise flagged");
            string clean = Path.Combine(root, "note.txt");
            File.WriteAllText(clean, "hello");
            var r2 = UrlFileCheckHelper.CheckFile(clean, false, false, CancellationToken.None);
            Equal(64, r2.Sha256.Length, "hash computed");
            bool honest = false;
            foreach (string f in r2.Findings) if (f.Contains("not a guarantee")) honest = true;
            True(honest || r2.Score > 0, "honest not-guarantee");
            string helper = RepoFile(Path.Combine("Optimizer", "UrlFileCheckHelper.cs"));
            NotContains(helper, "virustotal.com/api", "no VT API");
            NotContains(helper, "x-apikey", "no VT key");
            Contains(helper, "DisableRemediation", "Defender no auto-remediate");
            string yaraPanel = RepoFile(Path.Combine("Optimizer", "Controls", "YaraScannerPanel.cs"));
            Contains(yaraPanel, "SelectUrlFileCheckTab", "lazy URL/File tab");
            string main = RepoFile(Path.Combine("Optimizer", "Forms", "MainForm.cs"));
            Contains(main, "URL / File Check (offline)", "Ctrl+K URL/File");
            string[] groups = { "overviewTab", "appsHostTab", "cleanupFilesHostTab", "pingerTab",
                "indiciumTab", "deviceDriverTab", "securityHostTab", "restoreUndoTab",
                "applicationConfigTab", "optionsTab" };
            foreach (string g in groups)
            {
                var sections = AboutContent.For(g);
                True(sections != null && sections.Length >= 3, "About sections " + g);
                foreach (var sec in sections)
                {
                    True(!string.IsNullOrEmpty(sec.TitleEn) && !string.IsNullOrEmpty(sec.TitleVi)
                        && !string.IsNullOrEmpty(sec.TitleZh), "About titles EN/VI/zh " + g);
                    True(!string.IsNullOrEmpty(sec.BodyEn) && !string.IsNullOrEmpty(sec.BodyVi)
                        && !string.IsNullOrEmpty(sec.BodyZh), "About bodies EN/VI/zh " + g);
                }
            }
            string hardening = RepoFile(Path.Combine("Optimizer", "AboutContent.Hardening.cs"));
            Contains(hardening, "6 · URL / File Check", "URL/File About");
            Contains(hardening, "6 · Browser Quick Inspection", "Browser About");
            Contains(hardening, "5 · Certificates", "Certificates About numbered");
            NotContains(hardening, "The five tabs follow", "YARA count current");
            string allAbout = hardening
                + RepoFile(Path.Combine("Optimizer", "AboutContent.Maintenance.cs"))
                + RepoFile(Path.Combine("Optimizer", "AboutContent.PhaseB.cs"))
                + RepoFile(Path.Combine("Optimizer", "AboutContent.PhaseC.cs"));
            NotContains(allAbout, "Reports, Alerts & Audit", "About group names current");
            NotContains(allAbout, "Devices & Drivers", "About device group current");
            Contains(allAbout, "no visual editor", "PDF basic-only About");
            Contains(allAbout, "HTTPS is required", "Monitoring HTTPS About");
            // Inventory has no nested About; group About covers it.
            string hwPanel = RepoFile(Path.Combine(
                "Optimizer", "Controls", "HardwarePanel.cs"));
            Contains(hwPanel, "No nested About inside Inventory",
                "Inventory nested About removed");
            string networkTools = RepoFile(Path.Combine(
                "Optimizer", "Controls", "NetworkToolsPanel.cs"));
            Contains(networkTools, "Open Cloudflare Speed Test",
                "official speed test one click");
            NotContains(networkTools, "speed.cloudflare.com/__down",
                "no unauthorized speed download endpoint");
            NotContains(networkTools, "speed.cloudflare.com/__up",
                "no unauthorized speed upload endpoint");
            foreach (string nested in new[] { "CopyQueuePanel.cs", "DiskHealthPanel.cs",
                "FileCompressorPanel.cs", "HardwareTestPanel.cs",
                "UsbHistoryPanel.cs" })
            {
                string src = RepoFile(Path.Combine("Optimizer", "Controls", nested));
                Contains(src, "About first", "nested About first " + nested);
                Contains(src, "SelectedTab", "nested landing functional " + nested);
            }
        }
}
}
