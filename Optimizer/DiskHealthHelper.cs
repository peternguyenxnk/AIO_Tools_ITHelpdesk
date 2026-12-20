using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Optimizer {
    /// <summary>
    /// Disk Health V1 (read-only): internal/external drive inventory,
    /// NVMe Health Log, ATA/SATA SMART (with SAT attempt for USB
    /// enclosures), Windows Storage reliability + failure prediction +
    /// recent storage Event Log errors. Honest N/A everywhere: a value
    /// the bus/bridge/driver does not expose stays null and is shown
    /// as N/A with the reason, never guessed. No benchmark, no write
    /// test, no SMART self-test, no firmware change in V1.
    /// Serial numbers are masked in every model/export by default.
    /// </summary>
    internal enum DiskHealthStatus { Good, Watch, Warning, Critical, InsufficientData }

    internal sealed class DiskAttribute {
        public string Id = "";
        public string Name = "";
        public string Value = "N/A";
        public string Raw = "";
        public string CurrentWorstThreshold = "";
        public DiskHealthStatus Status = DiskHealthStatus.InsufficientData;
        public string Explanation = "";
    }

    internal sealed class DiskPartitionInfo {
        public string Letter = "";
        public string Label = "";
        public string FileSystem = "";
        public long SizeBytes;
        public long FreeBytes = -1;
    }

    internal sealed class DiskHealthInfo {
        public int Index = -1;
        public string Model = "";
        public string Firmware = "";
        public string SerialMasked = "N/A";
        public string Bus = "N/A";
        public string Media = "N/A";
        public bool External;
        public long CapacityBytes;
        public string WindowsHealth = "N/A";
        public bool? PredictFailure;
        public int? TemperatureC;
        public int? WearUsedPercent;
        public int? AvailableSparePercent;
        public int? AvailableSpareThreshold;
        public long? PowerOnHours;
        public long? PowerCycles;
        public long? UnsafeShutdowns;
        public double? HostReadTb;
        public double? HostWriteTb;
        public long? MediaErrors;
        public string LinkSpeed = "N/A";
        public DiskHealthStatus Status = DiskHealthStatus.InsufficientData;
        public string Confidence = "Low";
        public string DataSource = "";
        public readonly List<string> Reasons = new List<string>();
        public readonly List<string> Recommendations = new List<string>();
        public readonly List<DiskAttribute> Attributes = new List<DiskAttribute>();
        public readonly List<DiskPartitionInfo> Partitions = new List<DiskPartitionInfo>();
        public readonly List<string> Notes = new List<string>();

        public string Title {
            get {
                string m = string.IsNullOrWhiteSpace(Model) ? "Disk" : Model.Trim();
                return (Index >= 0 ? "#" + Index + " · " : "") + m;
            }
        }
    }

    internal static class DiskHealthHelper {
        // ---------- small helpers ----------
        internal static string L(string en, string vn, string zh)
        {
            LanguageCode lang = OptionsHelper.CurrentOptions != null
                ? OptionsHelper.CurrentOptions.LanguageCode : LanguageCode.EN;
            if (lang == LanguageCode.VN) return vn;
            if (lang == LanguageCode.CN) return zh;
            return en;
        }

        internal static string StatusText(DiskHealthStatus s)
        {
            switch (s) {
                case DiskHealthStatus.Good: return L("Good", "Tốt", "良好");
                case DiskHealthStatus.Watch: return L("Watch", "Theo dõi", "关注");
                case DiskHealthStatus.Warning: return L("Warning", "Cảnh báo", "警告");
                case DiskHealthStatus.Critical: return L("Critical — back up now", "Nguy hiểm — sao lưu ngay", "危险 — 立即备份");
                default: return L("Insufficient data", "Không đủ dữ liệu", "数据不足");
            }
        }

        internal static string MaskSerial(string serial)
        {
            if (string.IsNullOrWhiteSpace(serial)) return "N/A";
            string s = serial.Trim().Trim('\0').Trim();
            if (s.Length <= 4) return "****";
            return "****" + s.Substring(s.Length - 4);
        }

        internal static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "N/A";
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            double v = bytes; int i = 0;
            while (v >= 1000 && i < u.Length - 1) { v /= 1000; i++; }
            return v.ToString(i == 0 ? "0" : "0.0", CultureInfo.InvariantCulture) + " " + u[i];
        }

        static string Num(long? v) { return v.HasValue ? v.Value.ToString("N0", CultureInfo.InvariantCulture) : "N/A"; }
        static string Num(int? v) { return v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : "N/A"; }

        static object Prop(ManagementBaseObject o, string name)
        {
            try { return o[name]; } catch { return null; }
        }
        static string PropStr(ManagementBaseObject o, string name)
        {
            object v = Prop(o, name);
            return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
        }
        static long PropLong(ManagementBaseObject o, string name, long fallback)
        {
            object v = Prop(o, name);
            if (v == null) return fallback;
            try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); }
            catch { return fallback; }
        }

        static List<ManagementBaseObject> Query(string scope, string wql)
        {
            var list = new List<ManagementBaseObject>();
            try {
                using (var searcher = new ManagementObjectSearcher(scope, wql))
                using (ManagementObjectCollection rows = searcher.Get())
                    foreach (ManagementBaseObject row in rows) list.Add(row);
            } catch { /* source unavailable: caller records N/A */ }
            return list;
        }

        // ---------- main collection ----------
        internal static List<DiskHealthInfo> Collect()
        {
            var disks = new List<DiskHealthInfo>();
            var byIndex = new Dictionary<int, DiskHealthInfo>();

            // 1) MSFT_PhysicalDisk: inventory + Windows health.
            foreach (ManagementBaseObject row in Query(
                @"root\Microsoft\Windows\Storage",
                "SELECT DeviceId, FriendlyName, SerialNumber, FirmwareVersion, BusType, MediaType, Size, HealthStatus, OperationalStatus, SpindleSpeed FROM MSFT_PhysicalDisk"))
            {
                int idx = (int)PropLong(row, "DeviceId", -1);
                var d = new DiskHealthInfo {
                    Index = idx,
                    Model = PropStr(row, "FriendlyName"),
                    Firmware = PropStr(row, "FirmwareVersion"),
                    SerialMasked = MaskSerial(PropStr(row, "SerialNumber")),
                    CapacityBytes = PropLong(row, "Size", 0),
                    Bus = BusName((int)PropLong(row, "BusType", 0)),
                    Media = MediaName((int)PropLong(row, "MediaType", 0),
                        PropLong(row, "SpindleSpeed", 0)),
                };
                d.External = d.Bus.IndexOf("USB", StringComparison.OrdinalIgnoreCase) >= 0;
                int health = (int)PropLong(row, "HealthStatus", 0);
                d.WindowsHealth = health == 0 ? "Healthy" : health == 1 ? "Warning"
                    : health == 2 ? "Unhealthy" : "Unknown";
                d.DataSource = "Windows Storage";
                disks.Add(d);
                if (idx >= 0) byIndex[idx] = d;
            }

            // 2) Win32_DiskDrive fills gaps (firmware/interface/model).
            foreach (ManagementBaseObject row in Query(@"root\CIMV2",
                "SELECT Index, Model, FirmwareRevision, SerialNumber, InterfaceType, Size FROM Win32_DiskDrive"))
            {
                int idx = (int)PropLong(row, "Index", -1);
                DiskHealthInfo d;
                if (!byIndex.TryGetValue(idx, out d)) {
                    d = new DiskHealthInfo { Index = idx, DataSource = "Win32_DiskDrive" };
                    disks.Add(d);
                    if (idx >= 0) byIndex[idx] = d;
                }
                if (string.IsNullOrWhiteSpace(d.Model)) d.Model = PropStr(row, "Model");
                if (string.IsNullOrWhiteSpace(d.Firmware)) d.Firmware = PropStr(row, "FirmwareRevision");
                if (d.SerialMasked == "N/A") d.SerialMasked = MaskSerial(PropStr(row, "SerialNumber"));
                if (d.CapacityBytes <= 0) d.CapacityBytes = PropLong(row, "Size", 0);
                string iface = PropStr(row, "InterfaceType");
                if ((d.Bus == "N/A" || d.Bus == "Unknown") && iface.Length > 0) d.Bus = iface;
                if (iface.IndexOf("USB", StringComparison.OrdinalIgnoreCase) >= 0) d.External = true;
            }

            // 3) Partitions + volumes.
            var volumes = new Dictionary<string, ManagementBaseObject>(StringComparer.OrdinalIgnoreCase);
            foreach (ManagementBaseObject v in Query(@"root\Microsoft\Windows\Storage",
                "SELECT DriveLetter, FileSystemLabel, FileSystem, Size, SizeRemaining FROM MSFT_Volume"))
            {
                string letter = PropStr(v, "DriveLetter");
                if (letter.Length > 0) volumes[letter.TrimEnd(':')] = v;
            }
            foreach (ManagementBaseObject p in Query(@"root\Microsoft\Windows\Storage",
                "SELECT DiskNumber, DriveLetter, Size FROM MSFT_Partition"))
            {
                int idx = (int)PropLong(p, "DiskNumber", -1);
                DiskHealthInfo d;
                if (!byIndex.TryGetValue(idx, out d)) continue;
                string letter = PropStr(p, "DriveLetter").TrimEnd(':');
                var part = new DiskPartitionInfo {
                    Letter = letter.Length > 0 ? letter + ":" : "",
                    SizeBytes = PropLong(p, "Size", 0)
                };
                ManagementBaseObject vol;
                if (letter.Length > 0 && volumes.TryGetValue(letter, out vol)) {
                    part.Label = PropStr(vol, "FileSystemLabel");
                    part.FileSystem = PropStr(vol, "FileSystem");
                    if (part.SizeBytes <= 0) part.SizeBytes = PropLong(vol, "Size", 0);
                    part.FreeBytes = PropLong(vol, "SizeRemaining", -1);
                }
                d.Partitions.Add(part);
            }

            // 4) Reliability counters (temperature/wear/hours/errors when exposed).
            foreach (ManagementBaseObject row in Query(@"root\Microsoft\Windows\Storage",
                "SELECT DeviceId, Temperature, Wear, PowerOnHours, ReadErrorsTotal, WriteErrorsTotal FROM MSFT_StorageReliabilityCounter"))
            {
                int idx = (int)PropLong(row, "DeviceId", -1);
                DiskHealthInfo d;
                if (!byIndex.TryGetValue(idx, out d)) continue;
                long temp = PropLong(row, "Temperature", -1);
                if (temp > 0 && temp < 150) d.TemperatureC = (int)temp;
                long wear = PropLong(row, "Wear", -1);
                if (wear >= 0 && wear <= 1000) d.WearUsedPercent = (int)wear;
                long hours = PropLong(row, "PowerOnHours", -1);
                if (hours > 0) d.PowerOnHours = hours;
                long readErr = PropLong(row, "ReadErrorsTotal", -1);
                long writeErr = PropLong(row, "WriteErrorsTotal", -1);
                if (readErr > 0 || writeErr > 0)
                    d.Attributes.Add(new DiskAttribute {
                        Id = "WIN", Name = L("Windows read/write errors", "Lỗi đọc/ghi Windows", "Windows 读写错误"),
                        Value = Num(readErr < 0 ? (long?)null : readErr) + " / " + Num(writeErr < 0 ? (long?)null : writeErr),
                        Status = DiskHealthStatus.Warning,
                        Explanation = L("Errors reported by the Windows storage stack.",
                            "Lỗi do tầng lưu trữ Windows báo.", "Windows 存储堆栈报告的错误。")
                    });
            }

            // 5) SMART failure prediction (classic ATA channel).
            var predictions = Query(@"root\WMI",
                "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus");
            foreach (ManagementBaseObject row in predictions) {
                object v = Prop(row, "PredictFailure");
                bool predict = v is bool && (bool)v;
                string instance = PropStr(row, "InstanceName");
                DiskHealthInfo match = null;
                foreach (DiskHealthInfo d in disks) {
                    string token = FirstToken(d.Model);
                    if (token.Length >= 3 &&
                        instance.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) { match = d; break; }
                }
                if (match == null && disks.Count == 1) match = disks[0];
                if (match != null) match.PredictFailure = predict;
                else if (predict)
                    foreach (DiskHealthInfo d in disks)
                        d.Notes.Add(L("A drive on this PC reports SMART failure prediction, but Windows did not map it to a specific disk.",
                            "Một ổ trên máy báo dự đoán hỏng SMART nhưng Windows không ánh xạ được tới ổ cụ thể.",
                            "本机一块磁盘报告 SMART 故障预测，但 Windows 未映射到具体磁盘。"));
            }

            // 6) Per-disk protocol health: NVMe log or ATA SMART.
            foreach (DiskHealthInfo d in disks) {
                if (d.Index < 0) continue;
                bool isNvme = d.Bus.IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0;
                bool got = false;
                if (isNvme) got = TryNvmeHealth(d);
                if (!got) got = TryAtaSmart(d);
                if (!got && isNvme) got = TryNvmeHealth(d);
                if (!got)
                    d.Notes.Add(d.External
                        ? L("Health data not exposed through this USB enclosure/bridge (SAT not supported or blocked). This does not mean the drive is failing; connect it directly or use an enclosure with SMART pass-through to read health.",
                            "Không đọc được dữ liệu sức khỏe qua hộp/cáp USB này (không hỗ trợ SAT hoặc bị chặn). Điều này không có nghĩa ổ hỏng; gắn trực tiếp hoặc dùng hộp hỗ trợ SMART pass-through để đọc.",
                            "无法通过此 USB 硬盘盒/桥接读取健康数据（不支持 SAT 或被阻止）。这不表示磁盘故障；请直连或使用支持 SMART 透传的硬盘盒。")
                        : L("SMART/NVMe health not exposed by this controller, RAID, or virtual disk. Capacity and Windows status above are still valid.",
                            "Controller, RAID hoặc ổ ảo không công khai SMART/NVMe health. Dung lượng và trạng thái Windows ở trên vẫn đúng.",
                            "此控制器、RAID 或虚拟磁盘未公开 SMART/NVMe 健康数据。上述容量与 Windows 状态仍有效。"));
            }

            // 7) Recent storage Event Log errors (system-wide evidence).
            int eventErrors = CountStorageEventErrors(7);
            foreach (DiskHealthInfo d in disks) {
                Assess(d);
                if (eventErrors > 0)
                    d.Notes.Add(L("Storage Event Log errors in the last 7 days (whole PC): ",
                        "Lỗi Event Log lưu trữ 7 ngày qua (toàn máy): ",
                        "最近 7 天存储事件日志错误（整机）：") + eventErrors);
            }
            disks.Sort((a, b) => a.Index.CompareTo(b.Index));
            return disks;
        }

        static string FirstToken(string model)
        {
            if (string.IsNullOrWhiteSpace(model)) return "";
            string[] parts = model.Trim().Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[0] : "";
        }

        static string BusName(int bus)
        {
            switch (bus) {
                case 1: return "SCSI"; case 2: return "ATAPI"; case 3: return "ATA";
                case 4: return "IEEE 1394"; case 5: return "SSA"; case 6: return "Fibre Channel";
                case 7: return "USB"; case 8: return "RAID"; case 9: return "iSCSI";
                case 10: return "SAS"; case 11: return "SATA"; case 12: return "SD";
                case 13: return "MMC"; case 14: return "Virtual"; case 15: return "File-backed virtual";
                case 16: return "Storage Spaces"; case 17: return "NVMe";
                default: return "Unknown";
            }
        }

        static string MediaName(int media, long spindle)
        {
            if (media == 3) return "HDD";
            if (media == 4) return "SSD";
            if (media == 5) return "SCM";
            if (spindle > 0) return "HDD";
            return "Unknown";
        }

        static int CountStorageEventErrors(int days)
        {
            int count = 0;
            try {
                using (var log = new EventLog("System")) {
                    DateTime since = DateTime.Now.AddDays(-days);
                    int scanned = 0;
                    for (int i = log.Entries.Count - 1; i >= 0 && scanned < 3000; i--, scanned++) {
                        EventLogEntry e = log.Entries[i];
                        if (e.TimeGenerated < since) break;
                        string src = e.Source ?? "";
                        if ((src.Equals("disk", StringComparison.OrdinalIgnoreCase) ||
                             src.Equals("Ntfs", StringComparison.OrdinalIgnoreCase) ||
                             src.Equals("volmgr", StringComparison.OrdinalIgnoreCase) ||
                             src.Equals("stornvme", StringComparison.OrdinalIgnoreCase) ||
                             src.Equals("storahci", StringComparison.OrdinalIgnoreCase)) &&
                            (e.EntryType == EventLogEntryType.Error ||
                             e.EntryType == EventLogEntryType.Warning))
                            count++;
                    }
                }
            } catch { }
            return count;
        }

        // ---------- NVMe Health Log ----------
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share,
            IntPtr sec, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle device, uint code,
            byte[] inBuf, int inSize, byte[] outBuf, int outSize,
            out int returned, IntPtr overlapped);

        const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, OPEN_EXISTING = 3;
        const uint IOCTL_STORAGE_QUERY_PROPERTY = 0x002D1400;
        const uint IOCTL_ATA_PASS_THROUGH = 0x0004D02C;
        const uint SMART_RCV_DRIVE_DATA = 0x0007C088;

        static SafeFileHandle OpenDrive(int index, bool write)
        {
            return CreateFile(@"\\.\PhysicalDrive" + index,
                GENERIC_READ | (write ? GENERIC_WRITE : 0),
                FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
        }

        static ulong U64(byte[] b, int off)
        {
            ulong v = 0;
            for (int i = 7; i >= 0; i--) v = (v << 8) | b[off + i];
            return v;
        }
        static long CapLong(ulong v) { return v > (ulong)long.MaxValue ? long.MaxValue : (long)v; }

        static bool TryNvmeHealth(DiskHealthInfo d)
        {
            try {
                using (SafeFileHandle h = OpenDrive(d.Index, false)) {
                    if (h.IsInvalid) return false;
                    // STORAGE_PROPERTY_QUERY(8) + STORAGE_PROTOCOL_SPECIFIC_DATA(40) + 512 log
                    byte[] buf = new byte[8 + 40 + 512];
                    BitConverter.GetBytes(50).CopyTo(buf, 0);   // StorageDeviceProtocolSpecificProperty
                    BitConverter.GetBytes(0).CopyTo(buf, 4);    // PropertyStandardQuery
                    int p = 8;
                    BitConverter.GetBytes(3).CopyTo(buf, p + 0);     // ProtocolTypeNvme
                    BitConverter.GetBytes(2).CopyTo(buf, p + 4);     // NVMeDataTypeLogPage
                    BitConverter.GetBytes(2).CopyTo(buf, p + 8);     // Health Information log 02h
                    BitConverter.GetBytes(0).CopyTo(buf, p + 12);
                    BitConverter.GetBytes(40).CopyTo(buf, p + 16);   // ProtocolDataOffset
                    BitConverter.GetBytes(512).CopyTo(buf, p + 20);  // ProtocolDataLength
                    int returned;
                    if (!DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY,
                            buf, buf.Length, buf, buf.Length, out returned, IntPtr.Zero))
                        return false;
                    int o = 8 + 40;
                    if (returned < o + 200) return false;
                    byte critical = buf[o];
                    int tempK = buf[o + 1] | (buf[o + 2] << 8);
                    if (tempK > 200 && tempK < 450) d.TemperatureC = tempK - 273;
                    d.AvailableSparePercent = buf[o + 3];
                    d.AvailableSpareThreshold = buf[o + 4];
                    d.WearUsedPercent = buf[o + 5];
                    d.HostReadTb = U64(buf, o + 32) * 512000.0 / 1e12;
                    d.HostWriteTb = U64(buf, o + 48) * 512000.0 / 1e12;
                    d.PowerCycles = CapLong(U64(buf, o + 112));
                    d.PowerOnHours = CapLong(U64(buf, o + 128));
                    d.UnsafeShutdowns = CapLong(U64(buf, o + 144));
                    d.MediaErrors = CapLong(U64(buf, o + 160));
                    long errorEntries = CapLong(U64(buf, o + 176));
                    if (d.Media == "Unknown") d.Media = "SSD";
                    if (d.Bus == "Unknown" || d.Bus == "N/A") d.Bus = "NVMe";
                    d.LinkSpeed = "NVMe (PCIe)";
                    d.DataSource = "NVMe Health Log";
                    d.Confidence = "High";
                    AddAttr(d, "NVMe", L("Critical warning", "Cảnh báo nghiêm trọng", "严重警告"),
                        critical == 0 ? "0" : "0x" + critical.ToString("X2"),
                        critical == 0 ? DiskHealthStatus.Good : DiskHealthStatus.Critical,
                        CriticalWarningText(critical));
                    AddAttr(d, "NVMe", L("Percentage used (wear)", "Phần trăm hao mòn đã dùng", "已用寿命百分比"),
                        d.WearUsedPercent + "%", WearStatus(d.WearUsedPercent),
                        L("Vendor estimate of rated write life consumed; can exceed 100%.",
                          "Ước lượng của hãng về tuổi thọ ghi đã dùng; có thể vượt 100%.",
                          "厂商对额定写入寿命消耗的估计；可超过 100%。"));
                    AddAttr(d, "NVMe", L("Available spare", "Block dự phòng còn lại", "可用备用块"),
                        d.AvailableSparePercent + "% (threshold " + d.AvailableSpareThreshold + "%)",
                        d.AvailableSparePercent <= d.AvailableSpareThreshold
                            ? DiskHealthStatus.Critical : DiskHealthStatus.Good,
                        L("Reserve blocks left for replacing worn areas.",
                          "Block dự phòng còn lại để thay vùng đã mòn.",
                          "用于替换磨损区域的剩余备用块。"));
                    AddAttr(d, "NVMe", L("Media / data integrity errors", "Lỗi bề mặt / toàn vẹn dữ liệu", "介质/数据完整性错误"),
                        Num(d.MediaErrors),
                        d.MediaErrors > 0 ? DiskHealthStatus.Critical : DiskHealthStatus.Good,
                        L("Unrecoverable data errors reported by the drive.",
                          "Lỗi dữ liệu không khôi phục được do ổ báo.",
                          "驱动器报告的不可恢复数据错误。"));
                    AddAttr(d, "NVMe", L("Error log entries", "Mục nhật ký lỗi", "错误日志条目"),
                        errorEntries.ToString(CultureInfo.InvariantCulture),
                        errorEntries > 0 ? DiskHealthStatus.Watch : DiskHealthStatus.Good,
                        L("Controller error log count; watch growth with media errors.",
                          "Số lỗi controller ghi; theo dõi tăng kèm lỗi bề mặt.",
                          "控制器错误日志计数；与介质错误一起增长需关注。"));
                    AddAttr(d, "NVMe", L("Unsafe shutdowns", "Tắt điện không an toàn", "不安全关机"),
                        Num(d.UnsafeShutdowns),
                        d.UnsafeShutdowns > 100 ? DiskHealthStatus.Watch : DiskHealthStatus.Good,
                        L("Power loss without clean shutdown; fast growth points to power/cabling.",
                          "Mất điện không tắt đúng cách; tăng nhanh gợi ý nguồn/cáp.",
                          "未正常关机的断电；快速增长提示电源/线缆问题。"));
                    return true;
                }
            } catch { return false; }
        }

        static string CriticalWarningText(byte v)
        {
            if (v == 0) return L("No critical warning bits set.", "Không có cờ cảnh báo nghiêm trọng.", "无严重警告位。");
            var parts = new List<string>();
            if ((v & 0x01) != 0) parts.Add(L("spare below threshold", "dự phòng dưới ngưỡng", "备用低于阈值"));
            if ((v & 0x02) != 0) parts.Add(L("temperature out of range", "nhiệt độ ngoài ngưỡng", "温度超限"));
            if ((v & 0x04) != 0) parts.Add(L("reliability degraded", "độ tin cậy giảm", "可靠性下降"));
            if ((v & 0x08) != 0) parts.Add(L("read-only mode", "chế độ chỉ đọc", "只读模式"));
            if ((v & 0x10) != 0) parts.Add(L("volatile backup failed", "sao lưu bộ nhớ đệm lỗi", "易失性备份失败"));
            return string.Join("; ", parts.ToArray());
        }

        static DiskHealthStatus WearStatus(int? used)
        {
            if (!used.HasValue) return DiskHealthStatus.InsufficientData;
            if (used.Value >= 100) return DiskHealthStatus.Critical;
            if (used.Value >= 90) return DiskHealthStatus.Warning;
            if (used.Value >= 80) return DiskHealthStatus.Watch;
            return DiskHealthStatus.Good;
        }

        static void AddAttr(DiskHealthInfo d, string id, string name, string value,
            DiskHealthStatus status, string explanation)
        {
            d.Attributes.Add(new DiskAttribute {
                Id = id, Name = name, Value = value, Status = status, Explanation = explanation
            });
        }

        // ---------- ATA SMART (SATA + USB SAT attempt) ----------
        static bool TryAtaSmart(DiskHealthInfo d)
        {
            byte[] data = AtaCommand(d.Index, 0xD0);       // SMART READ DATA
            if (data == null) return false;
            byte[] thresholds = AtaCommand(d.Index, 0xD1); // READ THRESHOLDS
            var thresh = new Dictionary<int, int>();
            if (thresholds != null)
                for (int i = 0; i < 30; i++) {
                    int off = 2 + i * 12;
                    if (off + 1 < thresholds.Length && thresholds[off] != 0)
                        thresh[thresholds[off]] = thresholds[off + 1];
                }
            int count = 0;
            for (int i = 0; i < 30; i++) {
                int off = 2 + i * 12;
                if (off + 11 >= data.Length) break;
                int id = data[off];
                if (id == 0) continue;
                int current = data[off + 3];
                int worst = data[off + 4];
                ulong raw = 0;
                for (int b = 5; b >= 0; b--) raw = (raw << 8) | data[off + 5 + b];
                int th;
                bool hasTh = thresh.TryGetValue(id, out th);
                var attr = new DiskAttribute {
                    Id = id.ToString(CultureInfo.InvariantCulture),
                    Name = SmartName(id),
                    Raw = raw.ToString(CultureInfo.InvariantCulture),
                    CurrentWorstThreshold = current + " / " + worst + " / " + (hasTh ? th.ToString() : "N/A"),
                    Value = InterpretSmart(d, id, current, raw),
                    Status = SmartStatus(id, current, hasTh ? th : -1, raw),
                    Explanation = SmartExplain(id)
                };
                d.Attributes.Add(attr);
                count++;
                ApplySmartKpi(d, id, current, raw);
            }
            if (count == 0) return false;
            d.DataSource = d.External ? "ATA SMART via USB (SAT)" : "ATA SMART";
            d.Confidence = d.External ? "Medium" : "High";
            if (d.Bus == "Unknown" || d.Bus == "N/A") d.Bus = d.External ? "USB (SATA)" : "SATA";
            return true;
        }

        static void ApplySmartKpi(DiskHealthInfo d, int id, int current, ulong raw)
        {
            string model = (d.Model ?? "").ToUpperInvariant();
            switch (id) {
                case 9: if (raw > 0 && raw < 1000000) d.PowerOnHours = (long)raw; break;
                case 12: if (raw > 0) d.PowerCycles = (long)raw; break;
                case 194: {
                    int t = (int)(raw & 0xFF);
                    if (t > 0 && t < 120) d.TemperatureC = t;
                    break;
                }
                case 177: // Samsung wear leveling: current = % life remaining
                    if (model.Contains("SAMSUNG") && current >= 0 && current <= 100)
                        d.WearUsedPercent = 100 - current;
                    break;
                case 231: // Intel/Kingston SSD life left: current = % remaining
                case 233: // Intel media wearout: current = % remaining
                    if ((model.Contains("INTEL") || model.Contains("KINGSTON")) &&
                        current >= 0 && current <= 100 && !d.WearUsedPercent.HasValue)
                        d.WearUsedPercent = 100 - current;
                    break;
                case 241: // Samsung host writes: raw = LBAs written (512 B)
                    if (model.Contains("SAMSUNG") && raw > 0)
                        d.HostWriteTb = raw * 512.0 / 1e12;
                    break;
                case 174:
                    if (raw > 0) d.UnsafeShutdowns = (long)raw;
                    break;
            }
        }

        static string InterpretSmart(DiskHealthInfo d, int id, int current, ulong raw)
        {
            switch (id) {
                case 9: return raw + L(" hours", " giờ", " 小时");
                case 194: return (raw & 0xFF) + " °C";
                case 177: case 231: case 233: return current + "%";
                case 241: {
                    string model = (d.Model ?? "").ToUpperInvariant();
                    if (model.Contains("SAMSUNG"))
                        return (raw * 512.0 / 1e12).ToString("0.00", CultureInfo.InvariantCulture) + " TB";
                    return L("raw (vendor units)", "raw (đơn vị hãng)", "原始值（厂商单位）");
                }
                default: return raw.ToString(CultureInfo.InvariantCulture);
            }
        }

        static DiskHealthStatus SmartStatus(int id, int current, int threshold, ulong raw)
        {
            if (threshold > 0 && current <= threshold) return DiskHealthStatus.Critical;
            switch (id) {
                case 197: case 198: case 187:
                    return raw > 0 ? DiskHealthStatus.Critical : DiskHealthStatus.Good;
                case 5: case 196: case 10: case 188: case 200:
                case 171: case 172: case 181: case 182:
                    return raw > 0 ? DiskHealthStatus.Warning : DiskHealthStatus.Good;
                case 199:
                    return raw > 0 ? DiskHealthStatus.Watch : DiskHealthStatus.Good;
                case 194: {
                    int t = (int)(raw & 0xFF);
                    if (t >= 65) return DiskHealthStatus.Warning;
                    if (t >= 55) return DiskHealthStatus.Watch;
                    return DiskHealthStatus.Good;
                }
                case 177: case 231: case 233:
                    return WearStatus(current >= 0 && current <= 100 ? 100 - current : (int?)null);
                default:
                    return DiskHealthStatus.Good;
            }
        }

        static string SmartName(int id)
        {
            switch (id) {
                case 1: return L("Raw read error rate", "Tỉ lệ lỗi đọc thô", "原始读取错误率");
                case 3: return L("Spin-up time", "Thời gian quay lên", "启动时间");
                case 4: return L("Start/stop count", "Số lần quay/dừng", "启停次数");
                case 5: return L("Reallocated sectors", "Sector hỏng đã thay thế", "重映射扇区");
                case 7: return L("Seek error rate", "Tỉ lệ lỗi định vị", "寻道错误率");
                case 9: return L("Power-on hours", "Giờ bật nguồn", "通电小时");
                case 10: return L("Spin retry count", "Số lần quay lại", "旋转重试");
                case 12: return L("Power cycle count", "Số lần cấp điện", "通电次数");
                case 171: return L("Program fail count", "Lỗi ghi block", "编程失败");
                case 172: return L("Erase fail count", "Lỗi xóa block", "擦除失败");
                case 174: return L("Unexpected power loss", "Mất điện bất ngờ", "意外断电");
                case 177: return L("Wear leveling / life", "Cân bằng mòn / tuổi thọ", "磨损均衡/寿命");
                case 181: return L("Program fail (total)", "Lỗi ghi (tổng)", "编程失败（总）");
                case 182: return L("Erase fail (total)", "Lỗi xóa (tổng)", "擦除失败（总）");
                case 187: return L("Reported uncorrectable errors", "Lỗi không sửa được", "报告的不可纠正错误");
                case 188: return L("Command timeout", "Lệnh quá hạn", "命令超时");
                case 193: return L("Load cycle count", "Số lần đỗ đầu đọc", "磁头加载次数");
                case 194: return L("Temperature", "Nhiệt độ", "温度");
                case 196: return L("Reallocation events", "Sự kiện thay sector", "重映射事件");
                case 197: return L("Current pending sectors", "Sector chờ xử lý", "当前待处理扇区");
                case 198: return L("Offline uncorrectable", "Sector không đọc được", "离线不可纠正");
                case 199: return L("UDMA CRC errors (cable)", "Lỗi CRC (cáp)", "UDMA CRC 错误（线缆）");
                case 200: return L("Write error rate", "Tỉ lệ lỗi ghi", "写入错误率");
                case 231: return L("SSD life left", "Tuổi thọ SSD còn lại", "SSD 剩余寿命");
                case 232: return L("Available reserved space", "Block dự phòng còn lại", "可用保留空间");
                case 233: return L("Media wearout indicator", "Chỉ số mòn NAND", "介质磨损指示");
                case 241: return L("Host writes", "Dữ liệu máy đã ghi", "主机写入");
                case 242: return L("Host reads", "Dữ liệu máy đã đọc", "主机读取");
                case 249: return L("NAND writes", "Dữ liệu ghi xuống NAND", "NAND 写入");
                default: return L("Vendor attribute ", "Thuộc tính hãng ", "厂商属性 ") + id;
            }
        }

        static string SmartExplain(int id)
        {
            switch (id) {
                case 5: return L("Bad sectors replaced by spares. Above zero: back up and watch growth.",
                    "Sector hỏng đã thay bằng dự phòng. Trên 0: sao lưu và theo dõi tăng.",
                    "坏扇区已被备用替换。大于 0：备份并关注增长。");
                case 197: case 198:
                    return L("Sectors that cannot be read reliably. Back up before any repair scan.",
                        "Sector không đọc tin cậy được. Sao lưu trước mọi quét sửa.",
                        "无法可靠读取的扇区。任何修复扫描前先备份。");
                case 199: return L("Transfer errors, usually SATA cable/port. Old count never resets.",
                    "Lỗi truyền, thường do cáp/cổng SATA. Số cũ không tự về 0.",
                    "传输错误，通常是 SATA 线缆/端口。旧计数不会清零。");
                case 194: return L("Drive temperature. Sustained high heat shortens life.",
                    "Nhiệt độ ổ. Nóng kéo dài làm giảm tuổi thọ.", "驱动器温度。持续高温缩短寿命。");
                case 9: return L("Total powered hours; context only, not a failure verdict.",
                    "Tổng giờ có điện; chỉ là bối cảnh, không kết luận hỏng.",
                    "总通电小时；仅作背景，不判定故障。");
                case 177: case 231: case 233:
                    return L("Vendor wear indicator; direction/units vary by brand, unknown models are not guessed.",
                        "Chỉ số mòn của hãng; chiều/đơn vị tùy hãng, model lạ không đoán.",
                        "厂商磨损指示；方向/单位因品牌而异，未知型号不猜测。");
                default: return L("Raw value is vendor-specific; compare with threshold and trend.",
                    "Raw tùy hãng; so với ngưỡng và xu hướng.", "原始值因厂商而异；与阈值和趋势比较。");
            }
        }

        // ATA pass-through first (works via many USB SAT bridges),
        // then classic SMART_RCV_DRIVE_DATA for internal SATA.
        static byte[] AtaCommand(int drive, byte feature)
        {
            byte[] viaPt = AtaPassThrough(drive, feature);
            if (viaPt != null) return viaPt;
            return SmartRcv(drive, feature);
        }

        static byte[] AtaPassThrough(int drive, byte feature)
        {
            try {
                using (SafeFileHandle h = OpenDrive(drive, true)) {
                    if (h.IsInvalid) return null;
                    int header = IntPtr.Size == 8 ? 48 : 40;
                    byte[] buf = new byte[header + 512];
                    BitConverter.GetBytes((ushort)header).CopyTo(buf, 0);
                    BitConverter.GetBytes((ushort)0x0003).CopyTo(buf, 2); // DRDY + DATA_IN
                    BitConverter.GetBytes(512).CopyTo(buf, 8);            // DataTransferLength
                    BitConverter.GetBytes(10).CopyTo(buf, 12);            // TimeOutValue s
                    if (IntPtr.Size == 8) BitConverter.GetBytes((long)header).CopyTo(buf, 24);
                    else BitConverter.GetBytes(header).CopyTo(buf, 20);
                    int tf = header - 8; // CurrentTaskFile
                    buf[tf + 0] = feature;
                    buf[tf + 1] = 1;      // sector count
                    buf[tf + 2] = 0;      // LBA low
                    buf[tf + 3] = 0x4F;   // LBA mid (SMART signature)
                    buf[tf + 4] = 0xC2;   // LBA high
                    buf[tf + 5] = 0xA0;   // device
                    buf[tf + 6] = 0xB0;   // SMART command
                    int returned;
                    if (!DeviceIoControl(h, IOCTL_ATA_PASS_THROUGH,
                            buf, buf.Length, buf, buf.Length, out returned, IntPtr.Zero))
                        return null;
                    // Error register in returned task file means failure.
                    if (buf[tf + 0] != 0) return null;
                    byte[] data = new byte[512];
                    Array.Copy(buf, header, data, 0, 512);
                    return LooksLikeSmart(data) ? data : null;
                }
            } catch { return null; }
        }

        static byte[] SmartRcv(int drive, byte feature)
        {
            try {
                using (SafeFileHandle h = OpenDrive(drive, true)) {
                    if (h.IsInvalid) return null;
                    byte[] inBuf = new byte[32 + 512];
                    BitConverter.GetBytes(512).CopyTo(inBuf, 0);
                    inBuf[4] = feature;   // bFeaturesReg
                    inBuf[5] = 1;         // bSectorCountReg
                    inBuf[6] = 0;         // bSectorNumberReg
                    inBuf[7] = 0x4F;      // bCylLowReg
                    inBuf[8] = 0xC2;      // bCylHighReg
                    inBuf[9] = (byte)(0xA0 | ((drive & 1) << 4));
                    inBuf[10] = 0xB0;     // bCommandReg SMART
                    inBuf[12] = (byte)drive;
                    byte[] outBuf = new byte[16 + 512];
                    int returned;
                    if (!DeviceIoControl(h, SMART_RCV_DRIVE_DATA,
                            inBuf, inBuf.Length, outBuf, outBuf.Length, out returned, IntPtr.Zero))
                        return null;
                    byte[] data = new byte[512];
                    Array.Copy(outBuf, 16, data, 0, 512);
                    return LooksLikeSmart(data) ? data : null;
                }
            } catch { return null; }
        }

        static bool LooksLikeSmart(byte[] data)
        {
            int ids = 0;
            for (int i = 0; i < 30; i++) {
                int id = data[2 + i * 12];
                if (id != 0 && id != 0xFF) ids++;
            }
            return ids >= 3;
        }

        // ---------- assessment ----------
        static void Assess(DiskHealthInfo d)
        {
            var status = DiskHealthStatus.Good;
            bool hasHealthData = d.Attributes.Count > 0 || d.WearUsedPercent.HasValue ||
                d.PredictFailure.HasValue || d.TemperatureC.HasValue;
            void Raise(DiskHealthStatus s, string reason)
            {
                if (s > status && s != DiskHealthStatus.InsufficientData) status = s;
                if (!string.IsNullOrEmpty(reason) && !d.Reasons.Contains(reason))
                    d.Reasons.Add(reason);
            }

            if (d.PredictFailure == true)
                Raise(DiskHealthStatus.Critical, L("SMART failure predicted by the drive.",
                    "Ổ dự báo sắp hỏng (SMART).", "驱动器预测即将故障（SMART）。"));
            if (d.WindowsHealth == "Unhealthy")
                Raise(DiskHealthStatus.Critical, L("Windows reports this disk Unhealthy.",
                    "Windows báo ổ không khỏe.", "Windows 报告此磁盘不健康。"));
            else if (d.WindowsHealth == "Warning")
                Raise(DiskHealthStatus.Warning, L("Windows reports this disk Warning.",
                    "Windows báo ổ cảnh báo.", "Windows 报告此磁盘警告。"));
            if (d.MediaErrors > 0)
                Raise(DiskHealthStatus.Critical, L("Media/data integrity errors present.",
                    "Có lỗi bề mặt/toàn vẹn dữ liệu.", "存在介质/数据完整性错误。"));
            DiskHealthStatus wear = WearStatus(d.WearUsedPercent);
            if (wear == DiskHealthStatus.Critical || wear == DiskHealthStatus.Warning ||
                wear == DiskHealthStatus.Watch)
                Raise(wear, L("Wear used: ", "Hao mòn đã dùng: ", "已用磨损：") + d.WearUsedPercent + "%");
            if (d.AvailableSparePercent.HasValue && d.AvailableSpareThreshold.HasValue &&
                d.AvailableSparePercent.Value <= d.AvailableSpareThreshold.Value)
                Raise(DiskHealthStatus.Critical, L("Available spare at/below threshold.",
                    "Block dự phòng ở/dưới ngưỡng.", "可用备用块达到/低于阈值。"));
            if (d.TemperatureC.HasValue && d.TemperatureC.Value >= 70)
                Raise(DiskHealthStatus.Warning, L("High temperature: ", "Nhiệt độ cao: ", "温度过高：") + d.TemperatureC + " °C");
            else if (d.TemperatureC.HasValue && d.TemperatureC.Value >= 60)
                Raise(DiskHealthStatus.Watch, L("Warm drive: ", "Ổ khá nóng: ", "驱动器偏热：") + d.TemperatureC + " °C");
            foreach (DiskAttribute a in d.Attributes) {
                if (a.Status == DiskHealthStatus.Critical || a.Status == DiskHealthStatus.Warning)
                    Raise(a.Status, a.Name + ": " + a.Value);
                else if (a.Status == DiskHealthStatus.Watch && a.Id == "199")
                    Raise(DiskHealthStatus.Watch, L("CRC errors suggest cable/port issues.",
                        "Lỗi CRC gợi ý cáp/cổng.", "CRC 错误提示线缆/端口问题。"));
            }
            foreach (DiskPartitionInfo p in d.Partitions) {
                if (p.SizeBytes > 0 && p.FreeBytes >= 0) {
                    double freePct = 100.0 * p.FreeBytes / p.SizeBytes;
                    if (freePct < 10)
                        Raise(DiskHealthStatus.Warning, (p.Letter.Length > 0 ? p.Letter + " " : "") +
                            L("almost full (", "gần đầy (", "几乎已满（") +
                            freePct.ToString("0", CultureInfo.InvariantCulture) + "% free)");
                    else if (freePct < 15)
                        Raise(DiskHealthStatus.Watch, (p.Letter.Length > 0 ? p.Letter + " " : "") +
                            L("low free space (", "sắp đầy (", "可用空间低（") +
                            freePct.ToString("0", CultureInfo.InvariantCulture) + "% free)");
                }
            }

            if (!hasHealthData && status == DiskHealthStatus.Good) {
                d.Status = DiskHealthStatus.InsufficientData;
                d.Confidence = "Low";
                d.Reasons.Add(L("No SMART/NVMe health data exposed by this bus/controller.",
                    "Bus/controller không công khai dữ liệu SMART/NVMe.",
                    "此总线/控制器未公开 SMART/NVMe 健康数据。"));
            } else {
                d.Status = status;
                if (d.Confidence == "Low" && d.Attributes.Count > 0) d.Confidence = "Medium";
            }
            if (d.Reasons.Count == 0)
                d.Reasons.Add(L("No warning signs in the data exposed by this drive.",
                    "Không dấu hiệu cảnh báo trong dữ liệu ổ công khai.",
                    "驱动器公开数据中无警告迹象。"));

            // Recommendations
            if (d.Status == DiskHealthStatus.Critical) {
                d.Recommendations.Add(L("Back up important data now, then plan drive replacement.",
                    "Sao lưu dữ liệu quan trọng ngay, rồi lên kế hoạch thay ổ.",
                    "立即备份重要数据，然后计划更换驱动器。"));
                d.Recommendations.Add(L("Avoid heavy scans/benchmarks until backup is done.",
                    "Tránh quét nặng/benchmark tới khi sao lưu xong.",
                    "备份完成前避免重扫描/基准测试。"));
            } else if (d.Status == DiskHealthStatus.Warning) {
                d.Recommendations.Add(L("Back up, then monitor weekly and plan replacement.",
                    "Sao lưu, theo dõi hằng tuần và lên kế hoạch thay ổ.",
                    "备份，每周监控并计划更换。"));
            } else if (d.Status == DiskHealthStatus.Watch) {
                d.Recommendations.Add(L("Check cooling/cabling and re-check in a few weeks.",
                    "Kiểm tra tản nhiệt/cáp và kiểm tra lại sau vài tuần.",
                    "检查散热/线缆，几周后复查。"));
            } else if (d.Status == DiskHealthStatus.InsufficientData) {
                d.Recommendations.Add(d.External
                    ? L("Use an enclosure with SMART pass-through (SAT) or connect the drive directly to read health.",
                        "Dùng hộp hỗ trợ SMART pass-through (SAT) hoặc gắn trực tiếp để đọc sức khỏe.",
                        "使用支持 SMART 透传（SAT）的硬盘盒或直连以读取健康数据。")
                    : L("Check health with the vendor tool; keep backups regardless.",
                        "Kiểm tra bằng công cụ hãng; vẫn duy trì sao lưu.",
                        "使用厂商工具检查；无论如何保持备份。"));
            } else {
                d.Recommendations.Add(L("Healthy signs; keep regular backups (3-2-1).",
                    "Dấu hiệu tốt; duy trì sao lưu định kỳ (3-2-1).",
                    "迹象良好；保持定期备份（3-2-1）。"));
            }
        }

        // ---------- export (serial always masked) ----------
        internal static string ExportJson(List<DiskHealthInfo> disks)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"generated\": \"").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("\",\n  \"disks\": [");
            for (int i = 0; i < disks.Count; i++) {
                DiskHealthInfo d = disks[i];
                if (i > 0) sb.Append(",");
                sb.Append("\n    {");
                Field(sb, "index", d.Index.ToString(CultureInfo.InvariantCulture), true);
                Field(sb, "model", Json(d.Model), false);
                Field(sb, "firmware", Json(d.Firmware), false);
                Field(sb, "serialMasked", Json(d.SerialMasked), false);
                Field(sb, "bus", Json(d.Bus), false);
                Field(sb, "media", Json(d.Media), false);
                Field(sb, "capacityBytes", d.CapacityBytes.ToString(CultureInfo.InvariantCulture), false);
                Field(sb, "status", Json(StatusText(d.Status)), false);
                Field(sb, "temperatureC", Num(d.TemperatureC), false);
                Field(sb, "wearUsedPercent", Num(d.WearUsedPercent), false);
                Field(sb, "powerOnHours", Num(d.PowerOnHours), false);
                Field(sb, "hostWriteTb", d.HostWriteTb.HasValue
                    ? d.HostWriteTb.Value.ToString("0.00", CultureInfo.InvariantCulture) : "null", false);
                sb.Append(",\n      \"reasons\": [");
                for (int r = 0; r < d.Reasons.Count; r++) {
                    if (r > 0) sb.Append(", ");
                    sb.Append(Json(d.Reasons[r]));
                }
                sb.Append("]\n    }");
            }
            sb.Append("\n  ]\n}\n");
            return sb.ToString();
        }

        static void Field(StringBuilder sb, string name, string value, bool first)
        {
            sb.Append(first ? "\n      " : ",\n      ").Append('"').Append(name).Append("\": ").Append(value);
        }
        static string Json(string s)
        {
            if (s == null) s = "";
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"")
                .Replace("\r", " ").Replace("\n", " ") + "\"";
        }

        internal static string ExportCsv(List<DiskHealthInfo> disks)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Index,Model,Firmware,SerialMasked,Bus,Media,Capacity,Status,TempC,WearUsedPct,PowerOnHours,PowerCycles,UnsafeShutdowns,HostReadTB,HostWriteTB,MediaErrors,WindowsHealth,Source,Confidence");
            foreach (DiskHealthInfo d in disks) {
                sb.Append(d.Index).Append(',').Append(Csv(d.Model)).Append(',').Append(Csv(d.Firmware)).Append(',')
                  .Append(Csv(d.SerialMasked)).Append(',').Append(Csv(d.Bus)).Append(',').Append(Csv(d.Media)).Append(',')
                  .Append(Csv(FormatBytes(d.CapacityBytes))).Append(',').Append(Csv(StatusText(d.Status))).Append(',')
                  .Append(Num(d.TemperatureC)).Append(',').Append(Num(d.WearUsedPercent)).Append(',')
                  .Append(Num(d.PowerOnHours)).Append(',').Append(Num(d.PowerCycles)).Append(',')
                  .Append(Num(d.UnsafeShutdowns)).Append(',')
                  .Append(d.HostReadTb.HasValue ? d.HostReadTb.Value.ToString("0.00", CultureInfo.InvariantCulture) : "N/A").Append(',')
                  .Append(d.HostWriteTb.HasValue ? d.HostWriteTb.Value.ToString("0.00", CultureInfo.InvariantCulture) : "N/A").Append(',')
                  .Append(Num(d.MediaErrors)).Append(',').Append(Csv(d.WindowsHealth)).Append(',')
                  .Append(Csv(d.DataSource)).Append(',').Append(Csv(d.Confidence)).AppendLine();
            }
            return sb.ToString();
        }

        static string Csv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0
                ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        internal static string ExportHtml(List<DiskHealthInfo> disks)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Disk Health</title>");
            sb.Append("<style>body{font-family:Segoe UI,Arial,sans-serif;margin:24px;color:#1c2430}" +
                "table{border-collapse:collapse;margin:8px 0 20px}td,th{border:1px solid #ccd;padding:6px 10px;text-align:left}" +
                "h2{margin-bottom:4px}.muted{color:#667}</style></head><body>");
            sb.Append("<h1>").Append(Html(L("Disk Health Report", "Báo cáo sức khỏe ổ cứng", "磁盘健康报告"))).Append("</h1>");
            sb.Append("<p class=\"muted\">").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
              .Append(" · ").Append(Html(L("Serial numbers masked. N/A = not exposed by the drive/bus.",
                    "Số serial đã che. N/A = ổ/bus không công khai.",
                    "序列号已遮罩。N/A = 驱动器/总线未公开。"))).Append("</p>");
            foreach (DiskHealthInfo d in disks) {
                sb.Append("<h2>").Append(Html(d.Title)).Append(" — ").Append(Html(StatusText(d.Status))).Append("</h2>");
                sb.Append("<p>").Append(Html(d.Bus)).Append(" · ").Append(Html(d.Media)).Append(" · ")
                  .Append(FormatBytes(d.CapacityBytes)).Append(" · Firmware ").Append(Html(
                      string.IsNullOrEmpty(d.Firmware) ? "N/A" : d.Firmware))
                  .Append(" · Serial ").Append(Html(d.SerialMasked)).Append("</p>");
                sb.Append("<p>").Append(Html(string.Join(" ", d.Reasons.ToArray()))).Append("</p>");
                sb.Append("<p><i>").Append(Html(string.Join(" ", d.Recommendations.ToArray()))).Append("</i></p>");
                if (d.Attributes.Count > 0) {
                    sb.Append("<table><tr><th>ID</th><th>Attribute</th><th>Value</th><th>Raw</th><th>Cur/Worst/Thr</th><th>Status</th></tr>");
                    foreach (DiskAttribute a in d.Attributes)
                        sb.Append("<tr><td>").Append(Html(a.Id)).Append("</td><td>").Append(Html(a.Name))
                          .Append("</td><td>").Append(Html(a.Value)).Append("</td><td>").Append(Html(a.Raw))
                          .Append("</td><td>").Append(Html(a.CurrentWorstThreshold)).Append("</td><td>")
                          .Append(Html(StatusText(a.Status))).Append("</td></tr>");
                    sb.Append("</table>");
                }
                if (d.Partitions.Count > 0) {
                    sb.Append("<table><tr><th>Partition</th><th>Label</th><th>FS</th><th>Size</th><th>Free</th></tr>");
                    foreach (DiskPartitionInfo p in d.Partitions)
                        sb.Append("<tr><td>").Append(Html(p.Letter)).Append("</td><td>").Append(Html(p.Label))
                          .Append("</td><td>").Append(Html(p.FileSystem)).Append("</td><td>")
                          .Append(FormatBytes(p.SizeBytes)).Append("</td><td>")
                          .Append(p.FreeBytes >= 0 ? FormatBytes(p.FreeBytes) : "N/A").Append("</td></tr>");
                    sb.Append("</table>");
                }
            }
            sb.Append("</body></html>");
            return sb.ToString();
        }

        static string Html(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                    .Replace("\"", "&quot;");
        }
    }
}
