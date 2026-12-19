using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Utilities sub-tab: file hashes (SHA-256/SHA-1/MD5, one streaming
    /// pass, copy + verify against an expected hash) and a duplicate
    /// finder (size, then SHA-256). Read-only by design: duplicates are
    /// listed with reclaimable space, never auto-deleted; double-click
    /// opens Explorer with the file selected.
    /// </summary>
    public sealed class FileHashPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        TextBox _fileBox;
        TextBox _sha256Box;
        TextBox _sha1Box;
        TextBox _md5Box;
        TextBox _expectedBox;
        Label _verifyLabel;
        TextBox _folderBox;
        PanelUi.BufferedListView _list;
        Label _status;
        FluentButton _hashBtn;
        FluentButton _scanBtn;
        FluentButton _cancelBtn;
        CancellationTokenSource _cts;
        bool _busy;

        public FileHashPanel()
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
            DragDrop += OnDrop;
            BuildUi();
            Resize += (s, e) => FitWidths();
            ApplyTheme(ThemeManager.Current);
        }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        TextBox ReadBox()
        {
            return new TextBox {
                Width = Draw.SI(520),
                Height = Draw.SI(28),
                ReadOnly = true,
                Font = Typography.GetMono(9.5f),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
        }

        FlowLayoutPanel HashRow(string label, TextBox box)
        {
            FlowLayoutPanel row = PanelUi.Toolbar();
            Label caption = PanelUi.Label(label, 9.5f, Typography.Weight.Regular, true);
            caption.Width = Draw.SI(80);
            FluentButton copy = PanelUi.Button(I18n.T("Copy"), 90, ButtonKind.Standard, () =>
            {
                if (!string.IsNullOrEmpty(box.Text))
                {
                    try { Clipboard.SetText(box.Text); } catch { }
                    SetStatus(I18n.T("Hash copied to clipboard."));
                }
            });
            row.Controls.AddRange(new Control[] { caption, box, copy });
            return row;
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(42, 38, 38, 38, 42, 30, 42, 0, 30);

            FlowLayoutPanel bar1 = PanelUi.Toolbar();
            FluentButton pick = PanelUi.Button(I18n.T("Pick File..."), 150,
                ButtonKind.Primary, PickFile);
            Hover(pick,
                "What it does: computes SHA-256, SHA-1 and MD5 of one file in a single read pass. You can also drag and drop a file onto this tab.\nCaution: MD5 and SHA-1 are shown for compatibility only - use SHA-256 to verify downloads.",
                "Tính SHA-256, SHA-1 và MD5 của một tệp trong một lần đọc. Có thể kéo thả tệp vào tab này. MD5/SHA-1 chỉ để tương thích - dùng SHA-256 để kiểm chứng.");
            _fileBox = new TextBox {
                Width = Draw.SI(520),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _hashBtn = PanelUi.Button(I18n.T("Compute Hash"), 170,
                ButtonKind.Standard, () => HashFile(_fileBox.Text));
            bar1.Controls.AddRange(new Control[] { pick, _fileBox, _hashBtn });
            root.Controls.Add(bar1, 0, 0);

            _sha256Box = ReadBox();
            _sha1Box = ReadBox();
            _md5Box = ReadBox();
            root.Controls.Add(HashRow("SHA-256", _sha256Box), 0, 1);
            root.Controls.Add(HashRow("SHA-1", _sha1Box), 0, 2);
            root.Controls.Add(HashRow("MD5", _md5Box), 0, 3);

            FlowLayoutPanel verifyRow = PanelUi.Toolbar();
            Label verifyCaption = PanelUi.Label(I18n.T("Expected:"), 9.5f,
                Typography.Weight.Regular, true);
            verifyCaption.Width = Draw.SI(80);
            _expectedBox = new TextBox {
                Width = Draw.SI(520),
                Height = Draw.SI(30),
                Font = Typography.GetMono(9.5f),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _expectedBox.TextChanged += (s, e) => RefreshVerify();
            Hover(_expectedBox,
                "What it does: paste the publisher's SHA-256 (or SHA-1/MD5) here; the result below compares it with the computed hash.",
                "Dán SHA-256 (hoặc SHA-1/MD5) của nhà phát hành vào đây để so sánh với hash đã tính.");
            _verifyLabel = PanelUi.Label(string.Empty, 10f, Typography.Weight.Regular, false);
            verifyRow.Controls.AddRange(new Control[] { verifyCaption, _expectedBox, _verifyLabel });
            root.Controls.Add(verifyRow, 0, 4);
            root.Controls.Add(PanelUi.Label(
                I18n.T("Duplicate finder - read-only, nothing is deleted automatically. Double-click a row to open its folder."),
                9.5f, Typography.Weight.Regular, true), 0, 5);

            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            FluentButton browse = PanelUi.Button(I18n.T("Pick Folder..."), 160,
                ButtonKind.Primary, PickFolder);
            _folderBox = new TextBox {
                Width = Draw.SI(520),
                Height = Draw.SI(30),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _scanBtn = PanelUi.Button(I18n.T("Find Duplicates"), 180,
                ButtonKind.Standard, ScanDuplicates);
            _cancelBtn = PanelUi.Button(I18n.T("Cancel"), 110,
                ButtonKind.Standard, CancelWork);
            _cancelBtn.Enabled = false;
            Hover(_scanBtn,
                "What it does: scans the folder (including subfolders), groups files by size, then confirms duplicates by SHA-256 and shows reclaimable space.\nCaution: read-only - review the list and delete manually in Explorer if you decide to. Shortcuts/symlinks are skipped.",
                "Quét thư mục gồm thư mục con, nhóm theo dung lượng rồi xác nhận trùng bằng SHA-256. Chỉ đọc - không tự xóa; hãy xem danh sách và tự xóa trong Explorer nếu muốn.");
            bar2.Controls.AddRange(new Control[] { browse, _folderBox, _scanBtn, _cancelBtn });
            root.Controls.Add(bar2, 0, 6);

            _list = PanelUi.ListView(
                new[] { I18n.T("Group"), I18n.T("File"), I18n.T("Size"), "SHA-256" },
                new[] { 90, 560, 120, 260 });
            _list.DoubleClick += OpenSelectedInExplorer;
            root.Controls.Add(_list, 0, 7);

            _status = PanelUi.Label(I18n.T("Ready. Drop a file to hash it, or a folder to scan for duplicates."),
                9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 8);
            Controls.Add(root);
        }

        // Keep long path/hash boxes inside the visible width at
        // narrow window sizes and 125/150% DPI; toolbars wrap.
        void FitWidths()
        {
            int available = ClientSize.Width - Draw.SI(220);
            if (available < Draw.SI(220)) available = Draw.SI(220);
            if (available > Draw.SI(640)) available = Draw.SI(640);
            foreach (TextBox box in new[] { _fileBox, _sha256Box, _sha1Box,
                _md5Box, _expectedBox, _folderBox })
                if (box != null) box.Width = available;
        }

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _status.Text = text; });
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            PanelUi.Ui(this, () =>
            {
                _hashBtn.Enabled = !busy;
                _scanBtn.Enabled = !busy;
                _cancelBtn.Enabled = busy;
            });
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            string[] paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0 || _busy) return;
            if (Directory.Exists(paths[0]))
            {
                _folderBox.Text = paths[0];
                ScanDuplicates();
            }
            else if (File.Exists(paths[0]))
            {
                _fileBox.Text = paths[0];
                HashFile(paths[0]);
            }
        }

        void PickFile()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = I18n.T("Pick File...");
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _fileBox.Text = dialog.FileName;
                    HashFile(dialog.FileName);
                }
            }
        }

        void PickFolder()
        {
            string picked = FolderPicker.ShowDialog(this, I18n.T("Pick Folder..."),
                string.IsNullOrWhiteSpace(_folderBox.Text) ? null : _folderBox.Text);
            if (!string.IsNullOrEmpty(picked)) _folderBox.Text = picked;
        }

        void CancelWork()
        {
            if (_cts != null) _cts.Cancel();
        }

        async void HashFile(string path)
        {
            if (_busy) return;
            path = (path ?? string.Empty).Trim().Trim('"');
            if (!File.Exists(path))
            {
                SetStatus(I18n.T("File not found - pick or drop an existing file."));
                return;
            }
            SetBusy(true);
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            SetStatus(I18n.T("Hashing..."));
            try
            {
                FileHashHelper.HashResult result = await Task.Run(() =>
                    FileHashHelper.ComputeHashes(path, token, bytes =>
                        SetStatus(I18n.T("Hashing...") + " " + PanelUi.FormatBytes(bytes))));
                PanelUi.Ui(this, () =>
                {
                    _sha256Box.Text = result.Sha256;
                    _sha1Box.Text = result.Sha1;
                    _md5Box.Text = result.Md5;
                    RefreshVerify();
                });
                SetStatus(I18n.T("Done.") + " " + Path.GetFileName(path) +
                    " (" + PanelUi.FormatBytes(result.Size) + ")");
            }
            catch (OperationCanceledException)
            {
                SetStatus(I18n.T("Cancelled. No file was changed."));
            }
            catch (Exception ex)
            {
                SetStatus(I18n.T("Could not read the file:") + " " + ex.Message);
            }
            finally { SetBusy(false); }
        }

        void RefreshVerify()
        {
            string expected = (_expectedBox.Text ?? string.Empty).Trim().ToLowerInvariant()
                .Replace(" ", string.Empty).Replace("-", string.Empty);
            if (expected.Length == 0) { _verifyLabel.Text = string.Empty; return; }
            bool match = expected == _sha256Box.Text || expected == _sha1Box.Text ||
                expected == _md5Box.Text;
            bool computed = _sha256Box.Text.Length > 0;
            _verifyLabel.Text = !computed
                ? I18n.T("Compute a hash first.")
                : match ? I18n.T("MATCH") : I18n.T("MISMATCH");
            _verifyLabel.ForeColor = match
                ? ThemeManager.Current.Success
                : ThemeManager.Current.Danger;
        }

        async void ScanDuplicates()
        {
            if (_busy) return;
            string folder = (_folderBox.Text ?? string.Empty).Trim().Trim('"');
            if (!Directory.Exists(folder))
            {
                SetStatus(I18n.T("Folder not found - pick or drop an existing folder."));
                return;
            }
            SetBusy(true);
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            PanelUi.Ui(this, () => _list.Items.Clear());
            SetStatus(I18n.T("Scanning..."));
            try
            {
                FileHashHelper.DuplicateScanResult result = await Task.Run(() =>
                    FileHashHelper.FindDuplicates(folder, token, text => SetStatus(text)));
                PanelUi.Ui(this, () =>
                {
                    _list.BeginUpdate();
                    int groupNumber = 0;
                    foreach (FileHashHelper.DuplicateGroup group in result.Groups)
                    {
                        groupNumber++;
                        foreach (string file in group.Files)
                        {
                            ListViewItem item = new ListViewItem(groupNumber.ToString());
                            item.SubItems.Add(file);
                            item.SubItems.Add(PanelUi.FormatBytes(group.Size));
                            item.SubItems.Add(group.Sha256.Substring(0, 16) + "...");
                            item.Tag = file;
                            _list.Items.Add(item);
                        }
                    }
                    _list.EndUpdate();
                });
                SetStatus(string.Format(
                    I18n.T("{0} duplicate group(s), {1} reclaimable. {2} file(s) scanned, {3} hashed, {4} skipped/error(s). Nothing was deleted."),
                    result.Groups.Count, PanelUi.FormatBytes(result.ReclaimableBytes),
                    result.FilesSeen, result.FilesHashed, result.Errors));
            }
            catch (OperationCanceledException)
            {
                SetStatus(I18n.T("Cancelled. No file was changed."));
            }
            catch (Exception ex)
            {
                SetStatus(I18n.T("Scan failed:") + " " + ex.Message);
            }
            finally { SetBusy(false); }
        }

        void OpenSelectedInExplorer(object sender, EventArgs e)
        {
            if (_list.SelectedItems.Count == 0) return;
            string file = _list.SelectedItems[0].Tag as string;
            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return;
            try { Process.Start("explorer.exe", "/select,\"" + file + "\""); }
            catch { }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
