using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// File Compression sub-tab (Utilities, v1.0.3 Preview): batch image
    /// compression with three explained levels, preview thumbnails,
    /// before/after sizes with saved %, output-folder choice, no overwrite.
    /// PDF compression is honestly partial/WAITING: without a PDF library
    /// the images inside a PDF cannot be recompressed (WAITING_LIST 1.11);
    /// the UI says so and points to Extract + compress + Images-to-PDF.
    /// Logic lives in ImageCompressionHelper.
    /// </summary>
    public sealed class ImageCompressionPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        readonly List<string> _queue = new List<string>();
        PanelUi.BufferedListView _list;
        ComboBox _levelCombo;
        Label _levelInfo;
        Label _status;
        TextBox _outputBox;
        FlowLayoutPanel _thumbBar;
        FluentButton _addBtn;
        FluentButton _removeBtn;
        FluentButton _clearBtn;
        FluentButton _browseBtn;
        FluentButton _runBtn;
        FluentButton _cancelBtn;
        CancellationTokenSource _cts;
        bool _busy;

        public ImageCompressionPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(42, 42, 34, 0, 92, 30);

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            _addBtn = PanelUi.Button(I18n.T("Add Images..."), 160, ButtonKind.Primary, AddImages);
            _removeBtn = PanelUi.Button(I18n.T("Remove Selected"), 180, ButtonKind.Standard, RemoveSelected);
            _clearBtn = PanelUi.Button(I18n.T("Clear Queue"), 150, ButtonKind.Standard, ClearQueue);
            bar1.Controls.Add(PanelUi.Label(I18n.T("Level:"), 9.5f, Typography.Weight.Regular, true));
            _levelCombo = PanelUi.Combo(
                new[] { I18n.T("Light"), I18n.T("Balanced"), I18n.T("Strong") }, 1, 150);
            _levelCombo.SelectedIndexChanged += (s, e) => RefreshLevelInfo();
            Hover(_addBtn,
                "What it does: queues JPG/PNG/BMP/GIF/TIFF images for compression. Originals are never changed.\n" +
                "Caution: WebP is not supported - Windows System.Drawing has no WebP codec, so WebP files are reported as skipped, not silently mangled.",
                "Xếp hàng ảnh JPG/PNG/BMP/GIF/TIFF để nén. Ảnh gốc không bị sửa. WebP không được hỗ trợ và sẽ báo bỏ qua.");
            Hover(_levelCombo,
                "What it does: Light = quality 92, original size. Balanced = quality 80, max 2560 px. Strong = quality 62, max 1600 px.\n" +
                "Caution: Strong can soften small text - do not use it for evidence screenshots you must read later.",
                "Light: chất lượng 92, giữ kích thước. Balanced: 80, tối đa 2560 px. Strong: 62, tối đa 1600 px - có thể mờ chữ nhỏ.");
            bar1.Controls.AddRange(new Control[]
                { _addBtn, _removeBtn, _clearBtn, _levelCombo });
            root.Controls.Add(bar1, 0, 0);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            bar2.Controls.Add(PanelUi.Label(I18n.T("Output folder:"), 9.5f,
                Typography.Weight.Regular, true));
            _outputBox = new TextBox
            {
                Width = Draw.SI(430),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4)),
                Text = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    "Compressed")
            };
            _browseBtn = PanelUi.Button(I18n.T("Browse..."), 130, ButtonKind.Standard, BrowseOutput);
            _runBtn = PanelUi.Button(I18n.T("Compress Queue"), 200, ButtonKind.Primary, RunCompression);
            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 110, ButtonKind.Standard, CancelWork);
            _cancelBtn.Enabled = false;
            Hover(_outputBox,
                "What it does: compressed copies are written here as name_compressed.jpg/png. Existing files are never overwritten - a numbered copy is created instead.",
                "Bản nén được ghi vào thư mục này. Không ghi đè tệp cũ.");
            Hover(_runBtn,
                "What it does: compresses every queued image and shows before/after size and saved % for each file.\n" +
                "Caution: PNG stays lossless PNG (resize only at Balanced/Strong); BMP becomes JPG. Animated GIF / multi-page TIFF: only the first frame is kept and the result row says so. PDF files are not compressed here.",
                "Nén mọi ảnh trong hàng đợi. GIF động/TIFF nhiều trang: chỉ giữ khung đầu và dòng kết quả sẽ ghi rõ. PNG giữ lossless; BMP thành JPG.");
            bar2.Controls.AddRange(new Control[]
                { _outputBox, _browseBtn, _runBtn, _cancelBtn });
            root.Controls.Add(bar2, 0, 1);

            _levelInfo = PanelUi.Label(string.Empty, 9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_levelInfo, 0, 2);
            RefreshLevelInfo();

            _list = PanelUi.ListView(
                new[] { I18n.T("File"), I18n.T("Before"), I18n.T("After"), I18n.T("Saved"), I18n.T("Status / detail") },
                new[] { 380, 110, 110, 80, 420 });
            root.Controls.Add(_list, 0, 3);

            _thumbBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = true,
                Margin = new Padding(0)
            };
            root.Controls.Add(_thumbBar, 0, 4);

            _status = PanelUi.Label(
                I18n.T("Ready. PDF compression: not available without a PDF library (images inside a PDF " +
                "cannot be recompressed yet) - workaround: PDF Tools > Extract JPEG Images, compress " +
                "them here, then Images to PDF. See WAITING_LIST 1.11."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
            RefreshQueueUi();
        }

        void Hover(Control control, string english, string vietnamese)
        {
            bool vn = OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        ImageCompressionHelper.Level CurrentLevel()
        {
            if (_levelCombo.SelectedIndex == 0) return ImageCompressionHelper.Level.Light;
            if (_levelCombo.SelectedIndex == 2) return ImageCompressionHelper.Level.Strong;
            return ImageCompressionHelper.Level.Balanced;
        }

        void RefreshLevelInfo()
        {
            _levelInfo.Text = ImageCompressionHelper.DescribeLevel(CurrentLevel());
        }

        void AddImages()
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Images (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp)|" +
                         "*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp|All files (*.*)|*.*",
                Title = "Add images to the compression queue",
                Multiselect = true
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                foreach (string file in ofd.FileNames)
                {
                    if (!_queue.Contains(file)) _queue.Add(file);
                }
            }
            RefreshQueueUi();
        }

        void RemoveSelected()
        {
            List<int> indexes = new List<int>();
            foreach (ListViewItem item in _list.SelectedItems) indexes.Add(item.Index);
            indexes.Sort();
            for (int i = indexes.Count - 1; i >= 0; i--)
                if (indexes[i] < _queue.Count) _queue.RemoveAt(indexes[i]);
            RefreshQueueUi();
        }

        void ClearQueue()
        {
            _queue.Clear();
            RefreshQueueUi();
        }

        void BrowseOutput()
        {
            string folder = FolderPicker.ShowDialog(this,
                "Choose the output folder for compressed images", _outputBox.Text);
            if (!string.IsNullOrEmpty(folder)) _outputBox.Text = folder;
        }

        void RefreshQueueUi()
        {
            _list.BeginUpdate();
            try
            {
                _list.Items.Clear();
                foreach (string path in _queue)
                {
                    long size = 0;
                    try { size = new FileInfo(path).Length; }
                    catch (IOException) { /* shown as 0 B; run will report the error */ }
                    catch (UnauthorizedAccessException) { /* same */ }
                    ListViewItem item = new ListViewItem(Path.GetFileName(path));
                    item.SubItems.Add(PanelUi.FormatBytes(size));
                    item.SubItems.Add("-");
                    item.SubItems.Add("-");
                    item.SubItems.Add(ImageCompressionHelper.IsWebP(path)
                        ? "SKIPPED - WebP unsupported (no System.Drawing codec)"
                        : "Queued: " + path);
                    _list.Items.Add(item);
                }
            }
            finally { _list.EndUpdate(); }

            foreach (Control c in _thumbBar.Controls)
            {
                PictureBox old = c as PictureBox;
                if (old != null && old.Image != null) old.Image.Dispose();
                c.Dispose();
            }
            _thumbBar.Controls.Clear();
            if (_queue.Count == 0)
            {
                _thumbBar.Controls.Add(PanelUi.Label(
                    I18n.T("Preview thumbnails will appear here after you add images."),
                    9.5f, Typography.Weight.Regular, true));
                return;
            }
            foreach (string path in _queue)
            {
                PictureBox thumb = new PictureBox
                {
                    Width = Draw.SI(128),
                    Height = Draw.SI(80),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4))
                };
                Bitmap preview = ImageCompressionHelper.MakeThumbnail(path, 256);
                if (preview != null) thumb.Image = preview;
                _toolTip.SetToolTip(thumb, path);
                _thumbBar.Controls.Add(thumb);
            }
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            _addBtn.Enabled = !busy;
            _removeBtn.Enabled = !busy;
            _clearBtn.Enabled = !busy;
            _browseBtn.Enabled = !busy;
            _runBtn.Enabled = !busy;
            _levelCombo.Enabled = !busy;
            _cancelBtn.Enabled = busy;
        }

        void CancelWork()
        {
            if (_cts != null) _cts.Cancel();
        }

        async void RunCompression()
        {
            AppLog.Info("utilities", "image compression start queued=" + _queue.Count);
            if (_busy) return;
            if (_queue.Count == 0)
            {
                _status.Text = I18n.T("Add at least one image first.");
                return;
            }
            string outputFolder = _outputBox.Text.Trim();
            if (outputFolder.Length == 0)
            {
                _status.Text = I18n.T("Choose an output folder first.");
                return;
            }
            List<string> queue = new List<string>(_queue);
            ImageCompressionHelper.Level level = CurrentLevel();
            _cts = new CancellationTokenSource();
            SetBusy(true);
            _status.Text = "Compressing " + queue.Count + " image(s) at " + level + "...";
            try
            {
                CancellationToken token = _cts.Token;
                List<ImageCompressionHelper.ItemResult> results = await Task.Run(
                    () => ImageCompressionHelper.CompressBatch(
                        queue, outputFolder, level, token,
                        item => PanelUi.Ui(this, () => ShowItemResult(item))));
                long before = 0;
                long after = 0;
                int ok = 0;
                foreach (ImageCompressionHelper.ItemResult r in results)
                {
                    if (r.Status == "OK")
                    {
                        ok++;
                        before += r.BeforeBytes;
                        after += r.AfterBytes;
                    }
                }
                _status.Text = ok > 0
                    ? "Done: " + ok + "/" + results.Count + " compressed, " +
                      PanelUi.FormatBytes(before) + " -> " + PanelUi.FormatBytes(after) +
                      " total. Originals unchanged; outputs in " + outputFolder
                    : "Nothing was compressed - see Status column for each file.";
            }
            catch (OperationCanceledException)
            {
                _status.Text = I18n.T("Compression cancelled. Finished files stay in the output folder.");
            }
            catch (Exception ex)
            {
                _status.Text = "Compression failed: " + ex.Message;
            }
            finally
            {
                SetBusy(false);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        void ShowItemResult(ImageCompressionHelper.ItemResult result)
        {
            int index = _queue.IndexOf(result.SourcePath);
            if (index < 0 || index >= _list.Items.Count) return;
            ListViewItem item = _list.Items[index];
            item.SubItems[1].Text = PanelUi.FormatBytes(result.BeforeBytes);
            item.SubItems[2].Text = result.Status == "OK"
                ? PanelUi.FormatBytes(result.AfterBytes) : "-";
            item.SubItems[3].Text = result.SavedText;
            item.SubItems[4].Text = result.Status + " - " + result.Detail +
                (result.OutputPath != null ? " -> " + result.OutputPath : string.Empty);
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_cts != null) { _cts.Cancel(); _cts.Dispose(); _cts = null; }
                foreach (Control c in _thumbBar.Controls)
                {
                    PictureBox thumb = c as PictureBox;
                    if (thumb != null && thumb.Image != null) thumb.Image.Dispose();
                }
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
