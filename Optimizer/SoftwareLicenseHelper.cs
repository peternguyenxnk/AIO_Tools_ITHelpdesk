using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;

namespace Optimizer {
    internal sealed class InstalledSoftwareItem {
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string Publisher { get; set; } = string.Empty;
        public DateTime? InstallDate { get; set; }
        public string InstallDateText { get; set; } = string.Empty;
        public long SizeKb { get; set; } = -1;      // EstimatedSize, -1 unknown
        public string Source { get; set; } = string.Empty;
        public string InstallLocation { get; set; } = string.Empty;

        // Honest observation only: installed long ago. Last-used is NOT
        // tracked by Windows in a documented per-app way this app reads,
        // so it stays "unknown" (see helper summary).
        public string Observation
        {
            get
            {
                if (!InstallDate.HasValue)
                    return "Install date unknown - cannot judge age. Last used: unknown.";
                int days = (int)(DateTime.Now.Date - InstallDate.Value.Date).TotalDays;
                if (days > 180)
                    return "Installed " + days + " day(s) ago (>180). Review candidate " +
                        "ONLY if you do not recognize/use it. Last used: unknown.";
                return "Installed " + Math.Max(0, days) + " day(s) ago. Last used: unknown.";
            }
        }

        public bool IsUnusedCandidate
        {
            get
            {
                return InstallDate.HasValue &&
                    (DateTime.Now.Date - InstallDate.Value.Date).TotalDays > 180;
            }
        }
    }

    internal sealed class LicenseInfoItem {
        public string Product { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;

        // Full key only when Windows itself exposes it to the owner/admin
        // through a documented interface (OA3 firmware key). Held in
        // memory only, masked by default in UI, never exported/logged.
        public string FullKeyInMemoryOnly { get; set; } = string.Empty;
        public string PartialKey { get; set; } = string.Empty;

        public string MaskedKey
        {
            get
            {
                if (!string.IsNullOrEmpty(FullKeyInMemoryOnly))
                {
                    string key = FullKeyInMemoryOnly.Trim();
                    string last = key.Length >= 5 ? key.Substring(key.Length - 5) : key;
                    return "XXXXX-XXXXX-XXXXX-XXXXX-" + last;
                }
                if (!string.IsNullOrEmpty(PartialKey))
                    return "XXXXX-XXXXX-XXXXX-XXXXX-" + PartialKey.Trim();
                return "not exposed";
            }
        }
    }

