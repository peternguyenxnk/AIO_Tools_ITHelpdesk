using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Optimizer;

namespace Optimizer.Tests {
    /// <summary>
    /// P1 unit-test harness (2026-12-19): a plain console program with
    /// asserts and an exit code (0 = all pass, 1 = any failure), so CI
    /// needs no NuGet test framework restore. It links only pure
    /// source files from Optimizer\ (ByteSize formatting, AppLog, and
    /// the extracted AssetIdHelper / CisScoreHelper /
    /// ImageCompressionLevels / ReportRedactionText /
    /// CatalogValidation / BuildStampNaming, plus P2 DxgiAdapterHelper
    /// pure formatting, NavGroupLayout and P3 CloudReadinessCore)
    /// - no WinForms, no admin,
    /// no network, no secrets, deterministic inputs. The only files it
    /// writes are its own log-rotation fixtures under the test exe's
    /// logs folder, cleaned up afterwards.
    ///
    /// Usage: Optimizer.Tests.exe [repoRoot]
    /// When repoRoot is given (CI passes the checkout root), the
    /// build-stamp checks also assert that scripts\verify-package.ps1
    /// and .github\workflows\build.yml still carry the same naming
    /// fragments BuildStampNaming enforces, so the PowerShell gate and
    /// the C# rule cannot drift apart silently.
    /// </summary>
    internal static class Program {
        static int _passed;
        static int _failed;
        static string _group = string.Empty;

        static int Main(string[] args)
        {
            Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
            Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;
            string repoRoot = args != null && args.Length > 0 ? args[0] : null;

            Console.WriteLine("AIO Tools IT Helpdesk - Optimizer.Tests (P1 unit tests)");
            RunGroup("ByteSize formatting (bytes/GiB)", ByteSizeTests);
            RunGroup("Report redaction", ReportRedactionTests);
            RunGroup("Asset ID", AssetIdTests);
            RunGroup("CIS scoring", CisScoringTests);
            RunGroup("DXGI adapter formatting (pure)", DxgiTests);
            RunGroup("Sidebar group-header layout (pure)", NavGroupLayoutTests);
            RunGroup("Compression levels", CompressionLevelTests);
            RunGroup("AppLog redaction + rotation", AppLogTests);
            RunGroup("Selftest catalog validation", CatalogValidationTests);
            RunGroup("Build-stamp naming", delegate { BuildStampTests(repoRoot); });
            RunGroup("Update version compare + SHA256SUMS", UpdateCheckTests);
            RunGroup("PDF page selection + rotate + compress levels",
                delegate { PdfSelectionTests(repoRoot); });
            RunGroup("Cloud readiness core (P3, no server)",
                delegate { CloudReadinessTests(repoRoot); });

            Console.WriteLine("RESULT: " + _passed + " passed, " + _failed + " failed");
            Console.WriteLine(_failed == 0 ? "TESTS PASS (exit 0)" : "TESTS FAIL (exit 1)");
            return _failed == 0 ? 0 : 1;
        }

