using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Xml;

namespace Optimizer {
    /// <summary>
    /// File Compressor phase 1 (1.0.2): certain-only compression with
    /// built-in Windows/.NET codecs, no new dependency.
    /// Images JPEG/PNG/BMP/TIFF via GDI+, PDF via the existing
    /// PdfEngine.CompressPdf, Office docx/xlsx/pptx by recompressing
    /// embedded images inside the ZIP package, and ZIP creation for
    /// folders/text/log/other files. No WebP, animated GIF, 7z, AES
    /// ZIP or video/audio in this phase; those are reported honestly.
    /// Guarantees: originals are never overwritten or modified, output
    /// is verified to open before success is reported, and an output
    /// that is not smaller is deleted and reported as not compressible
    /// further instead of being handed over as a fake success.
    /// </summary>
    internal static class FileCompressorHelper {
        internal enum Preset { Email, Web, Archive }
        internal enum ZipLevel { Fast, Balanced, Maximum }

        internal sealed class Options {
            public Preset Preset = Preset.Web;
            public ZipLevel ZipLevel = ZipLevel.Balanced;
            public bool StripMetadata = true;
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
            List<ItemResult> results = new List<ItemResult>();
            Directory.CreateDirectory(outputFolder);
            foreach (string source in sources)
            {
                token.ThrowIfCancellationRequested();
                ItemResult item = CompressOne(source, outputFolder, options,
                    token, onProgress);
                results.Add(item);
                if (onItem != null) onItem(item);
            }
            int ok = 0;
            long before = 0;
            long after = 0;
            foreach (ItemResult r in results)
            {
                if (r.Status == "OK") { ok++; before += r.BeforeBytes; after += r.AfterBytes; }
            }
            if (ok > 0)
                AuditChainHelper.Append("FileCompressor",
                    "Compressed " + ok + " item(s) at " + options.Preset + ": " +
                    PanelUi.FormatBytes(before) + " -> " + PanelUi.FormatBytes(after));
            return results;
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

                if (isFolder)
                    produced = CompressFolderToZip(source, outputFolder, options, item);
                else if (IsImage(source))
                    produced = CompressImage(source, outputFolder, options, item);
                else if (ext == ".pdf")
                    produced = CompressPdfFile(source, outputFolder, options, token, onProgress, item);
                else if (IsOffice(source))
                    produced = CompressOffice(source, outputFolder, options, item);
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
                if (item.AfterBytes >= item.BeforeBytes)
                {
                    TryDelete(produced);
                    item.AfterBytes = 0;
                    return Skip(item,
                        "Not smaller after compression (already optimized); no output kept. " +
                        item.Detail);
                }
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

        static string UniqueOutput(string outputFolder, string fileName)
        {
            return PdfToolsHelper.UniquePath(Path.Combine(outputFolder, fileName));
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
                                    Encoder.Quality,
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
