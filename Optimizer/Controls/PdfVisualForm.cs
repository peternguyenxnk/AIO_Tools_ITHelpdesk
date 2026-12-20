using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Visual PDF editor (V1): opens a PDF inside the app, shows page
    /// thumbnails and a large page view (PdfRenderEngine/PDFium), and
    /// lets the user reorder (drag thumbnails), rotate, delete,
    /// extract and split pages by sight. Saving always writes a new
    /// file through PdfEngine.BuildVisualCopy; the original is never
    /// modified and existing files are never overwritten. Only
    /// operations that work reliably are offered here.
    /// </summary>
    public sealed class PdfVisualForm : Form {
        sealed class Entry {
            public int Page;       // 1-based page in the source file
            public int Rotation;   // extra clockwise degrees: 0/90/180/270
        }

        readonly List<Entry> _entries = new List<Entry>();
        readonly ToolTip _toolTip = new ToolTip();
        PdfRenderEngine.Document _doc;
        string _inputPath;
        string _password;
        int _current;              // index into _entries shown large
        double _zoom = 1.0;
        bool _fitWidth = true;
        bool _busy;
        bool _rebuilding;
        int _lastFitWidth;
        CancellationTokenSource _thumbCts;
        Bitmap _mainBitmap;
        Bitmap _placeholder;

        FlowLayoutPanel _toolbar;
        ListView _thumbs;
        ImageList _thumbImages;
        Panel _viewPanel;
        PictureBox _view;
        Label _status;
        Label _pageLabel;
        FluentButton _openBtn;
        FluentButton _prevBtn;
        FluentButton _nextBtn;
        FluentButton _fitWidthBtn;
        FluentButton _fitPageBtn;
        FluentButton _actualBtn;
        FluentButton _zoomOutBtn;
        FluentButton _zoomInBtn;
        FluentButton _rotateLeftBtn;
        FluentButton _rotateRightBtn;
        FluentButton _deleteBtn;
        FluentButton _extractBtn;
        FluentButton _splitBtn;
        FluentButton _resetBtn;
        FluentButton _saveBtn;

        public PdfVisualForm(string initialPath)
        {
            Text = I18n.T("Visual PDF Editor");
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Draw.SI(1180), Draw.SI(760));
            MinimumSize = new Size(Draw.SI(920), Draw.SI(560));
            Palette p = ThemeManager.Current;
            BackColor = p.WindowBg;
            ForeColor = p.TextPrimary;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi(p);
            if (!string.IsNullOrEmpty(initialPath))
                OpenDocument(initialPath);
            else
                SetStatus(I18n.T("Open a PDF to view and arrange its pages. The original file is never modified."));
        }

        FluentButton MakeButton(FlowLayoutPanel bar, string text, int width,
            string tipEn, string tipVn, Action onClick, Palette p)
        {
            FluentButton btn = new FluentButton
            {
                Text = I18n.T(text),
                Width = Draw.SI(width),
                Height = Draw.SI(34),
                Margin = new Padding(Draw.SI(3), Draw.SI(3), Draw.SI(3), Draw.SI(3)),
                Font = Typography.Get(9.5f, Typography.Weight.Regular)
            };
            btn.Click += delegate { onClick(); };
            btn.ApplyTheme(p);
            _toolTip.SetToolTip(btn, I18n.Pick(tipEn, tipVn));
            bar.Controls.Add(btn);
            return btn;
        }

        void BuildUi(Palette p)
        {
            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(Draw.SI(8))
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, Draw.SI(30)));

            _toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight
            };
            _openBtn = MakeButton(_toolbar, "Open PDF...", 120,
                "Open a PDF to view its pages. Password-protected PDFs ask for the password; it is never stored.",
                "Mở PDF để xem các trang. PDF có mật khẩu sẽ hỏi mật khẩu; mật khẩu không được lưu.",
                PickAndOpen, p);
            _prevBtn = MakeButton(_toolbar, "Previous", 100,
                "Show the previous page.", "Xem trang trước.",
                delegate { MoveCurrent(-1); }, p);
            _nextBtn = MakeButton(_toolbar, "Next", 80,
                "Show the next page.", "Xem trang tiếp theo.",
                delegate { MoveCurrent(1); }, p);
            _pageLabel = new Label
            {
                AutoSize = true,
                Text = "-",
                ForeColor = p.TextPrimary,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(Draw.SI(8), Draw.SI(10), Draw.SI(8), 0)
            };
            _toolbar.Controls.Add(_pageLabel);
            _fitWidthBtn = MakeButton(_toolbar, "Fit Width", 100,
                "Fit the page to the view width.", "Vừa chiều rộng khung xem.",
                delegate { _fitWidth = true; RenderMain(); }, p);
            _fitPageBtn = MakeButton(_toolbar, "Fit Page", 90,
                "Fit the whole page in the view.", "Vừa toàn bộ trang trong khung xem.",
                FitPage, p);
            _actualBtn = MakeButton(_toolbar, "100%", 70,
                "Show the page at 100%.", "Xem trang ở mức 100%.",
                delegate { SetZoom(1.0); }, p);
            _zoomOutBtn = MakeButton(_toolbar, "Zoom -", 85,
                "Zoom out.", "Thu nhỏ.",
                delegate { SetZoom(_zoom / 1.25); }, p);
            _zoomInBtn = MakeButton(_toolbar, "Zoom +", 85,
                "Zoom in.", "Phóng to.",
                delegate { SetZoom(_zoom * 1.25); }, p);
            _rotateLeftBtn = MakeButton(_toolbar, "Rotate Left", 115,
                "Rotate the selected pages 90 degrees counter-clockwise (applied when saving).",
                "Xoay các trang đã chọn 90 độ ngược chiều kim đồng hồ (áp dụng khi lưu).",
                delegate { RotateSelected(-90); }, p);
            _rotateRightBtn = MakeButton(_toolbar, "Rotate Right", 120,
                "Rotate the selected pages 90 degrees clockwise (applied when saving).",
                "Xoay các trang đã chọn 90 độ theo chiều kim đồng hồ (áp dụng khi lưu).",
                delegate { RotateSelected(90); }, p);
            _deleteBtn = MakeButton(_toolbar, "Delete Selected", 140,
                "Remove the selected pages from the copy being arranged. The original file is unchanged; Reset brings them back.",
                "Bỏ các trang đã chọn khỏi bản đang sắp xếp. Tệp gốc không đổi; Reset khôi phục lại.",
                DeleteSelected, p);
            _extractBtn = MakeButton(_toolbar, "Extract Selected...", 160,
                "Save only the selected pages, in the order shown, to a new PDF.",
                "Lưu chỉ các trang đã chọn, theo thứ tự đang hiển thị, thành PDF mới.",
                ExtractSelected, p);
            _splitBtn = MakeButton(_toolbar, "Split Selected...", 145,
                "Save each selected page as its own PDF file in a folder you choose.",
                "Lưu mỗi trang đã chọn thành một tệp PDF riêng trong thư mục bạn chọn.",
                SplitSelected, p);
            _resetBtn = MakeButton(_toolbar, "Reset", 80,
                "Undo all arranging: restore the original page order and rotations.",
                "Hoàn tác mọi sắp xếp: khôi phục thứ tự và góc xoay gốc.",
                ResetEntries, p);
            _saveBtn = MakeButton(_toolbar, "Save Copy...", 125,
                "Save the arranged pages as a new PDF. The original is never modified and existing files are never overwritten.",
                "Lưu các trang đã sắp xếp thành PDF mới. Tệp gốc không bị sửa và không ghi đè tệp đã có.",
                SaveCopy, p);
            root.Controls.Add(_toolbar, 0, 0);

            TableLayoutPanel split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,
                Draw.SI(250)));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            _thumbImages = new ImageList
            {
                ImageSize = new Size(Draw.SI(104), Draw.SI(140)),
                ColorDepth = ColorDepth.Depth32Bit
            };
            _placeholder = MakePlaceholder(_thumbImages.ImageSize);
            _thumbs = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.LargeIcon,
                LargeImageList = _thumbImages,
                MultiSelect = true,
                HideSelection = false,
                AllowDrop = true,
                BackColor = p.ControlFill,
                ForeColor = p.TextPrimary,
                Font = Typography.Get(9f, Typography.Weight.Regular)
            };
            _thumbs.SelectedIndexChanged += delegate
            {
                if (_rebuilding) return;
                if (_thumbs.SelectedIndices.Count > 0)
                {
                    _current = _thumbs.SelectedIndices[0];
                    RenderMain();
                    UpdatePageLabel();
                }
                UpdateButtons();
            };
            _thumbs.ItemDrag += OnThumbItemDrag;
            _thumbs.DragOver += OnThumbDragOver;
            _thumbs.DragDrop += OnThumbDragDrop;
            _toolTip.SetToolTip(_thumbs, I18n.Pick(
                "Click a page to view it. Ctrl/Shift-click selects several pages. Drag pages to reorder them.",
                "Bấm vào trang để xem. Ctrl/Shift-bấm để chọn nhiều trang. Kéo trang để sắp xếp lại thứ tự."));
            split.Controls.Add(_thumbs, 0, 0);

            _viewPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = p.WindowBg
            };
            _view = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Normal,
                Location = new Point(Draw.SI(8), Draw.SI(8))
            };
            _viewPanel.Controls.Add(_view);
            _viewPanel.Resize += delegate
            {
                // Guard against scrollbar show/hide resize loops.
                int width = _viewPanel.ClientSize.Width;
                if (_fitWidth && _doc != null &&
                    Math.Abs(width - _lastFitWidth) > Draw.SI(24))
                {
                    _lastFitWidth = width;
                    RenderMain();
                }
            };
            split.Controls.Add(_viewPanel, 1, 0);
            root.Controls.Add(split, 0, 1);

            _status = new Label
            {
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = p.TextPrimary,
                Font = Typography.Get(9.5f, Typography.Weight.Regular)
            };
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
            UpdateButtons();
        }

        static Bitmap MakePlaceholder(Size size)
        {
            Bitmap bmp = new Bitmap(size.Width, size.Height);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                using (Pen pen = new Pen(Color.Gray))
                    g.DrawRectangle(pen, 0, 0, size.Width - 1, size.Height - 1);
            }
            return bmp;
        }

        void SetStatus(string text)
        {
            _status.Text = text;
            _toolTip.SetToolTip(_status, text);
        }

        void UpdateButtons()
        {
            bool hasDoc = _doc != null && _entries.Count > 0;
            bool idle = !_busy;
            _openBtn.Enabled = idle;
            _prevBtn.Enabled = idle && hasDoc && _current > 0;
            _nextBtn.Enabled = idle && hasDoc &&
                _current < _entries.Count - 1;
            _fitWidthBtn.Enabled = idle && hasDoc;
            _fitPageBtn.Enabled = idle && hasDoc;
            _actualBtn.Enabled = idle && hasDoc;
            _zoomOutBtn.Enabled = idle && hasDoc;
            _zoomInBtn.Enabled = idle && hasDoc;
            bool hasSelection = hasDoc && _thumbs.SelectedIndices.Count > 0;
            _rotateLeftBtn.Enabled = idle && hasSelection;
            _rotateRightBtn.Enabled = idle && hasSelection;
            _deleteBtn.Enabled = idle && hasSelection &&
                _entries.Count > 1;
            _extractBtn.Enabled = idle && hasSelection;
            _splitBtn.Enabled = idle && hasSelection;
            _resetBtn.Enabled = idle && hasDoc;
            _saveBtn.Enabled = idle && hasDoc;
        }

        void UpdatePageLabel()
        {
            _pageLabel.Text = _entries.Count == 0
                ? "-"
                : (_current + 1) + " / " + _entries.Count;
            UpdateButtons();
        }

        void PickAndOpen()
        {
            if (_busy) return;
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
                Title = I18n.T("Open a PDF to view and arrange")
            })
            {
                if (ofd.ShowDialog(this) == DialogResult.OK)
                    OpenDocument(ofd.FileName);
            }
        }

        void OpenDocument(string path)
        {
            string password = null;
            while (true)
            {
                PdfRenderEngine.Document doc =
                    new PdfRenderEngine.Document(path, password);
                if (doc.Error == null)
                {
                    CloseDocument();
                    _doc = doc;
                    _inputPath = path;
                    _password = password;
                    _current = 0;
                    _fitWidth = true;
                    ResetEntries();
                    Text = I18n.T("Visual PDF Editor") + " - " +
                        Path.GetFileName(path);
                    SetStatus(string.Format(
                        I18n.T("Opened {0} page(s). Drag thumbnails to reorder, then Save Copy. The original is never modified."),
                        _entries.Count));
                    return;
                }
                string error = doc.Error;
                bool needsPassword = doc.NeedsPassword;
                doc.Dispose();
                if (!needsPassword)
                {
                    SetStatus(I18n.T("Could not open that PDF: ") + error);
                    MessageBox.Show(this,
                        I18n.T("Could not open that PDF: ") + error,
                        I18n.T("Visual PDF Editor"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                password = PromptPassword();
                if (password == null)
                {
                    SetStatus(I18n.T("Open cancelled. The PDF needs a password."));
                    return;
                }
            }
        }

        string PromptPassword()
        {
            Palette p = ThemeManager.Current;
            using (Form form = new Form
            {
                Text = I18n.T("PDF password"),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ClientSize = new Size(Draw.SI(430), Draw.SI(160)),
                BackColor = p.WindowBg,
                ForeColor = p.TextPrimary
            })
            {
                Label lbl = new Label
                {
                    Text = I18n.T("This PDF needs a password to open. It is used only to view and save a copy, and is never stored."),
                    Left = Draw.SI(14),
                    Top = Draw.SI(14),
                    Width = Draw.SI(402),
                    AutoSize = true,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(9.5f, Typography.Weight.Semibold)
                };
                TextBox tb = new TextBox
                {
                    UseSystemPasswordChar = true,
                    Left = Draw.SI(14),
                    Top = Draw.SI(64),
                    Width = Draw.SI(402),
                    BackColor = p.ControlFill,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(10f, Typography.Weight.Regular)
                };
                FluentButton ok = new FluentButton
                {
                    Text = I18n.T("OK"),
                    DialogResult = DialogResult.OK,
                    Left = Draw.SI(236),
                    Top = Draw.SI(106),
                    Width = Draw.SI(88),
                    Height = Draw.SI(32)
                };
                FluentButton cancel = new FluentButton
                {
                    Text = I18n.T("Cancel"),
                    DialogResult = DialogResult.Cancel,
                    Left = Draw.SI(332),
                    Top = Draw.SI(106),
                    Width = Draw.SI(84),
                    Height = Draw.SI(32)
                };
                ok.ApplyTheme(p);
                cancel.ApplyTheme(p);
                form.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                return form.ShowDialog(this) == DialogResult.OK
                    ? tb.Text : null;
            }
        }

        void CloseDocument()
        {
            CancelThumbnails();
            if (_doc != null) { _doc.Dispose(); _doc = null; }
            _entries.Clear();
            _thumbs.Items.Clear();
            _thumbImages.Images.Clear();
            if (_mainBitmap != null)
            {
                _view.Image = null;
                _mainBitmap.Dispose();
                _mainBitmap = null;
            }
        }

        void ResetEntries()
        {
            if (_doc == null) return;
            _entries.Clear();
            for (int i = 1; i <= _doc.PageCount; i++)
                _entries.Add(new Entry { Page = i, Rotation = 0 });
            _current = 0;
            RebuildThumbnails();
            SelectThumb(0);
            RenderMain();
            UpdatePageLabel();
        }

        string EntryLabel(int index)
        {
            Entry e = _entries[index];
            string label = (index + 1) + ". p" + e.Page;
            if (e.Rotation != 0) label += " (" + e.Rotation + "°)";
            return label;
        }

        void RebuildThumbnails()
        {
            CancelThumbnails();
            _rebuilding = true;
            _thumbs.BeginUpdate();
            try
            {
                _thumbs.Items.Clear();
                _thumbImages.Images.Clear();
                _placeholder = MakePlaceholder(_thumbImages.ImageSize);
                _thumbImages.Images.Add(_placeholder);
                for (int i = 0; i < _entries.Count; i++)
                {
                    _thumbs.Items.Add(new ListViewItem(EntryLabel(i), 0));
                }
            }
            finally { _thumbs.EndUpdate(); _rebuilding = false; }
            StartThumbnailRender();
        }

        void RefreshThumbLabels()
        {
            for (int i = 0; i < _entries.Count && i < _thumbs.Items.Count; i++)
                _thumbs.Items[i].Text = EntryLabel(i);
        }

        void CancelThumbnails()
        {
            if (_thumbCts != null)
            {
                _thumbCts.Cancel();
                _thumbCts.Dispose();
                _thumbCts = null;
            }
        }

        // Thumbnails render in the background, in order, so a 100+ page
        // PDF opens immediately and fills in progressively. Each entry
        // is rendered once per rebuild; bitmaps are letterboxed into
        // the fixed ImageList size and owned by the ImageList.
        void StartThumbnailRender()
        {
            if (_doc == null || _entries.Count == 0) return;
            CancelThumbnails();
            _thumbCts = new CancellationTokenSource();
            CancellationToken token = _thumbCts.Token;
            PdfRenderEngine.Document doc = _doc;
            List<Entry> snapshot = new List<Entry>(_entries);
            Size thumbSize = _thumbImages.ImageSize;
            Task.Run(delegate
            {
                for (int i = 0; i < snapshot.Count; i++)
                {
                    if (token.IsCancellationRequested) return;
                    Bitmap canvas = MakeThumbCanvas(doc, snapshot[i],
                        thumbSize);
                    if (canvas == null) continue;
                    int index = i;
                    try
                    {
                        BeginInvoke((Action)delegate
                        {
                            if (token.IsCancellationRequested ||
                                _doc != doc || index >= _thumbs.Items.Count)
                            {
                                canvas.Dispose();
                                return;
                            }
                            _thumbImages.Images.Add(canvas);
                            _thumbs.Items[index].ImageIndex =
                                _thumbImages.Images.Count - 1;
                        });
                    }
                    catch (InvalidOperationException)
                    {
                        canvas.Dispose();
                        return;
                    }
                }
            }, token);
        }


        static Bitmap MakeThumbCanvas(PdfRenderEngine.Document doc,
            Entry entry, Size thumbSize)
        {
            float widthPt, heightPt;
            if (!doc.TryGetPageSize(entry.Page - 1,
                    out widthPt, out heightPt))
                return null;
            bool swapped = entry.Rotation == 90 || entry.Rotation == 270;
            float wPt = swapped ? heightPt : widthPt;
            float hPt = swapped ? widthPt : heightPt;
            float dpi = Math.Min(thumbSize.Width / (wPt / 72f),
                thumbSize.Height / (hPt / 72f));
            string error;
            Bitmap page = doc.RenderPage(entry.Page - 1, dpi,
                entry.Rotation, out error);
            if (page == null) return null;
            Bitmap canvas = new Bitmap(thumbSize.Width, thumbSize.Height);
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.White);
                int x = (thumbSize.Width - page.Width) / 2;
                int y = (thumbSize.Height - page.Height) / 2;
                g.DrawImage(page, x, y, page.Width, page.Height);
            }
            page.Dispose();
            return canvas;
        }

        void RerenderThumb(int index)
        {
            if (_doc == null || index < 0 || index >= _entries.Count)
                return;
            Bitmap canvas = MakeThumbCanvas(_doc, _entries[index],
                _thumbImages.ImageSize);
            if (canvas == null) return;
            _thumbImages.Images.Add(canvas);
            _thumbs.Items[index].ImageIndex =
                _thumbImages.Images.Count - 1;
        }

        void SelectThumb(int index)
        {
            if (index < 0 || index >= _thumbs.Items.Count) return;
            _thumbs.SelectedIndices.Clear();
            _thumbs.Items[index].Selected = true;
            _thumbs.Items[index].EnsureVisible();
            _current = index;
        }

        void MoveCurrent(int delta)
        {
            int next = _current + delta;
            if (next < 0 || next >= _entries.Count) return;
            SelectThumb(next);
            RenderMain();
            UpdatePageLabel();
        }

        void SetZoom(double zoom)
        {
            _fitWidth = false;
            _zoom = Math.Max(0.2, Math.Min(4.0, zoom));
            RenderMain();
        }

        void FitPage()
        {
            if (_doc == null || _entries.Count == 0) return;
            Entry entry = _entries[_current];
            float widthPt, heightPt;
            if (!_doc.TryGetPageSize(entry.Page - 1,
                    out widthPt, out heightPt))
                return;
            bool swapped = entry.Rotation == 90 || entry.Rotation == 270;
            float wPt = swapped ? heightPt : widthPt;
            float hPt = swapped ? widthPt : heightPt;
            double viewW = Math.Max(100, _viewPanel.ClientSize.Width -
                Draw.SI(24));
            double viewH = Math.Max(100, _viewPanel.ClientSize.Height -
                Draw.SI(24));
            _fitWidth = false;
            _zoom = Math.Max(0.2, Math.Min(4.0, Math.Min(
                viewW / (wPt / 72.0 * BaseDpi),
                viewH / (hPt / 72.0 * BaseDpi))));
            RenderMain();
        }

        const float BaseDpi = 110f;

        void RenderMain()
        {
            if (_doc == null || _entries.Count == 0) return;
            if (_current < 0) _current = 0;
            if (_current >= _entries.Count) _current = _entries.Count - 1;
            Entry entry = _entries[_current];
            double zoom = _zoom;
            if (_fitWidth)
            {
                float widthPt, heightPt;
                if (_doc.TryGetPageSize(entry.Page - 1,
                        out widthPt, out heightPt))
                {
                    bool swapped = entry.Rotation == 90 ||
                        entry.Rotation == 270;
                    float wPt = swapped ? heightPt : widthPt;
                    double viewW = Math.Max(100,
                        _viewPanel.ClientSize.Width - Draw.SI(24));
                    zoom = Math.Max(0.2, Math.Min(4.0,
                        viewW / (wPt / 72.0 * BaseDpi)));
                    _zoom = zoom;
                }
            }
            string error;
            Bitmap bitmap = _doc.RenderPage(entry.Page - 1,
                (float)(BaseDpi * zoom), entry.Rotation, out error);
            if (bitmap == null)
            {
                SetStatus(I18n.T("Could not render that page: ") + error);
                return;
            }
            Bitmap old = _mainBitmap;
            _mainBitmap = bitmap;
            _view.Image = bitmap;
            _view.Size = bitmap.Size;
            if (old != null) old.Dispose();
            UpdatePageLabel();
        }

        List<int> SelectedIndices()
        {
            List<int> list = new List<int>();
            foreach (int i in _thumbs.SelectedIndices) list.Add(i);
            list.Sort();
            return list;
        }

        void RotateSelected(int delta)
        {
            List<int> selected = SelectedIndices();
            if (selected.Count == 0) return;
            foreach (int i in selected)
                _entries[i].Rotation =
                    ((_entries[i].Rotation + delta) % 360 + 360) % 360;
            RefreshThumbLabels();
            foreach (int i in selected) RerenderThumb(i);
            RenderMain();
            SetStatus(I18n.T("Rotation will be applied when you save. The original is unchanged."));
        }

        void DeleteSelected()
        {
            List<int> selected = SelectedIndices();
            if (selected.Count == 0) return;
            if (selected.Count >= _entries.Count)
            {
                SetStatus(I18n.T("At least one page must remain. Use Reset to restore deleted pages."));
                return;
            }
            for (int i = selected.Count - 1; i >= 0; i--)
                _entries.RemoveAt(selected[i]);
            if (_current >= _entries.Count) _current = _entries.Count - 1;
            if (_current < 0) _current = 0;
            RebuildThumbnails();
            SelectThumb(_current);
            RenderMain();
            UpdatePageLabel();
            SetStatus(I18n.T("Pages removed from the copy being arranged. Reset restores them; the original is unchanged."));
        }

        void OnThumbItemDrag(object sender, ItemDragEventArgs e)
        {
            if (_busy || _thumbs.SelectedIndices.Count == 0) return;
            _thumbs.DoDragDrop(_thumbs.SelectedIndices,
                DragDropEffects.Move);
        }

        void OnThumbDragOver(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(
                typeof(ListView.SelectedIndexCollection))
                ? DragDropEffects.Move : DragDropEffects.None;
        }

        void OnThumbDragDrop(object sender, DragEventArgs e)
        {
            Point point = _thumbs.PointToClient(new Point(e.X, e.Y));
            ListViewItem target = _thumbs.GetItemAt(point.X, point.Y);
            int targetIndex = target != null ? target.Index
                : _entries.Count - 1;
            List<int> selected = SelectedIndices();
            if (selected.Count == 0) return;
            List<Entry> moving = new List<Entry>();
            foreach (int i in selected) moving.Add(_entries[i]);
            int removedBeforeTarget = 0;
            foreach (int i in selected)
                if (i < targetIndex) removedBeforeTarget++;
            for (int i = selected.Count - 1; i >= 0; i--)
                _entries.RemoveAt(selected[i]);
            int insertAt = targetIndex - removedBeforeTarget;
            if (insertAt < 0) insertAt = 0;
            if (insertAt > _entries.Count) insertAt = _entries.Count;
            _entries.InsertRange(insertAt, moving);
            _current = insertAt;
            RebuildThumbnails();
            for (int i = 0; i < moving.Count; i++)
                _thumbs.Items[insertAt + i].Selected = true;
            RenderMain();
            UpdatePageLabel();
            SetStatus(I18n.T("Page order updated. Save Copy writes the new order; the original is unchanged."));
        }

        string PickSavePath(string suffix)
        {
            using (SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf",
                Title = I18n.T("Save as a new PDF (existing files are never overwritten)"),
                FileName = Path.GetFileNameWithoutExtension(_inputPath) +
                    suffix + ".pdf",
                InitialDirectory = Path.GetDirectoryName(_inputPath)
            })
            {
                return sfd.ShowDialog(this) == DialogResult.OK
                    ? PdfToolsHelper.UniquePath(sfd.FileName) : null;
            }
        }

        async void SaveEntries(List<Entry> entries, string suffix,
            string doneText)
        {
            if (_busy || entries.Count == 0) return;
            string output = PickSavePath(suffix);
            if (output == null) return;
            List<int> pages = new List<int>();
            List<int> rotations = new List<int>();
            foreach (Entry e in entries)
            {
                pages.Add(e.Page);
                rotations.Add(e.Rotation);
            }
            string input = _inputPath;
            string password = _password;
            _busy = true;
            UpdateButtons();
            SetStatus(I18n.T("Saving..."));
            try
            {
                PdfEngine.PageResult result = await Task.Run(() =>
                    PdfEngine.BuildVisualCopy(input, output, pages,
                        rotations, password, CancellationToken.None,
                        null));
                if (result.Error != null)
                {
                    SetStatus(I18n.T("Save failed: ") + result.Error);
                    MessageBox.Show(this,
                        I18n.T("Save failed: ") + result.Error,
                        I18n.T("Visual PDF Editor"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    SetStatus(I18n.T(doneText) + " " + result.OutputPath);
                }
            }
            catch (Exception ex)
            {
                SetStatus(I18n.T("Save failed: ") + ex.Message);
            }
            finally
            {
                _busy = false;
                UpdateButtons();
            }
        }

        void SaveCopy()
        {
            SaveEntries(new List<Entry>(_entries), "_arranged",
                "Saved copy. Open it once to verify before sending.");
        }

        void ExtractSelected()
        {
            List<Entry> selected = new List<Entry>();
            foreach (int i in SelectedIndices()) selected.Add(_entries[i]);
            SaveEntries(selected, "_pages",
                "Extracted selected pages. Open the file once to verify before sending.");
        }

        async void SplitSelected()
        {
            if (_busy) return;
            List<Entry> selected = new List<Entry>();
            foreach (int i in SelectedIndices()) selected.Add(_entries[i]);
            if (selected.Count == 0) return;
            string folder = FolderPicker.ShowDialog(this,
                I18n.T("Choose the folder for the split page files"),
                Path.GetDirectoryName(_inputPath));
            if (string.IsNullOrEmpty(folder)) return;
            string input = _inputPath;
            string password = _password;
            string baseName =
                Path.GetFileNameWithoutExtension(_inputPath);
            _busy = true;
            UpdateButtons();
            SetStatus(I18n.T("Splitting selected pages..."));
            try
            {
                string summary = await Task.Run(delegate
                {
                    int written = 0;
                    List<string> errors = new List<string>();
                    foreach (Entry e in selected)
                    {
                        string output = PdfToolsHelper.UniquePath(
                            Path.Combine(folder,
                                baseName + "_p" + e.Page + ".pdf"));
                        PdfEngine.PageResult result =
                            PdfEngine.BuildVisualCopy(input, output,
                                new List<int> { e.Page },
                                new List<int> { e.Rotation }, password,
                                CancellationToken.None, null);
                        if (result.Error != null)
                            errors.Add("p" + e.Page + ": " + result.Error);
                        else
                            written++;
                    }
                    string text = written + " file(s) written to " +
                        folder + ".";
                    if (errors.Count > 0)
                        text += " Errors: " +
                            string.Join("; ", errors.ToArray());
                    return text;
                });
                SetStatus(I18n.T("Split complete.") + " " + summary);
            }
            catch (Exception ex)
            {
                SetStatus(I18n.T("Split failed: ") + ex.Message);
            }
            finally
            {
                _busy = false;
                UpdateButtons();
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            CloseDocument();
            if (_placeholder != null) _placeholder.Dispose();
            _toolTip.Dispose();
            base.OnFormClosed(e);
        }
    }
}