        static void RunGroup(string name, Action body)
        {
            _group = name;
            Console.WriteLine("-- " + name);
            try { body(); }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("FAIL [" + name + "] unexpected " +
                    ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void Check(string name, bool condition)
        {
            Check(name, condition, string.Empty);
        }

        static void Check(string name, bool condition, string detail)
        {
            if (condition) { _passed++; Console.WriteLine("PASS " + name); }
            else
            {
                _failed++;
                Console.WriteLine("FAIL [" + _group + "] " + name +
                    (string.IsNullOrEmpty(detail) ? string.Empty : " - " + detail));
            }
        }

        static void Eq(string name, string expected, string actual)
        {
            Check(name, string.Equals(expected, actual, StringComparison.Ordinal),
                "expected '" + expected + "', got '" + (actual ?? "(null)") + "'");
        }

        static void Eq(string name, long expected, long actual)
        {
            Check(name, expected == actual,
                "expected " + expected + ", got " + actual);
        }

        static void Near(string name, double expected, double actual, double tolerance)
        {
            Check(name, Math.Abs(expected - actual) <= tolerance,
                "expected " + expected.ToString(CultureInfo.InvariantCulture) +
                ", got " + actual.ToString(CultureInfo.InvariantCulture));
        }

        // ---------------- ByteSize ----------------

        static void ByteSizeTests()
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            Eq("1 GiB is 1073741824 bytes", 1073741824L,
                (long)ByteSize.FromGibiBytes(1).Bytes);
            Eq("1 GB is 1000000000 bytes (decimal, not GiB)", 1000000000L,
                (long)ByteSize.FromGigaBytes(1).Bytes);
            Near("1073741824 bytes is 1 GiB", 1.0,
                ByteSize.FromBytes(1073741824).GibiBytes, 0.0000001);
            Near("1 GiB is about 1.074 GB", 1.073741824,
                ByteSize.FromGibiBytes(1).GigaBytes, 0.0000001);
            Eq("binary format 1.5 GiB", "1.5 GiB",
                ByteSize.FromGibiBytes(1.5).ToString("0.##", inv, true));
            Eq("decimal format 1.5 GB", "1.5 GB",
                ByteSize.FromGigaBytes(1.5).ToString("0.##", inv));
            Eq("explicit GiB format", "2 GiB",
                ByteSize.FromMebiBytes(2048).ToString("0.## GiB", inv));
            Eq("1023 bytes stays bytes (binary)", "1023 B",
                ByteSize.FromBytes(1023).ToString("0.##", inv, true));
            Eq("1024 bytes is 1 KiB (binary)", "1 KiB",
                ByteSize.FromBytes(1024).ToString("0.##", inv, true));
            Eq("1000 bytes is 1 KB (decimal)", "1 KB",
                ByteSize.FromBytes(1000).ToString("0.##", inv));
            Eq("zero formats as 0 b (largest whole unit fallback)", "0 b",
                ByteSize.FromBytes(0).ToString("0.##", inv, true));
            Eq("largest binary symbol for 3 TiB", "TiB",
                ByteSize.FromTebiBytes(3).LargestWholeNumberBinarySymbol);
            Eq("parse 1.5 GiB", 1610612736L,
                (long)ByteSize.Parse("1.5 GiB", inv).Bytes);
            Eq("parse 2 KB decimal", 2000L,
                (long)ByteSize.Parse("2 KB", inv).Bytes);
            ByteSize parsed;
            Check("TryParse rejects nonsense",
                !ByteSize.TryParse("not a size", NumberStyles.Float, inv, out parsed));
            Check("TryParse accepts 512 MiB",
                ByteSize.TryParse("512 MiB", NumberStyles.Float, inv, out parsed) &&
                (long)parsed.Bytes == 536870912L);
            Check("comparison 1 GiB > 1 GB",
                ByteSize.FromGibiBytes(1) > ByteSize.FromGigaBytes(1));
            Check("equality 1024 KiB == 1 MiB",
                ByteSize.FromKibiBytes(1024) == ByteSize.FromMebiBytes(1));
        }

        // ---------------- Report redaction ----------------

        static string RedactAll(string text)
        {
            return ReportRedactionText.Redact(text, true, true, true, true, "jdoe");
        }

        static void ReportRedactionTests()
        {
            string r = RedactAll("host 192.168.1.20 dns 8.8.8.8");
            Check("IPv4 masked", r.IndexOf("192.168", StringComparison.Ordinal) < 0 &&
                r.IndexOf("[IP redacted]", StringComparison.Ordinal) >= 0, r);
            r = RedactAll("addr fe80::1ff:fe23:4567 end");
            Check("IPv6 compressed masked",
                r.IndexOf("fe80", StringComparison.Ordinal) < 0, r);
            r = RedactAll(@"profile C:\Users\jdoe\Documents\file.txt");
            Check("profile path user masked",
                r.IndexOf("jdoe", StringComparison.Ordinal) < 0 &&
                r.IndexOf(@"C:\Users\[user redacted]", StringComparison.Ordinal) >= 0, r);
            r = RedactAll("operator CONTOSO\\jdoe logged on; jdoe again");
            Check("DOMAIN\\user and standalone user masked",
                r.IndexOf("jdoe", StringComparison.Ordinal) < 0 &&
                r.IndexOf("CONTOSO", StringComparison.Ordinal) < 0, r);
            r = RedactAll(@"tools\yara64.exe stays");
            Check("relative tool path is not mistaken for DOMAIN\\user",
                r.IndexOf(@"tools\yara64.exe", StringComparison.Ordinal) >= 0, r);
            r = RedactAll("SSID: HomeNet5G password=hunter2dummy");
            Check("SSID and password masked",
                r.IndexOf("HomeNet5G", StringComparison.Ordinal) < 0 &&
                r.IndexOf("hunter2dummy", StringComparison.Ordinal) < 0, r);
            r = RedactAll("Serial Number: ABC123XYZ Service Tag: 7XK2P93");
            Check("serial and service tag masked",
                r.IndexOf("ABC123XYZ", StringComparison.Ordinal) < 0 &&
                r.IndexOf("7XK2P93", StringComparison.Ordinal) < 0, r);
            r = ReportRedactionText.Redact("host 10.0.0.5 user jdoe",
                false, false, false, false, "jdoe");
            Eq("all toggles off leaves text unchanged",
                "host 10.0.0.5 user jdoe", r);
            r = ReportRedactionText.Redact("host 10.0.0.5 user jdoe",
                true, false, false, false, "jdoe");
            Check("only IP toggle masks only IPs",
                r.IndexOf("10.0.0.5", StringComparison.Ordinal) < 0 &&
                r.IndexOf("jdoe", StringComparison.Ordinal) >= 0, r);
            Eq("null text becomes empty", string.Empty,
                ReportRedactionText.Redact(null, true, true, true, true, "jdoe"));
            Eq("empty text stays empty", string.Empty,
                ReportRedactionText.Redact(string.Empty, true, true, true, true, "jdoe"));
        }

        // ---------------- Asset ID ----------------

        static void AssetIdTests()
        {
            // Known vector: SHA-256 of "PC-TEST-01|ABC123XYZ".
            Eq("known SHA-256 vector",
                "211c0c343cab0db5aa31181a6566a5a7479a2519f793e2a1b5e3a7fec413bcad",
                AssetIdHelper.ComputeAssetId("PC-TEST-01", "ABC123XYZ"));
            Eq("case and surrounding spaces do not change the ID",
                AssetIdHelper.ComputeAssetId("PC-TEST-01", "ABC123XYZ"),
                AssetIdHelper.ComputeAssetId(" pc-test-01 ", " abc123xyz "));
            Eq("missing serial uses NO-SERIAL material",
                "27a6412cbec3e6264b7f2d28d7603faa9aa928b20c6a81ebea21cbade123799b",
                AssetIdHelper.ComputeAssetId("PC-TEST-01", null));
            Eq("blank serial equals missing serial",
                AssetIdHelper.ComputeAssetId("PC-TEST-01", null),
                AssetIdHelper.ComputeAssetId("PC-TEST-01", "   "));
            Check("different serial gives different ID",
                AssetIdHelper.ComputeAssetId("PC-TEST-01", "ABC123XYZ") !=
                AssetIdHelper.ComputeAssetId("PC-TEST-01", "XYZ789ABC"));
            Eq("short form AST-XXXXXX-XXXXXX", "AST-211C0C-343CAB",
                AssetIdHelper.ShortAssetId(
                    AssetIdHelper.ComputeAssetId("PC-TEST-01", "ABC123XYZ")));
            Eq("short form of unknown ID", "AST-UNKNOWN",
                AssetIdHelper.ShortAssetId(null));
            Eq("short form of too-short ID", "AST-UNKNOWN",
                AssetIdHelper.ShortAssetId("abc123"));
            Check("placeholder serial rejected",
                !AssetIdHelper.IsUsableSerial("To be filled by O.E.M."));
            Check("placeholder serial rejected case-insensitively",
                !AssetIdHelper.IsUsableSerial("default string"));
            Check("all-zero serial rejected",
                !AssetIdHelper.IsUsableSerial("00000000"));
            Check("blank serial rejected", !AssetIdHelper.IsUsableSerial("  "));
            Check("two-character serial rejected",
                !AssetIdHelper.IsUsableSerial("AB"));
            Check("real-looking serial accepted",
                AssetIdHelper.IsUsableSerial("ABC123XYZ"));
        }

        // ---------------- CIS scoring ----------------

        static CisScoreInput Cis(string level, bool compliant, bool notApplicable)
        {
            return new CisScoreInput
            {
                Level = level,
                IsCompliant = compliant,
                IsNotApplicable = notApplicable
            };
        }

        static void CisScoringTests()
        {
            CisScoreResult s = CisScoreHelper.Compute(null);
            Check("null list scores zero without throwing",
                s.Total == 0 && s.Percent == 0 && s.PerItemWeightPercent == 0);
            s = CisScoreHelper.Compute(new List<CisScoreInput>());
            Check("empty list scores zero", s.Total == 0 && s.Applicable == 0);

            List<CisScoreInput> controls = new List<CisScoreInput>
            {
                Cis("L1", true, false), Cis("L1", true, false),
                Cis("L1", false, false), Cis("L1", true, true),
                Cis("L2", false, false), Cis("L2", true, true)
            };
            s = CisScoreHelper.Compute(controls);
            Eq("total counts every control", 6, s.Total);
            Eq("N/A excluded from applicable", 4, s.Applicable);
            Eq("pass count", 2, s.Pass);
            Eq("fail count", 2, s.Fail);
            Eq("N/A count", 2, s.NotApplicable);
            Eq("percent is PASS/applicable x100", 50, s.Percent);
            Near("equal per-item weight", 25.0, s.PerItemWeightPercent, 0.0001);
            Eq("Level 1 pass", 2, s.Level1Pass);
            Eq("Level 1 applicable excludes N/A", 3, s.Level1Applicable);
            Eq("Level 2 pass", 0, s.Level2Pass);
            Eq("Level 2 applicable excludes N/A", 1, s.Level2Applicable);

            s = CisScoreHelper.Compute(new List<CisScoreInput>
            {
                Cis("L1", true, false), Cis("L1", true, false),
                Cis("L1", false, false)
            });
            Eq("percent rounds (2/3 = 67)", 67, s.Percent);

            s = CisScoreHelper.Compute(new List<CisScoreInput>
            {
                Cis("L1", true, true), Cis("L2", true, true)
            });
            Check("all N/A scores 0 percent, never PASS",
                s.Applicable == 0 && s.Pass == 0 && s.Percent == 0);

            // P2: Microsoft-baseline (MS-BL) items join the equal-weight
            // total and get their own subscore; MS N/A is excluded.
            s = CisScoreHelper.Compute(new List<CisScoreInput>
            {
                Cis("L1", true, false), Cis("L2", false, false),
                Cis("MS", true, false), Cis("MS", true, false),
                Cis("MS", false, false), Cis("MS", true, true)
            });
            Eq("MS total counts every control", 6, s.Total);
            Eq("MS N/A excluded from applicable", 5, s.Applicable);
            Eq("MS pass joins total pass", 3, s.Pass);
            Eq("MS percent is PASS/applicable x100", 60, s.Percent);
            Near("MS equal per-item weight", 20.0, s.PerItemWeightPercent, 0.0001);
            Eq("Microsoft subscore pass", 2, s.MicrosoftPass);
            Eq("Microsoft subscore applicable excludes N/A", 3, s.MicrosoftApplicable);
            Eq("MS does not leak into Level 1", 1, s.Level1Applicable);
            Eq("MS does not leak into Level 2", 1, s.Level2Applicable);
        }

        // ---------------- DXGI pure formatting (P2) ----------------

        static void DxgiTests()
        {
            Eq("DXGI 0 bytes", "0 GiB", DxgiAdapterHelper.FormatMemory(0));
            Eq("DXGI 512 MiB", "512 MiB",
                DxgiAdapterHelper.FormatMemory(512UL * 1024 * 1024));
            Eq("DXGI 8 GiB", "8.0 GiB",
                DxgiAdapterHelper.FormatMemory(8UL * 1024 * 1024 * 1024));
            Eq("DXGI 16 GiB not wrapped like AdapterRAM", "16.0 GiB",
                DxgiAdapterHelper.FormatMemory(16UL * 1024 * 1024 * 1024));

            DxgiAdapterHelper.AdapterInfo gpu = new DxgiAdapterHelper.AdapterInfo
            {
                Description = "Test GPU",
                DedicatedVideoMemory = 8UL * 1024 * 1024 * 1024,
                DedicatedSystemMemory = 0,
                SharedSystemMemory = 4UL * 1024 * 1024 * 1024,
                Flags = 0
            };
            string summary = DxgiAdapterHelper.MemorySummary(gpu);
            Check("DXGI summary names dedicated VRAM",
                summary.IndexOf("dedicated VRAM 8.0 GiB", StringComparison.Ordinal) >= 0);
            Check("DXGI summary names shared separately",
                summary.IndexOf("shared system 4.0 GiB", StringComparison.Ordinal) >= 0);
            Check("DXGI summary total is dedicated+shared here",
                summary.IndexOf("total graphics 12.0 GiB", StringComparison.Ordinal) >= 0);
            Check("DXGI summary warns shared is not installed VRAM",
                summary.IndexOf("not installed VRAM", StringComparison.Ordinal) >= 0);
            Check("DXGI null summary is honest",
                DxgiAdapterHelper.MemorySummary(null).IndexOf(
                    "not available", StringComparison.Ordinal) >= 0);
            Eq("DXGI hardware kind", "hardware adapter",
                DxgiAdapterHelper.KindText(gpu));
            gpu.Flags = 2u; // DXGI_ADAPTER_FLAG_SOFTWARE
            Check("DXGI software flag detected", gpu.IsSoftware);
            Check("DXGI software kind labelled, not a physical GPU",
                DxgiAdapterHelper.KindText(gpu).IndexOf(
                    "software adapter", StringComparison.Ordinal) >= 0);
            gpu.Flags = 1u; // DXGI_ADAPTER_FLAG_REMOTE
            Eq("DXGI remote kind", "remote adapter",
                DxgiAdapterHelper.KindText(gpu));

            DxgiAdapterHelper.AdapterInfo software =
                new DxgiAdapterHelper.AdapterInfo { Description = "WARP", Flags = 2u };
            DxgiAdapterHelper.AdapterInfo hardware =
                new DxgiAdapterHelper.AdapterInfo { Description = "GPU", Flags = 0u };
            Check("DXGI FirstHardware skips software adapter",
                object.ReferenceEquals(hardware, DxgiAdapterHelper.FirstHardware(
                    new List<DxgiAdapterHelper.AdapterInfo> { software, hardware })));
            Check("DXGI FirstHardware falls back to software-only list",
                object.ReferenceEquals(software, DxgiAdapterHelper.FirstHardware(
                    new List<DxgiAdapterHelper.AdapterInfo> { software })));
            Check("DXGI FirstHardware null list",
                DxgiAdapterHelper.FirstHardware(null) == null);
            Check("DXGI FirstHardware empty list",
                DxgiAdapterHelper.FirstHardware(
                    new List<DxgiAdapterHelper.AdapterInfo>()) == null);
        }

        // ---------------- Sidebar group headers (P2) ----------------

        static void NavGroupLayoutTests()
        {
            List<string> modules = new List<string>
            {
                "Overview", "Overview", "Hardening", "Security", "Security",
                "Reporting", "System"
            };
            NavGroupLayout.Result r = NavGroupLayout.Compute(
                modules, 50, 40, 2, 26, true);
            Eq("nav headers at each module change", 5, r.Headers.Count);
            Eq("nav first header before item 0", 0, r.Headers[0].BeforeIndex);
            Eq("nav first header module", "Overview", r.Headers[0].Module);
            Eq("nav Hardening header before item 2", 2, r.Headers[1].BeforeIndex);
            Eq("nav System header before last item", 6, r.Headers[4].BeforeIndex);
            Eq("nav first item below first header", 76, r.ItemY[0]);
            Eq("nav second item after gap", 118, r.ItemY[1]);
            Eq("nav item after header offset", 186, r.ItemY[2]);
            Check("nav item Y strictly increases",
                r.ItemY[0] < r.ItemY[1] && r.ItemY[1] < r.ItemY[2] &&
                r.ItemY[2] < r.ItemY[3] && r.ItemY[5] < r.ItemY[6]);
            Eq("nav content height ends after last item + gap",
                r.ItemY[6] + 42, r.ContentHeight);

            r = NavGroupLayout.Compute(modules, 50, 40, 2, 26, false);
            Eq("nav no headers when hidden", 0, r.Headers.Count);
            Eq("nav first item at top offset without headers", 50, r.ItemY[0]);
            Eq("nav content height without headers", 50 + 7 * 42, r.ContentHeight);

            r = NavGroupLayout.Compute(null, 50, 40, 2, 26, true);
            Eq("nav null list has no headers", 0, r.Headers.Count);
            Eq("nav null list has no items", 0, r.ItemY.Length);
            Eq("nav null list content is top offset", 50, r.ContentHeight);
            r = NavGroupLayout.Compute(new List<string>(), 50, 40, 2, 26, true);
            Eq("nav empty list content is top offset", 50, r.ContentHeight);

            // A repeated module run gets its own header (why Options is
            // its own System group instead of repeating Utilities).
            r = NavGroupLayout.Compute(new List<string>
                { "Utilities", "Reporting", "Utilities" }, 0, 40, 2, 26, true);
            Eq("nav repeated run repeats header", 3, r.Headers.Count);
        }

        // ---------------- Compression levels ----------------

        static void CompressionLevelTests()
        {
            Eq("Light quality 92", 92,
                ImageCompressionLevels.QualityFor(ImageCompressionLevel.Light));
            Eq("Balanced quality 80", 80,
                ImageCompressionLevels.QualityFor(ImageCompressionLevel.Balanced));
            Eq("Strong quality 62", 62,
                ImageCompressionLevels.QualityFor(ImageCompressionLevel.Strong));
            Eq("Light keeps dimensions (max side 0)", 0,
                ImageCompressionLevels.MaxSideFor(ImageCompressionLevel.Light));
            Eq("Balanced max side 2560", 2560,
                ImageCompressionLevels.MaxSideFor(ImageCompressionLevel.Balanced));
            Eq("Strong max side 1600", 1600,
                ImageCompressionLevels.MaxSideFor(ImageCompressionLevel.Strong));
            Check("quality strictly decreases Light>Balanced>Strong",
                ImageCompressionLevels.QualityFor(ImageCompressionLevel.Light) >
                ImageCompressionLevels.QualityFor(ImageCompressionLevel.Balanced) &&
                ImageCompressionLevels.QualityFor(ImageCompressionLevel.Balanced) >
                ImageCompressionLevels.QualityFor(ImageCompressionLevel.Strong));
            Check("DescribeLevel names quality and cap",
                ImageCompressionLevels.DescribeLevel(ImageCompressionLevel.Balanced)
                    .IndexOf("80", StringComparison.Ordinal) >= 0 &&
                ImageCompressionLevels.DescribeLevel(ImageCompressionLevel.Balanced)
                    .IndexOf("2560", StringComparison.Ordinal) >= 0);
            Check("jpg/png/tiff supported, case-insensitive",
                ImageCompressionLevels.IsSupportedInput("photo.JPG") &&
                ImageCompressionLevels.IsSupportedInput("scan.tiff") &&
                ImageCompressionLevels.IsSupportedInput("a.png"));
            Check("webp and exe not supported inputs",
                !ImageCompressionLevels.IsSupportedInput("a.webp") &&
                !ImageCompressionLevels.IsSupportedInput("a.exe") &&
                !ImageCompressionLevels.IsSupportedInput("noextension"));
            Check("IsWebP detects .webp only",
                ImageCompressionLevels.IsWebP("a.WEBP") &&
                !ImageCompressionLevels.IsWebP("a.jpg"));
            Eq("saved text 50.0%", "50.0%",
                ImageCompressionLevels.SavedText("OK", 2000, 1000));
            Eq("saved text negative when file grew", "-25.0%",
                ImageCompressionLevels.SavedText("OK", 1000, 1250));
            Eq("saved text dash when not OK", "-",
                ImageCompressionLevels.SavedText("SKIPPED", 2000, 1000));
            Eq("saved text dash when before is zero", "-",
                ImageCompressionLevels.SavedText("OK", 0, 0));
        }

        // ---------------- AppLog ----------------

        static void AppLogTests()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string logDir = AppLog.LogDirectory;
            bool isolated = !string.IsNullOrEmpty(baseDir) &&
                !string.IsNullOrEmpty(logDir) &&
                logDir.StartsWith(baseDir.TrimEnd('\\', '/'),
                    StringComparison.OrdinalIgnoreCase);
            Check("log folder is the test exe folder (test isolation)",
                isolated, "logDir=" + (logDir ?? "(null)"));
            if (!isolated) return; // never seed/clean a real user log folder

            string appLog = AppLog.AppLogPath;
            string[] files = new string[]
            {
                appLog, appLog + ".1", appLog + ".2", appLog + ".3", appLog + ".4"
            };
            try
            {
                foreach (string f in files)
                    if (File.Exists(f)) File.Delete(f);

                // Seed archives with markers and an oversized current log
                // (> 5 MB cap) so the next write must rotate .3 away,
                // .2 -> .3, .1 -> .2, app.log -> .1.
                File.WriteAllText(appLog + ".1", "ARCHIVE-ONE");
                File.WriteAllText(appLog + ".2", "ARCHIVE-TWO");
                File.WriteAllText(appLog + ".3", "ARCHIVE-THREE");
                using (FileStream fs = new FileStream(appLog, FileMode.Create,
                    FileAccess.Write, FileShare.None))
                {
                    byte[] chunk = new byte[64 * 1024];
                    for (int i = 0; i < chunk.Length; i++) chunk[i] = (byte)'x';
                    long written = 0;
                    long target = 5L * 1024L * 1024L + 1024L;
                    while (written < target)
                    {
                        fs.Write(chunk, 0, chunk.Length);
                        written += chunk.Length;
                    }
                }

                AppLog.Info("tests",
                    "token=dummysecretvalue password: dummysecret2 " +
                    "url https://example.invalid/hook?key=dummysecret3 " +
                    new string('y', 5000));

                Check("rotation keeps exactly 3 archives",
                    File.Exists(appLog + ".1") && File.Exists(appLog + ".2") &&
                    File.Exists(appLog + ".3") && !File.Exists(appLog + ".4"));
                Check("oversized log became .1",
                    new FileInfo(appLog + ".1").Length >= 5L * 1024L * 1024L);
                Eq("old .1 shifted to .2", "ARCHIVE-ONE",
                    File.ReadAllText(appLog + ".2"));
                Eq("old .2 shifted to .3", "ARCHIVE-TWO",
                    File.ReadAllText(appLog + ".3"));
                string current = File.ReadAllText(appLog);
                Check("new log is small after rotation", current.Length < 10000,
                    "length=" + current.Length);
                Check("secret values redacted in log",
                    current.IndexOf("dummysecret", StringComparison.Ordinal) < 0 &&
                    current.IndexOf("[redacted]", StringComparison.Ordinal) >= 0,
                    current.Length > 300 ? current.Substring(0, 300) : current);
                Check("URL query redacted in log",
                    current.IndexOf("?[redacted]", StringComparison.Ordinal) >= 0);
                Check("long message truncated in log",
                    current.IndexOf("[truncated]", StringComparison.Ordinal) >= 0);
            }
            finally
            {
                foreach (string f in files)
                {
                    try { if (File.Exists(f)) File.Delete(f); }
                    catch { /* cleanup is best effort; fixtures are ours */ }
                }
            }
        }

