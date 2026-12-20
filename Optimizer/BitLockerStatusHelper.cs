using System;
using System.Collections.Generic;
using System.Management;
using System.Security.Principal;

namespace Optimizer {
    /// <summary>One volume's read-only BitLocker posture. Key protector
    /// TYPES only — recovery key values are never collected here, never
    /// logged and never exported. Values are fetched on demand by
    /// BitLockerStatusHelper.GetRecoveryPasswords after an explicit,
    /// confirmed user action in the panel.</summary>
    public sealed class BitLockerVolumeInfo {
        public string DriveLetter = string.Empty;   // e.g. "C:" (may be empty)
        public string DeviceId = string.Empty;      // WMI DeviceID, lookup only
        public int? ProtectionStatus;               // 0 off, 1 on, 2 unknown
        public int? ConversionStatus;               // see ConversionText
        public int? EncryptionPercentage;           // 0-100 when known
        public int? EncryptionMethod;               // raw WMI code when known
        public List<int> KeyProtectorTypes = new List<int>();
        public bool KeyProtectorsKnown;
        public string Note = string.Empty;

        public bool HasRecoveryPassword {
            get { return KeyProtectorTypes.Contains(3); }
        }

        public string DisplayName {
            get { return DriveLetter.Length > 0 ? DriveLetter : "(no drive letter)"; }
        }
    }

    public sealed class BitLockerStatusResult {
        public List<BitLockerVolumeInfo> Volumes = new List<BitLockerVolumeInfo>();
        public bool IsAdministrator;
        public bool Available;
        public string Note = string.Empty;          // honest N/A reason
        public DateTime CollectedAt = DateTime.Now;
    }

    /// <summary>
    /// Read-only BitLocker status via WMI
    /// root\CIMV2\Security\MicrosoftVolumeEncryption /
    /// Win32_EncryptableVolume. Nothing is enabled, disabled, suspended
    /// or re-keyed. When WMI is unavailable or the process is not
    /// elevated the result says so (N/A) instead of guessing.
    /// </summary>
    internal static class BitLockerStatusHelper {
        const string ScopePath = @"\\.\root\CIMV2\Security\MicrosoftVolumeEncryption";

