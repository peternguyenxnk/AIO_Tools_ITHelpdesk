using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Windows.Forms;

namespace Optimizer {
    /// <summary>
    /// Read-only detailed battery health data for the Hardware panel.
    ///
    /// Sources (all read-only WMI, nothing is changed on the machine):
    ///  - Win32_Battery: name, chemistry code, estimated charge remaining,
    ///    battery status code, device status, and design/full-charge
    ///    capacity when the firmware exposes them there (often blank).
    ///  - root\WMI BatteryStaticData: designed capacity, chemistry text and
    ///    manufacturer name (the reliable capacity source on most laptops).
    ///  - root\WMI BatteryFullChargedCapacity: current full-charge capacity.
    ///  - root\WMI BatteryCycleCount: charge cycle count.
    ///
    /// Honesty rules: a value the firmware does not expose stays unknown
    /// (-1 / empty) and the UI shows N/A for it; nothing is estimated or
    /// invented. A desktop/VM with no battery reports Present = false.
    /// Health percent is only computed when both capacities are known.
    /// </summary>
    internal static class BatteryHealthHelper {
        internal sealed class BatteryInfo {
            public string Name = string.Empty;
            public string Manufacturer = string.Empty;
            public string Chemistry = string.Empty;
            public string DeviceStatus = string.Empty;
            public long DesignCapacityMwh = -1;      // -1 = not exposed
            public long FullChargeCapacityMwh = -1;  // -1 = not exposed
            public long CycleCount = -1;             // -1 = not exposed
            public int ChargePercent = -1;           // -1 = not exposed
            public int StatusCode = -1;              // Win32_Battery BatteryStatus

            /// <summary>Full-charge / design capacity in percent, or -1 when
            /// either capacity is not exposed. Not capped: a new battery can
            /// legitimately report slightly above 100%.</summary>
            public double HealthPercent
            {
                get
                {
                    if (DesignCapacityMwh <= 0 || FullChargeCapacityMwh <= 0) return -1;
                    return 100.0 * FullChargeCapacityMwh / DesignCapacityMwh;
                }
            }

            public double WearPercent
            {
                get
                {
                    double health = HealthPercent;
                    return health < 0 ? -1 : Math.Max(0, 100.0 - health);
                }
            }
        }

        internal sealed class BatteryReport {
            public readonly List<BatteryInfo> Batteries = new List<BatteryInfo>();
            /// <summary>True when Windows reports a system battery even if WMI
            /// exposes no details (distinguishes "no battery" from
            /// "battery present but no data").</summary>
            public bool SystemBatteryPresent;
            public bool Present { get { return Batteries.Count > 0; } }
        }

        internal static BatteryReport Collect()
        {
            BatteryReport report = new BatteryReport();
            try
            {
                report.SystemBatteryPresent =
                    SystemInformation.PowerStatus.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery;
            }
            catch { /* power status unavailable; WMI below decides */ }

            List<BatteryInfo> win32 = ReadWin32Batteries();
            List<StaticData> statics = ReadStaticData();
            List<long> fullCapacities = ReadRootWmiLongs(
                "SELECT FullChargedCapacity FROM BatteryFullChargedCapacity", "FullChargedCapacity");
            List<long> cycleCounts = ReadRootWmiLongs(
                "SELECT CycleCount FROM BatteryCycleCount", "CycleCount");

            int count = Math.Max(win32.Count,
                Math.Max(statics.Count, Math.Max(fullCapacities.Count, cycleCounts.Count)));
            for (int i = 0; i < count; i++)
            {
                BatteryInfo battery = i < win32.Count ? win32[i] : new BatteryInfo();
                if (i < statics.Count)
                {
                    if (battery.DesignCapacityMwh <= 0 && statics[i].DesignedCapacity > 0)
                        battery.DesignCapacityMwh = statics[i].DesignedCapacity;
                    if (string.IsNullOrWhiteSpace(battery.Chemistry))
                        battery.Chemistry = statics[i].Chemistry;
                    if (string.IsNullOrWhiteSpace(battery.Manufacturer))
                        battery.Manufacturer = statics[i].Manufacturer;
                    if (string.IsNullOrWhiteSpace(battery.Name))
                        battery.Name = statics[i].DeviceName;
                }
                if (battery.FullChargeCapacityMwh <= 0 && i < fullCapacities.Count &&
                    fullCapacities[i] > 0)
                    battery.FullChargeCapacityMwh = fullCapacities[i];
                // A cycle count of 0 is reported as not exposed: firmware that
                // does not implement the counter commonly returns 0, and a real
                // 0-cycle battery loses nothing by showing N/A.
                if (i < cycleCounts.Count && cycleCounts[i] > 0)
                    battery.CycleCount = cycleCounts[i];

                if (HasAnyData(battery)) report.Batteries.Add(battery);
            }
            return report;
        }

