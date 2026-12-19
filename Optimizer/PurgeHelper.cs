using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// Read-only physical-disk enumeration for the Secure Erase Purge
    /// guidance section. This is the only file that queries raw disk
    /// inventory (WMI: Win32_DiskDrive, MSFT_PhysicalDisk / MSFT_Disk /
    /// MSFT_Partition, Win32_DiskPartition, Win32_EncryptableVolume).
    ///
    /// It deliberately contains NO erase code: no DeviceIoControl, no
    /// ATA/NVMe pass-through, no sanitize command, no volume format, no
    /// key-protector change. Direct ATA/NVMe sanitize from user mode is
    /// not implemented (USB bridges / RAID / virtual disks can block or
    /// mistranslate such commands, and a success reply through a bridge
    /// is not proof the NAND was sanitized). The only Purge path this
    /// app offers is a guided, operator-executed BitLocker crypto-erase
    /// for eligible secondary drives, documented with an attested
    /// record (executedByThisApp = false), plus manufacturer/BIOS
    /// guidance. Hard blocks below have no override: not in the UI, not
    /// in config, not via /unsafe.
    /// </summary>
    internal sealed class PurgeBlock {
        // English template (I18n key) plus one optional argument, so the
        // panel can localize the reason without string matching.
        public string Template { get; set; } = string.Empty;
        public string Arg { get; set; } = string.Empty;
        public PurgeBlock(string template) { Template = template; }
        public PurgeBlock(string template, string arg) { Template = template; Arg = arg ?? string.Empty; }
    }

    internal sealed class PurgeVolumeInfo {
        public string Letter { get; set; } = string.Empty;       // "D:" or "" (no letter)
        public string Label { get; set; } = string.Empty;
        public string FileSystem { get; set; } = string.Empty;
        public long SizeBytes { get; set; } = -1;
        public string PartitionType { get; set; } = string.Empty;
        public bool IsSystemPartition { get; set; }
        public bool IsBootPartition { get; set; }
        // Win32_EncryptableVolume: -1 unknown/N/A, 0 protection off, 1 on.
        public int BitLockerProtection { get; set; } = -1;
        // EncryptionMethod: -1 unknown, 0 none, 1..7 see BitLockerMethodText.
        public int BitLockerMethod { get; set; } = -1;
        public bool BitLockerEligible {
            get { return Letter.Length > 0 && BitLockerProtection == 1 && BitLockerMethod > 0; }
        }
    }

    internal sealed class PurgeDiskInfo {
        public int Index { get; set; } = -1;
        public string Model { get; set; } = string.Empty;
        public string Serial { get; set; } = string.Empty;
        public long SizeBytes { get; set; } = -1;
        public string Bus { get; set; } = "N/A";
        public int BusType { get; set; } = -1;                    // MSFT_PhysicalDisk BusType, -1 unknown
        public string MediaType { get; set; } = "N/A";            // HDD / SSD / SCM / N/A
        public string Health { get; set; } = "N/A";
        public bool? Removable { get; set; }
        public bool IsUsbEnclosure { get; set; }                  // USB-attached fixed disk (bridge warning)
        public List<PurgeVolumeInfo> Volumes { get; set; } = new List<PurgeVolumeInfo>();
        public List<PurgeBlock> Blocks { get; set; } = new List<PurgeBlock>();
        public List<string> CapabilityKeys { get; set; } = new List<string>();
        public bool IsBlocked { get { return Blocks.Count > 0; } }
        public List<PurgeVolumeInfo> BitLockerVolumes {
            get {
                List<PurgeVolumeInfo> list = new List<PurgeVolumeInfo>();
                foreach (PurgeVolumeInfo v in Volumes)
                    if (v.BitLockerEligible) list.Add(v);
                return list;
            }
        }
        // Guided BitLocker crypto-erase may be offered only when nothing
        // hard-blocks the disk AND at least one volume is BitLocker
        // protected. Everything else is guidance + attested record.
        public bool GuidedEligible { get { return !IsBlocked && BitLockerVolumes.Count > 0; } }
    }

    internal static class PurgeHelper {
        // ------------------------------------------------------------------
        // Gating inputs (panel combines these; all are required)
        // ------------------------------------------------------------------
        // Exact /unsafe switch only. Program.UNSAFE_MODE is also set by
        // /config=..., which must not silently unlock the Purge section.
        internal static bool LaunchedWithUnsafeSwitch()
        {
            try {
                foreach (string arg in Environment.GetCommandLineArgs())
                    if (string.Equals((arg ?? string.Empty).Trim(), "/unsafe",
                            StringComparison.OrdinalIgnoreCase))
                        return true;
            } catch (Exception ex) {
                Logger.LogError("PurgeHelper.UnsafeSwitch", "Command line unreadable.", ex.GetType().Name);
            }
            return false;
        }

        internal static bool IsAdministrator()
        {
            try { return Utilities.IsAdmin(); }
            catch (Exception ex) {
                Logger.LogError("PurgeHelper.IsAdmin", "Admin check failed.", ex.GetType().Name);
                return false;
            }
        }

        // ------------------------------------------------------------------
        // Enumeration (read-only; call on a background thread)
        // ------------------------------------------------------------------
        internal static List<PurgeDiskInfo> Enumerate()
        {
            Dictionary<int, PurgeDiskInfo> disks = new Dictionary<int, PurgeDiskInfo>();
            Dictionary<int, string> interfaceByIndex = new Dictionary<int, string>();
            Dictionary<int, string> mediaStringByIndex = new Dictionary<int, string>();
            Dictionary<int, int> partitionCountByIndex = new Dictionary<int, int>();
            Dictionary<int, bool> clusteredByIndex = new Dictionary<int, bool>();
            Dictionary<int, bool> offlineByIndex = new Dictionary<int, bool>();
            HashSet<int> dynamicIndexes = new HashSet<int>();
            HashSet<int> bootPartitionIndexes = new HashSet<int>();

            // Win32_DiskDrive: index/model/serial/size/interface/media.
            foreach (Dictionary<string, object> row in Query(null,
                "SELECT Index, Model, SerialNumber, Size, InterfaceType, MediaType, Partitions FROM Win32_DiskDrive"))
            {
                int index = ToInt(row["Index"], -1);
                if (index < 0) continue;
                PurgeDiskInfo disk = GetOrAdd(disks, index);
                disk.Model = Clean(Str(row["Model"]));
                disk.Serial = CleanSerial(Str(row["SerialNumber"]));
                disk.SizeBytes = ToLong(row["Size"], -1);
                interfaceByIndex[index] = Clean(Str(row["InterfaceType"]));
                mediaStringByIndex[index] = Clean(Str(row["MediaType"]));
                partitionCountByIndex[index] = ToInt(row["Partitions"], -1);
            }

            // MSFT_PhysicalDisk: bus/media/health (Windows 8+ Storage WMI).
            foreach (Dictionary<string, object> row in Query(@"root\Microsoft\Windows\Storage",
                "SELECT DeviceId, FriendlyName, SerialNumber, Size, BusType, MediaType, HealthStatus FROM MSFT_PhysicalDisk"))
            {
                int index;
                if (!int.TryParse(Clean(Str(row["DeviceId"])), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out index)) continue;
                PurgeDiskInfo disk = GetOrAdd(disks, index);
                if (disk.Model.Length == 0) disk.Model = Clean(Str(row["FriendlyName"]));
                if (disk.Serial.Length == 0) disk.Serial = CleanSerial(Str(row["SerialNumber"]));
                if (disk.SizeBytes < 0) disk.SizeBytes = ToLong(row["Size"], -1);
                disk.BusType = ToInt(row["BusType"], -1);
                disk.Bus = BusText(disk.BusType);
                disk.MediaType = MediaText(ToInt(row["MediaType"], 0));
                disk.Health = HealthText(ToInt(row["HealthStatus"], -1));
            }

            // MSFT_Disk: system/boot/clustered/offline flags (union signal).
            HashSet<int> systemDiskIndexes = new HashSet<int>();
            foreach (Dictionary<string, object> row in Query(@"root\Microsoft\Windows\Storage",
                "SELECT Number, IsSystem, IsBoot, IsClustered, IsOffline FROM MSFT_Disk"))
            {
                int index = ToInt(row["Number"], -1);
                if (index < 0) continue;
                GetOrAdd(disks, index);
                if (ToBool(row["IsSystem"]) || ToBool(row["IsBoot"]))
                    systemDiskIndexes.Add(index);
                clusteredByIndex[index] = ToBool(row["IsClustered"]);
                offlineByIndex[index] = ToBool(row["IsOffline"]);
            }

            // Win32_DiskPartition: dynamic (LDM) + boot partition signals.
            foreach (Dictionary<string, object> row in Query(null,
                "SELECT DiskIndex, Type, BootPartition FROM Win32_DiskPartition"))
            {
                int index = ToInt(row["DiskIndex"], -1);
                if (index < 0) continue;
                string type = Clean(Str(row["Type"]));
                if (type.IndexOf("Logical Disk Manager", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.IndexOf("LDM", StringComparison.OrdinalIgnoreCase) >= 0)
                    dynamicIndexes.Add(index);
                if (ToBool(row["BootPartition"])) bootPartitionIndexes.Add(index);
            }

            // MSFT_Partition: letters, sizes, types, system/boot flags.
            foreach (Dictionary<string, object> row in Query(@"root\Microsoft\Windows\Storage",
                "SELECT DiskNumber, DriveLetter, Size, Type, GptType, IsSystem, IsBoot FROM MSFT_Partition"))
            {
                int index = ToInt(row["DiskNumber"], -1);
                if (index < 0) continue;
                PurgeDiskInfo disk = GetOrAdd(disks, index);
                string letter = LetterText(row["DriveLetter"]);
                string type = Clean(Str(row["Type"]));
                string gptType = Clean(Str(row["GptType"]));
                if (type.IndexOf("LDM", StringComparison.OrdinalIgnoreCase) >= 0)
                    dynamicIndexes.Add(index);
                PurgeVolumeInfo volume = new PurgeVolumeInfo {
                    Letter = letter,
                    SizeBytes = ToLong(row["Size"], -1),
                    PartitionType = type.Length > 0 ? type : gptType,
                    IsSystemPartition = ToBool(row["IsSystem"]) ||
                        gptType.IndexOf("c12a7328-f81f-11d2-ba4b-00a0c93ec93b",
                            StringComparison.OrdinalIgnoreCase) >= 0,
                    IsBootPartition = ToBool(row["IsBoot"])
                };
                disk.Volumes.Add(volume);
            }

            // Volume label/filesystem + removable signal via DriveInfo.
            Dictionary<string, DriveInfo> drives = new Dictionary<string, DriveInfo>(
                StringComparer.OrdinalIgnoreCase);
            try {
                foreach (DriveInfo drive in DriveInfo.GetDrives()) {
                    string name = (drive.Name ?? string.Empty).TrimEnd('\\', '/');
                    if (name.Length >= 2) drives[name.Substring(0, 2)] = drive;
                }
            } catch (Exception ex) {
                Logger.LogError("PurgeHelper.Drives", "DriveInfo enumeration failed.", ex.GetType().Name);
            }

            // BitLocker per volume (read-only properties only; key
            // protectors are never enumerated or touched here).
            Dictionary<string, int[]> bitLocker = new Dictionary<string, int[]>(
                StringComparer.OrdinalIgnoreCase);
            foreach (Dictionary<string, object> row in Query(
                @"root\CIMV2\Security\MicrosoftVolumeEncryption",
                "SELECT DriveLetter, ProtectionStatus, EncryptionMethod FROM Win32_EncryptableVolume"))
            {
                string letter = Clean(Str(row["DriveLetter"]));
                if (letter.Length < 2) continue;
                bitLocker[letter.Substring(0, 2)] = new[] {
                    ToInt(row["ProtectionStatus"], -1),
                    ToInt(row["EncryptionMethod"], -1)
                };
            }

            Dictionary<string, string> protectedLetters = ProtectedLetters();

            List<PurgeDiskInfo> result = new List<PurgeDiskInfo>(disks.Values);
            result.Sort((a, b) => a.Index.CompareTo(b.Index));
            foreach (PurgeDiskInfo disk in result) {
                string iface;
                interfaceByIndex.TryGetValue(disk.Index, out iface);
                string mediaString;
                mediaStringByIndex.TryGetValue(disk.Index, out mediaString);
                if (disk.BusType < 0 && !string.IsNullOrEmpty(iface)) disk.Bus = iface;
                if (disk.MediaType == "N/A" && !string.IsNullOrEmpty(mediaString))
                    disk.MediaType = mediaString;

                bool removable = (mediaString ?? string.Empty).IndexOf("Removable",
                    StringComparison.OrdinalIgnoreCase) >= 0;
                foreach (PurgeVolumeInfo volume in disk.Volumes) {
                    DriveInfo drive;
                    if (volume.Letter.Length >= 2 &&
                        drives.TryGetValue(volume.Letter.Substring(0, 2), out drive)) {
                        try {
                            if (drive.IsReady) {
                                volume.Label = SafeText(() => drive.VolumeLabel);
                                volume.FileSystem = SafeText(() => drive.DriveFormat);
                                if (volume.SizeBytes < 0) volume.SizeBytes = drive.TotalSize;
                            }
                            if (drive.DriveType == DriveType.Removable) removable = true;
                        } catch (Exception ex) {
                            Logger.LogError("PurgeHelper.Volume", "Volume read failed.", ex.GetType().Name);
                        }
                    }
                    int[] bl;
                    if (volume.Letter.Length >= 2 &&
                        bitLocker.TryGetValue(volume.Letter.Substring(0, 2), out bl)) {
                        volume.BitLockerProtection = bl[0];
                        volume.BitLockerMethod = bl[1];
                    }
                }
                disk.Removable = removable;
                disk.Volumes.Sort((a, b) => string.Compare(a.Letter, b.Letter,
                    StringComparison.OrdinalIgnoreCase));

                int partitionCount;
                if (!partitionCountByIndex.TryGetValue(disk.Index, out partitionCount))
                    partitionCount = -1;
                bool clustered;
                clusteredByIndex.TryGetValue(disk.Index, out clustered);
                bool offline;
                offlineByIndex.TryGetValue(disk.Index, out offline);
                ApplyBlocks(disk, iface ?? string.Empty, mediaString ?? string.Empty,
                    removable, partitionCount, systemDiskIndexes.Contains(disk.Index),
                    bootPartitionIndexes.Contains(disk.Index),
                    dynamicIndexes.Contains(disk.Index), clustered, offline,
                    protectedLetters);
                disk.CapabilityKeys = CapabilityKeys(disk);
            }
            return result;
        }

        // Re-read one disk immediately before revealing guided steps or
        // creating a record. Any identity change (serial/model/size) or
        // new hard block aborts: guards against disk swap / drift.
        internal static PurgeDiskInfo Reverify(PurgeDiskInfo expected, out string errorKey)
        {
            errorKey = string.Empty;
            if (expected == null) {
                errorKey = "No disk was selected.";
                return null;
            }
            foreach (PurgeDiskInfo fresh in Enumerate()) {
                if (fresh.Index != expected.Index) continue;
                if (!string.Equals(fresh.Serial, expected.Serial, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(fresh.Model, expected.Model, StringComparison.OrdinalIgnoreCase) ||
                    (expected.SizeBytes > 0 && fresh.SizeBytes > 0 &&
                     fresh.SizeBytes != expected.SizeBytes)) {
                    errorKey = "The disk identity changed since the preview (serial/model/size). " +
                               "Aborted - refresh the disk list and start again.";
                    return null;
                }
                if (fresh.IsBlocked) {
                    errorKey = "This disk is now hard-blocked. Aborted - refresh the disk list to see the reason.";
                    return null;
                }
                return fresh;
            }
            errorKey = "The selected disk is no longer detected. Aborted - refresh the disk list.";
            return null;
        }

        // ------------------------------------------------------------------
        // Hard blocks (no override). Union of signals: if any source says
        // system/virtual/RAID/removable, the disk is refused.
        // ------------------------------------------------------------------
        static void ApplyBlocks(PurgeDiskInfo disk, string iface, string mediaString,
            bool removable, int partitionCount, bool msftSystemOrBoot,
            bool bootPartition, bool isDynamic, bool clustered, bool offline,
            Dictionary<string, string> protectedLetters)
        {
            string model = disk.Model ?? string.Empty;
            if (msftSystemOrBoot || bootPartition)
                disk.Blocks.Add(new PurgeBlock(
                    "Hosts the running Windows system/boot volume. It can never be purged from inside Windows - use manufacturer/BIOS guidance from external media."));
            foreach (PurgeVolumeInfo volume in disk.Volumes) {
                if (volume.IsSystemPartition || volume.IsBootPartition)
                    disk.Blocks.Add(new PurgeBlock(
                        "Hosts a system/boot (EFI) partition of the running Windows installation."));
                string reason;
                if (volume.Letter.Length >= 2 &&
                    protectedLetters.TryGetValue(volume.Letter.Substring(0, 2), out reason))
                    disk.Blocks.Add(new PurgeBlock(reason, volume.Letter));
            }
            if (isDynamic)
                disk.Blocks.Add(new PurgeBlock(
                    "Dynamic disk (Logical Disk Manager). Sanitizing one member would corrupt the volume set - use the vendor/controller procedure."));
            if (clustered)
                disk.Blocks.Add(new PurgeBlock(
                    "Clustered/shared disk. Remove it from the cluster and follow your storage vendor procedure."));
            if (offline)
                disk.Blocks.Add(new PurgeBlock(
                    "Disk is offline, so its volumes cannot be verified. Bring it online read-only first, then refresh."));
            if (!UsableSerial(disk.Serial))
                disk.Blocks.Add(new PurgeBlock(
                    "Serial number could not be read, so typed-serial confirmation is impossible. Guidance and attested record only."));
            if (partitionCount > 0 && disk.Volumes.Count == 0)
                disk.Blocks.Add(new PurgeBlock(
                    "Partition layout could not be read, so the contents cannot be verified. Guidance and attested record only."));

            bool virtualModel = ContainsAny(model,
                "VIRTUAL", "VHD", "QEMU", "VBOX", "VMWARE", "HYPER-V", "MSFT VIRTUAL");
            bool raidSignal = disk.BusType == 8 ||
                ContainsAny(model, "RAID") || ContainsAny(iface, "RAID");
            bool spacesSignal = disk.BusType == 16 || ContainsAny(model, "STORAGE SPACE");

            switch (disk.BusType) {
                case 14: case 15:
                    disk.Blocks.Add(new PurgeBlock(
                        "Virtual disk (hypervisor/VHD-backed). Purge guidance only - sanitize the host file/media instead."));
                    break;
                case 16:
                    disk.Blocks.Add(new PurgeBlock(
                        "Storage Spaces pool disk. Sanitizing one member would corrupt the pool - use the Storage Spaces/vendor procedure."));
                    break;
                case 8:
                    disk.Blocks.Add(new PurgeBlock(
                        "RAID member/controller disk. Sanitizing it would corrupt the array - use the controller/vendor procedure."));
                    break;
                case 12: case 13:
                    disk.Blocks.Add(new PurgeBlock(
                        "SD/MMC card. No reliable sanitize exists - use Clear (full overwrite, tab 2/3) or Destroy guidance."));
                    break;
                case 9:
                    disk.Blocks.Add(new PurgeBlock(
                        "iSCSI/network-attached disk. Use the storage system vendor procedure, not this app."));
                    break;
                case 4: case 5: case 6:
                    disk.Blocks.Add(new PurgeBlock(
                        "Disk is on an unsupported bus ({0}). Use the vendor procedure for this storage.", disk.Bus));
                    break;
                case 2:
                    disk.Blocks.Add(new PurgeBlock(
                        "ATAPI/optical-class device. Destroy guidance only for optical media."));
                    break;
                case 7: // USB
                    if (!removable && (disk.MediaType == "SSD" || disk.MediaType == "HDD")) {
                        disk.IsUsbEnclosure = true; // warning + extra acknowledgement, not a block
                    } else {
                        disk.Blocks.Add(new PurgeBlock(
                            "USB flash stick / removable USB media. No reliable sanitize exists - use Clear (full overwrite, tab 2/3) or Destroy guidance."));
                    }
                    break;
                case 0:
                    disk.Blocks.Add(new PurgeBlock(
                        "Bus type could not be determined, so the disk cannot be classified safely. Guidance and attested record only."));
                    break;
                case -1:
                    // MSFT_PhysicalDisk unavailable: fall back to the
                    // Win32 interface string, still refusing the unsafe.
                    if (ContainsAny(iface, "USB")) {
                        if (!removable && (disk.MediaType == "SSD" || disk.MediaType == "HDD"))
                            disk.IsUsbEnclosure = true;
                        else
                            disk.Blocks.Add(new PurgeBlock(
                                "USB flash stick / removable USB media. No reliable sanitize exists - use Clear (full overwrite, tab 2/3) or Destroy guidance."));
                    } else if (!ContainsAny(iface, "IDE", "SCSI", "SATA", "NVME", "SAS", "ATA")) {
                        disk.Blocks.Add(new PurgeBlock(
                            "Bus type could not be determined, so the disk cannot be classified safely. Guidance and attested record only."));
                    }
                    break;
                // 1 SCSI, 3 ATA, 10 SAS, 11 SATA, 17 NVMe: no bus block.
            }
            if (virtualModel && disk.BusType != 14 && disk.BusType != 15)
                disk.Blocks.Add(new PurgeBlock(
                    "Virtual disk (hypervisor/VHD-backed). Purge guidance only - sanitize the host file/media instead."));
            if (raidSignal && disk.BusType != 8)
                disk.Blocks.Add(new PurgeBlock(
                    "RAID member/controller disk. Sanitizing it would corrupt the array - use the controller/vendor procedure."));
            if (spacesSignal && disk.BusType != 16)
                disk.Blocks.Add(new PurgeBlock(
                    "Storage Spaces pool disk. Sanitizing one member would corrupt the pool - use the Storage Spaces/vendor procedure."));
            if (removable && disk.BusType != 7 && disk.BusType != 12 && disk.BusType != 13 &&
                !disk.IsUsbEnclosure)
                disk.Blocks.Add(new PurgeBlock(
                    "Removable media. No reliable sanitize exists - use Clear (full overwrite, tab 2/3) or Destroy guidance."));

            // De-duplicate identical reasons (several signals can agree).
            List<PurgeBlock> unique = new List<PurgeBlock>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (PurgeBlock block in disk.Blocks)
                if (seen.Add(block.Template + "|" + block.Arg)) unique.Add(block);
            disk.Blocks = unique;
        }

        // Letters that must never be purged from inside Windows, with
        // the reason template for each. Union of every signal available.
        static Dictionary<string, string> ProtectedLetters()
        {
            Dictionary<string, string> map = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            AddProtected(map, Environment.SystemDirectory,
                "Volume {0} contains the running Windows installation (%SystemRoot%).");
            AddProtected(map, Environment.GetEnvironmentVariable("SystemRoot"),
                "Volume {0} contains the running Windows installation (%SystemRoot%).");
            AddProtected(map, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Volume {0} contains %ProgramFiles% of the running Windows installation.");
            AddProtected(map, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Volume {0} contains %ProgramFiles% of the running Windows installation.");
            try {
                AddProtected(map, AppDomain.CurrentDomain.BaseDirectory,
                    "Volume {0} contains this app's executable.");
            } catch (Exception ex) {
                Logger.LogError("PurgeHelper.AppDir", "App directory unreadable.", ex.GetType().Name);
            }
            // Pagefile locations (WMI) + pagefile/swapfile/hiberfil files.
            foreach (Dictionary<string, object> row in Query(null,
                "SELECT Name FROM Win32_PageFileUsage")) {
                AddProtected(map, Str(row["Name"]),
                    "Volume {0} hosts the Windows pagefile.");
            }
            try {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\CrashControl")) {
                    if (key != null) {
                        AddProtected(map, key.GetValue("DumpFile") as string,
                            "Volume {0} is the Windows crash-dump target.");
                        AddProtected(map, key.GetValue("DedicatedDumpFile") as string,
                            "Volume {0} is the Windows crash-dump target.");
                    }
                }
            } catch (Exception ex) {
                Logger.LogError("PurgeHelper.CrashControl", "Crash dump settings unreadable.", ex.GetType().Name);
            }
            try {
                foreach (DriveInfo drive in DriveInfo.GetDrives()) {
                    string root = drive.Name;
                    if (string.IsNullOrEmpty(root) || root.Length < 2) continue;
                    if (File.Exists(Path.Combine(root, "hiberfil.sys")))
                        AddProtected(map, root,
                            "Volume {0} hosts the Windows hibernation file.");
                    if (File.Exists(Path.Combine(root, "pagefile.sys")) ||
                        File.Exists(Path.Combine(root, "swapfile.sys")))
                        AddProtected(map, root,
                            "Volume {0} hosts the Windows pagefile.");
                }
            } catch (Exception ex) {
                Logger.LogError("PurgeHelper.ProtectedFiles", "Protected file check failed.", ex.GetType().Name);
            }
            return map;
        }

        static void AddProtected(Dictionary<string, string> map, string path, string template)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string p = path.Trim();
            // Expand %SystemRoot%-style values from the registry.
            try { p = Environment.ExpandEnvironmentVariables(p); } catch { }
            if (p.Length >= 2 && char.IsLetter(p[0]) && p[1] == ':') {
                string letter = char.ToUpperInvariant(p[0]) + ":";
                if (!map.ContainsKey(letter)) map[letter] = template;
            }
        }

        // ------------------------------------------------------------------
        // Capability guidance (read-only probing summary). Direct ATA/NVMe
        // sanitize support is NOT probed via pass-through: that is the
        // risky/complex path this version deliberately avoids, so the
        // guidance is bus-based and says so honestly.
        // ------------------------------------------------------------------
        static List<string> CapabilityKeys(PurgeDiskInfo disk)
        {
            List<string> keys = new List<string>();
            if (disk.BusType == 17)
                keys.Add("NVMe: this app does not probe or issue NVMe Format/Sanitize commands. Use the manufacturer tool or BIOS/UEFI NVMe Sanitize, or the guided BitLocker crypto-erase below if its precondition is met.");
            else if (disk.BusType == 11 || disk.BusType == 3)
                keys.Add("SATA/ATA: this app does not probe or issue ATA Secure Erase/Sanitize commands (a BIOS-frozen/locked drive refuses them until the vendor-documented power-cycle). Use the manufacturer tool or BIOS/UEFI Secure Erase, or the guided BitLocker crypto-erase below if its precondition is met.");
            else if (disk.IsUsbEnclosure)
                keys.Add("USB enclosure: the bridge may block or mistranslate sanitize commands, so vendor/BIOS Purge usually requires removing the drive from the enclosure. The guided BitLocker crypto-erase below works at volume level and does not depend on the bridge.");
            else
                keys.Add("Use the manufacturer/BIOS Purge guidance below, or the guided BitLocker crypto-erase if its precondition is met. This app never issues ATA/NVMe sanitize commands.");
            bool anyProtected = false;
            bool anySuspended = false;
            bool anyKnown = false;
            foreach (PurgeVolumeInfo volume in disk.Volumes) {
                if (volume.BitLockerProtection >= 0) anyKnown = true;
                if (volume.BitLockerEligible) anyProtected = true;
                if (volume.BitLockerProtection == 0 && volume.BitLockerMethod > 0) anySuspended = true;
            }
            if (anyProtected)
                keys.Add("BitLocker: at least one volume reports protection ON, so guided crypto-erase is available if the volume was encrypted before sensitive data was written (you must attest this below).");
            else if (anySuspended)
                keys.Add("BitLocker: a volume is encrypted but protection is OFF/suspended (a clear key may exist), so crypto-erase is not offered. Resume protection first, or use manufacturer/BIOS Purge.");
            else if (anyKnown)
                keys.Add("BitLocker: no volume on this disk reports BitLocker protection, so crypto-erase is not available. Encrypting now and destroying keys later would not purge existing plaintext - use manufacturer/BIOS Purge.");
            else
                keys.Add("BitLocker status: N/A (not reported on this machine/edition), so crypto-erase cannot be verified or offered. Use manufacturer/BIOS Purge guidance.");
            keys.Add("Verification honesty: sampled read-back can only see user-addressable space, never over-provisioned/wear-levelled cells, retired blocks, or HPA/DCO areas. Records say sampled verification, never guaranteed unrecoverable.");
            return keys;
        }

        internal static string BitLockerMethodText(int method)
        {
            switch (method) {
                case 0: return "none";
                case 1: return "AES-128 with diffuser";
                case 2: return "AES-256 with diffuser";
                case 3: return "AES-128";
                case 4: return "AES-256";
                case 5: return "hardware encryption";
                case 6: return "XTS-AES-128";
                case 7: return "XTS-AES-256";
                default: return "N/A";
            }
        }

        // ------------------------------------------------------------------
        // Small helpers
        // ------------------------------------------------------------------
        static PurgeDiskInfo GetOrAdd(Dictionary<int, PurgeDiskInfo> disks, int index)
        {
            PurgeDiskInfo disk;
            if (!disks.TryGetValue(index, out disk)) {
                disk = new PurgeDiskInfo { Index = index };
                disks[index] = disk;
            }
            return disk;
        }

        static List<Dictionary<string, object>> Query(string scope, string query)
        {
            List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
            // Property names from the SELECT list, materialized eagerly so
            // no live ManagementObject outlives its searcher/collection.
            List<string> properties = new List<string>();
            int fromAt = query.IndexOf(" FROM ", StringComparison.OrdinalIgnoreCase);
            string selectList = fromAt > 7 ? query.Substring(7, fromAt - 7) : string.Empty;
            foreach (string part in selectList.Split(','))
            {
                string name = part.Trim();
                if (name.Length > 0) properties.Add(name);
            }
            try {
                using (ManagementObjectSearcher searcher = scope == null
                    ? new ManagementObjectSearcher(query)
                    : new ManagementObjectSearcher(scope, query)) {
                    searcher.Options.Timeout = TimeSpan.FromSeconds(15);
                    searcher.Options.ReturnImmediately = false;
                    using (ManagementObjectCollection found = searcher.Get()) {
                        foreach (ManagementBaseObject row in found) {
                            {
                                Dictionary<string, object> values =
                                    new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                                foreach (string name in properties) {
                                    try { values[name] = row[name]; }
                                    catch { values[name] = null; }
                                }
                                rows.Add(values);
                            }
                        }
                    }
                }
            } catch (Exception ex) {
                // Honest N/A: a failed source yields no rows, and the
                // block engine refuses what it cannot classify.
                Logger.LogError("PurgeHelper.Query",
                    "WMI query failed (" + (scope ?? "root\\CIMV2") + "): " + query,
                    ex.GetType().Name);
            }
            return rows;
        }

        static string Str(object value)
        {
            return value == null ? string.Empty : value.ToString();
        }

        static string Clean(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        static string CleanSerial(string value)
        {
            return Clean(value).TrimEnd('.');
        }

        static bool UsableSerial(string serial)
        {
            string s = Clean(serial);
            if (s.Length < 3) return false;
            string upper = s.ToUpperInvariant();
            if (upper == "UNKNOWN" || upper == "N/A" || upper == "NONE" ||
                upper == "NOT SPECIFIED" || upper == "TO BE FILLED BY O.E.M.")
                return false;
            bool allZero = true;
            foreach (char c in s) if (c != '0') { allZero = false; break; }
            return !allZero;
        }

        static bool ContainsAny(string text, params string[] needles)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string needle in needles)
                if (text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        static int ToInt(object value, int fallback)
        {
            try {
                if (value == null) return fallback;
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            } catch { return fallback; }
        }

        static long ToLong(object value, long fallback)
        {
            try {
                if (value == null) return fallback;
                return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            } catch { return fallback; }
        }

        static bool ToBool(object value)
        {
            try { return value != null && Convert.ToBoolean(value, CultureInfo.InvariantCulture); }
            catch { return false; }
        }

        static string LetterText(object value)
        {
            if (value == null) return string.Empty;
            if (value is char) {
                char c = (char)value;
                return char.IsLetter(c) ? char.ToUpperInvariant(c) + ":" : string.Empty;
            }
            string s = Clean(Str(value));
            if (s.Length == 1 && char.IsLetter(s[0]))
                return char.ToUpperInvariant(s[0]) + ":";
            if (s.Length >= 2 && char.IsLetter(s[0]) && s[1] == ':')
                return char.ToUpperInvariant(s[0]) + ":";
            int code = ToInt(value, 0);
            if (code >= 65 && code <= 90) return ((char)code) + ":";
            if (code >= 97 && code <= 122) return char.ToUpperInvariant((char)code) + ":";
            return string.Empty;
        }

        static string SafeText(Func<string> read)
        {
            try { return read() ?? string.Empty; }
            catch { return string.Empty; }
        }

        static string BusText(int busType)
        {
            switch (busType) {
                case 0: return "Unknown";
                case 1: return "SCSI";
                case 2: return "ATAPI";
                case 3: return "ATA";
                case 4: return "1394";
                case 5: return "SSA";
                case 6: return "Fibre Channel";
                case 7: return "USB";
                case 8: return "RAID";
                case 9: return "iSCSI";
                case 10: return "SAS";
                case 11: return "SATA";
                case 12: return "SD";
                case 13: return "MMC";
                case 14: return "Virtual";
                case 15: return "File-backed virtual";
                case 16: return "Storage Spaces";
                case 17: return "NVMe";
                default: return "N/A";
            }
        }

        static string MediaText(int mediaType)
        {
            switch (mediaType) {
                case 3: return "HDD";
                case 4: return "SSD";
                case 5: return "SCM";
                default: return "N/A";
            }
        }

        static string HealthText(int health)
        {
            switch (health) {
                case 0: return "Healthy";
                case 1: return "Warning";
                case 2: return "Unhealthy";
                default: return "N/A";
            }
        }
    }
}
