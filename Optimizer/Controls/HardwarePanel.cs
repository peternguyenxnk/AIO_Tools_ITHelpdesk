using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Hardware inventory grouped into classified tabs (Overview / CPU / RAM / Storage /
    /// Graphics &amp; Board / Network &amp; Devices / Battery &amp; Power).
    /// Data layer rules (owner review 2026-12-18): every list is deduplicated by identity
    /// (volume DeviceID, CPU name, NIC MAC) so refreshes never repeat rows; sizes are
    /// always binary GiB/MiB; status is a colored PASS/INFO/WARN/FAIL badge; values the
    /// firmware/bus does not expose are shown as "Not exposed" with a plain reason,
    /// never invented. Storage partitions render as cards with Used/Free bars.
    /// </summary>
    internal sealed class HardwarePanel : UserControl, IThemeable {
        internal event Action<string> NavigateRequested;

        sealed class Row {
            public string Status = string.Empty;
            public string Property = string.Empty;
            public string Value = string.Empty;
        }

        sealed class PartitionInfo {
            public string Title;
            public string Detail;
            public double UsedPercent;
            public double FreePercent;
            public string Status;
        }

        sealed class Inventory {
            public readonly Dictionary<string, List<Row>> Rows = new Dictionary<string, List<Row>>();
            public readonly Dictionary<string, string> Summaries = new Dictionary<string, string>();
            public readonly List<PartitionInfo> Partitions = new List<PartitionInfo>();
            public string StorageSummary = string.Empty;
            public BatteryHealthHelper.BatteryReport Battery;
        }

        /// <summary>Used/free stacked bar; amber under 15% free, red under 10%.</summary>
        sealed class UsageBar : Control {
            public double UsedPercent;
            public UsageBar()
            {
                Height = Draw.SI(14);
                Dock = DockStyle.Fill;
                DoubleBuffered = true;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Palette p = ThemeManager.Current;
                Rectangle r = new Rectangle(0, 0, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
                using (SolidBrush bg = new SolidBrush(p.Layer2)) e.Graphics.FillRectangle(bg, r);
                double used = Math.Max(0, Math.Min(100, UsedPercent));
                double free = 100 - used;
                Color fill = free < 10 ? p.Danger
                    : free < 15 ? Color.FromArgb(251, 191, 36) : p.AccentText;
                int w = (int)Math.Round(r.Width * used / 100.0);
                if (w > 0)
                    using (SolidBrush b = new SolidBrush(fill))
                        e.Graphics.FillRectangle(b, new Rectangle(r.X, r.Y, w, r.Height));
                using (Pen edge = new Pen(p.Stroke)) e.Graphics.DrawRectangle(edge, r);
            }
        }

        readonly string[] _groups =
        {
            "Overview", "CPU", "RAM", "Storage",
            "Graphics & Board", "Network & Devices", "Battery & Power"
        };
        readonly Dictionary<string, PanelUi.BufferedListView> _lists =
            new Dictionary<string, PanelUi.BufferedListView>();
        readonly Dictionary<string, Label> _summaries = new Dictionary<string, Label>();
        FlowLayoutPanel _cards;
        TextBox _aboutBox;
        Label _storageSummary;
        Label _status;
        Inventory _last;
        bool _loading;

        internal HardwarePanel()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));

            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 28);
            root.Controls.Add(PanelUi.Header(
                I18n.T("MONITORING / HARDWARE INVENTORY"),
                I18n.T("Hardware"),
                I18n.T("Grouped inventory with health badges. Sizes are GiB (1 GiB = 2^30 bytes).")), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Button(I18n.T("Refresh"), 120, ButtonKind.Primary, delegate { LoadAsync(); }));
            bar.Controls.Add(PanelUi.Button(I18n.T("Save Report..."), 140, ButtonKind.Standard, SaveReport));
            bar.Controls.Add(PanelUi.Button(I18n.T("Copy All"), 110, ButtonKind.Standard, CopyAll));
            bar.Controls.Add(PanelUi.Button(I18n.T("Copy battery health summary"), 230, ButtonKind.Standard, CopyBatterySummary));
            bar.Controls.Add(PanelUi.Button(I18n.T("Export battery health summary..."), 250, ButtonKind.Standard, ExportBatterySummary));
            root.Controls.Add(bar, 0, 1);

            List<TabPage> pages = new List<TabPage>();
            foreach (string group in _groups)
            {
                TabPage page = new TabPage(group) { Padding = new Padding(Draw.SI(6)) };
                if (group == "Storage")
                {
                    page.Controls.Add(BuildStoragePage());
                }
                else
                {
                    TableLayoutPanel layout = PanelUi.Rows(34, 0);
                    Label summary = PanelUi.Label(I18n.T("Loading..."), 10.5f, Typography.Weight.Semibold, false);
                    summary.AutoSize = false;
                    summary.Dock = DockStyle.Fill;
                    _summaries[group] = summary;
                    layout.Controls.Add(summary, 0, 0);
                    PanelUi.BufferedListView lv = PanelUi.ListView(
                        new[] { I18n.T("Status"), I18n.T("Property"), I18n.T("Value") }, new[] { 84, 300, 620 });
                    _lists[group] = lv;
                    layout.Controls.Add(lv, 0, 1);
                    page.Controls.Add(layout);
                }
                pages.Add(page);
            }
            TabPage aboutPage = new TabPage(I18n.T("About Hardware")) { Padding = new Padding(Draw.SI(6)) };
            _aboutBox = PanelUi.LogBox(AboutText());
            _aboutBox.Font = Typography.Get(10f, Typography.Weight.Regular);
            aboutPage.Controls.Add(_aboutBox);
            // About first (standing rule), first group landing tab.
            pages.Insert(0, aboutPage);
            MoonTabs inventoryTabs = PanelUi.Tabs(pages.ToArray());
            if (pages.Count > 1) inventoryTabs.SelectedTab = pages[1];
            root.Controls.Add(inventoryTabs, 0, 2);

            _status = PanelUi.Label(I18n.T("Loading hardware inventory..."), 9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 3);
            Controls.Add(root);

            ApplyTheme(ThemeManager.Current);
            HandleCreated += delegate { LoadAsync(); };
        }

        Control BuildStoragePage()
        {
            TableLayoutPanel layout = PanelUi.Rows(64, 0, 44, 190);
            _storageSummary = PanelUi.Label(I18n.T("Loading disk summary..."), 10.5f, Typography.Weight.Semibold, false);
            _storageSummary.AutoSize = false;
            _storageSummary.Dock = DockStyle.Fill;
            layout.Controls.Add(_storageSummary, 0, 0);

            _cards = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, Draw.SI(4), 0, Draw.SI(4))
            };
            layout.Controls.Add(_cards, 0, 1);

            FlowLayoutPanel actions = PanelUi.Toolbar();
            actions.Controls.Add(PanelUi.Button(I18n.T("Measure read/write speed ->"), 240, ButtonKind.Primary,
                delegate { Navigate("diagnostics"); }));
            actions.Controls.Add(PanelUi.Button(I18n.T("Quick SMART / disk test ->"), 230, ButtonKind.Standard,
                delegate { Navigate("diagnostics"); }));
            layout.Controls.Add(actions, 0, 2);

            PanelUi.BufferedListView health = PanelUi.ListView(
                new[] { I18n.T("Status"), I18n.T("Property"), I18n.T("Value") }, new[] { 84, 300, 620 });
            _lists["Storage"] = health;
            layout.Controls.Add(health, 0, 3);
            return layout;
        }

        void Navigate(string target)
        {
            Action<string> handler = NavigateRequested;
            if (handler != null) handler(target);
            else _status.Text = I18n.T("Open Hardware > Diagnostics > Disk & SMART to run the test.");
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;
            PanelUi.ApplyTheme(this, palette);
            if (_cards != null)
                foreach (Control card in _cards.Controls)
                {
                    card.BackColor = palette.Layer1;
                    PanelUi.ApplyTheme(card, palette);
                }
        }

        void LoadAsync()
        {
            if (_loading) return;
            _loading = true;
            _status.Text = I18n.T("Loading hardware inventory...");
            Task.Run(delegate
            {
                Inventory data;
                try { data = Collect(); }
                catch (Exception ex)
                {
                    // Never leave _loading stuck true on a collect failure.
                    PanelUi.Ui(this, delegate
                    {
                        _loading = false;
                        _status.Text = "Hardware inventory failed: " + ex.Message +
                            " Press Refresh to retry.";
                        AppLog.Warn("hardware", "Collect failed: " + ex.Message);
                    });
                    return;
                }
                PanelUi.Ui(this, delegate
                {
                    _loading = false;
                    _last = data;
                    foreach (string group in _groups)
                    {
                        Label summary;
                        if (_summaries.TryGetValue(group, out summary))
                        {
                            string text;
                            summary.Text = data.Summaries.TryGetValue(group, out text) ? text : string.Empty;
                        }
                        PanelUi.BufferedListView lv = _lists[group];
                        lv.BeginUpdate();
                        lv.Items.Clear();
                        List<Row> rows;
                        if (data.Rows.TryGetValue(group, out rows))
                            foreach (Row row in rows)
                            {
                                ListViewItem item = new ListViewItem(row.Status);
                                item.SubItems.Add(row.Property);
                                item.SubItems.Add(row.Value);
                                lv.Items.Add(item);
                            }
                        if (lv.Items.Count == 0)
                            lv.Items.Add(new ListViewItem(new[] { "INFO", "Status", "Not exposed by firmware/OS" }));
                        lv.EndUpdate();
                    }
                    _storageSummary.Text = data.StorageSummary;
                    if (_aboutBox != null) _aboutBox.Text = AboutText();
                    RenderCards(data.Partitions);
                    _status.Text = "Updated " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                        ". PASS = healthy, INFO = not exposed/neutral, WARN/FAIL need attention.";
                    ApplyTheme(ThemeManager.Current);
                });
            });
        }

        void RenderCards(List<PartitionInfo> partitions)
        {
            _cards.SuspendLayout();
            _cards.Controls.Clear();
            int cardWidth = Draw.SI(430);
            foreach (PartitionInfo part in partitions)
            {
                TableLayoutPanel card = PanelUi.Rows(26, 20, 42);
                card.Width = cardWidth;
                card.Height = Draw.SI(96);
                card.Margin = new Padding(0, 0, Draw.SI(10), Draw.SI(10));
                card.Padding = new Padding(Draw.SI(12), Draw.SI(6), Draw.SI(12), Draw.SI(6));

                Label title = PanelUi.Label(part.Title, 11f, Typography.Weight.Semibold, false);
                title.AutoSize = false;
                title.Dock = DockStyle.Fill;
                card.Controls.Add(title, 0, 0);
                UsageBar bar = new UsageBar { UsedPercent = part.UsedPercent };
                card.Controls.Add(bar, 0, 1);
                Label detail = PanelUi.Label(part.Detail, 9.5f, Typography.Weight.Regular, true);
                detail.AutoSize = false;
                detail.Dock = DockStyle.Fill;
                card.Controls.Add(detail, 0, 2);
                _cards.Controls.Add(card);
            }
            if (partitions.Count == 0)
                _cards.Controls.Add(PanelUi.Label(I18n.T("No partitions exposed by Windows."), 10f,
                    Typography.Weight.Regular, true));
            _cards.ResumeLayout();
        }

        // ------------------------------------------------------------ data layer

        static void Add(Inventory data, string group, string status, string property, object value)
        {
            List<Row> rows;
            if (!data.Rows.TryGetValue(group, out rows))
            {
                rows = new List<Row>();
                data.Rows[group] = rows;
            }
            string text = value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(text)) text = "Not exposed";
            text = text.Trim();
            foreach (Row existing in rows)
                if (existing.Property == property && existing.Value == text) return; // dedupe
            rows.Add(new Row { Status = status ?? string.Empty, Property = property, Value = text });
        }

        static string GiB(double bytes)
        {
            return HardwareDiagnosticsHelper.GiB((long)Math.Round(bytes));
        }

        static string Clean(object value)
        {
            string text = value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(text) ? "Not exposed" : text.Trim();
        }

        static Inventory Collect()
        {
            Inventory data = new Inventory();
            CollectOverview(data);
            CollectCpu(data);
            CollectRam(data);
            CollectStorage(data);
            CollectGraphicsBoard(data);
            CollectNetworkDevices(data);
            CollectBattery(data);
            return data;
        }

        static void CollectOverview(Inventory data)
        {
            string os = Utilities.GetOS() + (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (32-bit)");
            string uptime = "Not exposed";
            Add(data, "Overview", string.Empty, "Computer name", Environment.MachineName);
            Add(data, "Overview", string.Empty, "Signed-in user",
                Environment.UserDomainName + "\\" + Environment.UserName);
            Add(data, "Overview", string.Empty, "Operating system", os);
            bool laptop = SystemInformation.PowerStatus.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
            Add(data, "Overview", string.Empty, "Form factor",
                laptop ? "Laptop (battery present)" : "Desktop / virtual machine (no battery)");
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Caption, Version, BuildNumber, LastBootUpTime, TotalVisibleMemorySize FROM Win32_OperatingSystem"))
                foreach (ManagementObject mo in searcher.Get())
                {
                    Add(data, "Overview", string.Empty, "Windows edition", Clean(mo["Caption"]));
                    Add(data, "Overview", string.Empty, "Version / build",
                        Clean(mo["Version"]) + " (build " + Clean(mo["BuildNumber"]) + ")");
                    string bootRaw = Convert.ToString(mo["LastBootUpTime"]);
                    if (!string.IsNullOrEmpty(bootRaw))
                    {
                        DateTime boot = ManagementDateTimeConverter.ToDateTime(bootRaw);
                        TimeSpan up = DateTime.Now - boot;
                        uptime = string.Format(CultureInfo.InvariantCulture, "{0} day(s) {1}h {2}m",
                            (int)up.TotalDays, up.Hours, up.Minutes);
                        Add(data, "Overview", string.Empty, "Last boot time",
                            boot.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                        Add(data, "Overview", string.Empty, "Uptime (time since boot)", uptime);
                    }
                }
            }
            catch (Exception ex)
            {
                Add(data, "Overview", "INFO", "OS details", "Not exposed (" + ex.Message + ")");
            }
            data.Summaries["Overview"] = Environment.MachineName + "  ·  " + os + "  ·  uptime " + uptime;
        }

        static void CollectCpu(Inventory data)
        {
            // Identical processor entries (VMs report one per vCPU) are grouped into one
            // summary instead of repeated identical blocks.
            Dictionary<string, List<CPU>> byName = new Dictionary<string, List<CPU>>();
            foreach (CPU cpu in IndiciumHelper.GetCPUs())
            {
                string name = string.IsNullOrWhiteSpace(cpu.Name) ? "Processor" : cpu.Name.Trim();
                List<CPU> list;
                if (!byName.TryGetValue(name, out list)) { list = new List<CPU>(); byName[name] = list; }
                list.Add(cpu);
            }
            int totalCores = 0, totalThreads = 0;
            foreach (KeyValuePair<string, List<CPU>> pair in byName)
            {
                CPU first = pair.Value[0];
                int cores = 0, threads = 0;
                foreach (CPU cpu in pair.Value) { cores += (int)cpu.Cores; threads += (int)cpu.LogicalCpus; }
                totalCores += cores; totalThreads += threads;
                Add(data, "CPU", string.Empty, "Processor", pair.Key +
                    (pair.Value.Count > 1 ? "  x" + pair.Value.Count + " (grouped identical entries)" : string.Empty));
                Add(data, "CPU", string.Empty, "Cores / threads",
                    cores + " cores / " + threads + " threads (threads run parallel work; more = smoother multitasking)");
                Add(data, "CPU", string.Empty, "Virtualization (firmware)",
                    Clean(first.Virtualization) + " - needed for VMs/WSL2; enable in BIOS/UEFI if No");
                Add(data, "CPU", string.Empty, "Data Execution Prevention (DEP)",
                    Clean(first.DataExecutionPrevention) + " - hardware exploit protection, should stay Yes");
                Add(data, "CPU", string.Empty, "Cache L2 / L3",
                    GiB(first.L2CacheSize.Bytes) + " / " + GiB(first.L3CacheSize.Bytes) +
                    " (fast on-chip memory; bigger L3 helps games/compiles)");
                Add(data, "CPU", string.Empty, "Stepping / revision",
                    Clean(first.Stepping) + " / " + Clean(first.Revision));
            }
            if (byName.Count == 0)
                Add(data, "CPU", "INFO", "Processor", "Not exposed by firmware/OS");
            data.Summaries["CPU"] = totalCores + " cores / " + totalThreads + " threads total";
        }

        static void CollectRam(Inventory data)
        {
            double total = 0;
            HashSet<string> seen = new HashSet<string>();
            int modules = 0;
            foreach (RAM ram in IndiciumHelper.GetRAM())
            {
                string slot = !string.IsNullOrWhiteSpace(ram.DeviceLocator) ? ram.DeviceLocator.Trim()
                    : !string.IsNullOrWhiteSpace(ram.BankLabel) ? ram.BankLabel.Trim() : "Module " + (modules + 1);
                if (!seen.Add(slot + "|" + ram.Capacity.Bytes)) continue;
                modules++;
                total += ram.Capacity.Bytes;
                Add(data, "RAM", string.Empty, "Slot " + slot,
                    GiB(ram.Capacity.Bytes) + " " + Clean(ram.MemoryType) + " @ " + ram.Speed + " MHz · " +
                    Clean(ram.FormFactor) + " · " + Clean(ram.Manufacturer) +
                    (string.IsNullOrWhiteSpace(ram.PartNumber) ? string.Empty : " · part " + ram.PartNumber.Trim()));
            }
            Add(data, "RAM", string.Empty, "Total installed", GiB(total) + " in " + modules + " module(s)");
            VirtualMemory vm = IndiciumHelper.GetVM();
            double usedPercent = 0;
            if (vm != null && vm.TotalVirtualMemory.Bytes > 0)
            {
                usedPercent = 100.0 * vm.UsedVirtualMemory.Bytes / vm.TotalVirtualMemory.Bytes;
                // TotalVirtualMemory is commit charge (RAM + pagefile),
                // not physical RAM; label it honestly.
                Add(data, "RAM", usedPercent >= 90 ? "WARN" : "INFO", "Commit charge (virtual memory)",
                    GiB(vm.UsedVirtualMemory.Bytes) + " of " + GiB(vm.TotalVirtualMemory.Bytes) +
                    " (" + usedPercent.ToString("0", CultureInfo.InvariantCulture) + "% of commit limit, " +
                    GiB(vm.AvailableVirtualMemory.Bytes) + " available) - includes pagefile, not physical RAM alone");
            }
            data.Summaries["RAM"] = GiB(total) + " installed · " + modules + " module(s) · commit " +
                usedPercent.ToString("0", CultureInfo.InvariantCulture) + "%";
        }

        static void CollectStorage(Inventory data)
        {
            // Physical disk summary from Storage WMI (real model/bus/health) merged with
            // Win32_DiskDrive firmware/serial. Bus 11 = SATA, 17 = NVMe (Microsoft docs).
            string summary = "Disk summary not exposed";
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage",
                    "SELECT FriendlyName, HealthStatus, MediaType, BusType, Size, FirmwareVersion, SerialNumber FROM MSFT_PhysicalDisk"))
                {
                int diskIndex = 0; int worstHealth = -1;
                foreach (ManagementBaseObject disk in searcher.Get())
                {
                    diskIndex++;
                    int health = SafeInt(disk["HealthStatus"], -1);
                    if (health > worstHealth) worstHealth = health;
                    string status = health == 0 ? "PASS" : health == 1 ? "WARN" : health == 2 ? "FAIL" : "INFO";
                    string healthText = health == 0 ? "Healthy" : health == 1 ? "Warning"
                        : health == 2 ? "Unhealthy" : "Unknown";
                    long size = SafeLong(disk["Size"], -1);
                    string model = Clean(disk["FriendlyName"]);
                    string bus = HardwareDiagnosticsHelper.BusTypeText(SafeInt(disk["BusType"], 0));
                    summary = model + "  ·  " + bus + "  ·  " + GiB(size) +
                        " (" + (size / 1000000000.0).ToString("0.0", CultureInfo.InvariantCulture) +
                        " GB decimal)  ·  health " + healthText;
                    Add(data, "Storage", status, "Disk "+diskIndex+" disk health", healthText + " - " + model);
                    Add(data, "Storage", string.Empty, "Disk "+diskIndex+" model", model);
                    Add(data, "Storage", string.Empty, "Disk "+diskIndex+" interface", bus +
                        (bus.IndexOf("Virtual", StringComparison.OrdinalIgnoreCase) >= 0
                            ? " - the hypervisor presents this disk; physical SSD details live on the host" : string.Empty));
                    Add(data, "Storage", string.Empty, "Disk "+diskIndex+" capacity",
                        GiB(size) + " (" + (size / 1000000000.0).ToString("0.0", CultureInfo.InvariantCulture) +
                        " GB decimal - same disk, two unit systems)");
                    Add(data, "Storage", string.Empty, "Disk "+diskIndex+" firmware", Clean(disk["FirmwareVersion"]));
                    Add(data, "Storage", string.Empty, "Disk "+diskIndex+" serial number", Clean(disk["SerialNumber"]));
                }
                if (diskIndex > 1)
                    summary = diskIndex + " physical disks · worst health " +
                        (worstHealth == 0 ? "Healthy" : worstHealth == 1 ? "Warning" : worstHealth == 2 ? "Unhealthy" : "Unknown") +
                        " · " + summary;
                }
            }
            catch (Exception ex)
            {
                Add(data, "Storage", "INFO", "Disk summary", "Not exposed (" + ex.Message + ")");
            }
            foreach (Disk disk in IndiciumHelper.GetDisks())
            {
                Add(data, "Storage", string.Empty, "Disk (Windows inventory)",
                    Clean(disk.Model) + " · " + GiB(disk.Capacity.Bytes) + " · firmware " +
                    Clean(disk.FirmwareRevision) + " · serial " + Clean(disk.SerialNumber) +
                    " · reported interface " + Clean(disk.InterfaceType));
            }
            data.StorageSummary = summary;

            // Partitions: dedupe by volume DeviceID (GUID path), fallback letter+size+fs.
            IndiciumHelper.GetVolumes();
            HashSet<string> seen = new HashSet<string>();
            foreach (Volume volume in IndiciumHelper.Volumes)
            {
                string letter = (volume.DriveLetter ?? string.Empty).Trim().Replace(';', ':');
                string key = !string.IsNullOrWhiteSpace(volume.DeviceId)
                    ? volume.DeviceId.Trim().ToLowerInvariant()
                    : letter + "|" + volume.Capacity.Bytes + "|" + volume.FileSystem;
                if (!seen.Add(key)) continue;
                double capacity = volume.Capacity.Bytes;
                double free = volume.FreeSpace.Bytes;
                double used = Math.Max(0, capacity - free);
                double usedPercent = capacity > 0 ? 100.0 * used / capacity : 0;
                double freePercent = capacity > 0 ? 100.0 * free / capacity : 0;
                string label = string.IsNullOrWhiteSpace(volume.Label) ? "No label" : volume.Label.Trim();
                string title = (letter.Length > 0 ? letter + "  " : "System partition  ") + label;
                string status = freePercent < 10 ? "FAIL" : freePercent < 15 ? "WARN" : "PASS";
                string detail = Clean(volume.FileSystem) + " · used " + GiB(used) + " (" +
                    usedPercent.ToString("0", CultureInfo.InvariantCulture) + "%) · free " + GiB(free) +
                    " (" + freePercent.ToString("0", CultureInfo.InvariantCulture) + "%) of " + GiB(capacity) +
                    (freePercent < 15 ? "  -  LOW FREE SPACE: clean up or move data" : string.Empty);
                data.Partitions.Add(new PartitionInfo
                {
                    Title = title,
                    Detail = detail,
                    UsedPercent = usedPercent,
                    FreePercent = freePercent,
                    Status = status
                });
                Add(data, "Storage", status, "Partition " + title, detail);
            }
            data.Partitions.Sort(delegate(PartitionInfo a, PartitionInfo b)
            {
                return string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            });

            foreach (HardwareDiagnosticsHelper.DiagnosticResult r in HardwareDiagnosticsHelper.DiskSmart())
            {
                if (r.TestName == "Physical disk health" || r.TestName == "Disk drive inventory") continue;
                Add(data, "Storage", r.StatusText, r.TestName, r.Metric + " - " + r.Detail);
            }
            CollectReliability(data);
        }

        static void CollectReliability(Inventory data)
        {
            // MSFT_StorageReliabilityCounter (Microsoft storage WMI): Temperature (C),
            // Wear (% of estimated life used), PowerOnHours, uncorrected error counts.
            bool any = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\Storage",
                    "SELECT Temperature, TemperatureMax, Wear, PowerOnHours, ReadErrorsUncorrected, WriteErrorsUncorrected FROM MSFT_StorageReliabilityCounter"))
                foreach (ManagementBaseObject row in searcher.Get())
                {
                    long temp = SafeLong(row["Temperature"], -1);
                    long tempMax = SafeLong(row["TemperatureMax"], -1);
                    long wear = SafeLong(row["Wear"], -1);
                    long hours = SafeLong(row["PowerOnHours"], -1);
                    long readErr = SafeLong(row["ReadErrorsUncorrected"], -1);
                    long writeErr = SafeLong(row["WriteErrorsUncorrected"], -1);
                    if (temp > 0)
                    {
                        any = true;
                        Add(data, "Storage", tempMax > 0 && temp >= tempMax - 5 ? "WARN" : "PASS",
                            "SSD temperature", temp + " °C" + (tempMax > 0 ? " (max rated " + tempMax + " °C)" : string.Empty));
                    }
                    if (wear >= 0)
                    {
                        any = true;
                        Add(data, "Storage", wear >= 90 ? "FAIL" : wear >= 75 ? "WARN" : "PASS",
                            "SSD wear level", wear + "% of estimated write life used (" +
                            Math.Max(0, 100 - wear) + "% remaining)");
                    }
                    if (hours > 0)
                    {
                        any = true;
                        Add(data, "Storage", string.Empty, "Power-on hours",
                            hours.ToString("N0", CultureInfo.InvariantCulture) + " hours (" +
                            (hours / 24.0).ToString("0", CultureInfo.InvariantCulture) + " days powered on)");
                    }
                    if (readErr >= 0 || writeErr >= 0)
                    {
                        any = true;
                        long total = Math.Max(0, readErr) + Math.Max(0, writeErr);
                        Add(data, "Storage", total > 0 ? "WARN" : "PASS", "Uncorrected read/write errors",
                            Math.Max(0, readErr) + " read / " + Math.Max(0, writeErr) + " write" +
                            (total > 0 ? " - back up and watch this disk" : " - none recorded"));
                    }
                }
            }
            catch { /* counters not exposed by this disk/bus; reported below */ }
            if (!any)
                Add(data, "Storage", "INFO", "SSD temperature / wear / power-on hours",
                    "Not exposed by this disk/bus (common for virtual disks in a VM, USB enclosures and some SATA drives). " +
                    "Total host writes and reallocated sectors need the vendor SMART tool; nothing here indicates a fault.");
        }

        static void CollectGraphicsBoard(Inventory data)
        {
            HashSet<string> seen = new HashSet<string>();
            string firstGpu = "Not exposed";
            foreach (GPU gpu in IndiciumHelper.GetGPUs())
            {
                if (!seen.Add((gpu.Name ?? string.Empty).Trim().ToLowerInvariant())) continue;
                if (firstGpu == "Not exposed") firstGpu = Clean(gpu.Name);
                Add(data, "Graphics & Board", string.Empty, "GPU", Clean(gpu.Name));
                Add(data, "Graphics & Board", string.Empty, "Video memory",
                    GiB(gpu.Memory.Bytes) + " " + Clean(gpu.VideoMemoryType) +
                    " (shared system RAM on integrated graphics)");
                if (gpu.ResolutionX > 0)
                    Add(data, "Graphics & Board", string.Empty, "Display mode",
                        gpu.ResolutionX + " x " + gpu.ResolutionY + " @ " + gpu.RefreshRate + " Hz");
                string driverDate = Clean(gpu.DriverDate);
                if (driverDate.Length >= 8)
                    driverDate = driverDate.Substring(0, 4) + "-" + driverDate.Substring(4, 2) +
                        "-" + driverDate.Substring(6, 2);
                Add(data, "Graphics & Board", string.Empty, "GPU driver",
                    Clean(gpu.DriverVersion) + " (" + driverDate + ")");
            }
            string board = "Not exposed";
            foreach (Motherboard mobo in IndiciumHelper.GetMotherboards())
            {
                board = Clean(mobo.Manufacturer) + " " + Clean(mobo.Product);
                Add(data, "Graphics & Board", string.Empty, "System model", Clean(mobo.SystemModel));
                Add(data, "Graphics & Board", string.Empty, "Motherboard", board +
                    (string.IsNullOrWhiteSpace(mobo.Model) ? string.Empty : " " + mobo.Model.Trim()));
                Add(data, "Graphics & Board", string.Empty, "Board version / chipset",
                    Clean(mobo.Version) + " / " + Clean(mobo.Chipset));
                Add(data, "Graphics & Board", string.Empty, "BIOS / UEFI",
                    Clean(mobo.BIOSManufacturer) + " " + Clean(mobo.BIOSVersion) +
                    " - update only from the vendor site, with power connected");
            }
            data.Summaries["Graphics & Board"] = firstGpu + "  ·  " + board;
        }

        static void CollectNetworkDevices(Inventory data)
        {
            Dictionary<string, string> linkSpeed = new Dictionary<string, string>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    string mac = nic.GetPhysicalAddress().ToString();
                    if (mac.Length == 12)
                    {
                        StringBuilder formatted = new StringBuilder();
                        for (int i = 0; i < 12; i += 2)
                        {
                            if (formatted.Length > 0) formatted.Append(':');
                            formatted.Append(mac.Substring(i, 2));
                        }
                        mac = formatted.ToString();
                    }
                    if (nic.Speed > 0)
                        linkSpeed[mac.ToUpperInvariant()] =
                            (nic.Speed / 1000000.0).ToString("0", CultureInfo.InvariantCulture) + " Mbps";
                }
            }
            catch { /* link speed is optional detail */ }

            IndiciumHelper.GetNetworkAdapters();
            HashSet<string> seen = new HashSet<string>();
            int physical = 0;
            foreach (NetworkDevice adapter in IndiciumHelper.PhysicalAdapters)
            {
                string mac = Clean(adapter.MacAddress);
                if (!seen.Add(mac + "|" + adapter.ProductName)) continue;
                physical++;
                string speed;
                Add(data, "Network & Devices", string.Empty, "Network adapter",
                    Clean(adapter.ProductName) + " · " + Clean(adapter.Manufacturer) + " · MAC " + mac +
                    (linkSpeed.TryGetValue(mac.ToUpperInvariant(), out speed) ? " · link " + speed : string.Empty));
            }
            foreach (NetworkDevice adapter in IndiciumHelper.VirtualAdapters)
            {
                string mac = Clean(adapter.MacAddress);
                if (!seen.Add(mac + "|" + adapter.ProductName)) continue;
                Add(data, "Network & Devices", "INFO", "Virtual adapter",
                    Clean(adapter.ProductName) + " · MAC " + mac + " (created by VM/VPN software)");
            }
            foreach (AudioDevice audio in IndiciumHelper.GetAudioDevices())
                Add(data, "Network & Devices", string.Empty, "Audio",
                    Clean(audio.ProductName) + " (" + Clean(audio.Manufacturer) + ", " + Clean(audio.Status) + ")");
            IndiciumHelper.GetPeripherals();
            HashSet<string> seenDevices = new HashSet<string>();
            foreach (Keyboard kb in IndiciumHelper.Keyboards)
                if (seenDevices.Add("kb|" + kb.Name))
                    Add(data, "Network & Devices", string.Empty, "Keyboard",
                        Clean(kb.Name) + " (" + Clean(kb.Status) + ")");
            foreach (PointingDevice pd in IndiciumHelper.PointingDevices)
                if (seenDevices.Add("pd|" + pd.Name))
                    Add(data, "Network & Devices", string.Empty, "Mouse / pointing device",
                        Clean(pd.Name) + " (" + Clean(pd.Manufacturer) + ", " + Clean(pd.Status) + ")");
            data.Summaries["Network & Devices"] = physical + " physical network adapter(s)";
        }

        // About tab: what each Hardware sub-tab shows, plus the battery
        // theory behind the Battery & Power numbers, in the UI language.
        // Rebuilt on every Refresh so a language switch is picked up.
        static string AboutText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(I18n.T("About Hardware"));
            sb.AppendLine();
            sb.AppendLine(I18n.T("Hardware about: Overview shows the machine name, signed-in user, Windows edition/build, form factor, last boot time and uptime. CPU lists the processor, cores/threads, virtualization and DEP support and cache sizes. RAM lists each memory module (slot, capacity, type, speed) and commit charge, which is RAM plus pagefile, not physical RAM alone."));
            sb.AppendLine();
            sb.AppendLine(I18n.T("Hardware about: Storage shows physical disks (model, interface such as SATA or NVMe, capacity, firmware, serial, health), partitions with used/free space, and SSD temperature, wear and power-on hours when the disk exposes them. Graphics & Board shows the GPU, video memory, display mode, driver, motherboard and BIOS/UEFI. Network & Devices shows network adapters with MAC address and link speed, plus audio, keyboard and mouse devices. Sizes are GiB (1 GiB = 2^30 bytes) unless decimal GB is stated; PASS is healthy, INFO is neutral or not exposed, WARN/FAIL need attention."));
            sb.AppendLine();
            sb.AppendLine(I18n.T("Hardware about: Battery & Power is the detailed battery health report. It shows the battery name, manufacturer and chemistry, design capacity, current full-charge capacity, health and wear percent, cycle count, current charge percent and charge status. Copy battery health summary and Export battery health summary on the toolbar save the same information as plain text for a support ticket."));
            sb.AppendLine();
            sb.AppendLine(I18n.T("Hardware about: Battery theory. Design capacity is the energy the battery was built to hold when new, measured in milliwatt-hours (mWh). Full-charge capacity is the energy it can actually hold today after aging. Health percent = full-charge capacity divided by design capacity, times 100; wear percent is 100 minus health. At or above 80% health is normal service life, 60-79% means plan a replacement, and below 60% means replace soon, because runtime drops roughly in proportion to health."));
            sb.AppendLine();
            sb.AppendLine(I18n.T("Hardware about: A charge cycle is one full discharge and recharge worth of energy, which can be split over several partial charges; a higher cycle count generally means more wear, but capacity health is the deciding number. Chemistry describes the cell type, most commonly lithium-ion or lithium polymer in modern laptops. Current charge and charge status describe this moment only (charging, discharging, on AC power, fully charged) and say nothing about long-term health by themselves."));
            sb.AppendLine();
            sb.AppendLine(I18n.T("Hardware about: Battery data comes from read-only Windows Management Instrumentation (WMI): Win32_Battery plus the root\\WMI battery classes BatteryStaticData, BatteryFullChargedCapacity and BatteryCycleCount. Nothing on the machine is changed. N/A means the firmware does not expose that value, which is normal on desktops and virtual machines with no battery; no number is ever estimated. For the authoritative Windows report, run powercfg /batteryreport."));
            return sb.ToString();
        }

        // Detailed battery health (design vs full-charge capacity, cycle
        // count, health %, charge/status, chemistry/manufacturer) from
        // BatteryHealthHelper. Values the firmware does not expose are
        // shown as N/A; a desktop/VM without a battery is reported as such,
        // never with invented numbers.
        static void CollectBattery(Inventory data)
        {
            BatteryHealthHelper.BatteryReport report = BatteryHealthHelper.Collect();
            data.Battery = report;

            if (!report.Present)
            {
                string message = report.SystemBatteryPresent
                    ? I18n.T("Battery present, but WMI exposes no battery data - values are N/A.")
                    : I18n.T("No battery detected (desktop / VM) - battery health is N/A.");
                Add(data, "Battery & Power", "INFO", I18n.T("Battery health"), message);
                data.Summaries["Battery & Power"] = message;
                return;
            }

            string summary = string.Empty;
            for (int i = 0; i < report.Batteries.Count; i++)
            {
                BatteryHealthHelper.BatteryInfo battery = report.Batteries[i];
                string suffix = report.Batteries.Count > 1
                    ? " #" + (i + 1).ToString(CultureInfo.InvariantCulture) : string.Empty;

                AddBatteryRow(data, suffix, "Battery name", battery.Name);
                AddBatteryRow(data, suffix, "Battery manufacturer", battery.Manufacturer);
                AddBatteryRow(data, suffix, "Battery chemistry", battery.Chemistry);
                AddBatteryRow(data, suffix, "Battery design capacity",
                    battery.DesignCapacityMwh > 0 ? FormatMwh(battery.DesignCapacityMwh) : null);
                AddBatteryRow(data, suffix, "Battery full-charge capacity",
                    battery.FullChargeCapacityMwh > 0 ? FormatMwh(battery.FullChargeCapacityMwh) : null);

                double health = battery.HealthPercent;
                string healthText = health >= 0
                    ? string.Format(CultureInfo.InvariantCulture,
                        I18n.T("Battery health {0}% · wear {1}%"),
                        health.ToString("0.0", CultureInfo.InvariantCulture),
                        battery.WearPercent.ToString("0.0", CultureInfo.InvariantCulture))
                    : null;
                Add(data, "Battery & Power",
                    health < 0 ? "INFO" : health >= 80 ? "PASS" : health >= 60 ? "WARN" : "FAIL",
                    I18n.T("Battery health") + suffix,
                    healthText ?? I18n.T("N/A (battery value not exposed by firmware/WMI)"));
                if (i == 0)
                    summary = healthText ?? I18n.T("N/A (battery value not exposed by firmware/WMI)");

                AddBatteryRow(data, suffix, "Battery cycle count",
                    battery.CycleCount > 0
                        ? battery.CycleCount.ToString("N0", CultureInfo.InvariantCulture) : null);
                Add(data, "Battery & Power",
                    battery.ChargePercent < 0 ? "INFO" : battery.ChargePercent <= 15 ? "WARN" : "PASS",
                    I18n.T("Battery current charge") + suffix,
                    battery.ChargePercent >= 0
                        ? battery.ChargePercent.ToString(CultureInfo.InvariantCulture) + "%"
                        : I18n.T("N/A (battery value not exposed by firmware/WMI)"));
                Add(data, "Battery & Power",
                    battery.StatusCode < 0 ? "INFO" : string.Empty,
                    I18n.T("Battery charge status") + suffix,
                    BatteryStateText(battery.StatusCode));
                AddBatteryRow(data, suffix, "Battery device status", battery.DeviceStatus);
            }
            Add(data, "Battery & Power", "INFO", I18n.T("Battery health: how to read"),
                I18n.T("Battery health at or above 80% is normal service life; 60-79% plan a replacement; below 60% replace soon. Run powercfg /batteryreport for the authoritative report."));
            data.Summaries["Battery & Power"] = summary;
        }

        static void AddBatteryRow(Inventory data, string suffix, string labelKey, string value)
        {
            bool known = !string.IsNullOrWhiteSpace(value);
            Add(data, "Battery & Power", known ? string.Empty : "INFO",
                I18n.T(labelKey) + suffix,
                known ? value.Trim() : I18n.T("N/A (battery value not exposed by firmware/WMI)"));
        }

        static string FormatMwh(long mwh)
        {
            return mwh.ToString("N0", CultureInfo.InvariantCulture) + " mWh";
        }

        // Win32_Battery BatteryStatus codes, localized with battery-prefixed
        // I18n keys. Unknown codes are reported as not exposed, not guessed.
        static string BatteryStateText(int statusCode)
        {
            switch (statusCode)
            {
                case 1: return I18n.T("Battery state: discharging (on battery)");
                case 2: return I18n.T("Battery state: on AC power");
                case 3: return I18n.T("Battery state: fully charged");
                case 4: return I18n.T("Battery state: low");
                case 5: return I18n.T("Battery state: critical");
                case 6: return I18n.T("Battery state: charging");
                case 7: return I18n.T("Battery state: charging (high)");
                case 8: return I18n.T("Battery state: charging (low)");
                case 9: return I18n.T("Battery state: charging (critical)");
                case 11: return I18n.T("Battery state: partially charged");
                default: return I18n.T("Battery state: not exposed");
            }
        }

        // Plain-text battery summary shared by Copy and Export, in the
        // current UI language. Mirrors the Battery & Power rows, including
        // honest N/A lines when there is no battery or no exposed value.
        string BuildBatterySummary()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(I18n.T("Battery health report"));
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                I18n.T("Battery health report generated {0} on {1}"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Environment.MachineName));

            BatteryHealthHelper.BatteryReport report = _last == null ? null : _last.Battery;
            if (report == null || !report.Present)
            {
                sb.AppendLine(report != null && report.SystemBatteryPresent
                    ? I18n.T("Battery present, but WMI exposes no battery data - values are N/A.")
                    : I18n.T("No battery detected (desktop / VM) - battery health is N/A."));
            }
            else
            {
                for (int i = 0; i < report.Batteries.Count; i++)
                {
                    BatteryHealthHelper.BatteryInfo battery = report.Batteries[i];
                    string suffix = report.Batteries.Count > 1
                        ? " #" + (i + 1).ToString(CultureInfo.InvariantCulture) : string.Empty;
                    sb.AppendLine();
                    AppendBatteryLine(sb, suffix, "Battery name", battery.Name);
                    AppendBatteryLine(sb, suffix, "Battery manufacturer", battery.Manufacturer);
                    AppendBatteryLine(sb, suffix, "Battery chemistry", battery.Chemistry);
                    AppendBatteryLine(sb, suffix, "Battery design capacity",
                        battery.DesignCapacityMwh > 0 ? FormatMwh(battery.DesignCapacityMwh) : null);
                    AppendBatteryLine(sb, suffix, "Battery full-charge capacity",
                        battery.FullChargeCapacityMwh > 0 ? FormatMwh(battery.FullChargeCapacityMwh) : null);
                    double health = battery.HealthPercent;
                    AppendBatteryLine(sb, suffix, "Battery health", health >= 0
                        ? string.Format(CultureInfo.InvariantCulture,
                            I18n.T("Battery health {0}% · wear {1}%"),
                            health.ToString("0.0", CultureInfo.InvariantCulture),
                            battery.WearPercent.ToString("0.0", CultureInfo.InvariantCulture))
                        : null);
                    AppendBatteryLine(sb, suffix, "Battery cycle count",
                        battery.CycleCount > 0
                            ? battery.CycleCount.ToString("N0", CultureInfo.InvariantCulture) : null);
                    AppendBatteryLine(sb, suffix, "Battery current charge",
                        battery.ChargePercent >= 0
                            ? battery.ChargePercent.ToString(CultureInfo.InvariantCulture) + "%" : null);
                    AppendBatteryLine(sb, suffix, "Battery charge status",
                        BatteryStateText(battery.StatusCode));
                    AppendBatteryLine(sb, suffix, "Battery device status", battery.DeviceStatus);
                }
            }
            sb.AppendLine();
            sb.AppendLine(I18n.T("Battery health at or above 80% is normal service life; 60-79% plan a replacement; below 60% replace soon. Run powercfg /batteryreport for the authoritative report."));
            sb.AppendLine(I18n.T("Battery data source: Win32_Battery and root\\WMI battery classes (read-only). N/A means the firmware does not expose the value; nothing is estimated."));
            return sb.ToString();
        }

        static void AppendBatteryLine(StringBuilder sb, string suffix, string labelKey, string value)
        {
            sb.AppendLine(I18n.T(labelKey) + suffix + ": " +
                (string.IsNullOrWhiteSpace(value)
                    ? I18n.T("N/A (battery value not exposed by firmware/WMI)")
                    : value.Trim()));
        }

        bool BatteryDataReady()
        {
            if (_last != null && _last.Battery != null) return true;
            _status.Text = I18n.T("Battery health data is still loading - wait for the inventory, then try again.");
            return false;
        }

        void CopyBatterySummary()
        {
            if (!BatteryDataReady()) return;
            try
            {
                Clipboard.SetText(BuildBatterySummary());
                _status.Text = I18n.T("Battery health summary copied to clipboard.");
            }
            catch (Exception ex)
            {
                _status.Text = I18n.T("Battery health summary copy failed: ") + ex.Message;
            }
        }

        void ExportBatterySummary()
        {
            if (!BatteryDataReady()) return;
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Text file (*.txt)|*.txt",
                FileName = "battery-health-" + Environment.MachineName + ".txt"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName, BuildBatterySummary(), Encoding.UTF8);
                    _status.Text = I18n.T("Battery health summary saved: ") + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this,
                        I18n.T("Battery health summary export failed: ") + ex.Message,
                        I18n.T("Battery health report"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        static long SafeLong(object value, long fallback)
        {
            try { return value == null ? fallback : Convert.ToInt64(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        static int SafeInt(object value, int fallback)
        {
            try { return value == null ? fallback : Convert.ToInt32(value, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        string BuildTextReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("AIO Tools IT Helpdesk - Hardware Inventory");
            sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Sizes are GiB (1 GiB = 2^30 bytes) unless decimal GB is stated.");
            if (_last == null) return sb.ToString();
            foreach (string group in _groups)
            {
                sb.AppendLine();
                sb.AppendLine("== " + group + " ==");
                string summary;
                if (group == "Storage") sb.AppendLine(_last.StorageSummary);
                else if (_last.Summaries.TryGetValue(group, out summary)) sb.AppendLine(summary);
                if (group == "Storage")
                    foreach (PartitionInfo part in _last.Partitions)
                        sb.AppendLine("[" + part.Status + "] " + part.Title + ": " + part.Detail);
                List<Row> rows;
                if (_last.Rows.TryGetValue(group, out rows))
                    foreach (Row row in rows)
                    {
                        if (group == "Storage" && row.Property.StartsWith("Partition ", StringComparison.Ordinal))
                            continue; // already listed as cards above, no duplicates in export
                        sb.AppendLine((row.Status.Length > 0 ? "[" + row.Status + "] " : string.Empty) +
                            row.Property + ": " + row.Value);
                    }
            }
            return sb.ToString();
        }

        void SaveReport()
        {
            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "Text file (*.txt)|*.txt",
                FileName = "hardware-" + Environment.MachineName + ".txt"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName, BuildTextReport(), Encoding.UTF8);
                    _status.Text = "Saved " + dialog.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Save failed: " + ex.Message, I18n.T("Hardware"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void CopyAll()
        {
            try
            {
                Clipboard.SetText(BuildTextReport());
                _status.Text = I18n.T("Hardware inventory copied to clipboard.");
            }
            catch (Exception ex) { _status.Text = "Clipboard failed: " + ex.Message; }
        }
    }
}
