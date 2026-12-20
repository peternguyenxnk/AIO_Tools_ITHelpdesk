using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// PlaybooksPanel — Guided Remediation category (R2).
    ///
    /// Flow enforced by the UI (owner safety flow, 2026-12-19):
    /// pick playbook -> Start begins with READ-ONLY checks only ->
    /// before the first Change step is opened or marked done, the
    /// user must explicitly confirm and a System Restore Point is
    /// created+verified (continuing without one is a separate
    /// explicit choice) -> one change at a time -> Verify ->
    /// Evidence/Report -> Finish, or Rollback guidance.
    /// Evidence-only playbooks change nothing and never demand a
    /// restore point. Every event is audit-logged.
    ///
    /// Playbooks contain NO remediation code of their own: steps link to
    /// Cleaner / Network / Startup / Drivers / Overview / Diagnostics /
    /// Software / Alerts tabs via NavigateRequested (MainForm maps keys
    /// to tabs). Rollback = per-step undo text + Restore &amp; Undo tab +
    /// the restore point created at start, with honest limits printed.
    /// </summary>
    public sealed class PlaybooksPanel : UserControl, IThemeable {
        internal event Func<string, bool> NavigateRequested; // returns true only when the target tab actually opened

        readonly ToolTip _toolTip = new ToolTip();
        Label _status;
        bool _busy;

        PanelUi.BufferedListView _playbookList;
        PanelUi.BufferedListView _stepList;
        TextBox _detail;
        FluentButton _startBtn;
        FluentButton _openToolBtn;
        FluentButton _doneBtn;
        FluentButton _skipBtn;
        FluentButton _verifyBtn;
        FluentButton _rollbackBtn;
        FluentButton _finishBtn;
        FluentButton _evidenceBtn;
        FluentButton _printerBtn;
        FluentButton _updateBtn;
        FluentButton _bsodBtn;

        List<Playbook> _catalog = new List<Playbook>();
        Playbook _active;
        bool _restorePointCreated;
        bool _changeGatePassed;
        readonly HashSet<int> _doneSteps = new HashSet<int>();
        readonly HashSet<int> _skippedSteps = new HashSet<int>();

        public PlaybooksPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            LoadCatalog();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 0, 118, 30);
            root.Controls.Add(PanelUi.Header(
                L("GUIDED REMEDIATION", "KHẮC PHỤC CÓ HƯỚNG DẪN"),
                L("Remediation Playbooks", "Playbook khắc phục"),
                L("Read-only checks first, confirm before any change, then verify and collect evidence.",
                  "Kiểm tra chỉ đọc trước, xác nhận trước mọi thay đổi, rồi kiểm chứng và thu thập bằng chứng.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _startBtn = PanelUi.Button(I18n.T("Start Playbook (read-only checks first)"), 340,
                ButtonKind.Primary, StartPlaybook);
            _openToolBtn = PanelUi.Button(I18n.T("Open Linked Tool"), 170, ButtonKind.Standard,
                OpenLinkedTool);
            _doneBtn = PanelUi.Button(I18n.T("Mark Step Done"), 150, ButtonKind.Standard,
                () => MarkStep(true));
            _skipBtn = PanelUi.Button(I18n.T("Skip Step"), 110, ButtonKind.Subtle,
                () => MarkStep(false));
            _verifyBtn = PanelUi.Button(I18n.T("Verify Result"), 140, ButtonKind.Standard,
                VerifyResult);
            _rollbackBtn = PanelUi.Button(I18n.T("Rollback Guidance"), 180, ButtonKind.Subtle,
                RollbackGuidance);
            _finishBtn = PanelUi.Button(I18n.T("Finish Playbook"), 160, ButtonKind.Standard,
                FinishPlaybook);
            _evidenceBtn = PanelUi.Button(I18n.T("Evidence / Report"), 170, ButtonKind.Standard,
                OpenEvidenceReport);
            _printerBtn = PanelUi.Button(I18n.T("Printer Troubleshooter"), 220,
                ButtonKind.Standard, () => OpenTroubleshooters(0));
            _updateBtn = PanelUi.Button(I18n.T("Windows Update Troubleshooter"), 280,
                ButtonKind.Standard, () => OpenTroubleshooters(1));
            _bsodBtn = PanelUi.Button(I18n.T("Crash Dumps (BSOD)"), 200,
                ButtonKind.Standard, () => OpenTroubleshooters(2));
            Hover(_printerBtn,
                "What it does: read-only printer checks (spooler, default, offline, stuck queue), then confirmed fixes.",
                "Kiểm tra máy in chỉ đọc (spooler, mặc định, offline, hàng đợi kẹt), rồi sửa có xác nhận.");
            Hover(_updateBtn,
                "What it does: read-only Windows Update checks, then confirmed cache reset / scan.",
                "Kiểm tra Windows Update chỉ đọc, rồi đặt lại bộ nhớ đệm / quét có xác nhận.");
            Hover(_bsodBtn,
                "What it does: read-only crash-dump triage with bugcheck explanation. No certain root-cause claims.",
                "Phân tích crash dump chỉ đọc kèm giải thích mã lỗi. Không khẳng định chắc nguyên nhân.");
            Hover(_startBtn,
                "What it does: starts the playbook with read-only checks.\nCaution: before the first change step you must confirm, and a verified restore point is created then.",
                "Bắt đầu playbook với kiểm tra chỉ đọc. Trước bước thay đổi đầu tiên bạn phải xác nhận và điểm khôi phục được tạo khi đó.");
            Hover(_evidenceBtn,
                "What it does: opens Reports, Alerts & Audit > Reports & Dispatch to export evidence for the ticket.\nCaution: exporting changes nothing on this PC.",
                "Mở Báo cáo, Cảnh báo & Kiểm toán > Báo cáo & Gửi đi để xuất bằng chứng cho ticket.");
            Hover(_rollbackBtn,
                "What it does: shows per-step undo + restore options.\nCaution: read limits before using System Restore.",
                "Hiển thị cách hoàn tác từng bước và khôi phục.");
            bar.Controls.AddRange(new Control[]
            {
                _startBtn, _openToolBtn, _doneBtn, _skipBtn,
                _verifyBtn, _rollbackBtn, _evidenceBtn, _finishBtn,
                _printerBtn, _updateBtn, _bsodBtn
            });
            root.Controls.Add(bar, 0, 1);

            _playbookList = PanelUi.ListView(
                new[] { I18n.T("Playbook"), I18n.T("Symptom"), I18n.T("Steps") },
                new[] { 320, 640, 80 });
            _playbookList.SelectedIndexChanged += (s, e) => OnPlaybookSelected();
            root.Controls.Add(_playbookList, 0, 2);

            _stepList = PanelUi.ListView(
                new[] { "#", I18n.T("Step"), I18n.T("Type"), I18n.T("Linked tool"), I18n.T("State") },
                new[] { 50, 520, 130, 220, 140 });
            _stepList.SelectedIndexChanged += (s, e) => UpdateStepDetail();
            root.Controls.Add(_stepList, 0, 3);

            _detail = PanelUi.LogBox(
                I18n.T("Pick a playbook. Safety flow: read-only checks first -> confirm before " +
                "the first change (verified restore point then) -> one change at a time -> " +
                "verify -> evidence/report -> rollback if verification fails. Every step is audit-logged. " +
                "Restore-point limits: rolls back system files/registry/drivers, NOT personal " +
                "files and not secure-erase/deleted data."));
            root.Controls.Add(_detail, 0, 4);

            _status = PanelUi.Label(I18n.T("Ready."), 9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
        }


        // App-language only (owner rule, 2026-12-19): EN or VN, never both.
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, L(english, vietnamese));
        }

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () => { _status.Text = text; });
        }

        void LoadCatalog()
        {
            _catalog = PlaybookHelper.Catalog();
            _playbookList.BeginUpdate();
            _playbookList.Items.Clear();
            foreach (Playbook p in _catalog)
            {
                ListViewItem item = new ListViewItem(new[]
                {
                    L(p.TitleEn, p.TitleVn),
                    L(p.SymptomEn, p.SymptomVn),
                    p.Steps.Count.ToString()
                });
                item.Tag = p;
                _playbookList.Items.Add(item);
            }
            _playbookList.EndUpdate();
            if (_playbookList.Items.Count > 0)
                _playbookList.Items[0].Selected = true;
        }

        Playbook SelectedPlaybook()
        {
            if (_playbookList.SelectedItems.Count != 1) return null;
            return _playbookList.SelectedItems[0].Tag as Playbook;
        }

        void OnPlaybookSelected()
        {
            Playbook p = SelectedPlaybook();
            if (p == null) return;
            if (_active != null && !string.Equals(_active.Id, p.Id, StringComparison.Ordinal))
            {
                // Switching catalog selection does not abandon the active
                // run silently; steps below still show the active one.
                SetStatus("Playbook '" + _active.TitleEn + "' is active. Finish it " +
                    "before starting another.");
                RenderSteps(_active);
                return;
            }
            RenderSteps(p);
            _detail.Text = L(p.TitleEn, p.TitleVn) + "\r\n" +
                L(p.SymptomEn, p.SymptomVn) + "\r\n\r\n" +
                L("Press Start Playbook: read-only checks come first. Before the first " +
                  "change step you confirm explicitly and a verified restore point is created.",
                  "Bấm Bắt đầu Playbook: kiểm tra chỉ đọc trước. Trước bước thay đổi đầu tiên " +
                  "bạn xác nhận rõ ràng và điểm khôi phục được tạo, kiểm chứng.");
        }

        void RenderSteps(Playbook p)
        {
            PanelUi.Ui(this, () =>
            {
                _stepList.BeginUpdate();
                _stepList.Items.Clear();
                for (int i = 0; i < p.Steps.Count; i++)
                {
                    PlaybookStep step = p.Steps[i];
                    string state = _active == null ? "not started"
                        : _doneSteps.Contains(i) ? "DONE"
                        : _skippedSteps.Contains(i) ? "SKIPPED" : "pending";
                    ListViewItem item = new ListViewItem(new[]
                    {
                        (i + 1).ToString(),
                        L(step.TitleEn, step.TitleVn),
                        step.Kind == PlaybookStepKind.Change
                            ? L("CHANGE (confirm)", "THAY ĐỔI (xác nhận)")
                            : step.Kind == PlaybookStepKind.Evidence
                                ? L("EVIDENCE", "BẰNG CHỨNG")
                                : L("READ-ONLY", "CHỈ ĐỌC"),
                        step.NavigateLabel.Length > 0 ? step.NavigateLabel : "(manual)",
                        state
                    });
                    item.Tag = i;
                    _stepList.Items.Add(item);
                }
                _stepList.EndUpdate();
            });
        }

        int SelectedStepIndex()
        {
            if (_stepList.SelectedItems.Count != 1) return -1;
            object tag = _stepList.SelectedItems[0].Tag;
            return tag is int ? (int)tag : -1;
        }

        void UpdateStepDetail()
        {
            Playbook p = _active ?? SelectedPlaybook();
            int index = SelectedStepIndex();
            if (p == null || index < 0 || index >= p.Steps.Count) return;
            PlaybookStep step = p.Steps[index];
            _detail.Text = "Step " + (index + 1) + "/" + p.Steps.Count + ": " +
                L(step.TitleEn, step.TitleVn) + "\r\n\r\n" +
                L(step.DetailEn, step.DetailVn) +
                (step.UndoEn.Length > 0
                    ? L("\r\n\r\nUndo for this step: ", "\r\n\r\nHoàn tác bước này: ") +
                      step.UndoEn
                    : L("\r\n\r\nRead-only step: nothing to undo.",
                        "\r\n\r\nBước chỉ đọc: không có gì để hoàn tác."));
        }

        void StartPlaybook()
        {
            if (_busy) return;
            Playbook p = SelectedPlaybook();
            if (p == null)
            {
                SetStatus("Select a playbook first.");
                return;
            }
            if (_active != null)
            {
                SetStatus("Finish the active playbook first.");
                return;
            }
            // Read-only checks first: starting changes nothing and
            // creates no restore point. The confirmation + verified
            // restore point gate runs before the first Change step
            // (EnsureChangeGate), so evidence-only playbooks never
            // demand one.
            _active = p;
            _restorePointCreated = false;
            _changeGatePassed = false;
            _doneSteps.Clear();
            _skippedSteps.Clear();
            AuditChainHelper.Append("PlaybookStarted",
                p.Id + " (" + p.TitleEn + "), read-only checks first.");
            RenderSteps(p);
            if (_stepList.Items.Count > 0) _stepList.Items[0].Selected = true;
            UpdateStepDetail();
            SetStatus("Playbook started: " + p.TitleEn +
                " (read-only checks first; confirm before any change).");
        }

        // Gate before the first Change step: explicit confirmation,
        // then a verified restore point. Continuing without one is
        // a separate explicit choice. ReadOnly/Evidence steps and
        // later Change steps pass straight through.
        void EnsureChangeGate(int index, Action proceed)
        {
            Playbook p = _active;
            if (p == null || index < 0 || index >= p.Steps.Count) return;
            if (p.Steps[index].Kind != PlaybookStepKind.Change || _changeGatePassed)
            {
                proceed();
                return;
            }
            if (_busy) return;
            DialogResult confirm = FluentMessageBox.Show(this,
                L("Step " + (index + 1) + " CHANGES this PC:\r\n" +
                  p.Steps[index].TitleEn + "\r\n\r\n" +
                  "Confirm to proceed. A System Restore Point will be " +
                  "created and verified first; read-only checks are done.",
                  "Bước " + (index + 1) + " THAY ĐỔI máy này:\r\n" +
                  p.Steps[index].TitleVn + "\r\n\r\n" +
                  "Xác nhận để tiếp tục. System Restore Point sẽ được tạo " +
                  "và kiểm chứng trước; kiểm tra chỉ đọc đã xong."),
                L("Confirm change step", "Xác nhận bước thay đổi"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes)
            {
                AuditChainHelper.Append("PlaybookChangeDeclined",
                    p.Id + " step " + (index + 1) + ": user declined change confirmation.");
                SetStatus("Change step not confirmed - nothing was changed.");
                return;
            }
            _busy = true;
            SetStatus("Creating System Restore Point (verified)...");
            string description = "AIO Playbook: " + p.TitleEn;
            Task.Run(() =>
            {
                string message;
                bool created = TweakUndoHelper.CreateRestorePointVerified(
                    description, out message);
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    if (!created)
                    {
                        DialogResult choice = FluentMessageBox.Show(this,
                            "Restore point could NOT be created/verified:\r\n" + message +
                            "\r\n\r\nContinue the change WITHOUT a restore point? " +
                            "Rollback will then rely only on per-step undo. (Windows " +
                            "throttles restore points to one per 24 h by default - a " +
                            "recent point may already cover you; check Restore & Undo.)",
                            "Playbook safety", MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);
                        if (choice != DialogResult.Yes)
                        {
                            AuditChainHelper.Append("PlaybookChangeAborted",
                                p.Id + " step " + (index + 1) +
                                ": aborted, restore point failed: " + message);
                            SetStatus("Change step not started (no restore point).");
                            return;
                        }
                    }
                    _restorePointCreated = created;
                    _changeGatePassed = true;
                    AuditChainHelper.Append("PlaybookChangeConfirmed",
                        p.Id + " step " + (index + 1) + ", restore point " +
                        (created ? "created+verified" : "NOT created, user continued") + ".");
                    proceed();
                });
            });
        }

        void OpenTroubleshooters(int tab)
        {
            // Printer (tab 0) now lives in Devices & Drivers /
            // Printer; this button is a shortcut there so there is
            // one place that changes printer state. The dialog
            // remains only as a fallback and for Update/BSOD tabs.
            if (tab == 0)
            {
                Func<string, bool> handler = NavigateRequested;
                if (handler != null && handler("printer"))
                {
                    SetStatus("Opened Devices & Drivers / Printer.");
                    return;
                }
            }
            using (TroubleshootersForm form = new TroubleshootersForm(tab))
                form.ShowDialog(this);
        }

        void OpenEvidenceReport()
        {
            Func<string, bool> handler = NavigateRequested;
            bool opened = handler != null && handler("reports");
            Playbook p = _active ?? SelectedPlaybook();
            AuditChainHelper.Append(opened ? "PlaybookEvidenceOpened" : "PlaybookEvidenceOpenFailed",
                (p != null ? p.Id : "(none)") +
                ": Reports & Dispatch evidence/report link.");
            SetStatus(opened
                ? "Opened Reports & Dispatch - export the HTML report as ticket evidence."
                : "Could not open Reports & Dispatch (target not available).");
        }

        void OpenLinkedTool()
        {
            Playbook p = _active ?? SelectedPlaybook();
            int index = SelectedStepIndex();
            if (p == null || index < 0 || index >= p.Steps.Count)
            {
                SetStatus("Select a step first.");
                return;
            }
            PlaybookStep step = p.Steps[index];
            EnsureChangeGate(index, () => OpenLinkedToolConfirmed(p, index));
        }

        void OpenLinkedToolConfirmed(Playbook p, int index)
        {
            PlaybookStep step = p.Steps[index];
            if (step.NavigateTo.Length == 0)
            {
                SetStatus("This is a manual step (Windows Settings / physical check).");
                return;
            }
            Func<string, bool> handler = NavigateRequested;
            bool opened = handler != null && handler(step.NavigateTo);
            AuditChainHelper.Append(opened ? "PlaybookStepToolOpened" : "PlaybookStepToolOpenFailed",
                p.Id + " step " + (index + 1) + " -> " + step.NavigateTo +
                (opened ? string.Empty : " (target tab not found/disabled)"));
            SetStatus(opened
                ? "Opened linked tool for step " + (index + 1) + ". Return here to mark it done."
                : "Could not open the linked tool for step " + (index + 1) +
                  " (target '" + step.NavigateTo + "' not available). Do this step manually.");
        }

        void MarkStep(bool done)
        {
            if (_active == null)
            {
                SetStatus("Start the playbook first (read-only checks).");
                return;
            }
            int index = SelectedStepIndex();
            if (index < 0)
            {
                SetStatus("Select a step first.");
                return;
            }
            if (done)
            {
                EnsureChangeGate(index, () => MarkStepConfirmed(true, index));
                return;
            }
            MarkStepConfirmed(false, index);
        }

        void MarkStepConfirmed(bool done, int index)
        {
            if (done)
            {
                _doneSteps.Add(index);
                _skippedSteps.Remove(index);
            }
            else
            {
                _skippedSteps.Add(index);
                _doneSteps.Remove(index);
            }
            AuditChainHelper.Append(done ? "PlaybookStepDone" : "PlaybookStepSkipped",
                _active.Id + " step " + (index + 1) + ": " +
                _active.Steps[index].TitleEn);
            RenderSteps(_active);
            if (index + 1 < _stepList.Items.Count)
                _stepList.Items[index + 1].Selected = true;
            SetStatus("Step " + (index + 1) + (done ? " done." : " skipped.") +
                " Progress: " + _doneSteps.Count + " done, " +
                _skippedSteps.Count + " skipped, of " + _active.Steps.Count + ".");
        }

        void VerifyResult()
        {
            if (_active == null)
            {
                SetStatus("Start the playbook first.");
                return;
            }
            int remaining = _active.Steps.Count - _doneSteps.Count - _skippedSteps.Count;
            _detail.Text = "Verification checklist for '" + _active.TitleEn + "':\r\n" +
                "- Reproduce the original symptom: is it gone?\r\n" +
                "- Steps done: " + _doneSteps.Count + ", skipped: " +
                _skippedSteps.Count + ", remaining: " + remaining + ".\r\n" +
                "- If NOT fixed: use Rollback Guidance, then escalate with a Reports & " +
                "Dispatch HTML report attached (Evidence / Report button).\r\n" +
                "- If fixed: Finish Playbook (audit-logged).";
            AuditChainHelper.Append("PlaybookVerify",
                _active.Id + ": verification checklist shown, " + remaining +
                " step(s) remaining.");
            SetStatus(remaining == 0
                ? "All steps handled - verify the symptom, then Finish."
                : remaining + " step(s) still pending.");
        }

        void RollbackGuidance()
        {
            Playbook p = _active ?? SelectedPlaybook();
            if (p == null)
            {
                SetStatus("Select a playbook first.");
                return;
            }
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine("Rollback guidance - " + p.TitleEn);
            sb.AppendLine();
            for (int i = 0; i < p.Steps.Count; i++)
            {
                if (p.Steps[i].UndoEn.Length == 0) continue;
                sb.AppendLine("Step " + (i + 1) + " (" + p.Steps[i].TitleEn +
                    "): " + p.Steps[i].UndoEn);
            }
            sb.AppendLine();
            sb.AppendLine("App-level undo: History & Recovery > Restore & Undo subtab (tweak history, Global " +
                "Restore Defaults, restore-point list).");
            sb.AppendLine(_restorePointCreated
                ? "System Restore: the point created at playbook start is available in " +
                  "Restore & Undo / Windows System Restore. It rolls back system " +
                  "files, registry and drivers - NOT personal files."
                : "System Restore: NO restore point was created for this run; use " +
                  "per-step undo above or an earlier point from Restore & Undo.");
            _detail.Text = sb.ToString();
            AuditChainHelper.Append("PlaybookRollbackGuidance", p.Id +
                ": rollback guidance shown.");
            SetStatus("Rollback guidance shown. Nothing was changed by viewing it.");
        }

        void FinishPlaybook()
        {
            if (_active == null)
            {
                SetStatus("No active playbook.");
                return;
            }
            DialogResult fixedChoice = FluentMessageBox.Show(this,
                "Is the original problem fixed?\r\n\r\nYes = finish as resolved. " +
                "No = finish as NOT resolved (rollback/escalation still available).",
                "Finish playbook", MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question);
            if (fixedChoice == DialogResult.Cancel) return;
            bool resolved = fixedChoice == DialogResult.Yes;
            AuditChainHelper.Append("PlaybookFinished",
                _active.Id + ": " + (resolved ? "RESOLVED" : "NOT resolved") +
                ", " + _doneSteps.Count + " done, " + _skippedSteps.Count +
                " skipped, restore point " +
                (_restorePointCreated ? "created" : "not created") + ".");
            _detail.Text = "Playbook '" + _active.TitleEn + "' finished: " +
                (resolved ? "RESOLVED." : "NOT resolved - see Rollback Guidance " +
                    "and consider a Reports & Dispatch report for escalation.") +
                "\r\nAudit-logged. The restore point (if created) remains available " +
                "in Restore & Undo until Windows ages it out.";
            SetStatus("Playbook finished (" + (resolved ? "resolved" : "not resolved") + ").");
            _active = null;
            _restorePointCreated = false;
            _changeGatePassed = false;
            _doneSteps.Clear();
            _skippedSteps.Clear();
            Playbook selected = SelectedPlaybook();
            if (selected != null) RenderSteps(selected);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PanelUi.AuditGeometry(this, "Playbooks");
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
