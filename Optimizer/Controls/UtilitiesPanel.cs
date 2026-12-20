using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Utilities tab host (v1.0.3 Preview): one sub-tab per feature so each
    /// tool is classified and troubleshootable on its own -
    /// PDF Tools / Screenshot &amp; Capture / File Compression.
    /// Module accent: Utilities = amber (docs/DESIGN_SYSTEM.md).
    /// Logic lives in PdfToolsHelper / ScreenshotHelper /
    /// ImageCompressionHelper; this file only hosts the sub-panels.
    /// </summary>
    public sealed class UtilitiesPanel : UserControl, IThemeable {
        // App-language only (owner rule, 2026-12-19): EN or VN, never both.
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        readonly PdfToolsPanel _pdfPanel;
        readonly ScreenshotPanel _screenshotPanel;
        readonly FileCompressorPanel _compressionPanel;
        readonly FileHashPanel _hashPanel;
        readonly UsbHistoryPanel _usbPanel;
        readonly CopyQueuePanel _copyQueuePanel;
        readonly IsoToolsPanel _isoPanel;
        readonly HexViewerPanel _hexPanel;
        MoonTabs _tabs;
        TabPage _pdfPage;
        TabPage _shotPage;
        TabPage _compressPage;
        TabPage _hashPage;
        TabPage _usbPage;
        TabPage _copyQueuePage;
        TabPage _isoPage;
        TabPage _hexPage;

        public UtilitiesPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));

            _pdfPanel = new PdfToolsPanel();
            _screenshotPanel = new ScreenshotPanel();
            _compressionPanel = new FileCompressorPanel();
            _hashPanel = new FileHashPanel();
            _usbPanel = new UsbHistoryPanel();
            _copyQueuePanel = new CopyQueuePanel();
            _isoPanel = new IsoToolsPanel();
            _hexPanel = new HexViewerPanel();

            _pdfPage = new TabPage(I18n.T("PDF Tools")) { Name = "pdfToolsPage" };
            _pdfPage.Controls.Add(_pdfPanel);
            _shotPage = new TabPage(I18n.T("Screenshot / Capture")) { Name = "screenshotPage" };
            _shotPage.Controls.Add(_screenshotPanel);
            _compressPage = new TabPage(I18n.T("File Compressor")) { Name = "fileCompressorPage" };
            _compressPage.Controls.Add(_compressionPanel);
            _hashPage = new TabPage(I18n.T("Hash & Duplicates")) { Name = "hashDuplicatesPage" };
            _hashPage.Controls.Add(_hashPanel);
            _usbPage = new TabPage(I18n.T("USB Device History")) { Name = "usbHistoryPage" };
            _usbPage.Controls.Add(_usbPanel);
            _copyQueuePage = new TabPage(
                OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN
                    ? "Hàng chờ sao chép"
                    : OptionsHelper.CurrentOptions != null &&
                      OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CN
                        ? "复制队列" : "Copy Queue");
            _copyQueuePage.Name = "copyQueuePage";
            _copyQueuePage.Controls.Add(_copyQueuePanel);
            _isoPage = new TabPage(I18n.T("ISO Mount & Burn")) { Name = "isoToolsPage" };
            _isoPage.Controls.Add(_isoPanel);
            _hexPage = new TabPage(I18n.T("Hex Viewer (read-only)")) { Name = "hexViewerPage" };
            _hexPage.Controls.Add(_hexPanel);

            TableLayoutPanel root = PanelUi.Rows(74, 0);
            root.Controls.Add(PanelUi.Header(
                L("UTILITIES", "TIỆN ÍCH"),
                I18n.T("Utilities"),
                "Everyday helpdesk tools that work fully offline: basic PDF tools, file compression " +
                "(also compresses PDF), copy queue, ISO, hex viewer, USB history, screenshot and hash. Originals are never overwritten.",
                ModuleKind.Utilities), 0, 0);
            _tabs = PanelUi.Tabs(_pdfPage, _shotPage, _compressPage, _hashPage, _usbPage, _copyQueuePage, _isoPage, _hexPage);
            root.Controls.Add(_tabs, 0, 1);
            Controls.Add(root);
            ApplyTheme(ThemeManager.Current);
        }

        // Tool pages in Utilities & Files order (plan section 6):
        // PDF, File Compressor, Copy Queue, ISO, Hex, USB History,
        // then Screenshot and Hash. MainForm moves these pages into
        // the Utilities & Files host so every utility tool is a
        // visible sub-tab there instead of hiding behind a separate
        // Utilities entry; the pages/panels move unchanged.
        public TabPage[] ExtractToolPages()
        {
            return new[] { _pdfPage, _compressPage, _copyQueuePage,
                _isoPage, _hexPage, _usbPage, _shotPage, _hashPage };
        }

        public TabPage PageFor(string key)
        {
            if (key == "pdf" || key == "pdf-tools") return _pdfPage;
            if (key == "screenshot" || key == "capture") return _shotPage;
            if (key == "compression" || key == "file-compressor") return _compressPage;
            if (key == "hash" || key == "hash-duplicates") return _hashPage;
            if (key == "usb-history") return _usbPage;
            if (key == "copyqueue" || key == "copy-queue") return _copyQueuePage;
            if (key == "iso" || key == "iso-mount" || key == "mount-iso") return _isoPage;
            if (key == "hex" || key == "hex-viewer") return _hexPage;
            return null;
        }

        // Ctrl+K deep links into a utility tool page, wherever the
        // page is currently hosted (Utilities strip or the Cleanup
        // & Files host after grouping).
        public void SelectUtility(string key)
        {
            TabPage page = PageFor(key);
            TabControl parent = page == null ? null : page.Parent as TabControl;
            if (parent != null && parent.TabPages.Contains(page))
                parent.SelectedTab = page;
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
            _pdfPanel.ApplyTheme(palette);
            _screenshotPanel.ApplyTheme(palette);
            _compressionPanel.ApplyTheme(palette);
            _hashPanel.ApplyTheme(palette);
            _usbPanel.ApplyTheme(palette);
            _copyQueuePanel.ApplyTheme(palette);
            _isoPanel.ApplyTheme(palette);
            _hexPanel.ApplyTheme(palette);
        }
    }
}