    /// <summary>
    /// Installed-software inventory + license display (WAITING_LIST 1.9, R2).
    ///
    /// Verified read-only sources:
    ///  - Installed software: the Uninstall registry keys
    ///    (SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall) in HKLM/HKCU
    ///    64-bit and 32-bit views - DisplayName / DisplayVersion / Publisher
    ///    / InstallDate (yyyyMMdd) / EstimatedSize (KB) / InstallLocation /
    ///    SystemComponent. Same collector contract as
    ///    SystemReportCollectors.CollectSoftware, extended with
    ///    InstallLocation and a parsed install date for the UI.
    ///  - Windows activation: SoftwareLicensingProduct WMI (Root\CIMV2,
    ///    Microsoft Learn class reference): Name, Description,
    ///    LicenseStatus (0 Unlicensed, 1 Licensed, 2 OOBGrace, 3 OOTGrace,
    ///    4 NonGenuineGrace, 5 Notification, 6 ExtendedGrace) and
    ///    PartialProductKey (last five characters only, null when no key
    ///    is installed).
    ///  - OEM firmware key: SoftwareLicensingService.OA3xOriginalProductKey
    ///    (the OA3 key embedded by the manufacturer, when present). This
    ///    is the key Windows itself exposes to the owner/admin; no
    ///    DigitalProductId decoding or other key-recovery trick is used.
    ///    It may differ from the currently installed key after an edition
    ///    upgrade - the UI says so.
    ///  - Office: Click-to-Run configuration values under
    ///    HKLM\SOFTWARE\Microsoft\Office\ClickToRun\Configuration
    ///    (ProductReleaseIds, VersionToReport, Platform, ClientCulture)
    ///    when present. Office product keys are NOT read: modern Office
    ///    is account/subscription activated and no documented readable
    ///    key value exists, so the row says exactly that.
    ///
    /// Privacy/honesty rules: keys are masked by default, revealed only
    /// on an explicit click, kept in memory only, and excluded from
    /// every export/report/audit entry. "Unused" is an age observation
    /// (installed &gt;180 days ago), never a last-used claim: UserAssist
    /// and similar undocumented usage traces are deliberately NOT read.
    /// Nothing here uninstalls anything.
    /// </summary>
    internal static class SoftwareLicenseHelper {
        internal static List<InstalledSoftwareItem> CollectInstalledSoftware()
        {
            Dictionary<string, InstalledSoftwareItem> byKey =
                new Dictionary<string, InstalledSoftwareItem>(StringComparer.OrdinalIgnoreCase);
            CollectFromView(RegistryHive.LocalMachine, RegistryView.Registry64,
                "HKLM 64-bit", byKey);
            CollectFromView(RegistryHive.LocalMachine, RegistryView.Registry32,
                "HKLM 32-bit (WOW64)", byKey);
            CollectFromView(RegistryHive.CurrentUser, RegistryView.Registry64,
                "HKCU (per-user)", byKey);
            CollectFromView(RegistryHive.CurrentUser, RegistryView.Registry32,
                "HKCU 32-bit (per-user)", byKey);
            List<InstalledSoftwareItem> list =
                new List<InstalledSoftwareItem>(byKey.Values);
            list.Sort((a, b) =>
            {
                int byName = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                return byName != 0 ? byName
                    : string.Compare(a.Version, b.Version, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        static void CollectFromView(RegistryHive hive, RegistryView view, string source,
            Dictionary<string, InstalledSoftwareItem> byKey)
        {
            const string uninstallPath =
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey uninstall = baseKey.OpenSubKey(uninstallPath))
                {
                    if (uninstall == null) return;
                    foreach (string subName in uninstall.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey app = uninstall.OpenSubKey(subName))
                            {
                                if (app == null) continue;
                                string name = RegString(app, "DisplayName");
                                if (string.IsNullOrWhiteSpace(name)) continue;
                                object systemComponent = app.GetValue("SystemComponent");
                                if (systemComponent is int && (int)systemComponent == 1)
                                    continue;
                                string rawDate = RegString(app, "InstallDate");
                                InstalledSoftwareItem item = new InstalledSoftwareItem
                                {
                                    Name = name.Trim(),
                                    Version = RegString(app, "DisplayVersion"),
                                    Publisher = RegString(app, "Publisher"),
                                    InstallDate = ParseInstallDate(rawDate),
                                    InstallDateText = FormatInstallDate(rawDate),
                                    SizeKb = RegLong(app, "EstimatedSize"),
                                    Source = source,
                                    InstallLocation = RegString(app, "InstallLocation")
                                };
                                string key = item.Name + "|" + item.Version + "|" +
                                    item.Publisher;
                                if (!byKey.ContainsKey(key)) byKey[key] = item;
                            }
                        }
                        catch (System.Security.SecurityException) { /* skip entry */ }
                        catch (UnauthorizedAccessException) { /* skip entry */ }
                        catch (IOException) { /* skip entry */ }
                    }
                }
            }
            catch (System.Security.SecurityException) { /* view not readable */ }
            catch (UnauthorizedAccessException) { /* view not readable */ }
            catch (IOException) { /* view not readable */ }
        }

        internal static List<LicenseInfoItem> CollectLicenseInfo()
        {
            List<LicenseInfoItem> items = new List<LicenseInfoItem>();
            CollectWindowsLicense(items);
            CollectOemFirmwareKey(items);
            CollectOfficeInfo(items);
            return items;
        }

        static void CollectWindowsLicense(List<LicenseInfoItem> items)
        {
            bool found = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, Description, LicenseStatus, PartialProductKey " +
                    "FROM SoftwareLicensingProduct WHERE PartialProductKey IS NOT NULL"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string name = WmiString(row, "Name");
                            if (name.IndexOf("Windows", StringComparison.OrdinalIgnoreCase) < 0)
                                continue;
                            found = true;
                            int status = SafeInt(row["LicenseStatus"], -1);
                            items.Add(new LicenseInfoItem
                            {
                                Product = name,
                                Status = LicenseStatusText(status),
                                PartialKey = WmiString(row, "PartialProductKey"),
                                Detail = WmiString(row, "Description") +
                                    " Partial key = last 5 characters of the installed " +
                                    "key (SoftwareLicensingProduct). The full installed " +
                                    "key is not exposed by Windows and is not recovered here."
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                items.Add(new LicenseInfoItem
                {
                    Product = "Windows activation",
                    Status = "not available",
                    Detail = "SoftwareLicensingProduct query failed (" +
                        ex.GetType().Name + "). Check Settings > System > Activation."
                });
                return;
            }
            if (!found)
            {
                items.Add(new LicenseInfoItem
                {
                    Product = "Windows activation",
                    Status = "no installed key reported",
                    Detail = "No Windows entry with a PartialProductKey was returned. " +
                        "This is normal for some digital-license/KMS setups. " +
                        "Check Settings > System > Activation for the authoritative state."
                });
            }
        }

        static void CollectOemFirmwareKey(List<LicenseInfoItem> items)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT OA3xOriginalProductKey FROM SoftwareLicensingService"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            string key = WmiString(row, "OA3xOriginalProductKey");
                            if (string.IsNullOrWhiteSpace(key))
                            {
                                items.Add(new LicenseInfoItem
                                {
                                    Product = "OEM firmware key (OA3)",
                                    Status = "not present",
                                    Detail = "No OA3xOriginalProductKey in firmware. " +
                                        "Normal on self-built PCs, retail/digital-license " +
                                        "installs and many VMs."
                                });
                            }
                            else
                            {
                                items.Add(new LicenseInfoItem
                                {
                                    Product = "OEM firmware key (OA3)",
                                    Status = "present (masked)",
                                    FullKeyInMemoryOnly = key.Trim(),
                                    Detail = "Manufacturer-embedded key Windows exposes " +
                                        "to the owner/admin (SoftwareLicensingService). " +
                                        "It can differ from the currently installed key " +
                                        "after an edition upgrade. Masked by default; " +
                                        "reveal is explicit, in-memory only, never exported."
                                });
                            }
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                items.Add(new LicenseInfoItem
                {
                    Product = "OEM firmware key (OA3)",
                    Status = "not available",
                    Detail = "SoftwareLicensingService query failed (" +
                        ex.GetType().Name + ")."
                });
            }
        }

