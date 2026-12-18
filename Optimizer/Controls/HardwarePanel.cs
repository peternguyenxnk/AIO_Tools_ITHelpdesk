using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Hardware inventory grouped into classified tabs (Overview / CPU / RAM / Storage /
    /// Graphics &amp; Board / Network &amp; Devices / Battery &amp; Power) instead of one long
    /// left-hugging tree. Data comes from the existing IndiciumHelper WMI collectors plus
    /// HardwareDiagnosticsHelper SMART/battery probes; values firmware does not expose are
    /// shown as N/A, never invented. Save/Copy export every group as plain text.
    /// </summary>
    internal sealed class HardwarePanel : UserControl, IThemeable {
        readonly Dictionary<string, PanelUi.BufferedListView> _lists =
            new Dictionary<string, PanelUi.BufferedListView>();
        readonly string[] _groups =
        {
            "Overview", "CPU", "RAM", "Storage",
            "Graphics & Board", "Network & Devices", "Battery & Power"
        };
        Label _status;
        bool _loading;

        internal HardwarePanel()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(Draw.SI(14), Draw.SI(10), Draw.SI(14), Draw.SI(10));

            TableLayoutPanel root = PanelUi.Rows(74, 42, 0, 28);
            root.Controls.Add(PanelUi.Header(
                "MONITORING / HARDWARE INVENTORY",
                "Hardware",
                "Grouped system inventory: overview, CPU, RAM, storage health, graphics, network and battery wear."), 0, 0);

            FlowLayoutPanel bar = PanelUi.Toolbar();
            bar.Controls.Add(PanelUi.Button("Refresh", 120, ButtonKind.Primary, delegate { LoadAsync(); }));
            bar.Controls.Add(PanelUi.Button("Save Report...", 140, ButtonKind.Standard, SaveReport));
            bar.Controls.Add(PanelUi.Button("Copy All", 110, ButtonKind.Standard, CopyAll));
            root.Controls.Add(bar, 0, 1);

            List<TabPage> pages = new List<TabPage>();
            foreach (string group in _groups)
            {
                PanelUi.BufferedListView lv = PanelUi.ListView(
                    new[] { "Property", "Value" }, new[] { 320, 640 });
                _lists[group] = lv;
                TabPage page = new TabPage(group) { Padding = new Padding(Draw.SI(6)) };
                page.Controls.Add(lv);
                pages.Add(page);
            }
            root.Controls.Add(PanelUi.Tabs(pages.ToArray()), 0, 2);

            _status = PanelUi.Label("Loading hardware inventory...", 9.5f, Typography.Weight.Regular, true);
            root.Controls.Add(_status, 0, 3);
            Controls.Add(root);

            ApplyTheme(ThemeManager.Current);
            HandleCreated += delegate { LoadAsync(); };
        }

        public void ApplyTheme(Palette palette)
        {
            BackColor = palette.WindowBg;
            ForeColor = palette.TextPrimary;
            PanelUi.ApplyTheme(this, palette);
        }

        void LoadAsync()
        {
            if (_loading) return;
            _loading = true;
            _status.Text = "Loading hardware inventory...";
            Task.Run(delegate
            {
                Dictionary<string, List<string[]>> data = Collect();
                PanelUi.Ui(this, delegate
                {
                    _loading = false;
                    foreach (string group in _groups)
                    {
                        PanelUi.BufferedListView lv = _lists[group];
                        lv.BeginUpdate();
                        lv.Items.Clear();
                        List<string[]> rows;
                        if (data.TryGetValue(group, out rows))
                        {
                            foreach (string[] row in rows)
                            {
                                ListViewItem item = new ListViewItem(row[0]);
                                item.SubItems.Add(row[1]);
                                lv.Items.Add(item);
                            }
                        }
                        if (lv.Items.Count == 0)
                            lv.Items.Add(new ListViewItem(new[] { "Status", "N/A - not exposed by firmware/OS" }));
                        lv.EndUpdate();
                    }
                    _status.Text = "Updated " + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) +
                        ". Storage read/write speed reference: run Hardware Diagnostics > Disk & SMART.";
                    ApplyTheme(ThemeManager.Current);
                });
            });
        }

        static void Add(Dictionary<string, List<string[]>> data, string group, string property, object value)
        {
            List<string[]> rows;
            if (!data.TryGetValue(group, out rows))
            {
                rows = new List<string[]>();
                data[group] = rows;
            }
            string text = value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
            rows.Add(new[] { property, string.IsNullOrWhiteSpace(text) ? "N/A" : text.Trim() });
        }

        static Dictionary<string, List<string[]>> Collect()
        {
            Dictionary<string, List<string[]>> data = new Dictionary<string, List<string[]>>();

            Add(data, "Overview", "Computer name", Environment.MachineName);
            Add(data, "Overview", "User", Environment.UserDomainName + "\\" + Environment.UserName);
            Add(data, "Overview", "OS (detected)", Utilities.GetOS() +
                (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (32-bit)"));
            Add(data, "Overview", "Form factor",
                SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery
                    ? "Desktop / VM (no battery)" : "Laptop (battery present)");
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Caption, Version, BuildNumber, LastBootUpTime FROM Win32_OperatingSystem"))
                {
                    foreach (ManagementObject mo in searcher.Get())
                    {
                        Add(data, "Overview", "Windows edition", mo["Caption"]);
                        Add(data, "Overview", "Windows version / build",
                            Convert.ToString(mo["Version"]) + " (build " + Convert.ToString(mo["BuildNumber"]) + ")");
                        string bootRaw = Convert.ToString(mo["LastBootUpTime"]);
                        if (!string.IsNullOrEmpty(bootRaw))
                        {
                            DateTime boot = ManagementDateTimeConverter.ToDateTime(bootRaw);
                            TimeSpan up = DateTime.Now - boot;
                            Add(data, "Overview", "Last boot time",
                                boot.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                            Add(data, "Overview", "Uptime", string.Format(CultureInfo.InvariantCulture,
                                "{0} day(s) {1}h {2}m", (int)up.TotalDays, up.Hours, up.Minutes));
                        }
                    }
                }
            }
            catch (Exception ex) { Add(data, "Overview", "OS query", "N/A (" + ex.Message + ")"); }

            foreach (CPU cpu in IndiciumHelper.GetCPUs())
            {
                Add(data, "CPU", "Processor", cpu.Name);
                Add(data, "CPU", "Cores / threads", cpu.Cores + " / " + cpu.LogicalCpus);
                Add(data, "CPU", "Virtualization (firmware)", cpu.Virtualization);
                Add(data, "CPU", "Data Execution Prevention", cpu.DataExecutionPrevention);
                Add(data, "CPU", "L2 / L3 cache", cpu.L2CacheSize + " / " + cpu.L3CacheSize);
                Add(data, "CPU", "Stepping", cpu.Stepping);
                Add(data, "CPU", "Revision", cpu.Revision);
            }

            ByteSize totalRam = new ByteSize(0);
            foreach (RAM ram in IndiciumHelper.GetRAM())
            {
                totalRam += ram.Capacity;
                string slot = string.IsNullOrEmpty(ram.BankLabel) ? "Module" : ram.BankLabel;
                Add(data, "RAM", slot, ram.Capacity.ToString("GiB") + " " + ram.MemoryType +
                    " @ " + ram.Speed + " MHz, " + ram.FormFactor + ", " + ram.Manufacturer);
            }
            Add(data, "RAM", "Total installed", totalRam.ToString("GiB"));
            VirtualMemory vm = IndiciumHelper.GetVM();
            if (vm != null)
            {
                Add(data, "RAM", "Virtual memory total", vm.TotalVirtualMemory.ToString("GiB"));
                Add(data, "RAM", "Virtual memory used", vm.UsedVirtualMemory.ToString("GiB"));
                Add(data, "RAM", "Virtual memory available", vm.AvailableVirtualMemory.ToString("GiB"));
            }

            foreach (Disk disk in IndiciumHelper.GetDisks())
            {
                Add(data, "Storage", "Disk", disk.Model);
                Add(data, "Storage", "  Capacity / media", disk.Capacity + ", " + disk.MediaType);
                Add(data, "Storage", "  Firmware / bytes per sector",
                    disk.FirmwareRevision + " / " + disk.BytesPerSector);
            }
            IndiciumHelper.GetVolumes();
            foreach (Volume volume in IndiciumHelper.Volumes)
            {
                string name = (string.IsNullOrEmpty(volume.Label) ? "Partition" : volume.Label) +
                    (string.IsNullOrEmpty(volume.DriveLetter) ? string.Empty : " (" + volume.DriveLetter + ")");
                Add(data, "Storage", name, volume.FileSystem + ", size " + volume.Capacity +
                    ", used " + volume.UsedSpace + ", free " + volume.FreeSpace);
            }
            foreach (HardwareDiagnosticsHelper.DiagnosticResult r in HardwareDiagnosticsHelper.DiskSmart())
                Add(data, "Storage", "Health: " + r.TestName,
                    r.StatusText + " - " + r.Metric + " (" + r.Detail + ")");
            Add(data, "Storage", "Read/write speed reference",
                "N/A here - measure in Hardware Diagnostics > Disk & SMART (verified temp-file test)");

            foreach (GPU gpu in IndiciumHelper.GetGPUs())
            {
                Add(data, "Graphics & Board", "GPU", gpu.Name);
                Add(data, "Graphics & Board", "  Video memory",
                    gpu.Memory.ToString("GiB") + " " + gpu.VideoMemoryType + ", DAC " + gpu.DACType);
                Add(data, "Graphics & Board", "  Resolution / refresh",
                    gpu.ResolutionX + " x " + gpu.ResolutionY + " @ " + gpu.RefreshRate + " Hz");
            }
            foreach (Motherboard mobo in IndiciumHelper.GetMotherboards())
            {
                Add(data, "Graphics & Board", "System model", mobo.SystemModel);
                Add(data, "Graphics & Board", "Motherboard",
                    mobo.Manufacturer + " " + mobo.Product + " " + mobo.Model);
                Add(data, "Graphics & Board", "Board version / revision",
                    mobo.Version + " / " + mobo.Revision + ", chipset " + mobo.Chipset);
                Add(data, "Graphics & Board", "BIOS",
                    mobo.BIOSManufacturer + " " + mobo.BIOSName + " " + mobo.BIOSVersion);
            }

            IndiciumHelper.GetNetworkAdapters();
            foreach (NetworkDevice adapter in IndiciumHelper.PhysicalAdapters)
                Add(data, "Network & Devices", "NIC (physical)", adapter.ProductName +
                    " | " + adapter.Manufacturer + " | MAC " + adapter.MacAddress);
            foreach (NetworkDevice adapter in IndiciumHelper.VirtualAdapters)
                Add(data, "Network & Devices", "NIC (virtual)", adapter.ProductName +
                    " | MAC " + adapter.MacAddress);
            foreach (AudioDevice audio in IndiciumHelper.GetAudioDevices())
                Add(data, "Network & Devices", "Audio", audio.ProductName +
                    " (" + audio.Manufacturer + ", " + audio.Status + ")");
            IndiciumHelper.GetPeripherals();
            foreach (Keyboard kb in IndiciumHelper.Keyboards)
                Add(data, "Network & Devices", "Keyboard", kb.Name + " (" + kb.Status + ")");
            foreach (PointingDevice pd in IndiciumHelper.PointingDevices)
                Add(data, "Network & Devices", "Pointing device", pd.Name +
                    " (" + pd.Manufacturer + ", " + pd.Status + ")");

            foreach (HardwareDiagnosticsHelper.DiagnosticResult r in HardwareDiagnosticsHelper.BatteryHealth())
                Add(data, "Battery & Power", r.TestName,
                    r.StatusText + " - " + r.Metric + " (" + r.Detail + ")");

            return data;
        }

        string BuildTextReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("AIO Tools IT Helpdesk - Hardware Inventory");
            sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            foreach (string group in _groups)
            {
                sb.AppendLine();
                sb.AppendLine("== " + group + " ==");
                foreach (ListViewItem item in _lists[group].Items)
                    sb.AppendLine(item.Text + ": " +
                        (item.SubItems.Count > 1 ? item.SubItems[1].Text : string.Empty));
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
                    MessageBox.Show(this, "Save failed: " + ex.Message, "Hardware",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        void CopyAll()
        {
            try
            {
                Clipboard.SetText(BuildTextReport());
                _status.Text = "Hardware inventory copied to clipboard.";
            }
            catch (Exception ex) { _status.Text = "Clipboard failed: " + ex.Message; }
        }
    }
}
