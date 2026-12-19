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
    /// Page tools (extract/split/delete/rotate/reorder/metadata) also use
    /// PdfEngine. Password/permissions, watermark/page numbers and PDF
    /// compression are not offered yet and are labelled as such in the UI.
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
            TableLayoutPanel root = PanelUi.Rows(42, 42, 42, 0, 30);

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            _infoBtn = PanelUi.Button(I18n.T("PDF Info..."), 150, ButtonKind.Primary, PickPdfInfo);
            _extractBtn = PanelUi.Button(I18n.T("Extract JPEG Images from PDF..."), 300,
                ButtonKind.Standard, PickExtract);
            _mergeBtn = PanelUi.Button(I18n.T("Merge PDFs..."), 170,
                ButtonKind.Primary, PickMerge);
            Hover(_infoBtn,
                "What it does: reads a PDF's version, page count estimate, encryption flag and metadata (title/author/dates) without changing the file.\n" +
                "Caution: modern PDFs can hide this data in compressed object streams, so results are best-effort and labelled as an estimate. Scan is capped at 64 MiB.",
                "Đọc phiên bản, số trang ước tính, cờ mã hóa và metadata của PDF mà không sửa tệp. PDF hiện đại có thể giấu dữ liệu trong object stream nén nên kết quả là ước tính.");
            Hover(_extractBtn,
                "What it does: saves the JPEG photos embedded inside a PDF as .jpg files, byte-for-byte (no quality loss).\n" +
                "Caution: only JPEG (DCTDecode) images can be extracted without a PDF library; other image types are reported, not faked. Encrypted PDFs are refused. Existing files are never overwritten.",
                "Lưu ảnh JPEG nhúng trong PDF thành tệp .jpg nguyên bản, không mất chất lượng. Chỉ hỗ trợ JPEG (DCTDecode); PDF mã hóa sẽ bị từ chối. Không ghi đè tệp cũ.");
            Hover(_mergeBtn,
                "What it does: merges two or more PDF files into one new PDF, in the order selected.\n" +
                "Caution: originals are never modified and an existing file is never overwritten. " +
                "PDFs that need a password to open cannot be merged yet.",
                "Gộp hai hoặc nhiều tệp PDF thành một PDF mới, theo thứ tự đã chọn. " +
                "Tệp gốc không bị sửa và không ghi đè tệp đã có. PDF cần mật khẩu để mở chưa gộp được.");
            bar1.Controls.AddRange(new Control[] { _infoBtn, _extractBtn, _mergeBtn });
            root.Controls.Add(bar1, 0, 0);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            _addImagesBtn = PanelUi.Button(I18n.T("Add Images..."), 160, ButtonKind.Standard, AddImages);
            _removeImageBtn = PanelUi.Button(I18n.T("Remove Selected"), 180, ButtonKind.Standard, RemoveSelected);
            _clearImagesBtn = PanelUi.Button(I18n.T("Clear List"), 130, ButtonKind.Standard, ClearImages);
            _makePdfBtn = PanelUi.Button(I18n.T("Create PDF from Images..."), 260,
                ButtonKind.Primary, CreatePdf);
            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 110, ButtonKind.Standard, CancelWork);
            _cancelBtn.Enabled = false;
            Hover(_addImagesBtn,
                "What it does: adds JPG/PNG/BMP/GIF/TIFF images to the list below, in order. Each image becomes one PDF page.\n" +
                "Caution: WebP is not supported (Windows System.Drawing has no WebP codec).",
                "Thêm ảnh JPG/PNG/BMP/GIF/TIFF vào danh sách; mỗi ảnh là một trang PDF. Không hỗ trợ WebP.");
            Hover(_makePdfBtn,
                "What it does: creates a new PDF, one image per page (A4, aspect kept). JPEGs are embedded losslessly; PNG/BMP/GIF/TIFF are converted to JPEG quality 90 on white, so transparency is flattened.\n" +
                "Caps: max 200 images, 64 MiB per image, 256 MiB total; over-cap images are skipped and listed. Animated/multi-page images contribute their first frame only. The output is a new file - never overwritten.",
                "Tạo PDF mới, mỗi ảnh một trang A4. Giới hạn: tối đa 200 ảnh, 64 MiB/ảnh, 256 MiB tổng; ảnh động/nhiều trang chỉ lấy khung đầu. Không bao giờ ghi đè tệp cũ.");
            bar2.Controls.AddRange(new Control[]
                { _addImagesBtn, _removeImageBtn, _clearImagesBtn, _makePdfBtn, _cancelBtn });
            root.Controls.Add(bar2, 0, 1);

            FlowLayoutPanel bar3 = PanelUi.Toolbar();
            _extractPagesBtn = PanelUi.Button(I18n.T("Extract Pages..."), 170,
                ButtonKind.Standard, PickExtractPages);
            _splitBtn = PanelUi.Button(I18n.T("Split PDF..."), 150,
                ButtonKind.Standard, PickSplit);
            _deletePagesBtn = PanelUi.Button(I18n.T("Delete Pages..."), 170,
                ButtonKind.Standard, PickDeletePages);
            _rotateBtn = PanelUi.Button(I18n.T("Rotate Pages..."), 170,
                ButtonKind.Standard, PickRotate);
            _reorderBtn = PanelUi.Button(I18n.T("Reorder Pages..."), 180,
                ButtonKind.Standard, PickReorder);
            _metadataBtn = PanelUi.Button(I18n.T("Edit Metadata..."), 180,
                ButtonKind.Standard, PickMetadata);
            Hover(_extractPagesBtn,
                "What it does: saves selected pages (such as 1-3,5,8-) into one new PDF.\n" +
                "Caution: the original is never modified and existing files are never overwritten. PDFs that need a password to open cannot be processed yet.",
                "Lưu các trang đã chọn (ví dụ 1-3,5,8-) thành một PDF mới. Tệp gốc không bị sửa, không ghi đè tệp đã có. PDF cần mật khẩu chưa xử lý được.");
            Hover(_splitBtn,
                "What it does: splits a PDF into several files, one per range (such as 1-3,4-6), or one file per page when the range is left empty.\n" +
                "Caution: the original is never modified and existing files are never overwritten.",
                "Tách PDF thành nhiều tệp, mỗi khoảng trang một tệp (ví dụ 1-3,4-6), hoặc mỗi trang một tệp nếu để trống. Tệp gốc không bị sửa, không ghi đè tệp đã có.");
            Hover(_deletePagesBtn,
                "What it does: saves a copy of the PDF without the selected pages (such as 2,5-7).\n" +
                "Caution: the original is kept unchanged; at least one page must remain.",
                "Lưu bản sao PDF đã bỏ các trang đã chọn (ví dụ 2,5-7). Tệp gốc giữ nguyên; phải còn ít nhất một trang.");
            Hover(_rotateBtn,
                "What it does: rotates selected pages (or all pages) by 90, 180 or 270 degrees clockwise and saves a new PDF.\n" +
                "Caution: the original is never modified.",
                "Xoay các trang đã chọn (hoặc mọi trang) 90, 180 hoặc 270 độ theo chiều kim đồng hồ và lưu PDF mới. Tệp gốc không bị sửa.");
            Hover(_reorderBtn,
                "What it does: saves the pages in a new order (such as 3,1,2,4-). Pages may repeat or be omitted.\n" +
                "Caution: the original is never modified.",
                "Lưu các trang theo thứ tự mới (ví dụ 3,1,2,4-). Trang có thể lặp lại hoặc bỏ qua. Tệp gốc không bị sửa.");
            Hover(_metadataBtn,
                "What it does: edits title, author, subject and keywords and saves a new PDF.\n" +
                "Caution: the original is never modified.",
                "Sửa tiêu đề, tác giả, chủ đề và từ khóa rồi lưu PDF mới. Tệp gốc không bị sửa.");
            bar3.Controls.AddRange(new Control[]
                { _extractPagesBtn, _splitBtn, _deletePagesBtn,
                  _rotateBtn, _reorderBtn, _metadataBtn });
            root.Controls.Add(bar3, 0, 2);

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
                "- PDF Info: version, page estimate, encryption flag, metadata.\r\n" +
                "- Images to PDF: one image per A4 page; JPEG embedded losslessly.\r\n" +
                "- Extract JPEG images embedded in a PDF, byte-for-byte.\r\n" +
                "- Drag and drop: 2+ PDFs merge, 1 PDF shows info, images queue.\r\n\r\n" +
                "Not offered yet: password protect/remove, watermark/page\r\n" +
                "numbers, compress PDF. Originals are never modified and\r\n" +
                "existing files are never overwritten."));
            split.Controls.Add(_output, 1, 0);
            root.Controls.Add(split, 0, 3);

            _status = PanelUi.Label(I18n.T("Ready. Originals are never modified or overwritten."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 4);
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