        static bool HasAnyData(BatteryInfo battery)
        {
            return !string.IsNullOrWhiteSpace(battery.Name) ||
                battery.DesignCapacityMwh > 0 || battery.FullChargeCapacityMwh > 0 ||
                battery.CycleCount > 0 || battery.ChargePercent >= 0;
        }

        sealed class StaticData {
            public long DesignedCapacity = -1;
            public string Chemistry = string.Empty;
            public string Manufacturer = string.Empty;
            public string DeviceName = string.Empty;
        }

        static List<BatteryInfo> ReadWin32Batteries()
        {
            List<BatteryInfo> batteries = new List<BatteryInfo>();
            try
            {
                // Only properties Win32_Battery actually has: selecting a
                // missing property (e.g. Manufacturer) fails the whole query.
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT Name, Chemistry, EstimatedChargeRemaining, BatteryStatus, Status, " +
                    "DesignCapacity, FullChargeCapacity FROM Win32_Battery"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            BatteryInfo battery = new BatteryInfo
                            {
                                Name = SafeString(Get(row, "Name")),
                                Chemistry = ChemistryText(SafeInt(Get(row, "Chemistry"), -1)),
                                ChargePercent = SafeInt(Get(row, "EstimatedChargeRemaining"), -1),
                                StatusCode = SafeInt(Get(row, "BatteryStatus"), -1),
                                DeviceStatus = SafeString(Get(row, "Status")),
                                DesignCapacityMwh = PositiveOrUnknown(SafeLong(Get(row, "DesignCapacity"), -1)),
                                FullChargeCapacityMwh = PositiveOrUnknown(SafeLong(Get(row, "FullChargeCapacity"), -1))
                            };
                            if (battery.ChargePercent > 100) battery.ChargePercent = -1;
                            batteries.Add(battery);
                        }
                    }
                }
            }
            catch { /* no Win32_Battery data; root\WMI may still have some */ }
            return batteries;
        }

        static List<StaticData> ReadStaticData()
        {
            List<StaticData> result = new List<StaticData>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    @"root\WMI",
                    "SELECT DesignedCapacity, Chemistry, ManufactureName, DeviceName FROM BatteryStaticData"))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            result.Add(new StaticData
                            {
                                DesignedCapacity = PositiveOrUnknown(SafeLong(Get(row, "DesignedCapacity"), -1)),
                                Chemistry = SafeString(Get(row, "Chemistry")),
                                Manufacturer = SafeString(Get(row, "ManufactureName")),
                                DeviceName = SafeString(Get(row, "DeviceName"))
                            });
                        }
                    }
                }
            }
            catch { /* class not implemented by this firmware */ }
            return result;
        }

        static List<long> ReadRootWmiLongs(string query, string property)
        {
            List<long> values = new List<long>();
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(@"root\WMI", query))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row) values.Add(SafeLong(Get(row, property), -1));
                    }
                }
            }
            catch { /* class not implemented by this firmware */ }
            return values;
        }

        /// <summary>Win32_Battery Chemistry codes (Microsoft documentation).
        /// Unknown/other codes stay empty so the UI shows N/A instead of a
        /// guessed chemistry; BatteryStaticData text wins when present.</summary>
        static string ChemistryText(int code)
        {
            switch (code)
            {
                case 3: return "Lead Acid";
                case 4: return "Nickel Cadmium";
                case 5: return "Nickel Metal Hydride";
                case 6: return "Lithium-ion";
                case 7: return "Zinc Air";
                case 8: return "Lithium Polymer";
                default: return string.Empty;
            }
        }

        static object Get(ManagementBaseObject row, string property)
        {
            try { return row[property]; }
            catch { return null; }
        }

        static long PositiveOrUnknown(long value)
        {
            return value > 0 ? value : -1;
        }

        static string SafeString(object value)
        {
            string text = value == null ? string.Empty
                : Convert.ToString(value, CultureInfo.InvariantCulture);
            return text == null ? string.Empty : text.Trim();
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
    }
}
