using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Security / YARA / URL &amp; File Check (offline). Lazy panel:
    /// built only when its sub-tab is first opened. URL heuristics,
    /// local allow/block policy and cached public blocklist; file
    /// hash/signature/disguise checks, bundled YARA and targeted
    /// Defender scan. VirusTotal is a manual web search link only:
    /// no API, no upload by this app. Clean means no signal found,
    /// never a guarantee of safety.
    /// </summary>
    public sealed class UrlFileCheckPanel : UserControl, IThemeable {
        TextBox _urlBox;
        TextBox _fileBox;
        TextBox _result;
        Label _status;
        CheckBox _yaraChk;
        CheckBox _defenderChk;
        bool _busy;
        string _lastHash = string.Empty;
        string _lastUrl = string.Empty;

        static string L(string en, string vi, string zh)
        {
            return AboutContent.Pick(en, vi, zh);
        }

        public UrlFileCheckPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            RefreshBlocklistStatus();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8),
                Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(58, 42, 42, 0, 30);
            Label explain = new Label {
                Text = L(
                    "Offline check: URL heuristics (brand spoof, punycode, shortlink, IP host, HTTPS) plus local policy and cached public blocklist; file hash, signature, disguise, bundled YARA and targeted Defender scan. No signal found is not a guarantee of safety.",
                    "Kiểm tra offline: heuristic URL (giả mạo thương hiệu, punycode, link rút gọn, host IP, HTTPS) cộng chính sách cục bộ và blocklist công khai đã lưu; hash file, chữ ký, ngụy trang, YARA đi kèm và quét Defender có mục tiêu. Không thấy tín hiệu không đảm bảo an toàn.",
                    "离线检查：URL 启发式（品牌仿冒、punycode、短链接、IP 主机、HTTPS）加本地策略和缓存的公共阻止列表；文件哈希、签名、伪装、捆绑 YARA 和 Defender 定向扫描。未发现信号不保证安全。"),
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Tag = "secondary",
                ForeColor = ThemeManager.Current.TextSecondary,
                TextAlign = ContentAlignment.TopLeft
            };
            root.Controls.Add(explain, 0, 0);

            FlowLayoutPanel urlBar = PanelUi.Toolbar();
            urlBar.Controls.Add(PanelUi.Label("URL:", 9.5f,
                Typography.Weight.Regular, true));
            _urlBox = MakeTextBox(460);
            urlBar.Controls.Add(_urlBox);
            urlBar.Controls.Add(PanelUi.Button(L("Check URL",
                "Kiểm tra URL", "检查 URL"), 150,
                ButtonKind.Primary, CheckUrl));
            urlBar.Controls.Add(PanelUi.Button(L("Allow domain",
                "Cho phép tên miền", "允许域名"), 160,
                ButtonKind.Standard, () => PolicyAdd(true)));
            urlBar.Controls.Add(PanelUi.Button(L("Block domain",
                "Chặn tên miền", "阻止域名"), 160,
                ButtonKind.Standard, () => PolicyAdd(false)));
            urlBar.Controls.Add(PanelUi.Button(L(
                "Update public blocklist", "Cập nhật blocklist công khai",
                "更新公共阻止列表"), 240, ButtonKind.Standard,
                UpdateBlocklist));
            root.Controls.Add(urlBar, 0, 1);

            FlowLayoutPanel fileBar = PanelUi.Toolbar();
            fileBar.Controls.Add(PanelUi.Label(L("File:", "Tệp:",
                "文件："), 9.5f, Typography.Weight.Regular, true));
            _fileBox = MakeTextBox(460);
            _fileBox.AllowDrop = true;
            _fileBox.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            _fileBox.DragDrop += (s, e) =>
            {
                string[] files = (string[])e.Data.GetData(
                    DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                    _fileBox.Text = files[0];
            };
            fileBar.Controls.Add(_fileBox);
            fileBar.Controls.Add(PanelUi.Button(L("Browse…",
                "Chọn tệp…", "浏览…"), 130, ButtonKind.Standard,
                BrowseFile));
            _yaraChk = new CheckBox {
                Text = "YARA", Checked = true,
                AutoSize = true,
                Margin = new Padding(Draw.SI(6), Draw.SI(6),
                    Draw.SI(6), Draw.SI(4))
            };
            _defenderChk = new CheckBox {
                Text = "Defender", Checked = true,
                AutoSize = true,
                Margin = new Padding(Draw.SI(6), Draw.SI(6),
                    Draw.SI(6), Draw.SI(4))
            };
            fileBar.Controls.Add(_yaraChk);
            fileBar.Controls.Add(_defenderChk);
            fileBar.Controls.Add(PanelUi.Button(L("Check file",
                "Kiểm tra tệp", "检查文件"), 150,
                ButtonKind.Primary, CheckFile));
            fileBar.Controls.Add(PanelUi.Button(L(
                "VirusTotal web search…", "Tìm trên web VirusTotal…",
                "VirusTotal 网页搜索…"), 240, ButtonKind.Standard,
                OpenVirusTotal));
            root.Controls.Add(fileBar, 0, 2);

            _result = PanelUi.LogBox(L(
                "Paste a URL or drop a file, then check. Nothing is uploaded. VirusTotal opens a manual web search in your browser only when you click it; you decide there whether to search or upload.",
                "Dán URL hoặc thả tệp rồi kiểm tra. Không tải lên gì. VirusTotal chỉ mở tìm kiếm web thủ công trong trình duyệt khi bạn bấm; bạn quyết định tại đó tìm hay tải lên.",
                "粘贴 URL 或拖放文件，然后检查。不上传任何内容。VirusTotal 仅在你点击时在浏览器打开手动网页搜索；由你在那里决定搜索或上传。"));
            root.Controls.Add(_result, 0, 3);

            _status = PanelUi.Label(L("Ready.", "Sẵn sàng.", "就绪。"),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 4);
            Controls.Add(root);
        }

        TextBox MakeTextBox(int width)
        {
            return new TextBox {
                Width = Draw.SI(width),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8),
                    Draw.SI(4))
            };
        }

        void RefreshBlocklistStatus()
        {
            BlocklistInfo info = UrlFileCheckHelper.GetBlocklistInfo();
            _status.Text = info.HasCache
                ? L("Public blocklist cache: ", "Blocklist công khai đã lưu: ",
                    "公共阻止列表缓存：") + info.DomainCount +
                  L(" domains, updated ", " tên miền, cập nhật ",
                    " 个域名，更新于 ") +
                  info.UpdatedLocal.ToString("yyyy-MM-dd HH:mm") +
                  " (" + info.Source + ")"
                : L("Public blocklist cache is empty. Update it manually when online; checks stay offline.",
                    "Blocklist công khai chưa có. Cập nhật thủ công khi có mạng; kiểm tra vẫn offline.",
                    "公共阻止列表缓存为空。有网时手动更新；检查保持离线。");
        }

        void CheckUrl()
        {
            string url = _urlBox.Text.Trim();
            if (url.Length == 0) return;
            _lastUrl = url;
            UrlVerdict verdict = UrlFileCheckHelper.CheckUrl(url);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(verdict.Level + " · " + verdict.Score +
                "/100 · " + verdict.Domain);
            foreach (string reason in verdict.Reasons)
                sb.AppendLine("- " + reason);
            sb.AppendLine(L(
                "Heuristic + local policy/blocklist only. LOW is not a guarantee the site is safe; verify the real domain before signing in or paying.",
                "Chỉ heuristic + chính sách/blocklist cục bộ. LOW không đảm bảo trang an toàn; xác minh tên miền thật trước khi đăng nhập hay thanh toán.",
                "仅启发式 + 本地策略/阻止列表。LOW 不保证站点安全；登录或付款前核实真实域名。"));
            _result.Text = sb.ToString();
        }

        void PolicyAdd(bool allow)
        {
            string domain = BrowserQuickInspectionHelper
                .NormalizeDomain(_urlBox.Text.Trim());
            if (domain.Length == 0)
            {
                _status.Text = L("Enter a URL or domain first.",
                    "Nhập URL hoặc tên miền trước.",
                    "先输入 URL 或域名。");
                return;
            }
            UrlPolicy policy = BrowserQuickInspectionHelper.LoadPolicy();
            System.Collections.Generic.List<string> target =
                allow ? policy.Allow : policy.Block;
            System.Collections.Generic.List<string> other =
                allow ? policy.Block : policy.Allow;
            if (!target.Contains(domain)) target.Add(domain);
            other.Remove(domain);
            BrowserQuickInspectionHelper.SavePolicy(policy);
            _status.Text = (allow
                ? L("Allowed: ", "Đã cho phép: ", "已允许：")
                : L("Blocked: ", "Đã chặn: ", "已阻止：")) + domain;
            CheckUrl();
        }

        void UpdateBlocklist()
        {
            if (_busy) return;
            DialogResult answer = MessageBox.Show(L(
                "Download the public URLhaus hostfile blocklist from abuse.ch over HTTPS and cache it locally for offline checks?\n\nThis is the only network action in this tab besides the manual VirusTotal web link.",
                "Tải blocklist hostfile URLhaus công khai từ abuse.ch qua HTTPS và lưu cục bộ để kiểm tra offline?\n\nĐây là hành động mạng duy nhất trong tab này ngoài link web VirusTotal thủ công.",
                "通过 HTTPS 从 abuse.ch 下载公共 URLhaus hostfile 阻止列表并缓存到本地以便离线检查？\n\n这是此选项卡中除手动 VirusTotal 网页链接外唯一的网络动作。"),
                L("Update public blocklist",
                    "Cập nhật blocklist công khai", "更新公共阻止列表"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            _busy = true;
            _status.Text = L("Downloading blocklist…",
                "Đang tải blocklist…", "正在下载阻止列表…");
            Task.Run(() => UrlFileCheckHelper.UpdateBlocklist())
                .ContinueWith(task =>
                {
                    _busy = false;
                    if (IsDisposed) return;
                    if (task.IsFaulted)
                    {
                        _status.Text = L("Blocklist update failed: ",
                            "Cập nhật blocklist thất bại: ",
                            "阻止列表更新失败：") +
                            task.Exception.GetBaseException().Message;
                        return;
                    }
                    RefreshBlocklistStatus();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void BrowseFile()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    _fileBox.Text = dialog.FileName;
            }
        }

        void CheckFile()
        {
            string path = _fileBox.Text.Trim().Trim('"');
            if (path.Length == 0 || _busy) return;
            _busy = true;
            _status.Text = L("Checking file offline…",
                "Đang kiểm tra tệp offline…", "正在离线检查文件…");
            bool yara = _yaraChk.Checked;
            bool defender = _defenderChk.Checked;
            Task.Run(() => UrlFileCheckHelper.CheckFile(path, yara,
                defender, CancellationToken.None))
                .ContinueWith(task =>
                {
                    _busy = false;
                    if (IsDisposed) return;
                    if (task.IsFaulted)
                    {
                        _status.Text = L("File check failed: ",
                            "Kiểm tra tệp thất bại: ",
                            "文件检查失败：") +
                            task.Exception.GetBaseException().Message;
                        return;
                    }
                    RenderFile(task.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void RenderFile(FileCheckResult r)
        {
            _lastHash = r.Sha256;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(r.Level + " · " + r.Score + "/100 · " +
                Path.GetFileName(r.Path));
            sb.AppendLine(L("Size: ", "Kích thước: ", "大小：") +
                (r.SizeBytes >= 0
                    ? (r.SizeBytes / 1048576.0).ToString("0.00") + " MB"
                    : "N/A") + " · " + L("Detected: ", "Nhận diện: ",
                    "检测：") + r.DetectedType);
            sb.AppendLine("SHA-256: " + r.Sha256);
            sb.AppendLine("SHA-1: " + r.Sha1);
            sb.AppendLine("MD5: " + r.Md5);
            foreach (string finding in r.Findings)
                sb.AppendLine("- " + finding);
            if (r.YaraSummary.Length > 0)
                sb.AppendLine(r.YaraSummary);
            if (r.DefenderSummary.Length > 0)
                sb.AppendLine(r.DefenderSummary);
            sb.AppendLine();
            sb.AppendLine(r.SignatureSummary);
            sb.AppendLine();
            sb.AppendLine(L(
                "No signal found is not a guarantee of safety. Do not open suspicious files to test them; escalate with the hash and this result.",
                "Không thấy tín hiệu không đảm bảo an toàn. Đừng mở tệp đáng ngờ để thử; chuyển cấp kèm hash và kết quả này.",
                "未发现信号不保证安全。不要打开可疑文件测试；带哈希和此结果上报。"));
            _result.Text = sb.ToString();
            _status.Text = L("File check complete (offline).",
                "Kiểm tra tệp xong (offline).", "文件检查完成（离线）。");
        }

        void OpenVirusTotal()
        {
            string query = _lastHash.Length > 0 ? _lastHash
                : _urlBox.Text.Trim();
            if (query.Length == 0)
            {
                _status.Text = L(
                    "Check a file or enter a URL first.",
                    "Kiểm tra tệp hoặc nhập URL trước.",
                    "先检查文件或输入 URL。");
                return;
            }
            DialogResult answer = MessageBox.Show(L(
                "Open a VirusTotal web search in your browser?\n\nThis app sends nothing and uploads nothing. The search term (hash or URL) will be visible in the browser address. On the site, you decide whether to search or upload.",
                "Mở tìm kiếm web VirusTotal trong trình duyệt?\n\nỨng dụng này không gửi và không tải lên gì. Từ khóa tìm (hash hoặc URL) sẽ hiện trong địa chỉ trình duyệt. Trên trang, bạn quyết định tìm hay tải lên.",
                "在浏览器打开 VirusTotal 网页搜索？\n\n此应用不发送、不上传任何内容。搜索词（哈希或 URL）将显示在浏览器地址中。在站点上，由你决定搜索还是上传。"),
                "VirusTotal", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            Process.Start(new ProcessStartInfo {
                FileName = UrlFileCheckHelper.VirusTotalSearchUrl(query),
                UseShellExecute = true
            });
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }
    }
}
