using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// PDF Tools sub-tab (Utilities, v1.0.3 Preview).
    /// Dependency-free subset (PdfToolsHelper): PDF info, images-to-PDF,
    /// extract embedded JPEG images.
    /// Library subset (PdfLibraryHelper, PDFsharp-GDI 6.2.4 MIT pinned -
    /// see docs/PDF_LIBRARY_DECISION.md): merge, extract pages, split
    /// every page, rotate, reorder, compress, password protect/remove.
    /// Originals are never modified or overwritten; every operation
    /// writes a new file (numbered copy if the name exists).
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
        FluentButton _cancelBtn;
        FluentButton _mergeBtn;
        FluentButton _extractPagesBtn;
        FluentButton _splitBtn;
        FluentButton _reorderBtn;
        FluentButton _rotateBtn;
        FluentButton _compressBtn;
        FluentButton _protectBtn;
        FluentButton _removePasswordBtn;
        TextBox _pagesBox;
        ComboBox _rotateBox;
        ComboBox _compressBox;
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
            TableLayoutPanel root = PanelUi.Rows(42, 42, 42, 42, 42, 0, 30);

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            _infoBtn = PanelUi.Button("PDF Info...", 150, ButtonKind.Primary, PickPdfInfo);
            _extractBtn = PanelUi.Button("Extract JPEG Images from PDF...", 300,
                ButtonKind.Standard, PickExtract);
            Hover(_infoBtn,
                "What it does: reads a PDF's version, page count estimate, encryption flag and metadata (title/author/dates) without changing the file.\n" +
                "Caution: modern PDFs can hide this data in compressed object streams, so results are best-effort and labelled as an estimate. Scan is capped at 64 MiB.",
                "Đọc phiên bản, số trang ước tính, cờ mã hóa và metadata của PDF mà không sửa tệp. PDF hiện đại có thể giấu dữ liệu trong object stream nén nên kết quả là ước tính.");
            Hover(_extractBtn,
                "What it does: saves the JPEG photos embedded inside a PDF as .jpg files, byte-for-byte (no quality loss).\n" +
                "Caution: only JPEG (DCTDecode) images can be extracted without a PDF library; other image types are reported, not faked. Encrypted PDFs are refused. Existing files are never overwritten.",
                "Lưu ảnh JPEG nhúng trong PDF thành tệp .jpg nguyên bản, không mất chất lượng. Chỉ hỗ trợ JPEG (DCTDecode); PDF mã hóa sẽ bị từ chối. Không ghi đè tệp cũ.");
            bar1.Controls.AddRange(new Control[] { _infoBtn, _extractBtn });
            root.Controls.Add(bar1, 0, 0);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            _addImagesBtn = PanelUi.Button("Add Images...", 160, ButtonKind.Standard, AddImages);
            _removeImageBtn = PanelUi.Button("Remove Selected", 180, ButtonKind.Standard, RemoveSelected);
            _clearImagesBtn = PanelUi.Button("Clear List", 130, ButtonKind.Standard, ClearImages);
            _makePdfBtn = PanelUi.Button("Create PDF from Images...", 260,
                ButtonKind.Primary, CreatePdf);
            _cancelBtn = PanelUi.Button("Cancel", 110, ButtonKind.Standard, CancelWork);
            _cancelBtn.Enabled = false;
            Hover(_addImagesBtn,
                "What it does: adds JPG/PNG/BMP/GIF/TIFF images to the list below, in order. Each image becomes one PDF page.\n" +
                "Caution: WebP is not supported (Windows System.Drawing has no WebP codec).",
                "Thêm ảnh JPG/PNG/BMP/GIF/TIFF vào danh sách; mỗi ảnh là một trang PDF. Không hỗ trợ WebP.");
            Hover(_makePdfBtn,
                "What it does: creates a new PDF, one image per page (A4, aspect kept). JPEGs are embedded losslessly; PNG/BMP/GIF/TIFF are converted to JPEG quality 90 on white, so transparency is flattened.\n" +
                "Caution: the output is a new file - an existing file is never overwritten (a numbered copy is created instead).",
                "Tạo PDF mới, mỗi ảnh một trang A4. JPEG nhúng nguyên bản; định dạng khác chuyển thành JPEG chất lượng 90 nền trắng. Không bao giờ ghi đè tệp cũ.");
            bar2.Controls.AddRange(new Control[]
                { _addImagesBtn, _removeImageBtn, _clearImagesBtn, _makePdfBtn, _cancelBtn });
            root.Controls.Add(bar2, 0, 1);

            FlowLayoutPanel bar3 = PanelUi.Toolbar();
            _mergeBtn = PanelUi.Button("Merge PDFs...", 150, ButtonKind.Primary, MergePdfs);
            _extractPagesBtn = PanelUi.Button("Extract Pages...", 170,
                ButtonKind.Standard, ExtractPages);
            _splitBtn = PanelUi.Button("Split Every Page...", 190,
                ButtonKind.Standard, SplitEveryPage);
            _reorderBtn = PanelUi.Button("Reorder Pages...", 180,
                ButtonKind.Standard, ReorderPages);
            Hover(_mergeBtn,
                "What it does: joins two or more PDFs into one new PDF, in the order you select them.\n" +
                "Caution: password-protected PDFs must have their password removed first. Originals are never changed or overwritten.",
                "Ghép hai hay nhiều PDF thành một PDF mới theo thứ tự bạn chọn. PDF có mật khẩu phải gỡ mật khẩu trước. Tệp gốc không bao giờ bị sửa hay ghi đè.");
            Hover(_extractPagesBtn,
                "What it does: copies only the pages typed in the Pages box (for example 1-3, 5) into a new PDF. Page numbers start at 1.\n" +
                "Caution: type the pages first, then click. The original PDF is unchanged.",
                "Chỉ sao chép các trang ghi trong ô Pages (ví dụ 1-3, 5) sang PDF mới. Số trang bắt đầu từ 1. Hãy nhập trang trước rồi mới bấm. Tệp gốc không đổi.");
            Hover(_splitBtn,
                "What it does: saves every page of one PDF as its own PDF file in a folder you choose (name_page1.pdf, name_page2.pdf, ...).\n" +
                "Caution: existing files are never overwritten - a numbered copy is created instead.",
                "Lưu mỗi trang của một PDF thành một tệp PDF riêng trong thư mục bạn chọn. Không bao giờ ghi đè tệp cũ.");
            Hover(_reorderBtn,
                "What it does: writes a new PDF with pages in the order typed in the Pages box (for example 3,1,2). Every page must be listed exactly once, so no page can be lost by a typo.\n" +
                "Caution: to keep only some pages, use Extract Pages instead.",
                "Tạo PDF mới với thứ tự trang ghi trong ô Pages (ví dụ 3,1,2). Mỗi trang phải ghi đúng một lần để không mất trang. Muốn giữ một số trang thì dùng Extract Pages.");
            bar3.Controls.AddRange(new Control[]
                { _mergeBtn, _extractPagesBtn, _splitBtn, _reorderBtn });
            root.Controls.Add(bar3, 0, 2);

            FlowLayoutPanel bar4 = PanelUi.Toolbar();
            _rotateBtn = PanelUi.Button("Rotate Pages...", 170,
                ButtonKind.Standard, RotatePages);
            _compressBtn = PanelUi.Button("Compress PDF...", 180,
                ButtonKind.Standard, CompressPdf);
            _protectBtn = PanelUi.Button("Password Protect...", 200,
                ButtonKind.Standard, ProtectPdf);
            _removePasswordBtn = PanelUi.Button("Remove Password...", 210,
                ButtonKind.Standard, RemovePdfPassword);
            Hover(_rotateBtn,
                "What it does: rotates the pages in the Pages box (empty = all pages) by the chosen degrees, clockwise, into a new PDF.\n" +
                "Caution: the original PDF is unchanged.",
                "Xoay các trang trong ô Pages (để trống = tất cả) theo số độ đã chọn, chiều kim đồng hồ, thành PDF mới. Tệp gốc không đổi.");
            Hover(_compressBtn,
                "What it does: re-saves the PDF with stronger stream compression at the chosen level, into a new file, and reports the size before/after.\n" +
                "Caution: embedded photos (JPEG) are kept as-is, so scanned PDFs may shrink little or even grow slightly. The original is unchanged.",
                "Lưu lại PDF với mức nén đã chọn thành tệp mới và báo dung lượng trước/sau. Ảnh JPEG nhúng được giữ nguyên nên PDF scan có thể giảm ít. Tệp gốc không đổi.");
            Hover(_protectBtn,
                "What it does: creates a copy protected with AES-256 encryption and a password you type twice. The same password opens it and removes protection later.\n" +
                "Caution: store the password safely - without it nobody can open the protected copy, and it cannot be recovered here. The original stays unprotected and unchanged.",
                "Tạo bản sao được mã hóa AES-256 bằng mật khẩu bạn nhập hai lần. Cùng mật khẩu đó để mở và gỡ bảo vệ sau này. Hãy lưu mật khẩu cẩn thận, mất là không mở được. Tệp gốc không đổi.");
            Hover(_removePasswordBtn,
                "What it does: creates an unprotected copy of your own PDF after you type its owner password (the password used when it was protected).\n" +
                "Caution: a view-only (user) password is not enough, and wrong passwords simply fail - there is no guessing or bypass. The protected original is unchanged.",
                "Tạo bản sao không mật khẩu của PDF của bạn sau khi nhập mật khẩu chủ sở hữu (mật khẩu lúc bảo vệ). Mật khẩu chỉ xem là không đủ, sai mật khẩu sẽ báo lỗi, không có dò mật khẩu. Tệp gốc không đổi.");
            bar4.Controls.AddRange(new Control[]
                { _rotateBtn, _compressBtn, _protectBtn, _removePasswordBtn });
            root.Controls.Add(bar4, 0, 3);

            FlowLayoutPanel bar5 = PanelUi.Toolbar();
            Label pagesLabel = PanelUi.Label("Pages (e.g. 1-3, 5):", 9.5f,
                Typography.Weight.Regular, true);
            _pagesBox = new TextBox { Width = Draw.SI(180) };
            Label rotateLabel = PanelUi.Label("Rotate:", 9.5f,
                Typography.Weight.Regular, true);
            _rotateBox = PanelUi.Combo(new[] { "90", "180", "270" }, 0, 80);
            Label compressLabel = PanelUi.Label("Compress:", 9.5f,
                Typography.Weight.Regular, true);
            _compressBox = PanelUi.Combo(new[]
            {
                PdfPageSelection.DescribeCompressLevel(PdfCompressLevel.Fast),
                PdfPageSelection.DescribeCompressLevel(PdfCompressLevel.Balanced),
                PdfPageSelection.DescribeCompressLevel(PdfCompressLevel.Maximum)
            }, 1, 300);
            Hover(_pagesBox,
                "Page numbers start at 1. Examples: 3 = page 3 only; 1-3, 5 = pages 1, 2, 3 and 5; 4- = page 4 to the end. For Reorder, list every page exactly once (3,1,2). For Rotate, empty means all pages.",
                "Số trang bắt đầu từ 1. Ví dụ: 3 = chỉ trang 3; 1-3, 5 = trang 1, 2, 3 và 5; 4- = từ trang 4 đến hết. Reorder phải ghi mỗi trang đúng một lần. Rotate để trống là tất cả.");
            bar5.Controls.AddRange(new Control[]
            {
                pagesLabel, _pagesBox, rotateLabel, _rotateBox,
                compressLabel, _compressBox
            });
            root.Controls.Add(bar5, 0, 4);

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
                new[] { "#", "Image (one per PDF page, in order)" },
                new[] { 44, 420 });
            split.Controls.Add(_imageList, 0, 0);
            _output = PanelUi.LogBox(
                "PDF Tools - fully offline, originals never modified or overwritten:\r\n" +
                "- PDF Info: version, page estimate, encryption flag, metadata.\r\n" +
                "- Images to PDF: one image per A4 page; JPEG embedded losslessly.\r\n" +
                "- Extract JPEG images embedded in a PDF, byte-for-byte.\r\n" +
                "- Merge, Extract Pages, Split Every Page, Reorder, Rotate,\r\n" +
                "  Compress, Password Protect (AES-256) and Remove Password\r\n" +
                "  (owner password required) via PDFsharp 6.2.4 (MIT, pinned).\r\n\r\n" +
                "Pages box examples: 1-3, 5 = pages 1,2,3,5. Reorder needs every\r\n" +
                "page exactly once (3,1,2). Rotate with empty Pages = all pages.\r\n" +
                "Compress re-saves content streams; embedded JPEG photos are kept\r\n" +
                "as-is, so scanned PDFs may shrink little. Every result is a NEW\r\n" +
                "file - open it once to verify before sending or deleting anything.");
            split.Controls.Add(_output, 1, 0);
            root.Controls.Add(split, 0, 5);

            _status = PanelUi.Label("Ready. Originals are never modified or overwritten.",
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 6);
            Controls.Add(root);
        }

        void Hover(Control control, string english, string vietnamese)
        {
            bool vn = OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            _toolTip.SetToolTip(control, vn ? vietnamese : english);
        }

        void SetBusy(bool busy, string status)
        {
            _busy = busy;
            _infoBtn.Enabled = !busy;
            _extractBtn.Enabled = !busy;
            _addImagesBtn.Enabled = !busy;
            _removeImageBtn.Enabled = !busy;
            _clearImagesBtn.Enabled = !busy;
            _makePdfBtn.Enabled = !busy;
            _mergeBtn.Enabled = !busy;
            _extractPagesBtn.Enabled = !busy;
            _splitBtn.Enabled = !busy;
            _reorderBtn.Enabled = !busy;
            _rotateBtn.Enabled = !busy;
            _compressBtn.Enabled = !busy;
            _protectBtn.Enabled = !busy;
            _removePasswordBtn.Enabled = !busy;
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
                _status.Text = "PDF info failed.";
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
            _status.Text = "Image list cleared.";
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
                _status.Text = "Add at least one image first.";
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
                    _status.Text = "PDF creation did not complete.";
                }
                else
                {
                    _output.Text = "Created: " + result.OutputPath + "\r\n" +
                        "Pages: " + result.Pages + " (one image per page)" +
                        (result.Skipped.Count > 0
                            ? "\r\nSkipped:\r\n- " + string.Join("\r\n- ", result.Skipped.ToArray())
                            : string.Empty);
                    _status.Text = "PDF created. Open it once to verify before sending.";
                }
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = "PDF creation failed.";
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
                    _status.Text = "Extraction did not complete.";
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
                _status.Text = "Extraction failed.";
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }


        // ---- PDF library operations (PdfLibraryHelper) ----
        // Every handler follows the same beginner-safe pattern: pick
        // input(s), pick a NEW output name, run async with cancel, show
        // the result. Originals are never modified or overwritten
        // (PdfLibraryHelper also forces a unique output path).

        string PickOnePdf(string title)
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
                Title = title
            })
            {
                return ofd.ShowDialog(this) == DialogResult.OK ? ofd.FileName : null;
            }
        }

        string PickSavePdf(string title, string suggestedName)
        {
            using (SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf",
                Title = title,
                FileName = suggestedName
            })
            {
                return sfd.ShowDialog(this) == DialogResult.OK ? sfd.FileName : null;
            }
        }

        async void RunLibrary(string verb, string busyText,
            Func<CancellationToken, PdfLibraryHelper.Result> work)
        {
            if (_busy) return;
            _cts = new CancellationTokenSource();
            SetBusy(true, busyText);
            try
            {
                CancellationToken token = _cts.Token;
                PdfLibraryHelper.Result result = await Task.Run(() => work(token));
                _output.Text = result.Describe(verb);
                _status.Text = result.Error != null
                    ? verb + " did not complete - see message."
                    : verb + " complete. Original unchanged; verify the new file once.";
            }
            catch (OperationCanceledException)
            {
                _output.Text = verb + " cancelled. No output file was finished; " +
                    "originals are unchanged.";
                _status.Text = verb + " cancelled.";
            }
            catch (Exception ex)
            {
                _output.Text = "ERROR: " + ex.Message;
                _status.Text = verb + " failed.";
            }
            finally
            {
                SetBusy(false, null);
                if (_cts != null) { _cts.Dispose(); _cts = null; }
            }
        }

        void MergePdfs()
        {
            if (_busy) return;
            string[] inputs;
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*",
                Title = "Select PDFs to merge (joined in selection order)",
                Multiselect = true
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                inputs = ofd.FileNames;
            }
            if (inputs.Length < 2)
            {
                _status.Text = "Select at least two PDF files to merge (Ctrl+click).";
                return;
            }
            string output = PickSavePdf(
                "Save merged PDF (existing files are never overwritten)", "merged.pdf");
            if (output == null) return;
            List<string> queue = new List<string>(inputs);
            RunLibrary("Merge", "Merging PDFs...", token =>
                PdfLibraryHelper.Merge(queue, output, token,
                    line => PanelUi.AppendLog(_output, line)));
        }

        void ExtractPages()
        {
            if (_busy) return;
            string input = PickOnePdf("Select a PDF to extract pages from");
            if (input == null) return;
            string pages = _pagesBox.Text;
            if (string.IsNullOrWhiteSpace(pages))
            {
                _status.Text = "Type the pages in the Pages box first, for example 1-3, 5.";
                _pagesBox.Focus();
                return;
            }
            string output = PickSavePdf("Save extracted pages as a new PDF",
                Path.GetFileNameWithoutExtension(input) + "_pages.pdf");
            if (output == null) return;
            RunLibrary("Extract Pages", "Extracting pages...", token =>
                PdfLibraryHelper.ExtractPages(input, pages, output, token));
        }

        void SplitEveryPage()
        {
            if (_busy) return;
            string input = PickOnePdf("Select a PDF to split into one file per page");
            if (input == null) return;
            string folder = FolderPicker.ShowDialog(this,
                "Choose the output folder for the per-page PDF files",
                Path.GetDirectoryName(input));
            if (string.IsNullOrEmpty(folder)) return;
            RunLibrary("Split", "Splitting PDF...", token =>
                PdfLibraryHelper.SplitEveryPage(input, folder, token,
                    line => PanelUi.AppendLog(_output, line)));
        }

        void ReorderPages()
        {
            if (_busy) return;
            string input = PickOnePdf("Select a PDF to reorder");
            if (input == null) return;
            string order = _pagesBox.Text;
            if (string.IsNullOrWhiteSpace(order))
            {
                _status.Text = "Type the new order in the Pages box first, " +
                    "for example 3,1,2 (every page exactly once).";
                _pagesBox.Focus();
                return;
            }
            string output = PickSavePdf("Save reordered PDF as a new file",
                Path.GetFileNameWithoutExtension(input) + "_reordered.pdf");
            if (output == null) return;
            RunLibrary("Reorder", "Reordering pages...", token =>
                PdfLibraryHelper.Reorder(input, order, output, token));
        }

        void RotatePages()
        {
            if (_busy) return;
            string input = PickOnePdf("Select a PDF to rotate pages in");
            if (input == null) return;
            int degrees = 90;
            int.TryParse(_rotateBox.SelectedItem as string, out degrees);
            string pages = _pagesBox.Text;
            string output = PickSavePdf("Save rotated PDF as a new file",
                Path.GetFileNameWithoutExtension(input) + "_rotated.pdf");
            if (output == null) return;
            RunLibrary("Rotate", "Rotating pages...", token =>
                PdfLibraryHelper.Rotate(input, degrees, pages, output, token));
        }

        void CompressPdf()
        {
            if (_busy) return;
            string input = PickOnePdf("Select a PDF to compress");
            if (input == null) return;
            PdfCompressLevel level = _compressBox.SelectedIndex == 0
                ? PdfCompressLevel.Fast
                : _compressBox.SelectedIndex == 2
                    ? PdfCompressLevel.Maximum
                    : PdfCompressLevel.Balanced;
            string output = PickSavePdf("Save compressed PDF as a new file",
                Path.GetFileNameWithoutExtension(input) + "_compressed.pdf");
            if (output == null) return;
            RunLibrary("Compress", "Compressing PDF...", token =>
                PdfLibraryHelper.Compress(input, level, output, token));
        }

        void ProtectPdf()
        {
            if (_busy) return;
            string input = PickOnePdf("Select a PDF to password-protect (a copy is made)");
            if (input == null) return;
            string password = PromptPassword(
                "Set PDF password",
                "Type the password twice. The same password opens the protected " +
                "copy and removes protection later. Store it safely: without it, " +
                "nobody can open the protected copy and it cannot be recovered here.",
                true);
            if (password == null) return;
            string output = PickSavePdf("Save protected copy as a new file",
                Path.GetFileNameWithoutExtension(input) + "_protected.pdf");
            if (output == null) return;
            RunLibrary("Password Protect", "Protecting PDF...", token =>
                PdfLibraryHelper.Protect(input, password, output, token));
        }

        void RemovePdfPassword()
        {
            if (_busy) return;
            string input = PickOnePdf("Select your protected PDF (a copy is made)");
            if (input == null) return;
            string password = PromptPassword(
                "Remove PDF password",
                "Type the OWNER password (the password used when this PDF was " +
                "protected). A view-only (user) password is not enough. " +
                "Wrong passwords simply fail - there is no guessing or bypass.",
                false);
            if (password == null) return;
            string output = PickSavePdf("Save unprotected copy as a new file",
                Path.GetFileNameWithoutExtension(input) + "_unprotected.pdf");
            if (output == null) return;
            RunLibrary("Remove Password", "Removing password...", token =>
                PdfLibraryHelper.RemovePassword(input, password, output, token));
        }

        /// <summary>Masked password prompt. Returns null when cancelled or
        /// (with confirmation) when the two entries differ or are empty.
        /// The password is never logged or stored.</summary>
        string PromptPassword(string title, string explanation, bool confirm)
        {
            using (Form form = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false,
                ClientSize = new System.Drawing.Size(Draw.SI(460), Draw.SI(confirm ? 230 : 195))
            })
            {
                Label label = new Label
                {
                    Text = explanation,
                    Dock = DockStyle.Top,
                    Height = Draw.SI(64),
                    Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), 0)
                };
                TextBox first = new TextBox
                {
                    UseSystemPasswordChar = true,
                    Dock = DockStyle.Top,
                    Margin = new Padding(Draw.SI(10))
                };
                TextBox second = new TextBox
                {
                    UseSystemPasswordChar = true,
                    Dock = DockStyle.Top,
                    Visible = confirm
                };
                FlowLayoutPanel buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    FlowDirection = FlowDirection.RightToLeft,
                    Height = Draw.SI(44),
                    Padding = new Padding(Draw.SI(8))
                };
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK,
                    Width = Draw.SI(100), Height = Draw.SI(30) };
                Button cancel = new Button { Text = "Cancel",
                    DialogResult = DialogResult.Cancel,
                    Width = Draw.SI(100), Height = Draw.SI(30) };
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                // Dock order: last added docks first.
                form.Controls.Add(buttons);
                if (confirm) form.Controls.Add(second);
                form.Controls.Add(first);
                form.Controls.Add(label);
                form.AcceptButton = ok;
                form.CancelButton = cancel;
                if (form.ShowDialog(this) != DialogResult.OK) return null;
                if (string.IsNullOrEmpty(first.Text))
                {
                    _status.Text = "Password was empty - nothing was done.";
                    return null;
                }
                if (confirm && first.Text != second.Text)
                {
                    _status.Text = "The two passwords do not match - nothing was done. Try again.";
                    return null;
                }
                return first.Text;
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
