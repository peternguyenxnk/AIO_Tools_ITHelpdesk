using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Optimizer {
    /// <summary>
    /// The only place that touches the PDFsharp library.
    /// PDFsharp-GDI is pinned to 6.2.4, the last MIT-licensed release;
    /// 6.5.0 and later are AGPL/commercial dual-licensed, so the package
    /// must never be upgraded past 6.2.4 (CI enforces the pin).
    /// </summary>
    internal static class PdfEngine {
        internal sealed class MergeResult {
            public string OutputPath;
            public int InputFiles;
            public int Pages;
            public string Error;
        }

        /// <summary>
        /// Merges two or more PDFs in order into a new file. Originals are
        /// never modified and an existing output file is never overwritten:
        /// the result is written to a temporary file in the output folder,
        /// reopened to verify the page count, then moved into place.
        /// Encrypted inputs that need a password are reported as an error.
        /// </summary>
        internal static MergeResult MergePdfs(
            IList<string> inputPaths, string outputPath,
            CancellationToken token, Action<string> progress)
        {
            MergeResult result = new MergeResult { OutputPath = outputPath };
            string tempPath = null;
            try
            {
                if (inputPaths == null || inputPaths.Count < 2)
                {
                    result.Error = "Select at least two PDF files to merge.";
                    return result;
                }
                if (string.IsNullOrEmpty(outputPath))
                {
                    result.Error = "No output path was given.";
                    return result;
                }
                if (File.Exists(outputPath))
                {
                    result.Error = "Output file already exists and is never overwritten: " + outputPath;
                    return result;
                }
                foreach (string input in inputPaths)
                {
                    if (!File.Exists(input))
                    {
                        result.Error = "Input file not found: " + input;
                        return result;
                    }
                    if (string.Equals(Path.GetFullPath(input), Path.GetFullPath(outputPath),
                            StringComparison.OrdinalIgnoreCase))
                    {
                        result.Error = "Output must be a new file, not one of the inputs: " + input;
                        return result;
                    }
                }

                string folder = Path.GetDirectoryName(Path.GetFullPath(outputPath));
                tempPath = Path.Combine(folder,
                    ".merge-" + Guid.NewGuid().ToString("N") + ".tmp.pdf");

                int expectedPages = 0;
                using (PdfDocument output = new PdfDocument())
                {
                    for (int i = 0; i < inputPaths.Count; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        if (progress != null)
                            progress("Merging " + (i + 1) + "/" + inputPaths.Count +
                                     ": " + Path.GetFileName(inputPaths[i]));
                        using (PdfDocument input = PdfReader.Open(
                                   inputPaths[i], PdfDocumentOpenMode.Import))
                        {
                            foreach (PdfPage page in input.Pages)
                            {
                                token.ThrowIfCancellationRequested();
                                output.AddPage(page);
                                expectedPages++;
                            }
                        }
                    }
                    if (expectedPages == 0)
                    {
                        result.Error = "The selected PDFs contain no pages.";
                        return result;
                    }
                    output.Save(tempPath);
                }

                // Verify before reporting success: reopen the written file
                // and check the page count matches the inputs.
                using (PdfDocument check = PdfReader.Open(
                           tempPath, PdfDocumentOpenMode.Import))
                {
                    if (check.PageCount != expectedPages)
                    {
                        result.Error = "Verification failed: merged file has " +
                            check.PageCount + " page(s), expected " + expectedPages + ".";
                        return result;
                    }
                }

                File.Move(tempPath, outputPath);
                tempPath = null;
                result.InputFiles = inputPaths.Count;
                result.Pages = expectedPages;
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Merge cancelled. No output file was created.";
                return result;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                return result;
            }
            finally
            {
                if (tempPath != null)
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                    catch { /* best-effort temp cleanup */ }
                }
            }
        }
        internal sealed class PageResult {
            public string OutputPath;
            public List<string> OutputPaths = new List<string>();
            public int Pages;
            public string Error;
        }

        internal sealed class PdfMetadata {
            public string Title;
            public string Author;
            public string Subject;
            public string Keywords;
            public int Pages;
            public string Error;
        }

        /// <summary>
        /// Parses a 1-based page expression such as "1-3,5,8-" (open end
        /// means "to the last page") into zero-based page indexes, keeping
        /// the order given and allowing repeats. Returns an error string,
        /// or null on success.
        /// </summary>
        internal static string ParsePages(string expression, int pageCount,
            out List<int> pages)
        {
            pages = new List<int>();
            if (pageCount <= 0) return "The PDF contains no pages.";
            if (string.IsNullOrWhiteSpace(expression))
                return "Enter pages such as 1-3,5,8- (the PDF has " +
                       pageCount + " page(s)).";
            foreach (string rawPart in expression.Split(','))
            {
                string part = rawPart.Trim();
                if (part.Length == 0)
                    return "Empty item in page list: \"" + expression + "\".";
                int dash = part.IndexOf('-');
                if (dash < 0)
                {
                    int single;
                    if (!int.TryParse(part, out single))
                        return "Not a page number: \"" + part + "\".";
                    if (single < 1 || single > pageCount)
                        return "Page " + single + " is outside 1-" + pageCount + ".";
                    pages.Add(single - 1);
                    continue;
                }
                string fromText = part.Substring(0, dash).Trim();
                string toText = part.Substring(dash + 1).Trim();
                int from, to;
                if (fromText.Length == 0)
                {
                    from = 1;
                }
                else if (!int.TryParse(fromText, out from))
                {
                    return "Not a page number: \"" + part + "\".";
                }
                if (toText.Length == 0)
                {
                    to = pageCount;
                }
                else if (!int.TryParse(toText, out to))
                {
                    return "Not a page number: \"" + part + "\".";
                }
                if (from < 1 || from > pageCount || to < 1 || to > pageCount)
                    return "Range \"" + part + "\" is outside 1-" + pageCount + ".";
                if (from <= to)
                {
                    for (int p = from; p <= to; p++) pages.Add(p - 1);
                }
                else
                {
                    for (int p = from; p >= to; p--) pages.Add(p - 1);
                }
            }
            if (pages.Count == 0) return "No pages were selected.";
            return null;
        }

        internal static PdfMetadata ReadMetadata(string inputPath)
        {
            PdfMetadata meta = new PdfMetadata();
            try
            {
                using (PdfDocument doc = PdfReader.Open(
                           inputPath, PdfDocumentOpenMode.Import))
                {
                    meta.Pages = doc.PageCount;
                    meta.Title = doc.Info.Title ?? string.Empty;
                    meta.Author = doc.Info.Author ?? string.Empty;
                    meta.Subject = doc.Info.Subject ?? string.Empty;
                    meta.Keywords = doc.Info.Keywords ?? string.Empty;
                }
            }
            catch (Exception ex) { meta.Error = ex.Message; }
            return meta;
        }

        static string CheckInputOutput(string inputPath, string outputPath)
        {
            if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
                return "Input file not found: " + inputPath;
            if (string.IsNullOrEmpty(outputPath))
                return "No output path was given.";
            if (File.Exists(outputPath))
                return "Output file already exists and is never overwritten: " +
                       outputPath;
            if (string.Equals(Path.GetFullPath(inputPath),
                    Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
                return "Output must be a new file, not the input file.";
            return null;
        }

        // Saves to a temp file beside the output, reopens it to verify the
        // page count, then moves it into place. Returns an error or null.
        static string SaveVerified(PdfDocument doc, string outputPath,
            int expectedPages)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            string tempPath = Path.Combine(folder,
                ".pdf-" + Guid.NewGuid().ToString("N") + ".tmp.pdf");
            try
            {
                doc.Save(tempPath);
                using (PdfDocument check = PdfReader.Open(
                           tempPath, PdfDocumentOpenMode.Import))
                {
                    if (check.PageCount != expectedPages)
                        return "Verification failed: output has " +
                               check.PageCount + " page(s), expected " +
                               expectedPages + ".";
                }
                File.Move(tempPath, outputPath);
                tempPath = null;
                return null;
            }
            finally
            {
                if (tempPath != null)
                {
                    try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                    catch { /* best-effort temp cleanup */ }
                }
            }
        }

        // Builds a new PDF from the given zero-based pages of the input,
        // in the given order (repeats allowed).
        static PageResult BuildFromPages(string inputPath, string outputPath,
            string expression, string verb,
            CancellationToken token, Action<string> progress)
        {
            PageResult result = new PageResult { OutputPath = outputPath };
            try
            {
                string check = CheckInputOutput(inputPath, outputPath);
                if (check != null) { result.Error = check; return result; }
                using (PdfDocument input = PdfReader.Open(
                           inputPath, PdfDocumentOpenMode.Import))
                {
                    List<int> pages;
                    string parseError = ParsePages(expression, input.PageCount,
                        out pages);
                    if (parseError != null) { result.Error = parseError; return result; }
                    using (PdfDocument output = new PdfDocument())
                    {
                        output.Info.Title = input.Info.Title;
                        output.Info.Author = input.Info.Author;
                        output.Info.Subject = input.Info.Subject;
                        output.Info.Keywords = input.Info.Keywords;
                        for (int i = 0; i < pages.Count; i++)
                        {
                            token.ThrowIfCancellationRequested();
                            if (progress != null)
                                progress(verb + " page " + (pages[i] + 1) +
                                         " (" + (i + 1) + "/" + pages.Count + ")");
                            output.AddPage(input.Pages[pages[i]]);
                        }
                        result.Error = SaveVerified(output, outputPath, pages.Count);
                        if (result.Error == null)
                        {
                            result.Pages = pages.Count;
                            result.OutputPaths.Add(outputPath);
                        }
                    }
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = verb + " cancelled. No output file was created.";
                return result;
            }
            catch (Exception ex) { result.Error = ex.Message; return result; }
        }

        /// <summary>Extracts the selected pages into one new PDF.</summary>
        internal static PageResult ExtractPages(string inputPath,
            string outputPath, string expression,
            CancellationToken token, Action<string> progress)
        {
            return BuildFromPages(inputPath, outputPath, expression,
                "Extracting", token, progress);
        }

        /// <summary>Writes the pages in the order given by the expression.</summary>
        internal static PageResult ReorderPages(string inputPath,
            string outputPath, string expression,
            CancellationToken token, Action<string> progress)
        {
            return BuildFromPages(inputPath, outputPath, expression,
                "Reordering", token, progress);
        }

        /// <summary>
        /// Splits a PDF into several files in the output folder. Each
        /// comma-separated part of the expression becomes one file; an
        /// empty expression splits every page into its own file. Existing
        /// files are never overwritten (a numeric suffix is added). If a
        /// later part fails, files already written are listed in the
        /// result and the error says so honestly.
        /// </summary>
        internal static PageResult SplitPdf(string inputPath,
            string outputFolder, string expression,
            CancellationToken token, Action<string> progress)
        {
            PageResult result = new PageResult { OutputPath = outputFolder };
            try
            {
                if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
                {
                    result.Error = "Input file not found: " + inputPath;
                    return result;
                }
                if (string.IsNullOrEmpty(outputFolder) ||
                    !Directory.Exists(outputFolder))
                {
                    result.Error = "Output folder not found: " + outputFolder;
                    return result;
                }
                string baseName = Path.GetFileNameWithoutExtension(inputPath);
                List<string> parts = new List<string>();
                using (PdfDocument probe = PdfReader.Open(
                           inputPath, PdfDocumentOpenMode.Import))
                {
                    if (string.IsNullOrWhiteSpace(expression))
                    {
                        for (int p = 1; p <= probe.PageCount; p++)
                            parts.Add(p.ToString(
                                System.Globalization.CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        foreach (string part in expression.Split(','))
                            if (part.Trim().Length > 0) parts.Add(part.Trim());
                        if (parts.Count == 0)
                        {
                            result.Error = "Enter page ranges such as 1-3,4-6 " +
                                "or leave empty for one file per page.";
                            return result;
                        }
                    }
                }
                for (int i = 0; i < parts.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    string name = baseName + "_part" + (i + 1) + "_p" +
                        parts[i].Replace("-", "_") + ".pdf";
                    string outputPath = UniqueOutput(
                        Path.Combine(outputFolder, name));
                    PageResult part = BuildFromPages(inputPath, outputPath,
                        parts[i], "Splitting", token, progress);
                    if (part.Error != null)
                    {
                        result.Error = part.Error +
                            (result.OutputPaths.Count > 0
                                ? " (" + result.OutputPaths.Count +
                                  " file(s) were already written.)"
                                : string.Empty);
                        return result;
                    }
                    result.OutputPaths.Add(outputPath);
                    result.Pages += part.Pages;
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Split cancelled." +
                    (result.OutputPaths.Count > 0
                        ? " " + result.OutputPaths.Count +
                          " file(s) were already written."
                        : " No output file was created.");
                return result;
            }
            catch (Exception ex) { result.Error = ex.Message; return result; }
        }

        static string UniqueOutput(string path)
        {
            if (!File.Exists(path)) return path;
            string folder = Path.GetDirectoryName(path);
            string name = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);
            for (int i = 2; ; i++)
            {
                string candidate = Path.Combine(folder, name + " (" + i + ")" + ext);
                if (!File.Exists(candidate)) return candidate;
            }
        }

        // Opens the input in Modify mode (keeps outlines/metadata), lets
        // the caller change it, then saves verified to the new output.
        static PageResult ModifyPdf(string inputPath, string outputPath,
            string verb, Func<PdfDocument, string> change,
            Func<PdfDocument, int> expectedPages,
            CancellationToken token, Action<string> progress)
        {
            PageResult result = new PageResult { OutputPath = outputPath };
            try
            {
                string check = CheckInputOutput(inputPath, outputPath);
                if (check != null) { result.Error = check; return result; }
                token.ThrowIfCancellationRequested();
                if (progress != null) progress(verb + "...");
                using (PdfDocument doc = PdfReader.Open(
                           inputPath, PdfDocumentOpenMode.Modify))
                {
                    string changeError = change(doc);
                    if (changeError != null) { result.Error = changeError; return result; }
                    token.ThrowIfCancellationRequested();
                    int expected = expectedPages(doc);
                    result.Error = SaveVerified(doc, outputPath, expected);
                    if (result.Error == null)
                    {
                        result.Pages = expected;
                        result.OutputPaths.Add(outputPath);
                    }
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = verb + " cancelled. No output file was created.";
                return result;
            }
            catch (Exception ex) { result.Error = ex.Message; return result; }
        }

        /// <summary>Deletes the selected pages, saving to a new file.</summary>
        internal static PageResult DeletePages(string inputPath,
            string outputPath, string expression,
            CancellationToken token, Action<string> progress)
        {
            return ModifyPdf(inputPath, outputPath, "Deleting pages",
                delegate(PdfDocument doc)
                {
                    List<int> pages;
                    string parseError = ParsePages(expression, doc.PageCount,
                        out pages);
                    if (parseError != null) return parseError;
                    HashSet<int> remove = new HashSet<int>(pages);
                    if (remove.Count >= doc.PageCount)
                        return "That would delete every page. " +
                               "Keep at least one page.";
                    List<int> sorted = new List<int>(remove);
                    sorted.Sort();
                    for (int i = sorted.Count - 1; i >= 0; i--)
                        doc.Pages.RemoveAt(sorted[i]);
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        /// <summary>
        /// Rotates the selected pages (empty expression = all pages) by
        /// 90, 180 or 270 degrees clockwise, saving to a new file.
        /// </summary>
        internal static PageResult RotatePages(string inputPath,
            string outputPath, string expression, int degrees,
            CancellationToken token, Action<string> progress)
        {
            int turn = ((degrees % 360) + 360) % 360;
            if (turn != 90 && turn != 180 && turn != 270)
            {
                return new PageResult
                {
                    OutputPath = outputPath,
                    Error = "Rotation must be 90, 180 or 270 degrees."
                };
            }
            return ModifyPdf(inputPath, outputPath, "Rotating pages",
                delegate(PdfDocument doc)
                {
                    List<int> pages;
                    if (string.IsNullOrWhiteSpace(expression))
                    {
                        pages = new List<int>();
                        for (int i = 0; i < doc.PageCount; i++) pages.Add(i);
                    }
                    else
                    {
                        string parseError = ParsePages(expression,
                            doc.PageCount, out pages);
                        if (parseError != null) return parseError;
                    }
                    foreach (int index in new HashSet<int>(pages))
                    {
                        PdfPage page = doc.Pages[index];
                        page.Rotate = ((page.Rotate + turn) % 360 + 360) % 360;
                    }
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        /// <summary>Edits title/author/subject/keywords into a new file.</summary>
        internal static PageResult EditMetadata(string inputPath,
            string outputPath, PdfMetadata meta,
            CancellationToken token, Action<string> progress)
        {
            return ModifyPdf(inputPath, outputPath, "Saving metadata",
                delegate(PdfDocument doc)
                {
                    doc.Info.Title = meta.Title ?? string.Empty;
                    doc.Info.Author = meta.Author ?? string.Empty;
                    doc.Info.Subject = meta.Subject ?? string.Empty;
                    doc.Info.Keywords = meta.Keywords ?? string.Empty;
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

    }
}
