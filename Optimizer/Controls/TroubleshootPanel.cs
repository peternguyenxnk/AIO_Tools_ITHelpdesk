using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Troubleshoot Commands + Error Catalog (Diagnostics sub-tabs
    /// 8 and 9). Data-driven allowlist only: every runnable command
    /// comes from TroubleshootCatalog, there is no free-form shell
    /// input, parameters are validated, and the exact command is
    /// previewed and confirmed by risk level before it runs.
    /// Guidance-only entries (boot repair, destructive fixes) have
    /// no run button at all.
    /// </summary>
    internal sealed class TroubleshootPanel : UserControl {
        readonly bool _errorsMode;
        readonly List<TroubleshootEntry> _all;
        readonly List<TroubleshootEntry> _shown = new List<TroubleshootEntry>();
        ListBox _groups;
        TextBox _search;
        ComboBox _levelCombo;
        ComboBox _riskCombo;
        PanelUi.BufferedListView _list;
        TextBox _detail;
        Label _status;
        FluentButton _copyBtn, _runBtn, _psBtn, _cmdBtn, _stopBtn, _relatedBtn;
        Process _running;
        CancellationTokenSource _cancel;
        readonly StringBuilder _logText = new StringBuilder();

        // Raised by the error catalog: jump to the commands tab
        // pre-filtered with a related-command search.
        internal event Action<string> RelatedCommandsRequested;

        static string Pick(string en, string vi, string zh)
        {
            return AboutContent.Pick(en, vi, zh);
        }

        internal TroubleshootPanel(bool errorsMode)
        {
            _errorsMode = errorsMode;
            _all = errorsMode ? TroubleshootCatalog.Errors() : TroubleshootCatalog.Commands();
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            RefillGroups();
            Refill();
        }

        void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3,
                Margin = new Padding(0), Padding = new Padding(0)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Draw.SI(230)));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 62f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 38f));

            _groups = new ListBox {
                Dock = DockStyle.Fill, IntegralHeight = false,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                BorderStyle = BorderStyle.FixedSingle
            };
            _groups.SelectedIndexChanged += (s, e) => Refill();
            root.Controls.Add(_groups, 0, 1);
            root.SetRowSpan(_groups, 2);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _search = new TextBox {
                Width = Draw.SI(320), Height = Draw.SI(30),
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _search.TextChanged += (s, e) => Refill();
            _levelCombo = PanelUi.Combo(new[] {
                Pick("All levels", "Mọi mức độ", "全部级别"),
                Pick("Basic", "Cơ bản", "基础"),
                Pick("Intermediate", "Trung cấp", "中级"),
                Pick("Advanced", "Nâng cao", "高级") }, 0, 150);
            _levelCombo.SelectedIndexChanged += (s, e) => Refill();
            _riskCombo = PanelUi.Combo(new[] {
                Pick("All risk levels", "Mọi mức rủi ro", "全部风险"),
                Pick("Read-only", "Chỉ đọc", "只读"),
                Pick("Light fix", "Sửa nhẹ", "轻微修复"),
                Pick("Disruptive", "Gián đoạn", "有中断"),
                Pick("Guidance only", "Chỉ hướng dẫn", "仅指导") }, 0, 160);
            _riskCombo.SelectedIndexChanged += (s, e) => Refill();
            bar.Controls.AddRange(new Control[] {
                PanelUi.Label(_errorsMode
                    ? Pick("Paste an error code or message:", "Dán mã lỗi hoặc thông báo:", "粘贴错误代码或消息：")
                    : Pick("Search commands:", "Tìm lệnh:", "搜索命令："),
                    9.5f, Typography.Weight.Semibold, false),
                _search, _levelCombo, _riskCombo });
            root.Controls.Add(bar, 0, 0);
            root.SetColumnSpan(bar, 2);

            _list = PanelUi.ListView(
                _errorsMode
                    ? new[] { Pick("Code", "Mã lỗi", "代码"), Pick("Meaning", "Ý nghĩa", "含义"),
                              Pick("Group", "Nhóm", "分组"), Pick("Level", "Mức", "级别") }
                    : new[] { Pick("Risk", "Rủi ro", "风险"), Pick("Level", "Mức", "级别"),
                              Pick("Command", "Lệnh", "命令"), Pick("Exact command", "Lệnh nguyên văn", "完整命令"),
                              Pick("Admin / Restart", "Quản trị / Khởi động lại", "管理员/重启") },
                _errorsMode ? new[] { 170, 380, 180, 90 } : new[] { 110, 110, 300, 420, 150 });
            _list.SelectedIndexChanged += (s, e) => ShowDetail();
            _list.DoubleClick += (s, e) => ShowDetail();
            root.Controls.Add(_list, 1, 1);

            TableLayoutPanel bottom = PanelUi.Rows(0, 42, 26);
            _detail = PanelUi.LogBox(string.Empty);
            bottom.Controls.Add(_detail, 0, 0);
            FlowLayoutPanel actions = PanelUi.Toolbar();
            _copyBtn = PanelUi.Button(Pick("Copy", "Sao chép", "复制"), 100, ButtonKind.Standard, CopySelected);
            _runBtn = PanelUi.Button(Pick("Run & capture output", "Chạy & thu kết quả", "运行并捕获输出"), 190, ButtonKind.Primary, RunCaptured);
            _psBtn = PanelUi.Button("PS Admin", 110, ButtonKind.Standard, () => OpenAdminShell(true));
            _cmdBtn = PanelUi.Button("CMD Admin", 115, ButtonKind.Standard, () => OpenAdminShell(false));
            _stopBtn = PanelUi.Button(Pick("Stop", "Dừng", "停止"), 90, ButtonKind.Subtle, StopRunning);
            _stopBtn.Enabled = false;
            _relatedBtn = PanelUi.Button(Pick("Related commands", "Lệnh liên quan", "相关命令"), 160, ButtonKind.Standard, RelatedCommands);
            _relatedBtn.Visible = _errorsMode;
            actions.Controls.AddRange(new Control[] {
                _copyBtn, _runBtn, _psBtn, _cmdBtn, _stopBtn, _relatedBtn,
                PanelUi.Button(Pick("Export log…", "Xuất nhật ký…", "导出日志…"), 130, ButtonKind.Subtle, ExportLog),
                PanelUi.Button(Pick("Microsoft support", "Hỗ trợ Microsoft", "Microsoft 支持"), 150, ButtonKind.Subtle, OpenMicrosoftSupport)
            });
            bottom.Controls.Add(actions, 0, 1);
            _status = PanelUi.Label(Pick("Ready.", "Sẵn sàng.", "就绪。"), 9f, Typography.Weight.Regular, true);
            bottom.Controls.Add(_status, 0, 2);
            root.Controls.Add(bottom, 1, 2);

            Controls.Add(root);
        }

        void RefillGroups()
        {
            var counts = new Dictionary<string, int>();
            var order = new List<string>();
            foreach (TroubleshootEntry e in _all)
            {
                if (!counts.ContainsKey(e.Group)) { counts[e.Group] = 0; order.Add(e.Group); }
                counts[e.Group]++;
            }
            _groups.BeginUpdate();
            _groups.Items.Clear();
            _groups.Items.Add(Pick("All groups", "Tất cả nhóm", "全部分组") + " (" + _all.Count + ")");
            foreach (string g in order) _groups.Items.Add(g + " (" + counts[g] + ")");
            _groups.EndUpdate();
            _groups.SelectedIndex = 0;
        }

        string SelectedGroup()
        {
            int i = _groups.SelectedIndex;
            if (i <= 0) return null;
            string text = _groups.Items[i].ToString();
            int cut = text.LastIndexOf(" (", StringComparison.Ordinal);
            return cut > 0 ? text.Substring(0, cut) : text;
        }

        internal void SetSearch(string query)
        {
            _search.Text = query ?? string.Empty;
            Refill();
        }

        void Refill()
        {
            if (_list == null) return;
            string group = SelectedGroup();
            string q = CommandPaletteForm.Normalize(_search.Text);
            int level = _levelCombo.SelectedIndex;   // 0 all, 1..3
            int risk = _riskCombo.SelectedIndex - 1; // -1 all, 0..3
            _shown.Clear();
            foreach (TroubleshootEntry e in _all)
            {
                if (group != null && e.Group != group) continue;
                if (level > 0 && e.Level != level) continue;
                if (risk >= 0 && e.Risk != risk) continue;
                if (q.Length > 0)
                {
                    string hay = CommandPaletteForm.Normalize(
                        e.TitleEn + " " + e.TitleVi + " " + e.TitleZh + " " +
                        e.Group + " " + e.Subgroup + " " + e.Command + " " + e.Keywords);
                    bool ok = true;
                    foreach (string word in q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                        if (hay.IndexOf(word, StringComparison.Ordinal) < 0) { ok = false; break; }
                    if (!ok) continue;
                }
                _shown.Add(e);
            }
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (TroubleshootEntry e in _shown)
            {
                ListViewItem item;
                if (_errorsMode)
                {
                    item = new ListViewItem(e.Command);
                    item.SubItems.Add(e.Title);
                    item.SubItems.Add(e.Group);
                    item.SubItems.Add(LevelText(e.Level));
                }
                else
                {
                    item = new ListViewItem(RiskText(e.Risk));
                    item.SubItems.Add(LevelText(e.Level));
                    item.SubItems.Add(e.Title);
                    item.SubItems.Add(e.Command);
                    item.SubItems.Add((e.Admin ? "Admin" : "-") + (e.Restart ? " / Restart" : string.Empty));
                }
                item.Tag = e;
                _list.Items.Add(item);
            }
            _list.EndUpdate();
            _status.Text = _shown.Count + Pick(" item(s). Sorted basic to advanced in every group.",
                " mục. Đã sắp xếp cơ bản đến nâng cao trong mọi nhóm.", " 项。每组按基础到高级排序。");
            if (_list.Items.Count > 0) _list.Items[0].Selected = true;
            ShowDetail();
        }

        TroubleshootEntry Selected()
        {
            if (_list.SelectedItems.Count == 0) return null;
            return _list.SelectedItems[0].Tag as TroubleshootEntry;
        }

        static string LevelText(int level)
        {
            return level == 1 ? Pick("Basic", "Cơ bản", "基础")
                 : level == 2 ? Pick("Intermediate", "Trung cấp", "中级")
                 : Pick("Advanced", "Nâng cao", "高级");
        }

        static string RiskText(int risk)
        {
            return risk == 0 ? Pick("Read-only", "Chỉ đọc", "只读")
                 : risk == 1 ? Pick("Light fix", "Sửa nhẹ", "轻微修复")
                 : risk == 2 ? Pick("Disruptive", "Gián đoạn", "有中断")
                 : Pick("Guidance only", "Chỉ hướng dẫn", "仅指导");
        }

        void ShowDetail()
        {
            TroubleshootEntry e = Selected();
            bool runnable = e != null && !_errorsMode && e.Risk < 3 && e.Shell != "none";
            _copyBtn.Enabled = e != null;
            _runBtn.Enabled = runnable && _running == null;
            _psBtn.Enabled = runnable && e.Shell == "ps";
            _cmdBtn.Enabled = runnable && e.Shell == "cmd";
            _relatedBtn.Enabled = e != null;
            if (e == null) { _detail.Text = string.Empty; return; }
            var sb = new StringBuilder();
            sb.AppendLine(e.Title);
            sb.AppendLine(e.Group + "  ·  " + e.Subgroup + "  ·  " + LevelText(e.Level) + "  ·  " + RiskText(e.Risk)
                + (e.Admin ? "  ·  Admin" : string.Empty)
                + (e.Restart ? "  ·  " + Pick("restart may be needed", "có thể cần khởi động lại", "可能需要重启") : string.Empty));
            sb.AppendLine();
            if (_errorsMode)
            {
                sb.AppendLine(Pick("Code / message: ", "Mã / thông báo: ", "代码/消息：") + e.Command);
                sb.AppendLine();
                sb.AppendLine(Pick("Cause and fix, easiest first:", "Nguyên nhân và cách sửa, dễ trước khó sau:", "原因与修复，先易后难："));
                foreach (string step in e.DescVi.Split(new[] { " > " }, StringSplitOptions.RemoveEmptyEntries))
                    sb.AppendLine("  • " + step.Trim());
                sb.AppendLine();
                sb.AppendLine(Pick("Use Related commands to jump to allowlisted fix commands. Stop and call IT if data loss is possible.",
                    "Bấm Lệnh liên quan để nhảy tới lệnh sửa đã kiểm duyệt. Dừng và gọi IT nếu có nguy cơ mất dữ liệu.",
                    "点击相关命令跳转到已审核的修复命令。如有数据丢失风险请停止并联系 IT。"));
            }
            else
            {
                sb.AppendLine(e.DescVi);
                sb.AppendLine();
                sb.AppendLine(Pick("Exact command (preview before running):", "Lệnh nguyên văn (xem trước khi chạy):", "完整命令（运行前预览）："));
                sb.AppendLine("  " + e.Command);
                if (e.Risk == 3)
                {
                    sb.AppendLine();
                    sb.AppendLine(Pick("Guidance only: no run button. Follow the steps in a recovery environment or with IT support.",
                        "Chỉ hướng dẫn: không có nút chạy. Thực hiện trong môi trường khôi phục hoặc cùng IT hỗ trợ.",
                        "仅指导：无运行按钮。请在恢复环境中或在 IT 支持下操作。"));
                }
            }
            _detail.Text = sb.ToString();
        }

        // ---- parameter validation: placeholders only, strict shapes ----
        string ResolveParameters(string command)
        {
            string result = command;
            foreach (string ph in new[] { "{gateway}", "{host}", "{port}", "{drive}", "{folder}" })
            {
                if (result.IndexOf(ph, StringComparison.Ordinal) < 0) continue;
                string value = null;
                if (ph == "{folder}")
                {
                    using (var dlg = new FolderBrowserDialog())
                    {
                        dlg.Description = Pick("Choose a folder", "Chọn thư mục", "选择文件夹");
                        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
                        value = dlg.SelectedPath;
                    }
                    if (value.IndexOf('"') >= 0) return null;
                    // Quoting depends on context: '{folder}' in
                    // PowerShell, {folder}\file in CMD, bare {folder}.
                    if (result.IndexOf("'{folder}'", StringComparison.Ordinal) >= 0)
                        result = result.Replace("'{folder}'", "'" + value.Replace("'", "''") + "'");
                    else if (result.IndexOf("{folder}\\", StringComparison.Ordinal) >= 0)
                        result = result.Replace("{folder}\\", "\"" + value + "\"\\");
                    else
                        result = result.Replace(ph, "\"" + value + "\"");
                    continue;
                }
                else
                {
                    string label = ph == "{gateway}" ? Pick("Gateway IP", "IP gateway", "网关 IP")
                        : ph == "{host}" ? Pick("Host name or IP", "Tên máy hoặc IP", "主机名或 IP")
                        : ph == "{port}" ? Pick("Port (1-65535)", "Cổng (1-65535)", "端口 (1-65535)")
                        : Pick("Drive letter (C)", "Ký tự ổ đĩa (C)", "驱动器号 (C)");
                    value = Prompt(label, ph == "{gateway}" ? "192.168.1.1" : ph == "{port}" ? "443" : ph == "{drive}" ? "C" : string.Empty);
                    if (value == null) return null;
                    value = value.Trim();
                    bool ok;
                    if (ph == "{port}")
                    {
                        int port; ok = int.TryParse(value, out port) && port >= 1 && port <= 65535;
                    }
                    else if (ph == "{drive}")
                    {
                        ok = Regex.IsMatch(value, "^[A-Za-z]:?$");
                        // Catalog writes {drive}: / -DriveLetter {drive},
                        // so keep the bare letter only.
                        if (ok && value.Length == 2) value = value.Substring(0, 1);
                    }
                    else ok = Regex.IsMatch(value, "^[A-Za-z0-9._-]{1,253}$");
                    if (!ok)
                    {
                        MessageBox.Show(this, Pick("Invalid parameter. Nothing was run.",
                            "Tham số không hợp lệ. Chưa chạy gì cả.", "参数无效。未运行任何内容。"),
                            Pick("Troubleshoot commands", "Lệnh xử lý sự cố", "故障排查命令"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return null;
                    }
                }
                result = result.Replace(ph, value);
            }
            return result;
        }

        string Prompt(string label, string initial)
        {
            using (var form = new Form {
                Text = label, Width = Draw.SI(420), Height = Draw.SI(170),
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false, MaximizeBox = false })
            {
                var box = new TextBox { Dock = DockStyle.Top, Text = initial ?? string.Empty,
                    Font = Typography.Get(11f, Typography.Weight.Regular) };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Dock = DockStyle.Bottom, Height = Draw.SI(36) };
                form.Controls.Add(box);
                form.Controls.Add(ok);
                form.AcceptButton = ok;
                return form.ShowDialog(this) == DialogResult.OK ? box.Text : null;
            }
        }

        bool ConfirmRun(TroubleshootEntry e, string exactCommand)
        {
            if (e.Risk == 0) return true;
            string warning = e.Risk == 2
                ? Pick("DISRUPTIVE: this can drop the network, close apps or need a restart. Save your work first.\n\n",
                       "GIÁN ĐOẠN: có thể mất mạng, đóng ứng dụng hoặc cần khởi động lại. Hãy lưu việc trước.\n\n",
                       "有中断：可能断网、关闭应用或需要重启。请先保存工作。\n\n")
                : string.Empty;
            DialogResult r = MessageBox.Show(this,
                warning + Pick("Run this exact command?\n\n", "Chạy đúng lệnh này?\n\n", "运行此命令？\n\n") + exactCommand,
                Pick("Confirm", "Xác nhận", "确认"),
                MessageBoxButtons.YesNo,
                e.Risk == 2 ? MessageBoxIcon.Warning : MessageBoxIcon.Question);
            return r == DialogResult.Yes;
        }

        void CopySelected()
        {
            TroubleshootEntry e = Selected();
            if (e == null) return;
            string text = _errorsMode ? e.Command + " - " + e.Title : e.Command;
            try { Clipboard.SetText(text); _status.Text = Pick("Copied.", "Đã sao chép.", "已复制。"); }
            catch { }
        }

        void RelatedCommands()
        {
            TroubleshootEntry e = Selected();
            if (e == null || RelatedCommandsRequested == null) return;
            RelatedCommandsRequested(e.Keywords);
        }

        void OpenMicrosoftSupport()
        {
            try { Process.Start("https://support.microsoft.com/windows"); } catch { }
        }

        static bool ShellBlockedByIfeo(bool powershell)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine
                    .OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\" +
                        @"CurrentVersion\Image File Execution Options\" +
                        (powershell ? "powershell.exe" : "cmd.exe")))
                {
                    string debugger = key == null ? null
                        : key.GetValue("Debugger") as string;
                    return !string.IsNullOrEmpty(debugger) &&
                        debugger.IndexOf("taskkill",
                            StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        bool ReportShellBlocked(bool powershell)
        {
            if (!ShellBlockedByIfeo(powershell)) return false;
            string shell = powershell ? "PowerShell" : "CMD";
            string detail = Pick(
                shell + " is blocked by Execution Control (IFEO). Unblock it in Security > Execution Control, or use Copy and run the command in an approved terminal.",
                shell + " đang bị Kiểm soát thực thi chặn (IFEO). Bỏ chặn trong Bảo mật > Kiểm soát thực thi, hoặc dùng Sao chép và chạy lệnh trong terminal được phê duyệt.",
                shell + " 被执行控制阻止（IFEO）。在安全 > 执行控制中解除阻止，或复制命令到获批准的终端运行。");
            _status.Text = Pick("Not started: ", "Chưa chạy: ", "未启动：") + detail;
            Log("NOT STARTED: " + detail);
            return true;
        }

        static bool IsElevated()
        {
            try
            {
                using (var identity = System.Security.Principal
                    .WindowsIdentity.GetCurrent())
                    return new System.Security.Principal
                        .WindowsPrincipal(identity).IsInRole(
                        System.Security.Principal
                            .WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        void OpenAdminShell(bool powershell)
        {
            TroubleshootEntry e = Selected();
            if (e == null || e.Risk >= 3) return;
            string cmd = ResolveParameters(e.Command);
            if (cmd == null || !ConfirmRun(e, cmd)) return;
            if (ReportShellBlocked(powershell)) return;
            try
            {
                // Full System32 path: a broken PATH or a policy that
                // blocks the bare name must not look like a dead
                // button. The app already runs elevated, so only ask
                // for elevation when it is not (runas from an elevated
                // process can fail silently on some policies).
                string shell = powershell
                    ? Path.Combine(Environment.SystemDirectory,
                        "WindowsPowerShell", "v1.0", "powershell.exe")
                    : Path.Combine(Environment.SystemDirectory, "cmd.exe");
                if (!File.Exists(shell))
                    throw new FileNotFoundException(
                        Pick("Shell not found: ", "Không tìm thấy shell: ",
                            "未找到 shell：") + shell);
                var psi = new ProcessStartInfo {
                    FileName = shell,
                    Arguments = powershell
                        ? "-NoProfile -NoExit -Command \"" + cmd.Replace("\"", "\\\"") + "\""
                        : "/k " + cmd,
                    UseShellExecute = true
                };
                if (!IsElevated()) psi.Verb = "runas";
                Process.Start(psi);
                Log("[" + DateTime.Now.ToString("HH:mm:ss") + "] " +
                    (powershell ? "PS Admin" : "CMD Admin") + ": " + cmd);
            }
            catch (Exception ex)
            {
                // UAC declined / policy block etc: name the cause
                // honestly, never fake success.
                string detail = ex.Message;
                var win32 = ex as System.ComponentModel.Win32Exception;
                if (win32 != null && win32.NativeErrorCode == 1223)
                    detail = Pick("UAC was declined.",
                        "UAC đã bị từ chối.", "UAC 已被拒绝。");
                else if (win32 != null && win32.NativeErrorCode == 1260)
                    detail = Pick(
                        "Blocked by Windows policy (error 1260). Ask IT to allow PowerShell, or use Copy and run the command in an approved terminal.",
                        "Bị chính sách Windows chặn (lỗi 1260). Nhờ IT cho phép PowerShell, hoặc dùng Sao chép và chạy lệnh trong terminal được phê duyệt.",
                        "被 Windows 策略阻止（错误 1260）。请 IT 允许 PowerShell，或复制命令到获批准的终端运行。");
                else if (win32 != null && win32.NativeErrorCode == 5)
                    detail = Pick("Access denied (error 5).",
                        "Bị từ chối truy cập (lỗi 5).", "访问被拒绝（错误 5）。");
                _status.Text = Pick("Not started: ", "Chưa chạy: ", "未启动：") + detail;
                Log("NOT STARTED: " + detail);
            }
        }

        void RunCaptured()
        {
            TroubleshootEntry e = Selected();
            if (e == null || e.Risk >= 3 || _running != null) return;
            string cmd = ResolveParameters(e.Command);
            if (cmd == null || !ConfirmRun(e, cmd)) return;
            bool ps = e.Shell == "ps";
            if (ReportShellBlocked(ps)) return;
            var psi = new ProcessStartInfo {
                FileName = ps
                    ? Path.Combine(Environment.SystemDirectory,
                        "WindowsPowerShell", "v1.0", "powershell.exe")
                    : Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                Arguments = ps ? "-NoProfile -Command \"" + cmd.Replace("\"", "\\\"") + "\"" : "/c " + cmd,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            int timeoutSec = (cmd.IndexOf("sfc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              cmd.IndexOf("DISM", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              cmd.IndexOf("chkdsk", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              cmd.IndexOf("MpScan", StringComparison.OrdinalIgnoreCase) >= 0) ? 1800 : 120;
            _cancel = new CancellationTokenSource();
            CancellationToken token = _cancel.Token;
            Log("[" + DateTime.Now.ToString("HH:mm:ss") + "] RUN: " + cmd);
            _status.Text = Pick("Running…", "Đang chạy…", "运行中…");
            _runBtn.Enabled = false;
            _stopBtn.Enabled = true;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                int exit = -1;
                string error = null;
                var sw = Stopwatch.StartNew();
                try
                {
                    _running = Process.Start(psi);
                    _running.OutputDataReceived += (s, ev) => { if (ev.Data != null) Log(ev.Data); };
                    _running.ErrorDataReceived += (s, ev) => { if (ev.Data != null) Log(ev.Data); };
                    _running.BeginOutputReadLine();
                    _running.BeginErrorReadLine();
                    while (!_running.WaitForExit(500))
                    {
                        if (token.IsCancellationRequested) { try { _running.Kill(); } catch { } error = "cancelled"; break; }
                        if (sw.Elapsed.TotalSeconds > timeoutSec) { try { _running.Kill(); } catch { } error = "timeout"; break; }
                    }
                    if (error == null) exit = _running.ExitCode;
                }
                catch (Exception ex) { error = ex.Message; }
                finally
                {
                    _running = null;
                    sw.Stop();
                    string line = error != null
                        ? "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + error.ToUpperInvariant() + " after " + (int)sw.Elapsed.TotalSeconds + "s"
                        : "[" + DateTime.Now.ToString("HH:mm:ss") + "] Exit code " + exit + " in " + (int)sw.Elapsed.TotalSeconds + "s";
                    Log(line);
                    PanelUi.Ui(this, () =>
                    {
                        _stopBtn.Enabled = false;
                        _status.Text = line;
                        ShowDetail();
                    });
                }
            });
        }

        void StopRunning()
        {
            if (_cancel != null) _cancel.Cancel();
        }

        void Log(string line)
        {
            lock (_logText) _logText.AppendLine(line);
            PanelUi.Ui(this, () =>
            {
                _detail.AppendText(Environment.NewLine + line);
                _detail.SelectionStart = _detail.TextLength;
                _detail.ScrollToCaret();
            });
        }

        static string Redact(string text)
        {
            string t = text ?? string.Empty;
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile)) t = t.Replace(profile, "%USERPROFILE%");
            string user = Environment.UserName;
            if (!string.IsNullOrEmpty(user)) t = Regex.Replace(t, Regex.Escape(user), "<user>", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, "(?i)(password|passwd|token|secret)\\s*[:=]\\s*\\S+", "$1=<redacted>");
            return t;
        }

        void ExportLog()
        {
            using (var dlg = new SaveFileDialog {
                Filter = "Text (*.txt)|*.txt", FileName = "troubleshoot-log.txt" })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string body;
                    lock (_logText) body = _logText.ToString();
                    File.WriteAllText(dlg.FileName, Redact(body), Encoding.UTF8);
                    _status.Text = Pick("Log exported (redacted).", "Đã xuất nhật ký (đã che thông tin).", "日志已导出（已脱敏）。");
                }
                catch (Exception ex) { _status.Text = ex.Message; }
            }
        }
    }
}
