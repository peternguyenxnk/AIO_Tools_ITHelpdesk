using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Asset inventory, companion export and change diff (Batch C, items 8-9).
    ///
    /// Item 8: a stable asset ID is the SHA-256 of "HOSTNAME|SERIAL" (serial
    /// from Win32_BIOS.SerialNumber, falling back to
    /// Win32_ComputerSystemProduct.IdentifyingNumber - both documented on
    /// Microsoft Learn, Win32_ComputerSystemProduct / Win32_BIOS). Only a
    /// short form is shown in the UI; the raw serial is never needed to
    /// recognise the machine. When firmware exposes no usable serial
    /// (placeholder strings such as "To be filled by O.E.M."), the ID is
    /// honestly labelled hostname-only instead of pretending to be unique.
    /// Editable assigned-user / department fields persist as non-secret JSON
    /// in %APPDATA%\AIO_Tools_ITHelpdesk\asset-profile.json.
    ///
    /// Hardware data reuses the existing deduplicated IndiciumHelper
    /// collectors; security posture reuses CisBenchmarkHelper and
    /// DeviceDriverHelper health alerts; software summary covers OS/runtime
    /// and execution-control state. The full installed-software list is
    /// collected by the Batch G comprehensive report (Section 4); this
    /// summary export says so explicitly instead of embedding it.
    ///
    /// Exports (JSON/CSV) respect the Batch B redaction settings
    /// (ReportRedactionHelper): serials, usernames and IPs are masked when
    /// the corresponding toggle is on, and the redaction state is recorded
    /// in the export. The local snapshot used for diffing
    /// (asset-snapshot.json, same per-user folder) never stores the raw
    /// serial - the asset-ID hash detects a serial change on its own.
    ///
    /// Item 9: Diff() compares a fresh inventory against the stored
    /// snapshot by section (Identity / Hardware / Software / Security /
    /// Network). With no snapshot it reports a baseline, never a fake diff.
    /// Volatile values (free space, charge %) are excluded so the diff shows
    /// real changes, not noise.
    /// </summary>
    internal sealed class AssetProfile {
        [JsonProperty("assignedUser")]
        public string AssignedUser { get; set; } = string.Empty;

        [JsonProperty("department")]
        public string Department { get; set; } = string.Empty;
    }

    internal sealed class AssetInventory {
        [JsonProperty("schemaVersion")]
        public int SchemaVersion { get; set; } = 1;

        [JsonProperty("assetId")]
        public string AssetId { get; set; } = string.Empty;

        [JsonProperty("assetIdShort")]
        public string AssetIdShort { get; set; } = string.Empty;

        // "hostname+serial" or "hostname-only (serial not exposed by firmware)"
        [JsonProperty("assetIdBasis")]
        public string AssetIdBasis { get; set; } = string.Empty;

        [JsonProperty("hostName")]
        public string HostName { get; set; } = string.Empty;

        [JsonProperty("serialPresent")]
        public bool SerialPresent { get; set; }

        // Raw serial only in memory / in an export when redaction allows it.
        // The stored snapshot always masks this field (see SaveSnapshot).
        [JsonProperty("serialNumber")]
        public string SerialNumber { get; set; } = string.Empty;

        [JsonProperty("assignedUser")]
        public string AssignedUser { get; set; } = string.Empty;

        [JsonProperty("department")]
        public string Department { get; set; } = string.Empty;

        [JsonProperty("manufacturer")]
        public string Manufacturer { get; set; } = string.Empty;

        [JsonProperty("model")]
        public string Model { get; set; } = string.Empty;

        [JsonProperty("collectedUtc")]
        public DateTime CollectedUtc { get; set; }

        [JsonProperty("collectedLocal")]
        public string CollectedLocal { get; set; } = string.Empty;

        [JsonProperty("timeZoneId")]
        public string TimeZoneId { get; set; } = string.Empty;

        [JsonProperty("collectorVersion")]
        public string CollectorVersion { get; set; } = string.Empty;

        [JsonProperty("osSummary")]
        public string OsSummary { get; set; } = string.Empty;

        [JsonProperty("cpuSummary")]
        public string CpuSummary { get; set; } = string.Empty;

        [JsonProperty("ramTotalGiB")]
        public double RamTotalGiB { get; set; }

        [JsonProperty("ramModules")]
        public List<string> RamModules { get; set; } = new List<string>();

        [JsonProperty("disks")]
        public List<string> Disks { get; set; } = new List<string>();

        [JsonProperty("volumes")]
        public List<string> Volumes { get; set; } = new List<string>();

        [JsonProperty("gpus")]
        public List<string> Gpus { get; set; } = new List<string>();

        [JsonProperty("boardAndBios")]
        public List<string> BoardAndBios { get; set; } = new List<string>();

        [JsonProperty("networkAdapters")]
        public List<string> NetworkAdapters { get; set; } = new List<string>();

        [JsonProperty("networkAddresses")]
        public List<string> NetworkAddresses { get; set; } = new List<string>();

        [JsonProperty("softwareSummary")]
        public List<string> SoftwareSummary { get; set; } = new List<string>();

        [JsonProperty("installedSoftwareNote")]
        public string InstalledSoftwareNote { get; set; } = string.Empty;

        [JsonProperty("securitySummary")]
        public List<string> SecuritySummary { get; set; } = new List<string>();

        [JsonProperty("redactionSummary")]
        public string RedactionSummary { get; set; } = string.Empty;

        [JsonProperty("warnings")]
        public List<string> Warnings { get; set; } = new List<string>();
    }

    internal sealed class AssetDiffEntry {
        public string Section { get; set; } = string.Empty;
        public string Change { get; set; } = string.Empty; // Added / Removed / Changed / Info
        public string Detail { get; set; } = string.Empty;
    }

    internal sealed class AssetDiff {
        public bool IsBaseline { get; set; }
        public DateTime? PreviousCollectedUtc { get; set; }
        public List<AssetDiffEntry> Entries { get; set; } = new List<AssetDiffEntry>();

        public int ChangeCount
        {
            get
            {
                int n = 0;
                foreach (AssetDiffEntry e in Entries)
                {
                    if (e.Change != "Info") n++;
                }
                return n;
            }
        }
    }

    internal static class AssetInventoryHelper {
        internal const string InstalledSoftwareNoteText =
            "Installed desktop software is collected in the comprehensive HTML " +
            "system report (Batch G, Section 4); this asset summary export does " +
            "not embed the full list, and software diff covers OS, runtime, " +
            "tool version and execution-control state only.";

        internal static string ProfilePath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "asset-profile.json"); }
        }

        internal static string SnapshotPath
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "asset-snapshot.json"); }
        }

        // ---- Editable profile (non-secret, per-user) ----

        internal static AssetProfile LoadProfile()
        {
            try
            {
                if (File.Exists(ProfilePath))
                {
                    string json = File.ReadAllText(ProfilePath, Encoding.UTF8);
                    AssetProfile loaded = JsonConvert.DeserializeObject<AssetProfile>(json);
                    if (loaded != null)
                    {
                        if (loaded.AssignedUser == null) loaded.AssignedUser = string.Empty;
                        if (loaded.Department == null) loaded.Department = string.Empty;
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("AssetInventoryHelper.LoadProfile",
                    "Asset profile could not be read; empty profile used.", ex.GetType().Name);
            }
            return new AssetProfile();
        }

        internal static void SaveProfile(AssetProfile profile)
        {
            if (profile == null) return;
            WriteJsonAtomic(ProfilePath, profile);
        }

        // ---- Collection (call on a background thread; WMI is slow) ----

        internal static AssetInventory Collect(AssetProfile profile, Action<string> progress)
        {
            if (profile == null) profile = LoadProfile();
            AssetInventory inv = new AssetInventory();
            DateTime utcNow = DateTime.UtcNow;
            inv.CollectedUtc = utcNow;
            inv.CollectedLocal = utcNow.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
            try { inv.TimeZoneId = TimeZoneInfo.Local.Id; }
            catch { inv.TimeZoneId = "unknown"; }
            inv.CollectorVersion = Safe(() => Program.GetCurrentVersionTostring(), "unknown");
            inv.HostName = Safe(() => Environment.MachineName, "UNKNOWN-HOST");
            inv.AssignedUser = (profile.AssignedUser ?? string.Empty).Trim();
            inv.Department = (profile.Department ?? string.Empty).Trim();
            inv.InstalledSoftwareNote = InstalledSoftwareNoteText;
            inv.RedactionSummary = ReportRedactionHelper.Load().Describe();

            Report(progress, "Reading machine identity (hostname + serial)...");
            string serial = ReadSerial();
            inv.SerialPresent = !string.IsNullOrEmpty(serial);
            inv.SerialNumber = serial;
            inv.AssetId = ComputeAssetId(inv.HostName, serial);
            inv.AssetIdShort = ShortAssetId(inv.AssetId);
            inv.AssetIdBasis = inv.SerialPresent
                ? "hostname+serial"
                : "hostname-only (serial not exposed by firmware)";
            if (!inv.SerialPresent)
            {
                inv.Warnings.Add("Firmware exposed no usable serial number; asset ID is hostname-only " +
                                 "and will change if the PC is renamed.");
            }
            ReadManufacturerModel(inv);

            Report(progress, "Collecting CPU / RAM / disks (Indicium)...");
            CollectHardware(inv);

            Report(progress, "Collecting network adapters and addresses...");
            CollectNetwork(inv);

            Report(progress, "Collecting software and security posture...");
            CollectSoftwareAndSecurity(inv);

            Report(progress, "Inventory collected.");
            return inv;
        }

        static void CollectHardware(AssetInventory inv)
        {
            try
            {
                List<CPU> cpus = IndiciumHelper.GetCPUs();
                Dictionary<string, int> byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                int cores = 0;
                int logical = 0;
                foreach (CPU cpu in cpus)
                {
                    string name = Clean(cpu.Name);
                    if (name.Length == 0) continue;
                    int count;
                    byName.TryGetValue(name, out count);
                    byName[name] = count + 1;
                    cores += (int)cpu.Cores;
                    logical += (int)cpu.LogicalCpus;
                }
                List<string> parts = new List<string>();
                foreach (KeyValuePair<string, int> pair in byName)
                {
                    parts.Add(pair.Value > 1
                        ? pair.Key + " x" + pair.Value.ToString(CultureInfo.InvariantCulture)
                        : pair.Key);
                }
                inv.CpuSummary = parts.Count == 0
                    ? "Not exposed"
                    : string.Join("; ", parts) + " (" + cores + " cores / " + logical + " logical)";
            }
            catch (Exception ex) { Warn(inv, "CPU collector failed", ex); }

            try
            {
                double totalGiB = 0;
                foreach (RAM ram in IndiciumHelper.GetRAM())
                {
                    double gib = ram.Capacity.Bytes / (1024.0 * 1024.0 * 1024.0);
                    totalGiB += gib;
                    string line = string.Format(CultureInfo.InvariantCulture,
                        "{0} {1:0.0} GiB {2} {3} MHz ({4})",
                        Clean(ram.DeviceLocator), gib, Clean(ram.MemoryType),
                        ram.Speed, Clean(ram.PartNumber)).Trim();
                    AddDistinct(inv.RamModules, line);
                }
                inv.RamTotalGiB = Math.Round(totalGiB, 1);
            }
            catch (Exception ex) { Warn(inv, "RAM collector failed", ex); }

            try
            {
                foreach (Disk disk in IndiciumHelper.GetDisks())
                {
                    double gib = disk.Capacity.Bytes / (1024.0 * 1024.0 * 1024.0);
                    // Disk serial is deliberately not copied here; the machine
                    // serial + asset ID identify the asset, and redaction
                    // settings govern serial display.
                    string line = string.Format(CultureInfo.InvariantCulture,
                        "{0} {1:0.0} GiB ({2}, firmware {3})",
                        Clean(disk.Model), gib, Clean(disk.InterfaceType),
                        Clean(disk.FirmwareRevision)).Trim();
                    AddDistinct(inv.Disks, line);
                }
            }
            catch (Exception ex) { Warn(inv, "Disk collector failed", ex); }

            try
            {
                IndiciumHelper.GetVolumes();
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<Volume> all = new List<Volume>();
                all.AddRange(IndiciumHelper.Volumes);
                all.AddRange(IndiciumHelper.Removables);
                foreach (Volume vol in all)
                {
                    string key = !string.IsNullOrWhiteSpace(vol.DeviceId)
                        ? vol.DeviceId
                        : (Clean(vol.DriveLetter) + "|" + Clean(vol.Label));
                    if (!seen.Add(key)) continue;
                    double gib = vol.Capacity.Bytes / (1024.0 * 1024.0 * 1024.0);
                    // Capacity only: free space changes daily and would make
                    // every diff noisy. Free-space health lives in Hardware.
                    string line = string.Format(CultureInfo.InvariantCulture,
                        "{0} {1} {2:0.0} GiB {3}",
                        Clean(vol.DriveLetter), Clean(vol.Label), gib,
                        Clean(vol.FileSystem)).Trim();
                    AddDistinct(inv.Volumes, line);
                }
            }
            catch (Exception ex) { Warn(inv, "Volume collector failed", ex); }

            try
            {
                foreach (GPU gpu in IndiciumHelper.GetGPUs())
                {
                    string line = (Clean(gpu.Name) + " (driver " + Clean(gpu.DriverVersion) + ")").Trim();
                    AddDistinct(inv.Gpus, line);
                }
            }
            catch (Exception ex) { Warn(inv, "GPU collector failed", ex); }

            try
            {
                foreach (Motherboard board in IndiciumHelper.GetMotherboards())
                {
                    AddDistinct(inv.BoardAndBios,
                        ("Board: " + Clean(board.Manufacturer) + " " + Clean(board.Product)).Trim());
                    AddDistinct(inv.BoardAndBios,
                        ("BIOS: " + Clean(board.BIOSManufacturer) + " " + Clean(board.BIOSVersion)).Trim());
                }
            }
            catch (Exception ex) { Warn(inv, "Motherboard collector failed", ex); }
        }

        static void CollectNetwork(AssetInventory inv)
        {
            try
            {
                IndiciumHelper.GetNetworkAdapters();
                HashSet<string> seenMac = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<NetworkDevice> all = new List<NetworkDevice>();
                all.AddRange(IndiciumHelper.PhysicalAdapters);
                all.AddRange(IndiciumHelper.VirtualAdapters);
                foreach (NetworkDevice nic in all)
                {
                    string mac = Clean(nic.MacAddress);
                    string key = mac.Length > 0 ? mac : Clean(nic.ProductName);
                    if (key.Length == 0 || !seenMac.Add(key)) continue;
                    string line = (Clean(nic.ProductName) +
                                   (mac.Length > 0 ? " [" + mac + "]" : string.Empty) +
                                   " (" + Clean(nic.PhysicalAdapter) + " physical)").Trim();
                    AddDistinct(inv.NetworkAdapters, line);
                }
            }
            catch (Exception ex) { Warn(inv, "Network adapter collector failed", ex); }

            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = nic.GetIPProperties();
                    foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        AddDistinct(inv.NetworkAddresses,
                            nic.Name + ": " + addr.Address.ToString());
                    }
                }
            }
            catch (Exception ex) { Warn(inv, "Network address collector failed", ex); }
        }

        static void CollectSoftwareAndSecurity(AssetInventory inv)
        {
            inv.OsSummary = Safe(() => Utilities.GetWindowsDetails(), Environment.OSVersion.ToString()) +
                            (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (32-bit)");
            AddDistinct(inv.SoftwareSummary, "OS: " + inv.OsSummary);
            AddDistinct(inv.SoftwareSummary,
                ".NET Framework: " + Safe(() => Utilities.GetNETFramework(), Environment.Version.ToString()));
            AddDistinct(inv.SoftwareSummary, "Collector: AIO Tools IT Helpdesk " + inv.CollectorVersion);

            Options opts = OptionsHelper.CurrentOptions ?? new Options();
            int ext = opts.BlockedExtensions != null ? opts.BlockedExtensions.Count : 0;
            int interp = opts.BlockedInterpreters != null ? opts.BlockedInterpreters.Count : 0;
            int lol = opts.BlockedLOLBins != null ? opts.BlockedLOLBins.Count : 0;
            AddDistinct(inv.SoftwareSummary, string.Format(CultureInfo.InvariantCulture,
                "Execution control: {0} extension(s), {1} interpreter(s), {2} LOLBin(s) blocked",
                ext, interp, lol));
            AddDistinct(inv.SecuritySummary, string.Format(CultureInfo.InvariantCulture,
                "Execution control blocks: extensions {0}, interpreters {1}, LOLBins {2}",
                ext, interp, lol));

            // Security exceptions mirror AuditReportGenerator's flags.
            AddFlag(inv, "SmartScreen disabled (exception)", opts.DisableSmartScreen);
            AddFlag(inv, "Automatic Windows Updates disabled (exception)", opts.DisableAutomaticUpdates);
            AddFlag(inv, "System Restore disabled (exception)", opts.DisableSystemRestore);
            AddFlag(inv, "Defender telemetry disabled (exception)", opts.DisableDefenderTelemetry);
            AddFlag(inv, "VBS disabled (exception)", opts.DisableVBS);
            AddFlag(inv, "SMBv1 disabled", opts.DisableSMB1);

            try
            {
                List<CisBenchmarkHelper.CisControl> controls = CisBenchmarkHelper.GetWindows11Controls();
                CisBenchmarkHelper.ProbeAll(controls);
                int pass = 0;
                int applicable = 0;
                foreach (CisBenchmarkHelper.CisControl c in controls)
                {
                    if (c.IsNotApplicable) continue;
                    applicable++;
                    if (c.IsCompliant) pass++;
                }
                AddDistinct(inv.SecuritySummary, string.Format(CultureInfo.InvariantCulture,
                    "CIS Windows 11 controls compliant: {0}/{1} applicable (N/A excluded)",
                    pass, applicable));
                foreach (CisBenchmarkHelper.CisControl c in controls)
                {
                    AddDistinct(inv.SecuritySummary,
                        "CIS " + c.CisId + " " + c.Title + ": " + c.StatusText);
                }
            }
            catch (Exception ex) { Warn(inv, "CIS probe failed", ex); }

            try
            {
                foreach (DeviceDriverHelper.HealthAlertItem item in
                         DeviceDriverHelper.CollectSystemHealthAlerts())
                {
                    if (item.Area == "Antivirus" || item.Area == "Device Manager")
                    {
                        AddDistinct(inv.SecuritySummary,
                            item.Area + " [" + item.Severity + "]: " + item.Summary);
                    }
                }
            }
            catch (Exception ex) { Warn(inv, "Health alert collector failed", ex); }
        }

        static void AddFlag(AssetInventory inv, string label, bool applied)
        {
            AddDistinct(inv.SecuritySummary, label + ": " + (applied ? "YES" : "no"));
        }

        // ---- Identity ----

        internal static string ComputeAssetId(string hostName, string serial)
        {
            string material = (hostName ?? string.Empty).Trim().ToUpperInvariant() + "|" +
                              (string.IsNullOrWhiteSpace(serial)
                                  ? "NO-SERIAL"
                                  : serial.Trim().ToUpperInvariant());
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(material));
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return hex.ToString();
            }
        }

        internal static string ShortAssetId(string assetId)
        {
            if (string.IsNullOrEmpty(assetId) || assetId.Length < 12) return "AST-UNKNOWN";
            return "AST-" + assetId.Substring(0, 6).ToUpperInvariant() + "-" +
                   assetId.Substring(6, 6).ToUpperInvariant();
        }

        static string ReadSerial()
        {
            string serial = QueryWmiString("SELECT SerialNumber FROM Win32_BIOS", "SerialNumber");
            if (!IsUsableSerial(serial))
            {
                serial = QueryWmiString(
                    "SELECT IdentifyingNumber FROM Win32_ComputerSystemProduct", "IdentifyingNumber");
            }
            return IsUsableSerial(serial) ? serial.Trim() : string.Empty;
        }

        static bool IsUsableSerial(string serial)
        {
            if (string.IsNullOrWhiteSpace(serial)) return false;
            string s = serial.Trim();
            string[] placeholders =
            {
                "To be filled by O.E.M.", "Default string", "System Serial Number",
                "None", "N/A", "Not Applicable", "0123456789", "00000000",
                "Serial Number", "Unknown"
            };
            foreach (string p in placeholders)
            {
                if (string.Equals(s, p, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return s.Length >= 3;
        }

        static void ReadManufacturerModel(AssetInventory inv)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                           "SELECT Manufacturer, Model FROM Win32_ComputerSystem"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            inv.Manufacturer = Clean(Convert.ToString(mo.Properties["Manufacturer"].Value));
                            inv.Model = Clean(Convert.ToString(mo.Properties["Model"].Value));
                        }
                        break;
                    }
                }
            }
            catch (Exception ex) { Warn(inv, "Manufacturer/model query failed", ex); }
        }

        static string QueryWmiString(string query, string property)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        using (mo)
                        {
                            object value = mo.Properties[property].Value;
                            return value != null ? Convert.ToString(value) : string.Empty;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("AssetInventoryHelper.QueryWmiString",
                    "WMI identity query failed; treating value as not exposed.", ex.GetType().Name);
            }
            return string.Empty;
        }

        // ---- Snapshot + diff (item 9) ----

        internal static AssetInventory LoadSnapshot()
        {
            try
            {
                if (!File.Exists(SnapshotPath)) return null;
                string json = File.ReadAllText(SnapshotPath, Encoding.UTF8);
                AssetInventory loaded = JsonConvert.DeserializeObject<AssetInventory>(json);
                if (loaded == null) return null;
                EnsureLists(loaded);
                return loaded;
            }
            catch (Exception ex)
            {
                Logger.LogError("AssetInventoryHelper.LoadSnapshot",
                    "Asset snapshot could not be read; next compare is a baseline.", ex.GetType().Name);
                return null;
            }
        }

        internal static void SaveSnapshot(AssetInventory inventory)
        {
            if (inventory == null) return;
            AssetInventory copy = Clone(inventory);
            // The snapshot is a local diff baseline, not an export: never keep
            // the raw serial on disk. The asset-ID hash already changes when
            // the serial changes, so diffing loses nothing.
            copy.SerialNumber = copy.SerialPresent ? "[stored as asset-ID hash only]" : string.Empty;
            WriteJsonAtomic(SnapshotPath, copy);
        }

        internal static AssetDiff Diff(AssetInventory previous, AssetInventory current)
        {
            AssetDiff diff = new AssetDiff();
            if (current == null)
            {
                diff.IsBaseline = true;
                diff.Entries.Add(new AssetDiffEntry
                {
                    Section = "Identity", Change = "Info",
                    Detail = "No current inventory collected yet."
                });
                return diff;
            }
            if (previous == null)
            {
                diff.IsBaseline = true;
                diff.Entries.Add(new AssetDiffEntry
                {
                    Section = "Identity", Change = "Info",
                    Detail = "Baseline established for " + current.AssetIdShort +
                             " - no previous snapshot exists yet, so there is nothing to diff. " +
                             "Save this inventory as the baseline snapshot; the next collect will show changes."
                });
                diff.Entries.Add(new AssetDiffEntry
                {
                    Section = "Software", Change = "Info", Detail = InstalledSoftwareNoteText
                });
                return diff;
            }

            diff.PreviousCollectedUtc = previous.CollectedUtc;
            CompareValue(diff, "Identity", "Asset ID", previous.AssetIdShort, current.AssetIdShort);
            CompareValue(diff, "Identity", "Hostname", previous.HostName, current.HostName);
            CompareValue(diff, "Identity", "Assigned user", previous.AssignedUser, current.AssignedUser);
            CompareValue(diff, "Identity", "Department", previous.Department, current.Department);
            CompareValue(diff, "Identity", "Manufacturer / model",
                (previous.Manufacturer + " " + previous.Model).Trim(),
                (current.Manufacturer + " " + current.Model).Trim());

            CompareValue(diff, "Hardware", "CPU", previous.CpuSummary, current.CpuSummary);
            CompareValue(diff, "Hardware", "RAM total (GiB)",
                previous.RamTotalGiB.ToString("0.0", CultureInfo.InvariantCulture),
                current.RamTotalGiB.ToString("0.0", CultureInfo.InvariantCulture));
            CompareSet(diff, "Hardware", "RAM module", previous.RamModules, current.RamModules);
            CompareSet(diff, "Hardware", "Disk", previous.Disks, current.Disks);
            CompareSet(diff, "Hardware", "Volume", previous.Volumes, current.Volumes);
            CompareSet(diff, "Hardware", "GPU", previous.Gpus, current.Gpus);
            CompareSet(diff, "Hardware", "Board/BIOS", previous.BoardAndBios, current.BoardAndBios);

            CompareSet(diff, "Software", "Software", previous.SoftwareSummary, current.SoftwareSummary);
            diff.Entries.Add(new AssetDiffEntry
            {
                Section = "Software", Change = "Info", Detail = InstalledSoftwareNoteText
            });

            CompareSet(diff, "Security", "Security posture",
                previous.SecuritySummary, current.SecuritySummary);

            CompareSet(diff, "Network", "Adapter", previous.NetworkAdapters, current.NetworkAdapters);
            CompareSet(diff, "Network", "Address", previous.NetworkAddresses, current.NetworkAddresses);

            if (diff.ChangeCount == 0)
            {
                diff.Entries.Add(new AssetDiffEntry
                {
                    Section = "Identity", Change = "Info",
                    Detail = "No changes since the previous snapshot (" +
                             previous.CollectedUtc.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture) + ")."
                });
            }
            return diff;
        }

        static void CompareValue(AssetDiff diff, string section, string label,
                                 string before, string after)
        {
            string b = before ?? string.Empty;
            string a = after ?? string.Empty;
            if (string.Equals(b, a, StringComparison.OrdinalIgnoreCase)) return;
            diff.Entries.Add(new AssetDiffEntry
            {
                Section = section,
                Change = "Changed",
                Detail = label + ": '" + (b.Length == 0 ? "(empty)" : b) +
                         "' -> '" + (a.Length == 0 ? "(empty)" : a) + "'"
            });
        }

        static void CompareSet(AssetDiff diff, string section, string label,
                               List<string> before, List<string> after)
        {
            HashSet<string> oldSet = new HashSet<string>(
                before ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            HashSet<string> newSet = new HashSet<string>(
                after ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (string item in newSet)
            {
                if (!oldSet.Contains(item))
                {
                    diff.Entries.Add(new AssetDiffEntry
                    {
                        Section = section, Change = "Added", Detail = label + ": " + item
                    });
                }
            }
            foreach (string item in oldSet)
            {
                if (!newSet.Contains(item))
                {
                    diff.Entries.Add(new AssetDiffEntry
                    {
                        Section = section, Change = "Removed", Detail = label + ": " + item
                    });
                }
            }
        }

        // ---- Redaction-aware export (item 8) ----

        internal static AssetInventory RedactedCopy(AssetInventory inventory, ReportRedactionOptions options)
        {
            AssetInventory copy = Clone(inventory);
            if (options == null) options = new ReportRedactionOptions();
            copy.RedactionSummary = options.Describe();
            if (options.MaskSerials && copy.SerialPresent)
            {
                copy.SerialNumber = "[serial redacted]";
            }
            if (options.MaskUsernames && copy.AssignedUser.Length > 0)
            {
                copy.AssignedUser = "[user redacted]";
            }
            return copy;
        }

        internal static string BuildJsonExport(AssetInventory inventory)
        {
            ReportRedactionOptions options = ReportRedactionHelper.Load();
            AssetInventory copy = RedactedCopy(inventory, options);
            string json = JsonConvert.SerializeObject(copy, Formatting.Indented);
            // Final sweep, same as the HTML report: covers IPs/usernames
            // embedded inside summary strings.
            return ReportRedactionHelper.Redact(json, options);
        }

        internal static string BuildCsvExport(AssetInventory inventory)
        {
            ReportRedactionOptions options = ReportRedactionHelper.Load();
            AssetInventory inv = RedactedCopy(inventory, options);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("section,item,value");
            Row(sb, "Identity", "Asset ID (short)", inv.AssetIdShort);
            Row(sb, "Identity", "Asset ID (SHA-256)", inv.AssetId);
            Row(sb, "Identity", "Asset ID basis", inv.AssetIdBasis);
            Row(sb, "Identity", "Hostname", inv.HostName);
            Row(sb, "Identity", "Serial present", inv.SerialPresent ? "yes" : "no");
            Row(sb, "Identity", "Serial number", inv.SerialNumber);
            Row(sb, "Identity", "Assigned user", inv.AssignedUser);
            Row(sb, "Identity", "Department", inv.Department);
            Row(sb, "Identity", "Manufacturer", inv.Manufacturer);
            Row(sb, "Identity", "Model", inv.Model);
            Row(sb, "Meta", "Collected (UTC)",
                inv.CollectedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            Row(sb, "Meta", "Collected (local)", inv.CollectedLocal);
            Row(sb, "Meta", "Time zone", inv.TimeZoneId);
            Row(sb, "Meta", "Collector version", inv.CollectorVersion);
            Row(sb, "Meta", "Redaction", inv.RedactionSummary);
            Row(sb, "Hardware", "CPU", inv.CpuSummary);
            Row(sb, "Hardware", "RAM total (GiB)",
                inv.RamTotalGiB.ToString("0.0", CultureInfo.InvariantCulture));
            Rows(sb, "Hardware", "RAM module", inv.RamModules);
            Rows(sb, "Hardware", "Disk", inv.Disks);
            Rows(sb, "Hardware", "Volume", inv.Volumes);
            Rows(sb, "Hardware", "GPU", inv.Gpus);
            Rows(sb, "Hardware", "Board/BIOS", inv.BoardAndBios);
            Rows(sb, "Network", "Adapter", inv.NetworkAdapters);
            Rows(sb, "Network", "Address", inv.NetworkAddresses);
            Rows(sb, "Software", "Summary", inv.SoftwareSummary);
            Row(sb, "Software", "Installed software note", inv.InstalledSoftwareNote);
            Rows(sb, "Security", "Posture", inv.SecuritySummary);
            Rows(sb, "Meta", "Warning", inv.Warnings);
            return ReportRedactionHelper.Redact(sb.ToString(), options);
        }

        internal static string BuildDiffTextExport(AssetInventory current, AssetDiff diff)
        {
            ReportRedactionOptions options = ReportRedactionHelper.Load();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("AIO Tools IT Helpdesk - asset change diff");
            if (current != null)
            {
                sb.AppendLine("Asset: " + current.AssetIdShort + " (" + current.HostName + ")");
                sb.AppendLine("Collected (UTC): " +
                    current.CollectedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            }
            if (diff != null && diff.PreviousCollectedUtc.HasValue)
            {
                sb.AppendLine("Previous snapshot (UTC): " +
                    diff.PreviousCollectedUtc.Value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            }
            sb.AppendLine("Redaction: " + options.Describe());
            sb.AppendLine();
            if (diff == null || diff.Entries.Count == 0)
            {
                sb.AppendLine("No diff available.");
            }
            else
            {
                foreach (AssetDiffEntry e in diff.Entries)
                {
                    sb.AppendLine("[" + e.Section + "] " + e.Change + ": " + e.Detail);
                }
            }
            string text = sb.ToString();
            if (options.MaskUsernames)
            {
                // The assigned-user change line carries names that may differ
                // from Environment.UserName, so the generic sweep would miss
                // them; mask that line explicitly.
                text = Regex.Replace(text,
                    @"(?m)^(\[Identity\] Changed: Assigned user:).*$",
                    "$1 '[user redacted]' -> '[user redacted]'");
            }
            return ReportRedactionHelper.Redact(text, options);
        }

        static void Row(StringBuilder sb, string section, string item, string value)
        {
            sb.AppendLine(CsvEscape(section) + "," + CsvEscape(item) + "," + CsvEscape(value));
        }

        static void Rows(StringBuilder sb, string section, string item, List<string> values)
        {
            if (values == null) return;
            foreach (string value in values) Row(sb, section, item, value);
        }

        internal static string CsvEscape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string v = value.Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ");
            // Spreadsheet formula injection: a cell starting with = + - @
            // (or tab/CR before them) executes as a formula in Excel/Sheets.
            // Prefix with an apostrophe so it stays inert text.
            string trimmed = v.TrimStart(' ', '\t');
            if (trimmed.Length > 0 && "=+-@".IndexOf(trimmed[0]) >= 0)
                v = "'" + v;
            return v.IndexOfAny(new[] { ',', '"', ';' }) >= 0 ? "\"" + v + "\"" : v;
        }

        // ---- Plumbing ----

        internal static AssetInventory Clone(AssetInventory inventory)
        {
            if (inventory == null) return new AssetInventory();
            string json = JsonConvert.SerializeObject(inventory);
            AssetInventory copy = JsonConvert.DeserializeObject<AssetInventory>(json);
            if (copy == null) copy = new AssetInventory();
            EnsureLists(copy);
            return copy;
        }

        static void EnsureLists(AssetInventory inv)
        {
            if (inv.RamModules == null) inv.RamModules = new List<string>();
            if (inv.Disks == null) inv.Disks = new List<string>();
            if (inv.Volumes == null) inv.Volumes = new List<string>();
            if (inv.Gpus == null) inv.Gpus = new List<string>();
            if (inv.BoardAndBios == null) inv.BoardAndBios = new List<string>();
            if (inv.NetworkAdapters == null) inv.NetworkAdapters = new List<string>();
            if (inv.NetworkAddresses == null) inv.NetworkAddresses = new List<string>();
            if (inv.SoftwareSummary == null) inv.SoftwareSummary = new List<string>();
            if (inv.SecuritySummary == null) inv.SecuritySummary = new List<string>();
            if (inv.Warnings == null) inv.Warnings = new List<string>();
            if (inv.SerialNumber == null) inv.SerialNumber = string.Empty;
            if (inv.AssignedUser == null) inv.AssignedUser = string.Empty;
            if (inv.Department == null) inv.Department = string.Empty;
        }

        static void WriteJsonAtomic(string path, object value)
        {
            Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
            string json = JsonConvert.SerializeObject(value, Formatting.Indented);
            string tempFile = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(json);
                using (FileStream fs = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write,
                           FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(path)) File.Replace(tempFile, path, null);
                else File.Move(tempFile, path);
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }

        static void AddDistinct(List<string> list, string value)
        {
            string v = (value ?? string.Empty).Trim();
            if (v.Length == 0) return;
            foreach (string existing in list)
            {
                if (string.Equals(existing, v, StringComparison.OrdinalIgnoreCase)) return;
            }
            list.Add(v);
        }

        static string Clean(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        static string Safe(Func<string> getter, string fallback)
        {
            try
            {
                string v = getter();
                return string.IsNullOrWhiteSpace(v) ? fallback : v.Trim();
            }
            catch { return fallback; }
        }

        static void Warn(AssetInventory inv, string label, Exception ex)
        {
            inv.Warnings.Add(label + " (" + ex.GetType().Name + "); that section may be incomplete.");
            Logger.LogError("AssetInventoryHelper.Collect", label + ".", ex.GetType().Name);
        }

        static void Report(Action<string> progress, string message)
        {
            if (progress == null) return;
            try { progress(message); }
            catch { }
        }
    }
}
