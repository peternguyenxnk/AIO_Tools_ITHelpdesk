using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// CMDB export: one flat asset record for import into a CMDB / asset
    /// register, as CSV (header row + one data row, same column names) or
    /// JSON (one object). schemaVersion versions the field set; new fields
    /// may be added, existing names keep their meaning.
    ///
    /// Data reuses the existing collectors only: AssetInventoryHelper
    /// (identity, hardware, network), SystemReportCollectors (security
    /// posture, installed software, hotfixes). Nothing is invented: a value
    /// a collector cannot expose is "N/A" in CSV, null (numbers/booleans)
    /// or "N/A" (text) in JSON, and the reason lands in warnings.
    ///
    /// Redaction follows the report privacy settings
    /// (ReportRedactionHelper), exactly like the asset inventory export:
    /// with the privacy-first defaults the serial, hostname, IPs and MACs
    /// are masked and assetIdShort stays the stable key; untick the
    /// Privacy toggles for a full internal CMDB import. The redaction
    /// state is recorded in the record. No secrets are collected: no
    /// BitLocker recovery keys, no passwords, no Wi-Fi keys.
    /// </summary>
    internal static class CmdbExportHelper {
        internal const int SchemaVersion = 1;
        internal const int SoftwareListCap = 300;
        internal const string NotAvailable = "N/A";

        internal sealed class CmdbSoftwareEntry {
            [JsonProperty("name")] public string Name { get; set; }
            [JsonProperty("version")] public string Version { get; set; }
            [JsonProperty("publisher")] public string Publisher { get; set; }
        }

        internal sealed class CmdbRecord {
            [JsonProperty("schemaVersion")] public int SchemaVersionValue { get; set; }
            [JsonProperty("collectedAtUtc")] public string CollectedAtUtc { get; set; }
            [JsonProperty("appVersion")] public string AppVersion { get; set; }
            [JsonProperty("assetId")] public string AssetId { get; set; }
            [JsonProperty("assetIdShort")] public string AssetIdShort { get; set; }
            [JsonProperty("hostname")] public string Hostname { get; set; }
            [JsonProperty("serialNumber")] public string SerialNumber { get; set; }
            [JsonProperty("manufacturer")] public string Manufacturer { get; set; }
            [JsonProperty("model")] public string Model { get; set; }
            [JsonProperty("assignedUser")] public string AssignedUser { get; set; }
            [JsonProperty("department")] public string Department { get; set; }
            [JsonProperty("osName")] public string OsName { get; set; }
            [JsonProperty("osBuild")] public string OsBuild { get; set; }
            [JsonProperty("osArchitecture")] public string OsArchitecture { get; set; }
            [JsonProperty("cpu")] public string Cpu { get; set; }
            [JsonProperty("ramTotalGiB")] public double? RamTotalGiB { get; set; }
            [JsonProperty("ramModules")] public List<string> RamModules { get; set; }
            [JsonProperty("disks")] public List<string> Disks { get; set; }
            [JsonProperty("volumes")] public List<string> Volumes { get; set; }
            [JsonProperty("networkAdapters")] public List<string> NetworkAdapters { get; set; }
            [JsonProperty("ipAddresses")] public List<string> IpAddresses { get; set; }
            [JsonProperty("antivirus")] public string Antivirus { get; set; }
            [JsonProperty("antivirusPresent")] public bool? AntivirusPresent { get; set; }
            [JsonProperty("defenderRealTimeProtection")] public bool? DefenderRealTimeProtection { get; set; }
            [JsonProperty("bitLockerProtected")] public bool? BitLockerProtected { get; set; }
            [JsonProperty("bitLockerVolumes")] public List<string> BitLockerVolumes { get; set; }
            [JsonProperty("firewallAllProfilesOn")] public bool? FirewallAllProfilesOn { get; set; }
            [JsonProperty("firewallProfiles")] public List<string> FirewallProfiles { get; set; }
            [JsonProperty("secureBoot")] public bool? SecureBoot { get; set; }
            [JsonProperty("tpm")] public string Tpm { get; set; }
            [JsonProperty("lastPatchInstalledOn")] public string LastPatchInstalledOn { get; set; }
            [JsonProperty("patchAgeDays")] public int? PatchAgeDays { get; set; }
            [JsonProperty("hotfixCount")] public int? HotfixCount { get; set; }
            [JsonProperty("installedSoftwareCount")] public int? InstalledSoftwareCount { get; set; }
            [JsonProperty("installedSoftwareSummary")] public string InstalledSoftwareSummary { get; set; }
            // JSON only: the capped name/version/publisher list. The CSV
            // keeps count + summary so one row stays importable; the full
            // list is also in the ISO HTML report (software section).
            [JsonProperty("installedSoftware")] public List<CmdbSoftwareEntry> InstalledSoftware { get; set; }
            [JsonProperty("installedSoftwareTruncated")] public bool InstalledSoftwareTruncated { get; set; }
            [JsonProperty("redactionSummary")] public string RedactionSummary { get; set; }
            [JsonProperty("warnings")] public List<string> Warnings { get; set; }
        }

        internal sealed class CmdbExportResult {
            public string FilePath { get; set; }
            public bool Json { get; set; }
            public string AssetIdShort { get; set; }
            public string RedactionSummary { get; set; }
        }

        internal static Task<CmdbExportResult> BuildAndSaveAsync(
            string outputPath, bool json, Action<string> progress)
        {
            return Task.Run(() => BuildAndSave(outputPath, json, progress));
        }

        static CmdbExportResult BuildAndSave(
            string outputPath, bool json, Action<string> progress)
        {
            Report(progress, "Collecting asset inventory...");
            AssetInventory asset = AssetInventoryHelper.Collect(null, progress);
            ReportRedactionOptions redaction = ReportRedactionHelper.Load();
            CmdbRecord record = BuildRecord(asset, redaction, progress);

            string content = json ? BuildJson(record) : BuildCsv(record);
            // Final sweep, same as the other exports: masks IPs, MACs,
            // hostname and usernames embedded inside summary strings.
            content = ReportRedactionHelper.Redact(content, redaction);

            Report(progress, "Writing CMDB " + (json ? "JSON" : "CSV") + "...");
            string dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = outputPath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                // BOM for CSV so Excel reads Vietnamese/Chinese text
                // correctly; plain UTF-8 for JSON importers.
                File.WriteAllText(tmp, content, new UTF8Encoding(!json));
                if (File.Exists(outputPath)) File.Delete(outputPath);
                File.Move(tmp, outputPath);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }

            return new CmdbExportResult {
                FilePath = outputPath,
                Json = json,
                AssetIdShort = record.AssetIdShort,
                RedactionSummary = record.RedactionSummary
            };
        }

        internal static CmdbRecord BuildRecord(
            AssetInventory asset, ReportRedactionOptions redaction,
            Action<string> progress)
        {
            if (asset == null) asset = new AssetInventory();
            if (redaction == null) redaction = new ReportRedactionOptions();
            AssetInventory inv = AssetInventoryHelper.RedactedCopy(asset, redaction);

            CmdbRecord record = new CmdbRecord {
                SchemaVersionValue = SchemaVersion,
                CollectedAtUtc = inv.CollectedUtc.ToUniversalTime()
                    .ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                AppVersion = OrNa(inv.CollectorVersion),
                AssetId = OrNa(inv.AssetId),
                AssetIdShort = OrNa(inv.AssetIdShort),
                Hostname = OrNa(inv.HostName),
                SerialNumber = inv.SerialPresent ? OrNa(inv.SerialNumber) : NotAvailable,
                Manufacturer = OrNa(inv.Manufacturer),
                Model = OrNa(inv.Model),
                AssignedUser = OrNa(inv.AssignedUser),
                Department = OrNa(inv.Department),
                OsName = OrNa(inv.OsSummary),
                OsBuild = ReadOsBuild(),
                OsArchitecture = Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit",
                Cpu = OrNa(inv.CpuSummary),
                RamTotalGiB = inv.RamTotalGiB > 0 ? (double?)inv.RamTotalGiB : null,
                RamModules = Copy(inv.RamModules),
                Disks = Copy(inv.Disks),
                Volumes = Copy(inv.Volumes),
                NetworkAdapters = Copy(inv.NetworkAdapters),
                IpAddresses = Copy(inv.NetworkAddresses),
                Antivirus = NotAvailable,
                Tpm = NotAvailable,
                LastPatchInstalledOn = NotAvailable,
                InstalledSoftwareSummary = NotAvailable,
                InstalledSoftware = new List<CmdbSoftwareEntry>(),
                RedactionSummary = redaction.Describe(),
                Warnings = Copy(inv.Warnings)
            };
            if (record.RamModules.Count == 0) record.Warnings.Add("RAM modules not exposed.");
            if (record.Disks.Count == 0) record.Warnings.Add("Disks not exposed.");
            if (record.IpAddresses.Count == 0)
                record.Warnings.Add("No active IPv4 address collected.");

            Report(progress, "Collecting security posture...");
            try
            {
                SecurityPosture posture =
                    SystemReportCollectors.CollectSecurityPostureSnapshot();
                record.Antivirus = OrNa(posture.AntivirusText);
                record.AntivirusPresent = posture.AntivirusPresent;
                record.DefenderRealTimeProtection = posture.DefenderRealTimeOn;
                record.BitLockerProtected = posture.BitLockerProtected;
                record.BitLockerVolumes = Copy(posture.BitLockerVolumes);
                record.FirewallAllProfilesOn = posture.FirewallAllOn;
                record.FirewallProfiles = Copy(posture.FirewallProfiles);
                record.SecureBoot = posture.SecureBootOn;
                record.Tpm = OrNa(posture.TpmText);
            }
            catch (Exception ex)
            {
                record.BitLockerVolumes = new List<string>();
                record.FirewallProfiles = new List<string>();
                record.Warnings.Add("Security posture not collected (" +
                    ex.GetType().Name + "); AV/BitLocker/firewall are N/A.");
                AppLog.Error("CmdbExport.SecurityPosture", ex);
            }

            Report(progress, "Collecting installed software...");
            try
            {
                List<SoftwareItem> software =
                    SystemReportCollectors.CollectSoftwareSnapshot();
                record.InstalledSoftwareCount = software.Count;
                record.InstalledSoftwareSummary = software.Count +
                    " desktop application(s) from the Windows Uninstall " +
                    "registry (HKLM/HKCU, 64-bit + 32-bit views).";
                int take = Math.Min(software.Count, SoftwareListCap);
                for (int i = 0; i < take; i++)
                {
                    record.InstalledSoftware.Add(new CmdbSoftwareEntry {
                        Name = OrNa(software[i].Name),
                        Version = OrNa(software[i].Version),
                        Publisher = OrNa(software[i].Publisher)
                    });
                }
                record.InstalledSoftwareTruncated = software.Count > take;
            }
            catch (Exception ex)
            {
                record.Warnings.Add("Installed software not collected (" +
                    ex.GetType().Name + "); count is N/A.");
                AppLog.Error("CmdbExport.Software", ex);
            }

            Report(progress, "Collecting Windows updates...");
            try
            {
                List<HotfixItem> hotfixes =
                    SystemReportCollectors.CollectHotfixesSnapshot();
                record.HotfixCount = hotfixes.Count;
                DateTime latest = DateTime.MinValue;
                foreach (HotfixItem hotfix in hotfixes)
                {
                    DateTime installed =
                        SystemReportCollectors.ParseLooseDate(hotfix.InstalledOn);
                    if (installed > latest) latest = installed;
                }
                if (latest != DateTime.MinValue)
                {
                    record.LastPatchInstalledOn = latest.ToString(
                        "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    int age = (int)(DateTime.UtcNow.Date - latest.Date).TotalDays;
                    record.PatchAgeDays = age >= 0 ? age : 0;
                }
                else
                {
                    record.Warnings.Add("No parseable hotfix install date " +
                        "(Win32_QuickFixEngineering); patch age is N/A.");
                }
            }
            catch (Exception ex)
            {
                record.Warnings.Add("Windows updates not collected (" +
                    ex.GetType().Name + "); patch age is N/A.");
                AppLog.Error("CmdbExport.Hotfixes", ex);
            }

            return record;
        }

        internal static string BuildJson(CmdbRecord record)
        {
            return JsonConvert.SerializeObject(record, Formatting.Indented);
        }

        // Header + one data row; column names match the JSON field names.
        // List values join with "; ", unknown numbers/booleans are "N/A".
        internal static string BuildCsv(CmdbRecord r)
        {
            string[] headers = {
                "schemaVersion", "collectedAtUtc", "appVersion", "assetId",
                "assetIdShort", "hostname", "serialNumber", "manufacturer",
                "model", "assignedUser", "department", "osName", "osBuild",
                "osArchitecture", "cpu", "ramTotalGiB", "ramModules",
                "disks", "volumes", "networkAdapters", "ipAddresses",
                "antivirus", "antivirusPresent", "defenderRealTimeProtection",
                "bitLockerProtected", "bitLockerVolumes",
                "firewallAllProfilesOn", "firewallProfiles", "secureBoot",
                "tpm", "lastPatchInstalledOn", "patchAgeDays", "hotfixCount",
                "installedSoftwareCount", "installedSoftwareSummary",
                "installedSoftwareTruncated", "redactionSummary", "warnings"
            };
            string[] values = {
                r.SchemaVersionValue.ToString(CultureInfo.InvariantCulture),
                r.CollectedAtUtc, r.AppVersion, r.AssetId, r.AssetIdShort,
                r.Hostname, r.SerialNumber, r.Manufacturer, r.Model,
                r.AssignedUser, r.Department, r.OsName, r.OsBuild,
                r.OsArchitecture, r.Cpu,
                r.RamTotalGiB.HasValue
                    ? r.RamTotalGiB.Value.ToString("0.0", CultureInfo.InvariantCulture)
                    : NotAvailable,
                Join(r.RamModules), Join(r.Disks), Join(r.Volumes),
                Join(r.NetworkAdapters), Join(r.IpAddresses),
                r.Antivirus, Bool(r.AntivirusPresent),
                Bool(r.DefenderRealTimeProtection),
                Bool(r.BitLockerProtected), Join(r.BitLockerVolumes),
                Bool(r.FirewallAllProfilesOn), Join(r.FirewallProfiles),
                Bool(r.SecureBoot), r.Tpm, r.LastPatchInstalledOn,
                Int(r.PatchAgeDays), Int(r.HotfixCount),
                Int(r.InstalledSoftwareCount), r.InstalledSoftwareSummary,
                r.InstalledSoftwareTruncated ? "true" : "false",
                r.RedactionSummary, Join(r.Warnings)
            };
            StringBuilder sb = new StringBuilder();
            AppendRow(sb, headers);
            AppendRow(sb, values);
            return sb.ToString();
        }

        static void AppendRow(StringBuilder sb, string[] cells)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(AssetInventoryHelper.CsvEscape(cells[i] ?? NotAvailable));
            }
            sb.Append("\r\n");
        }

        // CurrentBuild + UBR, e.g. "26100.2605". DisplayVersion (24H2)
        // is already inside OsName via Utilities.GetWindowsDetails.
        static string ReadOsBuild()
        {
            try
            {
                const string key =
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
                string build = Convert.ToString(
                    Registry.GetValue(key, "CurrentBuild", string.Empty));
                object ubr = Registry.GetValue(key, "UBR", null);
                if (string.IsNullOrWhiteSpace(build)) return NotAvailable;
                return ubr != null
                    ? build.Trim() + "." +
                      Convert.ToString(ubr, CultureInfo.InvariantCulture)
                    : build.Trim();
            }
            catch { return NotAvailable; }
        }

        static string OrNa(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? NotAvailable : value.Trim();
        }

        static List<string> Copy(List<string> values)
        {
            return values == null
                ? new List<string>()
                : new List<string>(values);
        }

        static string Join(List<string> values)
        {
            return values == null || values.Count == 0
                ? NotAvailable
                : string.Join("; ", values.ToArray());
        }

        static string Bool(bool? value)
        {
            return value.HasValue ? (value.Value ? "true" : "false") : NotAvailable;
        }

        static string Int(int? value)
        {
            return value.HasValue
                ? value.Value.ToString(CultureInfo.InvariantCulture)
                : NotAvailable;
        }

        static void Report(Action<string> progress, string message)
        {
            if (progress == null) return;
            try { progress(message); }
            catch { }
        }
    }
}
