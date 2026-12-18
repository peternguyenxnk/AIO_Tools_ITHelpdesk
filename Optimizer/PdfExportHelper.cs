using System;
using System.Diagnostics;
using System.IO;

namespace Optimizer {
    /// <summary>
    /// PDF export for the comprehensive HTML report (WAITING_LIST 1.10, R2).
    ///
    /// Decision (recorded in WAITING_LIST/ROADMAP): GUIDANCE, no new
    /// dependency. The report HTML already ships a print stylesheet, and
    /// every supported Windows 10/11 machine has "Microsoft Print to PDF"
    /// plus a browser print dialog (Ctrl+P). Adding a PDF rendering
    /// library would mean a new licensed dependency, a bigger exe and
    /// rendering differences versus the browser - not justified while
    /// print-to-PDF produces a faithful, paginated PDF offline.
    ///
    /// This helper therefore: (1) opens the generated report in the
    /// default browser, (2) returns exact print-to-PDF instructions for
    /// the UI to show. It does NOT automate keystrokes, drive the print
    /// dialog, or claim a PDF was created - the user picks the printer
    /// and file name, which also keeps the save location under their
    /// control. No unverified API or dependency is introduced.
    /// </summary>
    internal static class PdfExportHelper {
        internal static string InstructionsEn()
        {
            return "The HTML report is open in your browser.\r\n\r\n" +
                "To save it as PDF:\r\n" +
                "1. Press Ctrl+P (Print).\r\n" +
                "2. Destination / Printer: choose \"Microsoft Print to PDF\" " +
                "(or \"Save as PDF\" in Chrome/Edge).\r\n" +
                "3. Layout: Portrait. Paper: A4 or Letter. " +
                "Margins: Default. Background graphics: ON " +
                "(keeps the report colors/badges).\r\n" +
                "4. Click Print / Save and choose the file name and folder.\r\n\r\n" +
                "The report uses its print stylesheet, so navigation chrome is " +
                "hidden and tables paginate cleanly. The PDF is created by " +
                "Windows/your browser - this app does not add a PDF library, " +
                "so nothing extra is installed and it works fully offline.";
        }

        internal static string InstructionsVn()
        {
            return "Báo cáo HTML đã mở trong trình duyệt.\r\n\r\n" +
                "Để lưu thành PDF:\r\n" +
                "1. Nhấn Ctrl+P (In).\r\n" +
                "2. Máy in/Đích: chọn \"Microsoft Print to PDF\" " +
                "(hoặc \"Save as PDF\" trong Chrome/Edge).\r\n" +
                "3. Khổ dọc, A4/Letter, lề mặc định, bật Background graphics " +
                "(giữ màu báo cáo).\r\n" +
                "4. Nhấn Print/Save và chọn tên tệp, thư mục lưu.";
        }

        /// <summary>
        /// Opens an existing report HTML file in the default browser for
        /// print-to-PDF. Returns false with a reason instead of throwing.
        /// </summary>
        internal static bool OpenReportForPrint(string reportHtmlPath, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(reportHtmlPath) || !File.Exists(reportHtmlPath))
            {
                error = "Report file not found: " + (reportHtmlPath ?? "(none)") +
                    ". Generate the HTML report first.";
                return false;
            }
            try
            {
                Process.Start(new ProcessStartInfo(reportHtmlPath)
                {
                    UseShellExecute = true
                });
                AuditChainHelper.Append("PdfExportGuidance",
                    "Report opened in browser for print-to-PDF: " +
                    Path.GetFileName(reportHtmlPath));
                return true;
            }
            catch (Exception ex)
            {
                error = "Could not open the report in the browser: " + ex.Message;
                return false;
            }
        }
    }
}
