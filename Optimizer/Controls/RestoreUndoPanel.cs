using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// RestoreUndoPanel — Safety / Restore &amp; Undo category (v1.0.3 Batch 1).
    /// Classified tabs:
    ///  1 Undo History — every recorded tweak toggle change (what / when / old -&gt; new),
    ///    Undo selected, Undo all. Undo replays the existing inverse toggle handler
    ///    in MainForm, so no second copy of tweak logic exists here.
    ///  2 Global Restore Defaults — preview every tweak currently ON, then turn them
    ///    all OFF (Windows default) after two confirmations; optionally also restore
    ///    the CIS Benchmark defaults through the existing CisBenchmarkHelper.
    ///  3 System Restore Points — list existing Windows restore points and create a
    ///    new one (verified against the list; 24-hour throttle reported honestly).
    /// UI only: storage and WMI live in TweakUndoHelper, toggle application in MainForm.
    /// </summary>
    public sealed class RestoreUndoPanel : UserControl, IThemeable {
        internal delegate bool UndoHandler(TweakUndoEntry entry, out string message);
        internal delegate List<string> GlobalPreviewHandler();
        internal delegate List<string> GlobalExecuteHandler(bool includeCisDefaults, out int succeeded, out int failed);

        readonly UndoHandler _undoHandler;
        readonly GlobalPreviewHandler _globalPreviewHandler;
        readonly GlobalExecuteHandler _globalExecuteHandler;
        readonly ToolTip _toolTip = new ToolTip();

        MoonTabs _tabs;
        Label _status;

        PanelUi.BufferedListView _historyList;
        TextBox _historyDetail;
        FluentButton _undoSelectedBtn;
        FluentButton _undoAllBtn;

        TextBox _globalPreview;
        CheckBox _includeCisCheck;
        FluentButton _globalRestoreBtn;

        PanelUi.BufferedListView _restorePointList;
        TextBox _restorePointName;
        FluentButton _createRestorePointBtn;
        FluentButton _refreshRestorePointsBtn;
        FluentButton _enableProtectionBtn;
        FluentButton _openProtectionBtn;
        ComboBox _protectionAllocation;
        TextBox _restorePointDiagnostics;
        bool _restorePointBusy;

        internal RestoreUndoPanel(UndoHandler undoHandler, GlobalPreviewHandler globalPreviewHandler,
            GlobalExecuteHandler globalExecuteHandler)
        {
            _undoHandler = undoHandler;
            _globalPreviewHandler = globalPreviewHandler;
            _globalExecuteHandler = globalExecuteHandler;

            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            RefreshHistory();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 0, 30);
            root.Controls.Add(PanelUi.Header(
                L("SAFETY / RESTORE & UNDO", "AN TOÀN / KHÔI PHỤC & HOÀN TÁC"),
                L("Restore & Undo", "Khôi phục & Hoàn tác"),
                L("Undo tweak changes, restore Windows defaults, and manage System Restore Points.",
                  "Hoàn tác thay đổi tinh chỉnh, khôi phục mặc định Windows và quản lý Điểm khôi phục hệ thống.")), 0, 0);

            _tabs = PanelUi.Tabs(BuildHistoryTab(), BuildGlobalTab(), BuildRestorePointTab());
            _tabs.SelectedIndexChanged += (s, e) => RefreshHistory();
            root.Controls.Add(_tabs, 0, 1);

            _status = PanelUi.Label(L("Ready.", "Sẵn sàng."), 9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 2);
            Controls.Add(root);
        }

        static Label Explain(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Tag = "secondary",
                ForeColor = ThemeManager.Current.TextSecondary,
                TextAlign = ContentAlignment.TopLeft,
                Margin = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
        }


        // App-language only (owner rule, 2026-12-19): EN or VN, never both.
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, L(english, vietnamese));
        }

        TabPage BuildHistoryTab()
        {
            TabPage page = new TabPage(L("1 · Undo History", "1 · Lịch sử hoàn tác"));
            TableLayoutPanel root = PanelUi.Rows(58, 42, 0, 72);
            root.Controls.Add(Explain(L(
                "Every tweak switch you change from now on is recorded here (what, when, OFF -> ON or ON -> OFF). " +
                "Undo switches it back using the same code as the original switch. Changes made before this " +
                "feature, by silent templates, or outside this app are not in this list — use Global Restore " +
                "Defaults or a System Restore Point for those.",
                "Mọi công tắc tweak bạn thay đổi từ nay sẽ được ghi lại tại đây (cái gì, khi nào, TẮT -> BẬT hoặc BẬT -> TẮT). " +
                "Hoàn tác đưa công tắc về trạng thái trước bằng chính mã của công tắc gốc. Thay đổi trước tính năng này, " +
                "bởi template silent, hoặc ngoài ứng dụng này không nằm trong danh sách — hãy dùng Global Restore " +
                "Defaults hoặc System Restore Point cho các thay đổi đó.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _undoSelectedBtn = PanelUi.Button(L("Undo Selected Change", "Hoàn tác thay đổi đã chọn"), 190, ButtonKind.Primary, UndoSelected);
            _undoAllBtn = PanelUi.Button(L("Undo All Recorded Changes", "Hoàn tác mọi thay đổi đã ghi"), 225, ButtonKind.Standard, UndoAll);
            FluentButton refreshBtn = PanelUi.Button(L("Refresh History", "Làm mới lịch sử"), 150, ButtonKind.Subtle, RefreshHistory);
            Hover(_undoSelectedBtn,
                "What it does: switches the selected tweak back to its previous state.\nCaution: some tweaks need a restart to fully apply.",
                "Hoàn tác thay đổi đã chọn, đưa công tắc về trạng thái trước đó.");
            Hover(_undoAllBtn,
                "What it does: undoes every recorded change, newest first.\nCaution: this can change many settings at once; you will be asked to confirm with the count first.",
                "Hoàn tác tất cả thay đổi đã ghi, từ mới nhất. Sẽ hỏi xác nhận trước.");
            bar.Controls.AddRange(new Control[] { _undoSelectedBtn, _undoAllBtn, refreshBtn });
            root.Controls.Add(bar, 0, 1);

            _historyList = PanelUi.ListView(
                new[] { L("When (local)", "Thời gian (cục bộ)"), L("Tweak / Action", "Tinh chỉnh / Hành động"),
                        L("Category", "Danh mục"), L("Change", "Thay đổi"), L("Status", "Trạng thái") },
                new[] { 150, 330, 150, 130, 260 });
            _historyList.SelectedIndexChanged += (s, e) => UpdateHistoryDetail();
            root.Controls.Add(_historyList, 0, 2);

            _historyDetail = PanelUi.LogBox(L(
                "Select a row to see its detail. Rows marked Recorded can be undone; " +
                "Undo / Global Restore / Restore Point rows are the audit trail of actions taken here.",
                "Chọn một hàng để xem chi tiết. Hàng ghi Đã ghi có thể hoàn tác; " +
                "hàng Hoàn tác / Khôi phục toàn cục / Điểm khôi phục là dấu vết kiểm toán của hành động tại đây."));
            root.Controls.Add(_historyDetail, 0, 3);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildGlobalTab()
        {
            TabPage page = new TabPage(L("2 · Global Restore Defaults", "2 · Khôi phục mặc định toàn cục"));
            TableLayoutPanel root = PanelUi.Rows(72, 42, 0);
            root.Controls.Add(Explain(L(
                "Global Restore Defaults turns disable-style legacy tweak switches that are currently ON back OFF. " +
                "OFF is NOT the Windows default for enable-style switches (Game Mode, Long Paths, UTC time...), so those are kept and listed. " +
                "Legacy switch state comes from saved settings, not live Windows probing (the Toggle Catalog is live). " +
                "Catalog toggles are listed for manual review and never auto-flipped (re-enabling RDP/sharing silently would be unsafe). Each flip is recorded in Undo History as a bundle you can undo item by item. Nothing runs silently: first Preview lists exactly what " +
                "will change, then two confirmations are required. This does not uninstall apps, delete files, " +
                "or undo Execution Control blocks. Tip: create a System Restore Point (tab 3) before a big restore.",
                "Global Restore Defaults đưa các công tắc tweak kiểu tắt đang BẬT về TẮT. TẮT không phải mặc định Windows " +
                "cho công tắc kiểu bật (Game Mode, Long Paths, giờ UTC...), nên các mục đó được giữ và liệt kê. " +
                "Trạng thái công tắc cũ lấy từ cài đặt đã lưu, không dò Windows trực tiếp (Toggle Catalog mới là trực tiếp). " +
                "Toggle trong catalog chỉ liệt kê để xem thủ công, không bao giờ tự lật (tự bật lại RDP/chia sẻ sẽ không an toàn). " +
                "Mỗi lần lật được ghi vào Lịch sử hoàn tác. Không gì chạy lặng: Xem trước liệt kê đúng những gì sẽ đổi, " +
                "rồi cần xác nhận hai lần. Không gỡ ứng dụng, không xóa file, không hoàn tác chặn của Execution Control. " +
                "Mẹo: tạo System Restore Point (tab 3) trước khi khôi phục lớn.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            FluentButton previewBtn = PanelUi.Button(L("Preview What Will Change", "Xem trước điều sẽ thay đổi"), 225, ButtonKind.Standard, delegate { PreviewGlobal(); });
            _globalRestoreBtn = PanelUi.Button(L("Global Restore Defaults…", "Khôi phục mặc định toàn cục…"), 225, ButtonKind.Primary, GlobalRestore);
            _includeCisCheck = PanelUi.Check(L("Also restore CIS Benchmark defaults", "Đồng thời khôi phục mặc định CIS Benchmark"), false);
            Hover(previewBtn,
                "What it does: lists every tweak currently ON. Preview changes nothing.",
                "Xem trước danh sách tweak đang ON. Xem trước không thay đổi gì.");
            Hover(_globalRestoreBtn,
                "What it does: turns all listed tweaks OFF after two confirmations.\nCaution: services and protections return to Windows defaults; a restart is recommended afterwards.",
                "Tắt tất cả tweak trong danh sách sau hai lần xác nhận. Nên khởi động lại sau đó.");
            Hover(_includeCisCheck,
                "Also restores the 19 CIS Benchmark settings to Windows defaults (same action as Restore Defaults in the CIS tab).",
                "Đồng thời khôi phục 19 cài đặt CIS Benchmark về mặc định Windows.");
            bar.Controls.AddRange(new Control[] { previewBtn, _globalRestoreBtn, _includeCisCheck });
            root.Controls.Add(bar, 0, 1);

            _globalPreview = PanelUi.LogBox(L("Click Preview to see which tweaks are currently ON and would be turned OFF.",
                "Bấm Xem trước để thấy tinh chỉnh nào đang BẬT và sẽ bị TẮT."));
            root.Controls.Add(_globalPreview, 0, 2);
            page.Controls.Add(root);
            return page;
        }

        TabPage BuildRestorePointTab()
        {
            TabPage page = new TabPage(L("3 · System Restore Points", "3 · Điểm khôi phục hệ thống"));
            TableLayoutPanel root = PanelUi.Rows(72, 42, 42, 118, 0);
            root.Controls.Add(Explain(L(
                "A System Restore Point is Windows' own snapshot of system files and settings — bigger than this " +
                "app's undo, and the safety net to create before big changes. It does not back up your documents. " +
                "Preflight below reads the real System Protection, policy, VSS service, disk-space and " +
                "creation-frequency state. Creation is verified by a new sequence number, never by return code alone.",
                "System Restore Point là bản chụp của chính Windows về file hệ thống và cài đặt — lớn hơn hoàn tác của " +
                "ứng dụng này, là lưới an toàn nên tạo trước thay đổi lớn. Nó không sao lưu tài liệu của bạn. " +
                "Kiểm tra bên dưới đọc trạng thái thật của System Protection, policy, dịch vụ VSS, dung lượng đĩa và " +
                "tần suất tạo điểm. Việc tạo được xác minh bằng sequence number mới, không chỉ bằng mã trả về.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _refreshRestorePointsBtn = PanelUi.Button(L("Refresh + Preflight", "Làm mới + kiểm tra trước"), 170, ButtonKind.Standard, RefreshRestorePoints);
            _restorePointName = new TextBox
            {
                Text = I18n.T("AIO Tools IT Helpdesk - Before changes"),
                Width = Draw.SI(320),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
            _createRestorePointBtn = PanelUi.Button(L("Create Restore Point", "Tạo điểm khôi phục"), 190, ButtonKind.Primary, CreateRestorePoint);
            Hover(_createRestorePointBtn,
                "What it does: runs preflight, asks Windows to create a restore point, then verifies a new sequence number appears.\nCaution: Windows may skip creation inside the creation-frequency window; that is reported honestly, not as success.",
                "Chạy kiểm tra trước, yêu cầu Windows tạo điểm khôi phục, rồi xác minh sequence number mới. Windows có thể bỏ qua nếu còn trong cửa sổ tần suất; trường hợp đó được báo trung thực.");
            bar.Controls.AddRange(new Control[]
            {
                _refreshRestorePointsBtn,
                PanelUi.Label(L("Name", "Tên"), 9.5f, Typography.Weight.Regular, true),
                _restorePointName, _createRestorePointBtn
            });
            root.Controls.Add(bar, 0, 1);

            FlowLayoutPanel protectionBar = PanelUi.Toolbar();
            _protectionAllocation = PanelUi.Combo(
                new[] { L("5% allocation", "Cấp 5%"), L("10% allocation", "Cấp 10%"),
                        L("15% allocation", "Cấp 15%"), L("20% allocation", "Cấp 20%") }, 1, 150);
            _enableProtectionBtn = PanelUi.Button(L("Enable System Protection…", "Bật System Protection…"), 225, ButtonKind.Standard, EnableProtection);
            _openProtectionBtn = PanelUi.Button(L("Open System Protection Settings", "Mở cài đặt System Protection"), 250, ButtonKind.Subtle, OpenProtectionSettings);
            Hover(_enableProtectionBtn,
                "What it does: after confirmation, enables System Protection on the system drive and increases shadow-storage allocation to the selected percentage, then retries creation.\nCaution: this app never disables protection and refuses to shrink an existing allocation because shrinking can delete restore points.",
                "Sau khi xác nhận, bật System Protection trên ổ hệ thống, tăng dung lượng shadow storage theo phần trăm đã chọn, rồi thử tạo lại. Ứng dụng không bao giờ tắt protection và từ chối giảm dung lượng hiện có.");
            Hover(_openProtectionBtn,
                "Opens the Windows System Protection settings page so you can verify the drive shows On and review allocation.",
                "Mở trang cài đặt System Protection của Windows để kiểm tra ổ hệ thống đang On và xem dung lượng.");
            protectionBar.Controls.AddRange(new Control[]
            {
                PanelUi.Label(L("Allocation", "Dung lượng cấp"), 9.5f, Typography.Weight.Regular, true),
                _protectionAllocation, _enableProtectionBtn, _openProtectionBtn
            });
            root.Controls.Add(protectionBar, 0, 2);

            _restorePointDiagnostics = PanelUi.LogBox(L(
                "Click Refresh + Preflight to read the real System Protection state.",
                "Bấm Làm mới + kiểm tra trước để đọc trạng thái System Protection thật."));
            root.Controls.Add(_restorePointDiagnostics, 0, 3);

            _restorePointList = PanelUi.ListView(
                new[] { L("Created (local)", "Đã tạo (cục bộ)"), L("Description", "Mô tả"),
                        L("Type", "Loại"), L("Sequence", "Số thứ tự") },
                new[] { 170, 430, 210, 110 });
            root.Controls.Add(_restorePointList, 0, 4);
            page.Controls.Add(root);
            return page;
        }

        // ===== Undo history =====

        void RefreshHistory()
        {
            if (_historyList == null || IsDisposed) return;
            List<TweakUndoEntry> entries = TweakUndoHelper.LoadAll();
            _historyList.BeginUpdate();
            _historyList.Items.Clear();
            int undoable = 0;
            foreach (TweakUndoEntry entry in entries)
            {
                bool canUndo = entry.Kind == "TweakChange" && entry.Status == "Recorded";
                if (canUndo) undoable++;
                // Stored name/category may be in the language active at
                // change time; display re-localizes by stable id
                // (records themselves are never rewritten).
                string title = entry.Kind == "TweakChange"
                    ? TweakUndoHelper.DisplayName(entry, Vn)
                    : TweakUndoHelper.DisplayKind(entry, Vn);
                ListViewItem item = new ListViewItem(
                    entry.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                item.SubItems.Add(title);
                item.SubItems.Add(TweakUndoHelper.DisplayCategory(entry, Vn));
                item.SubItems.Add(entry.Kind == "TweakChange"
                    ? TweakUndoHelper.StateText(entry.OldState, Vn) + " -> " +
                      TweakUndoHelper.StateText(entry.NewState, Vn)
                    : "-");
                item.SubItems.Add(TweakUndoHelper.DisplayStatus(entry, Vn));
                item.Tag = entry;
                _historyList.Items.Add(item);
            }
            _historyList.EndUpdate();
            _undoAllBtn.Enabled = undoable > 0;
            _status.Text = entries.Count == 0
                ? L("No recorded changes yet. Change any tweak switch and it will appear here.",
                    "Chưa có thay đổi nào được ghi. Hãy đổi một công tắc tinh chỉnh và nó sẽ xuất hiện tại đây.")
                : string.Format(CultureInfo.InvariantCulture,
                    L("{0} history entr{1}, {2} undoable. History file: {3}",
                      "{0} mục lịch sử, {2} mục hoàn tác được. File lịch sử: {3}"),
                    entries.Count, entries.Count == 1 ? "y" : "ies", undoable, TweakUndoHelper.StorePath);
            UpdateHistoryDetail();
        }

        TweakUndoEntry SelectedEntry()
        {
            if (_historyList.SelectedItems.Count == 0) return null;
            return _historyList.SelectedItems[0].Tag as TweakUndoEntry;
        }

        void UpdateHistoryDetail()
        {
            TweakUndoEntry entry = SelectedEntry();
            _undoSelectedBtn.Enabled = entry != null && entry.Kind == "TweakChange" && entry.Status == "Recorded";
            if (entry == null)
            {
                _historyDetail.Text = L(
                    "Select a row to see its detail. Rows marked Recorded can be undone; " +
                    "Undo / Global Restore / Restore Point rows are the audit trail of actions taken here.",
                    "Chọn một hàng để xem chi tiết. Hàng ghi Đã ghi có thể hoàn tác; " +
                    "hàng Hoàn tác / Khôi phục toàn cục / Điểm khôi phục là dấu vết kiểm toán của hành động tại đây.");
                return;
            }
            string displayName = TweakUndoHelper.DisplayName(entry, Vn);
            string displayCategory = TweakUndoHelper.DisplayCategory(entry, Vn);
            _historyDetail.Text =
                L("When: ", "Thời gian: ") + entry.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                L(" (local)\r\nAction: ", " (cục bộ)\r\nHành động: ") +
                TweakUndoHelper.DisplayKind(entry, Vn) +
                (string.IsNullOrEmpty(displayName) ? string.Empty : " — " + displayName) +
                L("\r\nCategory: ", "\r\nDanh mục: ") +
                (string.IsNullOrEmpty(displayCategory) ? "-" : displayCategory) +
                L("\r\nChange: ", "\r\nThay đổi: ") + TweakUndoHelper.StateText(entry.OldState, Vn) + " -> " +
                TweakUndoHelper.StateText(entry.NewState, Vn) +
                L("\r\nStatus: ", "\r\nTrạng thái: ") + TweakUndoHelper.DisplayStatus(entry, Vn) +
                (entry.UndoneUtc.HasValue
                    ? L(" (undone ", " (đã hoàn tác ") + entry.UndoneUtc.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + ")"
                    : string.Empty) +
                L("\r\nDetail: ", "\r\nChi tiết: ") + TweakUndoHelper.DisplayDetail(entry, Vn);
        }

        void UndoSelected()
        {
            TweakUndoEntry entry = SelectedEntry();
            if (entry == null || entry.Kind != "TweakChange" || entry.Status != "Recorded")
            {
                FluentMessageBox.Show(this,
                    L("Select a recorded tweak change first (Status = Recorded).",
                      "Hãy chọn một thay đổi tinh chỉnh đã ghi trước (Trạng thái = Đã ghi)."),
                    L("Restore & Undo", "Khôi phục & Hoàn tác"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = TweakUndoHelper.DisplayName(entry, Vn);
            if (FluentMessageBox.Show(this,
                    L("Undo this change?\r\n\r\n", "Hoàn tác thay đổi này?\r\n\r\n") +
                    name + ": " + TweakUndoHelper.StateText(entry.NewState, Vn) +
                    L(" -> back to ", " -> trở về ") + TweakUndoHelper.StateText(entry.OldState, Vn) +
                    L("\r\n\r\nThe switch will be set back using its normal code. Some tweaks need a restart to fully apply.",
                      "\r\n\r\nCông tắc sẽ được đưa về bằng mã thông thường của nó. Một số tinh chỉnh cần khởi động lại để áp dụng đầy đủ."),
                    L("Undo Selected Change", "Hoàn tác thay đổi đã chọn"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            string message = L("Undo handler is not available.", "Trình hoàn tác không khả dụng.");
            bool ok = _undoHandler != null && _undoHandler(entry, out message);
            if (ok) TweakUndoHelper.MarkUndone(entry.Id);
            TweakUndoHelper.RecordAudit("Undo", ok ? "Info" : "Failed",
                "Undo selected '" + name + "': " + message);
            RefreshHistory();
            FluentMessageBox.Show(this, message, L("Undo Selected Change", "Hoàn tác thay đổi đã chọn"),
                MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        void UndoAll()
        {
            List<TweakUndoEntry> pending = new List<TweakUndoEntry>();
            foreach (TweakUndoEntry entry in TweakUndoHelper.LoadAll())
            {
                if (entry.Kind == "TweakChange" && entry.Status == "Recorded") pending.Add(entry);
            }
            if (pending.Count == 0)
            {
                FluentMessageBox.Show(this,
                    L("There are no recorded changes to undo.",
                      "Không có thay đổi đã ghi nào để hoàn tác."),
                    L("Restore & Undo", "Khôi phục & Hoàn tác"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (FluentMessageBox.Show(this,
                    string.Format(CultureInfo.InvariantCulture,
                        L("Undo all {0} recorded change(s), newest first?\r\n\r\nEach switch is set back to the state it had before its recorded change. " +
                          "If the same tweak was changed several times, it ends at its earliest recorded state. A restart is recommended afterwards.",
                          "Hoàn tác mọi {0} thay đổi đã ghi, từ mới nhất?\r\n\r\nMỗi công tắc được đưa về trạng thái trước thay đổi đã ghi của nó. " +
                          "Nếu cùng một tinh chỉnh bị đổi nhiều lần, nó kết thúc ở trạng thái đã ghi sớm nhất. Khuyên khởi động lại sau đó."),
                        pending.Count),
                    L("Undo All Recorded Changes", "Hoàn tác mọi thay đổi đã ghi"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            int succeeded = 0;
            int failed = 0;
            List<string> failures = new List<string>();
            foreach (TweakUndoEntry entry in pending)
            {
                string message = L("Undo handler is not available.", "Trình hoàn tác không khả dụng.");
                bool ok = _undoHandler != null && _undoHandler(entry, out message);
                if (ok)
                {
                    TweakUndoHelper.MarkUndone(entry.Id);
                    succeeded++;
                }
                else
                {
                    failed++;
                    failures.Add(TweakUndoHelper.DisplayName(entry, Vn) + ": " + message);
                }
            }
            string summary = string.Format(CultureInfo.InvariantCulture,
                L("Undo all finished: {0} undone, {1} failed.",
                  "Hoàn tác tất cả xong: {0} đã hoàn tác, {1} thất bại."), succeeded, failed);
            TweakUndoHelper.RecordAudit("UndoAll", failed == 0 ? "Info" : "Failed",
                summary + (failures.Count > 0 ? " Failures: " + string.Join("; ", failures.ToArray()) : string.Empty));
            RefreshHistory();
            FluentMessageBox.Show(this,
                summary + (failures.Count > 0
                    ? L("\r\n\r\nFailed (left recorded, not hidden):\r\n- ",
                        "\r\n\r\nThất bại (vẫn giữ đã ghi, không ẩn):\r\n- ") +
                      string.Join("\r\n- ", failures.ToArray())
                    : L("\r\n\r\nA restart is recommended so every setting fully applies.",
                        "\r\n\r\nKhuyên khởi động lại để mọi cài đặt áp dụng đầy đủ.")),
                L("Undo All Recorded Changes", "Hoàn tác mọi thay đổi đã ghi"), MessageBoxButtons.OK,
                failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        // ===== Global restore defaults =====

        List<string> PreviewGlobal()
        {
            List<string> lines = _globalPreviewHandler != null
                ? _globalPreviewHandler()
                : new List<string>();
            if (lines.Count == 0)
            {
                _globalPreview.Text = L(
                    "No tweak switches are currently ON, so Global Restore Defaults has nothing to turn OFF.",
                    "Không công tắc tinh chỉnh nào đang BẬT, nên Khôi phục mặc định toàn cục không có gì để TẮT.") +
                    (_includeCisCheck.Checked
                        ? L("\r\nThe CIS Benchmark defaults would still be restored because that option is ticked.",
                            "\r\nMặc định CIS Benchmark vẫn sẽ được khôi phục vì tùy chọn đó đã chọn.")
                        : string.Empty);
            }
            else
            {
                _globalPreview.Text = string.Format(CultureInfo.InvariantCulture,
                    L("{0} tweak switch(es) are ON and would be turned OFF (Windows default):\r\n- {1}{2}",
                      "{0} công tắc tinh chỉnh đang BẬT và sẽ bị TẮT (mặc định Windows):\r\n- {1}{2}"),
                    lines.Count, string.Join("\r\n- ", lines.ToArray()),
                    _includeCisCheck.Checked
                        ? L("\r\n\r\nPlus: the 19 CIS Benchmark settings would be restored to Windows defaults.",
                            "\r\n\r\nThêm: 19 cài đặt CIS Benchmark sẽ được khôi phục về mặc định Windows.")
                        : string.Empty);
            }
            _status.Text = L("Preview only — nothing was changed.", "Chỉ xem trước — không có gì thay đổi.");
            return lines;
        }

        void GlobalRestore()
        {
            List<string> lines = PreviewGlobal();
            if (lines.Count == 0 && !_includeCisCheck.Checked)
            {
                FluentMessageBox.Show(this,
                    L("No tweak switches are ON and the CIS option is not ticked, so there is nothing to restore.",
                      "Không công tắc tinh chỉnh nào đang BẬT và tùy chọn CIS chưa chọn, nên không có gì để khôi phục."),
                    L("Global Restore Defaults", "Khôi phục mặc định toàn cục"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string scope = lines.Count > 0
                ? string.Format(CultureInfo.InvariantCulture,
                    L("{0} tweak switch(es) will be turned OFF",
                      "{0} công tắc tinh chỉnh sẽ bị TẮT"), lines.Count)
                : L("No tweak switches will change", "Không công tắc tinh chỉnh nào thay đổi");
            if (_includeCisCheck.Checked)
                scope += L(", and the CIS Benchmark settings will return to Windows defaults",
                           ", và cài đặt CIS Benchmark sẽ trở về mặc định Windows");
            if (FluentMessageBox.Show(this,
                    L("Global Restore Defaults?\r\n\r\n", "Khôi phục mặc định toàn cục?\r\n\r\n") +
                    scope + ".\r\n\r\n" +
                    L("Services and protections return to Windows defaults. This does not uninstall apps, delete files, " +
                      "or undo Execution Control blocks. Consider creating a System Restore Point first (tab 3).",
                      "Dịch vụ và bảo vệ trở về mặc định Windows. Thao tác này không gỡ ứng dụng, không xóa file, " +
                      "không hoàn tác chặn của Execution Control. Hãy cân nhắc tạo Điểm khôi phục hệ thống trước (tab 3)."),
                    L("Global Restore Defaults", "Khôi phục mặc định toàn cục"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }
            if (FluentMessageBox.Show(this,
                    L("Final confirmation: apply Global Restore Defaults now?\r\n\r\n" +
                      "The preview list on this tab is exactly what will change. A restart is recommended afterwards.",
                      "Xác nhận cuối: áp dụng Khôi phục mặc định toàn cục ngay?\r\n\r\n" +
                      "Danh sách xem trước trên tab này là đúng những gì sẽ thay đổi. Khuyên khởi động lại sau đó."),
                    L("Global Restore Defaults — Final Confirmation",
                      "Khôi phục mặc định toàn cục — Xác nhận cuối"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            int succeeded = 0;
            int failed = 0;
            List<string> results = _globalExecuteHandler != null
                ? _globalExecuteHandler(_includeCisCheck.Checked, out succeeded, out failed)
                : new List<string>();
            if (_globalExecuteHandler == null)
            {
                succeeded = 0;
                failed = lines.Count;
            }
            string summary = string.Format(CultureInfo.InvariantCulture,
                L("Global Restore Defaults finished: {0} restored, {1} failed.",
                  "Khôi phục mặc định toàn cục xong: {0} đã khôi phục, {1} thất bại."), succeeded, failed);
            TweakUndoHelper.RecordAudit("GlobalRestore", failed == 0 ? "Info" : "Failed",
                summary + " Scope: " + scope + ".");
            _globalPreview.Text = summary +
                (results.Count > 0 ? "\r\n\r\n" + string.Join("\r\n", results.ToArray()) : string.Empty) +
                L("\r\n\r\nA restart is recommended so every setting fully applies.",
                  "\r\n\r\nKhuyên khởi động lại để mọi cài đặt áp dụng đầy đủ.");
            _status.Text = summary;
            RefreshHistory();
            FluentMessageBox.Show(this, summary +
                L("\r\n\r\nDetails are listed on this tab. A restart is recommended.",
                  "\r\n\r\nChi tiết được liệt kê trên tab này. Khuyên khởi động lại."),
                L("Global Restore Defaults", "Khôi phục mặc định toàn cục"), MessageBoxButtons.OK,
                failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        // ===== System restore points =====

        void SetRestorePointBusy(bool busy, string status)
        {
            _restorePointBusy = busy;
            _createRestorePointBtn.Enabled = !busy;
            _refreshRestorePointsBtn.Enabled = !busy;
            if (_enableProtectionBtn != null) _enableProtectionBtn.Enabled = !busy;
            if (_openProtectionBtn != null) _openProtectionBtn.Enabled = !busy;
            if (_protectionAllocation != null) _protectionAllocation.Enabled = !busy;
            if (!string.IsNullOrEmpty(status)) _status.Text = status;
        }

        void RefreshRestorePoints()
        {
            if (_restorePointBusy) return;
            SetRestorePointBusy(true, L("Reading restore points and running preflight...",
                "Đang đọc điểm khôi phục và chạy kiểm tra trước..."));
            Task.Run(() =>
            {
                RestorePointPreflight preflight = RestorePointHelper.Preflight();
                string error;
                List<RestorePointInfo> points = TweakUndoHelper.ListRestorePoints(out error);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    _restorePointList.BeginUpdate();
                    _restorePointList.Items.Clear();
                    foreach (RestorePointInfo point in points)
                    {
                        ListViewItem item = new ListViewItem(point.CreationTimeLocal.ToString(
                            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                        item.SubItems.Add(point.Description);
                        item.SubItems.Add(point.TypeTextFor(Vn));
                        item.SubItems.Add(point.SequenceNumber.ToString(CultureInfo.InvariantCulture));
                        _restorePointList.Items.Add(item);
                    }
                    _restorePointList.EndUpdate();
                    _restorePointDiagnostics.Text = preflight.Summary() +
                        (string.IsNullOrEmpty(error) ? string.Empty
                            : L("\r\nList error: ", "\r\nLỗi liệt kê: ") + error);
                    SetRestorePointBusy(false, !string.IsNullOrEmpty(error)
                        ? error
                        : points.Count == 0
                            ? L("No restore points found. See preflight diagnostics above.",
                                "Không tìm thấy điểm khôi phục. Xem chẩn đoán kiểm tra trước ở trên.")
                            : string.Format(CultureInfo.InvariantCulture,
                                L("{0} restore point(s), newest first. Preflight updated.",
                                  "{0} điểm khôi phục, mới nhất trước. Kiểm tra trước đã cập nhật."), points.Count));
                });
            });
        }

        /// <summary>Deep link from Devices &amp; Driver admin tools /
        /// Ctrl+K: open the System Restore Points sub-tab here, its
        /// canonical home in History &amp; Recovery.</summary>
        internal void ShowRestorePointTab()
        {
            if (_tabs != null && _tabs.TabPages.Count > 2)
                _tabs.SelectedIndex = 2;
            RefreshRestorePoints();
        }

        static string RestorePointName(string typed)
        {
            string name = (typed ?? string.Empty).Trim();
            if (name.Length == 0 ||
                name == "AIO Tools IT Helpdesk - Before changes")
                name = "AIO Tools IT Helpdesk - Before changes " +
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm",
                        CultureInfo.InvariantCulture);
            return name;
        }

        void CreateRestorePoint()
        {
            if (_restorePointBusy) return;
            string name = RestorePointName(_restorePointName.Text);
            SetRestorePointBusy(true, L("Running preflight and creating restore point — this can take a minute...",
                "Đang chạy kiểm tra trước và tạo điểm khôi phục — có thể mất một phút..."));
            Task.Run(() =>
            {
                RestorePointCreateResult result = RestorePointHelper.CreateVerified(name);
                try {
                    AuditChainHelper.Append("RestorePointCreate",
                        "success=" + result.Success + " name=" + name);
                } catch { /* audit mirror is best-effort */ }
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    SetRestorePointBusy(false, result.Success
                        ? L("Restore point created and verified.",
                            "Điểm khôi phục đã tạo và xác minh.")
                        : L("Restore point not verified. See diagnostics.",
                            "Điểm khôi phục chưa xác minh. Xem chẩn đoán."));
                    _restorePointDiagnostics.Text = result.Message;
                    RefreshHistory();
                    if (result.NeedsEnable)
                    {
                        DialogResult choice = FluentMessageBox.Show(this,
                            result.Message + L("\r\n\r\nEnable System Protection on the system drive now?",
                                               "\r\n\r\nBật System Protection trên ổ hệ thống ngay?"),
                            L("System Restore Point", "Điểm khôi phục hệ thống"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                        if (choice == DialogResult.Yes)
                        {
                            EnableProtection();
                            return;
                        }
                    }
                    else
                    {
                        FluentMessageBox.Show(this, result.Message,
                            L("System Restore Point", "Điểm khôi phục hệ thống"),
                            MessageBoxButtons.OK,
                            result.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    }
                    RefreshRestorePoints();
                });
            });
        }

        void EnableProtection()
        {
            if (_restorePointBusy) return;
            int[] percents = { 5, 10, 15, 20 };
            int index = _protectionAllocation == null ? 1 : _protectionAllocation.SelectedIndex;
            if (index < 0 || index >= percents.Length) index = 1;
            int percent = percents[index];
            DialogResult confirm = FluentMessageBox.Show(this,
                L("Enable System Protection on the system drive and set shadow-storage allocation to " +
                  percent.ToString(CultureInfo.InvariantCulture) +
                  "%? This app will not disable protection or shrink an existing allocation. After enabling, it will retry creating the restore point.",
                  "Bật System Protection trên ổ hệ thống và đặt dung lượng shadow storage là " +
                  percent.ToString(CultureInfo.InvariantCulture) +
                  "%? Ứng dụng không tắt protection và không giảm dung lượng hiện có. Sau khi bật, ứng dụng sẽ thử tạo lại điểm khôi phục."),
                L("Enable System Protection", "Bật System Protection"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            string name = RestorePointName(_restorePointName.Text);
            SetRestorePointBusy(true, L("Enabling System Protection, then retrying restore point...",
                "Đang bật System Protection, rồi thử lại điểm khôi phục..."));
            Task.Run(() =>
            {
                string enableMessage;
                bool enabled = RestorePointHelper.EnableProtection(percent, out enableMessage);
                RestorePointCreateResult createResult = null;
                if (enabled)
                    createResult = RestorePointHelper.CreateVerified(name);
                PanelUi.Ui(this, () =>
                {
                    if (IsDisposed) return;
                    string message = enableMessage;
                    if (createResult != null)
                        message += L("\r\n\r\nRetry creation:\r\n",
                                     "\r\n\r\nThử tạo lại:\r\n") + createResult.Message;
                    _restorePointDiagnostics.Text = message;
                    SetRestorePointBusy(false, createResult != null && createResult.Success
                        ? L("Protection enabled; restore point created and verified.",
                            "Protection đã bật; điểm khôi phục đã tạo và xác minh.")
                        : L("System Protection step finished. See diagnostics.",
                            "Bước System Protection đã xong. Xem chẩn đoán."));
                    RefreshHistory();
                    FluentMessageBox.Show(this, message, "System Protection",
                        MessageBoxButtons.OK,
                        createResult != null && createResult.Success
                            ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    RefreshRestorePoints();
                });
            });
        }

        void OpenProtectionSettings()
        {
            string message;
            bool ok = RestorePointHelper.OpenSystemProtectionSettings(out message);
            _status.Text = message;
            if (!ok)
                FluentMessageBox.Show(this, message, "System Protection",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;
            PanelUi.ApplyTheme(this, palette);
            Invalidate(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _toolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
