using System;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Utilities sub-tab: read-only hex viewer. Shows offset / hex /
    /// ASCII for one 4 KiB page at a time, so even a multi-GB file
    /// opens instantly and is never loaded into memory. Jump to an
    /// offset (decimal or 0x hex), page forward/back, and search for
    /// an ASCII string or a hex byte pattern with a streaming scan.
    /// There is deliberately no edit or save path: inspecting an
    /// unknown file cannot change it, and the file is opened with
    /// sharing that never locks it against other programs.
    /// Logic lives in TinyToolsHelper; this file is UI only.
    /// </summary>
    public sealed class HexViewerPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        TextBox _pathBox;
        TextBox _offsetBox;
        TextBox _searchBox;
        CheckBox _hexSearchCheck;
        TextBox _view;
        Label _infoLabel;
        Label _status;
        FluentButton _searchBtn;
        FluentButton _cancelBtn;
        string _path = string.Empty;
        long _fileLength;
        long _pageOffset;
        CancellationTokenSource _searchCts;
        bool _searching;

        static string L3(string en, string vi, string zh)
        {
            return AboutContent.Pick(en, vi, zh);
        }

        public HexViewerPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            AllowDrop = true;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            DragDrop += (s, e) =>
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null && files.Length > 0) OpenFile(files[0]);
            };
            BuildUi();
            ApplyTheme(ThemeManager.Current);
        }

        void Hover(Control control, string en, string vi, string zh)
        {
            _toolTip.SetToolTip(control, L3(en, vi, zh));
        }

        TextBox Input(int width)
        {
            return new TextBox
            {
                Width = Draw.SI(width),
                Height = Draw.SI(30),
                Font = Typography.GetMono(9.5f),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(46, 42, 42, 30, 0, 30);

            Label explain = PanelUi.Label(I18n.T(
                "Inspect any file byte by byte without changing it: offset, hex bytes and " +
                "printable ASCII, one 4 KiB page at a time, so huge files open instantly. " +
                "The first bytes often identify the real file type (for example 4D 5A = " +
                "Windows program, 25 50 44 46 = PDF) whatever the extension claims. " +
                "Read-only by design - there is no edit or save here."),
                Typography.DescPt, Typography.Weight.Regular, true);
            root.Controls.Add(explain, 0, 0);
            root.Resize += (s, e) =>
            {
                int w = Math.Max(Draw.SI(200), root.ClientSize.Width);
                foreach (Label label in new[] { explain, _infoLabel, _status })
                    if (label != null && label.MaximumSize.Width != w)
                        label.MaximumSize = new Size(w, 0);
            };

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton pick = PanelUi.Button(I18n.T("Pick File..."), 150,
                ButtonKind.Primary, PickFile);
            Hover(pick,
                "Choose a file to inspect. You can also drag and drop it onto this tab. " +
                "The file is opened read-only and is never locked or changed.",
                "Chọn tệp để xem. Cũng có thể kéo thả vào tab này. Tệp mở chỉ đọc, không bị khóa hay thay đổi.",
                "选择要查看的文件。也可以拖放到此标签页。文件以只读方式打开，永不锁定或更改。");
            _pathBox = Input(520);
            _pathBox.ReadOnly = true;
            FluentButton prev = PanelUi.Button(I18n.T("Previous Page"), 150,
                ButtonKind.Standard, () => ShowPage(_pageOffset - TinyToolsHelper.HexPageSize));
            FluentButton next = PanelUi.Button(I18n.T("Next Page"), 130,
                ButtonKind.Standard, () => ShowPage(_pageOffset + TinyToolsHelper.HexPageSize));
            bar.Controls.AddRange(new Control[] { pick, _pathBox, prev, next });
            root.Controls.Add(bar, 0, 1);

            FlowLayoutPanel jumpBar = PanelUi.Toolbar();
            Label offsetLabel = PanelUi.Label(I18n.T("Offset"), 9.5f,
                Typography.Weight.Regular, true);
            _offsetBox = Input(160);
            _offsetBox.Text = "0";
            _offsetBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { Jump(); e.SuppressKeyPress = true; }
            };
            FluentButton jump = PanelUi.Button(I18n.T("Jump"), 100,
                ButtonKind.Standard, Jump);
            Hover(jump,
                "Go to a byte offset: decimal (4096) or hex (0x1000).",
                "Nhảy tới vị trí byte: thập phân (4096) hoặc thập lục phân (0x1000).",
                "跳转到字节偏移：十进制（4096）或十六进制（0x1000）。");
            Label searchLabel = PanelUi.Label(I18n.T("Search"), 9.5f,
                Typography.Weight.Regular, true);
            _searchBox = Input(260);
            _searchBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { Search(); e.SuppressKeyPress = true; }
            };
            _hexSearchCheck = PanelUi.Check(I18n.T("Hex bytes"), false);
            Hover(_hexSearchCheck,
                "Tick to search for a byte pattern such as 4D 5A 90 instead of text.",
                "Tick để tìm mẫu byte như 4D 5A 90 thay vì văn bản.",
                "勾选以搜索字节模式（如 4D 5A 90）而非文本。");
            _searchBtn = PanelUi.Button(I18n.T("Find Next"), 130,
                ButtonKind.Primary, Search);
            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 110,
                ButtonKind.Standard, () =>
                {
                    if (_searchCts != null) _searchCts.Cancel();
                });
            _cancelBtn.Enabled = false;
            jumpBar.Controls.AddRange(new Control[]
            {
                offsetLabel, _offsetBox, jump, searchLabel, _searchBox,
                _hexSearchCheck, _searchBtn, _cancelBtn
            });
            root.Controls.Add(jumpBar, 0, 2);

            _infoLabel = PanelUi.Label(I18n.T("No file chosen yet."),
                Typography.DescPt, Typography.Weight.Regular, true);
            root.Controls.Add(_infoLabel, 0, 3);

            _view = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = Typography.GetMono(9.5f),
                BorderStyle = BorderStyle.FixedSingle,
                Text = I18n.T("Pick a file to see its bytes here.")
            };
            root.Controls.Add(_view, 0, 4);

            _status = PanelUi.Label(string.Empty, 9f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
        }

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _status.Text = text; });
        }

        void PickFile()
        {
            using (var dialog = new OpenFileDialog
            {
                Filter = "All files (*.*)|*.*",
                Title = I18n.T("Pick File...")
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    OpenFile(dialog.FileName);
            }
        }

        void OpenFile(string path)
        {
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists)
                {
                    SetStatus(L3("File not found: ", "Không tìm thấy tệp: ",
                        "找不到文件：") + path);
                    return;
                }
                _path = path;
                _fileLength = file.Length;
                _pathBox.Text = path;
                ShowPage(0);
                SetStatus(L3("Opened read-only. Nothing in this tab can change the file.",
                    "Đã mở chỉ đọc. Không gì trong tab này thay đổi được tệp.",
                    "已以只读方式打开。此标签页中的任何操作都无法更改文件。"));
            }
            catch (Exception ex)
            {
                SetStatus(ex.GetType().Name + ": " + ex.Message);
            }
        }

        void ShowPage(long offset)
        {
            if (_path.Length == 0)
            {
                SetStatus(L3("Pick a file first.", "Hãy chọn tệp trước.",
                    "请先选择文件。"));
                return;
            }
            try
            {
                // Refresh the length: the file may have grown or shrunk
                // since it was opened (logs, downloads in progress).
                _fileLength = new FileInfo(_path).Length;
                long maxPage = _fileLength == 0 ? 0
                    : ((_fileLength - 1) / TinyToolsHelper.HexPageSize) *
                      TinyToolsHelper.HexPageSize;
                _pageOffset = Math.Max(0, Math.Min(offset, maxPage));
                byte[] page = TinyToolsHelper.ReadHexPage(
                    _path, _pageOffset, TinyToolsHelper.HexPageSize);
                _view.Text = page.Length == 0
                    ? L3("(empty file)", "(tệp rỗng)", "（空文件）")
                    : TinyToolsHelper.FormatHexPage(page, _pageOffset);
                _view.SelectionStart = 0;
                _view.ScrollToCaret();
                _offsetBox.Text = "0x" + _pageOffset.ToString("X");
                long pageEnd = _pageOffset + page.Length;
                _infoLabel.Text =
                    Path.GetFileName(_path) + "  ·  " +
                    PanelUi.FormatBytes(_fileLength) + "  ·  " +
                    L3("showing bytes ", "đang hiện byte ", "显示字节 ") +
                    _pageOffset.ToString("N0") + "-" +
                    Math.Max(_pageOffset, pageEnd - 1).ToString("N0") +
                    "  (0x" + _pageOffset.ToString("X") + "-0x" +
                    Math.Max(_pageOffset, pageEnd - 1).ToString("X") + ")";
            }
            catch (Exception ex)
            {
                SetStatus(ex.GetType().Name + ": " + ex.Message);
            }
        }

        void Jump()
        {
            long offset;
            if (!TinyToolsHelper.TryParseOffset(_offsetBox.Text, _fileLength,
                    out offset))
            {
                SetStatus(L3(
                    "Offset not understood. Use decimal (4096) or hex (0x1000).",
                    "Không hiểu offset. Dùng thập phân (4096) hoặc thập lục phân (0x1000).",
                    "无法识别偏移。请用十进制（4096）或十六进制（0x1000）。"));
                return;
            }
            // Land on the page containing the offset, not past it.
            ShowPage((offset / TinyToolsHelper.HexPageSize) *
                TinyToolsHelper.HexPageSize);
            SetStatus(L3("Jumped to offset ", "Đã nhảy tới offset ", "已跳转到偏移 ") +
                offset.ToString("N0") + " (0x" + offset.ToString("X") + ").");
        }

        void Search()
        {
            if (_searching) return;
            if (_path.Length == 0)
            {
                SetStatus(L3("Pick a file first.", "Hãy chọn tệp trước.",
                    "请先选择文件。"));
                return;
            }
            byte[] needle;
            if (_hexSearchCheck.Checked)
            {
                needle = TinyToolsHelper.ParseHexPattern(_searchBox.Text);
                if (needle == null)
                {
                    SetStatus(L3(
                        "Hex pattern not understood. Use pairs like 4D 5A 90.",
                        "Không hiểu mẫu hex. Dùng cặp như 4D 5A 90.",
                        "无法识别十六进制模式。请用 4D 5A 90 这样的字节对。"));
                    return;
                }
            }
            else
            {
                if (string.IsNullOrEmpty(_searchBox.Text))
                {
                    SetStatus(L3("Type something to search for first.",
                        "Hãy nhập nội dung cần tìm trước.",
                        "请先输入要搜索的内容。"));
                    return;
                }
                needle = Encoding.UTF8.GetBytes(_searchBox.Text);
            }

            // Continue after the current page start so repeated Find
            // Next walks forward; wrap to the beginning once.
            long start = _pageOffset + 1;
            _searchCts = new CancellationTokenSource();
            CancellationToken token = _searchCts.Token;
            _searching = true;
            _searchBtn.Enabled = false;
            _cancelBtn.Enabled = true;
            SetStatus(L3("Searching...", "Đang tìm...", "正在搜索..."));
            string path = _path;
            Task.Run(() =>
            {
                try
                {
                    long found = TinyToolsHelper.SearchFile(
                        path, needle, start, token);
                    bool wrapped = false;
                    if (found < 0 && start > 0)
                    {
                        found = TinyToolsHelper.SearchFile(
                            path, needle, 0, token);
                        wrapped = found >= 0;
                    }
                    PanelUi.Ui(this, () =>
                    {
                        EndSearch();
                        if (found < 0)
                        {
                            SetStatus(L3("Not found in this file.",
                                "Không tìm thấy trong tệp này.",
                                "在此文件中未找到。"));
                            return;
                        }
                        ShowPage((found / TinyToolsHelper.HexPageSize) *
                            TinyToolsHelper.HexPageSize);
                        SetStatus(
                            (wrapped
                                ? L3("Wrapped to the start. Found at offset ",
                                     "Quay lại đầu tệp. Tìm thấy tại offset ",
                                     "已绕回文件开头。在偏移处找到 ")
                                : L3("Found at offset ", "Tìm thấy tại offset ",
                                     "在偏移处找到 ")) +
                            found.ToString("N0") + " (0x" +
                            found.ToString("X") + ").");
                    });
                }
                catch (OperationCanceledException)
                {
                    PanelUi.Ui(this, () =>
                    {
                        EndSearch();
                        SetStatus(I18n.T("Cancelled."));
                    });
                }
                catch (Exception ex)
                {
                    PanelUi.Ui(this, () =>
                    {
                        EndSearch();
                        SetStatus(ex.GetType().Name + ": " + ex.Message);
                    });
                }
            });
        }

        void EndSearch()
        {
            _searching = false;
            _searchCts = null;
            _searchBtn.Enabled = true;
            _cancelBtn.Enabled = false;
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
