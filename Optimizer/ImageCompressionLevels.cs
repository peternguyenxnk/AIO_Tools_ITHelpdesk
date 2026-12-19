using System;
using System.Globalization;
using System.IO;

namespace Optimizer {
    /// <summary>
    /// Pure image-compression level definitions (P1 unit-test
    /// extraction, 2026-12-19): Light = JPEG quality 92, original size;
    /// Balanced = quality 80, longest side max 2560 px; Strong =
    /// quality 62, longest side max 1600 px. No System.Drawing here, so
    /// Optimizer.Tests links this file directly; ImageCompressionHelper
    /// (the GDI+ encoder work) delegates to these methods.
    /// </summary>
    internal enum ImageCompressionLevel { Light, Balanced, Strong }

    internal static class ImageCompressionLevels {
        internal static int QualityFor(ImageCompressionLevel level)
        {
            if (level == ImageCompressionLevel.Light) return 92;
            if (level == ImageCompressionLevel.Balanced) return 80;
            return 62;
        }

        internal static int MaxSideFor(ImageCompressionLevel level)
        {
            if (level == ImageCompressionLevel.Light) return 0; // keep dimensions
            if (level == ImageCompressionLevel.Balanced) return 2560;
            return 1600;
        }

        internal static string DescribeLevel(ImageCompressionLevel level)
        {
            if (level == ImageCompressionLevel.Light)
                return "Light - JPEG quality 92, original size kept. " +
                    "Smallest saving, near-identical look. Best for evidence/screenshots with text.";
            if (level == ImageCompressionLevel.Balanced)
                return "Balanced - JPEG quality 80, longest side max 2560 px. " +
                    "Good saving for photos and report attachments.";
            return "Strong - JPEG quality 62, longest side max 1600 px. " +
                "Smallest file; fine detail and small text can soften. Check before sending as evidence.";
        }

        internal static string SavedText(string status, long beforeBytes, long afterBytes)
        {
            if (status != "OK" || beforeBytes <= 0) return "-";
            double pct = 100.0 * (beforeBytes - afterBytes) / beforeBytes;
            return pct.ToString("0.0", CultureInfo.InvariantCulture) + "%";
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
    }
}
