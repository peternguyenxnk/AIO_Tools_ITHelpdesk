using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Optimizer {
    /// <summary>
    /// Dependency-free PDF tools (Utilities batch, v1.0.3 Preview).
    ///
    /// Library decision (evidence-based, recorded in WAITING_LIST 1.11 /
    /// ROADMAP section 7): NO new PDF dependency in this batch.
    /// - CI does run "nuget restore" (build.yml / ci.yaml) and
    ///   packages.config exists (Newtonsoft.Json 13.0.4), so a NuGet add is
    ///   mechanically possible.
    /// - BUT PDFsharp licensing changed: versions up to 6.2.4 are MIT;
    ///   6.5.0+ is dual AGPL-3.0 / commercial and requires a license call
    ///   in code. Pinning the last MIT build (6.2.4, netstandard2.0 core /
    ///   net462 GDI flavour) into this old-style packages.config net48
    ///   project, plus embedding/packaging its DLL(s) + license (release
    ///   ZIP currently ships only exe+config+YARA+rules; Newtonsoft is
    ///   embedded as a resource), cannot be verified without a CI run and
    ///   a Windows smoke test, and the AGPL trap on any future "update
    ///   packages" is a real owner/legal risk. This also matches the R2
    ///   decision in PdfExportHelper: prefer no PDF dependency until the
    ///   owner approves one.
    /// - Therefore this helper implements only what can be done honestly
    ///   with the PDF file format itself (ISO 32000 structure) and
    ///   System.Drawing: file info, images-to-PDF (JPEG embedded losslessly
    ///   as a DCTDecode image XObject; other formats re-encoded to JPEG by
    ///   GDI+ first), and extraction of embedded JPEG (DCTDecode) streams.
    ///   Merge / split / rotate / reorder / password / metadata editing /
    ///   PDF compression are WAITING on the pinned-library decision; the UI
    ///   says so instead of faking them.
    ///
    /// Parsing limits (stated in the UI): info/metadata/page-count use a
    /// plain-text scan of uncompressed dictionaries. PDFs that hide objects
    /// in compressed object streams / xref streams (common in modern
    /// producers) may report fewer pages or no metadata; the result says
    /// "estimate" in that case. Encrypted PDFs are detected (/Encrypt) and
    /// not decrypted.
    /// </summary>
    internal static class PdfToolsHelper {
        internal sealed class PdfInfo {
            public string Path;
            public long FileSize;
            public string HeaderVersion;
            public int PageCountEstimate;
            public int PagesTreeCount;
            public bool Encrypted;
            public bool HasObjectStreams;
            public readonly Dictionary<string, string> Metadata =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public string Error;

            public string Describe()
            {
                if (Error != null) return "ERROR: " + Error;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("File: " + Path);
                sb.AppendLine("Size: " + PanelUi.FormatBytes(FileSize) +
                    " (" + FileSize.ToString("N0", CultureInfo.InvariantCulture) + " bytes)");
                sb.AppendLine("PDF header version: " +
                    (string.IsNullOrEmpty(HeaderVersion) ? "not found (not a PDF?)" : HeaderVersion));
                int pages = Math.Max(PageCountEstimate, PagesTreeCount);
                sb.AppendLine("Pages: " + (pages > 0
                    ? pages.ToString(CultureInfo.InvariantCulture) +
                      (HasObjectStreams ? " (estimate - compressed object streams present)" : "")
                    : "could not determine (compressed object streams or damaged file)"));
                sb.AppendLine("Encrypted / password-protected: " + (Encrypted ? "YES (/Encrypt found)" : "no"));
                if (Metadata.Count == 0)
                {
                    sb.AppendLine("Metadata: none readable" +
                        (HasObjectStreams ? " (may be inside compressed object streams)" : ""));
                }
                else
                {
                    sb.AppendLine("Metadata:");
                    foreach (KeyValuePair<string, string> kv in Metadata)
                        sb.AppendLine("  " + kv.Key + ": " + kv.Value);
                }
                sb.AppendLine();
                sb.AppendLine("How this was read: plain scan of uncompressed PDF dictionaries " +
                    "(no PDF library). Modern PDFs can hide pages/metadata in compressed " +
                    "object streams, so treat page count/metadata as best-effort, not proof.");
                return sb.ToString();
            }
        }

        static readonly string[] MetadataKeys =
            { "Title", "Author", "Subject", "Keywords", "Creator", "Producer", "CreationDate", "ModDate" };

        /// <summary>Reads basic PDF info without any PDF library. Never throws.</summary>
        internal static PdfInfo ReadInfo(string path)
        {
            PdfInfo info = new PdfInfo { Path = path };
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists) { info.Error = "File not found: " + path; return info; }
                info.FileSize = fi.Length;
                // Cap the scan so a huge PDF cannot exhaust memory; header,
                // page dictionaries and the info dictionary are normally in
                // the first/last parts, but a plain scan needs the body.
                // 64 MiB cap is stated in the UI hover.
                const long cap = 64L * 1024 * 1024;
                byte[] data;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    long toRead = Math.Min(fi.Length, cap);
                    data = new byte[toRead];
                    int read = 0;
                    while (read < data.Length)
                    {
                        int n = fs.Read(data, read, data.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    if (read < data.Length) Array.Resize(ref data, read);
                }
                // Latin-1 keeps a 1:1 byte->char map so offsets/strings stay truthful.
                string text = Encoding.GetEncoding(28591).GetString(data);

                int header = text.IndexOf("%PDF-", StringComparison.Ordinal);
                if (header >= 0 && header < 1024)
                {
                    int end = header + 5;
                    while (end < text.Length && (char.IsDigit(text[end]) || text[end] == '.')) end++;
                    info.HeaderVersion = text.Substring(header + 5, end - (header + 5));
                }
                info.Encrypted = text.IndexOf("/Encrypt", StringComparison.Ordinal) >= 0;
                info.HasObjectStreams =
                    text.IndexOf("/ObjStm", StringComparison.Ordinal) >= 0 ||
                    text.IndexOf("/XRef", StringComparison.Ordinal) >= 0;

                // Page objects: "/Type /Page" but not "/Type /Pages".
                int pages = 0;
                int idx = 0;
                while (true)
                {
                    idx = text.IndexOf("/Type", idx, StringComparison.Ordinal);
                    if (idx < 0) break;
                    int p = SkipWhite(text, idx + 5);
                    if (MatchAt(text, p, "/Page") && !MatchAt(text, p, "/Pages"))
                        pages++;
                    idx = p + 1;
                }
                info.PageCountEstimate = pages;

                // Pages-tree /Count (largest wins; nested trees repeat counts).
                int tree = 0;
                idx = 0;
                while (true)
                {
                    idx = text.IndexOf("/Count", idx, StringComparison.Ordinal);
                    if (idx < 0) break;
                    int p = SkipWhite(text, idx + 6);
                    int value;
                    if (TryReadInt(text, p, out value) && value > tree && value < 1000000)
                        tree = value;
                    idx = p + 1;
                }
                info.PagesTreeCount = tree;

                foreach (string key in MetadataKeys)
                {
                    string value = ReadMetadataValue(text, key);
                    if (!string.IsNullOrEmpty(value)) info.Metadata[key] = value;
                }
                return info;
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
                return info;
            }
        }

        static bool MatchAt(string text, int pos, string token)
        {
            if (pos < 0 || pos + token.Length > text.Length) return false;
            return string.CompareOrdinal(text, pos, token, 0, token.Length) == 0;
        }

        static int SkipWhite(string text, int pos)
        {
            while (pos < text.Length &&
                   (text[pos] == ' ' || text[pos] == '\t' || text[pos] == '\r' || text[pos] == '\n'))
                pos++;
            return pos;
        }

        static bool TryReadInt(string text, int pos, out int value)
        {
            value = 0;
            int start = pos;
            long v = 0;
            while (pos < text.Length && char.IsDigit(text[pos]))
            {
                v = v * 10 + (text[pos] - '0');
                if (v > int.MaxValue) return false;
                pos++;
            }
            if (pos == start) return false;
            value = (int)v;
            return true;
        }

        /// <summary>
        /// Reads "/Key (literal string)" or "/Key &lt;hex string&gt;" from an
        /// uncompressed dictionary. Handles PDF escapes and UTF-16BE hex.
        /// </summary>
        static string ReadMetadataValue(string text, string key)
        {
            string token = "/" + key;
            int idx = 0;
            while (true)
            {
                idx = text.IndexOf(token, idx, StringComparison.Ordinal);
                if (idx < 0) return null;
                int p = idx + token.Length;
                // The key must end here (not /TitleX) and be followed by a string.
                if (p < text.Length && (char.IsLetterOrDigit(text[p]) || text[p] == '_'))
                {
                    idx = p;
                    continue;
                }
                p = SkipWhite(text, p);
                if (p < text.Length && text[p] == '(')
                {
                    StringBuilder sb = new StringBuilder();
                    int depth = 1;
                    p++;
                    while (p < text.Length && depth > 0)
                    {
                        char c = text[p++];
                        if (c == '\\' && p < text.Length)
                        {
                            char e = text[p++];
                            if (e == 'n') sb.Append('\n');
                            else if (e == 'r') sb.Append('\r');
                            else if (e == 't') sb.Append('\t');
                            else if (e == '(' || e == ')' || e == '\\') sb.Append(e);
                            else if (e >= '0' && e <= '7')
                            {
                                int oct = e - '0';
                                for (int i = 0; i < 2 && p < text.Length &&
                                     text[p] >= '0' && text[p] <= '7'; i++)
                                    oct = oct * 8 + (text[p++] - '0');
                                sb.Append((char)oct);
                            }
                            else sb.Append(e);
                        }
                        else if (c == '(') { depth++; sb.Append(c); }
                        else if (c == ')')
                        {
                            depth--;
                            if (depth > 0) sb.Append(c);
                        }
                        else sb.Append(c);
                    }
                    string literal = sb.ToString().Trim();
                    if (literal.Length > 0) return DecodePdfDocString(literal);
                }
                else if (p < text.Length && text[p] == '<' &&
                         !(p + 1 < text.Length && text[p + 1] == '<'))
                {
                    int end = text.IndexOf('>', p);
                    if (end > p)
                    {
                        string hex = text.Substring(p + 1, end - p - 1)
                            .Replace(" ", string.Empty).Replace("\r", string.Empty)
                            .Replace("\n", string.Empty).Replace("\t", string.Empty);
                        if (hex.Length % 2 == 1) hex += "0";
                        try
                        {
                            byte[] bytes = new byte[hex.Length / 2];
                            for (int i = 0; i < bytes.Length; i++)
                                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
                            string decoded = DecodePdfBytes(bytes);
                            if (!string.IsNullOrEmpty(decoded)) return decoded.Trim();
                        }
                        catch (FormatException) { /* not a hex string; keep scanning */ }
                        catch (OverflowException) { /* keep scanning */ }
                    }
                }
                idx = idx + token.Length;
            }
        }

        static string DecodePdfDocString(string literal)
        {
            // UTF-16BE with BOM often appears inside literal strings too.
            if (literal.Length >= 2 && literal[0] == '\u00FE' && literal[1] == '\u00FF')
            {
                byte[] bytes = Encoding.GetEncoding(28591).GetBytes(literal);
                return DecodePdfBytes(bytes);
            }
            return literal;
        }

        static string DecodePdfBytes(byte[] bytes)
        {
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            return Encoding.GetEncoding(28591).GetString(bytes);
        }

        // ------------------------------------------------------------------
        // Images -> PDF (manual, spec-shaped writer)
        // ------------------------------------------------------------------

        internal sealed class ImagesToPdfResult {
            public string OutputPath;
            public int Pages;
            public readonly List<string> Skipped = new List<string>();
            public string Error;
        }

        /// <summary>
        /// Creates a PDF with one image per page. JPEG inputs are embedded
        /// byte-for-byte (DCTDecode, lossless container); PNG/BMP/GIF/TIFF
        /// are decoded by GDI+ and re-encoded as JPEG quality 90 on white
        /// (transparency is flattened - stated in the UI). Page size fits
        /// the image aspect ratio inside A4 with margins. The output file
        /// is never overwritten: callers pass a fresh path (UniquePath).
        /// </summary>
        internal static ImagesToPdfResult ImagesToPdf(
            IList<string> imagePaths, string outputPath,
            CancellationToken token, Action<string> progress)
        {
            ImagesToPdfResult result = new ImagesToPdfResult { OutputPath = outputPath };
            List<byte[]> jpegs = new List<byte[]>();
            List<Size> sizes = new List<Size>();
            // Caps (stated in the UI): a runaway queue must not exhaust memory.
            const int MaxImages = 200;
            const long MaxImageBytes = 64L * 1024 * 1024;
            const long MaxTotalBytes = 256L * 1024 * 1024;
            long totalBytes = 0;
            if (imagePaths != null && imagePaths.Count > MaxImages)
            {
                result.Error = "Too many images: " + imagePaths.Count +
                    " selected, cap is " + MaxImages + " pages per PDF. Split the batch.";
                return result;
            }
            try
            {
                foreach (string path in imagePaths)
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        long fileBytes = new FileInfo(path).Length;
                        if (fileBytes > MaxImageBytes)
                        {
                            result.Skipped.Add(Path.GetFileName(path) + ": over the 64 MiB per-image cap");
                            continue;
                        }
                        byte[] jpeg;
                        Size size;
                        if (IsJpegFile(path))
                        {
                            jpeg = File.ReadAllBytes(path);
                            using (MemoryStream ms = new MemoryStream(jpeg))
                            using (Image img = Image.FromStream(ms))
                                size = img.Size;
                        }
                        else
                        {
                            jpeg = ImageCompressionHelper.EncodeAsJpeg(path, 90, 0, out size);
                        }
                        if (jpeg == null || jpeg.Length == 0 || size.Width <= 0 || size.Height <= 0)
                        {
                            result.Skipped.Add(Path.GetFileName(path) + ": could not decode");
                            continue;
                        }
                        totalBytes += jpeg.Length;
                        if (totalBytes > MaxTotalBytes)
                        {
                            result.Skipped.Add(Path.GetFileName(path) + ": 256 MiB total cap reached, remaining images skipped");
                            break;
                        }
                        jpegs.Add(jpeg);
                        sizes.Add(size);
                        if (progress != null)
                            progress("Added " + Path.GetFileName(path) +
                                " (" + size.Width + "x" + size.Height + ")");
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        result.Skipped.Add(Path.GetFileName(path) + ": " + ex.Message);
                    }
                }
                if (jpegs.Count == 0)
                {
                    result.Error = "No image could be added. " +
                        string.Join("; ", result.Skipped.ToArray());
                    return result;
                }
                WriteImagePdf(jpegs, sizes, outputPath);
                result.Pages = jpegs.Count;
                AuditChainHelper.Append("PdfImagesToPdf",
                    "Created PDF with " + result.Pages + " image page(s): " +
                    Path.GetFileName(outputPath));
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Cancelled.";
                TryDelete(outputPath);
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                TryDelete(outputPath);
                return result;
            }
        }

        static bool IsJpegFile(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    int a = fs.ReadByte();
                    int b = fs.ReadByte();
                    return a == 0xFF && b == 0xD8; // JPEG SOI marker
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>
        /// Minimal ISO 32000 writer: Catalog -> Pages -> Page(s), each page
        /// draws one DCTDecode image XObject with "q w 0 0 h x y cm /ImN Do Q",
        /// then a classic xref table + trailer with exact byte offsets.
        /// Mirror-tested outside Windows (same structure generated and
        /// validated with pdfinfo) before shipping in this batch.
        /// </summary>
        static void WriteImagePdf(List<byte[]> jpegs, List<Size> sizes, string outputPath)
        {
            // A4 in points (595.28 x 841.89), 36 pt margins.
            const double pageW = 595.28;
            const double pageH = 841.89;
            const double margin = 36.0;
            int pageCount = jpegs.Count;
            // Object layout: 1=Catalog, 2=Pages, then per page:
            // Page, Contents, Image XObject.
            int objectCount = 2 + pageCount * 3;
            long[] offsets = new long[objectCount + 1];
            using (FileStream fs = new FileStream(outputPath, FileMode.CreateNew, FileAccess.Write))
            {
                WriteAscii(fs, "%PDF-1.4\n%\u00E2\u00E3\u00CF\u00D3\n");
                offsets[1] = fs.Position;
                WriteAscii(fs, "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

                StringBuilder kids = new StringBuilder();
                for (int i = 0; i < pageCount; i++)
                {
                    if (i > 0) kids.Append(' ');
                    kids.Append((3 + i * 3).ToString(CultureInfo.InvariantCulture)).Append(" 0 R");
                }
                offsets[2] = fs.Position;
                WriteAscii(fs, "2 0 obj\n<< /Type /Pages /Kids [" + kids +
                    "] /Count " + pageCount.ToString(CultureInfo.InvariantCulture) +
                    " >>\nendobj\n");

                for (int i = 0; i < pageCount; i++)
                {
                    int pageObj = 3 + i * 3;
                    int contentObj = pageObj + 1;
                    int imageObj = pageObj + 2;
                    Size size = sizes[i];
                    double scale = Math.Min((pageW - margin * 2) / size.Width,
                                            (pageH - margin * 2) / size.Height);
                    double w = size.Width * scale;
                    double h = size.Height * scale;
                    double x = (pageW - w) / 2.0;
                    double y = (pageH - h) / 2.0;

                    offsets[pageObj] = fs.Position;
                    WriteAscii(fs, pageObj + " 0 obj\n<< /Type /Page /Parent 2 0 R " +
                        "/MediaBox [0 0 " + Num(pageW) + " " + Num(pageH) + "] " +
                        "/Resources << /XObject << /Im" + i + " " + imageObj + " 0 R >> >> " +
                        "/Contents " + contentObj + " 0 R >>\nendobj\n");

                    string content = "q\n" + Num(w) + " 0 0 " + Num(h) + " " +
                        Num(x) + " " + Num(y) + " cm\n/Im" + i + " Do\nQ\n";
                    byte[] contentBytes = Encoding.ASCII.GetBytes(content);
                    offsets[contentObj] = fs.Position;
                    WriteAscii(fs, contentObj + " 0 obj\n<< /Length " +
                        contentBytes.Length.ToString(CultureInfo.InvariantCulture) +
                        " >>\nstream\n");
                    fs.Write(contentBytes, 0, contentBytes.Length);
                    WriteAscii(fs, "endstream\nendobj\n");

                    offsets[imageObj] = fs.Position;
                    WriteAscii(fs, imageObj + " 0 obj\n<< /Type /XObject /Subtype /Image " +
                        "/Width " + size.Width.ToString(CultureInfo.InvariantCulture) +
                        " /Height " + size.Height.ToString(CultureInfo.InvariantCulture) +
                        " /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode " +
                        "/Length " + jpegs[i].Length.ToString(CultureInfo.InvariantCulture) +
                        " >>\nstream\n");
                    fs.Write(jpegs[i], 0, jpegs[i].Length);
                    WriteAscii(fs, "\nendstream\nendobj\n");
                }

                long xref = fs.Position;
                StringBuilder sb = new StringBuilder();
                sb.Append("xref\n0 ").Append(objectCount + 1).Append('\n');
                sb.Append("0000000000 65535 f \n");
                for (int i = 1; i <= objectCount; i++)
                {
                    sb.Append(offsets[i].ToString("D10", CultureInfo.InvariantCulture));
                    sb.Append(" 00000 n \n");
                }
                sb.Append("trailer\n<< /Size ").Append(objectCount + 1)
                  .Append(" /Root 1 0 R >>\nstartxref\n")
                  .Append(xref.ToString(CultureInfo.InvariantCulture))
                  .Append("\n%%EOF\n");
                WriteAscii(fs, sb.ToString());
            }
        }

        static string Num(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        static void WriteAscii(Stream stream, string text)
        {
            byte[] bytes = Encoding.GetEncoding(28591).GetBytes(text);
            stream.Write(bytes, 0, bytes.Length);
        }

        // ------------------------------------------------------------------
        // Extract embedded JPEG images
        // ------------------------------------------------------------------

        internal sealed class ExtractResult {
            public readonly List<string> Files = new List<string>();
            public string Error;
            public string Note;
        }

        /// <summary>
        /// Extracts uncompressed DCTDecode (JPEG) image streams byte-for-byte.
        /// Streams whose dictionary is compressed, encrypted, or uses another
        /// filter (Flate/JPX/CCITT) are not extracted - the note says so.
        /// Output names are made unique; nothing is overwritten.
        /// </summary>
        internal static ExtractResult ExtractJpegImages(
            string pdfPath, string outputFolder, CancellationToken token)
        {
            ExtractResult result = new ExtractResult();
            try
            {
                byte[] data = File.ReadAllBytes(pdfPath);
                string text = Encoding.GetEncoding(28591).GetString(data);
                if (text.IndexOf("/Encrypt", StringComparison.Ordinal) >= 0)
                {
                    result.Error = "This PDF is encrypted; embedded images were not extracted.";
                    return result;
                }
                Directory.CreateDirectory(outputFolder);
                string baseName = Path.GetFileNameWithoutExtension(pdfPath);
                int search = 0;
                int found = 0;
                while (true)
                {
                    token.ThrowIfCancellationRequested();
                    int streamIdx = text.IndexOf("stream", search, StringComparison.Ordinal);
                    if (streamIdx < 0) break;
                    // "endstream" contains "stream"; skip those hits.
                    if (streamIdx >= 3 && text.Substring(streamIdx - 3, 3) == "end")
                    {
                        search = streamIdx + 6;
                        continue;
                    }
                    int dataStart = streamIdx + 6;
                    if (dataStart < text.Length && text[dataStart] == '\r') dataStart++;
                    if (dataStart < text.Length && text[dataStart] == '\n') dataStart++;

                    // Dictionary is the << ... >> immediately before "stream".
                    int dictStart = text.LastIndexOf("<<", streamIdx, StringComparison.Ordinal);
                    string dict = dictStart >= 0
                        ? text.Substring(dictStart, streamIdx - dictStart)
                        : string.Empty;
                    search = dataStart;
                    if (dict.IndexOf("/DCTDecode", StringComparison.Ordinal) < 0) continue;

                    int length = -1;
                    int lenIdx = dict.IndexOf("/Length", StringComparison.Ordinal);
                    if (lenIdx >= 0)
                    {
                        int p = SkipWhite(dict, lenIdx + 7);
                        int value;
                        // Indirect length "/Length 12 0 R" is not resolved here.
                        if (TryReadInt(dict, p, out value))
                        {
                            int after = SkipWhite(dict, p + value.ToString(
                                CultureInfo.InvariantCulture).Length);
                            if (!(after < dict.Length && char.IsDigit(dict[after])))
                                length = value;
                        }
                    }
                    int dataEnd;
                    if (length > 0 && dataStart + length <= data.Length)
                    {
                        dataEnd = dataStart + length;
                    }
                    else
                    {
                        int endIdx = text.IndexOf("endstream", dataStart, StringComparison.Ordinal);
                        if (endIdx < 0) break;
                        dataEnd = endIdx;
                        while (dataEnd > dataStart &&
                               (data[dataEnd - 1] == (byte)'\n' || data[dataEnd - 1] == (byte)'\r'))
                            dataEnd--;
                    }
                    int count = dataEnd - dataStart;
                    if (count < 4) continue;
                    // A real JPEG stream starts with SOI (FF D8) and ends EOI (FF D9).
                    if (data[dataStart] != 0xFF || data[dataStart + 1] != 0xD8) continue;
                    if (data[dataEnd - 2] != 0xFF || data[dataEnd - 1] != 0xD9) continue;

                    found++;
                    string outPath = UniquePath(Path.Combine(outputFolder,
                        baseName + "_image" + found.ToString(CultureInfo.InvariantCulture) + ".jpg"));
                    using (FileStream fs = new FileStream(outPath, FileMode.CreateNew, FileAccess.Write))
                        fs.Write(data, dataStart, count);
                    result.Files.Add(outPath);
                    search = dataEnd;
                }
                if (result.Files.Count == 0)
                    result.Note = "No extractable JPEG (DCTDecode) image streams found. " +
                        "Images may use another filter (Flate/JPX/CCITT), be inside compressed " +
                        "object streams, or the PDF may contain no raster images.";
                else
                {
                    result.Note = "Extracted " + result.Files.Count +
                        " JPEG image(s) byte-for-byte (no re-encoding).";
                    AuditChainHelper.Append("PdfExtractImages",
                        "Extracted " + result.Files.Count + " JPEG image(s) from " +
                        Path.GetFileName(pdfPath));
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Cancelled.";
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }
        }

        /// <summary>Returns path, or path with " (2)", " (3)"... if it exists. Never overwrites.</summary>
        internal static string UniquePath(string path)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path);
            string name = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);
            for (int i = 2; i < 10000; i++)
            {
                string candidate = Path.Combine(dir,
                    name + " (" + i.ToString(CultureInfo.InvariantCulture) + ")" + ext);
                if (!File.Exists(candidate)) return candidate;
            }
            return Path.Combine(dir, name + "_" +
                DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ext);
        }

        static void TryDelete(string path)
        {
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); }
            catch (IOException) { /* partial output cleanup is best-effort */ }
            catch (UnauthorizedAccessException) { /* best-effort */ }
        }
    }
}
