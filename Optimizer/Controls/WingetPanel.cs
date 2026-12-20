using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Winget (Windows Package Manager) tools inside the Apps workspace:
    /// availability check, package search, available upgrades, confirmed
    /// install/upgrade of ticked packages, and a company standard list
    /// (JSON import/export + install-all). Nothing is ever installed
    /// without a confirmation dialog listing the exact package ids, and
    /// every command/result is logged (panel log + AppLog, no secrets:
    /// winget arguments here never contain credentials).
    /// Layout uses PanelUi rows/toolbars (wrapping flow, measured buttons,
    /// ellipsized status with tooltip) so text cannot overlap or clip at
    /// 100/125/150% DPI or in a narrow window. There is deliberately no
    /// PanelUi.Header banner: the Apps workspace already titles this view
    /// (mode buttons), so the status line below is the single
    /// title/status banner. The host places this panel with explicit
    /// bounds below its mode row, so Dock stays None - Dock=Fill here
    /// fought the host's manual Place() and the panel covered the
    /// workspace title/mode buttons on every layout pass.
    /// </summary>
    internal sealed class WingetPanel : UserControl {
        static string L(string en, string vn) { return I18n.Pick(en, vn); }

        const int VersionTimeoutMs = 15000;
        const int SearchTimeoutMs = 60000;
        const int UpgradeListTimeoutMs = 120000;
        const int InstallTimeoutMs = 600000;

        readonly Label _status;
        readonly ToolTip _tips = new ToolTip { InitialDelay = 400, ReshowDelay = 100, AutoPopDelay = 10000 };
        readonly MoonProgress _progress;
        readonly TextBox _searchBox;
        readonly Label _searchCaption;
        readonly PanelUi.BufferedListView _list;
        readonly TextBox _log;
        readonly FluentButton _checkBtn, _upgradesBtn, _installBtn, _upgradeBtn, _cancelBtn;
        readonly FluentButton _searchBtn, _selectAllBtn, _clearBtn;
        readonly FluentButton _importBtn, _exportBtn, _installStandardBtn;

        string _exe;
        string _version;
        bool _checkedAvailability;
        bool _busy;
        bool _lastListWasUpgrades;
        CancellationTokenSource _cts;
        readonly HashSet<string> _ticked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<WingetPackage> _standard;

        internal WingetPanel()
        {
            // Host-owned bounds (see class summary): never Dock=Fill.
            Dock = DockStyle.None;
            Anchor = AnchorStyles.Top | AnchorStyles.Left;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            // Height floor the host honours (scrolling the workspace
            // instead) so the fixed log row + wrapping toolbars can
            // never squeeze the list/status out of the panel. Width
            // floor stays 0: a narrow window must shrink, not clip.
            MinimumSize = new Size(0, Draw.SI(520));

            // Rows: 0 status banner, 1 progress, 2 main toolbar,
            // 3 search toolbar, 4 list (percent), 5 list toolbar,
            // 6 log. (The old row 0 was the redundant PanelUi.Header;
            // every row below it shifted up one.)
            TableLayoutPanel root = PanelUi.Rows(30, 12, 42, 42, 0, 42, 150);
            root.Padding = new Padding(Draw.SI(4), 0, Draw.SI(4), 0);
            // Toolbar rows grow when their wrapping flow wraps in a
            // narrow window (fixed 42px rows clipped/overlapped the
            // list); the list row absorbs the difference.
            foreach (int row in new[] { 2, 3, 5 })
                if (row < root.RowStyles.Count)
                    root.RowStyles[row].SizeType = SizeType.AutoSize;
            Controls.Add(root);

            // Single title/status banner. AutoSize lets the AutoSize
            // row measure the real font height (a fixed 30px row
            // clipped the text at high DPI); Dock=Fill still bounds
            // it to the column and AutoEllipsis + tooltip carry the
            // full text when the window is narrow.
            _status = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Typography.Get(11f, Typography.Weight.Semibold),
                Margin = new Padding(Draw.SI(2), Draw.SI(4), 0, Draw.SI(4))
            };
            _status.MinimumSize = new Size(0, _status.Font.Height + Draw.SI(8));
            root.Controls.Add(_status, 0, 0);

            _progress = new MoonProgress
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Margin = new Padding(0, Draw.SI(2), 0, Draw.SI(2))
            };
            root.Controls.Add(_progress, 0, 1);

            FlowLayoutPanel mainBar = PanelUi.Toolbar();
            _checkBtn = PanelUi.Button(string.Empty, 130, ButtonKind.Standard,
                () => { var t = CheckAvailabilityAsync(true); });
            _upgradesBtn = PanelUi.Button(string.Empty, 150, ButtonKind.Standard,
                () => { var t = ListUpgradesAsync(); });
            _installBtn = PanelUi.Button(string.Empty, 150, ButtonKind.Primary,
                () => { var t = InstallTickedAsync(false); });
            _upgradeBtn = PanelUi.Button(string.Empty, 160, ButtonKind.Primary,
                () => { var t = InstallTickedAsync(true); });
            _cancelBtn = PanelUi.Button(string.Empty, 90, ButtonKind.Standard, CancelCurrent);
            _cancelBtn.Enabled = false;
            mainBar.Controls.AddRange(new Control[]
                { _checkBtn, _upgradesBtn, _installBtn, _upgradeBtn, _cancelBtn });
            root.Controls.Add(mainBar, 0, 2);

            FlowLayoutPanel searchBar = PanelUi.Toolbar();
            _searchCaption = PanelUi.Label(string.Empty, 10f, Typography.Weight.Semibold, false);
            _searchBox = new TextBox
            {
                Font = Typography.Get(11f, Typography.Weight.Regular),
                Width = Draw.SI(320),
                Margin = new Padding(0, Draw.SI(4), Draw.SI(8), Draw.SI(4))
            };
            _searchBox.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    var t = SearchAsync();
                }
            };
            _searchBtn = PanelUi.Button(string.Empty, 100, ButtonKind.Standard,
                () => { var t = SearchAsync(); });
            searchBar.Controls.AddRange(new Control[] { _searchCaption, _searchBox, _searchBtn });
            root.Controls.Add(searchBar, 0, 3);

            _list = PanelUi.ListView(
                new[] { "Package", "Id", "Version", "Available", "Source", "Result" },
                new[] { 230, 210, 100, 100, 100, 160 });
            _list.ShowItemToolTips = true;
            _list.MultiSelect = false;
            _list.MouseClick += ListMouseClick;
            _list.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Space && _list.SelectedItems.Count > 0)
                {
                    ToggleItem(_list.SelectedItems[0]);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };
            root.Controls.Add(_list, 0, 4);

            FlowLayoutPanel listBar = PanelUi.Toolbar();
            _selectAllBtn = PanelUi.Button(string.Empty, 100, ButtonKind.Standard,
                () => SetAllTicked(true));
            _clearBtn = PanelUi.Button(string.Empty, 90, ButtonKind.Standard,
                () => SetAllTicked(false));
            _importBtn = PanelUi.Button(string.Empty, 190, ButtonKind.Standard, ImportStandard);
            _exportBtn = PanelUi.Button(string.Empty, 170, ButtonKind.Standard, ExportStandard);
            _installStandardBtn = PanelUi.Button(string.Empty, 190, ButtonKind.Primary,
                () => { var t = InstallStandardAsync(); });
            _installStandardBtn.Enabled = false;
            listBar.Controls.AddRange(new Control[]
                { _selectAllBtn, _clearBtn, _importBtn, _exportBtn, _installStandardBtn });
            root.Controls.Add(listBar, 0, 5);

            _log = PanelUi.LogBox(string.Empty);
            _log.Margin = new Padding(0, Draw.SI(4), 0, 0);
            root.Controls.Add(_log, 0, 6);

            Resize += (s, e) =>
            {
                // Keep the search box inside a narrow window; the wrapping
                // toolbar moves the Search button to the next row instead
                // of letting controls overlap.
                int reserve = _searchCaption.Width + _searchBtn.Width + Draw.SI(40);
                int w = Math.Max(Draw.SI(110),
                    Math.Min(Draw.SI(320), ClientSize.Width - reserve));
                if (_searchBox.Width != w) _searchBox.Width = w;
                FitColumns();
                PanelUi.AuditGeometry(this, "WingetPanel");
            };
            ThemeManager.ThemeChanged += (s, e) =>
            {
                if (!IsDisposed) PanelUi.ApplyTheme(this, ThemeManager.Current);
            };

            RefreshLanguage();
            // Carries the dropped header subtitle's one safety fact
            // until the first availability check replaces it.
            SetStatus(L("Winget has not been checked yet. Press \"Check winget\". Nothing installs without your confirmation.",
                        "Chưa kiểm tra winget. Hãy bấm \"Kiểm tra winget\". Không có gì được cài khi chưa có xác nhận của bạn."));
            PanelUi.ApplyTheme(this, ThemeManager.Current);
        }

        internal void RefreshLanguage()
        {
            SetButton(_checkBtn, L("Check winget", "Kiểm tra winget"), 130);
            SetButton(_upgradesBtn, L("List upgrades", "Liệt kê bản nâng cấp"), 150);
            SetButton(_installBtn, L("Install ticked", "Cài mục đã chọn"), 150);
            SetButton(_upgradeBtn, L("Upgrade ticked", "Nâng cấp mục đã chọn"), 160);
            SetButton(_cancelBtn, L("Cancel", "Hủy"), 90);
            SetButton(_searchBtn, L("Search", "Tìm kiếm"), 100);
            SetButton(_selectAllBtn, L("Select all", "Chọn tất cả"), 100);
            SetButton(_clearBtn, L("Clear", "Bỏ chọn"), 90);
            SetButton(_importBtn, L("Import standard list...", "Nhập danh sách chuẩn..."), 190);
            SetButton(_exportBtn, L("Export list...", "Xuất danh sách..."), 170);
            SetButton(_installStandardBtn, L("Install standard list", "Cài danh sách chuẩn"), 190);
            _searchCaption.Text = L("Search:", "Tìm:");
            string[] headers =
            {
                L("Package", "Gói"), "Id",
                L("Version", "Phiên bản"), L("Available", "Bản mới"),
                L("Source", "Nguồn"), L("Result", "Kết quả")
            };
            for (int i = 0; i < headers.Length && i < _list.Columns.Count; i++)
                _list.Columns[i].Text = headers[i];
            _tips.SetToolTip(_searchBox,
                L("Type a name or id, then press Search or Enter.",
                  "Nhập tên hoặc id, rồi bấm Tìm kiếm hoặc Enter."));
            _tips.SetToolTip(_exportBtn,
                L("Exports ticked packages, or all listed packages when none are ticked.",
                  "Xuất các gói đã chọn, hoặc mọi gói trong danh sách nếu chưa chọn gói nào."));
            _tips.SetToolTip(_list,
                L("Click the box at the start of a row (or press Space) to tick a package.",
                  "Bấm ô ở đầu hàng (hoặc nhấn Space) để chọn gói."));
        }

        static void SetButton(FluentButton btn, string text, int minWidth)
        {
            btn.Text = text;
            Size size = PanelUi.MeasuredButtonSize(text, btn.Font, minWidth, 34);
            btn.Width = size.Width;
            btn.Height = size.Height;
        }

        // Keep every column inside the list at narrow widths/DPI:
        // Package/Id/Result shrink proportionally (with minimums),
        // the short Version/Available/Source columns stay readable.
        void FitColumns()
        {
            if (_list.Columns.Count < 6 || _list.ClientSize.Width <= 0) return;
            int avail = _list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Draw.SI(4);
            if (avail <= 0) return;
            int fixedW = Draw.SI(100 + 100 + 100);
            int flex = Math.Max(Draw.SI(240), avail - fixedW);
            int[] widths =
            {
                Math.Max(Draw.SI(120), flex * 38 / 100),
                Math.Max(Draw.SI(100), flex * 34 / 100),
                Draw.SI(100), Draw.SI(100), Draw.SI(100), 0
            };
            widths[5] = Math.Max(Draw.SI(80),
                avail - widths[0] - widths[1] - fixedW);
            for (int i = 0; i < widths.Length; i++)
                if (_list.Columns[i].Width != widths[i])
                    _list.Columns[i].Width = widths[i];
        }

        // ---------- status / log / busy ----------

        void SetStatus(string text)
        {
            PanelUi.Ui(this, () =>
            {
                _status.Text = text;
                _tips.SetToolTip(_status, text);
            });
        }

        void Log(string line)
        {
            PanelUi.AppendLog(_log, line);
        }

        void SetBusy(bool busy)
        {
            _busy = busy;
            PanelUi.Ui(this, () =>
            {
                foreach (FluentButton b in new[]
                    { _checkBtn, _upgradesBtn, _installBtn, _upgradeBtn, _searchBtn,
                      _selectAllBtn, _clearBtn, _importBtn, _exportBtn })
                    b.Enabled = !busy;
                _installStandardBtn.Enabled = !busy && _standard != null && _standard.Count > 0;
                _searchBox.Enabled = !busy;
                _cancelBtn.Enabled = busy;
                if (!busy) _progress.Value = 0;
            });
        }

        void CancelCurrent()
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
                SetStatus(L("Cancelling...", "Đang hủy..."));
                Log(L("Cancel requested. A child installer already started by winget may keep running.",
                      "Đã yêu cầu hủy. Trình cài đặt con mà winget đã khởi chạy có thể vẫn tiếp tục."));
            }
        }

        CancellationToken BeginOperation()
        {
            _cts = new CancellationTokenSource();
            SetBusy(true);
            return _cts.Token;
        }

        void EndOperation()
        {
            SetBusy(false);
            if (_cts != null) { _cts.Dispose(); _cts = null; }
        }

        /// <summary>First time the winget view is shown, check availability
        /// once (read-only) so the status line is honest immediately.</summary>
        internal void EnsureChecked()
        {
            if (!_checkedAvailability && !_busy)
            {
                var t = CheckAvailabilityAsync(false);
            }
        }

        // ---------- availability ----------

        async Task<bool> EnsureWingetAsync()
        {
            if (_exe != null && _checkedAvailability) return true;
            return await CheckAvailabilityAsync(false);
        }

        async Task<bool> CheckAvailabilityAsync(bool userInitiated)
        {
            if (_busy) return _exe != null;
            CancellationToken token = BeginOperation();
            try
            {
                _exe = WingetHelper.FindWinget();
                if (_exe == null)
                {
                    _checkedAvailability = true;
                    _version = null;
                    string msg = L(
                        "Winget: N/A - not found on this PC. Install or update \"App Installer\" from the Microsoft Store (or update Windows), then press \"Check winget\" again. This app does not install winget for you.",
                        "Winget: N/A - không tìm thấy trên máy này. Hãy cài hoặc cập nhật \"App Installer\" từ Microsoft Store (hoặc cập nhật Windows), rồi bấm \"Kiểm tra winget\" lại. Ứng dụng này không tự cài winget cho bạn.");
                    SetStatus(msg);
                    Log(msg);
                    AppLog.Warn("winget", "winget not found");
                    return false;
                }

                Log("winget " + WingetHelper.VersionArgs + "  (" + _exe + ")");
                WingetRunResult r = await WingetHelper.RunAsync(
                    _exe, WingetHelper.VersionArgs, VersionTimeoutMs, token, null);
                _checkedAvailability = true;
                string version = FirstLine(r.Output);
                if (r.Success && version.Length > 0)
                {
                    _version = version;
                    SetStatus(string.Format(
                        L("Winget {0} is available.", "Winget {0} sẵn sàng."), version));
                    Log("winget version: " + version);
                    AppLog.Info("winget", "available version=" + version);
                    return true;
                }

                _version = null;
                string fail = string.Format(
                    L("Winget was found but did not answer ({0}). Try updating \"App Installer\" from the Microsoft Store.",
                      "Tìm thấy winget nhưng không phản hồi ({0}). Hãy thử cập nhật \"App Installer\" từ Microsoft Store."),
                    DescribeFailure(r));
                SetStatus(fail);
                Log(fail);
                AppLog.Warn("winget", "version check failed: " + DescribeFailure(r));
                _exe = null;
                return false;
            }
            finally
            {
                EndOperation();
            }
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            foreach (string line in text.Replace("\r\n", "\n").Split('\n'))
                if (line.Trim().Length > 0) return line.Trim();
            return string.Empty;
        }

        string DescribeFailure(WingetRunResult r)
        {
            if (r.Cancelled) return L("cancelled", "đã hủy");
            if (r.TimedOut) return L("timed out", "hết thời gian chờ");
            if (!r.Started)
                return L("could not start: ", "không khởi chạy được: ") + r.Error;
            if (r.ExitCode.HasValue)
                return string.Format(L("exit code {0}", "mã thoát {0}"), r.ExitCode.Value);
            return L("unknown error", "lỗi không rõ");
        }

        // ---------- search / upgrades ----------

        async Task SearchAsync()
        {
            if (_busy) return;
            string query = _searchBox.Text.Trim();
            if (query.Length == 0)
            {
                SetStatus(L("Type a package name or id to search for.",
                            "Nhập tên gói hoặc id để tìm."));
                _searchBox.Focus();
                return;
            }
            if (!await EnsureWingetAsync()) return;

            CancellationToken token = BeginOperation();
            try
            {
                SetStatus(string.Format(
                    L("Searching for \"{0}\"...", "Đang tìm \"{0}\"..."), query));
                string args = WingetHelper.SearchArgs(query);
                Log("winget " + args);
                WingetRunResult r = await WingetHelper.RunAsync(
                    _exe, args, SearchTimeoutMs, token, null);
                List<WingetPackage> found = WingetHelper.ParseTable(r.Output);
                _lastListWasUpgrades = false;
                ShowPackages(found, string.Empty);
                if (found.Count > 0)
                {
                    SetStatus(string.Format(
                        L("Found {0} package(s). Tick packages, then press \"Install ticked\".",
                          "Tìm thấy {0} gói. Chọn gói rồi bấm \"Cài mục đã chọn\"."),
                        found.Count));
                }
                else if (r.Cancelled)
                {
                    SetStatus(L("Search cancelled.", "Đã hủy tìm kiếm."));
                }
                else if (!r.Success)
                {
                    SetStatus(string.Format(
                        L("Search did not complete ({0}). See the log below.",
                          "Tìm kiếm chưa hoàn tất ({0}). Xem log bên dưới."),
                        DescribeFailure(r)));
                    LogTail(r.Output);
                }
                else
                {
                    SetStatus(string.Format(
                        L("No packages matched \"{0}\".", "Không có gói nào khớp \"{0}\"."),
                        query));
                }
                AppLog.Info("winget", "search q=" + query + " results=" + found.Count +
                            " exit=" + (r.ExitCode.HasValue ? r.ExitCode.Value.ToString() : "n/a"));
            }
            finally
            {
                EndOperation();
            }
        }

        async Task ListUpgradesAsync()
        {
            if (_busy) return;
            if (!await EnsureWingetAsync()) return;

            CancellationToken token = BeginOperation();
            try
            {
                SetStatus(L("Listing available upgrades...", "Đang liệt kê bản nâng cấp..."));
                string args = WingetHelper.UpgradeListArgs;
                Log("winget " + args);
                WingetRunResult r = await WingetHelper.RunAsync(
                    _exe, args, UpgradeListTimeoutMs, token, null);
                List<WingetPackage> found = WingetHelper.ParseTable(r.Output);
                _lastListWasUpgrades = true;
                ShowPackages(found, string.Empty);
                if (found.Count > 0)
                {
                    SetStatus(string.Format(
                        L("{0} upgrade(s) available. Tick packages, then press \"Upgrade ticked\".",
                          "Có {0} bản nâng cấp. Chọn gói rồi bấm \"Nâng cấp mục đã chọn\"."),
                        found.Count));
                }
                else if (r.Cancelled)
                {
                    SetStatus(L("Upgrade listing cancelled.", "Đã hủy liệt kê nâng cấp."));
                }
                else if (r.Output.IndexOf("No available upgrade", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         r.Output.IndexOf("No installed package", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    SetStatus(L("No available upgrades found.", "Không có bản nâng cấp nào."));
                }
                else if (!r.Success)
                {
                    SetStatus(string.Format(
                        L("Upgrade listing did not complete ({0}). See the log below.",
                          "Liệt kê nâng cấp chưa hoàn tất ({0}). Xem log bên dưới."),
                        DescribeFailure(r)));
                    LogTail(r.Output);
                }
                else
                {
                    // Exit 0 but nothing parseable: say so instead of
                    // claiming the PC is up to date.
                    SetStatus(L("Winget returned no readable upgrade rows. See the log below; the PC may still have upgrades.",
                                "Winget không trả về hàng nâng cấp đọc được. Xem log bên dưới; máy vẫn có thể có bản nâng cấp."));
                    LogTail(r.Output);
                }
                AppLog.Info("winget", "upgrade list results=" + found.Count +
                            " exit=" + (r.ExitCode.HasValue ? r.ExitCode.Value.ToString() : "n/a"));
            }
            finally
            {
                EndOperation();
            }
        }

        void LogTail(string output)
        {
            if (string.IsNullOrWhiteSpace(output)) return;
            string[] lines = output.Replace("\r\n", "\n").Split('\n')
                .Where(s => s.Trim().Length > 0).ToArray();
            foreach (string line in lines.Skip(Math.Max(0, lines.Length - 8)))
                Log("  " + line.Trim());
        }

        // ---------- list handling ----------

        void ShowPackages(List<WingetPackage> packages, string resultText)
        {
            PanelUi.Ui(this, () =>
            {
                _list.BeginUpdate();
                try
                {
                    _list.Items.Clear();
                    _ticked.Clear();
                    foreach (WingetPackage p in packages)
                    {
                        var item = new ListViewItem(new[]
                        {
                            "☐ " + p.Name, p.Id, p.Version, p.Available, p.Source, resultText
                        })
                        {
                            Tag = p,
                            // Only fields winget actually returned:
                            // no invented description for search rows.
                            ToolTipText = p.Name + "\n" + p.Id
                                + (string.IsNullOrEmpty(p.Version) ? string.Empty
                                    : "\n" + L("Version: ", "Phiên bản: ") + p.Version)
                                + (string.IsNullOrEmpty(p.Available) ? string.Empty
                                    : "\n" + L("Available: ", "Bản mới: ") + p.Available)
                                + (string.IsNullOrEmpty(p.Source) ? string.Empty
                                    : "\n" + L("Source: ", "Nguồn: ") + p.Source)
                        };
                        _list.Items.Add(item);
                    }
                }
                finally
                {
                    _list.EndUpdate();
                }
            });
        }

        void ListMouseClick(object sender, MouseEventArgs e)
        {
            if (_busy) return;
            ListViewItem item = _list.GetItemAt(e.X, e.Y);
            if (item == null) return;
            // Only the tick box zone toggles; clicking the rest of the
            // row just selects it (for reading / Space toggling).
            if (e.X <= Draw.SI(30)) ToggleItem(item);
        }

        void ToggleItem(ListViewItem item)
        {
            WingetPackage p = item.Tag as WingetPackage;
            if (p == null) return;
            if (_ticked.Contains(p.Id)) _ticked.Remove(p.Id);
            else _ticked.Add(p.Id);
            RefreshTick(item);
        }

        void RefreshTick(ListViewItem item)
        {
            WingetPackage p = item.Tag as WingetPackage;
            if (p == null) return;
            item.SubItems[0].Text = (_ticked.Contains(p.Id) ? "☑ " : "☐ ") + p.Name;
        }

        void SetAllTicked(bool ticked)
        {
            if (_busy) return;
            _ticked.Clear();
            foreach (ListViewItem item in _list.Items)
            {
                WingetPackage p = item.Tag as WingetPackage;
                if (p != null && ticked) _ticked.Add(p.Id);
                RefreshTick(item);
            }
            SetStatus(string.Format(
                L("{0} package(s) ticked.", "Đã chọn {0} gói."), _ticked.Count));
        }

        List<WingetPackage> TickedPackages()
        {
            var result = new List<WingetPackage>();
            foreach (ListViewItem item in _list.Items)
            {
                WingetPackage p = item.Tag as WingetPackage;
                if (p != null && _ticked.Contains(p.Id)) result.Add(p);
            }
            return result;
        }

        ListViewItem ItemFor(string id)
        {
            foreach (ListViewItem item in _list.Items)
            {
                WingetPackage p = item.Tag as WingetPackage;
                if (p != null && string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                    return item;
            }
            return null;
        }

        void SetRowResult(string id, string text)
        {
            PanelUi.Ui(this, () =>
            {
                ListViewItem item = ItemFor(id);
                if (item != null) item.SubItems[5].Text = text;
            });
        }

        // ---------- install / upgrade ----------

        bool ConfirmBatch(List<WingetPackage> packages, bool upgrade)
        {
            string ids = string.Join("\n", packages.Take(30).Select(p => "- " + p.Id).ToArray());
            if (packages.Count > 30)
                ids += "\n" + string.Format(
                    L("...and {0} more", "...và {0} gói nữa"), packages.Count - 30);
            string text = string.Format(
                upgrade
                    ? L("Upgrade {0} package(s) with winget?\n\n{1}\n\nInstallers run silently where supported and may ask for administrator approval or a restart. Nothing else will be installed.",
                        "Nâng cấp {0} gói bằng winget?\n\n{1}\n\nTrình cài đặt chạy ẩn nếu hỗ trợ và có thể yêu cầu quyền quản trị hoặc khởi động lại. Không cài thêm gì khác.")
                    : L("Install {0} package(s) with winget?\n\n{1}\n\nInstallers run silently where supported and may ask for administrator approval or a restart. Nothing else will be installed.",
                        "Cài {0} gói bằng winget?\n\n{1}\n\nTrình cài đặt chạy ẩn nếu hỗ trợ và có thể yêu cầu quyền quản trị hoặc khởi động lại. Không cài thêm gì khác."),
                packages.Count, ids);
            return FluentMessageBox.Show(this, text, "Winget",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        async Task InstallTickedAsync(bool upgrade)
        {
            if (_busy) return;
            List<WingetPackage> packages = TickedPackages();
            if (packages.Count == 0)
            {
                SetStatus(L("Tick at least one package first.",
                            "Hãy chọn ít nhất một gói trước."));
                return;
            }
            if (!await EnsureWingetAsync()) return;
            if (!ConfirmBatch(packages, upgrade))
            {
                SetStatus(L("Cancelled. Nothing was installed.",
                            "Đã hủy. Không cài gì cả."));
                return;
            }
            await RunBatchAsync(packages, upgrade);
        }

        async Task InstallStandardAsync()
        {
            if (_busy) return;
            if (_standard == null || _standard.Count == 0)
            {
                SetStatus(L("Import a standard list first.",
                            "Hãy nhập danh sách chuẩn trước."));
                return;
            }
            if (!await EnsureWingetAsync()) return;
            if (!ConfirmBatch(_standard, false))
            {
                SetStatus(L("Cancelled. Nothing was installed.",
                            "Đã hủy. Không cài gì cả."));
                return;
            }
            await RunBatchAsync(_standard, false);
        }

        async Task RunBatchAsync(List<WingetPackage> packages, bool upgrade)
        {
            CancellationToken token = BeginOperation();
            int ok = 0, failed = 0, skipped = 0;
            try
            {
                for (int i = 0; i < packages.Count; i++)
                {
                    WingetPackage p = packages[i];
                    if (token.IsCancellationRequested)
                    {
                        skipped = packages.Count - i;
                        for (int j = i; j < packages.Count; j++)
                            SetRowResult(packages[j].Id, L("Skipped", "Đã bỏ qua"));
                        break;
                    }

                    int index = i;
                    PanelUi.Ui(this, () =>
                    {
                        _progress.Value = (int)(100.0 * index / packages.Count);
                    });
                    SetStatus(string.Format(
                        upgrade
                            ? L("Upgrading {0}/{1}: {2}", "Đang nâng cấp {0}/{1}: {2}")
                            : L("Installing {0}/{1}: {2}", "Đang cài {0}/{1}: {2}"),
                        i + 1, packages.Count, p.Id));
                    SetRowResult(p.Id, L("Running...", "Đang chạy..."));

                    string args = upgrade
                        ? WingetHelper.UpgradeArgs(p.Id)
                        : WingetHelper.InstallArgs(p.Id);
                    Log("winget " + args);
                    AppLog.Info("winget", (upgrade ? "upgrade " : "install ") + p.Id + " start");
                    WingetRunResult r = await WingetHelper.RunAsync(
                        _exe, args, InstallTimeoutMs, token, null);

                    if (r.Success)
                    {
                        ok++;
                        SetRowResult(p.Id, "OK");
                        Log(p.Id + ": OK");
                        AppLog.Info("winget", p.Id + " OK");
                    }
                    else
                    {
                        failed++;
                        string why = DescribeFailure(r);
                        SetRowResult(p.Id, string.Format(
                            L("Failed ({0})", "Thất bại ({0})"), why));
                        Log(p.Id + ": " + why);
                        LogTail(r.Output);
                        AppLog.Warn("winget", p.Id + " failed: " + why);
                    }
                }

                PanelUi.Ui(this, () => { _progress.Value = 100; });
                string summary;
                if (failed == 0 && skipped == 0)
                    summary = string.Format(
                        L("Done: {0}/{1} succeeded.", "Xong: {0}/{1} thành công."),
                        ok, packages.Count);
                else if (ok > 0)
                    summary = string.Format(
                        L("Partially done: {0} succeeded, {1} failed, {2} skipped. See Result column and log.",
                          "Hoàn tất một phần: {0} thành công, {1} thất bại, {2} bỏ qua. Xem cột Kết quả và log."),
                        ok, failed, skipped);
                else
                    summary = string.Format(
                        L("Nothing succeeded: {0} failed, {1} skipped. See Result column and log.",
                          "Không có gói nào thành công: {0} thất bại, {1} bỏ qua. Xem cột Kết quả và log."),
                        failed, skipped);
                SetStatus(summary);
                Log(summary);
                AppLog.Info("winget", "batch done ok=" + ok + " failed=" + failed +
                            " skipped=" + skipped);
            }
            finally
            {
                EndOperation();
            }

            // After a clean upgrade run, refresh the upgrade list so the
            // rows reflect reality (read-only; never installs anything).
            if (upgrade && _lastListWasUpgrades && failed == 0 && skipped == 0 && ok > 0)
                await ListUpgradesAsync();
        }

        // ---------- standard list import / export ----------

        void ImportStandard()
        {
            if (_busy) return;
            using (var dlg = new OpenFileDialog
            {
                Title = L("Import standard list", "Nhập danh sách chuẩn"),
                Filter = "JSON (*.json)|*.json|All files (*.*)|*.*",
                CheckFileExists = true
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string json = File.ReadAllText(dlg.FileName);
                    List<string> skipped;
                    List<WingetPackage> packages =
                        WingetHelper.ImportStandardList(json, out skipped);
                    if (packages.Count == 0)
                    {
                        SetStatus(L("No valid package ids found in that file. Nothing was imported.",
                                    "Không tìm thấy id gói hợp lệ trong file. Không nhập gì cả."));
                        Log("Import: no valid ids in " + Path.GetFileName(dlg.FileName));
                        return;
                    }
                    _standard = packages;
                    _lastListWasUpgrades = false;
                    ShowPackages(packages, L("Standard list", "Danh sách chuẩn"));
                    // Import only lists the packages; tick them all so the
                    // user sees exactly what "Install standard list" /
                    // "Install ticked" would act on. Still needs confirm.
                    PanelUi.Ui(this, () => SetAllTicked(true));
                    _installStandardBtn.Enabled = true;
                    string msg = string.Format(
                        L("Imported {0} package(s) from the standard list. Nothing installed yet - press \"Install standard list\" and confirm.",
                          "Đã nhập {0} gói từ danh sách chuẩn. Chưa cài gì - bấm \"Cài danh sách chuẩn\" và xác nhận."),
                        packages.Count);
                    if (skipped.Count > 0)
                        msg += " " + string.Format(
                            L("{0} invalid id(s) skipped.", "Đã bỏ qua {0} id không hợp lệ."),
                            skipped.Count);
                    SetStatus(msg);
                    Log(msg);
                    foreach (string bad in skipped) Log("  skipped invalid id: " + bad);
                    AppLog.Info("winget", "standard list imported count=" + packages.Count +
                                " skipped=" + skipped.Count);
                }
                catch (Exception ex)
                {
                    string msg = L("Could not import that file: ", "Không nhập được file đó: ") + ex.Message;
                    SetStatus(msg);
                    Log(msg);
                    AppLog.Warn("winget", "standard list import failed: " + ex.Message);
                }
            }
        }

        void ExportStandard()
        {
            if (_busy) return;
            List<WingetPackage> packages = TickedPackages();
            if (packages.Count == 0)
            {
                foreach (ListViewItem item in _list.Items)
                {
                    WingetPackage p = item.Tag as WingetPackage;
                    if (p != null) packages.Add(p);
                }
            }
            if (packages.Count == 0)
            {
                SetStatus(L("Nothing to export yet. Search, list upgrades, or import a list first.",
                            "Chưa có gì để xuất. Hãy tìm kiếm, liệt kê nâng cấp hoặc nhập danh sách trước."));
                return;
            }
            using (var dlg = new SaveFileDialog
            {
                Title = L("Export standard list", "Xuất danh sách chuẩn"),
                Filter = "JSON (*.json)|*.json|All files (*.*)|*.*",
                FileName = "standard-apps.json",
                DefaultExt = "json",
                AddExtension = true
            })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dlg.FileName, WingetHelper.ExportStandardList(packages));
                    string msg = string.Format(
                        L("Exported {0} package(s) to {1}.",
                          "Đã xuất {0} gói tới {1}."),
                        packages.Count, Path.GetFileName(dlg.FileName));
                    SetStatus(msg);
                    Log(msg);
                    AppLog.Info("winget", "standard list exported count=" + packages.Count);
                }
                catch (Exception ex)
                {
                    string msg = L("Could not export: ", "Không xuất được: ") + ex.Message;
                    SetStatus(msg);
                    Log(msg);
                    AppLog.Warn("winget", "standard list export failed: " + ex.Message);
                }
            }
        }
    }
}