        // ---------------- Catalog validation ----------------

        static CatalogEntryInput Entry(string scope, string[] labels,
            string english, string vietnamese)
        {
            return new CatalogEntryInput
            {
                Scope = scope,
                Labels = labels,
                English = english,
                Vietnamese = vietnamese
            };
        }

        static void CatalogValidationTests()
        {
            string detail;
            List<CatalogEntryInput> ok = new List<CatalogEntryInput>
            {
                Entry("PanelA", new string[] { "Refresh now", "L\u00e0m m\u1edbi" }, "EN", "VN"),
                Entry("PanelB", new string[] { "Refresh now" }, "EN", "VN")
            };
            Check("same label in different scopes is not a duplicate",
                CatalogValidation.Validate(ok, out detail), detail);
            Check("detail reports entry/label counts",
                detail.IndexOf("2 entries, 3 label variants",
                    StringComparison.Ordinal) >= 0, detail);

            List<CatalogEntryInput> dup = new List<CatalogEntryInput>
            {
                Entry("PanelA", new string[] { "Apply Changes" }, "EN", "VN"),
                Entry("PanelA", new string[] { "apply changes (3)" }, "EN", "VN")
            };
            Check("duplicate after normalization (case + dynamic count) fails",
                !CatalogValidation.Validate(dup, out detail) &&
                detail.IndexOf("duplicate PanelA", StringComparison.Ordinal) >= 0,
                detail);

            List<CatalogEntryInput> glyphDup = new List<CatalogEntryInput>
            {
                Entry("PanelA", new string[] { "\u25B6 Run scan" }, "EN", "VN"),
                Entry("PanelA", new string[] { "Run scan" }, "EN", "VN")
            };
            Check("duplicate after glyph stripping fails",
                !CatalogValidation.Validate(glyphDup, out detail), detail);

            List<CatalogEntryInput> emptyText = new List<CatalogEntryInput>
            {
                Entry("PanelA", new string[] { "Run" }, "EN", "  ")
            };
            Check("empty VN text fails",
                !CatalogValidation.Validate(emptyText, out detail) &&
                detail.IndexOf("empty EN/VN", StringComparison.Ordinal) >= 0,
                detail);

            List<CatalogEntryInput> noLabels = new List<CatalogEntryInput>
            {
                Entry("PanelA", new string[0], "EN", "VN")
            };
            Check("entry without labels fails",
                !CatalogValidation.Validate(noLabels, out detail) &&
                detail.IndexOf("no labels", StringComparison.Ordinal) >= 0, detail);

            Eq("normalize trims, lowers, strips glyph and count",
                "apply changes",
                CatalogValidation.NormalizeLabel("  \u25B6 Apply   Changes (12) "));
            Eq("normalize keeps leading plus", "+ add",
                CatalogValidation.NormalizeLabel("+ Add"));
            Eq("normalize null is empty", string.Empty,
                CatalogValidation.NormalizeLabel(null));
        }

