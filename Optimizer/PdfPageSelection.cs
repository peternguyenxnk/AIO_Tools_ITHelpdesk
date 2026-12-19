using System;
using System.Collections.Generic;
using System.Globalization;

namespace Optimizer {
    /// <summary>PDF compression levels offered in PDF Tools. The mapping to
    /// PDFsharp FlateEncodeMode lives in PdfLibraryHelper so this file stays
    /// pure (no PDF library reference) and unit-testable.</summary>
    internal enum PdfCompressLevel {
        Fast,
        Balanced,
        Maximum
    }

    /// <summary>
    /// Pure page-selection parsing for PDF Tools (P1 PDF library batch,
    /// v1.0.3 Preview). No PDF library, no UI, no file IO: the same source
    /// is linked into Optimizer.Tests.
    ///
    /// Beginner syntax (1-based page numbers, as printed on the pages):
    ///   "3"        one page
    ///   "1-3"      a range
    ///   "1-3, 5"   ranges and single pages mixed, comma/semicolon/space
    ///   "4-"       page 4 to the end
    ///   "all" / "" every page (only where the caller allows it)
    /// Reorder uses a stricter rule: every page exactly once, so a typo
    /// can never silently drop a page from the output.
    /// </summary>
    internal static class PdfPageSelection {
        /// <summary>
        /// Parses a selection into 0-based page indexes in the order typed
        /// (duplicates removed, first occurrence wins). Empty text or
        /// "all" means every page when <paramref name="allowAll"/> is true.
        /// Returns false with a beginner-readable error otherwise.
        /// </summary>
        internal static bool TryParse(string text, int pageCount, bool allowAll,
            out List<int> zeroBasedPages, out string error)
        {
            zeroBasedPages = new List<int>();
            error = null;
            if (pageCount <= 0)
            {
                error = "The PDF has no pages to select.";
                return false;
            }
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0 ||
                string.Equals(trimmed, "all", StringComparison.OrdinalIgnoreCase))
            {
                if (!allowAll)
                {
                    error = "Type the pages first, for example 1-3, 5 (page numbers start at 1).";
                    return false;
                }
                for (int i = 0; i < pageCount; i++) zeroBasedPages.Add(i);
                return true;
            }

            HashSet<int> seen = new HashSet<int>();
            string[] tokens = trimmed.Split(
                new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawToken in tokens)
            {
                string token = rawToken.Trim();
                int dash = token.IndexOf('-');
                if (dash < 0)
                {
                    int page;
                    if (!TryParsePage(token, pageCount, out page, out error)) return false;
                    if (seen.Add(page)) zeroBasedPages.Add(page);
                    continue;
                }
                string left = token.Substring(0, dash).Trim();
                string right = token.Substring(dash + 1).Trim();
                if (left.Length == 0 && right.Length == 0)
                {
                    error = "Page range '" + token + "' is incomplete. Example: 2-4.";
                    return false;
                }
                int from = 0;
                int to = pageCount - 1;
                if (left.Length > 0 &&
                    !TryParsePage(left, pageCount, out from, out error)) return false;
                if (right.Length > 0 &&
                    !TryParsePage(right, pageCount, out to, out error)) return false;
                if (from > to)
                {
                    error = "Page range '" + token + "' goes backwards. " +
                        "Write the smaller page first, for example 2-4.";
                    return false;
                }
                for (int p = from; p <= to; p++)
                    if (seen.Add(p)) zeroBasedPages.Add(p);
            }
            if (zeroBasedPages.Count == 0)
            {
                error = "No pages were selected. Example: 1-3, 5.";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Parses a full new page order for reorder: every page of the
        /// document exactly once (for example "3,1,2" for a 3-page PDF).
        /// Ranges are allowed ("3,1-2") but the result must still be a
        /// complete permutation - a missing or repeated page is an error,
        /// never a silent page loss.
        /// </summary>
        internal static bool TryParseOrder(string text, int pageCount,
            out List<int> zeroBasedOrder, out string error)
        {
            zeroBasedOrder = new List<int>();
            error = null;
            if (pageCount <= 0)
            {
                error = "The PDF has no pages to reorder.";
                return false;
            }
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                error = "Type the new page order first, for example " +
                    ExampleOrder(pageCount) + " (every page exactly once).";
                return false;
            }
            // Reuse the selection parser for syntax/range checks, then
            // enforce the permutation rule. Duplicates must be detected
            // before de-duplication, so count tokens expanded manually:
            // TryParse de-dupes, therefore compare counts via a raw parse.
            List<int> parsed;
            if (!TryParse(trimmed, pageCount, false, out parsed, out error))
                return false;
            int expanded = CountExpanded(trimmed, pageCount);
            if (expanded != parsed.Count)
            {
                error = "A page is listed twice. For reorder, list every page " +
                    "exactly once, for example " + ExampleOrder(pageCount) + ".";
                return false;
            }
            if (parsed.Count != pageCount)
            {
                error = "Reorder needs every page exactly once: this PDF has " +
                    pageCount.ToString(CultureInfo.InvariantCulture) +
                    " page(s) but the order lists " +
                    parsed.Count.ToString(CultureInfo.InvariantCulture) +
                    ". Example: " + ExampleOrder(pageCount) + ". " +
                    "To keep only some pages, use Extract Pages instead.";
                return false;
            }
            zeroBasedOrder = parsed;
            return true;
        }

