using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// Read-only USB device history.
    ///
    /// Sources (nothing is written, modified or deleted anywhere):
    ///  - HKLM\SYSTEM\CurrentControlSet\Enum\USBSTOR\... (storage devices
    ///    Windows has enumerated on this machine)
    ///  - HKLM\SYSTEM\CurrentControlSet\Enum\USB\VID_xxxx&amp;PID_yyyy\...
    ///    (other USB devices; composite-interface &amp;MI_xx children are
    ///    grouped under their parent device and not listed separately)
    ///  - %SystemRoot%\INF\setupapi.dev.log section headers, which give
    ///    the first/last device-install activity recorded in that log
    ///    for a device instance. These are log timestamps, not a proof
    ///    of first/last physical connection.
    ///  - SetupAPI present-device enumeration (DIGCF_PRESENT) for the
    ///    currently-connected flag.
    ///
    /// Honesty rules: a date is only reported when a source actually
    /// carries it. The registry has no reliable first/last-plugged-in
    /// timestamp, so the registry column is the key's last-modified
    /// time (RegQueryInfoKey) and is labelled as such. Absence of a
    /// device here does not prove it was never connected: registry
    /// keys and logs can be cleared, rotated or never written.
    /// </summary>
    internal static class UsbHistoryHelper {
        internal sealed class Entry {
            public string DeviceName = string.Empty;
            public string DeviceId = string.Empty;      // USB\VID_..&PID_..\instance
            public string InstanceId = string.Empty;    // serial or generated id
            public string VendorId = string.Empty;      // hex, e.g. 0781
            public string ProductId = string.Empty;     // hex, e.g. 5583
            public string Source = string.Empty;        // USBSTOR or USB
            public string Manufacturer = string.Empty;
            public string Service = string.Empty;
            public bool? Connected;                     // null = could not determine
            public DateTime? FirstInSetupLog;
            public DateTime? LastInSetupLog;
            public DateTime? RegistryKeyModified;
        }

        internal sealed class Result {
            public readonly List<Entry> Entries = new List<Entry>();
            public bool SetupLogRead;
            public bool PresentCheckOk;
            public string RegistryError;
        }

        sealed class LogRange {
            public DateTime First;
            public DateTime Last;
        }

        const string EnumRoot = @"SYSTEM\CurrentControlSet\Enum";
        const long MaxSetupLogBytes = 32L * 1024 * 1024;

        public static Result Load()
        {
            Result result = new Result();
            HashSet<string> present = GetPresentDeviceIds(out bool presentOk);
            result.PresentCheckOk = presentOk;
            Dictionary<string, LogRange> log = ReadSetupLog(out bool logRead);
            result.SetupLogRead = logRead;

            RegistryKey baseKey = null;
            try
            {
                try
                {
                    baseKey = RegistryKey.OpenBaseKey(
                        RegistryHive.LocalMachine, RegistryView.Registry64);
                }
                catch
                {
                    baseKey = RegistryKey.OpenBaseKey(
                        RegistryHive.LocalMachine, RegistryView.Default);
                }
                ReadEnumTree(baseKey, "USBSTOR", result.Entries);
                ReadEnumTree(baseKey, "USB", result.Entries);
            }
            catch (Exception ex)
            {
                result.RegistryError = ex.Message;
            }
            finally
            {
                if (baseKey != null) baseKey.Dispose();
            }

            foreach (Entry entry in result.Entries)
            {
                entry.Connected = presentOk
                    ? (bool?)present.Contains(entry.DeviceId)
                    : null;
                LogRange range;
                if (log.TryGetValue(entry.DeviceId, out range))
                {
                    entry.FirstInSetupLog = range.First;
                    entry.LastInSetupLog = range.Last;
                }
            }

            result.Entries.Sort((a, b) =>
            {
                int byConnected = Nullable.Compare(b.Connected, a.Connected);
                if (byConnected != 0) return byConnected;
                return string.Compare(a.DeviceName, b.DeviceName,
                    StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        static void ReadEnumTree(RegistryKey baseKey, string bus, List<Entry> entries)
        {
            using (RegistryKey busKey = baseKey.OpenSubKey(EnumRoot + "\\" + bus, false))
            {
                if (busKey == null) return;
                foreach (string typeName in SafeSubKeyNames(busKey))
                {
                    // USB tree: only VID_/PID_ devices. This excludes root
                    // hubs (ROOT_HUB30 etc.) and, via the MI_ check below,
                    // the per-interface children of composite devices.
                    if (bus == "USB" &&
                        !typeName.StartsWith("VID_", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (typeName.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    using (RegistryKey typeKey = busKey.OpenSubKey(typeName, false))
                    {
                        if (typeKey == null) continue;
                        foreach (string instance in SafeSubKeyNames(typeKey))
                        {
                            using (RegistryKey deviceKey = typeKey.OpenSubKey(instance, false))
                            {
                                if (deviceKey == null) continue;
                                entries.Add(BuildEntry(bus, typeName, instance, deviceKey));
                            }
                        }
                    }
                }
            }
        }

        static string[] SafeSubKeyNames(RegistryKey key)
        {
            try { return key.GetSubKeyNames(); }
            catch { return new string[0]; }
        }

        static Entry BuildEntry(string bus, string typeName, string instance, RegistryKey key)
        {
            Entry entry = new Entry();
            entry.Source = bus;
            entry.InstanceId = instance;
            entry.DeviceId = bus + "\\" + typeName + "\\" + instance;
            entry.VendorId = ExtractHex(typeName, "VID_");
            entry.ProductId = ExtractHex(typeName, "PID_");
            entry.Manufacturer = CleanInfString(GetString(key, "Mfg"));
            entry.Service = GetString(key, "Service");
            entry.RegistryKeyModified = KeyLastWriteTime(key);

            string friendly = CleanInfString(GetString(key, "FriendlyName"));
            string desc = CleanInfString(GetString(key, "DeviceDesc"));
            entry.DeviceName = FirstNonEmpty(friendly, desc,
                NameFromTypeKey(typeName), typeName);
            return entry;
        }

        static string GetString(RegistryKey key, string name)
        {
            try
            {
                object value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                return value as string ?? string.Empty;
            }
            catch { return string.Empty; }
        }

        // DeviceDesc/Mfg are often indirect strings such as
        // "@usbstor.inf,%disk_devdesc%;USB Mass Storage Device" or
        // "@oem12.inf,%...%;Vendor Name". Keep only the readable tail;
        // a bare "@file.inf,%key%" reference is not a name, drop it.
        static string CleanInfString(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            value = value.Trim();
            if (value.StartsWith("@", StringComparison.Ordinal))
            {
                int semi = value.LastIndexOf(';');
                if (semi < 0 || semi == value.Length - 1) return string.Empty;
                value = value.Substring(semi + 1).Trim();
            }
            return value;
        }

        // USBSTOR type keys look like
        // "Disk&Ven_SanDisk&Prod_Cruzer_Blade&Rev_1.00".
        static string NameFromTypeKey(string typeName)
        {
            string ven = ExtractToken(typeName, "Ven_");
            string prod = ExtractToken(typeName, "Prod_");
            string name = (ven + " " + prod).Trim().Replace('_', ' ');
            return name.Length == 0 ? string.Empty : name;
        }

        static string ExtractToken(string text, string prefix)
        {
            int start = text.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return string.Empty;
            start += prefix.Length;
            int end = text.IndexOf('&', start);
            if (end < 0) end = text.Length;
            return text.Substring(start, end - start);
        }

        static string ExtractHex(string text, string prefix)
        {
            string token = ExtractToken(text, prefix);
            if (token.Length > 4) token = token.Substring(0, 4);
            foreach (char c in token)
                if (!Uri.IsHexDigit(c)) return string.Empty;
            return token.ToUpperInvariant();
        }

        static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values)
                if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
            return string.Empty;
        }

        // ---------- registry key last-write time ----------

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        static extern int RegQueryInfoKey(IntPtr hKey, StringBuilder lpClass,
            ref uint lpcClass, IntPtr reserved, out uint subKeys,
            out uint maxSubKeyLen, out uint maxClassLen, out uint values,
            out uint maxValueNameLen, out uint maxValueLen,
            out uint securityDescriptor, out long lastWriteTime);

        static DateTime? KeyLastWriteTime(RegistryKey key)
        {
            try
            {
                uint classLen = 0, subKeys, maxSubKeyLen, maxClassLen, values,
                    maxValueNameLen, maxValueLen, securityDescriptor;
                long fileTime;
                int rc = RegQueryInfoKey(key.Handle.DangerousGetHandle(), null,
                    ref classLen, IntPtr.Zero, out subKeys, out maxSubKeyLen,
                    out maxClassLen, out values, out maxValueNameLen,
                    out maxValueLen, out securityDescriptor, out fileTime);
                if (rc != 0 || fileTime <= 0) return null;
                return DateTime.FromFileTimeUtc(fileTime).ToLocalTime();
            }
            catch { return null; }
        }

        // ---------- setupapi.dev.log ----------

        static readonly Regex SectionDevice = new Regex(
            @"^>>>\s+\[.*-\s+(USB(?:STOR)?\\[^\]]+)\]\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex SectionStart = new Regex(
            @"^>>>\s+Section start\s+(\d{4}/\d{2}/\d{2})\s+(\d{2}:\d{2}:\d{2})",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        static Dictionary<string, LogRange> ReadSetupLog(out bool read)
        {
            read = false;
            var map = new Dictionary<string, LogRange>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (string.IsNullOrEmpty(windows)) return map;
                string path = Path.Combine(windows, "INF", "setupapi.dev.log");
                if (!File.Exists(path)) return map;

                using (FileStream stream = new FileStream(path, FileMode.Open,
                    FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bool truncated = stream.Length > MaxSetupLogBytes;
                    if (truncated) stream.Seek(-MaxSetupLogBytes, SeekOrigin.End);
                    using (StreamReader reader = new StreamReader(stream, true))
                    {
                        // A mid-file seek can garble the first partial line.
                        if (truncated) reader.ReadLine();
                        string pendingDevice = null;
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            Match device = SectionDevice.Match(line);
                            if (device.Success)
                            {
                                pendingDevice = device.Groups[1].Value.Trim();
                                continue;
                            }
                            if (pendingDevice == null) continue;
                            Match start = SectionStart.Match(line);
                            if (!start.Success) continue;
                            DateTime when;
                            if (DateTime.TryParseExact(
                                    start.Groups[1].Value + " " + start.Groups[2].Value,
                                    "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture,
                                    DateTimeStyles.None, out when))
                            {
                                LogRange range;
                                if (!map.TryGetValue(pendingDevice, out range))
                                {
                                    range = new LogRange { First = when, Last = when };
                                    map[pendingDevice] = range;
                                }
                                if (when < range.First) range.First = when;
                                if (when > range.Last) range.Last = when;
                            }
                            pendingDevice = null;
                        }
                    }
                }
                read = true;
            }
            catch
            {
                // Log unreadable (permissions/rotation): entries still
                // show, dates stay empty instead of being invented.
                read = false;
            }
            return map;
        }

        // ---------- currently connected (SetupAPI, present only) ----------

        const uint DigcfPresent = 0x00000002;

        [StructLayout(LayoutKind.Sequential)]
        struct SpDevInfoData
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevs(IntPtr classGuid, string enumerator,
            IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint index,
            ref SpDevInfoData deviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInstanceId(IntPtr deviceInfoSet,
            ref SpDevInfoData deviceInfoData, StringBuilder deviceInstanceId,
            uint deviceInstanceIdSize, out uint requiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        static HashSet<string> GetPresentDeviceIds(out bool ok)
        {
            ok = false;
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string enumerator in new[] { "USB", "USBSTOR" })
                {
                    IntPtr set = SetupDiGetClassDevs(IntPtr.Zero, enumerator,
                        IntPtr.Zero, DigcfPresent);
                    if (set == IntPtr.Zero || set == new IntPtr(-1)) continue;
                    try
                    {
                        for (uint i = 0; ; i++)
                        {
                            var data = new SpDevInfoData();
                            data.cbSize = (uint)Marshal.SizeOf(typeof(SpDevInfoData));
                            if (!SetupDiEnumDeviceInfo(set, i, ref data)) break;
                            var sb = new StringBuilder(512);
                            uint required;
                            if (SetupDiGetDeviceInstanceId(set, ref data, sb,
                                    (uint)sb.Capacity, out required) && sb.Length > 0)
                                ids.Add(sb.ToString());
                        }
                        ok = true;
                    }
                    finally { SetupDiDestroyDeviceInfoList(set); }
                }
            }
            catch { ok = false; }
            return ids;
        }

        // ---------- CSV ----------

        public static string BuildCsv(IEnumerable<Entry> entries)
        {
            var sb = new StringBuilder();
            sb.AppendLine("DeviceName,DeviceId,SerialOrInstance,VendorId,ProductId," +
                "Source,Manufacturer,Service,ConnectedNow,FirstInSetupLog," +
                "LastInSetupLog,RegistryKeyModified");
            foreach (Entry e in entries)
            {
                sb.AppendLine(string.Join(",", new[]
                {
                    PanelUi.CsvEscape(e.DeviceName),
                    PanelUi.CsvEscape(e.DeviceId),
                    PanelUi.CsvEscape(e.InstanceId),
                    PanelUi.CsvEscape(e.VendorId),
                    PanelUi.CsvEscape(e.ProductId),
                    PanelUi.CsvEscape(e.Source),
                    PanelUi.CsvEscape(e.Manufacturer),
                    PanelUi.CsvEscape(e.Service),
                    e.Connected.HasValue ? (e.Connected.Value ? "Yes" : "No") : "Unknown",
                    FormatDate(e.FirstInSetupLog),
                    FormatDate(e.LastInSetupLog),
                    FormatDate(e.RegistryKeyModified)
                }));
            }
            return sb.ToString();
        }

        public static string FormatDate(DateTime? value)
        {
            return value.HasValue
                ? value.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                : string.Empty;
        }
    }
}