        // ---------------- Build-stamp naming ----------------

        static void BuildStampTests(string repoRoot)
        {
            Eq("NormalizeVersion strips leading v", "1.0.3",
                BuildStampNaming.NormalizeVersion("v1.0.3"));
            Eq("NormalizeVersion trims and strips V", "1.0.3",
                BuildStampNaming.NormalizeVersion("  V1.0.3 "));
            Eq("NormalizeVersion leaves plain version", "1.0.3",
                BuildStampNaming.NormalizeVersion("1.0.3"));
            Check("IsVersion accepts X.Y.Z", BuildStampNaming.IsVersion("1.0.3"));
            Check("IsVersion rejects v-prefix, partial and junk",
                !BuildStampNaming.IsVersion("v1.0.3") &&
                !BuildStampNaming.IsVersion("1.0") &&
                !BuildStampNaming.IsVersion("1.0.3.4") &&
                !BuildStampNaming.IsVersion(null));

            string version;
            Check("published exe name parses",
                BuildStampNaming.TryParsePublishedExeVersion(
                    "AIO_Helpdesk_1.0.3.exe", out version) && version == "1.0.3");
            Check("dev exe name does not parse as published",
                !BuildStampNaming.TryParsePublishedExeVersion(
                    "Optimizer.exe", out version));
            Check("stamped exe name does not parse as published (exe stays clean)",
                !BuildStampNaming.TryParsePublishedExeVersion(
                    "AIO_Helpdesk_1.0.3_b20261219.0016.42.exe", out version));

            Check("clean release ZIP accepted",
                BuildStampNaming.IsCleanZipName("AIO_Helpdesk_1.0.3.zip", "1.0.3"));
            Check("stamped CI ZIP accepted",
                BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3_b20261219.0016.42.zip", "1.0.3"));
            Check("stamped ZIP is not clean and clean ZIP is not stamped",
                !BuildStampNaming.IsCleanZipName(
                    "AIO_Helpdesk_1.0.3_b20261219.0016.42.zip", "1.0.3") &&
                !BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3.zip", "1.0.3"));
            Check("wrong version rejected",
                !BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.2_b20261219.0016.42.zip", "1.0.3") &&
                !BuildStampNaming.IsCleanZipName("AIO_Helpdesk_1.0.2.zip", "1.0.3"));
            Check("malformed stamps rejected",
                !BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3_b2026121.0016.42.zip", "1.0.3") &&
                !BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3_b20261219.016.42.zip", "1.0.3") &&
                !BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3_b20261219.0016.zip", "1.0.3") &&
                !BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3_20261219.0016.42.zip", "1.0.3") &&
                !BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3_b20261219.0016.42.zip.bak", "1.0.3"));
            Check("run number may be multi-digit",
                BuildStampNaming.IsStampedZipName(
                    "AIO_Helpdesk_1.0.3_b20261219.2359.12345.zip", "1.0.3"));

            if (string.IsNullOrEmpty(repoRoot))
            {
                Console.WriteLine("INFO repoRoot not given; script/workflow " +
                    "naming tie-in checks skipped (CI passes the checkout root)");
                return;
            }
            string verify = ReadRepoFile(repoRoot,
                Path.Combine("scripts", "verify-package.ps1"));
            Check("verify-package.ps1 carries the stamped pattern",
                verify != null &&
                verify.IndexOf(@"_b\d{8}\.\d{4}\.\d+\.zip",
                    StringComparison.Ordinal) >= 0);
            Check("verify-package.ps1 carries the clean pattern",
                verify != null &&
                verify.IndexOf(@"^AIO_Helpdesk_${escapedVersion}\.zip$",
                    StringComparison.Ordinal) >= 0);
            string buildYml = ReadRepoFile(repoRoot,
                Path.Combine(".github", "workflows", "build.yml"));
            Check("build.yml stamps UTC yyyyMMdd.HHmm + run_number",
                buildYml != null &&
                buildYml.IndexOf("yyyyMMdd.HHmm", StringComparison.Ordinal) >= 0 &&
                buildYml.IndexOf("github.run_number", StringComparison.Ordinal) >= 0);
        }

        static string ReadRepoFile(string repoRoot, string relativePath)
        {
            try
            {
                string path = Path.Combine(repoRoot, relativePath);
                if (!File.Exists(path)) return null;
                return File.ReadAllText(path, Encoding.UTF8);
            }
            catch { return null; }
        }
        // ---------------- Update check (P1) ----------------

        static void UpdateCheckTests()
        {
            Eq("normalize v-prefix", "1.0.3",
                UpdateCheckHelper.NormalizeVersion("v1.0.3"));
            Eq("normalize missing patch", "1.2.0",
                UpdateCheckHelper.NormalizeVersion("1.2"));
            Eq("normalize prerelease suffix ignored", "1.0.4",
                UpdateCheckHelper.NormalizeVersion("1.0.4-preview.1"));
            Check("reject empty version",
                UpdateCheckHelper.NormalizeVersion("") == null);
            Check("reject non-numeric version",
                UpdateCheckHelper.NormalizeVersion("latest") == null);
            Check("reject negative component",
                UpdateCheckHelper.NormalizeVersion("1.-1.0") == null);
            Check("1.0.3 newer than 1.0.2",
                UpdateCheckHelper.IsNewer("v1.0.3", "1.0.2"));
            Check("1.0.3 not newer than itself",
                !UpdateCheckHelper.IsNewer("1.0.3", "1.0.3"));
            Check("1.0.2 not newer than 1.0.3",
                !UpdateCheckHelper.IsNewer("1.0.2", "1.0.3"));
            Check("1.10.0 newer than 1.9.9 (numeric, not lexical)",
                UpdateCheckHelper.IsNewer("1.10.0", "1.9.9"));
            Check("unparseable latest is never newer",
                !UpdateCheckHelper.IsNewer("garbage", "1.0.3"));
            Check("compare equal with v and missing patch",
                UpdateCheckHelper.CompareVersions("v1.2", "1.2.0") == 0);

            Eq("expected zip asset", "AIO_Helpdesk_1.0.3.zip",
                UpdateCheckHelper.ExpectedZipAssetName("v1.0.3"));
            Eq("select exact zip over others", "AIO_Helpdesk_1.0.3.zip",
                UpdateCheckHelper.SelectZipAsset(new string[] {
                    "SHA256SUMS.txt", "AIO_Helpdesk_1.0.2.zip",
                    "AIO_Helpdesk_1.0.3.zip" }, "1.0.3"));
            Eq("select fallback zip", "AIO_Helpdesk_1.0.4.zip",
                UpdateCheckHelper.SelectZipAsset(new string[] {
                    "notes.txt", "AIO_Helpdesk_1.0.4.zip" }, "1.0.3"));
            Check("no zip asset returns null",
                UpdateCheckHelper.SelectZipAsset(new string[] {
                    "SHA256SUMS.txt" }, "1.0.3") == null);
            Check("sums asset recognized",
                UpdateCheckHelper.IsSha256SumsAsset("SHA256SUMS.txt"));
            Check("zip is not sums asset",
                !UpdateCheckHelper.IsSha256SumsAsset("AIO_Helpdesk_1.0.3.zip"));

            string hash = new string('a', 64);
            string sums = hash + "  AIO_Helpdesk_1.0.3.zip\n" +
                          new string('b', 64) + " *other.zip\n";
            Eq("find hash in sums", hash,
                UpdateCheckHelper.FindSha256ForFile(
                    sums, "AIO_Helpdesk_1.0.3.zip"));
            Check("missing file in sums returns null",
                UpdateCheckHelper.FindSha256ForFile(
                    sums, "AIO_Helpdesk_9.9.9.zip") == null);
            Check("malformed hash line ignored",
                UpdateCheckHelper.FindSha256ForFile(
                    "zzzz  AIO_Helpdesk_1.0.3.zip",
                    "AIO_Helpdesk_1.0.3.zip") == null);
        }

        // ---------------- PDF page selection (pure) ----------------

        static string JoinPages(List<int> pages)
        {
            List<string> parts = new List<string>();
            foreach (int p in pages) parts.Add((p + 1).ToString(CultureInfo.InvariantCulture));
            return string.Join(",", parts.ToArray());
        }

        static void PdfSelectionTests(string repoRoot)
        {
            List<int> pages;
            string error;
            Check("selection single page",
                PdfPageSelection.TryParse("3", 5, false, out pages, out error) &&
                JoinPages(pages) == "3");
            Check("selection range + single, order kept",
                PdfPageSelection.TryParse("1-3, 5", 5, false, out pages, out error) &&
                JoinPages(pages) == "1,2,3,5");
            Check("selection open range to end",
                PdfPageSelection.TryParse("4-", 5, false, out pages, out error) &&
                JoinPages(pages) == "4,5");
            Check("selection duplicates removed",
                PdfPageSelection.TryParse("2,2,1-2", 5, false, out pages, out error) &&
                JoinPages(pages) == "2,1");
            Check("selection empty = all when allowed",
                PdfPageSelection.TryParse("", 3, true, out pages, out error) &&
                JoinPages(pages) == "1,2,3");
            Check("selection empty rejected when not allowed",
                !PdfPageSelection.TryParse("", 3, false, out pages, out error) &&
                error != null);
            Check("selection out of range rejected with count",
                !PdfPageSelection.TryParse("6", 5, false, out pages, out error) &&
                error != null && error.IndexOf("5", StringComparison.Ordinal) >= 0);
            Check("selection backwards range rejected",
                !PdfPageSelection.TryParse("4-2", 5, false, out pages, out error));
            Check("selection nonsense rejected",
                !PdfPageSelection.TryParse("abc", 5, false, out pages, out error));
            Check("selection zero rejected (pages start at 1)",
                !PdfPageSelection.TryParse("0", 5, false, out pages, out error));

            Check("reorder full permutation accepted",
                PdfPageSelection.TryParseOrder("3,1,2", 3, out pages, out error) &&
                JoinPages(pages) == "3,1,2");
            Check("reorder with range accepted",
                PdfPageSelection.TryParseOrder("3,1-2", 3, out pages, out error) &&
                JoinPages(pages) == "3,1,2");
            Check("reorder missing page rejected (no silent loss)",
                !PdfPageSelection.TryParseOrder("3,1", 3, out pages, out error) &&
                error != null &&
                error.IndexOf("Extract", StringComparison.Ordinal) >= 0);
            Check("reorder duplicate page rejected",
                !PdfPageSelection.TryParseOrder("1,1,2", 3, out pages, out error));
            Check("reorder empty rejected with example",
                !PdfPageSelection.TryParseOrder("", 3, out pages, out error) &&
                error != null);

            string rotateError;
            Eq("rotate 0+90", 90,
                PdfPageSelection.NormalizeRotate(0, 90, out rotateError));
            Eq("rotate 270+90 wraps to 0", 0,
                PdfPageSelection.NormalizeRotate(270, 90, out rotateError));
            Eq("rotate 90+270 wraps to 0", 0,
                PdfPageSelection.NormalizeRotate(90, 270, out rotateError));
            PdfPageSelection.NormalizeRotate(0, 45, out rotateError);
            Check("rotate 45 rejected", rotateError != null);

            Check("compress levels described distinctly",
                PdfPageSelection.DescribeCompressLevel(PdfCompressLevel.Fast) !=
                PdfPageSelection.DescribeCompressLevel(PdfCompressLevel.Balanced) &&
                PdfPageSelection.DescribeCompressLevel(PdfCompressLevel.Balanced) !=
                PdfPageSelection.DescribeCompressLevel(PdfCompressLevel.Maximum));

            // AGPL guard: PDFsharp must stay pinned at 6.2.4 (last MIT).
            // 6.5.0+ is AGPL/commercial - updating past 6.2.4 without an
            // owner legal review must fail CI here, loudly.
            if (!string.IsNullOrEmpty(repoRoot))
            {
                string packagesConfig = Path.Combine(repoRoot,
                    "Optimizer", "packages.config");
                Check("packages.config exists for PDF pin guard",
                    File.Exists(packagesConfig), packagesConfig);
                if (File.Exists(packagesConfig))
                {
                    string text = File.ReadAllText(packagesConfig);
                    Check("PDFsharp-GDI pinned exactly 6.2.4 (MIT)",
                        text.IndexOf("id=\"PDFsharp-GDI\" version=\"6.2.4\"",
                            StringComparison.Ordinal) >= 0);
                    Check("no AGPL PDFsharp version in packages.config",
                        text.IndexOf("PDFsharp-GDI\" version=\"6.5",
                            StringComparison.Ordinal) < 0 &&
                        text.IndexOf("PDFsharp\" version=\"6.5",
                            StringComparison.Ordinal) < 0 &&
                        text.IndexOf("version=\"7.",
                            StringComparison.Ordinal) < 0);
                }
                string decision = Path.Combine(repoRoot,
                    "docs", "PDF_LIBRARY_DECISION.md");
                Check("PDF library decision doc exists",
                    File.Exists(decision), decision);
            }
        }

        // ---------------- Cloud readiness core (P3) ----------------
        // No server exists: these checks pin the opt-in defaults
        // (disabled, NO invented endpoint), HTTPS endpoint syntax,
        // payload schema versioning, and the signed-script trust
        // decision. Repo-root checks tie the C# constants to
        // docs/cloud/*.schema.json, .gitignore forbidden patterns,
        // and the pre-push scripts so they cannot drift silently.

        static void CloudReadinessTests(string repoRoot)
        {
            Check("cloud disabled by default (opt-in)",
                !CloudReadinessCore.DefaultEnabled);
            Eq("no invented default endpoint", string.Empty,
                CloudReadinessCore.DefaultEndpoint);
            Eq("default device group empty", string.Empty,
                CloudReadinessCore.DefaultDeviceGroup);

            // Endpoint validation: accept real https, reject the rest.
            Check("valid https endpoint accepted",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://fleet.contoso.internal") == null);
            Check("valid https endpoint with path+port accepted",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://fleet.contoso.internal:8443/api/v1") == null);
            Check("LAN/private https endpoint accepted (self-hosted)",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://192.168.1.50") == null);
            Check("empty endpoint rejected by validator",
                CloudReadinessCore.ValidateHttpsEndpoint("") != null);
            Check("http endpoint rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "http://fleet.contoso.internal") != null);
            Check("relative endpoint rejected",
                CloudReadinessCore.ValidateHttpsEndpoint("fleet.local") != null);
            Check("embedded credentials rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://user:pass@fleet.contoso.internal") != null);
            Check("query string rejected (no tokens in stored URL)",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://fleet.contoso.internal/?token=abc") != null);
            Check("fragment rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://fleet.contoso.internal/#x") != null);
            Check("placeholder example.com rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://fleet.example.com") != null);
            Check("placeholder .invalid rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://fleet.invalid") != null);
            Check("localhost rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://localhost:8443") != null);
            Check("127.0.0.1 rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://127.0.0.1") != null);
            Check("127.5.0.9 loopback range rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://127.5.0.9") != null);
            Check("spaces in endpoint rejected",
                CloudReadinessCore.ValidateHttpsEndpoint(
                    "https://fleet .contoso.internal") != null);
            Eq("normalize endpoint drops trailing slash + default port",
                "https://fleet.contoso.internal/api",
                CloudReadinessCore.NormalizeEndpoint(
                    " HTTPS://Fleet.Contoso.Internal:443/api/ "));
            Eq("normalize empty stays empty", string.Empty,
                CloudReadinessCore.NormalizeEndpoint("  "));

            // Settings / opt-in semantics.
            Check("disabled + empty is the valid default",
                CloudReadinessCore.ValidateSettings(false, "", "") == null);
            Check("enabled without endpoint rejected",
                CloudReadinessCore.ValidateSettings(true, "", "") != null);
            Check("enabled with valid endpoint accepted",
                CloudReadinessCore.ValidateSettings(
                    true, "https://fleet.contoso.internal", "Branch A") == null);
            Check("disabled with dormant bad endpoint rejected",
                CloudReadinessCore.ValidateSettings(
                    false, "http://fleet.contoso.internal", "") != null);
            Check("device group with slash rejected",
                CloudReadinessCore.ValidateSettings(
                    false, "", "Branch/A") != null);
            Check("over-long device group rejected",
                CloudReadinessCore.ValidateSettings(false, "",
                    new string('x', CloudReadinessCore.MaxDeviceGroupLength + 1)) != null);

            // Payload schema versioning.
            Eq("payload schema version is 1", 1L,
                CloudReadinessCore.PayloadSchemaVersion);
            Check("known schemas accepted at v1",
                CloudReadinessCore.IsSupportedPayloadVersion(
                    CloudReadinessCore.FleetInventorySchema, 1) &&
                CloudReadinessCore.IsSupportedPayloadVersion(
                    CloudReadinessCore.AlertSchema, 1) &&
                CloudReadinessCore.IsSupportedPayloadVersion(
                    CloudReadinessCore.AuditSchema, 1));
            Check("future schema version rejected (no silent upgrade)",
                !CloudReadinessCore.IsSupportedPayloadVersion(
                    CloudReadinessCore.AlertSchema, 2));
            Check("unknown schema rejected",
                !CloudReadinessCore.IsSupportedPayloadVersion("aio.unknown", 1));
            Check("valid envelope accepted",
                CloudReadinessCore.ValidatePayloadEnvelope(
                    CloudReadinessCore.AuditSchema, 1,
                    "2026-12-19T01:00:00Z") == null);
            Check("envelope with offset instead of Z rejected",
                CloudReadinessCore.ValidatePayloadEnvelope(
                    CloudReadinessCore.AuditSchema, 1,
                    "2026-12-19T08:00:00+07:00") != null);
            Check("envelope with garbage timestamp rejected",
                CloudReadinessCore.ValidatePayloadEnvelope(
                    CloudReadinessCore.AuditSchema, 1, "yesterdayZ") != null);

            // Signed-script verifier decision (pure part).
            string sha = new string('a', 64);
            Check("valid sha256 hex accepted",
                CloudReadinessCore.IsValidSha256Hex(sha));
            Check("short sha256 rejected",
                !CloudReadinessCore.IsValidSha256Hex("abc123"));
            Check("non-hex sha256 rejected",
                !CloudReadinessCore.IsValidSha256Hex(new string('g', 64)));
            Eq("thumbprint normalization strips separators",
                "AABBCC",
                CloudReadinessCore.NormalizeThumbprint("aa:bb cc"));
            Check("thumbprints match ignoring case/separators",
                CloudReadinessCore.ThumbprintsMatch("AA BB", "aabb"));
            Check("empty pinned thumbprint never matches",
                !CloudReadinessCore.ThumbprintsMatch("", "AABB"));
            Check("valid manifest accepted",
                CloudReadinessCore.ValidateScriptManifest(
                    "Fix-Printer", "1.0.0", sha, "Fix-Printer.ps1",
                    "Fix-Printer.ps1") == null);
            Check("manifest missing name rejected",
                CloudReadinessCore.ValidateScriptManifest(
                    "", "1.0.0", sha, "", "x.ps1") != null);
            Check("manifest bad sha256 rejected",
                CloudReadinessCore.ValidateScriptManifest(
                    "Fix", "1.0.0", "xyz", "", "x.ps1") != null);
            Check("manifest scriptFile path traversal rejected",
                CloudReadinessCore.ValidateScriptManifest(
                    "Fix", "1.0.0", sha, "../evil.ps1", "evil.ps1") != null);
            Check("manifest scriptFile mismatch rejected",
                CloudReadinessCore.ValidateScriptManifest(
                    "Fix", "1.0.0", sha, "Other.ps1", "Fix.ps1") != null);
            Eq("trust: all three required for PASS",
                CloudReadinessCore.VerdictPass,
                CloudReadinessCore.EvaluateScriptTrust(true, true, true));
            Eq("trust: hash mismatch fails first",
                CloudReadinessCore.VerdictHashMismatch,
                CloudReadinessCore.EvaluateScriptTrust(false, true, true));
            Eq("trust: untrusted signature fails",
                CloudReadinessCore.VerdictUntrustedSignature,
                CloudReadinessCore.EvaluateScriptTrust(true, false, true));
            Eq("trust: unpinned signer is NOT APPROVED, not PASS",
                CloudReadinessCore.VerdictSignerNotPinned,
                CloudReadinessCore.EvaluateScriptTrust(true, true, false));

            if (!string.IsNullOrEmpty(repoRoot))
            {
                // Schema files must carry the same const version/name
                // the code emits, or previews and contract drift.
                string[][] schemas = new string[][]
                {
                    new string[] { "docs/cloud/fleet-inventory.schema.json",
                        CloudReadinessCore.FleetInventorySchema },
                    new string[] { "docs/cloud/alert.schema.json",
                        CloudReadinessCore.AlertSchema },
                    new string[] { "docs/cloud/audit.schema.json",
                        CloudReadinessCore.AuditSchema },
                    new string[] { "docs/cloud/script-package-manifest.schema.json",
                        CloudReadinessCore.ScriptPackageSchema }
                };
                foreach (string[] entry in schemas)
                {
                    string text = ReadRepoFile(repoRoot, entry[0]);
                    Check("cloud schema exists: " + entry[0], text != null);
                    if (text != null)
                        Check("cloud schema names " + entry[1],
                            text.IndexOf(entry[1], StringComparison.Ordinal) >= 0);
                }
                string design = ReadRepoFile(repoRoot, "docs/cloud/README.md");
                Check("cloud server design doc exists", design != null);
                if (design != null)
                    Check("cloud design states no server / read-only MVP first",
                        design.IndexOf("read-only", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        design.IndexOf("No server", StringComparison.OrdinalIgnoreCase) >= 0);

                // Repo hygiene tie-ins (P3): forbidden paths stay
                // gitignored and the pre-push gate stays present.
                string gitignore = ReadRepoFile(repoRoot, ".gitignore");
                Check(".gitignore exists", gitignore != null);
                if (gitignore != null)
                {
                    string[] required = new string[]
                    {
                        "02_ProjectDocuments/", "00_Project_MGMT/",
                        "_backup_*/", "config.js", "01_OriginalSourceCode/"
                    };
                    foreach (string pattern in required)
                        Check(".gitignore covers " + pattern,
                            gitignore.IndexOf(pattern,
                                StringComparison.Ordinal) >= 0);
                }
                string prePushSh = ReadRepoFile(repoRoot,
                    "scripts/pre-push-check.sh");
                string prePushPs = ReadRepoFile(repoRoot,
                    "scripts/pre-push-check.ps1");
                Check("pre-push-check.sh exists", prePushSh != null);
                Check("pre-push-check.ps1 exists", prePushPs != null);
                if (prePushSh != null)
                    Check("pre-push .sh checks forbidden staged + version",
                        prePushSh.IndexOf("02_ProjectDocuments",
                            StringComparison.Ordinal) >= 0 &&
                        prePushSh.IndexOf("version.txt",
                            StringComparison.Ordinal) >= 0);
                if (prePushPs != null)
                    Check("pre-push .ps1 checks forbidden staged + version",
                        prePushPs.IndexOf("02_ProjectDocuments",
                            StringComparison.Ordinal) >= 0 &&
                        prePushPs.IndexOf("version.txt",
                            StringComparison.Ordinal) >= 0);
            }
        }

    }
}
