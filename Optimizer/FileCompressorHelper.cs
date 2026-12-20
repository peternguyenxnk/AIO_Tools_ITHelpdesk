using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace Optimizer {
    /// <summary>
    /// File Compressor: certain-only compression with built-in
    /// Windows/.NET codecs, no new dependency. Images JPEG/PNG/BMP/
    /// TIFF via GDI+, PDF via PdfEngine.CompressPdf, Office
    /// docx/xlsx/pptx by recompressing embedded images, and
    /// ZIP/TAR/TAR.GZIP archives for folders/text/log/other files
    /// (TAR is a manual ustar writer; GZIP is System.IO.Compression).
    /// Size estimate before running, limited-parallel batch, and a
    /// before/after report per item. No WebP, animated GIF, 7z, AES
    /// ZIP or video/audio; those are reported honestly.
    /// Guarantees: originals are never overwritten or modified, output
    /// is verified to open before success is reported, and an output
    /// that is not smaller is deleted and reported as not compressible
    /// further instead of being handed over as a fake success.
    /// </summary>
    internal static class FileCompressorHelper {
        internal enum Preset { Email, Web, Archive }
        internal enum ZipLevel { Fast, Balanced, Maximum }
        internal enum ArchiveFormat { Zip, Tar, TarGzip }

        internal sealed class Options {
            public Preset Preset = Preset.Web;
            public ZipLevel ZipLevel = ZipLevel.Balanced;
            public ArchiveFormat Format = ArchiveFormat.Zip;
            public bool StripMetadata = true;
            // 0 = auto (min(4, CPU cores)); clamped to 1..8.
            public int MaxParallel = 0;
        }

        internal sealed class Estimate {
            public string SourcePath;
            public long BeforeBytes;
            // -1 = cannot estimate honestly (PDF/Office content).
            public long EstimatedAfterBytes = -1;
            public string Note;
        }

        internal static int EffectiveParallelism(Options options)
        {
            int wanted = options == null ? 0 : options.MaxParallel;
            if (wanted <= 0)
                wanted = Math.Min(4, Environment.ProcessorCount);
            return Math.Max(1, Math.Min(8, wanted));
        }

        internal sealed class ItemResult {
            public string SourcePath;
            public string OutputPath;
            public long BeforeBytes;
            public long AfterBytes;
            public string Status; // OK / SKIPPED / ERROR
            public string Detail;

            public string SavedText
            {
                get
                {
                    if (Status != "OK" || BeforeBytes <= 0) return "-";
                    double pct = 100.0 * (BeforeBytes - AfterBytes) / BeforeBytes;
                    return pct.ToString("0.0", CultureInfo.InvariantCulture) + "%";
                }
            }
        }

        internal static int JpegQualityFor(Preset preset)
        {
            if (preset == Preset.Email) return 62;
            if (preset == Preset.Web) return 80;
            return 92;
        }

        internal static int MaxSideFor(Preset preset)
        {
            if (preset == Preset.Email) return 1920;
            if (preset == Preset.Web) return 2560;
            return 0; // Archive keeps dimensions
        }

        internal static int PdfIntensityFor(Preset preset)
        {
            if (preset == Preset.Email) return 3;
            if (preset == Preset.Web) return 2;
            return 1;
        }

        internal static string DescribePreset(Preset preset)
        {
            if (preset == Preset.Email)
                return "Email - smallest files for attachments: JPEG quality 62, " +
                    "longest side max 1920 px, GPS/EXIF metadata removed by default. " +
                    "Fine detail can soften; check before sending as evidence.";
            if (preset == Preset.Web)
                return "Web - balanced: JPEG quality 80, longest side max 2560 px. " +
                    "Good saving for photos, reports and uploads.";
            return "Archive - keep quality: JPEG quality 92, original dimensions kept. " +
                "Smallest saving, near-identical look.";
        }

        internal static bool IsImage(string path)
        {
            string ext = Ext(path);
            return ext == ".jpg" || ext == ".jpeg" || ext == ".png" ||
                   ext == ".bmp" || ext == ".gif" || ext == ".tif" || ext == ".tiff";
        }

        internal static bool IsOffice(string path)
        {
            string ext = Ext(path);
            return ext == ".docx" || ext == ".xlsx" || ext == ".pptx" ||
                   ext == ".docm" || ext == ".xlsm" || ext == ".pptm";
        }

        static string Ext(string path)
        {
            return (Path.GetExtension(path) ?? string.Empty).ToLowerInvariant();
        }

        /// <summary>
        /// Compresses a queue (files and/or folders) into outputFolder.
        /// Runs on the caller's thread; reports each finished item;
        /// honours cancellation between items and deletes partial output.
        /// </summary>
        internal static List<ItemResult> CompressBatch(
            IList<string> sources, string outputFolder, Options options,
            CancellationToken token, Action<ItemResult> onItem,
            Action<string> onProgress)
        {
            if (options == null) options = new Options();
            Directory.CreateDirectory(outputFolder);
            ItemResult[] results = new ItemResult[sources.Count];
            int parallelism = EffectiveParallelism(options);
            using (SemaphoreSlim gate = new SemaphoreSlim(parallelism))
            {
                List<Task> tasks = new List<Task>();
                for (int i = 0; i < sources.Count; i++)
                {
                    int index = i;
                    string source = sources[i];
                    tasks.Add(Task.Run(() =>
                    {
                        gate.Wait(token);
                        try
                        {
                            ItemResult item = CompressOne(source,
                                outputFolder, options, token, onProgress);
                            results[index] = item;
                            if (onItem != null) onItem(item);
                        }
                        finally { gate.Release(); }
                    }, token));
                }
                try { Task.WaitAll(tasks.ToArray()); }
                catch (AggregateException ex)
                {
                    foreach (Exception inner in ex.Flatten().InnerExceptions)
                        if (inner is OperationCanceledException)
                            throw new OperationCanceledException();
                    throw;
                }
            }
            token.ThrowIfCancellationRequested();
            List<ItemResult> list = new List<ItemResult>(results);
            int ok = 0;
            long before = 0;
            long after = 0;
            foreach (ItemResult r in list)
            {
                if (r != null && r.Status == "OK")
                { ok++; before += r.BeforeBytes; after += r.AfterBytes; }
            }
            if (ok > 0)
                AuditChainHelper.Append("FileCompressor",
                    "Compressed " + ok + " item(s) at " + options.Preset +
                    "/" + options.Format + " (parallel x" + parallelism +
                    "): " + PanelUi.FormatBytes(before) + " -> " +
                    PanelUi.FormatBytes(after));
            return list;
        }

        /// <summary>Pre-run size estimate. Archive-bound items are
        /// sampled (up to 512 KiB deflated in memory) so the ratio
        /// reflects the real data; images use a pixels x quality
        /// heuristic; PDF/Office return -1 (unknown) instead of a
        /// made-up number. Estimates are labelled as estimates.</summary>
        internal static List<Estimate> EstimateBatch(
            IList<string> sources, Options options, CancellationToken token)
        {
            if (options == null) options = new Options();
            List<Estimate> list = new List<Estimate>();
            foreach (string source in sources)
            {
                token.ThrowIfCancellationRequested();
                list.Add(EstimateOne(source, options));
            }
            return list;
        }

        static Estimate EstimateOne(string source, Options options)
        {
            Estimate estimate = new Estimate { SourcePath = source };
            try
            {
                bool isFolder = Directory.Exists(source);
                if (!isFolder && !File.Exists(source))
                { estimate.Note = "File not found"; return estimate; }
                estimate.BeforeBytes = isFolder
                    ? FolderBytes(source) : new FileInfo(source).Length;
                string ext = Ext(source);
                if (!isFolder && (ext == ".pdf" || IsOffice(source)))
                {
                    estimate.Note = "Depends on embedded images; " +
                        "measured honestly after compression";
                    return estimate;
                }
                if (!isFolder && IsImage(source))
                {
                    estimate.EstimatedAfterBytes =
                        EstimateImageBytes(source, options);
                    estimate.Note = "Estimate from dimensions x preset quality";
                    return estimate;
                }
                if (!isFolder && (ext == ".zip" || ext == ".7z" ||
                    ext == ".rar" || ext == ".gz" || ext == ".webp"))
                {
                    estimate.EstimatedAfterBytes = estimate.BeforeBytes;
                    estimate.Note = "Already compressed; will be skipped";
                    return estimate;
                }
                List<string> files = ArchiveFiles(source, isFolder);
                long headers = 0;
                foreach (string file in files)
                    headers += 512 + ((new FileInfo(file).Length + 511) / 512) * 512
                        - new FileInfo(file).Length;
                if (options.Format == ArchiveFormat.Tar)
                {
                    estimate.EstimatedAfterBytes =
                        estimate.BeforeBytes + headers + 1024;
                    estimate.Note = "TAR stores uncompressed (headers added)";
                    return estimate;
                }
                double ratio = SampleDeflateRatio(files, options.ZipLevel);
                long payload = options.Format == ArchiveFormat.TarGzip
                    ? estimate.BeforeBytes + headers + 1024
                    : estimate.BeforeBytes + files.Count * 100L + 22;
                estimate.EstimatedAfterBytes =
                    Math.Max(64, (long)(payload * ratio));
                estimate.Note = "Estimate from a deflate sample of the real data";
                return estimate;
            }
            catch (Exception ex)
            {
                estimate.Note = "Estimate failed: " + ex.Message;
                return estimate;
            }
        }

        static long EstimateImageBytes(string source, Options options)
        {
            using (FileStream fs = new FileStream(source, FileMode.Open,
                FileAccess.Read, FileShare.Read))
            using (Image img = Image.FromStream(fs))
            {
                int maxSide = MaxSideFor(options.Preset);
                double scale = 1.0;
                int longest = Math.Max(img.Width, img.Height);
                if (maxSide > 0 && longest > maxSide)
                    scale = (double)maxSide / longest;
                double pixels = img.Width * scale * img.Height * scale;
                int quality = JpegQualityFor(options.Preset);
                double bytesPerPixel = quality <= 62 ? 0.22
                    : quality <= 80 ? 0.38 : 0.65;
                long estimate = (long)(pixels * bytesPerPixel) + 1024;
                long before = new FileInfo(source).Length;
                return Math.Min(before, Math.Max(1024, estimate));
            }
        }

        static double SampleDeflateRatio(List<string> files, ZipLevel level)
        {
            const int SampleCap = 512 * 1024;
            byte[] sample = new byte[SampleCap];
            int filled = 0;
            foreach (string file in files)
            {
                if (filled >= SampleCap) break;
                try
                {
                    using (FileStream fs = new FileStream(file, FileMode.Open,
                        FileAccess.Read, FileShare.Read))
                    {
                        int read;
                        while (filled < SampleCap &&
                            (read = fs.Read(sample, filled,
                                SampleCap - filled)) > 0)
                            filled += read;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            if (filled == 0) return 1.0;
            using (MemoryStream output = new MemoryStream())
            {
                using (GZipStream gzip = new GZipStream(output,
                    level == ZipLevel.Fast
                        ? CompressionLevel.Fastest
                        : CompressionLevel.Optimal, true))
                    gzip.Write(sample, 0, filled);
                double ratio = (double)output.Length / filled;
                return Math.Max(0.01, Math.Min(1.05, ratio));
            }
        }

        static List<string> ArchiveFiles(string source, bool isFolder)
        {
            List<string> files = new List<string>();
            if (!isFolder) { files.Add(source); return files; }
            foreach (string file in Directory.GetFiles(source, "*",
                SearchOption.AllDirectories))
                files.Add(file);
            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        static ItemResult CompressOne(string source, string outputFolder,
            Options options, CancellationToken token, Action<string> onProgress)
        {
            ItemResult item = new ItemResult { SourcePath = source, Status = "ERROR" };
            string produced = null;
            try
            {
                bool isFolder = Directory.Exists(source);
                if (!isFolder && !File.Exists(source))
                {
                    item.Detail = "File not found";
                    return item;
                }
                item.BeforeBytes = isFolder
                    ? FolderBytes(source)
                    : new FileInfo(source).Length;
                string ext = Ext(source);

                if (!isFolder && ext == ".webp")
                    return Skip(item, "WebP is not supported in phase 1 (no built-in Windows codec)");
                if (!isFolder && (ext == ".zip" || ext == ".7z" || ext == ".rar" ||
                    ext == ".gz" || ext == ".mp4" || ext == ".mkv" || ext == ".mp3" ||
                    ext == ".aac" || ext == ".flac"))
                    return Skip(item, "Already compressed format; recompressing would not shrink it honestly");

                if (onProgress != null)
                    onProgress("Compressing " + Path.GetFileName(source) + "...");

                if (isFolder && options.Format != ArchiveFormat.Zip)
                    produced = CompressToTar(source, true, outputFolder, options, item);
                else if (isFolder)
                    produced = CompressFolderToZip(source, outputFolder, options, item);
                else if (IsImage(source))
                    produced = CompressImage(source, outputFolder, options, item);
                else if (ext == ".pdf")
                    produced = CompressPdfFile(source, outputFolder, options, token, onProgress, item);
                else if (IsOffice(source))
                    produced = CompressOffice(source, outputFolder, options, item);
                else if (options.Format != ArchiveFormat.Zip)
                    produced = CompressToTar(source, false, outputFolder, options, item);
                else
                    produced = CompressFileToZip(source, outputFolder, options, item);

                if (produced == null)
                    return item; // helper already set SKIPPED/ERROR detail

                // Verify the output really opens before claiming success.
                string verifyError = VerifyOutput(produced);
                if (verifyError != null)
                {
                    TryDelete(produced);
                    item.Status = "ERROR";
                    item.Detail = "Verification failed, output deleted: " + verifyError;
                    return item;
                }

                item.AfterBytes = new FileInfo(produced).Length;
                bool explicitArchive = produced.EndsWith(".tar",
                        StringComparison.OrdinalIgnoreCase) ||
                    produced.EndsWith(".tar.gz",
                        StringComparison.OrdinalIgnoreCase);
                if (item.AfterBytes >= item.BeforeBytes && !explicitArchive)
                {
                    TryDelete(produced);
                    item.AfterBytes = 0;
                    return Skip(item,
                        "Not smaller after compression (already optimized); no output kept. " +
                        item.Detail);
                }
                if (item.AfterBytes >= item.BeforeBytes)
                    item.Detail += "; archive is not smaller than the " +
                        "source (kept because TAR/TAR.GZIP was chosen)";
                item.OutputPath = produced;
                item.Status = "OK";
                return item;
            }
            catch (OperationCanceledException)
            {
                if (produced != null) TryDelete(produced);
                throw;
            }
            catch (Exception ex)
            {
                if (produced != null) TryDelete(produced);
                item.Status = "ERROR";
                item.Detail = ex.Message;
                return item;
            }
        }

        static ItemResult Skip(ItemResult item, string detail)
        {
            item.Status = "SKIPPED";
            item.Detail = detail;
            return item;
        }

        static void TryDelete(string path)
        {
            try { if (path != null && File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static long FolderBytes(string folder)
        {
            long total = 0;
            foreach (string file in Directory.GetFiles(folder, "*",
                SearchOption.AllDirectories))
            {
                try { total += new FileInfo(file).Length; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return total;
        }

        static readonly HashSet<string> _reservedOutputs =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static readonly object _reservedLock = new object();

        // Parallel items with the same file name must never pick the
        // same output path (check-then-create race). The reservation
        // is in-memory only; writers still use CreateNew / verified
        // moves, so an existing file is never overwritten.
        static string UniqueOutput(string outputFolder, string fileName)
        {
            lock (_reservedLock)
            {
                string candidate = PdfToolsHelper.UniquePath(
                    Path.Combine(outputFolder, fileName));
                while (_reservedOutputs.Contains(candidate))
                {
                    string dir = Path.GetDirectoryName(candidate);
                    string name = Path.GetFileNameWithoutExtension(candidate);
                    string ext = Path.GetExtension(candidate);
                    candidate = PdfToolsHelper.UniquePath(Path.Combine(dir,
                        name + " (copy)" + ext));
                }
                _reservedOutputs.Add(candidate);
                return candidate;
            }
        }

        // ---- Images ----------------------------------------------------

        static string CompressImage(string source, string outputFolder,
            Options options, ItemResult item)
        {
            string ext = Ext(source);
            int frames = ImageCompressionHelper.FrameCount(source);
            if (ext == ".gif" && frames > 1)
            {
                Skip(item, "Animated GIF is not supported in phase 1 (animation would be lost)");
                return null;
            }

            bool keepPng = ext == ".png" || ext == ".gif";
            if (ext == ".png" && options.Preset == Preset.Email && IsFullyOpaque(source))
                keepPng = false; // photo-like PNG: JPEG is far smaller

            string outExt = keepPng ? ".png" : ".jpg";
            string outPath = UniqueOutput(outputFolder,
                Path.GetFileNameWithoutExtension(source) + "_compressed" + outExt);
            int quality = JpegQualityFor(options.Preset);
            int maxSide = MaxSideFor(options.Preset);
            Size outSize;

            if (keepPng)
            {
                using (Bitmap bmp = ImageCompressionHelper.LoadBitmapCopy(source))
                using (Bitmap resized = ImageCompressionHelper.ResizeIfNeeded(bmp, maxSide))
                {
                    outSize = resized.Size;
                    resized.Save(outPath, ImageFormat.Png);
                }
                item.Detail = outSize.Width + "x" + outSize.Height + " PNG (lossless)";
            }
            else
            {
                byte[] jpeg = EncodeJpegHonouringMetadata(source, quality,
                    maxSide, options.StripMetadata, out outSize);
                File.WriteAllBytes(outPath, jpeg);
                item.Detail = outSize.Width + "x" + outSize.Height +
                    " JPEG q" + quality.ToString(CultureInfo.InvariantCulture) +
                    (options.StripMetadata
                        ? "; GPS/EXIF metadata removed"
                        : "; EXIF metadata kept where present");
            }
            if (frames > 1)
                item.Detail += "; note: source has " + frames +
                    " pages, only the first page was kept";
            return outPath;
        }

        static bool IsFullyOpaque(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open,
                    FileAccess.Read, FileShare.Read))
                using (Image img = Image.FromStream(fs))
                {
                    if ((img.PixelFormat & PixelFormat.Alpha) == 0 &&
                        (img.PixelFormat & PixelFormat.PAlpha) == 0)
                        return true;
                    using (Bitmap bmp = new Bitmap(img))
                    {
                        int stepX = Math.Max(1, bmp.Width / 64);
                        int stepY = Math.Max(1, bmp.Height / 64);
                        for (int y = 0; y < bmp.Height; y += stepY)
                            for (int x = 0; x < bmp.Width; x += stepX)
                                if (bmp.GetPixel(x, y).A < 255) return false;
                        return true;
                    }
                }
            }
            catch (Exception) { return false; }
        }

        static byte[] EncodeJpegHonouringMetadata(string path, int quality,
            int maxSide, bool stripMetadata, out Size outSize)
        {
            PropertyItem[] properties = null;
            using (FileStream fs = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.Read))
            using (Image img = Image.FromStream(fs))
            {
                if (!stripMetadata)
                {
                    try { properties = img.PropertyItems; }
                    catch (Exception) { properties = null; }
                }
                using (Bitmap copy = new Bitmap(img.Width, img.Height,
                    PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(copy))
                        g.DrawImage(img, 0, 0, img.Width, img.Height);
                    using (Bitmap resized =
                        ImageCompressionHelper.ResizeIfNeeded(copy, maxSide))
                    {
                        outSize = resized.Size;
                        if (properties == null || properties.Length == 0)
                            return ImageCompressionHelper.EncodeBitmapAsJpeg(
                                resized, quality);
                        // Keep EXIF: flatten on white, copy property items,
                        // then encode with the same GDI+ JPEG encoder.
                        using (Bitmap flat = new Bitmap(resized.Width,
                            resized.Height, PixelFormat.Format24bppRgb))
                        {
                            using (Graphics g = Graphics.FromImage(flat))
                            {
                                g.Clear(Color.White);
                                g.DrawImage(resized, 0, 0, resized.Width, resized.Height);
                            }
                            foreach (PropertyItem property in properties)
                            {
                                try { flat.SetPropertyItem(property); }
                                catch (Exception) { /* one bad item must not fail the batch */ }
                            }
                            ImageCodecInfo encoder =
                                ImageCompressionHelper.GetEncoder("image/jpeg");
                            if (encoder == null)
                                throw new InvalidOperationException(
                                    "JPEG encoder not available from System.Drawing on this machine.");
                            using (MemoryStream ms = new MemoryStream())
                            using (EncoderParameters parameters = new EncoderParameters(1))
                            {
                                parameters.Param[0] = new EncoderParameter(
                                    System.Drawing.Imaging.Encoder.Quality,
                                    (long)Math.Max(1, Math.Min(100, quality)));
                                flat.Save(ms, encoder, parameters);
                                return ms.ToArray();
                            }
                        }
                    }
                }
            }
        }

        // ---- PDF --------------------------------------------------------

        static string CompressPdfFile(string source, string outputFolder,
            Options options, CancellationToken token,
            Action<string> onProgress, ItemResult item)
        {
            string outPath = UniqueOutput(outputFolder,
                Path.GetFileNameWithoutExtension(source) + "_compressed.pdf");
            PdfEngine.CompressResult result = PdfEngine.CompressPdf(
                source, outPath, PdfIntensityFor(options.Preset), 0, token,
                onProgress);
            if (result.Error != null)
            {
                TryDelete(outPath);
                if (result.Error.IndexOf("cancelled", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new OperationCanceledException();
                item.Status = "ERROR";
                item.Detail = result.Error;
                return null;
            }
            item.Detail = result.Pages + " page(s), " +
                result.ImagesRecompressed + " image(s) recompressed, " +
                result.ImagesSkipped + " skipped" +
                (string.IsNullOrEmpty(result.Note) ? string.Empty : "; " + result.Note);
            return outPath;
        }

        // ---- Office (docx/xlsx/pptx are ZIP packages) -------------------

        static string CompressOffice(string source, string outputFolder,
            Options options, ItemResult item)
        {
            bool signed = false;
            bool macro = Ext(source).EndsWith("m", StringComparison.Ordinal);
            using (FileStream fs = new FileStream(source, FileMode.Open,
                FileAccess.Read, FileShare.Read))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string name = entry.FullName.ToLowerInvariant();
                    if (name.StartsWith("_xmlsignatures/", StringComparison.Ordinal) ||
                        name.Contains("/_xmlsignatures/"))
                        signed = true;
                    if (name.EndsWith("vbaproject.bin", StringComparison.Ordinal))
                        macro = true;
                }
            }
            if (signed)
            {
                Skip(item, "Digitally signed Office file: recompressing would " +
                    "invalidate the signature, so it was not touched");
                return null;
            }

            string outPath = UniqueOutput(outputFolder,
                Path.GetFileNameWithoutExtension(source) + "_compressed" + Ext(source));
            int imagesDone = 0;
            int imagesSkipped = 0;
            bool thumbnailRemoved = false;
            int quality = JpegQualityFor(options.Preset);
            int maxSide = MaxSideFor(options.Preset);

            using (FileStream inFs = new FileStream(source, FileMode.Open,
                FileAccess.Read, FileShare.Read))
            using (ZipArchive input = new ZipArchive(inFs, ZipArchiveMode.Read))
            using (FileStream outFs = new FileStream(outPath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            using (ZipArchive output = new ZipArchive(outFs, ZipArchiveMode.Create))
            {
                foreach (ZipArchiveEntry entry in input.Entries)
                {
                    string name = entry.FullName;
                    string lower = name.ToLowerInvariant();
                    if (lower == "docprops/thumbnail.jpeg" ||
                        lower == "docprops/thumbnail.jpg")
                    {
                        thumbnailRemoved = true;
                        continue;
                    }
                    byte[] data;
                    using (Stream entryStream = entry.Open())
                    using (MemoryStream ms = new MemoryStream())
                    {
                        entryStream.CopyTo(ms);
                        data = ms.ToArray();
                    }
                    bool isMediaImage =
                        (lower.Contains("/media/") || lower.StartsWith("word/media/", StringComparison.Ordinal) ||
                         lower.StartsWith("xl/media/", StringComparison.Ordinal) ||
                         lower.StartsWith("ppt/media/", StringComparison.Ordinal)) &&
                        (lower.EndsWith(".jpg", StringComparison.Ordinal) ||
                         lower.EndsWith(".jpeg", StringComparison.Ordinal) ||
                         lower.EndsWith(".png", StringComparison.Ordinal));
                    if (isMediaImage && data.Length > 8192)
                    {
                        byte[] smaller = RecompressEmbeddedImage(data,
                            lower.EndsWith(".png", StringComparison.Ordinal),
                            quality, maxSide);
                        if (smaller != null && smaller.Length < data.Length)
                        {
                            data = smaller;
                            imagesDone++;
                        }
                        else imagesSkipped++;
                    }
                    ZipArchiveEntry copy = output.CreateEntry(name,
                        CompressionLevel.Optimal);
                    copy.LastWriteTime = entry.LastWriteTime;
                    using (Stream copyStream = copy.Open())
                        copyStream.Write(data, 0, data.Length);
                }
            }
            item.Detail = imagesDone + " embedded image(s) recompressed, " +
                imagesSkipped + " left as-is" +
                (thumbnailRemoved ? "; preview thumbnail removed" : string.Empty) +
                (macro ? "; WARNING: file contains macros (kept untouched) - re-check the document after compression" : string.Empty);
            return outPath;
        }

        static byte[] RecompressEmbeddedImage(byte[] data, bool isPng,
            int quality, int maxSide)
        {
            try
            {
                using (MemoryStream input = new MemoryStream(data))
                using (Image img = Image.FromStream(input))
                using (Bitmap copy = new Bitmap(img.Width, img.Height,
                    PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(copy))
                        g.DrawImage(img, 0, 0, img.Width, img.Height);
                    using (Bitmap resized =
                        ImageCompressionHelper.ResizeIfNeeded(copy, maxSide))
                    {
                        if (isPng)
                        {
                            using (MemoryStream ms = new MemoryStream())
                            {
                                resized.Save(ms, ImageFormat.Png);
                                return ms.ToArray();
                            }
                        }
                        return ImageCompressionHelper.EncodeBitmapAsJpeg(
                            resized, quality);
                    }
                }
            }
            catch (Exception) { return null; }
        }

        // ---- ZIP --------------------------------------------------------

        static CompressionLevel LevelFor(ZipLevel level)
        {
            // .NET Framework exposes Fastest/Optimal/NoCompression only;
            // Maximum maps to Optimal (stated in the About tab).
            return level == ZipLevel.Fast
                ? CompressionLevel.Fastest
                : CompressionLevel.Optimal;
        }

        static string CompressFileToZip(string source, string outputFolder,
            Options options, ItemResult item)
        {
            string outPath = UniqueOutput(outputFolder,
                Path.GetFileName(source) + ".zip");
            using (FileStream fs = new FileStream(outPath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                ZipArchiveEntry entry = zip.CreateEntry(
                    Path.GetFileName(source), LevelFor(options.ZipLevel));
                entry.LastWriteTime = File.GetLastWriteTime(source);
                using (Stream entryStream = entry.Open())
                using (FileStream input = new FileStream(source, FileMode.Open,
                    FileAccess.Read, FileShare.Read))
                    input.CopyTo(entryStream);
            }
            item.Detail = "ZIP (" + options.ZipLevel + ")";
            return outPath;
        }

        static string CompressFolderToZip(string source, string outputFolder,
            Options options, ItemResult item)
        {
            string trimmed = source.TrimEnd(Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
            string outPath = UniqueOutput(outputFolder,
                Path.GetFileName(trimmed) + ".zip");
            int files = 0;
            using (FileStream fs = new FileStream(outPath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (string file in Directory.GetFiles(source, "*",
                    SearchOption.AllDirectories))
                {
                    string relative = file.Substring(trimmed.Length)
                        .TrimStart(Path.DirectorySeparatorChar,
                            Path.AltDirectorySeparatorChar)
                        .Replace('\\', '/');
                    ZipArchiveEntry entry = zip.CreateEntry(relative,
                        LevelFor(options.ZipLevel));
                    entry.LastWriteTime = File.GetLastWriteTime(file);
                    using (Stream entryStream = entry.Open())
                    using (FileStream input = new FileStream(file, FileMode.Open,
                        FileAccess.Read, FileShare.Read))
                        input.CopyTo(entryStream);
                    files++;
                }
            }
            item.Detail = "ZIP (" + options.ZipLevel + "), " + files + " file(s)";
            return outPath;
        }

        // ---- TAR / TAR.GZIP (manual ustar) ------------------------------

        static string CompressToTar(string source, bool isFolder,
            string outputFolder, Options options, ItemResult item)
        {
            bool gzip = options.Format == ArchiveFormat.TarGzip;
            string baseName = isFolder
                ? Path.GetFileName(source.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar))
                : Path.GetFileName(source);
            string outPath = UniqueOutput(outputFolder,
                baseName + (gzip ? ".tar.gz" : ".tar"));
            List<string> files = ArchiveFiles(source, isFolder);
            string root = isFolder
                ? source.TrimEnd(Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar)
                : Path.GetDirectoryName(Path.GetFullPath(source));
            using (FileStream fs = new FileStream(outPath, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                Stream sink = fs;
                GZipStream gz = null;
                if (gzip)
                {
                    gz = new GZipStream(fs,
                        options.ZipLevel == ZipLevel.Fast
                            ? CompressionLevel.Fastest
                            : CompressionLevel.Optimal, true);
                    sink = gz;
                }
                try
                {
                    foreach (string file in files)
                    {
                        string entryName = isFolder
                            ? baseName + "/" + file.Substring(root.Length)
                                .TrimStart(Path.DirectorySeparatorChar,
                                    Path.AltDirectorySeparatorChar)
                                .Replace('\\', '/')
                            : Path.GetFileName(file);
                        WriteTarEntry(sink, entryName, file);
                    }
                    // End of archive: two zero blocks.
                    sink.Write(new byte[1024], 0, 1024);
                    sink.Flush();
                }
                finally { if (gz != null) gz.Dispose(); }
            }
            item.Detail = (gzip ? "TAR.GZIP" : "TAR (ustar)") + ", " +
                files.Count + " file(s)";
            return outPath;
        }

        static void WriteTarEntry(Stream sink, string entryName, string file)
        {
            byte[] nameBytes = Encoding.UTF8.GetBytes(entryName);
            if (nameBytes.Length > 100)
            {
                // GNU long-name entry, understood by tar/7-Zip/bsdtar.
                WriteTarHeader(sink, "././@LongLink", nameBytes.Length + 1,
                    DateTime.UtcNow, 'L');
                sink.Write(nameBytes, 0, nameBytes.Length);
                sink.WriteByte(0);
                PadTar(sink, nameBytes.Length + 1);
                entryName = entryName.Substring(0, Math.Min(100, entryName.Length));
            }
            FileInfo info = new FileInfo(file);
            WriteTarHeader(sink, entryName, info.Length,
                info.LastWriteTimeUtc, '0');
            using (FileStream input = new FileStream(file, FileMode.Open,
                FileAccess.Read, FileShare.Read))
                input.CopyTo(sink);
            PadTar(sink, info.Length);
        }

        static void PadTar(Stream sink, long length)
        {
            int pad = (int)((512 - (length % 512)) % 512);
            if (pad > 0) sink.Write(new byte[pad], 0, pad);
        }

        static void WriteTarHeader(Stream sink, string name, long size,
            DateTime modifiedUtc, char typeFlag)
        {
            byte[] header = new byte[512];
            WriteTarField(header, 0, 100, Encoding.UTF8.GetBytes(name));
            WriteTarOctal(header, 100, 8, 420);          // 0644
            WriteTarOctal(header, 108, 8, 0);            // uid
            WriteTarOctal(header, 116, 8, 0);            // gid
            WriteTarOctal(header, 124, 12, size);
            long mtime = (long)(modifiedUtc -
                new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc))
                .TotalSeconds;
            WriteTarOctal(header, 136, 12, Math.Max(0, mtime));
            for (int i = 148; i < 156; i++) header[i] = (byte)' ';
            header[156] = (byte)typeFlag;
            WriteTarField(header, 257, 6, Encoding.ASCII.GetBytes("ustar"));
            header[263] = (byte)'0';
            header[264] = (byte)'0';
            long checksum = 0;
            foreach (byte b in header) checksum += b;
            string sum = Convert.ToString(checksum, 8).PadLeft(6, '0');
            WriteTarField(header, 148, 6, Encoding.ASCII.GetBytes(sum));
            header[154] = 0;
            header[155] = (byte)' ';
            sink.Write(header, 0, header.Length);
        }

        static void WriteTarField(byte[] header, int offset, int length,
            byte[] value)
        {
            Array.Copy(value, 0, header, offset,
                Math.Min(length, value.Length));
        }

        static void WriteTarOctal(byte[] header, int offset, int length,
            long value)
        {
            string text = Convert.ToString(value, 8)
                .PadLeft(length - 1, '0');
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            Array.Copy(bytes, 0, header, offset,
                Math.Min(length - 1, bytes.Length));
            header[offset + length - 1] = 0;
        }

        /// <summary>Parses a TAR stream: every header checksum must
        /// match and every entry's data must be present. Returns the
        /// entry count, or -1 with an error message.</summary>
        internal static int VerifyTarStream(Stream stream, out string error)
        {
            error = null;
            int entries = 0;
            byte[] header = new byte[512];
            while (true)
            {
                int read = ReadFully(stream, header);
                if (read == 0) break;
                if (read < 512) { error = "truncated TAR header"; return -1; }
                bool zero = true;
                foreach (byte b in header) if (b != 0) { zero = false; break; }
                if (zero) break;
                long stored = ParseTarOctal(header, 148, 8);
                long sum = 0;
                for (int i = 0; i < 512; i++)
                    sum += i >= 148 && i < 156 ? (byte)' ' : header[i];
                if (stored != sum)
                { error = "TAR header checksum mismatch"; return -1; }
                long size = ParseTarOctal(header, 124, 12);
                if (size < 0) { error = "bad TAR entry size"; return -1; }
                long skip = ((size + 511) / 512) * 512;
                byte[] buffer = new byte[81920];
                while (skip > 0)
                {
                    int chunk = stream.Read(buffer, 0,
                        (int)Math.Min(buffer.Length, skip));
                    if (chunk <= 0)
                    { error = "truncated TAR entry data"; return -1; }
                    skip -= chunk;
                }
                if (header[156] != (byte)'L') entries++;
            }
            if (entries == 0) { error = "archive is empty"; return -1; }
            return entries;
        }

        static int ReadFully(Stream stream, byte[] buffer)
        {
            int total = 0;
            while (total < buffer.Length)
            {
                int read = stream.Read(buffer, total, buffer.Length - total);
                if (read <= 0) break;
                total += read;
            }
            return total;
        }

        static long ParseTarOctal(byte[] header, int offset, int length)
        {
            long value = 0;
            bool any = false;
            for (int i = offset; i < offset + length; i++)
            {
                byte b = header[i];
                if (b == 0 || b == (byte)' ') { if (any) break; continue; }
                if (b < (byte)'0' || b > (byte)'7') return -1;
                value = value * 8 + (b - (byte)'0');
                any = true;
            }
            return any ? value : 0;
        }

        // ---- Verification ------------------------------------------------

        /// <summary>Reopens the produced file with the matching reader.
        /// Returns null when it opens cleanly, else the error text.</summary>
        internal static string VerifyOutput(string path)
        {
            try
            {
                string ext = Ext(path);
                if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" ||
                    ext == ".bmp" || ext == ".gif" || ext == ".tif" || ext == ".tiff")
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open,
                        FileAccess.Read, FileShare.Read))
                    using (Image img = Image.FromStream(fs))
                    {
                        if (img.Width <= 0 || img.Height <= 0)
                            return "image has no pixels";
                    }
                    return null;
                }
                if (ext == ".pdf")
                    return null; // PdfEngine already reopened and page-checked it
                if (path.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) ||
                    ext == ".tar")
                {
                    using (FileStream fs = new FileStream(path, FileMode.Open,
                        FileAccess.Read, FileShare.Read))
                    {
                        Stream stream = fs;
                        GZipStream gz = null;
                        if (ext == ".gz")
                        {
                            gz = new GZipStream(fs, CompressionMode.Decompress, true);
                            stream = gz;
                        }
                        try
                        {
                            string error;
                            VerifyTarStream(stream, out error);
                            return error;
                        }
                        finally { if (gz != null) gz.Dispose(); }
                    }
                }
                // ZIP and Office packages.
                using (FileStream fs = new FileStream(path, FileMode.Open,
                    FileAccess.Read, FileShare.Read))
                using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    if (zip.Entries.Count == 0) return "archive is empty";
                    bool isOffice = IsOffice(path);
                    bool hasContentTypes = false;
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (entry.FullName == "[Content_Types].xml")
                            hasContentTypes = true;
                        // Read every entry fully: catches CRC/truncation.
                        using (Stream entryStream = entry.Open())
                        {
                            byte[] buffer = new byte[81920];
                            while (entryStream.Read(buffer, 0, buffer.Length) > 0) { }
                        }
                        if (isOffice &&
                            (entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                             entry.FullName.EndsWith(".rels", StringComparison.OrdinalIgnoreCase)))
                        {
                            using (Stream entryStream = entry.Open())
                            using (XmlReader reader = XmlReader.Create(entryStream))
                            {
                                while (reader.Read()) { }
                            }
                        }
                    }
                    if (isOffice && !hasContentTypes)
                        return "Office package is missing [Content_Types].xml";
                }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
