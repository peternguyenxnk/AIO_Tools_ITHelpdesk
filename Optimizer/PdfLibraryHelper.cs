using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace Optimizer {
    /// <summary>
    /// PDF library operations (P1 PDF library batch, v1.0.3 Preview):
    /// merge, extract pages, split every page, rotate, reorder, compress,
    /// password-protect and remove password.
    ///
    /// Library: PDFsharp-GDI 6.2.4 ONLY - the last MIT-licensed release.
    /// 6.5.0+ is dual AGPL-3.0/commercial with a mandatory license call;
    /// this project must NEVER update past 6.2.4 without an owner legal
    /// review (see docs/PDF_LIBRARY_DECISION.md). The exact pin lives in
    /// Optimizer/packages.config and is asserted by Optimizer.Tests.
    /// The GDI flavour is the vendor build for WinForms/.NET Framework
    /// (net462 asset, used by this net48 app); its DLLs ship beside the
    /// exe in the release ZIP/installer and are asserted by
    /// scripts/verify-package.ps1 and the packaged /selftest.
    ///
    /// Safety rules for every operation:
    /// - The original file is NEVER modified or overwritten. Output goes
    ///   to a new file; an existing output name becomes a numbered copy
    ///   (PdfToolsHelper.UniquePath), even if the caller picked it.
    /// - Passwords are never logged, stored or shown back. AppLog lines
    ///   carry the operation, page count and sizes only.
    /// - Remove-password requires the document's OWNER password (the
    ///   password set by Protect here, which sets user+owner to the same
    ///   value). A user-only password cannot unlock Modify mode in
    ///   PDFsharp - verified locally - and the error says so honestly.
    ///   This is for the owner's own documents; no password guessing or
    ///   bypass of any kind is implemented.
    /// - Compression re-saves content streams with Flate at the chosen
    ///   level. Embedded JPEG images are NOT recompressed, so scanned
    ///   PDFs may shrink little or even grow slightly; the result
    ///   reports before/after sizes instead of promising a saving.
    /// </summary>
    internal static class PdfLibraryHelper {
        internal sealed class Result {
            public string OutputPath;
            public readonly List<string> Files = new List<string>();
            public int Pages;
            public long InputBytes;
            public long OutputBytes;
            public string Error;
            public string Note;

            public string Describe(string verb)
            {
                if (Error != null) return "ERROR: " + Error;
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                sb.AppendLine(verb + " complete. Original file unchanged.");
                if (Files.Count > 1)
                {
                    sb.AppendLine("Created " + Files.Count.ToString(
                        CultureInfo.InvariantCulture) + " file(s):");
                    foreach (string f in Files) sb.AppendLine("- " + f);
                }
                else if (OutputPath != null)
                {
                    sb.AppendLine("Created: " + OutputPath);
                }
                if (Pages > 0)
                    sb.AppendLine("Pages: " + Pages.ToString(CultureInfo.InvariantCulture));
                if (InputBytes > 0 && OutputBytes > 0)
                {
                    sb.AppendLine("Size: " + PanelUi.FormatBytes(InputBytes) +
                        " -> " + PanelUi.FormatBytes(OutputBytes) +
                        SavedText(InputBytes, OutputBytes));
                }
                if (!string.IsNullOrEmpty(Note)) sb.AppendLine(Note);
                sb.Append("Open the new file once to verify it before sending or deleting anything.");
                return sb.ToString();
            }

            static string SavedText(long before, long after)
            {
                if (before <= 0) return string.Empty;
                double pct = (before - after) * 100.0 / before;
                if (pct > 0.05)
                    return " (" + pct.ToString("0.0", CultureInfo.InvariantCulture) + "% smaller)";
                if (pct < -0.05)
                    return " (" + (-pct).ToString("0.0", CultureInfo.InvariantCulture) +
                        "% larger - this PDF was already tightly compressed)";
                return " (about the same size)";
            }
        }

        // ---------------- merge / extract / split / reorder ----------------

        internal static Result Merge(IList<string> inputPaths, string outputPath,
            CancellationToken token, Action<string> progress)
        {
            Result result = new Result();
            try
            {
                if (inputPaths == null || inputPaths.Count < 2)
                {
                    result.Error = "Select at least two PDF files to merge.";
                    return result;
                }
                string output = PdfToolsHelper.UniquePath(outputPath);
                int pages = 0;
                long inputBytes = 0;
                using (PdfDocument outputDoc = new PdfDocument())
                {
                    foreach (string path in inputPaths)
                    {
                        token.ThrowIfCancellationRequested();
                        if (progress != null)
                            progress("Adding " + Path.GetFileName(path) + " ...");
                        inputBytes += SafeLength(path);
                        using (PdfDocument input = OpenImport(path))
                        {
                            foreach (PdfPage page in input.Pages)
                            {
                                token.ThrowIfCancellationRequested();
                                outputDoc.AddPage(page);
                                pages++;
                            }
                        }
                    }
                    outputDoc.Save(output);
                }
                return Finish(result, "merge", output, pages, inputBytes);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "merge", ex); }
        }

        internal static Result ExtractPages(string inputPath, string selectionText,
            string outputPath, CancellationToken token)
        {
            Result result = new Result();
            try
            {
                string output = PdfToolsHelper.UniquePath(outputPath);
                int pages;
                using (PdfDocument input = OpenImport(inputPath))
                {
                    List<int> selected;
                    string error;
                    if (!PdfPageSelection.TryParse(selectionText, input.PageCount,
                            false, out selected, out error))
                    {
                        result.Error = error;
                        return result;
                    }
                    using (PdfDocument outputDoc = new PdfDocument())
                    {
                        foreach (int index in selected)
                        {
                            token.ThrowIfCancellationRequested();
                            outputDoc.AddPage(input.Pages[index]);
                        }
                        outputDoc.Save(output);
                    }
                    pages = selected.Count;
                }
                return Finish(result, "extract", output, pages, SafeLength(inputPath));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "extract", ex); }
        }

        internal static Result SplitEveryPage(string inputPath, string outputFolder,
            CancellationToken token, Action<string> progress)
        {
            Result result = new Result();
            try
            {
                Directory.CreateDirectory(outputFolder);
                string baseName = Path.GetFileNameWithoutExtension(inputPath);
                int pages;
                using (PdfDocument input = OpenImport(inputPath))
                {
                    pages = input.PageCount;
                    for (int i = 0; i < input.PageCount; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        string output = PdfToolsHelper.UniquePath(Path.Combine(
                            outputFolder,
                            baseName + "_page" +
                            (i + 1).ToString(CultureInfo.InvariantCulture) + ".pdf"));
                        using (PdfDocument single = new PdfDocument())
                        {
                            single.AddPage(input.Pages[i]);
                            single.Save(output);
                        }
                        result.Files.Add(output);
                        if (progress != null)
                            progress("Page " + (i + 1).ToString(
                                CultureInfo.InvariantCulture) + " of " +
                                pages.ToString(CultureInfo.InvariantCulture) +
                                ": " + Path.GetFileName(output));
                    }
                }
                result.Pages = pages;
                result.InputBytes = SafeLength(inputPath);
                long total = 0;
                foreach (string f in result.Files) total += SafeLength(f);
                result.OutputBytes = total;
                if (result.Files.Count > 0) result.OutputPath = result.Files[0];
                AppLog.Info("pdf", "split pages=" + pages + " files=" +
                    result.Files.Count + " inputBytes=" + result.InputBytes +
                    " outputBytes=" + total);
                return result;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "split", ex); }
        }

        internal static Result Reorder(string inputPath, string orderText,
            string outputPath, CancellationToken token)
        {
            Result result = new Result();
            try
            {
                string output = PdfToolsHelper.UniquePath(outputPath);
                int pages;
                using (PdfDocument input = OpenImport(inputPath))
                {
                    List<int> order;
                    string error;
                    if (!PdfPageSelection.TryParseOrder(orderText, input.PageCount,
                            out order, out error))
                    {
                        result.Error = error;
                        return result;
                    }
                    using (PdfDocument outputDoc = new PdfDocument())
                    {
                        foreach (int index in order)
                        {
                            token.ThrowIfCancellationRequested();
                            outputDoc.AddPage(input.Pages[index]);
                        }
                        outputDoc.Save(output);
                    }
                    pages = order.Count;
                }
                return Finish(result, "reorder", output, pages, SafeLength(inputPath));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "reorder", ex); }
        }

        // ---------------- rotate / compress ----------------

        internal static Result Rotate(string inputPath, int deltaDegrees,
            string selectionText, string outputPath, CancellationToken token)
        {
            Result result = new Result();
            try
            {
                string ignored;
                PdfPageSelection.NormalizeRotate(0, deltaDegrees, out ignored);
                if (ignored != null) { result.Error = ignored; return result; }
                string output = PdfToolsHelper.UniquePath(outputPath);
                int pages;
                int rotated;
                using (PdfDocument input = OpenImport(inputPath))
                {
                    List<int> selected;
                    string error;
                    if (!PdfPageSelection.TryParse(selectionText, input.PageCount,
                            true, out selected, out error))
                    {
                        result.Error = error;
                        return result;
                    }
                    HashSet<int> rotateSet = new HashSet<int>(selected);
                    using (PdfDocument outputDoc = new PdfDocument())
                    {
                        for (int i = 0; i < input.PageCount; i++)
                        {
                            token.ThrowIfCancellationRequested();
                            PdfPage page = outputDoc.AddPage(input.Pages[i]);
                            if (rotateSet.Contains(i))
                            {
                                string rotateError;
                                page.Rotate = PdfPageSelection.NormalizeRotate(
                                    page.Rotate, deltaDegrees, out rotateError);
                            }
                        }
                        outputDoc.Save(output);
                    }
                    pages = input.PageCount;
                    rotated = selected.Count;
                }
                result.Note = "Rotated " + rotated.ToString(CultureInfo.InvariantCulture) +
                    " page(s) by " + deltaDegrees.ToString(CultureInfo.InvariantCulture) +
                    " degrees clockwise.";
                return Finish(result, "rotate", output, pages, SafeLength(inputPath));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "rotate", ex); }
        }

        internal static Result Compress(string inputPath, PdfCompressLevel level,
            string outputPath, CancellationToken token)
        {
            Result result = new Result();
            try
            {
                string output = PdfToolsHelper.UniquePath(outputPath);
                int pages;
                using (PdfDocument input = OpenImport(inputPath))
                using (PdfDocument outputDoc = new PdfDocument())
                {
                    outputDoc.Options.CompressContentStreams = true;
                    outputDoc.Options.NoCompression = false;
                    outputDoc.Options.FlateEncodeMode = ToFlateMode(level);
                    foreach (PdfPage page in input.Pages)
                    {
                        token.ThrowIfCancellationRequested();
                        outputDoc.AddPage(page);
                    }
                    outputDoc.Save(output);
                    pages = input.PageCount;
                }
                result.Note = "Level: " + PdfPageSelection.DescribeCompressLevel(level) +
                    ". Text/content streams were re-compressed; embedded photos " +
                    "(JPEG) are kept as-is, so scanned PDFs may shrink little.";
                return Finish(result, "compress", output, pages, SafeLength(inputPath));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "compress", ex); }
        }

        static PdfFlateEncodeMode ToFlateMode(PdfCompressLevel level)
        {
            switch (level)
            {
                case PdfCompressLevel.Fast: return PdfFlateEncodeMode.BestSpeed;
                case PdfCompressLevel.Maximum: return PdfFlateEncodeMode.BestCompression;
                default: return PdfFlateEncodeMode.Default;
            }
        }

        // ---------------- password protect / remove ----------------

        /// <summary>Sets user+owner password to the same value and encrypts
        /// with AES-256 (PDF V5). The password is never logged.</summary>
        internal static Result Protect(string inputPath, string password,
            string outputPath, CancellationToken token)
        {
            Result result = new Result();
            try
            {
                if (string.IsNullOrEmpty(password))
                {
                    result.Error = "Type a password first. Keep it somewhere safe: " +
                        "without it, nobody can open the protected copy.";
                    return result;
                }
                token.ThrowIfCancellationRequested();
                string output = PdfToolsHelper.UniquePath(outputPath);
                int pages;
                using (PdfDocument doc = OpenModify(inputPath, null))
                {
                    if (doc.SecuritySettings.IsEncrypted)
                    {
                        result.Error = "This PDF is already password-protected. " +
                            "Remove its password first (you need its owner password), " +
                            "then protect it with the new password.";
                        return result;
                    }
                    doc.SecuritySettings.UserPassword = password;
                    doc.SecuritySettings.OwnerPassword = password;
                    doc.SecurityHandler.SetEncryptionToV5(true);
                    pages = doc.PageCount;
                    doc.Save(output);
                }
                result.Note = "Encryption: AES-256. The same password opens the file " +
                    "and removes protection later. Store it safely - it cannot be recovered here.";
                return Finish(result, "protect", output, pages, SafeLength(inputPath));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "protect", ex); }
        }

        /// <summary>Removes password protection from the owner's own
        /// document. Requires the OWNER password exactly as entered;
        /// a wrong or user-only password fails honestly. No guessing,
        /// no bypass.</summary>
        internal static Result RemovePassword(string inputPath, string ownerPassword,
            string outputPath, CancellationToken token)
        {
            Result result = new Result();
            try
            {
                if (string.IsNullOrEmpty(ownerPassword))
                {
                    result.Error = "Type the document's owner password first " +
                        "(the password used when it was protected).";
                    return result;
                }
                token.ThrowIfCancellationRequested();
                string output = PdfToolsHelper.UniquePath(outputPath);
                int pages;
                using (PdfDocument doc = OpenModify(inputPath, ownerPassword))
                {
                    if (!doc.SecuritySettings.IsEncrypted)
                    {
                        result.Error = "This PDF is not password-protected, " +
                            "so there is nothing to remove.";
                        return result;
                    }
                    doc.SecurityHandler.SetEncryptionToNoneAndResetPasswords();
                    pages = doc.PageCount;
                    doc.Save(output);
                }
                result.Note = "The new copy opens without a password. " +
                    "The protected original is unchanged.";
                return Finish(result, "remove-password", output, pages, SafeLength(inputPath));
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { return Fail(result, "remove-password", ex); }
        }

        // ---------------- selftest probe ----------------

        /// <summary>
        /// Packaged /selftest gate: proves the PDFsharp DLL closure beside
        /// the exe actually loads and works on this machine (create a
        /// 1-page PDF in temp, save, reopen, count pages, delete).
        /// NoInlining so a missing DLL fails here with a catchable
        /// exception instead of breaking SelfTestHelper itself.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool ProbeLibrary(out string detail)
        {
            string tempPath = Path.Combine(Path.GetTempPath(),
                "aio-pdf-selftest-" + Guid.NewGuid().ToString("N") + ".pdf");
            try
            {
                using (PdfDocument doc = new PdfDocument())
                {
                    doc.AddPage();
                    doc.Save(tempPath);
                }
                using (PdfDocument reopened = PdfReader.Open(
                        tempPath, PdfDocumentOpenMode.Import))
                {
                    if (reopened.PageCount != 1)
                    {
                        detail = "probe PDF reopened with " + reopened.PageCount +
                            " page(s), expected 1";
                        return false;
                    }
                }
                detail = "PdfSharp-gdi 6.2.4 (MIT) loaded; probe PDF created and reopened (1 page)";
                return true;
            }
            catch (Exception ex)
            {
                detail = ex.GetType().Name + ": " + ex.Message +
                    " (PDF DLLs must sit beside the exe - see docs/PDF_LIBRARY_DECISION.md)";
                return false;
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }

        // ---------------- shared ----------------

        static PdfDocument OpenImport(string path)
        {
            try
            {
                return PdfReader.Open(path, PdfDocumentOpenMode.Import);
            }
            catch (PdfReaderException ex)
            {
                throw new InvalidOperationException(
                    "'" + Path.GetFileName(path) + "' could not be opened. " +
                    "It may be password-protected (remove the password first, " +
                    "with its owner password) or damaged. Detail: " + ex.Message, ex);
            }
        }

        static PdfDocument OpenModify(string path, string password)
        {
            try
            {
                return password == null
                    ? PdfReader.Open(path, PdfDocumentOpenMode.Modify)
                    : PdfReader.Open(path, password, PdfDocumentOpenMode.Modify);
            }
            catch (PdfReaderException ex)
            {
                throw new InvalidOperationException(
                    "'" + Path.GetFileName(path) + "' could not be opened for editing. " +
                    "For a protected PDF this needs the OWNER password exactly as " +
                    "typed when it was protected (a view-only/user password is not " +
                    "enough); otherwise the file may be damaged. Detail: " + ex.Message, ex);
            }
        }

        static Result Finish(Result result, string operation, string output,
            int pages, long inputBytes)
        {
            result.OutputPath = output;
            result.Files.Add(output);
            result.Pages = pages;
            result.InputBytes = inputBytes;
            result.OutputBytes = SafeLength(output);
            AppLog.Info("pdf", operation + " pages=" + pages +
                " inputBytes=" + inputBytes +
                " outputBytes=" + result.OutputBytes +
                " output=" + Path.GetFileName(output));
            return result;
        }

        static Result Fail(Result result, string operation, Exception ex)
        {
            result.Error = ex.Message;
            AppLog.Error("pdf", operation + " failed: " +
                ex.GetType().Name + ": " + ex.Message);
            return result;
        }

        static long SafeLength(string path)
        {
            try { return new FileInfo(path).Length; }
            catch { return 0; }
        }
    }
}
