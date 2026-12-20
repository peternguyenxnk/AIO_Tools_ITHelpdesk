using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Central Monitoring panel (1.1): configure the ingestion API
    /// endpoint/token, preview the exact JSON payload, send now and
    /// open Grafana. Nothing is sent until the user saves settings
    /// and presses Send (scheduled sending is a later phase).
    /// </summary>
    public sealed class MonitoringPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        TextBox _endpoint;
        TextBox _grafana;
        TextBox _group;
        TextBox _token;
        TextBox _interval;
        CheckBox _enabled;
        TextBox _output;
        Label _status;
        bool _busy;

        public MonitoringPanel()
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
            Padding = new Padding(Draw.SI(14), Draw.SI(10),
                Draw.SI(14), Draw.SI(10));
            TableLayoutPanel root = PanelUi.Rows(74, 300, 0, 30);
            root.Controls.Add(PanelUi.Header(
                L("MONITORING", "GIÁM SÁT"),
                L("Central Monitoring / Grafana",
                  "Giám sát tập trung / Grafana"),
                L("Send this machine's hardware, installed software " +
                  "and Windows/Office license status to the central " +
                  "server for Grafana dashboards. Only the last 5 " +
                  "characters of product keys are sent.",
                  "Gửi phần cứng, phần mềm đã cài và trạng thái " +
                  "license Windows/Office của máy này lên server " +
                  "tập trung để hiển thị trên Grafana. Chỉ gửi 5 " +
                  "ký tự cuối của product key."),
                ModuleKind.Monitoring),
                0, 0);

            MonitoringHelper.Settings settings = MonitoringHelper.Load();
            _endpoint = Input(settings.Endpoint);
            _grafana = Input(settings.GrafanaUrl);
            _group = Input(settings.Group);
            _token = Input(string.Empty);
            _token.UseSystemPasswordChar = true;
            _interval = Input(settings.IntervalMinutes.ToString());
            _enabled = new CheckBox
            {
                Text = L("Enable scheduled sending (later phase)",
                         "Bật gửi định kỳ (giai đoạn sau)"),
                Checked = settings.Enabled,
                AutoSize = true
            };

            FluentButton saveBtn = PanelUi.Button(
                L("Save Settings", "Lưu cấu hình"), 180,
                ButtonKind.Primary, Save);
            FluentButton previewBtn = PanelUi.Button(
                L("Preview Payload", "Xem dữ liệu sẽ gửi"), 230,
                ButtonKind.Standard, Preview);
            FluentButton sendBtn = PanelUi.Button(
                L("Send Now", "Gửi ngay"), 160,
                ButtonKind.Standard, Send);
            FluentButton grafanaBtn = PanelUi.Button(
                L("Open Grafana", "Mở Grafana"), 180,
                ButtonKind.Standard,
                () => ShowResult(MonitoringHelper.OpenGrafana()));
            Hover(sendBtn,
                "What it does: collects hardware, installed software and license status and POSTs JSON to the ingestion API with the saved token.\\nCaution: the payload preview shows exactly what leaves this PC.",
                "Thu thập phần cứng, phần mềm đã cài, trạng thái license và gửi JSON lên API bằng token đã lưu. Xem trước dữ liệu để biết chính xác thứ gì rời khỏi máy này.");

            TableLayoutPanel actions = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            actions.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 56f));
            actions.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 44f));
            actions.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            actions.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f));

            Panel config = GroupedPanelUi.Group(
                L("1 · SERVER CONNECTION", "1 · KẾT NỐI SERVER"),
                L("Replace 10.10.10.10 with the real server IP. " +
                  "Token comes from server/.env (INGEST_TOKEN).",
                  "Thay 10.10.10.10 bằng IP server thật. Token lấy " +
                  "trong server/.env (INGEST_TOKEN)."),
                Color.FromArgb(0, 103, 192));
            TableLayoutPanel form = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170f));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            AddRow(form, 0, L("Ingestion API endpoint",
                "Endpoint API nhận dữ liệu"), _endpoint);
            AddRow(form, 1, "Grafana URL", _grafana);
            AddRow(form, 2, L("Device group", "Nhóm máy"), _group);
            AddRow(form, 3, L("API token (blank = keep saved)",
                "API token (trống = giữ cũ)"), _token);
            AddRow(form, 4, L("Interval minutes",
                "Chu kỳ gửi (phút)"), _interval);
            form.Controls.Add(_enabled, 1, 5);
            ((TableLayoutPanel)config.Controls[0]).Controls.Add(form, 0, 2);
            actions.Controls.Add(config, 0, 0);

            actions.Controls.Add(GroupedPanelUi.Group(
                L("2 · SEND & VIEW", "2 · GỬI & XEM"),
                L("Save first, preview the payload, then send. " +
                  "Grafana shows the fleet after the first send.",
                  "Lưu cấu hình trước, xem trước dữ liệu, rồi gửi. " +
                  "Grafana hiển thị máy sau lần gửi đầu tiên."),
                Color.FromArgb(16, 124, 16),
                saveBtn, previewBtn, sendBtn, grafanaBtn), 1, 0);
            root.Controls.Add(actions, 0, 1);

            _output = PanelUi.LogBox(L(
                "Server side: copy the server/ folder to the Ubuntu " +
                "VM, set passwords/token in .env, run docker compose " +
                "up -d, then send from here. Grafana: port 3000, " +
                "ingestion API: port 8088.",
                "Phía server: chép thư mục server/ lên VM Ubuntu, " +
                "đặt mật khẩu/token trong .env, chạy docker compose " +
                "up -d, rồi gửi từ đây. Grafana cổng 3000, API nhận " +
                "dữ liệu cổng 8088."));
            root.Controls.Add(_output, 0, 2);

            _status = PanelUi.Label(
                string.IsNullOrEmpty(settings.LastSentUtc)
                    ? L("Never sent yet.", "Chưa gửi lần nào.")
                    : L("Last sent: ", "Gửi lần cuối: ") +
                      settings.LastSentUtc + " | " +
                      settings.LastResult,
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 3);
            Controls.Add(root);
        }

        static TextBox Input(string value)
        {
            return new TextBox
            {
                Text = value ?? string.Empty,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 3, 0, 3)
            };
        }

        static void AddRow(TableLayoutPanel form, int row,
            string label, Control input)
        {
            form.Controls.Add(new Label
            {
                Text = label,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false
            }, 0, row);
            form.Controls.Add(input, 1, row);
        }


        void Save()
        {
            int interval;
            if (!int.TryParse(_interval.Text, out interval))
                interval = 60;
            ShowResult(MonitoringHelper.Save(_endpoint.Text,
                _grafana.Text, _group.Text, _token.Text,
                _enabled.Checked, interval));
            _token.Text = string.Empty;
        }

        void Preview()
        {
            RunBusy(L("Collecting inventory...",
                    "Đang thu thập thông tin máy..."),
                MonitoringHelper.PreviewPayload,
                json =>
                {
                    _output.Text = json;
                    _status.Text = L(
                        "Payload preview only. Nothing was sent.",
                        "Chỉ xem trước. Chưa gửi gì cả.");
                });
        }

        void Send()
        {
            Save();
            RunBusy(L("Sending inventory to server...",
                    "Đang gửi thông tin lên server..."),
                MonitoringHelper.SendNow, ShowResult);
        }

        void RunBusy<T>(string busyText, Func<T> work, Action<T> done)
        {
            if (_busy) return;
            _busy = true;
            _status.Text = busyText;
            Task.Run(() =>
            {
                T result = work();
                PanelUi.Ui(this, () =>
                {
                    _busy = false;
                    done(result);
                });
            });
        }

        void ShowResult(MonitoringHelper.Result result)
        {
            if (result == null) return;
            _status.Text = result.Ok
                ? L("Done.", "Xong.")
                : L("Not completed. See details below.",
                    "Chưa hoàn thành. Xem chi tiết bên dưới.");
            Log(result.Message);
            if (!result.Ok)
                FluentMessageBox.Show(this, result.Message,
                    L("Central Monitoring", "Giám sát tập trung"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void Log(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (string line in text.Split(
                new[] { "\r\n", "\n" }, StringSplitOptions.None))
                PanelUi.AppendLog(_output, line);
        }

        void Hover(Control control, string english, string vietnamese)
        {
            _toolTip.SetToolTip(control, I18n.Pick(english, vietnamese));
        }

        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
