using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// PlaybooksPanel — Guided Remediation category (R2).
    ///
    /// Flow enforced by the UI: pick playbook -> read symptom/steps ->
    /// Start (creates a System Restore Point first, verified; if that
    /// fails the user must explicitly choose to continue without one) ->
    /// work steps one by one, each linking to the existing tool tab ->
    /// mark done/skipped -> Verify -> Finish, or Rollback guidance.
    /// Every event is written to the hash-chained audit log.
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

        List<Playbook> _catalog = new List<Playbook>();
        Playbook _active;
        bool _restorePointCreated;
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
                L("Step-by-step fixes with a restore point first, verification, and rollback.",
                  "Sửa từng bước với điểm khôi phục trước, kiểm chứng và hoàn tác.")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            _startBtn = PanelUi.Button("Start Playbook (restore point first)", 320,
                ButtonKind.Primary, StartPlaybook);
            _openToolBtn = PanelUi.Button("Open Linked Tool", 170, ButtonKind.Standard,
                OpenLinkedTool);
            _doneBtn = PanelUi.Button("Mark Step Done", 150, ButtonKind.Standard,
                () => MarkStep(true));
            _skipBtn = PanelUi.Button("Skip Step", 110, ButtonKind.Subtle,
                () => MarkStep(false));
            _verifyBtn = PanelUi.Button("Verify Result", 140, ButtonKind.Standard,
                VerifyResult);
            _rollbackBtn = PanelUi.Button("Rollback Guidance", 180, ButtonKind.Subtle,
                RollbackGuidance);
            _finishBtn = PanelUi.Button("Finish Playbook", 160, ButtonKind.Standard,
                FinishPlaybook);
            Hover(_startBtn,
                "What it does: creates a System Restore Point, then unlocks steps.\nCaution: restore points do not protect personal files.",
                "Tạo điểm khôi phục hệ thống trước, rồi mở các bước. Không bảo vệ tệp cá nhân.");
            Hover(_rollbackBtn,
                "What it does: shows per-step undo + restore options.\nCaution: read limits before using System Restore.",
                "Hiển thị cách hoàn tác từng bước và khôi phục.");
            bar.Controls.AddRange(new Control[]
            {
                _startBtn, _openToolBtn, _doneBtn, _skipBtn,
                _verifyBtn, _rollbackBtn, _finishBtn
            });
            root.Controls.Add(bar, 0, 1);

            _playbookList = PanelUi.ListView(
                new[] { "Playbook", "Symptom", "Steps" },
                new[] { 320, 640, 80 });
            _playbookList.SelectedIndexChanged += (s, e) => OnPlaybookSelected();
            root.Controls.Add(_playbookList, 0, 2);

            _stepList = PanelUi.ListView(
                new[] { "#", "Step", "Linked tool", "State" },
                new[] { 50, 560, 220, 160 });
            _stepList.SelectedIndexChanged += (s, e) => UpdateStepDetail();
            root.Controls.Add(_stepList, 0, 3);

            _detail = PanelUi.LogBox(
                "Pick a playbook. Safety flow: explain -> restore point -> one change at a " +
                "time -> verify -> rollback if verification fails. Every step is audit-logged. " +
                "Restore-point limits: rolls back system files/registry/drivers, NOT personal " +
                "files and not secure-erase/deleted data.");
            root.Controls.Add(_detail, 0, 4);

            _status = PanelUi.Label("Ready.", 9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
        }


        // App-language only (owner rule, 2026-12-19): EN or VN, never both.
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return Vn ? vn : en; }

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
                L("Press Start Playbook: a System Restore Point is created and verified " +
                  "first. Then work the steps in order, one change at a time.",
                  "Bấm Bắt đầu Playbook: System Restore Point được tạo và kiểm chứng trước. " +
                  "Sau đó làm các bước theo thứ tự, mỗi lần một thay đổi.");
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
                            "\r\n\r\nContinue WITHOUT a restore point? Rollback will " +
                            "then rely only on per-step undo. (Windows throttles " +
                            "restore points to one per 24 h by default - a recent " +
                            "point may already cover you; check Restore & Undo.)",
                            "Playbook safety", MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);
                        if (choice != DialogResult.Yes)
                        {
                            AuditChainHelper.Append("PlaybookAborted",
                                p.Id + ": aborted, restore point failed: " + message);
                            SetStatus("Playbook not started (no restore point).");
                            return;
                        }
                    }
                    _active = p;
                    _restorePointCreated = created;
                    _doneSteps.Clear();
                    _skippedSteps.Clear();
                    AuditChainHelper.Append("PlaybookStarted",
                        p.Id + " (" + p.TitleEn + "), restore point " +
                        (created ? "created+verified" : "NOT created, user continued") + ".");
                    RenderSteps(p);
                    if (_stepList.Items.Count > 0) _stepList.Items[0].Selected = true;
                    UpdateStepDetail();
                    SetStatus("Playbook started: " + p.TitleEn +
                        (created ? " (restore point ready)." : " (NO restore point)."));
                });
            });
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
                SetStatus("Start the playbook first (restore point step).");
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
                "- If NOT fixed: use Rollback Guidance, then escalate with a Report & " +
                "Dispatch HTML report attached.\r\n" +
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
                    "and consider a Report & Dispatch report for escalation.") +
                "\r\nAudit-logged. The restore point (if created) remains available " +
                "in Restore & Undo until Windows ages it out.";
            SetStatus("Playbook finished (" + (resolved ? "resolved" : "not resolved") + ").");
            _active = null;
            _restorePointCreated = false;
            _doneSteps.Clear();
            _skippedSteps.Clear();
            Playbook selected = SelectedPlaybook();
            if (selected != null) RenderSteps(selected);
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