        static int CountExpanded(string trimmed, int pageCount)
        {
            int total = 0;
            string[] tokens = trimmed.Split(
                new[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string rawToken in tokens)
            {
                string token = rawToken.Trim();
                int dash = token.IndexOf('-');
                if (dash < 0) { total++; continue; }
                string left = token.Substring(0, dash).Trim();
                string right = token.Substring(dash + 1).Trim();
                int from = left.Length == 0 ? 1 : int.Parse(left, CultureInfo.InvariantCulture);
                int to = right.Length == 0 ? pageCount : int.Parse(right, CultureInfo.InvariantCulture);
                total += Math.Max(0, to - from + 1);
            }
            return total;
        }

        static string ExampleOrder(int pageCount)
        {
            if (pageCount <= 1) return "1";
            if (pageCount == 2) return "2,1";
            return pageCount.ToString(CultureInfo.InvariantCulture) + ",1-" +
                (pageCount - 1).ToString(CultureInfo.InvariantCulture);
        }

        static bool TryParsePage(string token, int pageCount,
            out int zeroBased, out string error)
        {
            zeroBased = -1;
            error = null;
            int page;
            if (!int.TryParse(token, NumberStyles.None,
                    CultureInfo.InvariantCulture, out page))
            {
                error = "'" + token + "' is not a page number. " +
                    "Use numbers and ranges, for example 1-3, 5.";
                return false;
            }
            if (page < 1 || page > pageCount)
            {
                error = "Page " + page.ToString(CultureInfo.InvariantCulture) +
                    " does not exist: this PDF has " +
                    pageCount.ToString(CultureInfo.InvariantCulture) +
                    " page(s), numbered 1-" +
                    pageCount.ToString(CultureInfo.InvariantCulture) + ".";
                return false;
            }
            zeroBased = page - 1;
            return true;
        }

        /// <summary>Normalizes a page rotation to 0/90/180/270.
        /// <paramref name="deltaDegrees"/> must be a multiple of 90;
        /// anything else returns the current value unchanged and sets
        /// <paramref name="error"/>.</summary>
        internal static int NormalizeRotate(int currentDegrees, int deltaDegrees,
            out string error)
        {
            error = null;
            if (deltaDegrees % 90 != 0)
            {
                error = "Rotation must be 90, 180 or 270 degrees.";
                return ((currentDegrees % 360) + 360) % 360;
            }
            return (((currentDegrees + deltaDegrees) % 360) + 360) % 360;
        }

        internal static string DescribeCompressLevel(PdfCompressLevel level)
        {
            switch (level)
            {
                case PdfCompressLevel.Fast:
                    return "Fast (lightest squeeze, quickest)";
                case PdfCompressLevel.Maximum:
                    return "Maximum (strongest squeeze, slowest)";
                default:
                    return "Balanced (recommended)";
            }
        }
    }
}
