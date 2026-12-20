using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Security / Browser / Quick Inspection. Lazy: constructed only
    /// when its sub-tab is first opened, collection runs async.
    /// Safety boundary shown to the user and enforced in the helper:
    /// saved passwords are never extracted or restored; cookie values
    /// and session tokens are never read or shown (metadata counts
    /// only). Writes are selective cookie deletion and bookmark
    /// merge, both backup-first, browser-closed, confirmed here.
    /// </summary>
    public sealed class BrowserQuickInspectionPanel : UserControl,
        IThemeable {
        readonly ToolTip _tip = new ToolTip();
        ComboBox _profileCombo;
        List<BrowserProfileRef> _profiles =
            new List<BrowserProfileRef>();
        BrowserInspectionResult _result;
        TextBox _summary;
        PanelUi.BufferedListView _domainList;
        PanelUi.BufferedListView _downloadList;
        PanelUi.BufferedListView _cookieList;
        TextBox _urlBox;
        TextBox _urlResult;
        Label _status;
        bool _busy;
        BookmarkImportPreview _preview;
        string _previewFile = string.Empty;

        static string L(string en, string vi, string zh)
        {
            return AboutContent.Pick(en, vi, zh);
        }

        public BrowserQuickInspectionPanel()
        {
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            _tip.InitialDelay = 450;
            _tip.AutoPopDelay = 12000;
            BuildUi();
            ApplyTheme(ThemeManager.Current);
            HandleCreated += (s, e) => LoadProfiles();
        }

        void BuildUi()
        {
            Padding = new Padding(Draw.SI(10), Draw.SI(8),
                Draw.SI(10), Draw.SI(8));
            TableLayoutPanel root = PanelUi.Rows(58, 42, 120, 0, 42, 86, 30);
            Label explain = new Label {
                Text = L(
                    "History domains, downloads, extensions, startup/search hijack checks and cookie metadata counts. Saved passwords are never extracted or restored; cookie values and session tokens are never read or shown.",
                    "Tên miền lịch sử, tải xuống, extension, kiểm tra chiếm trang khởi động/tìm kiếm và đếm metadata cookie. Không bao giờ trích xuất hay khôi phục mật khẩu đã lưu; không bao giờ đọc hay hiện giá trị cookie và token phiên.",
                    "历史域名、下载、扩展、启动/搜索劫持检查和 cookie 元数据计数。永不提取或恢复已保存密码；永不读取或显示 cookie 值和会话令牌。"),
                Dock = DockStyle.Fill,
                AutoSize = false,
                Font = Typography.Get(9.5f, Typography.Weight.Regular),
                Tag = "secondary",
                ForeColor = ThemeManager.Current.TextSecondary,
                TextAlign = ContentAlignment.TopLeft
            };
            root.Controls.Add(explain, 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Label(L("Profile:", "Profile:",
                "配置文件："), 9.5f, Typography.Weight.Regular, true));
            _profileCombo = PanelUi.Combo(new string[0], -1, 260);
            bar.Controls.Add(_profileCombo);
            FluentButton inspect = PanelUi.Button(
                L("Inspect (read-only)", "Kiểm tra (chỉ đọc)",
                    "检查（只读）"), 190, ButtonKind.Primary, Inspect);
            FluentButton deleteCookies = PanelUi.Button(
                L("Delete selected cookie host…",
                    "Xóa cookie host đã chọn…", "删除所选 cookie 主机…"),
                250, ButtonKind.Standard, DeleteSelectedCookies);
            FluentButton exportBookmarks = PanelUi.Button(
                L("Export bookmarks…", "Xuất bookmark…", "导出书签…"),
                180, ButtonKind.Standard, ExportBookmarks);
            FluentButton importPreview = PanelUi.Button(
                L("Import preview…", "Xem trước nhập…", "导入预览…"),
                180, ButtonKind.Standard, ImportPreview);
            FluentButton merge = PanelUi.Button(
                L("Merge previewed…", "Gộp mục đã xem trước…",
                    "合并已预览项…"), 210, ButtonKind.Standard,
                MergePreviewed);
            _tip.SetToolTip(deleteCookies, L(
                "Deletes cookies for the selected host only. Browser must be closed; the cookie database is backed up first. You will be signed out of that host.",
                "Chỉ xóa cookie của host đã chọn. Phải đóng trình duyệt; cơ sở dữ liệu cookie được sao lưu trước. Bạn sẽ bị đăng xuất khỏi host đó.",
                "仅删除所选主机的 cookie。必须关闭浏览器；先备份 cookie 数据库。你将退出该主机。"));
            bar.Controls.Add(inspect);
            bar.Controls.Add(deleteCookies);
            bar.Controls.Add(exportBookmarks);
            bar.Controls.Add(importPreview);
            bar.Controls.Add(merge);
            root.Controls.Add(bar, 0, 1);

            _summary = PanelUi.LogBox(L(
                "Choose a profile and press Inspect. Collection copies databases to a temp folder and opens the copies read-only; the live profile is not modified.",
                "Chọn profile và bấm Kiểm tra. Thu thập sao chép cơ sở dữ liệu sang thư mục tạm và mở bản sao chỉ đọc; profile thật không bị sửa.",
                "选择配置文件并按检查。收集会将数据库复制到临时文件夹并只读打开副本；真实配置文件不被修改。"));
            root.Controls.Add(_summary, 0, 2);

            MoonTabs tabs = PanelUi.Tabs(
                BuildDomainsTab(), BuildDownloadsTab(),
                BuildCookiesTab());
            root.Controls.Add(tabs, 0, 3);

            FlowLayoutPanel urlBar = PanelUi.Toolbar();
            urlBar.Controls.Add(PanelUi.Label(L("Check URL:",
                "Kiểm tra URL:", "检查 URL："), 9.5f,
                Typography.Weight.Regular, true));
            _urlBox = new TextBox {
                Width = Draw.SI(420),
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(2), Draw.SI(8), Draw.SI(4))
            };
            urlBar.Controls.Add(_urlBox);
            urlBar.Controls.Add(PanelUi.Button(L("Evaluate",
                "Đánh giá", "评估"), 130, ButtonKind.Primary,
                EvaluateUrl));
            urlBar.Controls.Add(PanelUi.Button(L("Allow domain",
                "Cho phép tên miền", "允许域名"), 160,
                ButtonKind.Standard, () => PolicyAdd(true)));
            urlBar.Controls.Add(PanelUi.Button(L("Block domain",
                "Chặn tên miền", "阻止域名"), 160,
                ButtonKind.Standard, () => PolicyAdd(false)));
            root.Controls.Add(urlBar, 0, 4);

            _urlResult = PanelUi.LogBox(L(
                "Heuristics only: HTTPS, shortlinks, IP hosts, punycode, brand look-alikes and your local allow/block policy. Not a reputation service and not a safety guarantee.",
                "Chỉ heuristic: HTTPS, link rút gọn, host IP, punycode, giả mạo thương hiệu và chính sách cho phép/chặn cục bộ. Không phải dịch vụ uy tín và không đảm bảo an toàn.",
                "仅启发式：HTTPS、短链接、IP 主机、punycode、品牌仿冒和你的本地允许/阻止策略。不是信誉服务，也不保证安全。"));
            root.Controls.Add(_urlResult, 0, 5);

            _status = PanelUi.Label(L("Ready.", "Sẵn sàng.", "就绪。"),
                9f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 6);
            Controls.Add(root);
        }

        TabPage BuildDomainsTab()
        {
            TabPage page = new TabPage(L("History domains",
                "Tên miền lịch sử", "历史域名"));
            _domainList = PanelUi.ListView(
                new[] { L("Domain", "Tên miền", "域名"),
                    L("Visits", "Lượt thăm", "访问"),
                    "URL", L("Last visit", "Lần cuối", "最近访问") },
                new[] { 420, 110, 90, 190 });
            page.Controls.Add(_domainList);
            return page;
        }

        TabPage BuildDownloadsTab()
        {
            TabPage page = new TabPage(L("Downloads", "Tải xuống",
                "下载"));
            _downloadList = PanelUi.ListView(
                new[] { L("File", "Tệp", "文件"),
                    L("Source domain", "Tên miền nguồn", "来源域名"),
                    L("Size", "Kích thước", "大小"),
                    L("Started", "Bắt đầu", "开始"),
                    L("State", "Trạng thái", "状态") },
                new[] { 380, 260, 120, 180, 140 });
            page.Controls.Add(_downloadList);
            return page;
        }

        TabPage BuildCookiesTab()
        {
            TabPage page = new TabPage(L("Cookie metadata",
                "Metadata cookie", "Cookie 元数据"));
            _cookieList = PanelUi.ListView(
                new[] { L("Host", "Host", "主机"),
                    L("Count", "Số lượng", "数量"),
                    "Secure", "HttpOnly",
                    L("Persistent", "Bền", "持久"),
                    L("Expired", "Hết hạn", "已过期"),
                    L("Third-party-like", "Giống bên thứ ba",
                        "疑似第三方"),
                    L("Latest expiry", "Hết hạn muộn nhất",
                        "最晚过期") },
                new[] { 360, 90, 90, 90, 110, 90, 170, 190 });
            page.Controls.Add(_cookieList);
            return page;
        }

        void LoadProfiles()
        {
            _profiles = BrowserQuickInspectionHelper.FindProfiles();
            _profileCombo.Items.Clear();
            foreach (BrowserProfileRef profile in _profiles)
                _profileCombo.Items.Add(profile.Display);
            if (_profiles.Count > 0) _profileCombo.SelectedIndex = 0;
            _status.Text = _profiles.Count > 0
                ? L("Profiles found: ", "Đã thấy profile: ",
                    "已找到配置文件：") + _profiles.Count
                : L("No Chrome/Edge/Firefox profile found.",
                    "Không thấy profile Chrome/Edge/Firefox.",
                    "未找到 Chrome/Edge/Firefox 配置文件。");
        }

        BrowserProfileRef SelectedProfile()
        {
            int index = _profileCombo.SelectedIndex;
            return index >= 0 && index < _profiles.Count
                ? _profiles[index] : null;
        }

        void Inspect()
        {
            BrowserProfileRef profile = SelectedProfile();
            if (profile == null || _busy) return;
            _busy = true;
            _status.Text = L("Inspecting (read-only)…",
                "Đang kiểm tra (chỉ đọc)…", "正在检查（只读）…");
            Task.Run(() =>
                BrowserQuickInspectionHelper.Inspect(profile))
                .ContinueWith(task =>
                {
                    _busy = false;
                    if (IsDisposed) return;
                    if (task.IsFaulted)
                    {
                        _status.Text = L("Inspection failed: ",
                            "Kiểm tra thất bại: ", "检查失败：") +
                            task.Exception.GetBaseException().Message;
                        return;
                    }
                    _result = task.Result;
                    Render();
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void Render()
        {
            BrowserInspectionResult r = _result;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(r.Profile.Display);
            sb.AppendLine(L("History: ", "Lịch sử: ", "历史：") +
                r.HistoryUrls + " URL, " + r.HistoryVisits +
                L(" visits, ", " lượt thăm, ", " 次访问，") +
                r.TopDomains.Count + L(" domains", " tên miền", " 个域名"));
            sb.AppendLine(L("Downloads listed: ", "Tải xuống liệt kê: ",
                "列出的下载：") + r.Downloads.Count);
            sb.AppendLine(L("Extensions: ", "Extension: ", "扩展：") +
                (r.ExtensionCount < 0 ? "N/A"
                    : r.ExtensionCount.ToString()));
            sb.AppendLine(L("Startup: ", "Khởi động: ", "启动：") +
                r.StartupSummary);
            sb.AppendLine(L("Search: ", "Tìm kiếm: ", "搜索：") +
                r.SearchSummary);
            sb.AppendLine(L("Cookies (metadata only): ",
                "Cookie (chỉ metadata): ", "Cookie（仅元数据）：") +
                r.CookieTotal + L(" total, ", " tổng, ", " 总计，") +
                r.CookieThirdPartyLike +
                L(" third-party-like, ", " giống bên thứ ba, ",
                    " 疑似第三方，") + r.CookieExpired +
                L(" expired, ", " hết hạn, ", " 已过期，") +
                r.CookieHosts.Count + " host");
            if (r.HijackFindings.Count == 0)
                sb.AppendLine(L(
                    "Startup/search hijack check: nothing unusual observed.",
                    "Kiểm tra chiếm khởi động/tìm kiếm: không thấy điều lạ.",
                    "启动/搜索劫持检查：未观察到异常。"));
            else
                foreach (string finding in r.HijackFindings)
                    sb.AppendLine("! " + finding);
            foreach (string note in r.Notes)
                sb.AppendLine("- " + note);
            _summary.Text = sb.ToString();

            _domainList.BeginUpdate();
            _domainList.Items.Clear();
            List<BrowserDomainStat> domains =
                new List<BrowserDomainStat>(r.TopDomains);
            domains.Sort((a, b) => b.Visits.CompareTo(a.Visits));
            foreach (BrowserDomainStat d in domains)
            {
                if (_domainList.Items.Count >= 300) break;
                _domainList.Items.Add(new ListViewItem(new[] {
                    d.Domain, d.Visits.ToString(), d.Urls.ToString(),
                    d.HasLastVisit ? d.LastVisitLocal.ToString(
                        "yyyy-MM-dd HH:mm") : "—" }));
            }
            _domainList.EndUpdate();

            _downloadList.BeginUpdate();
            _downloadList.Items.Clear();
            foreach (BrowserDownloadStat d in r.Downloads)
                _downloadList.Items.Add(new ListViewItem(new[] {
                    d.FileName, d.SourceDomain,
                    d.Bytes >= 0 ? (d.Bytes / 1048576.0).ToString("0.0") +
                        " MB" : "—",
                    d.HasStarted ? d.StartedLocal.ToString(
                        "yyyy-MM-dd HH:mm") : "—",
                    d.State }));
            _downloadList.EndUpdate();

            _cookieList.BeginUpdate();
            _cookieList.Items.Clear();
            foreach (CookieHostStat c in r.CookieHosts)
            {
                ListViewItem item = new ListViewItem(new[] {
                    c.Host, c.Count.ToString(),
                    c.SecureCount.ToString(),
                    c.HttpOnlyCount.ToString(),
                    c.PersistentCount.ToString(),
                    c.ExpiredCount.ToString(),
                    c.ThirdPartyLike ? L("yes", "có", "是")
                        : L("no", "không", "否"),
                    c.HasExpiry ? c.LatestExpiryLocal.ToString(
                        "yyyy-MM-dd") : "—" });
                item.Tag = c.Host;
                _cookieList.Items.Add(item);
            }
            _cookieList.EndUpdate();
            _status.Text = L("Inspection complete (read-only).",
                "Kiểm tra xong (chỉ đọc).", "检查完成（只读）。");
        }

        void DeleteSelectedCookies()
        {
            BrowserProfileRef profile = SelectedProfile();
            if (profile == null || _cookieList.SelectedItems.Count == 0)
            {
                _status.Text = L("Select a cookie host first.",
                    "Hãy chọn một cookie host trước.",
                    "先选择一个 cookie 主机。");
                return;
            }
            string host = (string)_cookieList.SelectedItems[0].Tag;
            if (BrowserQuickInspectionHelper.IsBrowserRunning(profile))
            {
                MessageBox.Show(L(
                    "Close " + profile.Browser + " first, then retry. Deleting while it runs can be undone by the browser or corrupt the database.",
                    "Đóng " + profile.Browser + " trước rồi thử lại. Xóa khi đang chạy có thể bị trình duyệt hoàn lại hoặc hỏng cơ sở dữ liệu.",
                    "先关闭 " + profile.Browser + " 再重试。运行中删除可能被浏览器撤销或损坏数据库。"),
                    L("Browser is running", "Trình duyệt đang chạy",
                        "浏览器正在运行"), MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }
            DialogResult answer = MessageBox.Show(L(
                "Delete all cookies for host '" + host + "' in " +
                profile.Display + "?\n\nThe cookie database is backed up first. You will be signed out of that host. Cookie values are never read.",
                "Xóa mọi cookie của host '" + host + "' trong " +
                profile.Display + "?\n\nCơ sở dữ liệu cookie được sao lưu trước. Bạn sẽ bị đăng xuất khỏi host đó. Giá trị cookie không bao giờ bị đọc.",
                "删除 " + profile.Display + " 中主机“" + host +
                "”的全部 cookie？\n\n先备份 cookie 数据库。你将退出该主机。永不读取 cookie 值。"),
                L("Confirm cookie deletion", "Xác nhận xóa cookie",
                    "确认删除 cookie"), MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            try
            {
                string backup;
                int deleted = BrowserQuickInspectionHelper
                    .DeleteCookiesForHost(profile, host, out backup);
                _status.Text = L("Deleted ", "Đã xóa ", "已删除 ") +
                    deleted + L(" cookie(s). Backup: ",
                        " cookie. Sao lưu: ", " 个 cookie。备份：") +
                    backup;
                Inspect();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message,
                    L("Cookie deletion failed", "Xóa cookie thất bại",
                        "删除 cookie 失败"), MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        void EvaluateUrl()
        {
            UrlVerdict verdict = BrowserQuickInspectionHelper
                .EvaluateUrl(_urlBox.Text.Trim(),
                    BrowserQuickInspectionHelper.LoadPolicy());
            _urlResult.Text = verdict.Level + " · " + verdict.Score +
                "/100 · " + verdict.Domain + "\r\n" +
                string.Join("\r\n", verdict.Reasons.ToArray()) +
                "\r\n" + L(
                    "Heuristic only, not a reputation verdict.",
                    "Chỉ heuristic, không phải phán quyết uy tín.",
                    "仅启发式，不是信誉判定。");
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
            List<string> target = allow ? policy.Allow : policy.Block;
            List<string> other = allow ? policy.Block : policy.Allow;
            if (!target.Contains(domain)) target.Add(domain);
            other.Remove(domain);
            BrowserQuickInspectionHelper.SavePolicy(policy);
            _status.Text = (allow
                ? L("Allowed: ", "Đã cho phép: ", "已允许：")
                : L("Blocked: ", "Đã chặn: ", "已阻止：")) + domain;
            EvaluateUrl();
        }

        void ExportBookmarks()
        {
            BrowserProfileRef profile = SelectedProfile();
            if (profile == null) return;
            List<BookmarkItem> items =
                BrowserQuickInspectionHelper.ReadBookmarks(profile);
            using (SaveFileDialog dialog = new SaveFileDialog {
                Filter = "HTML bookmarks (*.html)|*.html",
                FileName = "bookmarks-" + profile.Browser + ".html" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(dialog.FileName,
                    BrowserQuickInspectionHelper
                        .ExportBookmarksHtml(items),
                    new UTF8Encoding(false));
                _status.Text = L("Exported ", "Đã xuất ", "已导出 ") +
                    items.Count + L(" bookmark(s) to ",
                        " bookmark tới ", " 个书签到 ") +
                    dialog.FileName;
            }
        }

        void ImportPreview()
        {
            BrowserProfileRef profile = SelectedProfile();
            if (profile == null) return;
            using (OpenFileDialog dialog = new OpenFileDialog {
                Filter = "Bookmark files (*.html;*.json)|*.html;*.json" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    List<BookmarkItem> incoming =
                        BrowserQuickInspectionHelper
                            .ParseBookmarkFile(dialog.FileName);
                    _preview = BrowserQuickInspectionHelper
                        .PreviewBookmarkImport(profile, incoming);
                    _previewFile = dialog.FileName;
                    _summary.Text = L("Import preview: ",
                        "Xem trước nhập: ", "导入预览：") +
                        _previewFile + "\r\n" +
                        L("Total ", "Tổng ", "总计 ") + _preview.Total +
                        L(", new ", ", mới ", "，新增 ") +
                        _preview.NewCount + L(", duplicates ",
                            ", trùng ", "，重复 ") +
                        _preview.DuplicateCount + L(", unsafe skipped ",
                            ", không an toàn đã bỏ ", "，不安全已跳过 ") +
                        _preview.UnsafeCount + "\r\n" + L(
                            "Nothing has been changed yet. Use Merge previewed to add the new bookmarks (Chrome/Edge, browser closed, backup first).",
                            "Chưa thay đổi gì. Dùng Gộp mục đã xem trước để thêm bookmark mới (Chrome/Edge, đóng trình duyệt, sao lưu trước).",
                            "尚未更改。使用合并已预览项添加新书签（Chrome/Edge，关闭浏览器，先备份）。");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message,
                        L("Import preview failed",
                            "Xem trước nhập thất bại", "导入预览失败"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void MergePreviewed()
        {
            BrowserProfileRef profile = SelectedProfile();
            if (profile == null || _preview == null ||
                _preview.NewCount == 0)
            {
                _status.Text = L("Run Import preview first.",
                    "Chạy Xem trước nhập trước.", "先运行导入预览。");
                return;
            }
            DialogResult answer = MessageBox.Show(L(
                "Merge " + _preview.NewCount + " new bookmark(s) into " +
                profile.Display + "?\n\nClose the browser first. The Bookmarks file is backed up before merging.",
                "Gộp " + _preview.NewCount + " bookmark mới vào " +
                profile.Display + "?\n\nĐóng trình duyệt trước. Tệp Bookmarks được sao lưu trước khi gộp.",
                "将 " + _preview.NewCount + " 个新书签合并到 " +
                profile.Display + "？\n\n先关闭浏览器。合并前备份 Bookmarks 文件。"),
                L("Confirm bookmark merge", "Xác nhận gộp bookmark",
                    "确认合并书签"), MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            try
            {
                int added;
                string backup = BrowserQuickInspectionHelper
                    .MergeBookmarks(profile, _preview.NewItems,
                        out added);
                _status.Text = L("Merged ", "Đã gộp ", "已合并 ") +
                    added + L(" bookmark(s). Backup: ",
                        " bookmark. Sao lưu: ", " 个书签。备份：") +
                    backup;
                _preview = null;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message,
                    L("Bookmark merge failed", "Gộp bookmark thất bại",
                        "合并书签失败"), MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        public void ApplyTheme(Palette palette)
        {
            PanelUi.ApplyTheme(this, palette);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tip.Dispose();
            base.Dispose(disposing);
        }
    }
}
