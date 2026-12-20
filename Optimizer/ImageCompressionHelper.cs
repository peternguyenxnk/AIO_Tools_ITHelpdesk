using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// Image compression for the Utilities tab (v1.0.3 Preview).
    ///
    /// Only codecs GDI+ actually provides on Windows are used, verified at
    /// runtime through ImageCodecInfo.GetImageEncoders(): JPEG, PNG, BMP,
    /// GIF, TIFF. There is NO built-in WebP encoder/decoder in
    /// System.Drawing on .NET Framework 4.8, so WebP input/output is
    /// honestly reported as unsupported instead of pretending (adding a
    /// WebP library would be another dependency decision for the owner).
    ///
    /// Levels (explained in the UI before the user runs anything):
    /// - Light:    JPEG quality 92, keep original dimensions. Small saving,
    ///             visually near-identical; best for evidence screenshots.
    /// - Balanced: JPEG quality 80, longest side capped at 2560 px.
    /// - Strong:   JPEG quality 62, longest side capped at 1600 px.
    ///             Smallest file; fine detail/text can soften - the UI warns.
    /// PNG output stays PNG (lossless re-encode + optional resize only);
    /// BMP input is written as JPEG (BMP has no useful compression).
    /// Originals are never modified and outputs never overwrite: results go
    /// to the chosen output folder with unique names.
    /// PDF compression is NOT done here: without a PDF library the images
    /// inside a PDF cannot be recompressed honestly (WAITING_LIST 1.11).
    /// </summary>
    internal static class ImageCompressionHelper {
        internal enum Level { Light, Balanced, Strong }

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

        internal static int QualityFor(Level level)
        {
            if (level == Level.Light) return 92;
            if (level == Level.Balanced) return 80;
            return 62;
        }

        internal static int MaxSideFor(Level level)
        {
            if (level == Level.Light) return 0; // keep dimensions
            if (level == Level.Balanced) return 2560;
            return 1600;
        }

        internal static string DescribeLevel(Level level)
        {
            if (level == Level.Light)
                return "Light - JPEG quality 92, original size kept. " +
                    "Smallest saving, near-identical look. Best for evidence/screenshots with text.";
            if (level == Level.Balanced)
                return "Balanced - JPEG quality 80, longest side max 2560 px. " +
                    "Good saving for photos and report attachments.";
            return "Strong - JPEG quality 62, longest side max 1600 px. " +
                "Smallest file; fine detail and small text can soften. Check before sending as evidence.";
        }

        /// <summary>Frame/page count for animated GIF / multi-page TIFF
        /// (1 for ordinary images). Compression keeps the first frame only.</summary>
        internal static int FrameCount(string path)
        {
            try
            {
                using (Image img = Image.FromFile(path))
                {
                    int total = 1;
                    foreach (Guid dim in img.FrameDimensionsList)
                        total = Math.Max(total, img.GetFrameCount(new FrameDimension(dim)));
                    return total;
                }
            }
            catch { return 1; }
        }

        /// <summary>True when GDI+ on this machine really has the encoder.</summary>
        internal static bool EncoderAvailable(string mimeType)
        {
            return GetEncoder(mimeType) != null;
        }

        internal static ImageCodecInfo GetEncoder(string mimeType)
        {
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            {
                if (string.Equals(codec.MimeType, mimeType, StringComparison.OrdinalIgnoreCase))
                    return codec;
            }
            return null;
        }

        internal static bool IsSupportedInput(string path)
        {
            string ext = (Path.GetExtension(path) ?? string.Empty).ToLowerInvariant();
            return ext == ".jpg" || ext == ".jpeg" || ext == ".png" ||
                   ext == ".bmp" || ext == ".gif" || ext == ".tif" || ext == ".tiff";
        }

        internal static bool IsWebP(string path)
        {
            return string.Equals(Path.GetExtension(path), ".webp",
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Compresses a queue into outputFolder. Runs on the caller's thread
        /// (the panel uses Task.Run); reports each finished item; honours
        /// cancellation between files. Never overwrites, never touches the
        /// source file.
        /// </summary>
        internal static List<ItemResult> CompressBatch(
            IList<string> sources, string outputFolder, Level level,
            CancellationToken token, Action<ItemResult> onItem)
        {
            List<ItemResult> results = new List<ItemResult>();
            Directory.CreateDirectory(outputFolder);
            foreach (string source in sources)
            {
                token.ThrowIfCancellationRequested();
                ItemResult item = CompressOne(source, outputFolder, level);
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
                AuditChainHelper.Append("ImageCompression",
                    "Compressed " + ok + " image(s) at " + level + ": " +
                    PanelUi.FormatBytes(before) + " -> " + PanelUi.FormatBytes(after));
            return results;
        }

        static ItemResult CompressOne(string source, string outputFolder, Level level)
        {
            ItemResult item = new ItemResult { SourcePath = source, Status = "ERROR" };
            try
            {
                FileInfo fi = new FileInfo(source);
                if (!fi.Exists)
                {
                    item.Detail = "File not found";
                    return item;
                }
                item.BeforeBytes = fi.Length;
                if (IsWebP(source))
                {
                    item.Status = "SKIPPED";
                    item.Detail = "WebP is not supported by System.Drawing (no built-in codec)";
                    return item;
                }
                if (!IsSupportedInput(source))
                {
                    item.Status = "SKIPPED";
                    item.Detail = "Unsupported type (use JPG/PNG/BMP/GIF/TIFF)";
                    return item;
                }

                string ext = (Path.GetExtension(source) ?? string.Empty).ToLowerInvariant();
                bool keepPng = ext == ".png";
                string outExt = keepPng ? ".png" : ".jpg";
                string outName = Path.GetFileNameWithoutExtension(source) +
                    "_compressed" + outExt;
                string outPath = PdfToolsHelper.UniquePath(
                    Path.Combine(outputFolder, outName));

                Size outSize;
                if (keepPng)
                {
                    using (Bitmap bmp = LoadBitmapCopy(source))
                    using (Bitmap resized = ResizeIfNeeded(bmp, MaxSideFor(level)))
                    {
                        outSize = resized.Size;
                        resized.Save(outPath, ImageFormat.Png);
                    }
                }
                else
                {
                    byte[] jpeg = EncodeAsJpeg(source, QualityFor(level),
                        MaxSideFor(level), out outSize);
                    File.WriteAllBytes(outPath, jpeg);
                }
                item.OutputPath = outPath;
                item.AfterBytes = new FileInfo(outPath).Length;
                item.Status = "OK";
                item.Detail = outSize.Width + "x" + outSize.Height +
                    (keepPng ? " PNG (lossless)" :
                        " JPEG q" + QualityFor(level).ToString(CultureInfo.InvariantCulture));
                int frames = FrameCount(source);
                if (frames > 1)
                    item.Detail += " - note: source has " + frames +
                        " frames/pages; only the first frame was kept (animation/pages are not preserved)";
                if (item.AfterBytes >= item.BeforeBytes)
                    item.Detail += " - note: output is not smaller (already compressed?)";
                return item;
            }
            catch (Exception ex)
            {
                item.Detail = ex.Message;
                return item;
            }
        }

        /// <summary>
        /// Decodes an image with GDI+, optionally caps the longest side, and
        /// re-encodes as JPEG at the given quality (0-100) on a white
        /// background (transparency flattened). Shared by compression and
        /// images-to-PDF so both behave identically.
        /// </summary>
        internal static byte[] EncodeAsJpeg(string path, int quality, int maxSide, out Size outSize)
        {
            using (Bitmap source = LoadBitmapCopy(path))
            using (Bitmap resized = ResizeIfNeeded(source, maxSide))
            {
                outSize = resized.Size;
                return EncodeBitmapAsJpeg(resized, quality);
            }
        }

        internal static byte[] EncodeBitmapAsJpeg(Bitmap bitmap, int quality)
        {
            ImageCodecInfo encoder = GetEncoder("image/jpeg");
            if (encoder == null)
                throw new InvalidOperationException(
                    "JPEG encoder not available from System.Drawing on this machine.");
            using (Bitmap flat = FlattenOnWhite(bitmap))
            using (MemoryStream ms = new MemoryStream())
            using (EncoderParameters parameters = new EncoderParameters(1))
            {
                parameters.Param[0] = new EncoderParameter(
                    Encoder.Quality, (long)Math.Max(1, Math.Min(100, quality)));
                flat.Save(ms, encoder, parameters);
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Loads a bitmap fully into memory (no file lock kept), so the
        /// source can be replaced/deleted afterwards and GDI+ lazy decoding
        /// cannot fail halfway through a batch.
        /// </summary>
        internal static Bitmap LoadBitmapCopy(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (Image img = Image.FromStream(fs))
            {
                Bitmap copy = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(copy))
                {
                    g.DrawImage(img, 0, 0, img.Width, img.Height);
                }
                return copy;
            }
        }

        /// <summary>Returns a resized copy, or a clone when no resize is needed. Caller disposes.</summary>
        internal static Bitmap ResizeIfNeeded(Bitmap source, int maxSide)
        {
            int longest = Math.Max(source.Width, source.Height);
            if (maxSide <= 0 || longest <= maxSide)
                return (Bitmap)source.Clone();
            double scale = (double)maxSide / longest;
            int w = Math.Max(1, (int)Math.Round(source.Width * scale));
            int h = Math.Max(1, (int)Math.Round(source.Height * scale));
            Bitmap resized = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, 0, 0, w, h);
            }
            return resized;
        }

        static Bitmap FlattenOnWhite(Bitmap source)
        {
            Bitmap flat = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(flat))
            {
                g.Clear(Color.White);
                g.DrawImage(source, 0, 0, source.Width, source.Height);
            }
            return flat;
        }

        /// <summary>Small preview thumbnail (caller disposes). Null on failure.</summary>
        internal static Bitmap MakeThumbnail(string path, int maxSide)
        {
            try
            {
                using (Bitmap bmp = LoadBitmapCopy(path))
                {
                    return ResizeIfNeeded(bmp, maxSide);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