        static void CollectOfficeInfo(List<LicenseInfoItem> items)
        {
            string products = string.Empty;
            string version = string.Empty;
            string platform = string.Empty;
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(
                    RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey cfg = baseKey.OpenSubKey(
                    @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration"))
                {
                    if (cfg != null)
                    {
                        products = RegString(cfg, "ProductReleaseIds");
                        version = RegString(cfg, "VersionToReport");
                        platform = RegString(cfg, "Platform");
                    }
                }
            }
            catch (Exception)
            {
                // Treated as "not detected" below.
            }
            if (string.IsNullOrWhiteSpace(products))
            {
                items.Add(new LicenseInfoItem
                {
                    Product = "Microsoft Office",
                    Status = "Click-to-Run not detected",
                    Detail = "No Office ClickToRun configuration found. MSI Office, " +
                        "Microsoft Store Office or no Office may still be present - " +
                        "see the Installed Software tab. No Office key is read: modern " +
                        "Office is account/subscription activated."
                });
                return;
            }
            string officePartial = string.Empty;
            string officeStatus = "installed";
            try
            {
                LicenseAdminHelper.Result ospp =
                    LicenseAdminHelper.RunOfficeAsync("dstatus", null).Result;
                Match match = Regex.Match(ospp.Output ?? string.Empty,
                    @"Last 5 characters of installed product key:\s*([A-Za-z0-9]{5})",
                    RegexOptions.IgnoreCase);
                if (match.Success) officePartial = match.Groups[1].Value.ToUpperInvariant();
                if ((ospp.Output ?? string.Empty).IndexOf("LICENSED", StringComparison.OrdinalIgnoreCase) >= 0)
                    officeStatus = "Licensed";
            }
            catch (Exception) { /* honest installed/not-exposed below */ }
            items.Add(new LicenseInfoItem
            {
                Product = "Microsoft Office (Click-to-Run)",
                Status = officeStatus,
                PartialKey = officePartial,
                Detail = "Products: " + products +
                    (version.Length > 0 ? " · Version: " + version : string.Empty) +
                    (platform.Length > 0 ? " · Platform: " + platform : string.Empty) +
                    ". Office partial key (last 5) is shown when ospp.vbs exposes it; " +
                    "the full Office key is not documented/readable and is not recovered. " +
                    "Check File > Account inside an Office app for license state."
            });
        }

        internal static string LicenseStatusText(int status)
        {
            switch (status)
            {
                case 0: return "Unlicensed";
                case 1: return "Licensed";
                case 2: return "OOB grace";
                case 3: return "OOT grace";
                case 4: return "Non-genuine grace";
                case 5: return "Notification";
                case 6: return "Extended grace";
                default: return "unknown (" + status + ")";
            }
        }

        static DateTime? ParseInstallDate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            DateTime parsed;
            if (DateTime.TryParseExact(raw.Trim(), "yyyyMMdd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                return parsed;
            if (DateTime.TryParse(raw.Trim(), CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out parsed))
                return parsed;
            return null;
        }

        static string FormatInstallDate(string raw)
        {
            DateTime? parsed = ParseInstallDate(raw);
            if (parsed.HasValue)
                return parsed.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(raw) ? "unknown" : raw.Trim();
        }

        static string RegString(RegistryKey key, string name)
        {
            try
            {
                object value = key.GetValue(name);
                return value == null ? string.Empty
                    : Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        static long RegLong(RegistryKey key, string name)
        {
            try
            {
                object value = key.GetValue(name);
                if (value == null) return -1;
                long parsed = Convert.ToInt64(value, CultureInfo.InvariantCulture);
                return parsed > 0 ? parsed : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        static string WmiString(ManagementBaseObject row, string property)
        {
            try
            {
                object value = row[property];
                return value == null ? string.Empty
                    : Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        static int SafeInt(object value, int fallback)
        {
            try
            {
                return value == null ? fallback
                    : Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
