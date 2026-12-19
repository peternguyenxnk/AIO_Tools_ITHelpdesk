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
    }
}
