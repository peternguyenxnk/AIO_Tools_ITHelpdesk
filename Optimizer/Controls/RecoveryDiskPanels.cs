using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// UI for supplementary batch D. Placement (no orphan top-level
    /// tabs): FileRecoveryPanel lives in Cleanup &amp; Files;
    /// DiskBenchmarkPanel + PartitionViewerPanel live inside Disk
    /// Health (Hardware); RamGuidancePanel lives in Hardware /
    /// Diagnostics. None of these panels adds its own About tab:
    /// About content is merged into the host workspace's single
    /// global About (Cleanup &amp; Files / Hardware), per standing rule.
    /// Layout uses PanelUi rows/toolbars (wrap + auto-height) so text
    /// cannot overlap or clip at 100-150% DPI or narrow windows.
    /// </summary>
    internal static class RecoveryDiskUi {
        internal static string L(string en, string vn, string zh)
        {
            return RecoveryDiskHelper.L(en, vn, zh);
        }

        internal static Label WrapLabel(string text, float size, bool secondary)
        {
            Label label = PanelUi.Label(text, size, Typography.Weight.Regular, secondary);
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            return label;
        }

        internal static TextBox PathBox(string initial)
        {
            return new TextBox {
                Text = initial ?? "",
                Width = Draw.SI(280),
                Font = Typography.GetMono(9f, System.Drawing.FontStyle.Regular),
                Margin = new Padding(0, Draw.SI(3), Draw.SI(8), Draw.SI(4))
            };
        }

        internal static bool Confirm(IWin32Window owner, string text, string caption)
        {
            return MessageBox.Show(owner, text, caption,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        internal static bool IsExecutableName(string name)
        {
            string ext = Path.GetExtension(name ?? "").ToLowerInvariant();
            return ext == ".exe" || ext == ".bat" || ext == ".cmd" ||
                   ext == ".ps1" || ext == ".msi" || ext == ".scr" ||
                   ext == ".com" || ext == ".jar" || ext == ".vbs" ||
                   ext == ".js" || ext == ".dll";
        }

        internal static string ExecutableWarning(string name)
        {
            return IsExecutableName(name)
                ? L("\r\n\r\nWARNING: this is an executable/script file. Restoring is safe, but do not run it unless you know exactly where it came from; scan it first.",
                    "\r\n\r\nCẢNH BÁO: đây là file thực thi/script. Khôi phục thì an toàn, nhưng đừng chạy nếu không biết rõ nguồn gốc; hãy quét trước.",
                    "\r\n\r\n警告：这是可执行/脚本文件。恢复本身安全，但除非确切知道来源，否则不要运行；请先扫描。")
                : "";
        }
    }

    /// <summary>Cleanup &amp; Files &gt; File Recovery: Recycle Bin +
    /// Shadow Copy restore to a chosen folder, never overwriting.</summary>
    internal sealed class FileRecoveryPanel : UserControl, IThemeable {
        static string L(string en, string vn, string zh)
        { return RecoveryDiskUi.L(en, vn, zh); }

        readonly PanelUi.BufferedListView _recycleList;
        readonly PanelUi.BufferedListView _shadowList;
        readonly ComboBox _shadowCombo;
        readonly TextBox _recycleDest;
        readonly TextBox _shadowDest;
        readonly TextBox _shadowPath;
        readonly Label _recycleStatus;
        readonly Label _shadowStatus;
        List<RecoveryDiskHelper.RecycleItem> _recycleItems =
            new List<RecoveryDiskHelper.RecycleItem>();
        List<RecoveryDiskHelper.ShadowCopyInfo> _shadows =
            new List<RecoveryDiskHelper.ShadowCopyInfo>();
        List<RecoveryDiskHelper.ShadowEntry> _shadowEntries =
            new List<RecoveryDiskHelper.ShadowEntry>();
        CancellationTokenSource _cts;
        bool _busy;
        bool _loadedOnce;

        public FileRecoveryPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));

            // ---- Recycle Bin page ----
            var recyclePage = new TabPage(L("Recycle Bin", "Thùng rác", "回收站"));
            TableLayoutPanel recycleRoot = PanelUi.Rows(52, 40, 40, 0, 30);
            recycleRoot.Controls.Add(RecoveryDiskUi.WrapLabel(L(
                "Files still in the Recycle Bin on any drive. Restore copies to the folder you choose (or back to the original folder) and never overwrites: a numbered copy is made on a name clash. Stop writing to the drive if you still hope to recover more.",
                "File còn trong Thùng rác trên mọi ổ. Khôi phục sẽ copy tới thư mục bạn chọn (hoặc về thư mục gốc) và không bao giờ ghi đè: trùng tên sẽ tạo bản đánh số. Hãy dừng ghi lên ổ nếu còn muốn cứu thêm.",
                "仍在任意驱动器回收站中的文件。恢复会复制到您选择的文件夹（或原文件夹），永不覆盖：重名时创建编号副本。若还希望恢复更多，请停止向该驱动器写入。"),
                9.5f, true), 0, 0);
            FlowLayoutPanel recycleBar = PanelUi.Toolbar();
            recycleBar.Controls.Add(PanelUi.Button(L("Refresh", "Làm mới", "刷新"),
                110, ButtonKind.Primary, RefreshRecycle));
            recycleBar.Controls.Add(PanelUi.Button(
                L("Restore to chosen folder", "Khôi phục tới thư mục đã chọn", "恢复到所选文件夹"),
                210, ButtonKind.Standard, () => RestoreRecycle(false)));
            recycleBar.Controls.Add(PanelUi.Button(
                L("Restore to original folder", "Khôi phục về thư mục gốc", "恢复到原文件夹"),
                210, ButtonKind.Standard, () => RestoreRecycle(true)));
            recycleBar.Controls.Add(PanelUi.Button(L("Cancel", "Hủy", "取消"),
                90, ButtonKind.Subtle, CancelWork));
            recycleRoot.Controls.Add(recycleBar, 0, 1);
            FlowLayoutPanel recycleDestBar = PanelUi.Toolbar();
            recycleDestBar.Controls.Add(PanelUi.Label(
                L("Destination folder", "Thư mục đích", "目标文件夹"),
                9.5f, Typography.Weight.Regular, true));
            _recycleDest = RecoveryDiskUi.PathBox(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            recycleDestBar.Controls.Add(_recycleDest);
            recycleDestBar.Controls.Add(PanelUi.Button(L("Browse…", "Chọn…", "浏览…"),
                90, ButtonKind.Standard, () => BrowseInto(_recycleDest)));
            recycleRoot.Controls.Add(recycleDestBar, 0, 2);
            _recycleList = PanelUi.ListView(new[] {
                L("Name", "Tên", "名称"), L("Original path", "Đường dẫn gốc", "原始路径"),
                L("Size", "Dung lượng", "大小"), L("Deleted", "Đã xóa", "删除时间"),
                L("Drive", "Ổ", "驱动器")
            }, new[] { 220, 420, 110, 150, 70 });
            recycleRoot.Controls.Add(_recycleList, 0, 3);
            _recycleStatus = RecoveryDiskUi.WrapLabel("", 9f, true);
            recycleRoot.Controls.Add(_recycleStatus, 0, 4);
            recyclePage.Controls.Add(recycleRoot);

            // ---- Shadow Copy page ----
            var shadowPage = new TabPage(L("Shadow Copy (Previous Versions)",
                "Shadow Copy (Phiên bản trước)", "卷影副本（以前的版本）"));
            TableLayoutPanel shadowRoot = PanelUi.Rows(52, 40, 40, 40, 0, 30);
            shadowRoot.Controls.Add(RecoveryDiskUi.WrapLabel(L(
                "Read-only snapshots Windows already took (System Restore / File History / Previous Versions). Pick a snapshot, browse a folder path inside it (for example Users\\YourName\\Documents), then copy a file or folder out. Snapshots are never modified; if the list is empty, protection may be off or you may need administrator rights.",
                "Bản chụp chỉ đọc Windows đã tạo sẵn (System Restore / File History / Previous Versions). Chọn một bản chụp, duyệt đường dẫn thư mục bên trong (ví dụ Users\\TenBan\\Documents), rồi copy file/thư mục ra. Bản chụp không bao giờ bị sửa; nếu danh sách trống, bảo vệ có thể đang tắt hoặc cần quyền quản trị.",
                "Windows 已创建的只读快照（系统还原/文件历史记录/以前的版本）。选择快照，浏览其中的文件夹路径（例如 Users\\您的名称\\Documents），然后复制文件或文件夹出来。快照永不修改；若列表为空，保护可能已关闭，或需要管理员权限。"),
                9.5f, true), 0, 0);
            FlowLayoutPanel shadowBar = PanelUi.Toolbar();
            shadowBar.Controls.Add(PanelUi.Button(
                L("Refresh snapshots", "Làm mới bản chụp", "刷新快照"),
                170, ButtonKind.Primary, RefreshShadows));
            _shadowCombo = PanelUi.Combo(new string[0], 0, 320);
            shadowBar.Controls.Add(_shadowCombo);
            shadowBar.Controls.Add(PanelUi.Button(L("Cancel", "Hủy", "取消"),
                90, ButtonKind.Subtle, CancelWork));
            shadowRoot.Controls.Add(shadowBar, 0, 1);
            FlowLayoutPanel shadowPathBar = PanelUi.Toolbar();
            shadowPathBar.Controls.Add(PanelUi.Label(
                L("Folder in snapshot", "Thư mục trong bản chụp", "快照内文件夹"),
                9.5f, Typography.Weight.Regular, true));
            _shadowPath = RecoveryDiskUi.PathBox("");
            shadowPathBar.Controls.Add(_shadowPath);
            shadowPathBar.Controls.Add(PanelUi.Button(L("List folder", "Liệt kê", "列出文件夹"),
                120, ButtonKind.Standard, ListShadowFolder));
            shadowPathBar.Controls.Add(PanelUi.Button(L("Up one level", "Lên một cấp", "上一级"),
                130, ButtonKind.Standard, ShadowUp));
            shadowRoot.Controls.Add(shadowPathBar, 0, 2);
            FlowLayoutPanel shadowDestBar = PanelUi.Toolbar();
            shadowDestBar.Controls.Add(PanelUi.Label(
                L("Destination folder", "Thư mục đích", "目标文件夹"),
                9.5f, Typography.Weight.Regular, true));
            _shadowDest = RecoveryDiskUi.PathBox(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            shadowDestBar.Controls.Add(_shadowDest);
            shadowDestBar.Controls.Add(PanelUi.Button(L("Browse…", "Chọn…", "浏览…"),
                90, ButtonKind.Standard, () => BrowseInto(_shadowDest)));
            shadowDestBar.Controls.Add(PanelUi.Button(
                L("Restore selected to chosen folder", "Khôi phục mục đã chọn tới thư mục đích",
                  "将所选恢复到目标文件夹"),
                260, ButtonKind.Primary, RestoreShadow));
            shadowRoot.Controls.Add(shadowDestBar, 0, 3);
            _shadowList = PanelUi.ListView(new[] {
                L("Name", "Tên", "名称"), L("Type", "Loại", "类型"),
                L("Size", "Dung lượng", "大小"), L("Path in snapshot", "Đường dẫn trong bản chụp", "快照内路径")
            }, new[] { 260, 110, 120, 420 });
            _shadowList.DoubleClick += (s, e) => OpenShadowEntry();
            shadowRoot.Controls.Add(_shadowList, 0, 4);
            _shadowStatus = RecoveryDiskUi.WrapLabel("", 9f, true);
            shadowRoot.Controls.Add(_shadowStatus, 0, 5);
            shadowPage.Controls.Add(shadowRoot);

            TableLayoutPanel root = PanelUi.Rows(74, 0);
            root.Controls.Add(PanelUi.Header(
                L("UTILITIES & FILES", "TIỆN ÍCH & TỆP", "实用工具与文件"),
                L("File Recovery", "Khôi phục file", "文件恢复"),
                L("Basic, honest recovery: Recycle Bin and Shadow Copy only. No sector scanning - a file already overwritten on disk cannot be brought back here.",
                  "Khôi phục cơ bản, trung thực: chỉ Thùng rác và Shadow Copy. Không quét sector - file đã bị ghi đè trên đĩa thì không cứu được ở đây.",
                  "基础、诚实的恢复：仅回收站和卷影副本。不扫描扇区 - 已在磁盘上被覆盖的文件无法在此找回。"),
                ModuleKind.Maintenance), 0, 0);
            root.Controls.Add(PanelUi.Tabs(recyclePage, shadowPage), 0, 1);
            Controls.Add(root);
            ApplyTheme(ThemeManager.Current);
            VisibleChanged += (s, e) => {
                if (Visible && !_loadedOnce) {
                    _loadedOnce = true;
                    RefreshRecycle();
                    RefreshShadows();
                }
            };
        }

        void BrowseInto(TextBox box)
        {
            string picked = FolderPicker.ShowDialog(this,
                L("Choose destination folder", "Chọn thư mục đích", "选择目标文件夹"),
                box.Text);
            if (!string.IsNullOrEmpty(picked)) box.Text = picked;
        }

        void CancelWork()
        {
            if (_cts != null) _cts.Cancel();
        }

        bool BeginWork(Label status, string text)
        {
            if (_busy) return false;
            _busy = true;
            _cts = new CancellationTokenSource();
            status.Text = text;
            return true;
        }

        void EndWork()
        {
            _busy = false;
            if (_cts != null) { _cts.Dispose(); _cts = null; }
        }

        void RefreshRecycle()
        {
            if (!BeginWork(_recycleStatus, L("Reading Recycle Bin…",
                "Đang đọc Thùng rác…", "正在读取回收站…"))) return;
            Task.Run(() => {
                int skipped;
                List<RecoveryDiskHelper.RecycleItem> items =
                    RecoveryDiskHelper.ListRecycleBin(out skipped);
                return new KeyValuePair<List<RecoveryDiskHelper.RecycleItem>, int>(items, skipped);
            }).ContinueWith(t => PanelUi.Ui(this, () => {
                EndWork();
                if (t.IsFaulted) {
                    _recycleStatus.Text = t.Exception.GetBaseException().Message;
                    return;
                }
                _recycleItems = t.Result.Key;
                _recycleList.BeginUpdate();
                _recycleList.Items.Clear();
                foreach (RecoveryDiskHelper.RecycleItem item in _recycleItems) {
                    var row = new ListViewItem(item.Name + (item.IsDirectory ? "  [folder]" : ""));
                    row.SubItems.Add(item.OriginalPath);
                    row.SubItems.Add(PanelUi.FormatBytes(item.SizeBytes));
                    row.SubItems.Add(item.HasDeletedTime
                        ? item.DeletedLocal.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                        : "N/A");
                    row.SubItems.Add(item.Drive);
                    _recycleList.Items.Add(row);
                }
                _recycleList.EndUpdate();
                _recycleStatus.Text = L("Items found: ", "Số mục tìm thấy: ", "找到项目：") +
                    _recycleItems.Count +
                    (t.Result.Value > 0
                        ? L(" · skipped/unreadable: ", " · bỏ qua/không đọc được: ",
                            " · 跳过/不可读：") + t.Result.Value
                        : "");
            }));
        }

        RecoveryDiskHelper.RecycleItem SelectedRecycle()
        {
            if (_recycleList.SelectedIndices.Count == 0) return null;
            int index = _recycleList.SelectedIndices[0];
            return index >= 0 && index < _recycleItems.Count ? _recycleItems[index] : null;
        }

        void RestoreRecycle(bool toOriginal)
        {
            RecoveryDiskHelper.RecycleItem item = SelectedRecycle();
            if (item == null) {
                _recycleStatus.Text = L("Select an item first.",
                    "Hãy chọn một mục trước.", "请先选择一个项目。");
                return;
            }
            string dest = toOriginal
                ? Path.GetDirectoryName(item.OriginalPath)
                : _recycleDest.Text.Trim();
            if (string.IsNullOrEmpty(dest)) {
                _recycleStatus.Text = L("Choose a destination folder first.",
                    "Hãy chọn thư mục đích trước.", "请先选择目标文件夹。");
                return;
            }
            string prompt = L("Restore \"", "Khôi phục \"", "恢复 \"") + item.Name +
                L("\" to:\r\n", "\" tới:\r\n", "\" 到：\r\n") + dest +
                L("\r\n\r\nNothing is overwritten; a numbered copy is made if the name already exists.",
                  "\r\n\r\nKhông ghi đè gì cả; trùng tên sẽ tạo bản đánh số.",
                  "\r\n\r\n不会覆盖任何内容；重名时创建编号副本。") +
                RecoveryDiskUi.ExecutableWarning(item.Name);
            if (!RecoveryDiskUi.Confirm(this, prompt,
                    L("Restore from Recycle Bin", "Khôi phục từ Thùng rác", "从回收站恢复")))
                return;
            if (!BeginWork(_recycleStatus, L("Restoring…", "Đang khôi phục…", "恢复中…")))
                return;
            CancellationToken token = _cts.Token;
            Task.Run(() => RecoveryDiskHelper.RestoreRecycleItem(item, dest, token))
                .ContinueWith(t => PanelUi.Ui(this, () => {
                    EndWork();
                    _recycleStatus.Text = t.IsFaulted
                        ? t.Exception.GetBaseException().Message
                        : t.Result.Message;
                    if (!t.IsFaulted && t.Result.Ok) RefreshRecycle();
                }));
        }

        void RefreshShadows()
        {
            if (!BeginWork(_shadowStatus, L("Reading shadow copies…",
                "Đang đọc shadow copy…", "正在读取卷影副本…"))) return;
            Task.Run(() => {
                string error;
                List<RecoveryDiskHelper.ShadowCopyInfo> list =
                    RecoveryDiskHelper.ListShadowCopies(out error);
                return new KeyValuePair<List<RecoveryDiskHelper.ShadowCopyInfo>, string>(list, error);
            }).ContinueWith(t => PanelUi.Ui(this, () => {
                EndWork();
                if (t.IsFaulted) {
                    _shadowStatus.Text = t.Exception.GetBaseException().Message;
                    return;
                }
                _shadows = t.Result.Key;
                _shadowCombo.Items.Clear();
                foreach (RecoveryDiskHelper.ShadowCopyInfo copy in _shadows)
                    _shadowCombo.Items.Add(copy.Display);
                if (_shadowCombo.Items.Count > 0) _shadowCombo.SelectedIndex = 0;
                _shadowStatus.Text = _shadows.Count > 0
                    ? L("Snapshots found: ", "Số bản chụp: ", "找到快照：") + _shadows.Count +
                      L(". Enter a folder path and press List folder.",
                        ". Nhập đường dẫn thư mục rồi bấm Liệt kê.",
                        "。输入文件夹路径并按“列出文件夹”。")
                    : L("No shadow copies found. System protection may be off, or administrator rights are needed.",
                        "Không tìm thấy shadow copy. Bảo vệ hệ thống có thể đang tắt, hoặc cần quyền quản trị.",
                        "未找到卷影副本。系统保护可能已关闭，或需要管理员权限。") +
                      (t.Result.Value != null ? " (" + t.Result.Value + ")" : "");
            }));
        }

        RecoveryDiskHelper.ShadowCopyInfo SelectedShadow()
        {
            int index = _shadowCombo.SelectedIndex;
            return index >= 0 && index < _shadows.Count ? _shadows[index] : null;
        }

        void ListShadowFolder()
        {
            RecoveryDiskHelper.ShadowCopyInfo copy = SelectedShadow();
            if (copy == null) {
                _shadowStatus.Text = L("Select a snapshot first.",
                    "Hãy chọn một bản chụp trước.", "请先选择快照。");
                return;
            }
            string rel = RecoveryDiskHelper.NormalizeRelativePath(_shadowPath.Text);
            if (rel == null) {
                _shadowStatus.Text = L("Invalid folder path: use a relative path inside the snapshot, without a drive letter or \"..\".",
                    "Đường dẫn không hợp lệ: dùng đường dẫn tương đối trong bản chụp, không có ký tự ổ hay \"..\".",
                    "文件夹路径无效：请使用快照内的相对路径，不要带驱动器号或 \"..\"。");
                return;
            }
            if (!BeginWork(_shadowStatus, L("Listing snapshot folder…",
                "Đang liệt kê thư mục trong bản chụp…", "正在列出快照文件夹…"))) return;
            Task.Run(() => {
                string error;
                List<RecoveryDiskHelper.ShadowEntry> entries =
                    RecoveryDiskHelper.ListShadowFolder(copy, rel, out error);
                return new KeyValuePair<List<RecoveryDiskHelper.ShadowEntry>, string>(entries, error);
            }).ContinueWith(t => PanelUi.Ui(this, () => {
                EndWork();
                if (t.IsFaulted) {
                    _shadowStatus.Text = t.Exception.GetBaseException().Message;
                    return;
                }
                _shadowEntries = t.Result.Key;
                _shadowList.BeginUpdate();
                _shadowList.Items.Clear();
                foreach (RecoveryDiskHelper.ShadowEntry entry in _shadowEntries) {
                    var row = new ListViewItem(entry.Name);
                    row.SubItems.Add(entry.IsDirectory
                        ? L("Folder", "Thư mục", "文件夹") : L("File", "File", "文件"));
                    row.SubItems.Add(entry.SizeBytes >= 0
                        ? PanelUi.FormatBytes(entry.SizeBytes) : "—");
                    row.SubItems.Add(entry.RelativePath);
                    _shadowList.Items.Add(row);
                }
                _shadowList.EndUpdate();
                _shadowStatus.Text = t.Result.Value != null
                    ? L("Could not list that folder: ", "Không liệt kê được thư mục đó: ",
                        "无法列出该文件夹：") + t.Result.Value
                    : L("Entries: ", "Số mục: ", "项目数：") + _shadowEntries.Count +
                      L(" (double-click a folder to open it)",
                        " (bấm đúp thư mục để mở)", "（双击文件夹打开）");
            }));
        }

        void OpenShadowEntry()
        {
            if (_shadowList.SelectedIndices.Count == 0) return;
            int index = _shadowList.SelectedIndices[0];
            if (index < 0 || index >= _shadowEntries.Count) return;
            RecoveryDiskHelper.ShadowEntry entry = _shadowEntries[index];
            if (!entry.IsDirectory) return;
            _shadowPath.Text = entry.RelativePath;
            ListShadowFolder();
        }

        void ShadowUp()
        {
            string rel = RecoveryDiskHelper.NormalizeRelativePath(_shadowPath.Text) ?? "";
            int cut = rel.LastIndexOf('\\');
            _shadowPath.Text = cut > 0 ? rel.Substring(0, cut) : "";
            ListShadowFolder();
        }

        void RestoreShadow()
        {
            RecoveryDiskHelper.ShadowCopyInfo copy = SelectedShadow();
            if (copy == null || _shadowList.SelectedIndices.Count == 0) {
                _shadowStatus.Text = L("Select a snapshot and an entry first.",
                    "Hãy chọn bản chụp và một mục trước.", "请先选择快照和项目。");
                return;
            }
            int index = _shadowList.SelectedIndices[0];
            if (index < 0 || index >= _shadowEntries.Count) return;
            RecoveryDiskHelper.ShadowEntry entry = _shadowEntries[index];
            string dest = _shadowDest.Text.Trim();
            if (dest.Length == 0) {
                _shadowStatus.Text = L("Choose a destination folder first.",
                    "Hãy chọn thư mục đích trước.", "请先选择目标文件夹。");
                return;
            }
            string prompt = L("Copy \"", "Copy \"", "复制 \"") + entry.RelativePath +
                L("\" from the snapshot to:\r\n", "\" từ bản chụp tới:\r\n",
                  "\" 从快照到：\r\n") + dest +
                L("\r\n\r\nThe snapshot is not modified and nothing is overwritten.",
                  "\r\n\r\nBản chụp không bị sửa và không ghi đè gì cả.",
                  "\r\n\r\n快照不会被修改，也不会覆盖任何内容。") +
                RecoveryDiskUi.ExecutableWarning(entry.Name);
            if (!RecoveryDiskUi.Confirm(this, prompt,
                    L("Restore from Shadow Copy", "Khôi phục từ Shadow Copy", "从卷影副本恢复")))
                return;
            if (!BeginWork(_shadowStatus, L("Copying from snapshot…",
                "Đang copy từ bản chụp…", "正在从快照复制…"))) return;
            CancellationToken token = _cts.Token;
            Task.Run(() => RecoveryDiskHelper.RestoreFromShadow(
                    copy, entry.RelativePath, dest, token))
                .ContinueWith(t => PanelUi.Ui(this, () => {
                    EndWork();
                    _shadowStatus.Text = t.IsFaulted
                        ? t.Exception.GetBaseException().Message
                        : t.Result.Message;
                }));
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }

    /// <summary>Hardware &gt; Disk Health &gt; Performance: capped
    /// benchmark, read-only by default, write only after warning.</summary>
    internal sealed class DiskBenchmarkPanel : UserControl, IThemeable {
        static string L(string en, string vn, string zh)
        { return RecoveryDiskUi.L(en, vn, zh); }

        readonly TextBox _folder;
        readonly ComboBox _size;
        readonly CheckBox _write;
        readonly TextBox _results;
        readonly Label _status;
        readonly FluentButton _runBtn;
        readonly FluentButton _cancelBtn;
        CancellationTokenSource _cts;
        bool _busy;

        public DiskBenchmarkPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(52, 40, 40, 52, 0, 30);
            root.Controls.Add(RecoveryDiskUi.WrapLabel(L(
                "Sequential + random 4K speed on the drive holding the chosen folder. Default is read-only (reads the largest existing file, writes nothing). Results are indicative: cache, antivirus and other load affect them; compare only like-for-like runs.",
                "Tốc độ tuần tự + ngẫu nhiên 4K trên ổ chứa thư mục đã chọn. Mặc định chỉ đọc (đọc file có sẵn lớn nhất, không ghi gì). Kết quả chỉ tham khảo: cache, diệt virus và tải khác ảnh hưởng; chỉ so sánh các lần đo tương đương.",
                "所选文件夹所在驱动器的顺序 + 随机 4K 速度。默认为只读（读取最大的现有文件，不写入）。结果仅供参考：缓存、杀毒和其他负载会影响；仅比较同等条件的运行。"),
                9.5f, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Label(L("Folder on drive to test",
                "Thư mục trên ổ cần đo", "要测试驱动器上的文件夹"),
                9.5f, Typography.Weight.Regular, true));
            _folder = RecoveryDiskUi.PathBox(Path.GetTempPath());
            bar.Controls.Add(_folder);
            bar.Controls.Add(PanelUi.Button(L("Browse…", "Chọn…", "浏览…"),
                90, ButtonKind.Standard, Browse));
            bar.Controls.Add(PanelUi.Label(L("Test size", "Kích thước thử", "测试大小"),
                9.5f, Typography.Weight.Regular, true));
            _size = PanelUi.Combo(new[] { "64 MiB", "128 MiB", "256 MiB", "512 MiB", "1024 MiB" },
                2, 110);
            bar.Controls.Add(_size);
            root.Controls.Add(bar, 0, 1);
            FlowLayoutPanel bar2 = PanelUi.Toolbar();
            _write = PanelUi.Check(L(
                "Also run write test (writes a temp file, then deletes it)",
                "Chạy thêm test ghi (ghi file thử rồi xóa)",
                "同时运行写入测试（写入临时文件后删除）"), false);
            bar2.Controls.Add(_write);
            _runBtn = PanelUi.Button(L("Run benchmark", "Chạy đo tốc độ", "运行基准测试"),
                170, ButtonKind.Primary, Run);
            bar2.Controls.Add(_runBtn);
            _cancelBtn = PanelUi.Button(L("Cancel", "Hủy", "取消"),
                90, ButtonKind.Subtle, () => { if (_cts != null) _cts.Cancel(); });
            _cancelBtn.Enabled = false;
            bar2.Controls.Add(_cancelBtn);
            root.Controls.Add(bar2, 0, 2);
            root.Controls.Add(RecoveryDiskUi.WrapLabel(L(
                "SSD wear: every write test consumes a little of the drive's rated write life (TBW). The size is capped at 1 GiB and random writes at 2000 x 4K; do not loop this test. The write test also refuses to run without 256 MiB free headroom.",
                "Hao mòn SSD: mỗi test ghi tiêu tốn một ít tuổi thọ ghi định mức (TBW). Kích thước tối đa 1 GiB, ghi ngẫu nhiên tối đa 2000 x 4K; đừng chạy lặp. Test ghi cũng từ chối chạy nếu không còn 256 MiB trống dự phòng.",
                "SSD 磨损：每次写入测试都会消耗少量额定写入寿命 (TBW)。大小上限 1 GiB，随机写入上限 2000 x 4K；不要循环运行。若没有 256 MiB 可用余量，写入测试也会拒绝运行。"),
                9f, true), 0, 3);
            _results = PanelUi.LogBox(L("No run yet.", "Chưa chạy lần nào.", "尚未运行。"));
            root.Controls.Add(_results, 0, 4);
            _status = RecoveryDiskUi.WrapLabel("", 9f, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
            ApplyTheme(ThemeManager.Current);
        }

        void Browse()
        {
            string picked = FolderPicker.ShowDialog(this,
                L("Choose folder on the drive to test",
                  "Chọn thư mục trên ổ cần đo", "选择要测试驱动器上的文件夹"),
                _folder.Text);
            if (!string.IsNullOrEmpty(picked)) _folder.Text = picked;
        }

        int SelectedSizeMb()
        {
            int[] sizes = { 64, 128, 256, 512, 1024 };
            int index = _size.SelectedIndex;
            return sizes[index >= 0 && index < sizes.Length ? index : 2];
        }

        void Run()
        {
            if (_busy) return;
            string folder = _folder.Text.Trim();
            int sizeMb = SelectedSizeMb();
            bool write = _write.Checked;
            if (write && !RecoveryDiskUi.Confirm(this, L(
                    "Run the WRITE test in:\r\n", "Chạy test GHI trong:\r\n",
                    "在以下位置运行写入测试：\r\n") + folder +
                    L("\r\n\r\nIt writes one temp file of ", "\r\n\r\nSẽ ghi một file thử ",
                      "\r\n\r\n将写入一个临时文件，大小 ") + sizeMb + " MiB" +
                    L(", measures, then deletes it. This adds wear to an SSD and load to the drive. Continue?",
                      ", đo, rồi xóa. Việc này thêm hao mòn cho SSD và tải cho ổ. Tiếp tục?",
                      "，测量后删除。这会增加 SSD 磨损和驱动器负载。继续吗？"),
                    L("Disk write test", "Test ghi ổ cứng", "磁盘写入测试")))
                return;
            _busy = true;
            _runBtn.Enabled = false;
            _cancelBtn.Enabled = true;
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            _status.Text = L("Running…", "Đang chạy…", "运行中…");
            Task.Run(() => RecoveryDiskHelper.RunBenchmark(folder, sizeMb, write, token,
                    message => PanelUi.Ui(this, () => _status.Text = message)))
                .ContinueWith(t => PanelUi.Ui(this, () => {
                    _busy = false;
                    _runBtn.Enabled = true;
                    _cancelBtn.Enabled = false;
                    if (_cts != null) { _cts.Dispose(); _cts = null; }
                    if (t.IsFaulted) {
                        _status.Text = t.Exception.GetBaseException().Message;
                        return;
                    }
                    RecoveryDiskHelper.BenchmarkResult r = t.Result;
                    if (r.Error != null) {
                        _status.Text = r.Error;
                        _results.Text = r.Error;
                        return;
                    }
                    _status.Text = L("Done.", "Xong.", "完成。");
                    _results.Text = FormatResult(r);
                }));
        }

        static string Num(double value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        static string FormatResult(RecoveryDiskHelper.BenchmarkResult r)
        {
            var lines = new List<string> {
                L("Source: ", "Nguồn: ", "来源：") + r.SourceDescription,
                L("Test size: ", "Kích thước thử: ", "测试大小：") +
                    PanelUi.FormatBytes(r.TestBytes) +
                    (r.WroteTestFile
                        ? L(" (temp file written, then deleted)",
                            " (file thử đã ghi rồi xóa)", "（临时文件已写入后删除）")
                        : L(" (read-only, nothing written)",
                            " (chỉ đọc, không ghi gì)", "（只读，未写入）")),
                "",
                L("Sequential read:  ", "Đọc tuần tự:  ", "顺序读取：  ") +
                    Num(r.SequentialReadMBps) + " MiB/s",
            };
            if (r.SequentialWriteMBps.HasValue)
                lines.Add(L("Sequential write: ", "Ghi tuần tự: ", "顺序写入：") +
                    Num(r.SequentialWriteMBps.Value) + " MiB/s");
            lines.Add(L("Random 4K read:   ", "Đọc ngẫu nhiên 4K:   ", "随机 4K 读取：   ") +
                Num(r.RandomReadIops) + " IOPS · " +
                L("avg latency ", "độ trễ trung bình ", "平均延迟 ") +
                r.RandomReadLatencyMs.ToString("0.00", CultureInfo.InvariantCulture) + " ms");
            if (r.RandomWriteIops.HasValue)
                lines.Add(L("Random 4K write:  ", "Ghi ngẫu nhiên 4K:  ", "随机 4K 写入：  ") +
                    Num(r.RandomWriteIops.Value) + " IOPS");
            lines.Add("");
            lines.Add(L(
                "How to read this: sequential speed suits large files; 4K IOPS/latency suits Windows and app responsiveness. USB bridges, cache, antivirus, a nearly full or busy drive, and VM virtual disks all lower or distort results - this is not the vendor's advertised peak.",
                "Cách đọc: tốc độ tuần tự hợp file lớn; IOPS/độ trễ 4K hợp độ phản hồi Windows và ứng dụng. Bridge USB, cache, diệt virus, ổ gần đầy/bận và ổ ảo VM đều làm thấp hoặc sai lệch kết quả - đây không phải đỉnh quảng cáo của hãng.",
                "如何解读：顺序速度适合大文件；4K IOPS/延迟适合 Windows 和应用响应。USB 桥接、缓存、杀毒、几乎已满/忙碌的驱动器和 VM 虚拟磁盘都会降低或扭曲结果 - 这不是厂商宣传的峰值。"));
            return string.Join("\r\n", lines.ToArray());
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }

    /// <summary>Hardware &gt; Disk Health &gt; Partitions: read-only
    /// GPT/MBR partition viewer. No edit actions exist here.</summary>
    internal sealed class PartitionViewerPanel : UserControl, IThemeable {
        static string L(string en, string vn, string zh)
        { return RecoveryDiskUi.L(en, vn, zh); }

        readonly PanelUi.BufferedListView _list;
        readonly Label _status;
        bool _busy;
        bool _loadedOnce;

        public PartitionViewerPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(52, 40, 0, 30);
            root.Controls.Add(RecoveryDiskUi.WrapLabel(L(
                "Read-only view of disks and partitions (GPT/MBR, EFI/MSR/Recovery, file system, free space, BitLocker state when readable). This tab cannot create, delete, format or resize anything - use Windows Disk Management for changes, after a backup.",
                "Xem chỉ đọc ổ và phân vùng (GPT/MBR, EFI/MSR/Recovery, hệ thống file, dung lượng trống, trạng thái BitLocker khi đọc được). Tab này không tạo, xóa, format hay đổi kích thước được gì - muốn thay đổi hãy dùng Disk Management của Windows, sau khi sao lưu.",
                "只读查看磁盘和分区（GPT/MBR、EFI/MSR/Recovery、文件系统、可用空间、可读时的 BitLocker 状态）。此选项卡不能创建、删除、格式化或调整任何内容 - 更改请使用 Windows 磁盘管理，并先备份。"),
                9.5f, true), 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Button(L("Refresh", "Làm mới", "刷新"),
                110, ButtonKind.Primary, RefreshPartitions));
            bar.Controls.Add(PanelUi.Button(
                L("Open Windows Disk Management", "Mở Disk Management của Windows",
                  "打开 Windows 磁盘管理"),
                260, ButtonKind.Standard, OpenDiskManagement));
            root.Controls.Add(bar, 0, 1);
            _list = PanelUi.ListView(new[] {
                L("Disk", "Ổ", "磁盘"), L("Style", "Kiểu", "样式"), "#",
                L("Letter", "Ký tự", "盘符"), L("Type", "Loại", "类型"),
                "FS", L("Label", "Nhãn", "标签"), L("Size", "Dung lượng", "大小"),
                L("Free", "Trống", "可用"), L("Flags", "Cờ", "标志")
            }, new[] { 220, 70, 40, 70, 150, 80, 140, 110, 110, 200 });
            root.Controls.Add(_list, 0, 2);
            _status = RecoveryDiskUi.WrapLabel("", 9f, true);
            root.Controls.Add(_status, 0, 3);
            Controls.Add(root);
            ApplyTheme(ThemeManager.Current);
            VisibleChanged += (s, e) => {
                if (Visible && !_loadedOnce) { _loadedOnce = true; RefreshPartitions(); }
            };
        }

        void OpenDiskManagement()
        {
            try {
                Process.Start(new ProcessStartInfo("diskmgmt.msc") { UseShellExecute = true });
            } catch (Exception ex) {
                _status.Text = ex.Message;
            }
        }

        void RefreshPartitions()
        {
            if (_busy) return;
            _busy = true;
            _status.Text = L("Reading partitions (read-only)…",
                "Đang đọc phân vùng (chỉ đọc)…", "正在读取分区（只读）…");
            Task.Run(() => {
                string error;
                List<RecoveryDiskHelper.PartitionRow> rows =
                    RecoveryDiskHelper.ListPartitions(out error);
                return new KeyValuePair<List<RecoveryDiskHelper.PartitionRow>, string>(rows, error);
            }).ContinueWith(t => PanelUi.Ui(this, () => {
                _busy = false;
                if (t.IsFaulted) {
                    _status.Text = t.Exception.GetBaseException().Message;
                    return;
                }
                _list.BeginUpdate();
                _list.Items.Clear();
                foreach (RecoveryDiskHelper.PartitionRow row in t.Result.Key) {
                    var item = new ListViewItem(row.Disk);
                    item.SubItems.Add(row.Style);
                    item.SubItems.Add(row.PartitionNumber.ToString(CultureInfo.InvariantCulture));
                    item.SubItems.Add(row.DriveLetter);
                    item.SubItems.Add(row.Type);
                    item.SubItems.Add(row.FileSystem.Length > 0 ? row.FileSystem : "N/A");
                    item.SubItems.Add(row.Label);
                    item.SubItems.Add(PanelUi.FormatBytes(row.SizeBytes));
                    item.SubItems.Add(row.FreeBytes >= 0
                        ? PanelUi.FormatBytes(row.FreeBytes) : "N/A");
                    item.SubItems.Add(row.Flags);
                    _list.Items.Add(item);
                }
                _list.EndUpdate();
                _status.Text = t.Result.Value != null
                    ? L("Could not read partitions: ", "Không đọc được phân vùng: ",
                        "无法读取分区：") + t.Result.Value
                    : L("Partitions found: ", "Số phân vùng: ", "找到分区：") +
                      t.Result.Key.Count + " · " +
                      DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            }));
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }

    /// <summary>Hardware &gt; Diagnostics &gt; RAM Test Guidance:
    /// official boot-time memory tests, with restart warnings. The
    /// in-Windows RAM stress stays in the CPU &amp; RAM Stress tab.</summary>
    internal sealed class RamGuidancePanel : UserControl, IThemeable {
        static string L(string en, string vn, string zh)
        { return RecoveryDiskUi.L(en, vn, zh); }

        readonly Label _status;

        public RamGuidancePanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(10), Draw.SI(8), Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(0, 40, 30);
            TextBox guide = PanelUi.LogBox(GuideText());
            guide.Font = Typography.Get(10f, Typography.Weight.Regular);
            root.Controls.Add(guide, 0, 0);
            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Button(
                L("Open Windows Memory Diagnostic…", "Mở Windows Memory Diagnostic…",
                  "打开 Windows 内存诊断…"),
                300, ButtonKind.Primary, OpenMemoryDiagnostic));
            bar.Controls.Add(PanelUi.Button(
                L("MemTest86 official page", "Trang chính thức MemTest86", "MemTest86 官方页面"),
                240, ButtonKind.Standard, () => OpenUrl("https://www.memtest86.com/")));
            bar.Controls.Add(PanelUi.Button(
                L("MemTest86+ official page", "Trang chính thức MemTest86+", "MemTest86+ 官方页面"),
                240, ButtonKind.Standard, () => OpenUrl("https://memtest.org/")));
            root.Controls.Add(bar, 0, 1);
            _status = RecoveryDiskUi.WrapLabel("", 9f, true);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
            ApplyTheme(ThemeManager.Current);
        }

        static string GuideText()
        {
            return string.Join("\r\n\r\n", new[] {
                L("WHEN TO TEST RAM", "KHI NÀO CẦN TEST RAM", "何时测试内存"),
                L("Random blue screens (especially MEMORY_MANAGEMENT / PAGE_FAULT_IN_NONPAGED_AREA), apps crashing at random, corrupted downloads or archives, and errors right after adding RAM sticks all point at memory. The in-Windows RAM stress in tab 2 is a quick smoke test, but Windows itself occupies part of RAM and cannot test the memory it stands on - a boot-time test is the trustworthy check.",
                  "Màn hình xanh ngẫu nhiên (đặc biệt MEMORY_MANAGEMENT / PAGE_FAULT_IN_NONPAGED_AREA), ứng dụng sập ngẫu nhiên, file tải/nén bị hỏng, và lỗi ngay sau khi gắn thêm thanh RAM đều gợi ý bộ nhớ. Test RAM trong Windows ở tab 2 chỉ là kiểm tra nhanh, vì Windows chiếm một phần RAM và không test được phần nó đang đứng - test lúc khởi động mới đáng tin.",
                  "随机蓝屏（尤其是 MEMORY_MANAGEMENT / PAGE_FAULT_IN_NONPAGED_AREA）、应用随机崩溃、下载或压缩包损坏，以及加内存条后立即出错，都指向内存。选项卡 2 中的 Windows 内内存压力只是快速冒烟测试，因为 Windows 本身占用部分内存，无法测试它所站的内存 - 开机时测试才是可信检查。"),
                L("OPTION 1 - WINDOWS MEMORY DIAGNOSTIC (BUILT IN)",
                  "CÁCH 1 - WINDOWS MEMORY DIAGNOSTIC (CÓ SẴN)",
                  "选项 1 - WINDOWS 内存诊断（内置）"),
                L("Save all work first: the tool schedules a restart, tests RAM before Windows loads (Basic/Standard/Extended, F1 for options), then boots back and shows the result in a notification and in Event Viewer (MemoryDiagnostics-Results). One clean Standard pass is a good sign; any error at all means a stick, slot or timing problem - reseat the sticks and test one at a time.",
                  "Lưu mọi việc trước: công cụ hẹn khởi động lại, test RAM trước khi Windows nạp (Basic/Standard/Extended, F1 để chọn), rồi khởi động vào lại và hiện kết quả trong thông báo cùng Event Viewer (MemoryDiagnostics-Results). Một lượt Standard sạch là dấu hiệu tốt; bất kỳ lỗi nào cũng nghĩa là thanh, khe hoặc timing có vấn đề - gắn lại thanh và test từng thanh một.",
                  "先保存所有工作：该工具安排重启，在 Windows 加载前测试内存（Basic/Standard/Extended，F1 选选项），然后启动回来并在通知和事件查看器 (MemoryDiagnostics-Results) 中显示结果。一遍 Standard 无错误是好迹象；任何错误都意味着内存条、插槽或时序有问题 - 重新插拔并逐条测试。"),
                L("OPTION 2 - MEMTEST86 / MEMTEST86+ (BOOTABLE USB)",
                  "CÁCH 2 - MEMTEST86 / MEMTEST86+ (USB KHỞI ĐỘNG)",
                  "选项 2 - MEMTEST86 / MEMTEST86+（可启动 USB）"),
                L("For deeper testing, create the bootable USB from the official page only (links below), boot from it, and let at least one full pass finish - overnight for intermittent faults. Creating the USB erases that USB stick. Secure Boot may need the signed MemTest86 build or a temporary setting change; note the original setting and restore it after.",
                  "Muốn test sâu hơn, tạo USB khởi động chỉ từ trang chính thức (link bên dưới), khởi động từ USB và để chạy hết ít nhất một lượt đầy đủ - qua đêm nếu lỗi chập chờn. Tạo USB sẽ xóa sạch USB đó. Secure Boot có thể cần bản MemTest86 có chữ ký hoặc đổi cài đặt tạm thời; ghi lại cài đặt gốc và khôi phục sau.",
                  "如需更深测试，仅从官方页面创建可启动 USB（下方链接），从它启动，并至少完成一整遍 - 间歇故障则过夜运行。创建 USB 会擦除该 U 盘。Secure Boot 可能需要签名的 MemTest86 版本或临时更改设置；记下原始设置并在之后恢复。"),
                L("READING RESULTS HONESTLY",
                  "ĐỌC KẾT QUẢ TRUNG THỰC",
                  "诚实解读结果"),
                L("Zero errors lowers suspicion but never proves RAM perfect: heat, voltage and marginal timings can fail only under real load. Errors are conclusive the other way - good RAM never reports errors. Test sticks one at a time, try another slot, remove overclock/XMP while diagnosing, and keep the failing stick out of production machines.",
                  "Không lỗi làm giảm nghi ngờ nhưng không bao giờ chứng minh RAM hoàn hảo: nhiệt, điện áp và timing biên có thể chỉ lỗi dưới tải thật. Ngược lại, có lỗi là kết luận chắc chắn - RAM tốt không bao giờ báo lỗi. Test từng thanh một, thử khe khác, tắt ép xung/XMP khi chẩn đoán, và không để thanh lỗi trong máy sản xuất.",
                  "零错误降低嫌疑，但永不能证明内存完美：热量、电压和边缘时序可能只在真实负载下失败。反之，有错误是确凿结论 - 好内存永不报错。逐条测试，换插槽试，诊断时关闭超频/XMP，不要把故障条留在生产机器中。")
            });
        }

        void OpenMemoryDiagnostic()
        {
            if (!RecoveryDiskUi.Confirm(this, L(
                    "Open Windows Memory Diagnostic?\r\n\r\nIt will offer to restart now or on next boot. Save all work first - unsaved work will be lost on restart. This app does not restart the PC itself.",
                    "Mở Windows Memory Diagnostic?\r\n\r\nCông cụ sẽ đề nghị khởi động lại ngay hoặc lần khởi động tới. Lưu mọi việc trước - việc chưa lưu sẽ mất khi khởi động lại. App này không tự khởi động lại máy.",
                    "打开 Windows 内存诊断？\r\n\r\n它会提议立即重启或下次启动时运行。请先保存所有工作 - 未保存的工作将在重启时丢失。本应用不会自行重启电脑。"),
                    L("RAM test", "Test RAM", "内存测试")))
                return;
            try {
                Process.Start(new ProcessStartInfo("mdsched.exe") { UseShellExecute = true });
                _status.Text = L("Windows Memory Diagnostic opened.",
                    "Đã mở Windows Memory Diagnostic.", "已打开 Windows 内存诊断。");
            } catch (Exception ex) {
                _status.Text = ex.Message;
            }
        }

        void OpenUrl(string url)
        {
            try {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            } catch (Exception ex) {
                _status.Text = ex.Message;
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
