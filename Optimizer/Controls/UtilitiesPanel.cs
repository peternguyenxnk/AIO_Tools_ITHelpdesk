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

            _pdfPage = new TabPage(I18n.T("PDF Tools"));
            _pdfPage.Controls.Add(_pdfPanel);
            _shotPage = new TabPage(I18n.T("Screenshot / Capture"));
            _shotPage.Controls.Add(_screenshotPanel);
            _compressPage = new TabPage(L("Compression (Files, Images & PDF)", "Nén Tệp, Ảnh & PDF"));
            _compressPage.Controls.Add(_compressionPanel);
            _hashPage = new TabPage(I18n.T("Hash & Duplicates"));
            _hashPage.Controls.Add(_hashPanel);
            _usbPage = new TabPage(I18n.T("USB Device History"));
            _usbPage.Controls.Add(_usbPanel);
            _copyQueuePage = new TabPage(
                OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN
                    ? "Hàng chờ sao chép"
                    : OptionsHelper.CurrentOptions != null &&
                      OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CN
                        ? "复制队列" : "Copy Queue");
            _copyQueuePage.Controls.Add(_copyQueuePanel);
            _isoPage = new TabPage(I18n.T("ISO Mount & Burn"));
            _isoPage.Controls.Add(_isoPanel);
            _hexPage = new TabPage(I18n.T("Hex Viewer (read-only)"));
            _hexPage.Controls.Add(_hexPanel);

            TableLayoutPanel root = PanelUi.Rows(74, 0);
            root.Controls.Add(PanelUi.Header(
                L("UTILITIES", "TIỆN ÍCH"),
                I18n.T("Utilities"),
                "Everyday helpdesk tools that work fully offline: PDF tools, screenshot capture " +
                "with annotation, file compression and file hash. Originals are never overwritten.",
                ModuleKind.Utilities), 0, 0);
            _tabs = PanelUi.Tabs(_pdfPage, _shotPage, _compressPage, _hashPage, _usbPage, _copyQueuePage, _isoPage, _hexPage);
            root.Controls.Add(_tabs, 0, 1);
            Controls.Add(root);
            ApplyTheme(ThemeManager.Current);
        }

        // Ctrl+K deep links into a Utilities sub-tab.
        public void SelectUtility(string key)
        {
            if (_tabs == null) return;
            if (key == "pdf" || key == "pdf-tools") _tabs.SelectedTab = _pdfPage;
            else if (key == "screenshot" || key == "capture") _tabs.SelectedTab = _shotPage;
            else if (key == "compression" || key == "file-compressor") _tabs.SelectedTab = _compressPage;
            else if (key == "hash" || key == "hash-duplicates") _tabs.SelectedTab = _hashPage;
            else if (key == "usb-history") _tabs.SelectedTab = _usbPage;
            else if (key == "copyqueue" || key == "copy-queue") _tabs.SelectedTab = _copyQueuePage;
            else if (key == "iso" || key == "iso-mount" || key == "mount-iso") _tabs.SelectedTab = _isoPage;
            else if (key == "hex" || key == "hex-viewer") _tabs.SelectedTab = _hexPage;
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
