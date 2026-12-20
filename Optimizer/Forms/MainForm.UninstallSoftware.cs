using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Uninstall Software tab (formerly "UWP Apps"): Windows-style list
    /// of every installed program - desktop programs from the registry
    /// Uninstall keys plus packaged (UWP/AppX) apps - with icon, name,
    /// publisher, installed date, size, version, purpose/type and
    /// source. Layout is a docked TableLayoutPanel with auto-height
    /// toolbar/footer rows so buttons are never clipped or overlapped
    /// at any DPI. The host page keeps its internal name modernAppsTab
    /// (displayed as "Apps & Startup") so navigation order and saved
    /// state do not change; this root panel becomes its "Installed
    /// Apps" subtab (see MainForm.AppsStartup.cs).
    /// </summary>
    public partial class MainForm {
        PanelUi.BufferedListView _softwareList;
        TextBox _softwareSearch;
        Label _softwareSearchLabel;
        Label _softwareFooter;
        List<InstalledSoftware> _installedSoftware = new List<InstalledSoftware>();
        int _softwareSortColumn;
        bool _softwareSortAscending = true;
        bool _uninstallSoftwareUiReady;
        TableLayoutPanel _uninstallSoftwareRoot;

        void InitUninstallSoftwareTab()
        {
            if (_uninstallSoftwareUiReady) return;
            _uninstallSoftwareUiReady = true;

            _softwareSearchLabel = new Label
            {
                Name = "lblSoftwareSearch",
                Text = I18n.T("Search:"),
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Semibold),
                Margin = new Padding(0, Draw.SI(10), Draw.SI(6), Draw.SI(4))
            };
            _softwareSearch = new TextBox
            {
                Name = "txtSoftwareSearch",
                Width = Draw.SI(260),
                Font = Typography.Get(10.5f, Typography.Weight.Regular),
                Margin = new Padding(0, Draw.SI(4), Draw.SI(14), Draw.SI(4))
            };
            _softwareSearch.TextChanged += (s, e) => PopulateSoftwareList();

            _softwareList = new PanelUi.BufferedListView
            {
                Name = "listInstalledSoftware",
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = true,
                HideSelection = false,
                GridLines = false,
                Font = Typography.Get(10f, Typography.Weight.Regular)
            };
            _softwareList.ColumnClick += SoftwareList_ColumnClick;
            _softwareList.SelectedIndexChanged += (s, e) => UpdateSoftwareFooter();
            _softwareList.DoubleClick += (s, e) => UninstallSelectedSoftware();

            _softwareFooter = new Label
            {
                Name = "lblSoftwareFooter",
                AutoSize = true,
                Font = Typography.Get(10f, Typography.Weight.Regular),
                Margin = new Padding(Draw.SI(2), Draw.SI(6), 0, Draw.SI(2))
            };

            // Toolbar: existing designer buttons/checkboxes, reparented
            // into a wrapping flow row with real spacing. AutoSize keeps
            // every label fully visible (EN and VN) at any DPI.
            FlowLayoutPanel toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(0),
                Padding = new Padding(0, Draw.SI(2), 0, Draw.SI(2))
            };
            foreach (FluentButton button in new[]
                     { refreshModernAppsButton, uninstallModernAppsButton, btnRestoreUwp })
            {
                button.AutoSize = true;
                button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                button.MinimumSize = new Size(Draw.SI(120), Draw.SI(38));
                button.Margin = new Padding(0, Draw.SI(4), Draw.SI(10), Draw.SI(4));
                button.Anchor = AnchorStyles.None;
            }
            uninstallModernAppsButton.Kind = ButtonKind.Primary;
            foreach (MoonCheck check in new[] { chkOnlyRemovable, chkSelectAllModernApps })
            {
                check.AutoSize = true;
                check.Margin = new Padding(0, Draw.SI(10), Draw.SI(14), Draw.SI(4));
                check.Anchor = AnchorStyles.None;
            }
            toolbar.Controls.Add(_softwareSearchLabel);
            toolbar.Controls.Add(_softwareSearch);
            toolbar.Controls.Add(refreshModernAppsButton);
            toolbar.Controls.Add(uninstallModernAppsButton);
            toolbar.Controls.Add(btnRestoreUwp);
            toolbar.Controls.Add(chkOnlyRemovable);
            toolbar.Controls.Add(chkSelectAllModernApps);

            txtModernAppsTitle.AutoSize = true;
            txtModernAppsTitle.Margin = new Padding(Draw.SI(2), Draw.SI(4), 0, Draw.SI(2));

            panelUwp.Visible = false;
            cardUwp.Controls.Add(_softwareList);
            cardUwp.Dock = DockStyle.Fill;
            cardUwp.Margin = new Padding(0);

            TableLayoutPanel root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Margin = new Padding(0),
                Padding = new Padding(Draw.SI(10), Draw.SI(6), Draw.SI(10), Draw.SI(6))
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(txtModernAppsTitle, 0, 0);
            root.Controls.Add(toolbar, 0, 1);
            root.Controls.Add(cardUwp, 0, 2);
            root.Controls.Add(_softwareFooter, 0, 3);

            _uninstallSoftwareRoot = root;
            modernAppsTab.Controls.Clear();
            modernAppsTab.AutoScroll = false;
            modernAppsTab.Controls.Add(root);

            RefreshUninstallSoftwareLanguage();
        }

        string SoftwareText(string key, string fallback)
        {
            try
            {
                if (translationList != null && translationList.ContainsKey(key))
                    return translationList[key];
            }
            catch { }
            return fallback;
        }

        void RefreshUninstallSoftwareLanguage()
        {
            if (!_uninstallSoftwareUiReady) return;
            bool vn = IsVietnameseUi();
            _softwareSearchLabel.Text = SoftwareText("lblSoftwareSearch", vn ? "Tìm kiếm:" : "Search:");

            string[] headers =
            {
                SoftwareText("colSoftwareName", vn ? "Tên" : "Name"),
                SoftwareText("colSoftwarePublisher", vn ? "Nhà phát hành" : "Publisher"),
                SoftwareText("colSoftwareInstalledOn", vn ? "Ngày cài đặt" : "Installed On"),
                SoftwareText("colSoftwareSize", vn ? "Dung lượng" : "Size"),
                SoftwareText("colSoftwareVersion", vn ? "Phiên bản" : "Version"),
                SoftwareText("colSoftwarePurpose", vn ? "Mục đích / Loại" : "Purpose / Type"),
                SoftwareText("colSoftwareSource", vn ? "Nguồn" : "Source")
            };
            int[] widths = { 300, 190, 120, 100, 110, 340, 90 };
            _softwareList.BeginUpdate();
            try
            {
                if (_softwareList.Columns.Count == 0)
                {
                    for (int i = 0; i < headers.Length; i++)
                        _softwareList.Columns.Add(headers[i], Draw.SI(widths[i]));
                }
                else
                {
                    for (int i = 0; i < headers.Length && i < _softwareList.Columns.Count; i++)
                        _softwareList.Columns[i].Text = headers[i];
                }
            }
            finally { _softwareList.EndUpdate(); }
            PopulateSoftwareList();
        }

        async void LoadInstalledSoftware()
        {
            InitUninstallSoftwareTab();
            int load = ++_modernAppsLoad;
            bool onlyUninstallable = chkOnlyRemovable.Checked;
            uninstallModernAppsButton.Enabled = false;
            refreshModernAppsButton.Enabled = false;
            _softwareFooter.Text = SoftwareText("softwareLoading",
                IsVietnameseUi() ? "Đang tải danh sách phần mềm đã cài đặt…"
                                 : "Loading installed software…");

            List<InstalledSoftware> entries;
            try
            {
                entries = await Task.Run(() =>
                    SoftwareInventoryHelper.GetInstalledSoftware(onlyUninstallable));
            }
            catch (Exception ex)
            {
                Logger.LogError("MainForm.LoadInstalledSoftware", ex.Message, ex.StackTrace);
                entries = new List<InstalledSoftware>();
            }

            if (load != _modernAppsLoad || IsDisposed)
            {
                DisposeSoftwareIcons(entries);
                return;
            }

            DisposeSoftwareIcons(_installedSoftware);
            _installedSoftware = entries;
            PopulateSoftwareList();
            uninstallModernAppsButton.Enabled = true;
            refreshModernAppsButton.Enabled = true;
        }

        static void DisposeSoftwareIcons(List<InstalledSoftware> entries)
        {
            if (entries == null) return;
            HashSet<Image> disposed = new HashSet<Image>();
            foreach (InstalledSoftware entry in entries)
            {
                // Desktop icons are cached/shared between rows; UWP logos
                // are per-app. Dispose each image once.
                if (entry.Icon != null && disposed.Add(entry.Icon))
                    entry.Icon.Dispose();
                entry.Icon = null;
                if (entry.Uwp != null) entry.Uwp.Logo = null;
            }
        }

        IEnumerable<InstalledSoftware> FilteredSoftware()
        {
            string query = _softwareSearch == null ? string.Empty : _softwareSearch.Text.Trim();
            IEnumerable<InstalledSoftware> rows = _installedSoftware;
            if (query.Length > 0)
            {
                rows = rows.Where(e =>
                    Contains(e.Name, query) || Contains(e.Publisher, query) ||
                    Contains(e.Purpose, query) || Contains(e.Version, query));
            }
            List<InstalledSoftware> sorted = rows.ToList();
            sorted.Sort(CompareSoftware);
            return sorted;
        }

        static bool Contains(string value, string query)
        {
            return value != null &&
                   value.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        int CompareSoftware(InstalledSoftware a, InstalledSoftware b)
        {
            int result;
            switch (_softwareSortColumn)
            {
                case 1: result = CompareText(a.Publisher, b.Publisher); break;
                case 2: result = CompareNullable(a.InstalledOn, b.InstalledOn); break;
                case 3: result = CompareNullable(a.SizeBytes, b.SizeBytes); break;
                case 4: result = CompareText(a.Version, b.Version); break;
                case 5: result = CompareText(a.Purpose, b.Purpose); break;
                case 6: result = a.Source.CompareTo(b.Source); break;
                default: result = CompareText(a.Name, b.Name); break;
            }
            if (result == 0) result = CompareText(a.Name, b.Name);
            return _softwareSortAscending ? result : -result;
        }

        static int CompareText(string a, string b)
        {
            if (string.IsNullOrEmpty(a)) return string.IsNullOrEmpty(b) ? 0 : 1;
            if (string.IsNullOrEmpty(b)) return -1;
            return string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
        }

        static int CompareNullable<T>(T? a, T? b) where T : struct, IComparable<T>
        {
            if (!a.HasValue) return b.HasValue ? 1 : 0;
            if (!b.HasValue) return -1;
            return a.Value.CompareTo(b.Value);
        }

        void SoftwareList_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (_softwareSortColumn == e.Column)
                _softwareSortAscending = !_softwareSortAscending;
            else
            {
                _softwareSortColumn = e.Column;
                _softwareSortAscending = true;
            }
            PopulateSoftwareList();
        }

        void PopulateSoftwareList()
        {
            if (!_uninstallSoftwareUiReady || _softwareList == null) return;
            List<InstalledSoftware> rows = FilteredSoftware().ToList();

            ImageList images = new ImageList
            {
                ImageSize = new Size(Draw.SI(24), Draw.SI(24)),
                ColorDepth = ColorDepth.Depth32Bit
            };
            _softwareList.BeginUpdate();
            try
            {
                _softwareList.Items.Clear();
                foreach (InstalledSoftware entry in rows)
                {
                    int imageIndex = -1;
                    if (entry.Icon != null)
                    {
                        images.Images.Add(entry.Icon);
                        imageIndex = images.Images.Count - 1;
                    }
                    ListViewItem item = new ListViewItem(entry.Name ?? string.Empty, imageIndex)
                    {
                        Tag = entry
                    };
                    item.SubItems.Add(entry.Publisher ?? "N/A");
                    item.SubItems.Add(entry.InstalledOn.HasValue
                        ? entry.InstalledOn.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : "N/A");
                    item.SubItems.Add(entry.SizeBytes.HasValue
                        ? FormatSoftwareSize(entry.SizeBytes.Value) : "N/A");
                    item.SubItems.Add(entry.Version ?? "N/A");
                    item.SubItems.Add(entry.Purpose ?? "N/A");
                    item.SubItems.Add(entry.Source == SoftwareSource.Uwp ? "UWP" : "Desktop");
                    if (!entry.CanUninstall)
                        item.ForeColor = SystemColors.GrayText;
                    _softwareList.Items.Add(item);
                }
                ImageList old = _softwareList.SmallImageList;
                _softwareList.SmallImageList = images;
                if (old != null) old.Dispose();
            }
            finally { _softwareList.EndUpdate(); }
            UpdateSoftwareFooter(rows);
        }

        static string FormatSoftwareSize(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L)
                return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
            if (bytes >= 1024L * 1024L)
                return (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            return Math.Max(1, bytes / 1024L).ToString(CultureInfo.InvariantCulture) + " KB";
        }

        void UpdateSoftwareFooter()
        {
            UpdateSoftwareFooter(null);
        }

        void UpdateSoftwareFooter(List<InstalledSoftware> shownRows)
        {
            if (_softwareFooter == null) return;
            int shown = shownRows != null ? shownRows.Count : _softwareList.Items.Count;
            long knownSize = _installedSoftware
                .Where(e => e.SizeBytes.HasValue).Sum(e => e.SizeBytes.Value);
            int selected = _softwareList.SelectedItems.Count;
            string format = SoftwareText("softwareFooter",
                IsVietnameseUi()
                    ? "Hiển thị {0} / {1} chương trình • Tổng dung lượng đã biết: {2} • Đã chọn: {3}"
                    : "Showing {0} of {1} programs • Total known size: {2} • Selected: {3}");
            try
            {
                _softwareFooter.Text = string.Format(format, shown, _installedSoftware.Count,
                    FormatSoftwareSize(knownSize), selected);
            }
            catch
            {
                _softwareFooter.Text = shown + " / " + _installedSoftware.Count;
            }
        }

        List<InstalledSoftware> SelectedSoftware()
        {
            List<InstalledSoftware> selected = new List<InstalledSoftware>();
            foreach (ListViewItem item in _softwareList.SelectedItems)
            {
                InstalledSoftware entry = item.Tag as InstalledSoftware;
                if (entry != null) selected.Add(entry);
            }
            return selected;
        }

        async void UninstallSelectedSoftware()
        {
            List<InstalledSoftware> selected = SelectedSoftware();
            if (selected.Count == 0) return;

            List<InstalledSoftware> removable = selected.Where(e => e.CanUninstall).ToList();
            bool vn = IsVietnameseUi();
            if (removable.Count == 0)
            {
                FluentMessageBox.Show(
                    SoftwareText("softwareNoRemove",
                        vn ? "Chương trình đã chọn không thể gỡ cài đặt từ đây."
                           : "The selected program(s) cannot be uninstalled from here."),
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string names = string.Join(Environment.NewLine,
                removable.Select(e => "• " + e.Name +
                    (e.Source == SoftwareSource.Uwp ? " (UWP)" : " (Desktop)")).ToArray());
            string confirm = _removeModernAppsMessage + Environment.NewLine +
                             Environment.NewLine + names;
            if (FluentMessageBox.Show(confirm, Constants.APP_NAME,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            uninstallModernAppsButton.Enabled = false;
            refreshModernAppsButton.Enabled = false;
            List<string> failed = new List<string>();
            foreach (InstalledSoftware entry in removable)
            {
                string error;
                if (entry.Source == SoftwareSource.Uwp)
                {
                    bool failedUwp = await Task.Run(() => UWPHelper.UninstallUWPApp(entry.Uwp));
                    error = failedUwp ? "UWP removal failed" : null;
                }
                else
                {
                    error = await Task.Run(() => SoftwareInventoryHelper.UninstallDesktop(entry));
                }
                if (error != null) failed.Add(entry.Name + ": " + error);
            }

            if (failed.Count > 0)
            {
                FluentMessageBox.Show(_errorModernAppsMessage + Environment.NewLine +
                    string.Join(Environment.NewLine, failed.ToArray()),
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            LoadInstalledSoftware();
        }
    }
}
