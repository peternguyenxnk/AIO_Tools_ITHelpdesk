using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using PdfSharp.Drawing;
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
        /// Visual editor save: writes the given 1-based pages of the
        /// input, in the given order, applying each page's extra
        /// clockwise rotation delta (0/90/180/270) on top of its stored
        /// rotation. One pass, so reorder + delete + rotate combine
        /// cleanly. The original is never modified and an existing
        /// output is never overwritten (SaveVerified). A password is
        /// used only to open the input; the output is not encrypted.
        /// </summary>
        internal static PageResult BuildVisualCopy(string inputPath,
            string outputPath, IList<int> pagesOneBased,
            IList<int> rotationDeltas, string password,
            CancellationToken token, Action<string> progress)
        {
            PageResult result = new PageResult { OutputPath = outputPath };
            try
            {
                string check = CheckInputOutput(inputPath, outputPath);
                if (check != null) { result.Error = check; return result; }
                if (pagesOneBased == null || pagesOneBased.Count == 0)
                {
                    result.Error = "No pages were selected.";
                    return result;
                }
                using (PdfDocument input = string.IsNullOrEmpty(password)
                    ? PdfReader.Open(inputPath, PdfDocumentOpenMode.Import)
                    : PdfReader.Open(inputPath, password,
                        PdfDocumentOpenMode.Import))
                {
                    using (PdfDocument output = new PdfDocument())
                    {
                        output.Info.Title = input.Info.Title;
                        output.Info.Author = input.Info.Author;
                        output.Info.Subject = input.Info.Subject;
                        output.Info.Keywords = input.Info.Keywords;
                        for (int i = 0; i < pagesOneBased.Count; i++)
                        {
                            token.ThrowIfCancellationRequested();
                            int pageNumber = pagesOneBased[i];
                            if (pageNumber < 1 ||
                                pageNumber > input.PageCount)
                            {
                                result.Error = "Page " + pageNumber +
                                    " is outside 1-" + input.PageCount + ".";
                                return result;
                            }
                            if (progress != null)
                                progress("Saving page " + pageNumber +
                                    " (" + (i + 1) + "/" +
                                    pagesOneBased.Count + ")");
                            PdfPage page = output.AddPage(
                                input.Pages[pageNumber - 1]);
                            int delta = rotationDeltas != null &&
                                i < rotationDeltas.Count
                                ? ((rotationDeltas[i] % 360) + 360) % 360
                                : 0;
                            if (delta != 0)
                                page.Rotate = (page.Rotate + delta) % 360;
                        }
                        result.Error = SaveVerified(output, outputPath,
                            pagesOneBased.Count);
                        if (result.Error == null)
                        {
                            result.Pages = pagesOneBased.Count;
                            result.OutputPaths.Add(outputPath);
                        }
                    }
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Saving cancelled. No output file was created.";
                return result;
            }
            catch (Exception ex) { result.Error = ex.Message; return result; }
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

        // ---- Phase B: protection, stamps, compression ----

        internal sealed class ProtectOptions {
            public string UserPassword;
            public string OwnerPassword;
            public bool PermitPrint = true;
            public bool PermitCopy = true;
            public bool PermitModify;
            public bool PermitAnnotate;
        }

        internal sealed class CompressResult {
            public string OutputPath;
            public int Pages;
            public long BeforeBytes;
            public long AfterBytes;
            public int ImagesRecompressed;
            public int ImagesSkipped;
            public string Note;
            public string Error;
        }

        // SaveVerified variant that reopens with a password (protect).
        static string SaveVerified(PdfDocument doc, string outputPath,
            int expectedPages, string openPassword)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            string tempPath = Path.Combine(folder,
                ".pdf-" + Guid.NewGuid().ToString("N") + ".tmp.pdf");
            try
            {
                doc.Save(tempPath);
                using (PdfDocument check = string.IsNullOrEmpty(openPassword)
                    ? PdfReader.Open(tempPath, PdfDocumentOpenMode.Import)
                    : PdfReader.Open(tempPath, openPassword,
                        PdfDocumentOpenMode.Import))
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

        /// <summary>
        /// Saves a copy protected with AES-256 (encryption V5): optional
        /// open (user) password, optional owner password and permission
        /// flags. Passwords are used in memory only, never logged.
        /// </summary>
        internal static PageResult ProtectPdf(string inputPath,
            string outputPath, ProtectOptions options,
            CancellationToken token, Action<string> progress)
        {
            PageResult result = new PageResult { OutputPath = outputPath };
            try
            {
                string check = CheckInputOutput(inputPath, outputPath);
                if (check != null) { result.Error = check; return result; }
                if (options == null ||
                    (string.IsNullOrEmpty(options.UserPassword) &&
                     string.IsNullOrEmpty(options.OwnerPassword)))
                {
                    result.Error = "Set an open password and/or an owner password.";
                    return result;
                }
                token.ThrowIfCancellationRequested();
                if (progress != null) progress("Protecting PDF (AES-256)...");
                using (PdfDocument doc = PdfReader.Open(
                           inputPath, PdfDocumentOpenMode.Modify))
                {
                    doc.SecurityHandler.SetEncryptionToV5();
                    if (!string.IsNullOrEmpty(options.UserPassword))
                        doc.SecuritySettings.UserPassword = options.UserPassword;
                    if (!string.IsNullOrEmpty(options.OwnerPassword))
                        doc.SecuritySettings.OwnerPassword = options.OwnerPassword;
                    doc.SecuritySettings.PermitPrint = options.PermitPrint;
                    doc.SecuritySettings.PermitFullQualityPrint = options.PermitPrint;
                    doc.SecuritySettings.PermitExtractContent = options.PermitCopy;
                    doc.SecuritySettings.PermitModifyDocument = options.PermitModify;
                    doc.SecuritySettings.PermitAssembleDocument = options.PermitModify;
                    doc.SecuritySettings.PermitAnnotations = options.PermitAnnotate;
                    doc.SecuritySettings.PermitFormsFill = options.PermitAnnotate;
                    token.ThrowIfCancellationRequested();
                    string openPassword = !string.IsNullOrEmpty(options.UserPassword)
                        ? options.UserPassword : options.OwnerPassword;
                    result.Error = SaveVerified(doc, outputPath,
                        doc.PageCount, openPassword);
                    if (result.Error == null)
                    {
                        result.Pages = doc.PageCount;
                        result.OutputPaths.Add(outputPath);
                    }
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Protect cancelled. No output file was created.";
                return result;
            }
            catch (Exception ex) { result.Error = ex.Message; return result; }
        }

        /// <summary>
        /// Saves an unprotected copy of a PDF the user can open with the
        /// password they supply. A wrong password is an honest error and
        /// no output file is created.
        /// </summary>
        internal static PageResult UnlockPdf(string inputPath,
            string outputPath, string password,
            CancellationToken token, Action<string> progress)
        {
            PageResult result = new PageResult { OutputPath = outputPath };
            try
            {
                string check = CheckInputOutput(inputPath, outputPath);
                if (check != null) { result.Error = check; return result; }
                if (string.IsNullOrEmpty(password))
                {
                    result.Error = "Enter the password that opens this PDF.";
                    return result;
                }
                token.ThrowIfCancellationRequested();
                if (progress != null) progress("Removing password protection...");
                PdfDocument doc;
                try
                {
                    doc = PdfReader.Open(inputPath, password,
                        PdfDocumentOpenMode.Modify);
                }
                catch (Exception)
                {
                    result.Error = "That password does not open this PDF " +
                        "(or it only grants limited rights). No file was created.";
                    return result;
                }
                using (doc)
                {
                    doc.SecurityHandler.SetEncryptionToNoneAndResetPasswords();
                    token.ThrowIfCancellationRequested();
                    result.Error = SaveVerified(doc, outputPath, doc.PageCount);
                    if (result.Error == null)
                    {
                        result.Pages = doc.PageCount;
                        result.OutputPaths.Add(outputPath);
                    }
                }
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Unlock cancelled. No output file was created.";
                return result;
            }
            catch (Exception ex) { result.Error = ex.Message; return result; }
        }

        static List<int> SelectedPages(string expression, int pageCount,
            out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(expression))
            {
                List<int> all = new List<int>();
                for (int i = 0; i < pageCount; i++) all.Add(i);
                return all;
            }
            List<int> pages;
            error = ParsePages(expression, pageCount, out pages);
            if (error != null) return null;
            return new List<int>(new HashSet<int>(pages));
        }

        /// <summary>
        /// Draws a diagonal semi-transparent text watermark on the
        /// selected pages (empty expression = all pages).
        /// </summary>
        internal static PageResult AddWatermark(string inputPath,
            string outputPath, string text, string expression,
            CancellationToken token, Action<string> progress)
        {
            if (string.IsNullOrWhiteSpace(text))
                return new PageResult { OutputPath = outputPath,
                    Error = "Enter watermark text." };
            return ModifyPdf(inputPath, outputPath, "Adding watermark",
                delegate(PdfDocument doc)
                {
                    string error;
                    List<int> pages = SelectedPages(expression,
                        doc.PageCount, out error);
                    if (error != null) return error;
                    foreach (int index in pages)
                    {
                        token.ThrowIfCancellationRequested();
                        PdfPage page = doc.Pages[index];
                        double w = page.Width.Point;
                        double h = page.Height.Point;
                        double fontSize = Math.Max(24, w / 9);
                        using (PdfSharp.Drawing.XGraphics gfx =
                            PdfSharp.Drawing.XGraphics.FromPdfPage(page,
                                PdfSharp.Drawing.XGraphicsPdfPageOptions.Append))
                        {
                            PdfSharp.Drawing.XFont font =
                                UnicodeFont(fontSize, true);
                            PdfSharp.Drawing.XSolidBrush brush =
                                new PdfSharp.Drawing.XSolidBrush(
                                    PdfSharp.Drawing.XColor.FromArgb(80, 200, 30, 30));
                            PdfSharp.Drawing.XStringFormat format =
                                new PdfSharp.Drawing.XStringFormat();
                            format.Alignment =
                                PdfSharp.Drawing.XStringAlignment.Center;
                            format.LineAlignment =
                                PdfSharp.Drawing.XLineAlignment.Center;
                            PdfSharp.Drawing.XGraphicsState state = gfx.Save();
                            gfx.TranslateTransform(w / 2, h / 2);
                            gfx.RotateTransform(-45);
                            gfx.DrawString(text, font, brush, 0, 0, format);
                            gfx.Restore(state);
                        }
                        if (progress != null)
                            progress("Watermarking page " + (index + 1) +
                                     "/" + doc.PageCount);
                    }
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        /// <summary>
        /// Draws header/footer text on every page. Placeholders {page}
        /// and {pages} are replaced. Position: bottom-center (default),
        /// bottom-left, bottom-right, top-center, top-left, top-right —
        /// the footer uses the chosen position; a header, when given,
        /// is centered at the top.
        /// </summary>
        internal static PageResult AddPageNumbers(string inputPath,
            string outputPath, string footerTemplate, string headerTemplate,
            string position,
            CancellationToken token, Action<string> progress)
        {
            if (string.IsNullOrWhiteSpace(footerTemplate) &&
                string.IsNullOrWhiteSpace(headerTemplate))
                return new PageResult { OutputPath = outputPath,
                    Error = "Enter footer and/or header text, e.g. Page {page} of {pages}." };
            string pos = (position ?? "bottom-center").Trim().ToLowerInvariant();
            return ModifyPdf(inputPath, outputPath, "Adding page numbers",
                delegate(PdfDocument doc)
                {
                    for (int i = 0; i < doc.PageCount; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        PdfPage page = doc.Pages[i];
                        double w = page.Width.Point;
                        double h = page.Height.Point;
                        using (PdfSharp.Drawing.XGraphics gfx =
                            PdfSharp.Drawing.XGraphics.FromPdfPage(page,
                                PdfSharp.Drawing.XGraphicsPdfPageOptions.Append))
                        {
                            PdfSharp.Drawing.XFont font =
                                UnicodeFont(10, false);
                            PdfSharp.Drawing.XSolidBrush brush =
                                new PdfSharp.Drawing.XSolidBrush(
                                    PdfSharp.Drawing.XColor.FromArgb(90, 90, 90));
                            if (!string.IsNullOrWhiteSpace(headerTemplate))
                            {
                                DrawStamp(gfx, FillTemplate(headerTemplate,
                                    i + 1, doc.PageCount), font, brush,
                                    w, 24, "center");
                            }
                            if (!string.IsNullOrWhiteSpace(footerTemplate))
                            {
                                bool top = pos.StartsWith("top");
                                string align = pos.EndsWith("left") ? "left"
                                    : pos.EndsWith("right") ? "right" : "center";
                                DrawStamp(gfx, FillTemplate(footerTemplate,
                                    i + 1, doc.PageCount), font, brush,
                                    w, top ? 24 : h - 24, align);
                            }
                        }
                        if (progress != null)
                            progress("Stamping page " + (i + 1) +
                                     "/" + doc.PageCount);
                    }
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        static string FillTemplate(string template, int page, int pages)
        {
            return template
                .Replace("{page}", page.ToString(
                    System.Globalization.CultureInfo.InvariantCulture))
                .Replace("{pages}", pages.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
        }

        static void DrawStamp(PdfSharp.Drawing.XGraphics gfx, string text,
            PdfSharp.Drawing.XFont font, PdfSharp.Drawing.XBrush brush,
            double pageWidth, double y, string align)
        {
            PdfSharp.Drawing.XStringFormat format =
                new PdfSharp.Drawing.XStringFormat();
            format.LineAlignment = PdfSharp.Drawing.XLineAlignment.Center;
            double x;
            if (align == "left")
            {
                format.Alignment = PdfSharp.Drawing.XStringAlignment.Near;
                x = 36;
            }
            else if (align == "right")
            {
                format.Alignment = PdfSharp.Drawing.XStringAlignment.Far;
                x = pageWidth - 36;
            }
            else
            {
                format.Alignment = PdfSharp.Drawing.XStringAlignment.Center;
                x = pageWidth / 2;
            }
            gfx.DrawString(text, font, brush, x, y, format);
        }

        // ---- Compression with image recompression ----

        sealed class CompressPreset {
            public int MaxDimension;
            public long JpegQuality;
            public bool Grayscale;
            public CompressPreset(int maxDimension, long quality, bool gray)
            {
                MaxDimension = maxDimension;
                JpegQuality = quality;
                Grayscale = gray;
            }
        }

        static CompressPreset PresetFor(int intensity, int step)
        {
            // intensity: 1 Balanced, 2 Strong, 3 Maximum. Extra steps
            // (target-size retries) go progressively stronger.
            int level = intensity + step;
            if (level <= 1) return new CompressPreset(2200, 72, false);
            if (level == 2) return new CompressPreset(1600, 55, false);
            if (level == 3) return new CompressPreset(1100, 42, true);
            if (level == 4) return new CompressPreset(850, 34, true);
            return new CompressPreset(650, 26, true);
        }

        /// <summary>
        /// Re-saves a PDF with stream compression and recompresses
        /// embedded JPEG images (downscale + JPEG re-encode; Maximum
        /// also converts to grayscale). Images that cannot be safely
        /// recompressed (alpha mask, non-JPEG filters, CMYK, masks)
        /// are left untouched and counted as skipped. With a target
        /// size, progressively stronger settings are retried and the
        /// smallest result is kept; sizes are reported honestly.
        /// </summary>
        internal static CompressResult CompressPdf(string inputPath,
            string outputPath, int intensity, long targetBytes,
            CancellationToken token, Action<string> progress)
        {
            CompressResult result = new CompressResult
                { OutputPath = outputPath };
            string bestTemp = null;
            try
            {
                string check = CheckInputOutput(inputPath, outputPath);
                if (check != null) { result.Error = check; return result; }
                if (intensity < 1) intensity = 1;
                if (intensity > 3) intensity = 3;
                result.BeforeBytes = new FileInfo(inputPath).Length;
                string folder = Path.GetDirectoryName(
                    Path.GetFullPath(outputPath));
                long bestSize = long.MaxValue;
                int maxSteps = targetBytes > 0 ? 4 : 1;
                for (int step = 0; step < maxSteps; step++)
                {
                    token.ThrowIfCancellationRequested();
                    CompressPreset preset = PresetFor(intensity, step);
                    if (progress != null)
                        progress("Compressing (attempt " + (step + 1) +
                            ", max " + preset.MaxDimension + " px, JPEG " +
                            preset.JpegQuality + ")...");
                    string tempPath = Path.Combine(folder,
                        ".compress-" + Guid.NewGuid().ToString("N") + ".tmp.pdf");
                    int recompressed, skipped, pages;
                    string error = CompressOnce(inputPath, tempPath, preset,
                        token, out recompressed, out skipped, out pages);
                    if (error != null)
                    {
                        try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                        catch { }
                        result.Error = error;
                        return result;
                    }
                    long size = new FileInfo(tempPath).Length;
                    if (size < bestSize)
                    {
                        if (bestTemp != null)
                        {
                            try { File.Delete(bestTemp); } catch { }
                        }
                        bestTemp = tempPath;
                        bestSize = size;
                        result.ImagesRecompressed = recompressed;
                        result.ImagesSkipped = skipped;
                        result.Pages = pages;
                    }
                    else
                    {
                        try { File.Delete(tempPath); } catch { }
                    }
                    if (targetBytes <= 0 || bestSize <= targetBytes) break;
                }
                // Verify the kept file by reopening it.
                using (PdfDocument verify = PdfReader.Open(
                           bestTemp, PdfDocumentOpenMode.Import))
                {
                    if (verify.PageCount != result.Pages)
                    {
                        result.Error = "Verification failed: compressed file has " +
                            verify.PageCount + " page(s), expected " +
                            result.Pages + ".";
                        return result;
                    }
                }
                File.Move(bestTemp, outputPath);
                bestTemp = null;
                result.AfterBytes = bestSize;
                if (targetBytes > 0 && bestSize > targetBytes)
                    result.Note = "Target size was not reached; this is the " +
                        "smallest size achieved with the strongest settings.";
                else if (bestSize >= result.BeforeBytes)
                    result.Note = "The compressed copy is not smaller than " +
                        "the original (its images may already be optimized).";
                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "Compression cancelled. No output file was created.";
                return result;
            }
            catch (Exception ex) { result.Error = ex.Message; return result; }
            finally
            {
                if (bestTemp != null)
                {
                    try { if (File.Exists(bestTemp)) File.Delete(bestTemp); }
                    catch { /* best-effort temp cleanup */ }
                }
            }
        }

        static string CompressOnce(string inputPath, string tempPath,
            CompressPreset preset, CancellationToken token,
            out int recompressed, out int skipped, out int pages)
        {
            recompressed = 0;
            skipped = 0;
            pages = 0;
            try
            {
                using (PdfDocument doc = PdfReader.Open(
                           inputPath, PdfDocumentOpenMode.Modify))
                {
                    pages = doc.PageCount;
                    HashSet<string> seen = new HashSet<string>();
                    foreach (PdfPage page in doc.Pages)
                    {
                        token.ThrowIfCancellationRequested();
                        PdfDictionary resources =
                            page.Elements.GetDictionary("/Resources");
                        if (resources == null) continue;
                        PdfDictionary xobjects =
                            resources.Elements.GetDictionary("/XObject");
                        if (xobjects == null) continue;
                        foreach (string key in xobjects.Elements.Keys)
                        {
                            token.ThrowIfCancellationRequested();
                            PdfDictionary image =
                                xobjects.Elements.GetDictionary(key);
                            if (image == null || image.Stream == null) continue;
                            string subtype = image.Elements.GetName("/Subtype");
                            if (subtype != "/Image") continue;
                            PdfSharp.Pdf.Advanced.PdfReference reference =
                                xobjects.Elements[key] as
                                    PdfSharp.Pdf.Advanced.PdfReference;
                            string id = reference != null
                                ? reference.ToString()
                                : key + "@" + page.GetHashCode();
                            if (!seen.Add(id)) continue;
                            if (TryRecompressImage(image, preset))
                                recompressed++;
                            else
                                skipped++;
                        }
                    }
                    doc.Options.CompressContentStreams = true;
                    doc.Options.FlateEncodeMode =
                        PdfSharp.Pdf.PdfFlateEncodeMode.BestCompression;
                    doc.Save(tempPath);
                }
                return null;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return ex.Message; }
        }

        // Recompresses one JPEG image XObject in place. Returns false
        // (image untouched) for anything unsafe: alpha/soft masks,
        // image masks, non-JPEG filters, CMYK or unusual color spaces,
        // or images already small enough that re-encoding would grow
        // them.
        static bool TryRecompressImage(
            PdfDictionary image, CompressPreset preset)
        {
            try
            {
                if (image.Elements.ContainsKey("/SMask") ||
                    image.Elements.ContainsKey("/Mask"))
                    return false;
                if (image.Elements.GetBoolean("/ImageMask")) return false;
                string filter = image.Elements.GetName("/Filter");
                if (filter != "/DCTDecode") return false;
                string colorSpace = image.Elements.GetName("/ColorSpace");
                if (colorSpace != "/DeviceRGB" &&
                    colorSpace != "/DeviceGray")
                    return false;
                int bits = image.Elements.GetInteger("/BitsPerComponent");
                if (bits != 8) return false;
                byte[] original = image.Stream.Value;
                if (original == null || original.Length < 8192) return false;

                using (System.IO.MemoryStream input =
                           new System.IO.MemoryStream(original))
                using (System.Drawing.Image decoded =
                           System.Drawing.Image.FromStream(input))
                {
                    int width = decoded.Width;
                    int height = decoded.Height;
                    double scale = Math.Min(1.0,
                        (double)preset.MaxDimension / Math.Max(width, height));
                    int newWidth = Math.Max(1, (int)Math.Round(width * scale));
                    int newHeight = Math.Max(1, (int)Math.Round(height * scale));
                    using (System.Drawing.Bitmap bitmap =
                               new System.Drawing.Bitmap(newWidth, newHeight,
                                   System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                    {
                        using (System.Drawing.Graphics graphics =
                                   System.Drawing.Graphics.FromImage(bitmap))
                        {
                            graphics.InterpolationMode =
                                System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            graphics.Clear(System.Drawing.Color.White);
                            if (preset.Grayscale)
                            {
                                System.Drawing.Imaging.ColorMatrix matrix =
                                    new System.Drawing.Imaging.ColorMatrix(
                                        new float[][]
                                        {
                                            new float[] { 0.299f, 0.299f, 0.299f, 0, 0 },
                                            new float[] { 0.587f, 0.587f, 0.587f, 0, 0 },
                                            new float[] { 0.114f, 0.114f, 0.114f, 0, 0 },
                                            new float[] { 0, 0, 0, 1, 0 },
                                            new float[] { 0, 0, 0, 0, 1 }
                                        });
                                using (System.Drawing.Imaging.ImageAttributes attrs =
                                           new System.Drawing.Imaging.ImageAttributes())
                                {
                                    attrs.SetColorMatrix(matrix);
                                    graphics.DrawImage(decoded,
                                        new System.Drawing.Rectangle(
                                            0, 0, newWidth, newHeight),
                                        0, 0, width, height,
                                        System.Drawing.GraphicsUnit.Pixel, attrs);
                                }
                            }
                            else
                            {
                                graphics.DrawImage(decoded, 0, 0,
                                    newWidth, newHeight);
                            }
                        }
                        byte[] encoded = EncodeJpeg(bitmap, preset.JpegQuality);
                        if (encoded == null || encoded.Length >= original.Length)
                            return false;
                        image.Elements.SetInteger("/Width", newWidth);
                        image.Elements.SetInteger("/Height", newHeight);
                        // Grayscale pixels are still stored as an RGB
                        // JPEG (GDI+ encodes 24bpp), so the color space
                        // stays DeviceRGB; gray content compresses well.
                        image.Elements.SetName("/ColorSpace", "/DeviceRGB");
                        image.Elements.SetName("/Filter", "/DCTDecode");
                        image.Elements.Remove("/DecodeParms");
                        image.Elements.Remove("/Decode");
                        image.Stream.Value = encoded;
                        image.Elements.SetInteger("/Length", encoded.Length);
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        static byte[] EncodeJpeg(System.Drawing.Bitmap bitmap, long quality)
        {
            System.Drawing.Imaging.ImageCodecInfo codec = null;
            foreach (System.Drawing.Imaging.ImageCodecInfo candidate in
                     System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders())
            {
                if (candidate.MimeType == "image/jpeg") { codec = candidate; break; }
            }
            if (codec == null) return null;
            using (System.Drawing.Imaging.EncoderParameters parameters =
                       new System.Drawing.Imaging.EncoderParameters(1))
            {
                parameters.Param[0] = new System.Drawing.Imaging.EncoderParameter(
                    System.Drawing.Imaging.Encoder.Quality, quality);
                using (System.IO.MemoryStream output =
                           new System.IO.MemoryStream())
                {
                    bitmap.Save(output, codec, parameters);
                    return output.ToArray();
                }
            }
        }

        // ---- Writing / annotation tools ----

        // Preset anchor point (top-left origin, points) for stamps.
        static void AnchorPoint(string position, double pageWidth,
            double pageHeight, double itemWidth, double itemHeight,
            out double x, out double y)
        {
            string pos = (position ?? "bottom-right").Trim().ToLowerInvariant();
            double margin = 36;
            if (pos.Contains("left")) x = margin;
            else if (pos.Contains("center")) x = (pageWidth - itemWidth) / 2;
            else x = pageWidth - margin - itemWidth;
            if (pos.Contains("top")) y = margin;
            else if (pos.Contains("middle")) y = (pageHeight - itemHeight) / 2;
            else y = pageHeight - margin - itemHeight;
            if (x < 0) x = 0;
            if (y < 0) y = 0;
        }

        static PdfSharp.Drawing.XFont UnicodeFont(double size, bool bold)
        {
            // Unicode encoding so Vietnamese diacritics render; Arial on
            // Windows covers Vietnamese and PDFsharp embeds a subset.
            return new PdfSharp.Drawing.XFont("Arial", size,
                bold ? PdfSharp.Drawing.XFontStyleEx.Bold
                     : PdfSharp.Drawing.XFontStyleEx.Regular,
                new PdfSharp.Drawing.XPdfFontOptions(
                    PdfFontEncoding.Unicode));
        }

        static PdfSharp.Drawing.XColor ParseColor(string name, int alpha)
        {
            switch ((name ?? "black").Trim().ToLowerInvariant())
            {
                case "red": return PdfSharp.Drawing.XColor.FromArgb(alpha, 200, 30, 30);
                case "blue": return PdfSharp.Drawing.XColor.FromArgb(alpha, 30, 80, 200);
                case "green": return PdfSharp.Drawing.XColor.FromArgb(alpha, 20, 140, 60);
                case "yellow": return PdfSharp.Drawing.XColor.FromArgb(alpha, 250, 220, 40);
                case "orange": return PdfSharp.Drawing.XColor.FromArgb(alpha, 240, 140, 20);
                case "white": return PdfSharp.Drawing.XColor.FromArgb(alpha, 255, 255, 255);
                default: return PdfSharp.Drawing.XColor.FromArgb(alpha, 0, 0, 0);
            }
        }

        /// <summary>
        /// Burns a text box onto one page (1-based) at a preset position
        /// (top-left, top-center, top-right, middle-center, bottom-left,
        /// bottom-center, bottom-right). Supports Vietnamese text.
        /// </summary>
        internal static PageResult AddTextBox(string inputPath,
            string outputPath, int pageNumber, string text,
            string position, double fontSize, string color,
            CancellationToken token, Action<string> progress)
        {
            if (string.IsNullOrWhiteSpace(text))
                return new PageResult { OutputPath = outputPath,
                    Error = "Enter the text to write." };
            if (fontSize < 6) fontSize = 6;
            if (fontSize > 72) fontSize = 72;
            return ModifyPdf(inputPath, outputPath, "Writing text",
                delegate(PdfDocument doc)
                {
                    if (pageNumber < 1 || pageNumber > doc.PageCount)
                        return "Page " + pageNumber + " is outside 1-" +
                               doc.PageCount + ".";
                    PdfPage page = doc.Pages[pageNumber - 1];
                    using (PdfSharp.Drawing.XGraphics gfx =
                        PdfSharp.Drawing.XGraphics.FromPdfPage(page,
                            PdfSharp.Drawing.XGraphicsPdfPageOptions.Append))
                    {
                        PdfSharp.Drawing.XFont font =
                            UnicodeFont(fontSize, false);
                        PdfSharp.Drawing.XSize size =
                            gfx.MeasureString(text, font);
                        double x, y;
                        AnchorPoint(position, page.Width.Point,
                            page.Height.Point, size.Width, size.Height,
                            out x, out y);
                        gfx.DrawString(text, font,
                            new PdfSharp.Drawing.XSolidBrush(
                                ParseColor(color, 255)), x, y + size.Height);
                    }
                    if (progress != null)
                        progress("Wrote text on page " + pageNumber);
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        /// <summary>
        /// Highlights an area of one page with a translucent rectangle
        /// (mode "highlight"), or draws an underline / strikethrough
        /// line across the area. This marks a region; it does not
        /// select underlying text (that needs a text-extraction engine).
        /// Area is given as fractions of page width/height (0-1):
        /// x, y from the top-left, plus width and height.
        /// </summary>
        internal static PageResult HighlightArea(string inputPath,
            string outputPath, int pageNumber, string mode,
            double xFraction, double yFraction,
            double widthFraction, double heightFraction, string color,
            CancellationToken token, Action<string> progress)
        {
            return ModifyPdf(inputPath, outputPath, "Marking area",
                delegate(PdfDocument doc)
                {
                    if (pageNumber < 1 || pageNumber > doc.PageCount)
                        return "Page " + pageNumber + " is outside 1-" +
                               doc.PageCount + ".";
                    PdfPage page = doc.Pages[pageNumber - 1];
                    double w = page.Width.Point;
                    double h = page.Height.Point;
                    double x = Clamp01(xFraction) * w;
                    double y = Clamp01(yFraction) * h;
                    double width = Math.Max(4, Clamp01(widthFraction) * w);
                    double height = Math.Max(3, Clamp01(heightFraction) * h);
                    string m = (mode ?? "highlight").Trim().ToLowerInvariant();
                    using (PdfSharp.Drawing.XGraphics gfx =
                        PdfSharp.Drawing.XGraphics.FromPdfPage(page,
                            PdfSharp.Drawing.XGraphicsPdfPageOptions.Append))
                    {
                        if (m == "underline" || m == "strikethrough")
                        {
                            double lineY = m == "underline"
                                ? y + height : y + height / 2;
                            PdfSharp.Drawing.XPen pen =
                                new PdfSharp.Drawing.XPen(
                                    ParseColor(color, 255), 1.6);
                            gfx.DrawLine(pen, x, lineY, x + width, lineY);
                        }
                        else
                        {
                            PdfSharp.Drawing.XSolidBrush brush =
                                new PdfSharp.Drawing.XSolidBrush(
                                    ParseColor(
                                        string.IsNullOrEmpty(color)
                                            ? "yellow" : color, 90));
                            gfx.DrawRectangle(brush, x, y, width, height);
                        }
                    }
                    if (progress != null)
                        progress("Marked area on page " + pageNumber);
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        static double Clamp01(double value)
        {
            if (double.IsNaN(value) || value < 0) return 0;
            if (value > 1) return 1;
            return value;
        }

        /// <summary>
        /// Draws a simple shape on one page at a preset position:
        /// rectangle, ellipse, line, arrow, check or cross.
        /// Size is the shape width in points.
        /// </summary>
        internal static PageResult DrawShape(string inputPath,
            string outputPath, int pageNumber, string shape,
            string position, double size, string color,
            CancellationToken token, Action<string> progress)
        {
            if (size < 10) size = 10;
            if (size > 400) size = 400;
            return ModifyPdf(inputPath, outputPath, "Drawing shape",
                delegate(PdfDocument doc)
                {
                    if (pageNumber < 1 || pageNumber > doc.PageCount)
                        return "Page " + pageNumber + " is outside 1-" +
                               doc.PageCount + ".";
                    PdfPage page = doc.Pages[pageNumber - 1];
                    double x, y;
                    AnchorPoint(position, page.Width.Point,
                        page.Height.Point, size, size * 0.7, out x, out y);
                    string s = (shape ?? "rectangle").Trim().ToLowerInvariant();
                    using (PdfSharp.Drawing.XGraphics gfx =
                        PdfSharp.Drawing.XGraphics.FromPdfPage(page,
                            PdfSharp.Drawing.XGraphicsPdfPageOptions.Append))
                    {
                        PdfSharp.Drawing.XPen pen =
                            new PdfSharp.Drawing.XPen(ParseColor(color, 255), 2);
                        if (s == "ellipse")
                            gfx.DrawEllipse(pen, x, y, size, size * 0.7);
                        else if (s == "line")
                            gfx.DrawLine(pen, x, y + size * 0.35,
                                x + size, y + size * 0.35);
                        else if (s == "arrow")
                        {
                            double midY = y + size * 0.35;
                            gfx.DrawLine(pen, x, midY, x + size, midY);
                            gfx.DrawLine(pen, x + size, midY,
                                x + size - 12, midY - 7);
                            gfx.DrawLine(pen, x + size, midY,
                                x + size - 12, midY + 7);
                        }
                        else if (s == "check")
                        {
                            gfx.DrawLine(pen, x, y + size * 0.4,
                                x + size * 0.35, y + size * 0.7);
                            gfx.DrawLine(pen, x + size * 0.35, y + size * 0.7,
                                x + size, y);
                        }
                        else if (s == "cross")
                        {
                            gfx.DrawLine(pen, x, y, x + size, y + size * 0.7);
                            gfx.DrawLine(pen, x + size, y, x, y + size * 0.7);
                        }
                        else
                            gfx.DrawRectangle(pen, x, y, size, size * 0.7);
                    }
                    if (progress != null)
                        progress("Drew " + s + " on page " + pageNumber);
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        /// <summary>Adds a sticky-note (text) annotation to one page.</summary>
        internal static PageResult AddStickyNote(string inputPath,
            string outputPath, int pageNumber, string title, string contents,
            string position,
            CancellationToken token, Action<string> progress)
        {
            if (string.IsNullOrWhiteSpace(contents))
                return new PageResult { OutputPath = outputPath,
                    Error = "Enter the note text." };
            return ModifyPdf(inputPath, outputPath, "Adding note",
                delegate(PdfDocument doc)
                {
                    if (pageNumber < 1 || pageNumber > doc.PageCount)
                        return "Page " + pageNumber + " is outside 1-" +
                               doc.PageCount + ".";
                    PdfPage page = doc.Pages[pageNumber - 1];
                    double x, y;
                    AnchorPoint(position, page.Width.Point,
                        page.Height.Point, 24, 24, out x, out y);
                    PdfSharp.Pdf.Annotations.PdfTextAnnotation note =
                        new PdfSharp.Pdf.Annotations.PdfTextAnnotation();
                    note.Title = string.IsNullOrWhiteSpace(title)
                        ? "Note" : title;
                    note.Contents = contents;
                    note.Icon = PdfSharp.Pdf.Annotations
                        .PdfTextAnnotationIcon.Comment;
                    // Annotation rectangles use PDF coordinates
                    // (origin bottom-left).
                    note.Rectangle = new PdfRectangle(
                        new PdfSharp.Drawing.XPoint(x,
                            page.Height.Point - y - 24),
                        new PdfSharp.Drawing.XSize(24, 24));
                    page.Annotations.Add(note);
                    if (progress != null)
                        progress("Added note on page " + pageNumber);
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

        /// <summary>
        /// Stamps a PNG/JPG signature image onto one page at a preset
        /// position, scaled to the given width in points.
        /// </summary>
        internal static PageResult StampImage(string inputPath,
            string outputPath, int pageNumber, string imagePath,
            string position, double widthPoints,
            CancellationToken token, Action<string> progress)
        {
            if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath))
                return new PageResult { OutputPath = outputPath,
                    Error = "Signature image not found: " + imagePath };
            if (widthPoints < 30) widthPoints = 30;
            if (widthPoints > 500) widthPoints = 500;
            return ModifyPdf(inputPath, outputPath, "Stamping image",
                delegate(PdfDocument doc)
                {
                    if (pageNumber < 1 || pageNumber > doc.PageCount)
                        return "Page " + pageNumber + " is outside 1-" +
                               doc.PageCount + ".";
                    PdfPage page = doc.Pages[pageNumber - 1];
                    using (PdfSharp.Drawing.XImage image =
                        PdfSharp.Drawing.XImage.FromFile(imagePath))
                    {
                        double height = widthPoints * image.PixelHeight /
                            Math.Max(1, image.PixelWidth);
                        double x, y;
                        AnchorPoint(position, page.Width.Point,
                            page.Height.Point, widthPoints, height,
                            out x, out y);
                        using (PdfSharp.Drawing.XGraphics gfx =
                            PdfSharp.Drawing.XGraphics.FromPdfPage(page,
                                PdfSharp.Drawing.XGraphicsPdfPageOptions.Append))
                        {
                            gfx.DrawImage(image, x, y, widthPoints, height);
                        }
                    }
                    if (progress != null)
                        progress("Stamped image on page " + pageNumber);
                    return null;
                },
                delegate(PdfDocument doc) { return doc.PageCount; },
                token, progress);
        }

    }
}
