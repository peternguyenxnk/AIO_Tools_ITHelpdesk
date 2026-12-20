using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// PDF Tools sub-tab (Utilities). PDF info, images-to-PDF and extract
    /// embedded JPEG images are dependency-free (PdfToolsHelper); merge
    /// uses PdfEngine (PDFsharp-GDI pinned to the MIT 6.2.4 release).
    /// Page tools, protection, stamps and compression also use
    /// PdfEngine, including writing/annotation tools.
    /// </summary>
    public sealed class PdfToolsPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        readonly List<string> _imageQueue = new List<string>();
        PanelUi.BufferedListView _imageList;
        TextBox _output;
        Label _status;
        FluentButton _infoBtn;
        FluentButton _addImagesBtn;
        FluentButton _removeImageBtn;
        FluentButton _clearImagesBtn;
        FluentButton _makePdfBtn;
        FluentButton _extractBtn;
        FluentButton _mergeBtn;
        FluentButton _extractPagesBtn;
        FluentButton _splitBtn;
        FluentButton _deletePagesBtn;
        FluentButton _rotateBtn;
        FluentButton _reorderBtn;
        FluentButton _metadataBtn;
        FluentButton _protectBtn;
        FluentButton _unlockBtn;
        FluentButton _watermarkBtn;
        FluentButton _pageNumbersBtn;
        FluentButton _compressBtn;
        FluentButton _addTextBtn;
        FluentButton _highlightBtn;
        FluentButton _shapeBtn;
        FluentButton _noteBtn;
        FluentButton _signatureBtn;
        FluentButton _visualBtn;
        FluentButton _moreBtn;
        ContextMenuStrip _moreMenu;
        FluentButton _cancelBtn;
        CancellationTokenSource _cts;
        bool _busy;

        public PdfToolsPanel()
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
            // Streamlined 2-row layout (Option A): essential daily PDF actions upfront,
            // secondary/coordinate-based tools neatly grouped under [More Tools ▾].
            TableLayoutPanel root = PanelUi.Rows(42, 42, 0, 30);

            _infoBtn = PanelUi.Button(I18n.T("PDF Info..."), 130, ButtonKind.Standard, PickPdfInfo);
            _extractBtn = PanelUi.Button(I18n.T("Extract JPEG..."), 150, ButtonKind.Standard, PickExtract);
            _mergeBtn = PanelUi.Button(I18n.T("Merge PDFs..."), 150, ButtonKind.Primary, PickMerge);
            _visualBtn = PanelUi.Button(I18n.T("Visual Editor..."), 160, ButtonKind.Primary, PickVisualEditor);
            _extractPagesBtn = PanelUi.Button(I18n.T("Extract Pages..."), 150, ButtonKind.Standard, PickExtractPages);
            _splitBtn = PanelUi.Button(I18n.T("Split PDF..."), 140, ButtonKind.Standard, PickSplit);
            _deletePagesBtn = PanelUi.Button(I18n.T("Delete Pages..."), 150, ButtonKind.Standard, PickDeletePages);
            _rotateBtn = PanelUi.Button(I18n.T("Rotate Pages..."), 150, ButtonKind.Standard, PickRotate);
            _reorderBtn = PanelUi.Button(I18n.T("Reorder Pages..."), 160, ButtonKind.Standard, PickReorder);
            _metadataBtn = PanelUi.Button(I18n.T("Edit Metadata..."), 160, ButtonKind.Standard, PickMetadata);

            _addImagesBtn = PanelUi.Button(I18n.T("Add Images..."), 140, ButtonKind.Standard, AddImages);
            _removeImageBtn = PanelUi.Button(I18n.T("Remove Selected"), 160, ButtonKind.Standard, RemoveSelected);
            _clearImagesBtn = PanelUi.Button(I18n.T("Clear List"), 120, ButtonKind.Standard, ClearImages);
            _makePdfBtn = PanelUi.Button(I18n.T("Images to PDF..."), 180, ButtonKind.Primary, CreatePdf);

            _protectBtn = PanelUi.Button(I18n.T("Protect PDF..."), 150, ButtonKind.Standard, PickProtect);
            _unlockBtn = PanelUi.Button(I18n.T("Unlock PDF..."), 150, ButtonKind.Standard, PickUnlock);
            _watermarkBtn = PanelUi.Button(I18n.T("Watermark..."), 150, ButtonKind.Standard, PickWatermark);
            _pageNumbersBtn = PanelUi.Button(I18n.T("Page Numbers..."), 170, ButtonKind.Standard, PickPageNumbers);
            _compressBtn = PanelUi.Button(I18n.T("Compress PDF..."), 160, ButtonKind.Standard, PickCompress);

            _addTextBtn = PanelUi.Button(I18n.T("Add Text..."), 150, ButtonKind.Standard, PickAddText);
            _highlightBtn = PanelUi.Button(I18n.T("Highlight Area..."), 170, ButtonKind.Standard, PickHighlight);
            _shapeBtn = PanelUi.Button(I18n.T("Draw Shape..."), 160, ButtonKind.Standard, PickShape);
            _noteBtn = PanelUi.Button(I18n.T("Sticky Note..."), 160, ButtonKind.Standard, PickStickyNote);
            _signatureBtn = PanelUi.Button(I18n.T("Signature Stamp..."), 190, ButtonKind.Standard, PickSignature);

            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 100, ButtonKind.Standard, CancelWork);
            _cancelBtn.Enabled = false;

            Hover(_visualBtn,
                "Opens a PDF inside the app to visually reorder, rotate, delete, extract or split pages by sight.",
                "Mở PDF trực quan ngay trong app để xem từng trang, kéo sắp xếp, xoay, xóa hoặc tách trang bằng mắt.");
            Hover(_mergeBtn,
                "Merges two or more PDF files into one new PDF, in order. Originals are never modified.",
                "Gộp hai hoặc nhiều tệp PDF thành một PDF mới theo thứ tự đã chọn. Không sửa tệp gốc.");
            Hover(_splitBtn,
                "Splits a PDF into several files by page range (e.g. 1-3,4-6) or one file per page.",
                "Tách PDF thành nhiều tệp theo khoảng trang (ví dụ 1-3,4-6) hoặc mỗi trang một tệp.");
            Hover(_extractPagesBtn,
                "Saves selected pages (e.g. 1-3,5,8-) into one new PDF.",
                "Trích các trang đã chọn (ví dụ 1-3,5,8-) thành một tệp PDF mới.");
            Hover(_deletePagesBtn,
                "Saves a copy of the PDF without the selected pages.",
                "Lưu bản sao PDF đã loại bỏ các trang chỉ định.");
            Hover(_rotateBtn,
                "Rotates selected or all pages by 90, 180 or 270 degrees clockwise.",
                "Xoay trang 90, 180 hoặc 270 độ và lưu thành PDF mới.");
            Hover(_infoBtn,
                "Reads PDF version, page count estimate, encryption flag and metadata without changing the file.",
                "Xem phiên bản, số trang, trạng thái mã hóa và metadata mà không thay đổi tệp.");
            Hover(_addImagesBtn,
                "Adds JPG/PNG/BMP/GIF/TIFF images to the queue below for Images-to-PDF.",
                "Thêm ảnh JPG/PNG/BMP/GIF/TIFF vào danh sách bên dưới để ghép thành PDF.");
            Hover(_makePdfBtn,
                "Creates a new A4 PDF with one queued image per page.",
                "Tạo tệp PDF A4 mới từ danh sách ảnh đã chọn (mỗi ảnh 1 trang).");
            Hover(_protectBtn,
                "Saves an AES-256 password-protected copy with print/copy/edit permissions.",
                "Đặt mật khẩu bảo vệ AES-256 và phân quyền in/sao chép/chỉnh sửa.");
            Hover(_unlockBtn,
                "Saves an unlocked copy of a PDF using the password you know.",
                "Gỡ mật khẩu PDF (khi bạn biết mật khẩu hiện tại) và lưu bản sao mới.");
            Hover(_watermarkBtn,
                "Stamps a diagonal semi-transparent watermark across pages.",
                "Đóng dấu chữ mờ (Watermark) chéo lên các trang PDF.");

            // Build [More Tools ▾] dropdown menu for secondary & coordinate-stamp operations
            _moreMenu = new ContextMenuStrip { Renderer = new MoonMenuRenderer(), ShowImageMargin = false };
            Action<string, Action> addMore = (label, handler) =>
            {
                ToolStripMenuItem mi = new ToolStripMenuItem(label);
                mi.Click += (s, e) => { if (!_busy) handler(); };
                _moreMenu.Items.Add(mi);
            };
            addMore(I18n.Pick("Compress PDF...", "Nén dung lượng PDF..."), PickCompress);
            addMore(I18n.Pick("Extract Embedded JPEG Images...", "Trích xuất ảnh JPEG từ PDF..."), PickExtract);
            _moreMenu.Items.Add(new ToolStripSeparator());
            addMore(I18n.Pick("Reorder Pages...", "Sắp xếp lại thứ tự trang..."), PickReorder);
            addMore(I18n.Pick("Stamp Page Numbers...", "Đánh số trang..."), PickPageNumbers);
            addMore(I18n.Pick("Edit PDF Metadata...", "Sửa Metadata PDF..."), PickMetadata);
            _moreMenu.Items.Add(new ToolStripSeparator());
            addMore(I18n.Pick("Stamp Signature Image...", "Đóng dấu ảnh chữ ký..."), PickSignature);
            addMore(I18n.Pick("Add Text Stamp...", "Chèn chữ vào trang..."), PickAddText);
            addMore(I18n.Pick("Highlight / Mark Area...", "Tô sáng vùng trang..."), PickHighlight);
            addMore(I18n.Pick("Draw Shape...", "Vẽ hình đánh dấu..."), PickShape);
            addMore(I18n.Pick("Add Sticky Note...", "Thêm ghi chú dính..."), PickStickyNote);
            _moreMenu.Items.Add(new ToolStripSeparator());
            addMore(I18n.Pick("Remove Selected Image from Queue", "Xóa ảnh đang chọn khỏi danh sách"), RemoveSelected);
            addMore(I18n.Pick("Clear Image Queue", "Xóa toàn bộ danh sách ảnh"), ClearImages);

            _moreBtn = PanelUi.Button(I18n.Pick("More Tools ▾", "Thêm công cụ ▾"), 150, ButtonKind.Standard, () =>
            {
                if (_moreMenu != null && _moreBtn != null)
                    _moreMenu.Show(_moreBtn, new System.Drawing.Point(0, _moreBtn.Height));
            });

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            bar1.Controls.AddRange(new Control[]
                { _visualBtn, _mergeBtn, _splitBtn, _extractPagesBtn, _deletePagesBtn, _rotateBtn, _infoBtn });
            root.Controls.Add(bar1, 0, 0);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            bar2.Controls.AddRange(new Control[]
                { _addImagesBtn, _makePdfBtn, _protectBtn, _unlockBtn, _watermarkBtn, _moreBtn, _cancelBtn });
            root.Controls.Add(bar2, 0, 1);

            TableLayoutPanel split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _imageList = PanelUi.ListView(
                new[] { "#", I18n.T("Image (one per PDF page, in order)") },
                new[] { 44, 420 });
            split.Controls.Add(_imageList, 0, 0);
            _output = PanelUi.LogBox(
                I18n.T("PDF Tools - what works now (fully offline):\r\n" +
                "- Merge PDFs: two or more files into one new PDF, in order.\r\n" +
                "- Page tools: extract, split, delete, rotate, reorder pages\r\n" +
                "  (ranges such as 1-3,5,8-) and edit metadata.\r\n" +
                "- Protect (AES-256 passwords + permissions) and unlock\r\n" +
                "  with a password you know. Watermark and page numbers.\r\n" +
                "- Compress: embedded JPEG images downscaled/re-encoded\r\n" +
                "  (Balanced/Strong/Maximum, optional target size). Images\r\n" +
                "  with transparency or non-JPEG formats stay untouched.\r\n" +
                "- Write: add text (Vietnamese OK), highlight area,\r\n" +
                "  underline/strikethrough, shapes, sticky notes,\r\n" +
                "  signature image stamp.\r\n" +
                "- PDF Info, Images to PDF, Extract JPEG, drag and drop.\r\n\r\n" +
                "Originals are never modified and existing files are\r\n" +
                "never overwritten."));
            split.Controls.Add(_output, 1, 0);
            root.Controls.Add(split, 0, 2);

            _status = PanelUi.Label(I18n.T("Ready. Originals are never modified or overwritten."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 3);
            Controls.Add(root);
            WireDragDrop(this);
            WireDragDrop(_imageList);
            WireDragDrop(_output);
        }

        void Hover(Control control, string english, string vietnamese)
        {
            bool vn = OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        void SetBusy(bool busy, string status)
        {
            _busy = busy;
            _infoBtn.Enabled = !busy;
            _extractBtn.Enabled = !busy;
            _mergeBtn.Enabled = !busy;
            _extractPagesBtn.Enabled = !busy;
            _splitBtn.Enabled = !busy;
            _deletePagesBtn.Enabled = !busy;
            _rotateBtn.Enabled = !busy;
            _reorderBtn.Enabled = !busy;
            _metadataBtn.Enabled = !busy;
            _protectBtn.Enabled = !busy;
            _unlockBtn.Enabled = !busy;
            _watermarkBtn.Enabled = !busy;
            _pageNumbersBtn.Enabled = !busy;
            _compressBtn.Enabled = !busy;
            _addTextBtn.Enabled = !busy;
            _highlightBtn.Enabled = !busy;
            _shapeBtn.Enabled = !busy;
            _noteBtn.Enabled = !busy;
            _signatureBtn.Enabled = !busy;
            if (_moreBtn != null) _moreBtn.Enabled = !busy;
            _visualBtn.Enabled = !busy;
            _addImagesBtn.Enabled = !busy;
            _removeImageBtn.Enabled = !busy;
            _clearImagesBtn.Enabled = !busy;
            _makePdfBtn.Enabled = !busy;
            _cancelBtn.Enabled = busy;
            if (status != null) _status.Text = status;
        }

        void CancelWork()
        {
            if (_cts != null) _cts.Cancel();
        }

        async void PickPdfInfo()
        {
            if (_busy) return;
            string path;
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
                Title = "Select a PDF to inspect (read-only)"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                path = ofd.FileName;
            }
            SetBusy(true, "Reading PDF info...");
            try
            {
                PdfToolsHelper.PdfInfo info = await Task.Run(
                    () => PdfToolsHelper.ReadInfo(path));
                _output.Text = info.Describe();
                _status.Text = info.Error != null
                    ? "Could not read that PDF."
                    : "PDF info read (file unchanged).";
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T("PDF info failed.");
            }
            finally { SetBusy(false, null); }
        }

        void AddImages()
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Images (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff)|" +
                         "*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|All files (*.*)|*.*",
                Title = "Add images (each becomes one PDF page, in order)",
                Multiselect = true
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                foreach (string file in ofd.FileNames) _imageQueue.Add(file);
            }
            RefreshImageList();
            _status.Text = _imageQueue.Count + " image(s) queued for the PDF.";
        }

        void RemoveSelected()
        {
            List<int> indexes = new List<int>();
            foreach (ListViewItem item in _imageList.SelectedItems)
                indexes.Add(item.Index);
            indexes.Sort();
            for (int i = indexes.Count - 1; i >= 0; i--)
                _imageQueue.RemoveAt(indexes[i]);
            RefreshImageList();
        }

        void ClearImages()
        {
            _imageQueue.Clear();
            RefreshImageList();
            _status.Text = I18n.T("Image list cleared.");
        }

        void RefreshImageList()
        {
            _imageList.BeginUpdate();
            try
            {
                _imageList.Items.Clear();
                for (int i = 0; i < _imageQueue.Count; i++)
                {
                    ListViewItem item = new ListViewItem(
                        (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
                    item.SubItems.Add(_imageQueue[i]);
                    _imageList.Items.Add(item);
                }
            }
            finally { _imageList.EndUpdate(); }
        }

        async void CreatePdf()
        {
            if (_busy) return;
            if (_imageQueue.Count == 0)
            {
                _status.Text = I18n.T("Add at least one image first.");
                return;
            }
            string outputPath;
            using (SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf",
                Title = "Create PDF (existing files are never overwritten)",
                FileName = "images.pdf"
            })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                outputPath = PdfToolsHelper.UniquePath(sfd.FileName);
            }
            List<string> queue = new List<string>(_imageQueue);
            _cts = new CancellationTokenSource();
            SetBusy(true, "Creating PDF...");
            try
            {
                CancellationToken token = _cts.Token;
                PdfToolsHelper.ImagesToPdfResult result = await Task.Run(
                    () => PdfToolsHelper.ImagesToPdf(queue, outputPath, token,
                        line => PanelUi.AppendLog(_output, line)));
                if (result.Error != null)
                {
                    _output.Text = "ERROR: " + result.Error;
                    _status.Text = I18n.T("PDF creation did not complete.");
                }
                else
                {
                    _output.Text = "Created: " + result.OutputPath + "\r\n" +
                        "Pages: " + result.Pages + " (one image per page)" +
                        (result.Skipped.Count > 0
                            ? "\r\nSkipped:\r\n- " + string.Join("\r\n- ", result.Skipped.ToArray())
                            : string.Empty);
                    _status.Text = I18n.T("PDF created. Open it once to verify before sending.");
                }
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T("PDF creation failed.");
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        async void PickExtract()
        {
            if (_busy) return;
            string pdfPath;
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
                Title = "Select a PDF to extract JPEG images from"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                pdfPath = ofd.FileName;
            }
            string folder = FolderPicker.ShowDialog(this,
                "Choose the output folder for extracted .jpg files",
                Path.GetDirectoryName(pdfPath));
            if (string.IsNullOrEmpty(folder)) return;
            _cts = new CancellationTokenSource();
            SetBusy(true, "Extracting embedded JPEG images...");
            try
            {
                CancellationToken token = _cts.Token;
                PdfToolsHelper.ExtractResult result = await Task.Run(
                    () => PdfToolsHelper.ExtractJpegImages(pdfPath, folder, token));
                if (result.Error != null)
                {
                    _output.Text = "ERROR: " + result.Error;
                    _status.Text = I18n.T("Extraction did not complete.");
                }
                else
                {
                    _output.Text = result.Note +
                        (result.Files.Count > 0
                            ? "\r\n\r\n" + string.Join("\r\n", result.Files.ToArray())
                            : string.Empty);
                    _status.Text = result.Files.Count > 0
                        ? "Extraction complete (original PDF unchanged)."
                        : "Nothing extractable found - see note.";
                }
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T("Extraction failed.");
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        async void PickMerge()
        {
            if (_busy) return;
            string[] inputs;
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
                Title = "Select PDF files to merge (in order)",
                Multiselect = true
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                inputs = ofd.FileNames;
            }
            if (inputs.Length < 2)
            {
                _status.Text = I18n.T("Select at least two PDF files to merge.");
                return;
            }
            string outputPath;
            using (SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf",
                Title = "Save merged PDF (existing files are never overwritten)",
                FileName = "merged.pdf"
            })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                outputPath = PdfToolsHelper.UniquePath(sfd.FileName);
            }
            List<string> queue = new List<string>(inputs);
            _cts = new CancellationTokenSource();
            SetBusy(true, "Merging PDFs...");
            try
            {
                CancellationToken token = _cts.Token;
                PdfEngine.MergeResult result = await Task.Run(
                    () => PdfEngine.MergePdfs(queue, outputPath, token,
                        line => PanelUi.AppendLog(_output, line)));
                if (result.Error != null)
                {
                    _output.Text = "ERROR: " + result.Error;
                    _status.Text = I18n.T("Merge did not complete.");
                }
                else
                {
                    _output.Text = "Merged: " + result.OutputPath + "\r\n" +
                        "Input files: " + result.InputFiles + "\r\n" +
                        "Pages: " + result.Pages + " (verified by reopening the output)";
                    _status.Text = I18n.T("Merge complete. Open it once to verify before sending.");
                }
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T("Merge failed.");
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        // ---- Page tools (extract/split/delete/rotate/reorder/metadata) ----

        string PickSinglePdf(string title)
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
                Title = title
            })
            {
                return ofd.ShowDialog(this) == DialogResult.OK
                    ? ofd.FileName : null;
            }
        }

        string PickSavePdf(string title, string fileName)
        {
            using (SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf",
                Title = title,
                FileName = fileName
            })
            {
                return sfd.ShowDialog(this) == DialogResult.OK
                    ? PdfToolsHelper.UniquePath(sfd.FileName) : null;
            }
        }

        // Small themed prompt dialog; returns the text or null if cancelled.
        string PromptText(string title, string prompt, string initial)
        {
            using (Form form = new Form())
            {
                Palette p = ThemeManager.Current;
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ClientSize = new System.Drawing.Size(
                    Draw.SI(430), Draw.SI(150));
                form.BackColor = p.WindowBg;
                form.ForeColor = p.TextPrimary;
                Label lbl = new Label
                {
                    Text = prompt,
                    Left = Draw.SI(14),
                    Top = Draw.SI(14),
                    Width = Draw.SI(402),
                    AutoSize = true,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(9.5f, Typography.Weight.Semibold)
                };
                TextBox tb = new TextBox
                {
                    Text = initial ?? string.Empty,
                    Left = Draw.SI(14),
                    Top = Draw.SI(58),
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
                    Top = Draw.SI(100),
                    Width = Draw.SI(88),
                    Height = Draw.SI(32)
                };
                FluentButton cancel = new FluentButton
                {
                    Text = I18n.T("Cancel"),
                    DialogResult = DialogResult.Cancel,
                    Left = Draw.SI(332),
                    Top = Draw.SI(100),
                    Width = Draw.SI(84),
                    Height = Draw.SI(32)
                };
                ok.ApplyTheme(p);
                cancel.ApplyTheme(p);
                form.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                tb.SelectAll();
                return form.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
            }
        }

        async void RunPageJob(string busyText,
            Func<CancellationToken, PdfEngine.PageResult> job,
            string doneText, string failText)
        {
            _cts = new CancellationTokenSource();
            SetBusy(true, busyText);
            try
            {
                CancellationToken token = _cts.Token;
                PdfEngine.PageResult result = await Task.Run(() => job(token));
                if (result.Error != null)
                {
                    _output.Text = "ERROR: " + result.Error +
                        (result.OutputPaths.Count > 0
                            ? "\r\n\r\nWritten before the error:\r\n" +
                              string.Join("\r\n", result.OutputPaths.ToArray())
                            : string.Empty);
                    _status.Text = I18n.T(failText);
                }
                else
                {
                    _output.Text = "Created:\r\n" +
                        string.Join("\r\n", result.OutputPaths.ToArray()) +
                        "\r\nPages: " + result.Pages +
                        " (verified by reopening the output)";
                    _status.Text = I18n.T(doneText);
                }
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T(failText);
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        // Reads page count first so prompts can show the valid range.
        async Task<int> PageCountOrReport(string path)
        {
            PdfEngine.PdfMetadata meta = await Task.Run(
                () => PdfEngine.ReadMetadata(path));
            if (meta.Error != null)
            {
                _output.Text = "ERROR: " + meta.Error;
                _status.Text = I18n.T("Could not open that PDF.");
                return -1;
            }
            return meta.Pages;
        }


        void PickVisualEditor()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to open in the visual editor");
            if (input == null) return;
            using (PdfVisualForm form = new PdfVisualForm(input))
            {
                form.ShowDialog(this);
            }
            _status.Text = I18n.T("Visual editor closed. Originals are never modified or overwritten.");
        }

        async void PickExtractPages()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to extract pages from");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string expr = PromptText(I18n.T("Extract Pages..."),
                "Pages to extract (PDF has " + count +
                " page(s)). Example: 1-3,5,8-", string.Empty);
            if (expr == null) return;
            string output = PickSavePdf(
                "Save extracted pages (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_pages.pdf");
            if (output == null) return;
            RunPageJob("Extracting pages...",
                token => PdfEngine.ExtractPages(input, output, expr, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Extract complete. Open it once to verify before sending.",
                "Extract did not complete.");
        }

        async void PickSplit()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to split");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string expr = PromptText(I18n.T("Split PDF..."),
                "One file per range (PDF has " + count +
                " page(s)). Example: 1-3,4-6. Leave empty for one file per page.",
                string.Empty);
            if (expr == null) return;
            string folder = FolderPicker.ShowDialog(this,
                "Choose the output folder for the split files",
                Path.GetDirectoryName(input));
            if (string.IsNullOrEmpty(folder)) return;
            RunPageJob("Splitting PDF...",
                token => PdfEngine.SplitPdf(input, folder, expr, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Split complete. Open the files once to verify before sending.",
                "Split did not complete.");
        }

        async void PickDeletePages()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to delete pages from");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string expr = PromptText(I18n.T("Delete Pages..."),
                "Pages to delete (PDF has " + count +
                " page(s)). Example: 2,5-7. The original is kept; a new file is saved.",
                string.Empty);
            if (expr == null) return;
            string output = PickSavePdf(
                "Save PDF without those pages (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_trimmed.pdf");
            if (output == null) return;
            RunPageJob("Deleting pages...",
                token => PdfEngine.DeletePages(input, output, expr, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Delete complete. Open it once to verify before sending.",
                "Delete did not complete.");
        }

        async void PickRotate()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to rotate pages in");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string expr = PromptText(I18n.T("Rotate Pages..."),
                "Pages to rotate (PDF has " + count +
                " page(s)). Example: 1,3-5. Leave empty for all pages.",
                string.Empty);
            if (expr == null) return;
            string angleText = PromptText(I18n.T("Rotate Pages..."),
                "Rotate clockwise by 90, 180 or 270 degrees:", "90");
            if (angleText == null) return;
            int degrees;
            if (!int.TryParse(angleText.Trim(), out degrees) ||
                (degrees != 90 && degrees != 180 && degrees != 270))
            {
                _status.Text = I18n.T("Rotation must be 90, 180 or 270 degrees.");
                return;
            }
            string output = PickSavePdf(
                "Save rotated PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_rotated.pdf");
            if (output == null) return;
            RunPageJob("Rotating pages...",
                token => PdfEngine.RotatePages(input, output, expr, degrees,
                    token, line => PanelUi.AppendLog(_output, line)),
                "Rotate complete. Open it once to verify before sending.",
                "Rotate did not complete.");
        }

        async void PickReorder()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to reorder pages in");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string expr = PromptText(I18n.T("Reorder Pages..."),
                "New page order (PDF has " + count +
                " page(s)). Example: 3,1,2,4- . Pages may repeat or be omitted.",
                string.Empty);
            if (expr == null) return;
            string output = PickSavePdf(
                "Save reordered PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_reordered.pdf");
            if (output == null) return;
            RunPageJob("Reordering pages...",
                token => PdfEngine.ReorderPages(input, output, expr, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Reorder complete. Open it once to verify before sending.",
                "Reorder did not complete.");
        }

        async void PickMetadata()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to edit metadata of");
            if (input == null) return;
            PdfEngine.PdfMetadata meta = await Task.Run(
                () => PdfEngine.ReadMetadata(input));
            if (meta.Error != null)
            {
                _output.Text = "ERROR: " + meta.Error;
                _status.Text = I18n.T("Could not open that PDF.");
                return;
            }
            string title = PromptText(I18n.T("Edit Metadata..."),
                "Title:", meta.Title);
            if (title == null) return;
            string author = PromptText(I18n.T("Edit Metadata..."),
                "Author:", meta.Author);
            if (author == null) return;
            string subject = PromptText(I18n.T("Edit Metadata..."),
                "Subject:", meta.Subject);
            if (subject == null) return;
            string keywords = PromptText(I18n.T("Edit Metadata..."),
                "Keywords:", meta.Keywords);
            if (keywords == null) return;
            string output = PickSavePdf(
                "Save PDF with new metadata (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_metadata.pdf");
            if (output == null) return;
            PdfEngine.PdfMetadata edited = new PdfEngine.PdfMetadata
            {
                Title = title,
                Author = author,
                Subject = subject,
                Keywords = keywords
            };
            RunPageJob("Saving metadata...",
                token => PdfEngine.EditMetadata(input, output, edited, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Metadata saved. Open it once to verify before sending.",
                "Metadata edit did not complete.");
        }

        // ---- Phase B: protect/unlock, watermark, page numbers, compress ----

        string PromptPassword(string title, string prompt)
        {
            using (Form form = new Form())
            {
                Palette p = ThemeManager.Current;
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ClientSize = new System.Drawing.Size(
                    Draw.SI(430), Draw.SI(150));
                form.BackColor = p.WindowBg;
                form.ForeColor = p.TextPrimary;
                Label lbl = new Label
                {
                    Text = prompt,
                    Left = Draw.SI(14), Top = Draw.SI(14),
                    Width = Draw.SI(402), AutoSize = true,
                    ForeColor = p.TextPrimary,
                    Font = Typography.Get(9.5f, Typography.Weight.Semibold)
                };
                TextBox tb = new TextBox
                {
                    Left = Draw.SI(14), Top = Draw.SI(58),
                    Width = Draw.SI(402),
                    UseSystemPasswordChar = true,
                    BackColor = p.ControlFill, ForeColor = p.TextPrimary,
                    Font = Typography.Get(10f, Typography.Weight.Regular)
                };
                FluentButton ok = new FluentButton
                {
                    Text = I18n.T("OK"), DialogResult = DialogResult.OK,
                    Left = Draw.SI(236), Top = Draw.SI(100),
                    Width = Draw.SI(88), Height = Draw.SI(32)
                };
                FluentButton cancel = new FluentButton
                {
                    Text = I18n.T("Cancel"), DialogResult = DialogResult.Cancel,
                    Left = Draw.SI(332), Top = Draw.SI(100),
                    Width = Draw.SI(84), Height = Draw.SI(32)
                };
                ok.ApplyTheme(p);
                cancel.ApplyTheme(p);
                form.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                return form.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
            }
        }

        // Protect dialog: passwords (masked, with confirmation) and
        // permission checkboxes. Returns null if cancelled/invalid.
        PdfEngine.ProtectOptions PromptProtect()
        {
            using (Form form = new Form())
            {
                Palette p = ThemeManager.Current;
                form.Text = I18n.T("Protect PDF...");
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ClientSize = new System.Drawing.Size(
                    Draw.SI(460), Draw.SI(380));
                form.BackColor = p.WindowBg;
                form.ForeColor = p.TextPrimary;
                Func<string, int, Label> label = delegate(string text, int top)
                {
                    return new Label
                    {
                        Text = text, Left = Draw.SI(14), Top = Draw.SI(top),
                        Width = Draw.SI(432), AutoSize = true,
                        ForeColor = p.TextPrimary,
                        Font = Typography.Get(9.5f, Typography.Weight.Semibold)
                    };
                };
                Func<int, TextBox> passwordBox = delegate(int top)
                {
                    return new TextBox
                    {
                        Left = Draw.SI(14), Top = Draw.SI(top),
                        Width = Draw.SI(432), UseSystemPasswordChar = true,
                        BackColor = p.ControlFill, ForeColor = p.TextPrimary,
                        Font = Typography.Get(10f, Typography.Weight.Regular)
                    };
                };
                Func<string, int, bool, CheckBox> check =
                    delegate(string text, int top, bool value)
                {
                    return new CheckBox
                    {
                        Text = text, Left = Draw.SI(14), Top = Draw.SI(top),
                        Width = Draw.SI(432), Checked = value,
                        ForeColor = p.TextPrimary,
                        Font = Typography.Get(9.5f, Typography.Weight.Regular)
                    };
                };
                TextBox userPw = passwordBox(38);
                TextBox userPw2 = passwordBox(92);
                TextBox ownerPw = passwordBox(146);
                CheckBox permitPrint = check(
                    I18n.T("Allow printing"), 182, true);
                CheckBox permitCopy = check(
                    I18n.T("Allow copying text/images"), 208, true);
                CheckBox permitModify = check(
                    I18n.T("Allow modifying the document"), 234, false);
                CheckBox permitAnnotate = check(
                    I18n.T("Allow annotations and form filling"), 260, false);
                FluentButton ok = new FluentButton
                {
                    Text = I18n.T("OK"), DialogResult = DialogResult.OK,
                    Left = Draw.SI(266), Top = Draw.SI(330),
                    Width = Draw.SI(88), Height = Draw.SI(32)
                };
                FluentButton cancel = new FluentButton
                {
                    Text = I18n.T("Cancel"), DialogResult = DialogResult.Cancel,
                    Left = Draw.SI(362), Top = Draw.SI(330),
                    Width = Draw.SI(84), Height = Draw.SI(32)
                };
                ok.ApplyTheme(p);
                cancel.ApplyTheme(p);
                form.Controls.AddRange(new Control[]
                {
                    label(I18n.T("Open password (leave empty for none):"), 14),
                    userPw,
                    label(I18n.T("Confirm open password:"), 68), userPw2,
                    label(I18n.T("Owner password (leave empty for none):"), 122),
                    ownerPw, permitPrint, permitCopy, permitModify,
                    permitAnnotate,
                    label(I18n.T("Encryption: AES-256. Passwords are never stored or logged."), 292),
                    ok, cancel
                });
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                if (form.ShowDialog(this) != DialogResult.OK) return null;
                if (userPw.Text != userPw2.Text)
                {
                    _status.Text = I18n.T(
                        "Open password and confirmation do not match.");
                    return null;
                }
                if (userPw.Text.Length == 0 && ownerPw.Text.Length == 0)
                {
                    _status.Text = I18n.T(
                        "Set an open password and/or an owner password.");
                    return null;
                }
                return new PdfEngine.ProtectOptions
                {
                    UserPassword = userPw.Text,
                    OwnerPassword = ownerPw.Text,
                    PermitPrint = permitPrint.Checked,
                    PermitCopy = permitCopy.Checked,
                    PermitModify = permitModify.Checked,
                    PermitAnnotate = permitAnnotate.Checked
                };
            }
        }

        async void PickProtect()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to protect");
            if (input == null) return;
            PdfEngine.ProtectOptions options = PromptProtect();
            if (options == null) return;
            string output = PickSavePdf(
                "Save protected PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_protected.pdf");
            if (output == null) return;
            RunPageJob("Protecting PDF...",
                token => PdfEngine.ProtectPdf(input, output, options, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Protection complete. Test the password in a reader before sending.",
                "Protection did not complete.");
        }

        async void PickUnlock()
        {
            if (_busy) return;
            string input = PickSinglePdf(
                "Select a protected PDF you can open");
            if (input == null) return;
            string password = PromptPassword(I18n.T("Unlock PDF..."),
                I18n.T("Password that opens this PDF:"));
            if (password == null) return;
            string output = PickSavePdf(
                "Save unprotected copy (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_unlocked.pdf");
            if (output == null) return;
            RunPageJob("Removing password protection...",
                token => PdfEngine.UnlockPdf(input, output, password, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Unlock complete. The copy opens without a password.",
                "Unlock did not complete.");
        }

        async void PickWatermark()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to watermark");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string text = PromptText(I18n.T("Watermark..."),
                "Watermark text (drawn diagonally, semi-transparent):",
                "CONFIDENTIAL");
            if (text == null || text.Trim().Length == 0) return;
            string expr = PromptText(I18n.T("Watermark..."),
                "Pages (PDF has " + count +
                " page(s)). Example: 1-3,5. Leave empty for all pages.",
                string.Empty);
            if (expr == null) return;
            string output = PickSavePdf(
                "Save watermarked PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_watermark.pdf");
            if (output == null) return;
            RunPageJob("Adding watermark...",
                token => PdfEngine.AddWatermark(input, output, text, expr,
                    token, line => PanelUi.AppendLog(_output, line)),
                "Watermark complete. Open it once to verify before sending.",
                "Watermark did not complete.");
        }

        async void PickPageNumbers()
        {
            if (_busy) return;
            string input = PickSinglePdf(
                "Select a PDF to add page numbers to");
            if (input == null) return;
            string footer = PromptText(I18n.T("Page Numbers..."),
                "Footer text. Placeholders: {page} and {pages}.",
                "Page {page} of {pages}");
            if (footer == null) return;
            string header = PromptText(I18n.T("Page Numbers..."),
                "Header text (centered at top). Leave empty for none.",
                string.Empty);
            if (header == null) return;
            string position = PromptText(I18n.T("Page Numbers..."),
                "Footer position: bottom-center, bottom-left, bottom-right, " +
                "top-center, top-left or top-right.",
                "bottom-center");
            if (position == null) return;
            string output = PickSavePdf(
                "Save stamped PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_numbered.pdf");
            if (output == null) return;
            RunPageJob("Adding page numbers...",
                token => PdfEngine.AddPageNumbers(input, output, footer,
                    header, position, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Page numbers complete. Open it once to verify before sending.",
                "Page numbers did not complete.");
        }

        async void PickCompress()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to compress");
            if (input == null) return;
            string levelText = PromptText(I18n.T("Compress PDF..."),
                "Intensity: 1 = Balanced, 2 = Strong, 3 = Maximum " +
                "(smallest, grayscale images). Embedded JPEG images are " +
                "downscaled and re-encoded.",
                "3");
            if (levelText == null) return;
            int intensity;
            if (!int.TryParse(levelText.Trim(), out intensity) ||
                intensity < 1 || intensity > 3)
            {
                _status.Text = I18n.T("Intensity must be 1, 2 or 3.");
                return;
            }
            string targetText = PromptText(I18n.T("Compress PDF..."),
                "Optional target size in KB (example: 400). " +
                "Leave empty for no target; stronger settings are " +
                "retried until near the target.",
                string.Empty);
            if (targetText == null) return;
            long targetBytes = 0;
            if (targetText.Trim().Length > 0)
            {
                long targetKb;
                if (!long.TryParse(targetText.Trim(), out targetKb) ||
                    targetKb <= 0)
                {
                    _status.Text = I18n.T("Target size must be a positive number of KB.");
                    return;
                }
                targetBytes = targetKb * 1024;
            }
            string output = PickSavePdf(
                "Save compressed PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_compressed.pdf");
            if (output == null) return;
            _cts = new CancellationTokenSource();
            SetBusy(true, "Compressing PDF...");
            try
            {
                CancellationToken token = _cts.Token;
                PdfEngine.CompressResult result = await Task.Run(
                    () => PdfEngine.CompressPdf(input, output, intensity,
                        targetBytes, token,
                        line => PanelUi.AppendLog(_output, line)));
                if (result.Error != null)
                {
                    _output.Text = "ERROR: " + result.Error;
                    _status.Text = I18n.T("Compression did not complete.");
                }
                else
                {
                    double saved = result.BeforeBytes > 0
                        ? 100.0 * (result.BeforeBytes - result.AfterBytes) /
                          result.BeforeBytes
                        : 0;
                    _output.Text = "Compressed: " + result.OutputPath +
                        "\r\nSize: " + FormatKb(result.BeforeBytes) +
                        " -> " + FormatKb(result.AfterBytes) +
                        " (" + saved.ToString("0.0",
                            System.Globalization.CultureInfo.InvariantCulture) +
                        "% saved)" +
                        "\r\nPages: " + result.Pages +
                        " (verified by reopening the output)" +
                        "\r\nImages recompressed: " +
                        result.ImagesRecompressed +
                        "; skipped (left untouched): " +
                        result.ImagesSkipped +
                        (result.Note != null
                            ? "\r\nNote: " + result.Note : string.Empty);
                    _status.Text = I18n.T(
                        "Compression complete. Open it once to verify before sending.");
                }
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T("Compression failed.");
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        static string FormatKb(long bytes)
        {
            return (bytes / 1024.0).ToString("0",
                System.Globalization.CultureInfo.InvariantCulture) + " KB";
        }

        // ---- Writing / annotation tools ----

        bool ParsePageNumber(string text, out int page)
        {
            page = 0;
            if (!int.TryParse((text ?? string.Empty).Trim(), out page) ||
                page < 1)
            {
                _status.Text = I18n.T("Enter a valid page number.");
                return false;
            }
            return true;
        }

        async void PickAddText()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to write text into");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string pageText = PromptText(I18n.T("Add Text..."),
                "Page number (PDF has " + count + " page(s)):", "1");
            if (pageText == null) return;
            int page;
            if (!ParsePageNumber(pageText, out page)) return;
            string text = PromptText(I18n.T("Add Text..."),
                "Text to write (Vietnamese supported):", string.Empty);
            if (text == null || text.Trim().Length == 0) return;
            string position = PromptText(I18n.T("Add Text..."),
                "Position: top-left, top-center, top-right, middle-center, " +
                "bottom-left, bottom-center or bottom-right.",
                "bottom-right");
            if (position == null) return;
            string sizeText = PromptText(I18n.T("Add Text..."),
                "Font size (6-72):", "14");
            if (sizeText == null) return;
            double fontSize;
            if (!double.TryParse(sizeText.Trim(), out fontSize))
                fontSize = 14;
            string color = PromptText(I18n.T("Add Text..."),
                "Color: black, red, blue, green or orange.", "black");
            if (color == null) return;
            string output = PickSavePdf(
                "Save PDF with text (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_text.pdf");
            if (output == null) return;
            RunPageJob("Writing text...",
                token => PdfEngine.AddTextBox(input, output, page, text,
                    position, fontSize, color, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Text written. Open it once to verify before sending.",
                "Writing text did not complete.");
        }

        async void PickHighlight()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to highlight an area in");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string pageText = PromptText(I18n.T("Highlight Area..."),
                "Page number (PDF has " + count + " page(s)):", "1");
            if (pageText == null) return;
            int page;
            if (!ParsePageNumber(pageText, out page)) return;
            string mode = PromptText(I18n.T("Highlight Area..."),
                "Mode: highlight, underline or strikethrough. " +
                "This marks an area; it does not select underlying text.",
                "highlight");
            if (mode == null) return;
            string area = PromptText(I18n.T("Highlight Area..."),
                "Area as fractions of the page: x,y,width,height " +
                "(0-1, from top-left). Example: 0.1,0.2,0.8,0.05",
                "0.1,0.2,0.8,0.05");
            if (area == null) return;
            string[] parts = area.Split(',');
            double[] values = new double[4];
            bool ok = parts.Length == 4;
            for (int i = 0; ok && i < 4; i++)
                ok = double.TryParse(parts[i].Trim(),
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out values[i]);
            if (!ok)
            {
                _status.Text = I18n.T(
                    "Area must be four numbers such as 0.1,0.2,0.8,0.05.");
                return;
            }
            string color = PromptText(I18n.T("Highlight Area..."),
                "Color: yellow, red, blue, green or orange.", "yellow");
            if (color == null) return;
            string output = PickSavePdf(
                "Save marked PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_marked.pdf");
            if (output == null) return;
            RunPageJob("Marking area...",
                token => PdfEngine.HighlightArea(input, output, page, mode,
                    values[0], values[1], values[2], values[3], color, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Area marked. Open it once to verify before sending.",
                "Marking did not complete.");
        }

        async void PickShape()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to draw on");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string pageText = PromptText(I18n.T("Draw Shape..."),
                "Page number (PDF has " + count + " page(s)):", "1");
            if (pageText == null) return;
            int page;
            if (!ParsePageNumber(pageText, out page)) return;
            string shape = PromptText(I18n.T("Draw Shape..."),
                "Shape: rectangle, ellipse, line, arrow, check or cross.",
                "rectangle");
            if (shape == null) return;
            string position = PromptText(I18n.T("Draw Shape..."),
                "Position: top-left, top-center, top-right, middle-center, " +
                "bottom-left, bottom-center or bottom-right.",
                "bottom-right");
            if (position == null) return;
            string sizeText = PromptText(I18n.T("Draw Shape..."),
                "Size (width in points, 10-400):", "120");
            if (sizeText == null) return;
            double size;
            if (!double.TryParse(sizeText.Trim(), out size)) size = 120;
            string color = PromptText(I18n.T("Draw Shape..."),
                "Color: black, red, blue, green or orange.", "red");
            if (color == null) return;
            string output = PickSavePdf(
                "Save PDF with shape (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_shape.pdf");
            if (output == null) return;
            RunPageJob("Drawing shape...",
                token => PdfEngine.DrawShape(input, output, page, shape,
                    position, size, color, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Shape drawn. Open it once to verify before sending.",
                "Drawing did not complete.");
        }

        async void PickStickyNote()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to add a note to");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string pageText = PromptText(I18n.T("Sticky Note..."),
                "Page number (PDF has " + count + " page(s)):", "1");
            if (pageText == null) return;
            int page;
            if (!ParsePageNumber(pageText, out page)) return;
            string title = PromptText(I18n.T("Sticky Note..."),
                "Note title:", "Note");
            if (title == null) return;
            string contents = PromptText(I18n.T("Sticky Note..."),
                "Note text:", string.Empty);
            if (contents == null || contents.Trim().Length == 0) return;
            string position = PromptText(I18n.T("Sticky Note..."),
                "Position: top-left, top-right, bottom-left or bottom-right.",
                "top-right");
            if (position == null) return;
            string output = PickSavePdf(
                "Save PDF with note (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_note.pdf");
            if (output == null) return;
            RunPageJob("Adding note...",
                token => PdfEngine.AddStickyNote(input, output, page, title,
                    contents, position, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Note added. Open it once to verify before sending.",
                "Adding note did not complete.");
        }

        async void PickSignature()
        {
            if (_busy) return;
            string input = PickSinglePdf("Select a PDF to stamp a signature on");
            if (input == null) return;
            int count = await PageCountOrReport(input);
            if (count < 0) return;
            string imagePath;
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg|All files (*.*)|*.*",
                Title = "Select a signature image (PNG with transparency works best)"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                imagePath = ofd.FileName;
            }
            string pageText = PromptText(I18n.T("Signature Stamp..."),
                "Page number (PDF has " + count + " page(s)):", "1");
            if (pageText == null) return;
            int page;
            if (!ParsePageNumber(pageText, out page)) return;
            string position = PromptText(I18n.T("Signature Stamp..."),
                "Position: top-left, top-center, top-right, middle-center, " +
                "bottom-left, bottom-center or bottom-right.",
                "bottom-right");
            if (position == null) return;
            string widthText = PromptText(I18n.T("Signature Stamp..."),
                "Width in points (30-500; 72 points = 1 inch):", "180");
            if (widthText == null) return;
            double width;
            if (!double.TryParse(widthText.Trim(), out width)) width = 180;
            string output = PickSavePdf(
                "Save signed PDF (existing files are never overwritten)",
                Path.GetFileNameWithoutExtension(input) + "_signed.pdf");
            if (output == null) return;
            RunPageJob("Stamping signature...",
                token => PdfEngine.StampImage(input, output, page, imagePath,
                    position, width, token,
                    line => PanelUi.AppendLog(_output, line)),
                "Signature stamped. Open it once to verify before sending.",
                "Stamping did not complete.");
        }

        // Drag-and-drop: PDFs merge (2+) or inspect (1); images join the queue.
        void WireDragDrop(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += delegate(object sender, DragEventArgs e)
            {
                e.Effect = !_busy && e.Data.GetDataPresent(DataFormats.FileDrop)
                    ? DragDropEffects.Copy : DragDropEffects.None;
            };
            control.DragDrop += delegate(object sender, DragEventArgs e)
            {
                if (_busy) return;
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                List<string> pdfs = new List<string>();
                int images = 0;
                foreach (string file in files)
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext == ".pdf") pdfs.Add(file);
                    else if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" ||
                             ext == ".bmp" || ext == ".gif" || ext == ".tif" ||
                             ext == ".tiff")
                    {
                        _imageQueue.Add(file);
                        images++;
                    }
                }
                if (images > 0)
                {
                    RefreshImageList();
                    _status.Text = _imageQueue.Count +
                        " image(s) queued for the PDF.";
                }
                if (pdfs.Count >= 2) MergeFiles(pdfs);
                else if (pdfs.Count == 1 && images == 0) ShowPdfInfo(pdfs[0]);
            };
        }

        async void ShowPdfInfo(string path)
        {
            if (_busy) return;
            SetBusy(true, "Reading PDF info...");
            try
            {
                PdfToolsHelper.PdfInfo info = await Task.Run(
                    () => PdfToolsHelper.ReadInfo(path));
                _output.Text = info.Describe();
                _status.Text = info.Error != null
                    ? "Could not read that PDF."
                    : "PDF info read (file unchanged).";
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T("PDF info failed.");
            }
            finally { SetBusy(false, null); }
        }

        async void MergeFiles(List<string> inputs)
        {
            if (_busy || inputs.Count < 2) return;
            string outputPath = PickSavePdf(
                "Save merged PDF (existing files are never overwritten)",
                "merged.pdf");
            if (outputPath == null) return;
            List<string> queue = new List<string>(inputs);
            _cts = new CancellationTokenSource();
            SetBusy(true, "Merging PDFs...");
            try
            {
                CancellationToken token = _cts.Token;
                PdfEngine.MergeResult result = await Task.Run(
                    () => PdfEngine.MergePdfs(queue, outputPath, token,
                        line => PanelUi.AppendLog(_output, line)));
                if (result.Error != null)
                {
                    _output.Text = "ERROR: " + result.Error;
                    _status.Text = I18n.T("Merge did not complete.");
                }
                else
                {
                    _output.Text = "Merged: " + result.OutputPath + "\r\n" +
                        "Input files: " + result.InputFiles + "\r\n" +
                        "Pages: " + result.Pages +
                        " (verified by reopening the output)";
                    _status.Text = I18n.T(
                        "Merge complete. Open it once to verify before sending.");
                }
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = I18n.T("Merge failed.");
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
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
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
