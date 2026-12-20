using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// File Compressor sub-tab (Utilities, 1.0.2): drag-drop queue for
    /// images, PDF, Office documents, text/log files and folders with
    /// Email/Web/Archive presets, ZIP level choice, before/after table
    /// and an About sub-tab (first, per the standing rule; Compress
    /// stays the default tab) explaining the theory and standards.
    /// Logic lives in FileCompressorHelper; originals never overwritten.
    /// </summary>
    public sealed class FileCompressorPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        readonly List<string> _queue = new List<string>();
        PanelUi.BufferedListView _list;
        ComboBox _presetCombo;
        ComboBox _zipCombo;
        ComboBox _formatCombo;
        FluentButton _estimateBtn;
        CheckBox _stripCheck;
        Label _presetInfo;
        Label _status;
        TextBox _outputBox;
        FluentButton _addBtn;
        FluentButton _addFolderBtn;
        FluentButton _removeBtn;
        FluentButton _clearBtn;
        FluentButton _browseBtn;
        FluentButton _runBtn;
        FluentButton _cancelBtn;
        CancellationTokenSource _cts;
        bool _busy;

        static bool Vn
        {
            get
            {
                return OptionsHelper.CurrentOptions != null &&
                    OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            }
        }
        static bool Cn
        {
            get
            {
                return OptionsHelper.CurrentOptions != null &&
                    OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.CN;
            }
        }

        public FileCompressorPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            AllowDrop = true;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TabPage compressPage = new TabPage(I18n.T("Compress"));
            compressPage.Controls.Add(BuildCompressTab());
            TabPage aboutPage = new TabPage(I18n.T("About"));
            aboutPage.Controls.Add(BuildAboutTab());
            // Nested About first; Compress remains the landing tab.
            MoonTabs tabs = PanelUi.Tabs(aboutPage, compressPage);
            tabs.SelectedTab = compressPage;
            Controls.Add(tabs);
        }

        Control BuildCompressTab()
        {
            TableLayoutPanel root = PanelUi.Rows(42, 42, 34, 0, 30);
            root.Dock = DockStyle.Fill;

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            _addBtn = PanelUi.Button(I18n.T("Add Files..."), 150,
                ButtonKind.Primary, AddFiles);
            _addFolderBtn = PanelUi.Button(I18n.T("Add Folder..."), 150,
                ButtonKind.Standard, AddFolder);
            _removeBtn = PanelUi.Button(I18n.T("Remove Selected"), 180,
                ButtonKind.Standard, RemoveSelected);
            _clearBtn = PanelUi.Button(I18n.T("Clear Queue"), 140,
                ButtonKind.Standard, ClearQueue);
            bar1.Controls.Add(PanelUi.Label(I18n.T("Preset:"), 9.5f,
                Typography.Weight.Regular, true));
            _presetCombo = PanelUi.Combo(
                new[] { I18n.T("Email"), I18n.T("Web"), I18n.T("Archive") }, 1, 130);
            _presetCombo.SelectedIndexChanged += (s, e) => RefreshPresetInfo();
            bar1.Controls.Add(PanelUi.Label(I18n.T("ZIP level:"), 9.5f,
                Typography.Weight.Regular, true));
            _zipCombo = PanelUi.Combo(
                new[] { I18n.T("Fast"), I18n.T("Balanced"), I18n.T("Maximum") }, 1, 130);
            bar1.Controls.Add(PanelUi.Label(
                AboutContent.Pick("Archive:", "Định dạng:", "归档格式："),
                9.5f, Typography.Weight.Regular, true));
            _formatCombo = PanelUi.Combo(
                new[] { "ZIP", "TAR", "TAR.GZIP" }, 0, 110);
            _estimateBtn = PanelUi.Button(
                AboutContent.Pick("Estimate Size", "Ước lượng dung lượng", "估算大小"),
                170, ButtonKind.Standard, EstimateQueue);
            Hover(_formatCombo,
                "Archive format for folders and plain files: ZIP (default), TAR (uncompressed, keeps structure), or TAR.GZIP (TAR + gzip). Images, PDF and Office files keep their own format.",
                "Định dạng đóng gói cho thư mục và file thường: ZIP (mặc định), TAR (không nén, giữ cấu trúc), hoặc TAR.GZIP (TAR + gzip). Ảnh, PDF và Office giữ định dạng riêng.");
            Hover(_estimateBtn,
                "What it does: estimates the output size before compressing (sample-based for archives, dimension-based for images). PDF/Office show unknown instead of a made-up number.",
                "Ước lượng dung lượng đầu ra trước khi nén (lấy mẫu cho archive, theo kích thước cho ảnh). PDF/Office hiện chưa rõ thay vì số bịa.");
            _stripCheck = PanelUi.Check(
                I18n.T("Remove GPS/EXIF metadata"), false);
            Hover(_addBtn,
                "What it does: queues images (JPG/PNG/BMP/TIFF), PDF, Word/Excel/PowerPoint, text/log files for compression. You can also drag and drop files or folders here. Originals are never changed.\n" +
                "Caution: WebP, animated GIF, video and audio are not supported in this phase and are reported as skipped.",
                "Xếp hàng ảnh, PDF, Word/Excel/PowerPoint, file chữ/log để nén. Kéo-thả file hoặc thư mục vào đây cũng được. File gốc không bị sửa. WebP/GIF động/video/âm thanh chưa hỗ trợ và sẽ báo bỏ qua.");
            Hover(_presetCombo,
                "Email = smallest, for attachments. Web = balanced. Archive = keep quality. The line below the toolbar explains the exact settings before you run anything.",
                "Email: nhỏ nhất để gửi đính kèm. Web: cân bằng. Archive: giữ chất lượng. Dòng dưới thanh công cụ giải thích rõ trước khi chạy.");
            Hover(_stripCheck,
                "What it does: removes GPS location and EXIF camera metadata from compressed images. The Email preset turns this on by default to protect privacy when sending files outside.",
                "Xóa vị trí GPS và metadata EXIF khỏi ảnh đã nén. Preset Email tự bật để bảo vệ riêng tư khi gửi file ra ngoài.");
            bar1.Controls.AddRange(new Control[]
                { _addBtn, _addFolderBtn, _removeBtn, _clearBtn,
                  _presetCombo, _zipCombo, _formatCombo, _estimateBtn,
                  _stripCheck });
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
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Compressed")
            };
            _browseBtn = PanelUi.Button(I18n.T("Browse..."), 130,
                ButtonKind.Standard, BrowseOutput);
            _runBtn = PanelUi.Button(I18n.T("Compress Queue"), 190,
                ButtonKind.Primary, RunCompression);
            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 110,
                ButtonKind.Standard, CancelWork);
            _cancelBtn.Enabled = false;
            Hover(_outputBox,
                "What it does: compressed copies are written here. Existing files are never overwritten - a numbered copy is created instead.",
                "Bản nén được ghi vào thư mục này. Không ghi đè file cũ.");
            Hover(_runBtn,
                "What it does: compresses every queued item and shows before/after size and saved % for each. Every output is reopened and verified; if it is not smaller than the original it is deleted and reported honestly.\n" +
                "Caution: digitally signed Office files are refused (compression would break the signature). Macro files keep their macros and get a warning to re-check.",
                "Nén mọi mục trong hàng đợi, hiện dung lượng trước/sau. File ra được mở kiểm tra; không nhỏ hơn gốc thì xóa và báo rõ. File Office có chữ ký số sẽ bị từ chối để không làm hỏng chữ ký.");
            bar2.Controls.AddRange(new Control[]
                { _outputBox, _browseBtn, _runBtn, _cancelBtn });
            root.Controls.Add(bar2, 0, 1);

            _presetInfo = PanelUi.Label(string.Empty, 9.5f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_presetInfo, 0, 2);
            RefreshPresetInfo();

            _list = PanelUi.ListView(
                new[] { I18n.T("File"), I18n.T("Type"), I18n.T("Before"),
                        I18n.T("After"), I18n.T("Saved"),
                        I18n.T("Status / detail") },
                new[] { 300, 90, 110, 110, 80, 430 });
            _list.AllowDrop = true;
            _list.DragEnter += OnDragEnter;
            _list.DragDrop += OnDragDrop;
            root.Controls.Add(_list, 0, 3);

            _status = PanelUi.Label(
                I18n.T("Ready. Drag and drop files or folders, or use Add Files. Originals are never overwritten."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 4);

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            RefreshQueueUi();
            return root;
        }

        Control BuildAboutTab()
        {
            TextBox box = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                BorderStyle = BorderStyle.None,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Text = AboutText()
            };
            return box;
        }

        static string AboutText()
        {
            if (Cn) return AboutZh;
            if (Vn) return AboutVi;
            return AboutEn;
        }

        const string AboutEn =
            "FILE COMPRESSOR - ABOUT\r\n\r\n" +
            "WHAT EACH PART DOES\r\n" +
            "- Images (JPEG/PNG/BMP/TIFF): recompressed in batch. JPEG quality and maximum size follow the preset; photo-like PNG becomes JPEG at the Email preset only when fully opaque; BMP/TIFF become JPEG. Multi-page TIFF keeps the first page and the result row says so.\r\n" +
            "- PDF: uses the built-in PDF compression (embedded JPEG images recompressed, content streams compressed). Scanned PDFs shrink a lot; text-only PDFs shrink little. The result row reports images recompressed/skipped honestly.\r\n" +
            "- Word/Excel/PowerPoint (docx/xlsx/pptx): these files are ZIP packages. Embedded images are recompressed in the same format and the preview thumbnail is removed. Digitally signed files are refused because any change invalidates the signature. Macro files keep their macros untouched and get a warning.\r\n" +
            "- ZIP: folders, text, log and other files are packed into ZIP at Fast/Balanced/Maximum level. .NET Framework exposes Fastest/Optimal compression only, so Maximum uses Optimal.\r\n" +
            "- TAR / TAR.GZIP: folders and plain files can also be packed as TAR (ustar, uncompressed, structure and long/Unicode names kept) or TAR.GZIP (TAR plus gzip). Estimate Size samples the real data before running; batches run in limited parallel and every archive is re-read and checksum-verified.\r\n" +
            "- Presets: Email = smallest for attachments (GPS/EXIF removed by default), Web = balanced, Archive = keep quality.\r\n\r\n" +
            "THEORY, IN PLAIN WORDS\r\n" +
            "- Lossy vs lossless: lossy compression (JPEG) discards detail forever in the copy to get much smaller files; lossless (PNG, ZIP) keeps every byte and shrinks less. Originals here are never touched, so loss only affects the copy.\r\n" +
            "- Already-compressed files (JPEG, ZIP, MP4) barely shrink again, no matter the tool. When the output is not smaller, this app deletes it and says so instead of faking success.\r\n" +
            "- JPEG suits photos; PNG suits diagrams, logos and screenshots with text. EXIF/GPS metadata can reveal where a photo was taken - remove it before sending files outside.\r\n" +
            "- Every output is reopened and verified (image decoded, archive entries read, Office XML parsed) before success is reported.\r\n\r\n" +
            "STANDARDS\r\n" +
            "- JPEG: ISO/IEC 10918. PNG: ISO/IEC 15948. PDF: ISO 32000. ZIP: APPNOTE (PKWARE). TAR: POSIX.1-1988 ustar. GZIP: RFC 1952 (DEFLATE RFC 1951). Office Open XML: ISO/IEC 29500.\r\n" +
            "- Not in this phase: WebP, animated GIF, 7z, AES-encrypted ZIP, video/audio compression.";

        const string AboutVi =
            "NÉN FILE - GIỚI THIỆU\r\n\r\n" +
            "TỪNG PHẦN LÀM GÌ\r\n" +
            "- Ảnh (JPEG/PNG/BMP/TIFF): nén hàng loạt. Chất lượng JPEG và kích thước tối đa theo preset; PNG dạng ảnh chụp chỉ chuyển JPEG ở preset Email khi không có vùng trong suốt; BMP/TIFF chuyển JPEG. TIFF nhiều trang chỉ giữ trang đầu và dòng kết quả ghi rõ.\r\n" +
            "- PDF: dùng bộ nén PDF sẵn có (nén lại ảnh JPEG nhúng, nén luồng nội dung). PDF scan giảm mạnh; PDF toàn chữ giảm ít. Dòng kết quả báo rõ số ảnh đã nén/bị bỏ qua.\r\n" +
            "- Word/Excel/PowerPoint (docx/xlsx/pptx): các file này là gói ZIP. Ảnh nhúng được nén lại giữ nguyên định dạng, ảnh thumbnail xem trước bị bỏ. File có chữ ký số bị từ chối vì thay đổi sẽ làm chữ ký mất hiệu lực. File macro giữ nguyên macro và có cảnh báo kiểm tra lại.\r\n" +
            "- ZIP: thư mục, file chữ, log và file khác được đóng ZIP mức Nhanh/Cân bằng/Tối đa. .NET Framework chỉ có hai mức nén thật nên Tối đa dùng mức Optimal.\r\n" +
            "- TAR / TAR.GZIP: thư mục và file thường cũng đóng được dạng TAR (ustar, không nén, giữ cấu trúc và tên dài/Unicode) hoặc TAR.GZIP (TAR cộng gzip). Ước lượng dung lượng lấy mẫu dữ liệu thật trước khi chạy; hàng loạt chạy song song có giới hạn và mọi archive được đọc lại kiểm tra checksum.\r\n" +
            "- Preset: Email nhỏ nhất để gửi đính kèm (mặc định xóa GPS/EXIF), Web cân bằng, Archive giữ chất lượng.\r\n\r\n" +
            "LÝ THUYẾT DỄ HIỂU\r\n" +
            "- Nén mất dữ liệu (JPEG) bỏ chi tiết vĩnh viễn ở bản sao để file nhỏ hơn nhiều; nén không mất dữ liệu (PNG, ZIP) giữ nguyên từng byte nên giảm ít hơn. File gốc ở đây không bao giờ bị đụng vào.\r\n" +
            "- File đã nén sẵn (JPEG, ZIP, MP4) gần như không nhỏ thêm được nữa. Khi file ra không nhỏ hơn gốc, app xóa nó và báo rõ thay vì báo thành công giả.\r\n" +
            "- JPEG hợp ảnh chụp; PNG hợp biểu đồ, logo, ảnh chụp màn hình có chữ. Metadata EXIF/GPS có thể lộ nơi chụp ảnh - hãy xóa trước khi gửi file ra ngoài.\r\n" +
            "- Mọi file ra đều được mở kiểm tra lại (giải mã ảnh, đọc từng mục ZIP, phân tích XML Office) trước khi báo thành công.\r\n\r\n" +
            "CHUẨN QUỐC TẾ\r\n" +
            "- JPEG: ISO/IEC 10918. PNG: ISO/IEC 15948. PDF: ISO 32000. ZIP: APPNOTE (PKWARE). TAR: POSIX.1-1988 ustar. GZIP: RFC 1952. Office Open XML: ISO/IEC 29500.\r\n" +
            "- Chưa có ở đợt này: WebP, GIF động, 7z, ZIP mật khẩu AES, nén video/âm thanh.";

        const string AboutZh =
            "文件压缩 - 关于\r\n\r\n" +
            "各部分功能\r\n" +
            "- 图像 (JPEG/PNG/BMP/TIFF)：批量重新压缩。JPEG 质量和最大尺寸由预设决定；照片类 PNG 仅在 Email 预设且完全不透明时转为 JPEG；BMP/TIFF 转为 JPEG。多页 TIFF 只保留第一页，结果行会注明。\r\n" +
            "- PDF：使用内置 PDF 压缩（重新压缩嵌入的 JPEG 图像、压缩内容流）。扫描 PDF 大幅缩小；纯文本 PDF 缩小较少。结果行如实报告已压缩/已跳过的图像数。\r\n" +
            "- Word/Excel/PowerPoint (docx/xlsx/pptx)：这些文件是 ZIP 包。嵌入图像以相同格式重新压缩，并移除预览缩略图。数字签名文件会被拒绝，因为任何更改都会使签名失效。宏文件保留宏不变并给出警告。\r\n" +
            "- ZIP：文件夹、文本、日志和其他文件以快速/平衡/最大级别打包为 ZIP。.NET Framework 只有两种真实压缩级别，因此最大使用 Optimal。\r\n" +
            "- TAR / TAR.GZIP：文件夹和普通文件也可打包为 TAR（ustar，不压缩，保留结构和长/Unicode 名称）或 TAR.GZIP（TAR 加 gzip）。估算大小在运行前对真实数据采样；批量以有限并行运行，每个归档都会重新读取并校验校验和。\r\n" +
            "- 预设：Email 最小，适合附件（默认移除 GPS/EXIF）；Web 平衡；Archive 保持质量。\r\n\r\n" +
            "通俗原理\r\n" +
            "- 有损压缩 (JPEG) 在副本中永久丢弃细节以大幅减小文件；无损压缩 (PNG、ZIP) 保留每个字节，缩小较少。此处原始文件永不被修改。\r\n" +
            "- 已压缩文件 (JPEG、ZIP、MP4) 几乎无法再缩小。当输出不比原始文件小时，应用会删除它并如实报告，而不是假装成功。\r\n" +
            "- JPEG 适合照片；PNG 适合图表、标志和带文字的截图。EXIF/GPS 元数据可能暴露拍摄地点 - 发送文件前请移除。\r\n" +
            "- 每个输出都会重新打开验证（解码图像、读取 ZIP 条目、解析 Office XML）后才报告成功。\r\n\r\n" +
            "国际标准\r\n" +
            "- JPEG：ISO/IEC 10918。PNG：ISO/IEC 15948。PDF：ISO 32000。ZIP：APPNOTE (PKWARE)。TAR：POSIX.1-1988 ustar。GZIP：RFC 1952。Office Open XML：ISO/IEC 29500。\r\n" +
            "- 本阶段不含：WebP、动画 GIF、7z、AES 加密 ZIP、视频/音频压缩。";

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        FileCompressorHelper.Preset CurrentPreset()
        {
            if (_presetCombo.SelectedIndex == 0)
                return FileCompressorHelper.Preset.Email;
            if (_presetCombo.SelectedIndex == 2)
                return FileCompressorHelper.Preset.Archive;
            return FileCompressorHelper.Preset.Web;
        }

        FileCompressorHelper.ZipLevel CurrentZipLevel()
        {
            if (_zipCombo.SelectedIndex == 0)
                return FileCompressorHelper.ZipLevel.Fast;
            if (_zipCombo.SelectedIndex == 2)
                return FileCompressorHelper.ZipLevel.Maximum;
            return FileCompressorHelper.ZipLevel.Balanced;
        }

        void RefreshPresetInfo()
        {
            FileCompressorHelper.Preset preset = CurrentPreset();
            _presetInfo.Text = FileCompressorHelper.DescribePreset(preset);
            if (preset == FileCompressorHelper.Preset.Email)
                _stripCheck.Checked = true;
        }

        void AddFiles()
        {
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Compressible files|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff;*.pdf;*.docx;*.xlsx;*.pptx;*.docm;*.xlsm;*.pptm;*.txt;*.log;*.csv;*.json;*.xml|All files (*.*)|*.*",
                Title = "Add files to the compression queue",
                Multiselect = true
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                foreach (string file in ofd.FileNames) AddToQueue(file);
            }
            RefreshQueueUi();
        }

        void AddFolder()
        {
            string folder = FolderPicker.ShowDialog(this,
                "Choose a folder to pack into ZIP", string.Empty);
            if (!string.IsNullOrEmpty(folder))
            {
                AddToQueue(folder);
                RefreshQueueUi();
            }
        }

        void AddToQueue(string path)
        {
            if (!_queue.Contains(path)) _queue.Add(path);
        }

        void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop)
                ? DragDropEffects.Copy
                : DragDropEffects.None;
        }

        void OnDragDrop(object sender, DragEventArgs e)
        {
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            foreach (string path in paths) AddToQueue(path);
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
                "Choose the output folder for compressed files", _outputBox.Text);
            if (!string.IsNullOrEmpty(folder)) _outputBox.Text = folder;
        }

        static string TypeOf(string path)
        {
            if (Directory.Exists(path)) return "Folder";
            string ext = (Path.GetExtension(path) ?? string.Empty)
                .TrimStart('.').ToUpperInvariant();
            return ext.Length == 0 ? "File" : ext;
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
                    try
                    {
                        size = Directory.Exists(path)
                            ? FolderSize(path)
                            : new FileInfo(path).Length;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    ListViewItem item = new ListViewItem(Path.GetFileName(
                        path.TrimEnd(Path.DirectorySeparatorChar,
                            Path.AltDirectorySeparatorChar)));
                    item.SubItems.Add(TypeOf(path));
                    item.SubItems.Add(size > 0 ? PanelUi.FormatBytes(size) : "-");
                    item.SubItems.Add("-");
                    item.SubItems.Add("-");
                    item.SubItems.Add("Queued: " + path);
                    _list.Items.Add(item);
                }
            }
            finally { _list.EndUpdate(); }
        }

        static long FolderSize(string folder)
        {
            long total = 0;
            try
            {
                foreach (string file in Directory.GetFiles(folder, "*",
                    SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(file).Length; }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return total;
        }

        FileCompressorHelper.ArchiveFormat CurrentFormat()
        {
            if (_formatCombo.SelectedIndex == 1)
                return FileCompressorHelper.ArchiveFormat.Tar;
            if (_formatCombo.SelectedIndex == 2)
                return FileCompressorHelper.ArchiveFormat.TarGzip;
            return FileCompressorHelper.ArchiveFormat.Zip;
        }

        async void EstimateQueue()
        {
            if (_busy || _queue.Count == 0)
            {
                if (_queue.Count == 0)
                    _status.Text = I18n.T("Add at least one file or folder first.");
                return;
            }
            List<string> queue = new List<string>(_queue);
            FileCompressorHelper.Options options =
                new FileCompressorHelper.Options
                {
                    Preset = CurrentPreset(),
                    ZipLevel = CurrentZipLevel(),
                    Format = CurrentFormat(),
                    StripMetadata = _stripCheck.Checked
                };
            _status.Text = AboutContent.Pick("Estimating...",
                "Đang ước lượng...", "正在估算...");
            try
            {
                List<FileCompressorHelper.Estimate> estimates =
                    await Task.Run(() => FileCompressorHelper.EstimateBatch(
                        queue, options, CancellationToken.None));
                long before = 0, after = 0;
                int known = 0;
                foreach (FileCompressorHelper.Estimate estimate in estimates)
                {
                    int index = _queue.IndexOf(estimate.SourcePath);
                    if (index >= 0 && index < _list.Items.Count)
                    {
                        ListViewItem item = _list.Items[index];
                        item.SubItems[2].Text =
                            PanelUi.FormatBytes(estimate.BeforeBytes);
                        item.SubItems[3].Text =
                            estimate.EstimatedAfterBytes >= 0
                                ? "~" + PanelUi.FormatBytes(
                                    estimate.EstimatedAfterBytes)
                                : "?";
                        item.SubItems[5].Text = AboutContent.Pick(
                            "Estimate: ", "Ước lượng: ", "估算：") +
                            estimate.Note;
                    }
                    before += estimate.BeforeBytes;
                    if (estimate.EstimatedAfterBytes >= 0)
                    { after += estimate.EstimatedAfterBytes; known++; }
                }
                _status.Text = AboutContent.Pick(
                    "Estimate: ", "Ước lượng: ", "估算：") +
                    PanelUi.FormatBytes(before) + " -> ~" +
                    PanelUi.FormatBytes(after) + " (" + known + "/" +
                    estimates.Count + AboutContent.Pick(
                        " item(s) estimated; actual results are verified after compression.",
                        " mục ước lượng được; kết quả thật được kiểm chứng sau khi nén.",
                        " 项可估算；实际结果在压缩后验证。");
            }
            catch (Exception ex)
            {
                _status.Text = ex.Message;
            }
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            _addBtn.Enabled = !busy;
            _addFolderBtn.Enabled = !busy;
            _removeBtn.Enabled = !busy;
            _clearBtn.Enabled = !busy;
            _browseBtn.Enabled = !busy;
            _runBtn.Enabled = !busy;
            _presetCombo.Enabled = !busy;
            _zipCombo.Enabled = !busy;
            _formatCombo.Enabled = !busy;
            _estimateBtn.Enabled = !busy;
            _stripCheck.Enabled = !busy;
            _cancelBtn.Enabled = busy;
        }

        void CancelWork()
        {
            if (_cts != null) _cts.Cancel();
        }

        async void RunCompression()
        {
            AppLog.Info("utilities", "file compression start queued=" + _queue.Count);
            if (_busy) return;
            if (_queue.Count == 0)
            {
                _status.Text = I18n.T("Add at least one file or folder first.");
                return;
            }
            string outputFolder = _outputBox.Text.Trim();
            if (outputFolder.Length == 0)
            {
                _status.Text = I18n.T("Choose an output folder first.");
                return;
            }
            List<string> queue = new List<string>(_queue);
            FileCompressorHelper.Options options = new FileCompressorHelper.Options
            {
                Preset = CurrentPreset(),
                ZipLevel = CurrentZipLevel(),
                Format = CurrentFormat(),
                StripMetadata = _stripCheck.Checked
            };
            _cts = new CancellationTokenSource();
            SetBusy(true);
            _status.Text = "Compressing " + queue.Count + " item(s) at " +
                options.Preset + "...";
            try
            {
                CancellationToken token = _cts.Token;
                List<FileCompressorHelper.ItemResult> results = await Task.Run(
                    () => FileCompressorHelper.CompressBatch(
                        queue, outputFolder, options, token,
                        item => PanelUi.Ui(this, () => ShowItemResult(item)),
                        message => PanelUi.Ui(this, () => _status.Text = message)));
                long before = 0;
                long after = 0;
                int ok = 0;
                foreach (FileCompressorHelper.ItemResult r in results)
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
                      PanelUi.FormatBytes(before) + " -> " +
                      PanelUi.FormatBytes(after) +
                      " total. Originals unchanged; outputs in " + outputFolder
                    : "Nothing was compressed - see Status column for each file.";
            }
            catch (OperationCanceledException)
            {
                _status.Text = I18n.T(
                    "Compression cancelled. Finished files stay in the output folder.");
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

        void ShowItemResult(FileCompressorHelper.ItemResult result)
        {
            int index = _queue.IndexOf(result.SourcePath);
            if (index < 0 || index >= _list.Items.Count) return;
            ListViewItem item = _list.Items[index];
            item.SubItems[2].Text = PanelUi.FormatBytes(result.BeforeBytes);
            item.SubItems[3].Text = result.Status == "OK"
                ? PanelUi.FormatBytes(result.AfterBytes) : "-";
            item.SubItems[4].Text = result.SavedText;
            item.SubItems[5].Text = result.Status + " - " + result.Detail +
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
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
