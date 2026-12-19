using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace Optimizer {
    /// <summary>
    /// Before/after state snapshots + diff (read-only capture, v1).
    ///
    /// A snapshot is a bounded JSON document in the per-user app-data
    /// folder (%APPDATA%\AIO_Tools_ITHelpdesk\snapshots) holding key/value
    /// state grouped by category: health score inputs, curated services,
    /// startup entries, installed apps (name+version), disk free space,
    /// network configuration and toggle states read through the existing
    /// ToggleStateReader. No secrets, keys or file contents are stored.
    /// There is deliberately no restore/apply in v1: compare only.
    /// </summary>
    internal static class SnapshotDiffHelper {
        internal sealed class Snapshot {
            public string Name { get; set; }
            public string CreatedLocal { get; set; }
            public string AppVersion { get; set; }
            // category -> key -> value
            public Dictionary<string, Dictionary<string, string>> Groups { get; set; }

            public Snapshot()
            {
                Name = string.Empty;
                CreatedLocal = string.Empty;
                AppVersion = string.Empty;
                Groups = new Dictionary<string, Dictionary<string, string>>();
            }
        }

        internal sealed class DiffLine {
            public string Category;
            public string Key;
            public string Kind;      // Added / Removed / Changed
            public string Before;
            public string After;
        }

        const int MaxSnapshots = 50;
        const long MaxSnapshotBytes = 2 * 1024 * 1024;

        static readonly string[] CuratedServices =
        {
            "wuauserv", "BITS", "WinDefend", "wscsvc", "EventLog", "Dhcp",
            "Dnscache", "LanmanWorkstation", "LanmanServer", "Spooler",
            "TermService", "WinRM", "BITS", "CryptSvc", "TrustedInstaller",
            "WSearch", "SysMain", "DiagTrack", "RemoteRegistry", "SSDPSRV"
        };

        internal static string SnapshotFolder
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "snapshots"); }
        }

        // ---------------------------------------------------------- capture

        internal static Snapshot Capture(string name, CancellationToken token,
            Action<string> progress)
        {
            Snapshot snap = new Snapshot
            {
                Name = string.IsNullOrWhiteSpace(name)
                    ? DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                    : name.Trim(),
                CreatedLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture),
                AppVersion = Program.GetCurrentVersionTostring()
            };

            Report(progress, "Capturing health...");
            token.ThrowIfCancellationRequested();
            Dictionary<string, string> health = Group(snap, "Health");
            try
            {
                OverviewHealthHelper.OverviewSnapshot s = OverviewHealthHelper.Collect();
                health["Health score"] = s.Score + "/100";
                health["OS"] = (s.OsCaption + " " + s.OsDetail).Trim();
                health["Driver problems"] =
                    s.DriverProbeOk ? s.DriverProblemCount.ToString(CultureInfo.InvariantCulture) : "N/A";
                health["Unexpected shutdowns (30d)"] = s.ShutdownHistoryAvailable
                    ? s.UnexpectedShutdowns30d.ToString(CultureInfo.InvariantCulture) : "N/A";
                health["Disk health"] = s.SmartFailurePredicted ? "SMART failure predicted"
                    : s.DiskHealthStatus == 0 ? "Healthy"
                    : s.DiskHealthStatus == 1 ? "Warning"
                    : s.DiskHealthStatus == 2 ? "Unhealthy" : "N/A";
            }
            catch { health["Health score"] = "N/A"; }

            Report(progress, "Capturing services...");
            token.ThrowIfCancellationRequested();
            Dictionary<string, string> services = Group(snap, "Services");
            HashSet<string> seenSvc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string svc in CuratedServices)
            {
                if (!seenSvc.Add(svc)) continue;
                services[svc] = DiagnosticBundleHelper.ServiceState(svc);
            }

            Report(progress, "Capturing startup entries...");
            token.ThrowIfCancellationRequested();
            Dictionary<string, string> startup = Group(snap, "Startup");
            try
            {
                foreach (StartupItem item in StartupHelper.GetStartupItems())
                {
                    string key = (item.Name ?? string.Empty).Trim();
                    if (key.Length == 0) continue;
                    string value = (item.Enabled ? "Enabled" : "Disabled") +
                        " | " + item.RegistryLocation;
                    // Duplicate names from different locations: keep both.
                    if (startup.ContainsKey(key)) key = key + " (" + item.RegistryLocation + ")";
                    startup[key] = value;
                }
            }
            catch { startup["(unavailable)"] = "N/A"; }

            Report(progress, "Capturing installed apps...");
            token.ThrowIfCancellationRequested();
            Dictionary<string, string> apps = Group(snap, "Installed apps");
            try
            {
                foreach (InstalledSoftware app in
                    SoftwareInventoryHelper.GetInstalledSoftware(false))
                {
                    string key = (app.Name ?? string.Empty).Trim();
                    if (key.Length == 0) continue;
                    if (!apps.ContainsKey(key))
                        apps[key] = string.IsNullOrWhiteSpace(app.Version)
                            ? "(no version)" : app.Version.Trim();
                }
            }
            catch { apps["(unavailable)"] = "N/A"; }

            Report(progress, "Capturing disks and network...");
            token.ThrowIfCancellationRequested();
            Dictionary<string, string> disks = Group(snap, "Disks");
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!drive.IsReady) continue;
                        if (drive.DriveType != DriveType.Fixed &&
                            drive.DriveType != DriveType.Removable) continue;
                        disks[drive.Name] = "free " + Gb(drive.AvailableFreeSpace) +
                            " of " + Gb(drive.TotalSize);
                    }
                    catch { }
                }
            }
            catch { disks["(unavailable)"] = "N/A"; }

            Dictionary<string, string> network = Group(snap, "Network");
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    List<string> parts = new List<string>();
                    IPInterfaceProperties props = nic.GetIPProperties();
                    foreach (UnicastIPAddressInformation ip in props.UnicastAddresses)
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                            parts.Add("IP " + ip.Address);
                    foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
                        parts.Add("GW " + gw.Address);
                    foreach (System.Net.IPAddress dns in props.DnsAddresses)
                        parts.Add("DNS " + dns);
                    network[nic.Name] = parts.Count > 0
                        ? string.Join(", ", parts.ToArray()) : "up, no IPv4";
                }
            }
            catch { network["(unavailable)"] = "N/A"; }

            Report(progress, "Capturing toggle states...");
            token.ThrowIfCancellationRequested();
            Dictionary<string, string> toggles = Group(snap, "Toggles");
            try
            {
                foreach (ToggleDefinition def in ToggleCatalog.All)
                {
                    if (def.GuidanceOnly) continue;
                    try
                    {
                        ToggleReading reading = ToggleStateReader.Read(def);
                        toggles[def.Id] = reading.State.ToString();
                    }
                    catch { toggles[def.Id] = "N/A"; }
                }
            }
            catch { toggles["(unavailable)"] = "N/A"; }

            return snap;
        }

        static Dictionary<string, string> Group(Snapshot snap, string category)
        {
            Dictionary<string, string> group;
            if (!snap.Groups.TryGetValue(category, out group))
            {
                group = new Dictionary<string, string>();
                snap.Groups[category] = group;
            }
            return group;
        }

        static void Report(Action<string> progress, string text)
        {
            if (progress != null) progress(text);
        }

        static string Gb(long bytes)
        {
            return (bytes / 1073741824.0).ToString("0.0",
                CultureInfo.InvariantCulture) + " GB";
        }

        // ---------------------------------------------------------- storage

        internal sealed class SnapshotFile {
            public string Path;
            public string Name;
            public string CreatedLocal;
            public long SizeBytes;
        }

        internal static List<SnapshotFile> List()
        {
            List<SnapshotFile> list = new List<SnapshotFile>();
            try
            {
                if (!Directory.Exists(SnapshotFolder)) return list;
                foreach (string path in Directory.GetFiles(SnapshotFolder, "*.json"))
                {
                    SnapshotFile f = new SnapshotFile { Path = path };
                    try
                    {
                        f.SizeBytes = new FileInfo(path).Length;
                        Snapshot snap = Load(path);
                        f.Name = snap != null ? snap.Name : Path.GetFileNameWithoutExtension(path);
                        f.CreatedLocal = snap != null ? snap.CreatedLocal : string.Empty;
                    }
                    catch
                    {
                        f.Name = Path.GetFileNameWithoutExtension(path);
                        f.CreatedLocal = string.Empty;
                    }
                    list.Add(f);
                }
            }
            catch { }
            list.Sort((x, y) => string.Compare(y.CreatedLocal, x.CreatedLocal,
                StringComparison.Ordinal));
            return list;
        }

        internal static string Save(Snapshot snap, out string error)
        {
            error = string.Empty;
            try
            {
                Directory.CreateDirectory(SnapshotFolder);
                if (List().Count >= MaxSnapshots)
                {
                    error = "Snapshot limit reached (" + MaxSnapshots +
                        "). Delete an old snapshot first.";
                    return null;
                }
                string safe = SafeFileName(snap.Name);
                string path = Path.Combine(SnapshotFolder,
                    DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
                    "-" + safe + ".json");
                string json = JsonConvert.SerializeObject(snap, Formatting.Indented);
                if (Encoding.UTF8.GetByteCount(json) > MaxSnapshotBytes)
                {
                    error = "Snapshot is unexpectedly large and was not saved.";
                    return null;
                }
                File.WriteAllText(path, json, new UTF8Encoding(false));
                AuditChainHelper.Append("SnapshotCaptured",
                    "State snapshot captured: " + snap.Name);
                return path;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return null;
            }
        }

        internal static Snapshot Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                if (new FileInfo(path).Length > MaxSnapshotBytes) return null;
                Snapshot snap = JsonConvert.DeserializeObject<Snapshot>(
                    File.ReadAllText(path, Encoding.UTF8));
                if (snap != null && snap.Groups == null)
                    snap.Groups = new Dictionary<string, Dictionary<string, string>>();
                return snap;
            }
            catch { return null; }
        }

        internal static bool Delete(string path, out string error)
        {
            error = string.Empty;
            try
            {
                string full = Path.GetFullPath(path);
                string folder = Path.GetFullPath(SnapshotFolder);
                if (!full.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                {
                    error = "Refusing to delete outside the snapshot folder.";
                    return false;
                }
                File.Delete(full);
                AuditChainHelper.Append("SnapshotDeleted", "State snapshot deleted.");
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        static string SafeFileName(string name)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in name ?? string.Empty)
                b.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '-');
            string safe = b.ToString().Trim('-');
            if (safe.Length == 0) safe = "snapshot";
            return safe.Length > 60 ? safe.Substring(0, 60) : safe;
        }

        // ---------------------------------------------------------- diff

        internal static List<DiffLine> Diff(Snapshot before, Snapshot after)
        {
            List<DiffLine> lines = new List<DiffLine>();
            if (before == null || after == null) return lines;
            HashSet<string> categories = new HashSet<string>();
            foreach (string c in before.Groups.Keys) categories.Add(c);
            foreach (string c in after.Groups.Keys) categories.Add(c);
            List<string> sortedCats = new List<string>(categories);
            sortedCats.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string category in sortedCats)
            {
                Dictionary<string, string> bGroup, aGroup;
                before.Groups.TryGetValue(category, out bGroup);
                after.Groups.TryGetValue(category, out aGroup);
                HashSet<string> keys = new HashSet<string>();
                if (bGroup != null) foreach (string k in bGroup.Keys) keys.Add(k);
                if (aGroup != null) foreach (string k in aGroup.Keys) keys.Add(k);
                List<string> sortedKeys = new List<string>(keys);
                sortedKeys.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string key in sortedKeys)
                {
                    string bv = null, av = null;
                    if (bGroup != null) bGroup.TryGetValue(key, out bv);
                    if (aGroup != null) aGroup.TryGetValue(key, out av);
                    if (bv == null && av != null)
                        lines.Add(new DiffLine { Category = category, Key = key,
                            Kind = "Added", Before = "-", After = av });
                    else if (bv != null && av == null)
                        lines.Add(new DiffLine { Category = category, Key = key,
                            Kind = "Removed", Before = bv, After = "-" });
                    else if (!string.Equals(bv, av, StringComparison.Ordinal))
                        lines.Add(new DiffLine { Category = category, Key = key,
                            Kind = "Changed", Before = bv, After = av });
                }
            }
            return lines;
        }

        internal static string DiffText(Snapshot before, Snapshot after,
            List<DiffLine> lines)
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("SNAPSHOT DIFF");
            b.AppendLine("Before: " + before.Name + " (" + before.CreatedLocal + ")");
            b.AppendLine("After:  " + after.Name + " (" + after.CreatedLocal + ")");
            b.AppendLine("Differences: " + lines.Count);
            string category = null;
            foreach (DiffLine line in lines)
            {
                if (line.Category != category)
                {
                    category = line.Category;
                    b.AppendLine();
                    b.AppendLine("== " + category + " ==");
                }
                b.AppendLine("[" + line.Kind + "] " + line.Key + ": " +
                    line.Before + "  ->  " + line.After);
            }
            if (lines.Count == 0)
                b.AppendLine("No differences in captured state.");
            return b.ToString();
        }

        internal static string DiffHtml(Snapshot before, Snapshot after,
            List<DiffLine> lines)
        {
            StringBuilder b = new StringBuilder();
            b.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\">" +
                "<title>Snapshot diff</title><style>" +
                "body{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#1a1a1a}" +
                "table{border-collapse:collapse;width:100%}" +
                "td,th{border:1px solid #ccc;padding:6px;text-align:left;font-size:13px}" +
                "</style></head><body>");
            b.Append("<h1>Snapshot diff</h1><p>Before: " +
                DiagnosticBundleHelper.Escape(before.Name + " (" + before.CreatedLocal + ")") +
                "<br>After: " +
                DiagnosticBundleHelper.Escape(after.Name + " (" + after.CreatedLocal + ")") +
                "<br>Differences: " + lines.Count + "</p>");
            b.Append("<table><tr><th>Category</th><th>Change</th><th>Item</th>" +
                "<th>Before</th><th>After</th></tr>");
            foreach (DiffLine line in lines)
            {
                b.Append("<tr><td>").Append(DiagnosticBundleHelper.Escape(line.Category))
                    .Append("</td><td>").Append(DiagnosticBundleHelper.Escape(line.Kind))
                    .Append("</td><td>").Append(DiagnosticBundleHelper.Escape(line.Key))
                    .Append("</td><td>").Append(DiagnosticBundleHelper.Escape(line.Before))
                    .Append("</td><td>").Append(DiagnosticBundleHelper.Escape(line.After))
                    .Append("</td></tr>");
            }
            b.Append("</table></body></html>");
            return b.ToString();
        }
    }
}