        internal static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(identity);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        internal static BitLockerStatusResult Collect()
        {
            BitLockerStatusResult result = new BitLockerStatusResult {
                IsAdministrator = IsAdministrator()
            };
            try
            {
                ManagementScope scope = new ManagementScope(ScopePath);
                scope.Connect();
                ObjectQuery query = new ObjectQuery(
                    "SELECT DeviceID, DriveLetter, ProtectionStatus, " +
                    "ConversionStatus, EncryptionPercentage, EncryptionMethod " +
                    "FROM Win32_EncryptableVolume");
                using (ManagementObjectSearcher searcher =
                    new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection rows = searcher.Get())
                {
                    foreach (ManagementBaseObject row in rows)
                    {
                        using (row)
                        {
                            result.Volumes.Add(ReadVolume(row as ManagementObject));
                        }
                    }
                }
                result.Available = true;
                result.Volumes.Sort((a, b) => string.Compare(
                    a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
                if (result.Volumes.Count == 0)
                    result.Note = "WMI returned no encryptable volumes on this PC.";
                else if (!result.IsAdministrator)
                    result.Note = "Not running as administrator: some volumes or " +
                        "key-protector details may be missing. Re-run elevated for a full view.";
            }
            catch (Exception ex)
            {
                // Honest N/A: namespace missing (Home editions / no BitLocker),
                // access denied (not elevated), or WMI service problems.
                result.Available = false;
                result.Note = "BitLocker status N/A: " + ex.GetType().Name + ": " +
                    ex.Message + (result.IsAdministrator
                        ? string.Empty
                        : " (not running as administrator — BitLocker WMI usually requires elevation)");
            }
            return result;
        }

        static BitLockerVolumeInfo ReadVolume(ManagementObject volume)
        {
            BitLockerVolumeInfo info = new BitLockerVolumeInfo();
            if (volume == null) { info.Note = "Unreadable WMI row."; return info; }
            info.DeviceId = GetString(volume, "DeviceID");
            info.DriveLetter = GetString(volume, "DriveLetter");
            info.ProtectionStatus = GetInt(volume, "ProtectionStatus");
            info.ConversionStatus = GetInt(volume, "ConversionStatus");
            info.EncryptionPercentage = GetInt(volume, "EncryptionPercentage");
            info.EncryptionMethod = GetInt(volume, "EncryptionMethod");

            // GetConversionStatus is the documented source for the
            // percentage; the property can be stale/absent on some builds.
            try
            {
                using (ManagementBaseObject outParams = volume.InvokeMethod(
                    "GetConversionStatus", null, null))
                {
                    if (outParams != null && ToInt(outParams["ReturnValue"]) == 0)
                    {
                        int? conversion = ToInt(outParams["ConversionStatus"]);
                        int? percent = ToInt(outParams["EncryptionPercentage"]);
                        if (conversion.HasValue) info.ConversionStatus = conversion;
                        if (percent.HasValue) info.EncryptionPercentage = percent;
                    }
                }
            }
            catch { /* keep property values; unknown stays unknown */ }

            // Key protector TYPES only (0 = all types). Protector IDs are
            // used transiently to ask each type and are not stored/shown.
            try
            {
                ManagementBaseObject inParams = volume.GetMethodParameters("GetKeyProtectors");
                inParams["KeyProtectorType"] = (uint)0;
                using (ManagementBaseObject outParams = volume.InvokeMethod(
                    "GetKeyProtectors", inParams, null))
                {
                    if (outParams != null && ToInt(outParams["ReturnValue"]) == 0)
                    {
                        string[] ids = outParams["VolumeKeyProtectorID"] as string[];
                        info.KeyProtectorsKnown = true;
                        if (ids != null)
                        {
                            foreach (string id in ids)
                            {
                                int? type = GetProtectorType(volume, id);
                                if (type.HasValue &&
                                    !info.KeyProtectorTypes.Contains(type.Value))
                                    info.KeyProtectorTypes.Add(type.Value);
                            }
                        }
                        info.KeyProtectorTypes.Sort();
                    }
                }
            }
            catch (Exception ex)
            {
                info.Note = "Key protectors N/A: " + ex.GetType().Name +
                    " (administrator rights usually required).";
            }
            return info;
        }

        static int? GetProtectorType(ManagementObject volume, string protectorId)
        {
            try
            {
                ManagementBaseObject inParams =
                    volume.GetMethodParameters("GetKeyProtectorType");
                inParams["VolumeKeyProtectorID"] = protectorId;
                using (ManagementBaseObject outParams = volume.InvokeMethod(
                    "GetKeyProtectorType", inParams, null))
                {
                    if (outParams == null || ToInt(outParams["ReturnValue"]) != 0)
                        return null;
                    return ToInt(outParams["KeyProtectorType"]);
                }
            }
            catch { return null; }
        }

        /// <summary>
        /// Fetches the numerical recovery password(s) for one volume.
        /// Call ONLY after the panel's admin check + explicit warning
        /// confirmation. The values are returned to the caller for a
        /// masked, auto-hiding dialog; they are never logged, cached in
        /// the status result, exported or copied to the clipboard here.
        /// </summary>
        internal static List<string> GetRecoveryPasswords(string deviceId)
        {
            List<string> passwords = new List<string>();
            if (string.IsNullOrEmpty(deviceId)) return passwords;
            ManagementScope scope = new ManagementScope(ScopePath);
            scope.Connect();
            string escaped = deviceId.Replace("\\", "\\\\").Replace("'", "\\'");
            ObjectQuery query = new ObjectQuery(
                "SELECT * FROM Win32_EncryptableVolume WHERE DeviceID='" + escaped + "'");
            using (ManagementObjectSearcher searcher =
                new ManagementObjectSearcher(scope, query))
            using (ManagementObjectCollection rows = searcher.Get())
            {
                foreach (ManagementBaseObject row in rows)
                {
                    using (row)
                    {
                        ManagementObject volume = row as ManagementObject;
                        if (volume == null) continue;
                        ManagementBaseObject inParams =
                            volume.GetMethodParameters("GetKeyProtectors");
                        inParams["KeyProtectorType"] = (uint)3; // numerical password
                        using (ManagementBaseObject outParams = volume.InvokeMethod(
                            "GetKeyProtectors", inParams, null))
                        {
                            if (outParams == null ||
                                ToInt(outParams["ReturnValue"]) != 0) continue;
                            string[] ids =
                                outParams["VolumeKeyProtectorID"] as string[];
                            if (ids == null) continue;
                            foreach (string id in ids)
                            {
                                string password = GetNumericalPassword(volume, id);
                                if (!string.IsNullOrEmpty(password))
                                    passwords.Add(password);
                            }
                        }
                    }
                }
            }
            return passwords;
        }

        static string GetNumericalPassword(ManagementObject volume, string protectorId)
        {
            ManagementBaseObject inParams =
                volume.GetMethodParameters("GetKeyProtectorNumericalPassword");
            inParams["VolumeKeyProtectorID"] = protectorId;
            using (ManagementBaseObject outParams = volume.InvokeMethod(
                "GetKeyProtectorNumericalPassword", inParams, null))
            {
                if (outParams == null || ToInt(outParams["ReturnValue"]) != 0)
                    return null;
                return outParams["NumericalPassword"] as string;
            }
        }

        static string GetString(ManagementBaseObject row, string name)
        {
            try { return row[name] as string ?? string.Empty; }
            catch { return string.Empty; }
        }

        static int? GetInt(ManagementBaseObject row, string name)
        {
            try { return ToInt(row[name]); }
            catch { return null; }
        }

        static int? ToInt(object value)
        {
            if (value == null) return null;
            try { return Convert.ToInt32(value); }
            catch { return null; }
        }

        // ---- display text (English; panel localizes via I18n) ----

        internal static string ProtectionText(int? status)
        {
            if (!status.HasValue) return "Unknown";
            switch (status.Value)
            {
                case 0: return "Off";
                case 1: return "On";
                default: return "Unknown";
            }
        }

        internal static string ConversionText(int? status)
        {
            if (!status.HasValue) return "Unknown";
            switch (status.Value)
            {
                case 0: return "Fully decrypted";
                case 1: return "Fully encrypted";
                case 2: return "Encryption in progress";
                case 3: return "Decryption in progress";
                case 4: return "Encryption paused";
                case 5: return "Decryption paused";
                default: return "Unknown (" + status.Value + ")";
            }
        }

        internal static string ProtectorTypeText(int type)
        {
            switch (type)
            {
                case 0: return "Unknown / other";
                case 1: return "TPM";
                case 2: return "External key";
                case 3: return "Recovery password";
                case 4: return "TPM + PIN";
                case 5: return "TPM + startup key";
                case 6: return "TPM + PIN + startup key";
                case 7: return "Public key";
                case 8: return "Passphrase";
                case 9: return "TPM certificate";
                case 10: return "CNG protector";
                default: return "Type " + type;
            }
        }

        internal static string EncryptionMethodText(int? method)
        {
            if (!method.HasValue) return "Unknown";
            switch (method.Value)
            {
                case 0: return "None";
                case 1: return "AES 128 (diffuser)";
                case 2: return "AES 256 (diffuser)";
                case 3: return "AES 128";
                case 4: return "AES 256";
                case 5: return "Hardware encryption";
                case 6: return "XTS-AES 128";
                case 7: return "XTS-AES 256";
                default: return "Method " + method.Value;
            }
        }
    }
}
