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
    /// Split/rotate/reorder/password/metadata-edit/PDF-compression are
    /// not offered yet and are labelled as such in the UI.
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
            TableLayoutPanel root = PanelUi.Rows(42, 42, 0, 30);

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
                "- PDF Info: version, page estimate, encryption flag, metadata.\r\n" +
                "- Images to PDF: one image per A4 page; JPEG embedded losslessly.\r\n" +
                "- Extract JPEG images embedded in a PDF, byte-for-byte.\r\n\r\n" +
                "Not offered yet: split, rotate/reorder pages, password\r\n" +
                "protect/remove, edit metadata, compress PDF. Originals are\r\n" +
                "never modified and existing files are never overwritten."));
            split.Controls.Add(_output, 1, 0);
            root.Controls.Add(split, 0, 2);

            _status = PanelUi.Label(I18n.T("Ready. Originals are never modified or overwritten."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 3);
            Controls.Add(root);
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
