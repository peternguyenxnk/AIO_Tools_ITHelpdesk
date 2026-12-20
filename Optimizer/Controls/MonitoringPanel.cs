using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Central Monitoring panel (1.1, Phase C): configure an HTTPS
    /// ingestion endpoint/token, preview the exact JSON payload,
    /// confirm, then send manually and open Grafana. No server
    /// address is built in, plain HTTP is rejected, nothing is
    /// sent automatically, serial numbers and IP addresses are
    /// masked in the payload, and the token is DPAPI-encrypted,
    /// never shown. Lazy sub-tab of Reports, Alerts &amp; Audit.
    /// </summary>
    public sealed class MonitoringPanel : UserControl, IThemeable {
        readonly ToolTip _toolTip = new ToolTip();
        TextBox _endpoint;
        TextBox _grafana;
        TextBox _group;
        TextBox _token;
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
                L("Manually send this machine's hardware, installed " +
                  "software and Windows/Office license status to " +
                  "your HTTPS monitoring server for Grafana. Off " +
                  "by default, nothing is sent automatically, " +
                  "serial numbers and IP addresses are masked, " +
                  "and only the last 5 characters of product " +
                  "keys are sent.",
                  "Gửi thủ công phần cứng, phần mềm đã cài và " +
                  "trạng thái license Windows/Office của máy này " +
                  "lên server giám sát HTTPS của bạn cho Grafana. " +
                  "Mặc định tắt, không tự gửi, số serial và địa " +
                  "chỉ IP được che, chỉ gửi 5 ký tự cuối của " +
                  "product key."),
                ModuleKind.Monitoring),
                0, 0);

            MonitoringHelper.Settings settings = MonitoringHelper.Load();
            _endpoint = Input(settings.Endpoint);
            _grafana = Input(settings.GrafanaUrl);
            _group = Input(settings.Group);
            _token = Input(string.Empty);
            _token.UseSystemPasswordChar = true;

            FluentButton saveBtn = PanelUi.Button(
                L("Save Settings", "Lưu cài đặt"), 180,
                ButtonKind.Primary, () => Save());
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
            FluentButton deleteBtn = PanelUi.Button(
                L("Delete Configuration", "Xóa cấu hình"), 230,
                ButtonKind.Standard, DeleteConfig);
            Hover(sendBtn,
                "What it does: after you confirm, collects hardware, installed software and license status and POSTs JSON to the saved HTTPS endpoint with the saved token.\nCaution: preview the payload first; it shows exactly what leaves this PC, with serial numbers and IP addresses masked.",
                "Sau khi bạn xác nhận, thu thập phần cứng, phần mềm đã cài, trạng thái license và gửi JSON tới endpoint HTTPS đã lưu bằng token đã lưu. Hãy xem trước dữ liệu: đó chính xác là thứ rời khỏi máy này, với số serial và IP đã che.");
            Hover(deleteBtn,
                "What it does: deletes the saved monitoring configuration, including the encrypted token.\nCaution: you will need the endpoint and token again to send later.",
                "Xóa cấu hình giám sát đã lưu, gồm cả token đã mã hóa. Sau này muốn gửi lại bạn cần nhập lại endpoint và token.");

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
                L("No server address is built in. Enter the HTTPS " +
                  "endpoint and token from your IT/monitoring " +
                  "server. Plain HTTP is rejected.",
                  "Không có địa chỉ server dựng sẵn. Nhập endpoint " +
                  "HTTPS và token từ IT/server giám sát của bạn. " +
                  "HTTP thường bị từ chối."),
                Color.FromArgb(0, 103, 192));
            TableLayoutPanel form = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 4,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170f));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            AddRow(form, 0, L("Ingestion API endpoint (HTTPS)",
                "Endpoint API nhận dữ liệu (HTTPS)"), _endpoint);
            AddRow(form, 1, L("Grafana URL (HTTPS)",
                "URL Grafana (HTTPS)"), _grafana);
            AddRow(form, 2, L("Device group", "Nhóm máy"), _group);
            AddRow(form, 3, L("API token (blank = keep saved)",
                "API token (trống = giữ cũ)"), _token);
            ((TableLayoutPanel)config.Controls[0]).Controls.Add(form, 0, 2);
            actions.Controls.Add(config, 0, 0);

            actions.Controls.Add(GroupedPanelUi.Group(
                L("2 · PREVIEW, SEND & VIEW",
                  "2 · XEM TRƯỚC, GỬI & XEM"),
                L("Save first, preview the exact payload, then " +
                  "send and confirm. Sending is manual only; " +
                  "there is no automatic or scheduled sending.",
                  "Lưu cấu hình trước, xem trước chính xác dữ " +
                  "liệu sẽ gửi, rồi gửi và xác nhận. Chỉ gửi thủ " +
                  "công; không tự gửi hay gửi định kỳ."),
                Color.FromArgb(16, 124, 16),
                saveBtn, previewBtn, sendBtn, grafanaBtn,
                deleteBtn), 1, 0);
            root.Controls.Add(actions, 0, 1);

            _output = PanelUi.LogBox(L(
                "Nothing is configured or sent until you enter an " +
                "HTTPS endpoint and token, save, preview the " +
                "payload and confirm a manual send. The token is " +
                "stored encrypted with DPAPI for this Windows " +
                "user, is never shown, and is not part of the " +
                "payload preview.",
                "Chưa cấu hình hay gửi gì cho tới khi bạn nhập " +
                "endpoint HTTPS và token, lưu, xem trước dữ liệu " +
                "và xác nhận gửi thủ công. Token được lưu mã hóa " +
                "DPAPI cho user Windows này, không bao giờ hiển " +
                "thị và không nằm trong dữ liệu xem trước."));
            root.Controls.Add(_output, 0, 2);

            string tokenState = MonitoringHelper.HasSavedToken()
                ? L("Token: saved (hidden).",
                    "Token: đã lưu (đã ẩn).")
                : L("Token: not saved yet.",
                    "Token: chưa lưu.");
            _status = PanelUi.Label(
                (string.IsNullOrEmpty(settings.LastSentUtc)
                    ? L("Never sent yet.", "Chưa gửi lần nào.")
                    : L("Last sent: ", "Gửi lần cuối: ") +
                      settings.LastSentUtc + " | " +
                      settings.LastResult) + " " + tokenState,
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

        bool Save()
        {
            MonitoringHelper.Result result = MonitoringHelper.Save(
                _endpoint.Text, _grafana.Text, _group.Text,
                _token.Text);
            _token.Text = string.Empty;
            ShowResult(result);
            return result.Ok;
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
            // Save (and validate HTTPS) first; a failed save must
            // never fall through to sending with old settings.
            if (!Save()) return;
            string endpoint = _endpoint.Text.Trim();
            if (!Confirm(string.Format(
                    L("Send this machine's inventory to {0} now?\n\n" +
                      "Hardware, installed software and license " +
                      "status will be sent over HTTPS. Serial " +
                      "numbers and IP addresses are masked. Use " +
                      "Preview Payload first if you want to see " +
                      "exactly what will be sent.",
                      "Gửi thông tin máy này tới {0} ngay?\n\n" +
                      "Phần cứng, phần mềm đã cài và trạng thái " +
                      "license sẽ được gửi qua HTTPS. Số serial " +
                      "và địa chỉ IP được che. Dùng Xem dữ liệu " +
                      "sẽ gửi trước nếu bạn muốn thấy chính xác " +
                      "thứ sẽ gửi."),
                    endpoint)))
            {
                _status.Text = L("Send cancelled. Nothing was sent.",
                    "Đã hủy gửi. Chưa gửi gì cả.");
                return;
            }
            RunBusy(L("Sending inventory to server...",
                    "Đang gửi thông tin lên server..."),
                MonitoringHelper.SendNow, ShowResult);
        }

        void DeleteConfig()
        {
            if (!Confirm(L(
                    "Delete the saved monitoring configuration?\n\n" +
                    "This removes the saved endpoint, Grafana URL " +
                    "and the encrypted API token from this PC. " +
                    "Nothing will be sent afterwards.",
                    "Xóa cấu hình giám sát đã lưu?\n\nViệc này gỡ " +
                    "endpoint, URL Grafana và token API đã mã hóa " +
                    "khỏi máy này. Sau đó sẽ không gửi gì nữa.")))
                return;
            MonitoringHelper.Result result =
                MonitoringHelper.DeleteConfig();
            if (result.Ok)
            {
                _endpoint.Text = string.Empty;
                _grafana.Text = string.Empty;
                _group.Text = "default";
                _token.Text = string.Empty;
            }
            ShowResult(result);
        }

        bool Confirm(string text)
        {
            return FluentMessageBox.Show(this, text,
                L("Central Monitoring", "Giám sát tập trung"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
                == DialogResult.Yes;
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
