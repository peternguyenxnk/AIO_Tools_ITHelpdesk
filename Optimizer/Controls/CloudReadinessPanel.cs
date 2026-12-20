using System;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Cloud Readiness panel (Remaining Batch R3). Local preparation only:
    /// endpoint settings (disabled by default, HTTPS-validated, saved
    /// locally, never contacted), payload-shape previews, and a local
    /// signed-script package verifier. There is deliberately no Send /
    /// Connect / Sync button in this build - server components are WAITING
    /// (CLOUD_ROADMAP.md). Logic lives in CloudReadinessHelper.
    /// </summary>
    public sealed class CloudReadinessPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        CheckBox _enabledChk;
        TextBox _endpointBox;
        TextBox _groupBox;
        TextBox _pinnedBox;
        TextBox _output;
        Label _status;
        FluentButton _saveBtn;
        FluentButton _validateBtn;
        FluentButton _inventoryBtn;
        FluentButton _alertBtn;
        FluentButton _auditBtn;
        FluentButton _verifyScriptBtn;

        public CloudReadinessPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _toolTip.InitialDelay = 450;
            _toolTip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            LoadSettingsIntoUi();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 42, 42, 42, 0, 30);
            root.Controls.Add(PanelUi.Header(
                L("CLOUD READINESS (NO SERVER YET)", "SẴN SÀNG CLOUD (CHƯA CÓ SERVER)"),
                I18n.T("Cloud Readiness (no server yet)"),
                I18n.T("Disabled by default. Settings and previews stay on this PC; nothing is sent anywhere.")),
                0, 0);

            FlowLayoutPanel settingsBar = PanelUi.Toolbar();
            _enabledChk = new CheckBox
            {
                Text = I18n.T("Enable future cloud endpoint (readiness flag only)"),
                AutoSize = true,
                Checked = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(7), Draw.SI(12), 0)
            };
            _endpointBox = MakeTextBox(360, "https://fleet.example.com (your future server)");
            _groupBox = MakeTextBox(170, "Device group (optional)");
            _saveBtn = PanelUi.Button(I18n.T("Save Settings Locally"), 190,
                ButtonKind.Primary, SaveSettings);
            _validateBtn = PanelUi.Button(I18n.T("Validate Endpoint (no network)"), 240,
                ButtonKind.Standard, ValidateEndpoint);
            Hover(_saveBtn,
                "What it does: saves the endpoint/group to a local JSON file.\nCaution: saving never contacts the server; this build has no sync code.",
                "Lưu cục bộ, không kết nối mạng. Bản này chưa có mã đồng bộ.");
            Hover(_enabledChk,
                "What it does: records intent for a future cloud design.\nWhen OFF (default): standalone offline behaviour, unchanged.",
                "Mặc định TẮT: chạy offline độc lập như cũ.");
            settingsBar.Controls.AddRange(new Control[]
            {
                _enabledChk, _endpointBox, _groupBox, _saveBtn, _validateBtn
            });
            root.Controls.Add(settingsBar, 0, 1);

            FlowLayoutPanel previewBar = PanelUi.Toolbar();
            _inventoryBtn = PanelUi.Button(I18n.T("Preview Fleet Inventory Payload"), 260,
                ButtonKind.Standard, () => ShowPreview(
                    CloudReadinessHelper.FleetInventoryPreview(CurrentSettings())));
            _alertBtn = PanelUi.Button(I18n.T("Preview Alert Payload"), 200,
                ButtonKind.Standard, () => ShowPreview(
                    CloudReadinessHelper.AlertPreview()));
            _auditBtn = PanelUi.Button(I18n.T("Preview Audit Payload"), 200,
                ButtonKind.Standard, () => ShowPreview(
                    CloudReadinessHelper.AuditPreview()));
            previewBar.Controls.AddRange(new Control[]
            {
                _inventoryBtn, _alertBtn, _auditBtn
            });
            root.Controls.Add(previewBar, 0, 2);

            FlowLayoutPanel scriptBar = PanelUi.Toolbar();
            _pinnedBox = MakeTextBox(340,
                "Admin-pinned signer thumbprint (out-of-band)");
            _verifyScriptBtn = PanelUi.Button(I18n.T("Verify Script Package (local, never runs it)"),
                340, ButtonKind.Standard, VerifyScriptPackage);
            Hover(_verifyScriptBtn,
                "What it does: checks manifest SHA-256 + Authenticode trust + pinned signer.\nCaution: a manifest alone is not trust; the script is never executed here.",
                "Kiểm tra hash + chữ ký + thumbprint đã ghim. Không bao giờ chạy script tại đây.");
            scriptBar.Controls.AddRange(new Control[] { _pinnedBox, _verifyScriptBtn });
            root.Controls.Add(scriptBar, 0, 3);

            _output = PanelUi.LogBox(
                I18n.T("Cloud readiness, honestly:\r\n" +
                "- No server exists in this build and no endpoint is contacted, ever, by default or otherwise.\r\n" +
                "- Fleet sync, RBAC/device groups, signed script push, alert forwarding and central audit " +
                "are design-only (CLOUD_ROADMAP.md, WAITING_LIST section 2) and need owner-approved " +
                "architecture, threat model and privacy review before any code sends data.\r\n" +
                "- Payload previews show the documented JSON shapes (docs/cloud/*.schema.json) generated " +
                "locally so a future server can be built against a stable contract.\r\n" +
                "- Script verification is local and read-only; even a PASS does not run the script."));
            root.Controls.Add(_output, 0, 4);

            _status = PanelUi.Label(I18n.T("Ready. Cloud is disabled by default."),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 5);
            Controls.Add(root);
        }

        TextBox MakeTextBox(int width, string placeholderHint)
        {
            TextBox box = new TextBox
            {
                Width = Draw.SI(width),
                Height = Draw.SI(30),
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            _toolTip.SetToolTip(box, placeholderHint);
            return box;
        }


        // App-language only (owner rule, 2026-12-19): EN or VN, never both.
        static bool Vn { get { return OptionsHelper.CurrentOptions != null &&
            OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN; } }
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        void Hover(Control control, string english, string vietnamese)
        {
            bool vn = OptionsHelper.CurrentOptions != null &&
                OptionsHelper.CurrentOptions.LanguageCode == LanguageCode.VN;
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        CloudReadinessHelper.CloudSettings CurrentSettings()
        {
            return new CloudReadinessHelper.CloudSettings
            {
                Enabled = _enabledChk.Checked,
                Endpoint = _endpointBox.Text.Trim(),
                DeviceGroup = _groupBox.Text.Trim()
            };
        }

        void LoadSettingsIntoUi()
        {
            CloudReadinessHelper.CloudSettings settings =
                CloudReadinessHelper.LoadSettings();
            _enabledChk.Checked = settings.Enabled;
            _endpointBox.Text = settings.Endpoint;
            _groupBox.Text = settings.DeviceGroup;
            _status.Text = settings.Enabled
                ? "Readiness flag is ON locally. Still no server contact in this build."
                : "Ready. Cloud is disabled by default; nothing leaves this PC.";
        }

        void SaveSettings()
        {
            string error = CloudReadinessHelper.SaveSettings(CurrentSettings());
            _status.Text = error ?? "Saved locally. No network call was made.";
            if (error != null)
                FluentMessageBox.Show(this, error, "Cloud Readiness",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void ValidateEndpoint()
        {
            string endpoint = _endpointBox.Text.Trim();
            string error = endpoint.Length == 0 && !_enabledChk.Checked
                ? null
                : CloudReadinessHelper.ValidateHttpsEndpoint(endpoint);
            _status.Text = error ??
                "Endpoint syntax is valid HTTPS. Reachability was NOT tested (no network call).";
            if (error != null)
                FluentMessageBox.Show(this, error, "Cloud Readiness",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void ShowPreview(string json)
        {
            _output.Text = json +
                "\r\n\r\n(Generated locally for preview only - not sent anywhere.)";
            _status.Text = I18n.T("Preview generated locally; nothing was sent.");
        }

        void VerifyScriptPackage()
        {
            string manifestPath;
            string scriptPath;
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Script package manifest (*.json)|*.json|All files (*.*)|*.*",
                Title = "Select script package manifest JSON"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                manifestPath = ofd.FileName;
            }
            using (OpenFileDialog ofd = new OpenFileDialog
            {
                Filter = "Script (*.ps1;*.bat;*.cmd)|*.ps1;*.bat;*.cmd|All files (*.*)|*.*",
                Title = "Select the script file named by the manifest"
            })
            {
                if (ofd.ShowDialog(this) != DialogResult.OK) return;
                scriptPath = ofd.FileName;
            }
            CloudReadinessHelper.ScriptVerifyResult result =
                CloudReadinessHelper.VerifyScriptPackage(
                    manifestPath, scriptPath, _pinnedBox.Text.Trim());
            _output.Text = result.Describe();
            _status.Text = result.Verdict;
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
