using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Utilities sub-tab: ISO image mount/eject with the built-in
    /// Windows storage cmdlets, open the mounted drive in Explorer,
    /// hand burning to the built-in Windows disc image burner
    /// (isoburn.exe), and verify the file with SHA-256 before use.
    /// The ISO is never created, edited or overwritten. Mounting is
    /// read-only by Windows design; eject asks first because open
    /// files on the virtual drive will be closed by Windows.
    /// Logic lives in TinyToolsHelper; this file is UI only.
    /// </summary>
    public sealed class IsoToolsPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        TextBox _pathBox;
        Label _infoLabel;
        Label _status;
        FluentButton _mountBtn;
        FluentButton _ejectBtn;
        FluentButton _openBtn;
        FluentButton _burnBtn;
        FluentButton _hashBtn;
        FluentButton _cancelBtn;
        string _driveLetter = string.Empty;
        CancellationTokenSource _hashCts;
        bool _busy;

        static string L3(string en, string vi, string zh)
        {
            return AboutContent.Pick(en, vi, zh);
        }

        public IsoToolsPanel()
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
                if (files != null && files.Length > 0) SetPath(files[0]);
            };
            BuildUi();
            ApplyTheme(ThemeManager.Current);
        }

        void Hover(Control control, string en, string vi, string zh)
        {
            _toolTip.SetToolTip(control, L3(en, vi, zh));
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(46, 42, 30, 42, 0, 30);

            Label explain = PanelUi.Label(I18n.T(
                "Mount an ISO file as a read-only virtual drive with the built-in Windows " +
                "storage tools, open it in Explorer, eject it when done, or burn it with " +
                "the Windows disc image burner. Verify the SHA-256 hash against the " +
                "publisher's value before trusting an ISO from the internet - a mounted " +
                "ISO can contain programs, so only run what you recognize."),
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
            FluentButton pick = PanelUi.Button(I18n.T("Pick ISO..."), 150,
                ButtonKind.Primary, PickFile);
            Hover(pick,
                "Choose an .iso file. You can also drag and drop it onto this tab.",
                "Chọn tệp .iso. Cũng có thể kéo thả tệp vào tab này.",
                "选择 .iso 文件。也可以把文件拖放到此标签页。");
            _pathBox = new TextBox
            {
                Width = Draw.SI(520),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _pathBox.TextChanged += (s, e) => RefreshInfo();
            bar.Controls.AddRange(new Control[] { pick, _pathBox });
            root.Controls.Add(bar, 0, 1);

            _infoLabel = PanelUi.Label(I18n.T("No ISO chosen yet."),
                Typography.DescPt, Typography.Weight.Regular, true);
            root.Controls.Add(_infoLabel, 0, 2);

            FlowLayoutPanel actions = PanelUi.Toolbar();
            _mountBtn = PanelUi.Button(I18n.T("Mount ISO"), 150,
                ButtonKind.Primary, Mount);
            Hover(_mountBtn,
                "Attaches the ISO as a read-only virtual drive using Mount-DiskImage. " +
                "If it is already mounted, the existing drive letter is shown.",
                "Gắn ISO thành ổ ảo chỉ đọc bằng Mount-DiskImage. Nếu đã gắn, hiện ký tự ổ hiện có.",
                "使用 Mount-DiskImage 将 ISO 挂载为只读虚拟驱动器。如已挂载，显示现有盘符。");
            _ejectBtn = PanelUi.Button(I18n.T("Eject"), 120,
                ButtonKind.Standard, Eject);
            Hover(_ejectBtn,
                "Detaches the virtual drive (Dismount-DiskImage). Close files opened " +
                "from the ISO first; Windows will close them on eject.",
                "Tháo ổ ảo (Dismount-DiskImage). Hãy đóng tệp đang mở từ ISO trước; Windows sẽ đóng khi tháo.",
                "卸载虚拟驱动器（Dismount-DiskImage）。请先关闭从 ISO 打开的文件；弹出时 Windows 会关闭它们。");
            _openBtn = PanelUi.Button(I18n.T("Open Drive"), 150,
                ButtonKind.Standard, OpenDrive);
            _burnBtn = PanelUi.Button(I18n.T("Burn with Windows"), 190,
                ButtonKind.Standard, Burn);
            Hover(_burnBtn,
                "Opens the built-in Windows disc image burner (isoburn.exe) for this ISO. " +
                "You confirm the burner drive there; nothing is written until you do.",
                "Mở công cụ ghi đĩa có sẵn của Windows (isoburn.exe) cho ISO này. Bạn xác nhận ổ ghi ở đó; chưa ghi gì cho đến khi xác nhận.",
                "为此 ISO 打开 Windows 内置光盘映像刻录工具（isoburn.exe）。你在那里确认刻录驱动器；确认前不会写入任何内容。");
            _hashBtn = PanelUi.Button(I18n.T("Verify SHA-256"), 170,
                ButtonKind.Standard, VerifyHash);
            Hover(_hashBtn,
                "Computes the SHA-256 hash so you can compare it with the publisher's " +
                "published value before mounting or burning.",
                "Tính hash SHA-256 để đối chiếu với giá trị nhà phát hành công bố trước khi gắn hoặc ghi đĩa.",
                "计算 SHA-256 哈希，以便在挂载或刻录前与发布者公布的值比对。");
            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 110,
                ButtonKind.Standard, () =>
                {
                    if (_hashCts != null) _hashCts.Cancel();
                });
            _cancelBtn.Enabled = false;
            actions.Controls.AddRange(new Control[]
            {
                _mountBtn, _ejectBtn, _openBtn, _burnBtn, _hashBtn, _cancelBtn
            });
            root.Controls.Add(actions, 0, 3);

            TextBox log = PanelUi.LogBox(I18n.T(
                "Mounting never changes the ISO file. After ejecting, the virtual " +
                "drive disappears; the ISO stays where it was."));
            log.Name = "isoLog";
            root.Controls.Add(log, 0, 4);
            _log = log;

            _status = PanelUi.Label(string.Empty, 9f,
                Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
            RefreshInfo();
        }

        TextBox _log;

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _status.Text = text; });
        }

        void Log(string line)
        {
            PanelUi.Ui(this, () => PanelUi.AppendLog(_log, line));
        }

        void PickFile()
        {
            using (var dialog = new OpenFileDialog
            {
                Filter = "ISO image (*.iso)|*.iso|All files (*.*)|*.*",
                Title = I18n.T("Pick ISO...")
            })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    SetPath(dialog.FileName);
            }
        }

        void SetPath(string path)
        {
            _pathBox.Text = path ?? string.Empty;
            _driveLetter = string.Empty;
            RefreshInfo();
        }

        string CurrentPath { get { return (_pathBox.Text ?? string.Empty).Trim(); } }

        void RefreshInfo()
        {
            string path = CurrentPath;
            if (path.Length == 0)
            {
                _infoLabel.Text = I18n.T("No ISO chosen yet.");
                return;
            }
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists)
                {
                    _infoLabel.Text = L3("File not found: ", "Không tìm thấy tệp: ",
                        "找不到文件：") + path;
                    return;
                }
                _infoLabel.Text = file.Name + "  ·  " +
                    PanelUi.FormatBytes(file.Length) +
                    (_driveLetter.Length > 0
                        ? L3("  ·  mounted as drive ", "  ·  đã gắn thành ổ ",
                              "  ·  已挂载为驱动器 ") + _driveLetter + ":"
                        : string.Empty);
            }
            catch (Exception ex)
            {
                _infoLabel.Text = ex.GetType().Name + ": " + ex.Message;
            }
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            PanelUi.Ui(this, () =>
            {
                _mountBtn.Enabled = !busy;
                _ejectBtn.Enabled = !busy;
                _openBtn.Enabled = !busy;
                _burnBtn.Enabled = !busy;
                _hashBtn.Enabled = !busy;
                _cancelBtn.Enabled = busy && _hashCts != null;
            });
        }

        void Mount()
        {
            if (_busy) return;
            string path = CurrentPath;
            SetBusy(true);
            SetStatus(L3("Mounting ISO...", "Đang gắn ISO...", "正在挂载 ISO..."));
            Task.Run(() =>
            {
                string error;
                string letter = TinyToolsHelper.MountIso(path, out error);
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (letter != null)
                    {
                        _driveLetter = letter;
                        RefreshInfo();
                        string message = L3(
                            "Mounted as drive ", "Đã gắn thành ổ ", "已挂载为驱动器 ") +
                            letter + ":\\";
                        SetStatus(message);
                        Log(message + "  " + path);
                    }
                    else
                    {
                        SetStatus(L3("Mount failed: ", "Gắn thất bại: ", "挂载失败：") + error);
                        Log(L3("Mount failed: ", "Gắn thất bại: ", "挂载失败：") + error);
                    }
                });
            });
        }

        void Eject()
        {
            if (_busy) return;
            string path = CurrentPath;
            DialogResult result = MessageBox.Show(this,
                L3("Eject this ISO? Files opened from the virtual drive will be closed by Windows.",
                   "Tháo ISO này? Tệp đang mở từ ổ ảo sẽ bị Windows đóng.",
                   "弹出此 ISO？从虚拟驱动器打开的文件将被 Windows 关闭。"),
                I18n.T("Eject"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes) return;
            SetBusy(true);
            Task.Run(() =>
            {
                string error = TinyToolsHelper.EjectIso(path);
                PanelUi.Ui(this, () =>
                {
                    SetBusy(false);
                    if (error == null)
                    {
                        _driveLetter = string.Empty;
                        RefreshInfo();
                        SetStatus(L3("Ejected. The ISO file itself is unchanged.",
                            "Đã tháo. Tệp ISO không thay đổi.",
                            "已弹出。ISO 文件本身未更改。"));
                        Log(L3("Ejected: ", "Đã tháo: ", "已弹出：") + path);
                    }
                    else
                    {
                        SetStatus(L3("Eject failed: ", "Tháo thất bại: ", "弹出失败：") + error);
                        Log(L3("Eject failed: ", "Tháo thất bại: ", "弹出失败：") + error);
                    }
                });
            });
        }

        void OpenDrive()
        {
            if (_driveLetter.Length == 0)
            {
                SetStatus(L3("Mount the ISO first, then open its drive.",
                    "Hãy gắn ISO trước, rồi mở ổ của nó.",
                    "请先挂载 ISO，再打开其驱动器。"));
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = _driveLetter + ":\\",
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                SetStatus(ex.GetType().Name + ": " + ex.Message);
            }
        }

        void Burn()
        {
            string error = TinyToolsHelper.BurnIsoWithWindows(CurrentPath);
            if (error == null)
                SetStatus(L3(
                    "Windows disc image burner opened - confirm the burner drive there.",
                    "Đã mở công cụ ghi đĩa của Windows - xác nhận ổ ghi ở đó.",
                    "已打开 Windows 光盘映像刻录工具 - 在那里确认刻录驱动器。"));
            else
                SetStatus(L3("Could not open the Windows burner: ",
                    "Không mở được công cụ ghi của Windows: ",
                    "无法打开 Windows 刻录工具：") + error);
        }

        void VerifyHash()
        {
            if (_busy) return;
            string path = CurrentPath;
            if (!File.Exists(path))
            {
                SetStatus(L3("Choose an existing ISO file first.",
                    "Hãy chọn tệp ISO có thật trước.",
                    "请先选择存在的 ISO 文件。"));
                return;
            }
            _hashCts = new CancellationTokenSource();
            CancellationToken token = _hashCts.Token;
            SetBusy(true);
            SetStatus(L3("Computing SHA-256...", "Đang tính SHA-256...",
                "正在计算 SHA-256..."));
            Task.Run(() =>
            {
                try
                {
                    string hash = FileHashHelper.ComputeSha256(path, token);
                    PanelUi.Ui(this, () =>
                    {
                        SetBusy(false);
                        _hashCts = null;
                        SetStatus("SHA-256: " + hash);
                        Log("SHA-256  " + hash + "  " + path);
                    });
                }
                catch (OperationCanceledException)
                {
                    PanelUi.Ui(this, () =>
                    {
                        SetBusy(false);
                        _hashCts = null;
                        SetStatus(I18n.T("Cancelled."));
                    });
                }
                catch (Exception ex)
                {
                    PanelUi.Ui(this, () =>
                    {
                        SetBusy(false);
                        _hashCts = null;
                        SetStatus(L3("Hash failed: ", "Tính hash thất bại: ",
                            "哈希失败：") + ex.Message);
                    });
                }
            });
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
