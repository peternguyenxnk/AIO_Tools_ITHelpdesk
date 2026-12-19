using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Restore-point preflight, creation, enablement and diagnostics.
    ///
    /// Microsoft-documented paths used here:
    /// - WMI root\default SystemRestore.CreateRestorePoint is the scriptable
    ///   equivalent used by Checkpoint-Computer. EventType 100 is
    ///   BEGIN_SYSTEM_CHANGE and RestorePointType 12 is MODIFY_SETTINGS.
    /// - Enable-ComputerRestore uses the SystemRestore WMI class. This helper
    ///   invokes its Enable method for the system drive only, after the UI has
    ///   obtained explicit confirmation. It never calls Disable.
    /// - Win32_ShadowStorage (root\cimv2) exposes Used/Allocated/Max shadow
    ///   storage. Presence of an association for the system volume is treated
    ///   as protection enabled; absence is reported as off/not detected rather
    ///   than guessed from a restore-point list.
    /// - vssadmin resize shadowstorage sets the allocation. Resizing can make
    ///   shadow copies disappear, so the UI only requests an increase to the
    ///   owner-selected percentage and this helper refuses a shrink.
    /// - SystemRestorePointCreationFrequency: absent means the Windows 8+
    ///   default 1440-minute skip window; 0 disables the skip; N means N
    ///   minutes. This helper reads it and never changes it silently.
    /// - Group Policy DisableSR/DisableConfig live under
    ///   HKLM\SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore.
    ///
    /// A WMI return value of zero is not treated as proof: creation succeeds
    /// only when a sequence number that was absent before the call appears
    /// afterwards. This catches the documented 24-hour skip, where Windows
    /// can report success while reusing the previous point.
    /// </summary>
    internal sealed class RestorePointPreflight {
        public string SystemDrive = "C:";
        public bool IsAdministrator;
        public bool ProtectionKnown;
        public bool ProtectionEnabled;
        public int? PolicyDisableSr;
        public int? PolicyDisableConfig;
        public int? ConfigDisableSr;
        public int? CreationFrequencyMinutes;
        public string VssStatus = "Unknown";
        public string VssStartType = "Unknown";
        public string SwprvStatus = "Unknown";
        public string SwprvStartType = "Unknown";
        public long DriveTotalBytes;
        public long DriveFreeBytes;
        public ulong ShadowUsedBytes;
        public ulong ShadowAllocatedBytes;
        public ulong ShadowMaxBytes;
        public bool ShadowStorageFound;
        public RestorePointInfo LatestPoint;
        public string ListError = string.Empty;
        public List<string> Problems = new List<string>();
        public List<string> Warnings = new List<string>();

        public bool PolicyDisabled
        {
            get { return PolicyDisableSr.HasValue && PolicyDisableSr.Value != 0; }
        }

        public bool ConfigurationPolicyDisabled
        {
            get { return PolicyDisableConfig.HasValue && PolicyDisableConfig.Value != 0; }
        }

        public bool ServiceDisabled
        {
            get
            {
                return IsDisabled(VssStartType) || IsDisabled(SwprvStartType);
            }
        }

        public bool NeedsEnable
        {
            get { return ProtectionKnown && !ProtectionEnabled && !PolicyDisabled; }
        }

        public int EffectiveFrequencyMinutes
        {
            get { return CreationFrequencyMinutes.HasValue ? CreationFrequencyMinutes.Value : 1440; }
        }

        public bool ThrottleLikely
        {
            get
            {
                if (LatestPoint == null || EffectiveFrequencyMinutes <= 0) return false;
                return (DateTime.Now - LatestPoint.CreationTimeLocal).TotalMinutes <
                    EffectiveFrequencyMinutes;
            }
        }

        static bool IsDisabled(string startType)
        {
            return string.Equals(startType, "Disabled", StringComparison.OrdinalIgnoreCase);
        }

        public string Summary()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("System drive: ").Append(SystemDrive)
              .Append(" | Administrator: ").Append(IsAdministrator ? "Yes" : "No")
              .Append(" | System Protection: ")
              .Append(!ProtectionKnown ? "Unknown" : ProtectionEnabled ? "On" : "Off/not detected");
            sb.Append("\r\nVSS: ").Append(VssStatus).Append(" (").Append(VssStartType).Append(")")
              .Append(" | Microsoft Software Shadow Copy Provider: ")
              .Append(SwprvStatus).Append(" (").Append(SwprvStartType).Append(")");
            sb.Append("\r\nFree space: ").Append(FormatBytes(DriveFreeBytes))
              .Append(" of ").Append(FormatBytes(DriveTotalBytes));
            if (ShadowStorageFound)
            {
                sb.Append(" | Shadow storage used/allocated/max: ")
                  .Append(FormatBytes(ShadowUsedBytes)).Append(" / ")
                  .Append(FormatBytes(ShadowAllocatedBytes)).Append(" / ")
                  .Append(ShadowMaxBytes == ulong.MaxValue ? "Unbounded" : FormatBytes(ShadowMaxBytes));
            }
            else
            {
                sb.Append(" | Shadow storage association: not found");
            }
            sb.Append("\r\nPolicy DisableSR: ").Append(NullableText(PolicyDisableSr))
              .Append(" | DisableConfig: ").Append(NullableText(PolicyDisableConfig))
              .Append(" | Creation frequency: ")
              .Append(CreationFrequencyMinutes.HasValue
                    ? CreationFrequencyMinutes.Value.ToString(CultureInfo.InvariantCulture) + " minute(s)"
                    : "not set (Windows default 1440 minutes)");
            if (LatestPoint != null)
            {
                sb.Append("\r\nLatest point: sequence ")
                  .Append(LatestPoint.SequenceNumber.ToString(CultureInfo.InvariantCulture))
                  .Append(", ").Append(LatestPoint.CreationTimeLocal.ToString(
                        "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                  .Append(", \"").Append(LatestPoint.Description).Append("\"");
                if (ThrottleLikely)
                    sb.Append(" — inside the creation-frequency window; Windows may skip a new point.");
            }
            else if (string.IsNullOrEmpty(ListError))
            {
                sb.Append("\r\nLatest point: none listed.");
            }
            foreach (string problem in Problems)
                sb.Append("\r\nProblem: ").Append(problem);
            foreach (string warning in Warnings)
                sb.Append("\r\nWarning: ").Append(warning);
            if (!string.IsNullOrEmpty(ListError))
                sb.Append("\r\nRestore-point list: ").Append(ListError);
            return sb.ToString();
        }

        static string NullableText(int? value)
        {
            return value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "not set";
        }

        internal static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "Unknown";
            return FormatBytes((ulong)bytes);
        }

        internal static string FormatBytes(ulong bytes)
        {
            string[] units = { "B", "KiB", "MiB", "GiB", "TiB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            return value.ToString(unit == 0 ? "0" : "0.0", CultureInfo.InvariantCulture) +
                " " + units[unit];
        }
    }

    internal sealed class RestorePointCreateResult {
        public bool Success;
        public bool NeedsEnable;
        public bool SkippedByFrequency;
        public uint? ReturnCode;
        public int? HResult;
        public RestorePointInfo VerifiedPoint;
        public RestorePointPreflight Preflight;
        public string Message = string.Empty;
    }

    internal static class RestorePointHelper {
        const string PolicyKey = @"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore";
        const string ConfigKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";

        internal static RestorePointPreflight Preflight()
        {
            RestorePointPreflight result = new RestorePointPreflight();
            result.SystemDrive = GetSystemDrive();
            result.IsAdministrator = IsAdministrator();
            if (!result.IsAdministrator)
                result.Problems.Add("The app is not running as administrator. Restore-point creation and enabling System Protection require elevation.");

            result.PolicyDisableSr = ReadRegistryDword(PolicyKey, "DisableSR");
            result.PolicyDisableConfig = ReadRegistryDword(PolicyKey, "DisableConfig");
            result.ConfigDisableSr = ReadRegistryDword(ConfigKey, "DisableSR");
            result.CreationFrequencyMinutes =
                ReadRegistryDword(ConfigKey, "SystemRestorePointCreationFrequency");
            if (result.PolicyDisabled)
                result.Problems.Add("Group Policy disables System Restore (DisableSR=" +
                    result.PolicyDisableSr.Value.ToString(CultureInfo.InvariantCulture) +
                    "). An administrator must change Computer Configuration > Administrative Templates > System > System Restore; this app will not override policy.");
            if (result.ConfigurationPolicyDisabled)
                result.Warnings.Add("Group Policy disables System Restore configuration (DisableConfig=" +
                    result.PolicyDisableConfig.Value.ToString(CultureInfo.InvariantCulture) +
                    "); enabling protection from this app may be blocked.");
            if (result.ConfigDisableSr.HasValue && result.ConfigDisableSr.Value != 0)
                result.Warnings.Add("The SystemRestore configuration contains DisableSR=" +
                    result.ConfigDisableSr.Value.ToString(CultureInfo.InvariantCulture) + ".");

            ReadService("VSS", out result.VssStatus, out result.VssStartType, result);
            ReadService("swprv", out result.SwprvStatus, out result.SwprvStartType, result);
            if (result.ServiceDisabled)
                result.Problems.Add("A required shadow-copy service is disabled (VSS=" +
                    result.VssStartType + ", swprv=" + result.SwprvStartType +
                    "). Set Volume Shadow Copy and Microsoft Software Shadow Copy Provider to Manual in Services, then retry. This app does not change service startup silently.");

            ReadDriveSpace(result);
            ReadShadowStorage(result);

            string listError;
            List<RestorePointInfo> points = TweakUndoHelper.ListRestorePoints(out listError);
            result.ListError = listError ?? string.Empty;
            if (points.Count > 0) result.LatestPoint = points[0];
            if (!result.ProtectionKnown && points.Count > 0)
            {
                // Existing points prove the feature has worked, but not that
                // protection is currently on. Keep the state honest.
                result.Warnings.Add("Existing restore points were listed, but current protection state could not be confirmed from shadow storage.");
            }
            if (result.NeedsEnable)
                result.Problems.Add("System Protection is off or no shadow-storage association was detected for " +
                    result.SystemDrive + ". Enable it before creating a point.");
            if (result.DriveFreeBytes > 0 && result.DriveFreeBytes < 1024L * 1024L * 1024L)
                result.Warnings.Add("Less than 1 GiB is free on the system drive. Windows may enter System Restore standby (ERROR_DISK_FULL) or delete older points.");
            if (result.ThrottleLikely)
                result.Warnings.Add("A restore point already exists inside the " +
                    result.EffectiveFrequencyMinutes.ToString(CultureInfo.InvariantCulture) +
                    "-minute creation-frequency window. Windows may report success while skipping a new point; verification by new sequence number will detect that.");

            AppLog.Info("restore-point", "preflight " + OneLine(result.Summary()));
            return result;
        }

        internal static RestorePointCreateResult CreateVerified(string description)
        {
            RestorePointCreateResult result = new RestorePointCreateResult();
            string name = string.IsNullOrWhiteSpace(description)
                ? "AIO Tools IT Helpdesk - Before changes"
                : description.Trim();
            result.Preflight = Preflight();
            result.NeedsEnable = result.Preflight.NeedsEnable;

            if (!result.Preflight.IsAdministrator || result.Preflight.PolicyDisabled ||
                result.Preflight.ServiceDisabled || result.NeedsEnable)
            {
                result.Message = "Restore point was not attempted because preflight found a blocker.\r\n\r\n" +
                    result.Preflight.Summary() +
                    "\r\n\r\nNext step: " + NextStep(result.Preflight);
                AppLog.Warn("restore-point", "create blocked by preflight: " +
                    OneLine(result.Preflight.Summary()));
                return result;
            }

            HashSet<uint> beforeSequences = new HashSet<uint>();
            string beforeError;
            foreach (RestorePointInfo point in TweakUndoHelper.ListRestorePoints(out beforeError))
                beforeSequences.Add(point.SequenceNumber);
            DateTime startedLocal = DateTime.Now;

            uint returnCode;
            int? hresult;
            string invokeError;
            bool invoked = InvokeSystemRestoreMethod("CreateRestorePoint",
                new Dictionary<string, object>
                {
                    { "Description", name },
                    { "RestorePointType", 12u },
                    { "EventType", 100u }
                }, out returnCode, out hresult, out invokeError);
            result.ReturnCode = invoked ? (uint?)returnCode : null;
            result.HResult = hresult;

            if (!invoked || returnCode != 0)
            {
                string reason = invoked
                    ? DescribeReturnCode(returnCode)
                    : invokeError;
                result.Message = "Could not create restore point.\r\n" +
                    "Windows result: " + reason + "\r\n\r\n" +
                    result.Preflight.Summary() +
                    "\r\n\r\nNext step: " + NextStep(result.Preflight) +
                    " If protection is already on, open System Protection settings and check the system drive, allocation, VSS services and Event Viewer System log.";
                AppLog.Error("restore-point", "create failed returnCode=" +
                    (result.ReturnCode.HasValue ? result.ReturnCode.Value.ToString(CultureInfo.InvariantCulture) : "none") +
                    " hresult=" + (hresult.HasValue ? "0x" + hresult.Value.ToString("X8", CultureInfo.InvariantCulture) : "none") +
                    " reason=" + reason);
                return result;
            }

            string listError;
            List<RestorePointInfo> after = TweakUndoHelper.ListRestorePoints(out listError);
            foreach (RestorePointInfo point in after)
            {
                if (!beforeSequences.Contains(point.SequenceNumber) &&
                    point.CreationTimeLocal >= startedLocal.AddSeconds(-10))
                {
                    result.Success = true;
                    result.VerifiedPoint = point;
                    result.Message = "Restore point created and verified by new sequence number " +
                        point.SequenceNumber.ToString(CultureInfo.InvariantCulture) +
                        ": \"" + point.Description + "\" (" +
                        point.CreationTimeLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                        ").\r\n\r\n" + result.Preflight.Summary();
                    AppLog.Info("restore-point", "created verified sequence=" +
                        point.SequenceNumber.ToString(CultureInfo.InvariantCulture) +
                        " description=\"" + point.Description + "\"");
                    return result;
                }
            }

            result.SkippedByFrequency = result.Preflight.ThrottleLikely;
            RestorePointInfo latest = after.Count > 0 ? after[0] : result.Preflight.LatestPoint;
            result.Message = "Windows returned success (code 0), but no new sequence number appeared, so this is NOT verified as a new restore point." +
                (latest != null
                    ? "\r\nLatest existing point: sequence " +
                      latest.SequenceNumber.ToString(CultureInfo.InvariantCulture) + ", " +
                      latest.CreationTimeLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                      ", \"" + latest.Description + "\"."
                    : string.Empty) +
                (!string.IsNullOrEmpty(listError) ? "\r\nVerification list error: " + listError : string.Empty) +
                "\r\n\r\n" + result.Preflight.Summary() +
                "\r\n\r\nNext step: if the latest point is recent, it may already protect the planned change. Otherwise wait until the creation-frequency window passes, or have an administrator review SystemRestorePointCreationFrequency; this app does not change that value silently.";
            AppLog.Warn("restore-point", "create returned 0 but no new sequence; skippedByFrequency=" +
                result.SkippedByFrequency);
            return result;
        }

        /// <summary>
        /// Enables protection on the system drive and optionally increases the
        /// shadow-storage allocation to allocationPercent. The caller must
        /// confirm with the owner first. This method never disables protection
        /// and refuses to shrink an existing allocation.
        /// </summary>
        internal static bool EnableProtection(int allocationPercent, out string message)
        {
            if (allocationPercent < 1 || allocationPercent > 50)
            {
                message = "Allocation must be between 1% and 50% of the system drive.";
                return false;
            }

            RestorePointPreflight before = Preflight();
            if (!before.IsAdministrator)
            {
                message = "Administrator rights are required to enable System Protection.\r\n\r\n" +
                    before.Summary();
                return false;
            }
            if (before.PolicyDisabled)
            {
                message = "Group Policy disables System Restore (DisableSR). This app will not override policy.\r\n\r\n" +
                    before.Summary();
                return false;
            }
            if (before.ServiceDisabled)
            {
                message = "A required shadow-copy service is disabled. Set VSS and swprv to Manual in Services first.\r\n\r\n" +
                    before.Summary();
                return false;
            }

            ulong requestedBytes = before.DriveTotalBytes > 0
                ? (ulong)(before.DriveTotalBytes * allocationPercent / 100)
                : 0;
            if (before.ShadowStorageFound && before.ShadowMaxBytes != ulong.MaxValue &&
                requestedBytes > 0 && requestedBytes < before.ShadowMaxBytes)
            {
                message = "The selected allocation (" + allocationPercent.ToString(CultureInfo.InvariantCulture) +
                    "%, about " + RestorePointPreflight.FormatBytes(requestedBytes) +
                    ") is smaller than the current maximum (" +
                    RestorePointPreflight.FormatBytes(before.ShadowMaxBytes) +
                    "). Shrinking shadow storage can delete existing restore points, so this app refuses to shrink it. Choose a larger percentage or use Windows System Protection settings.\r\n\r\n" +
                    before.Summary();
                return false;
            }

            uint returnCode;
            int? hresult;
            string invokeError;
            bool invoked = InvokeSystemRestoreMethod("Enable",
                new Dictionary<string, object> { { "Drive", before.SystemDrive + "\\" } },
                out returnCode, out hresult, out invokeError);
            if (!invoked || returnCode != 0)
            {
                message = "Could not enable System Protection on " + before.SystemDrive + ".\r\n" +
                    "Windows result: " + (invoked ? DescribeReturnCode(returnCode) : invokeError) +
                    "\r\n\r\n" + before.Summary() +
                    "\r\n\r\nNext step: open System Protection settings. If the controls are greyed out, check Group Policy DisableSR/DisableConfig and the VSS/swprv services.";
                AppLog.Error("restore-point", "enable failed drive=" + before.SystemDrive +
                    " returnCode=" + (invoked ? returnCode.ToString(CultureInfo.InvariantCulture) : "none") +
                    " hresult=" + (hresult.HasValue ? "0x" + hresult.Value.ToString("X8", CultureInfo.InvariantCulture) : "none"));
                return false;
            }

            string resizeMessage = string.Empty;
            bool resizeOk = ResizeShadowStorage(before.SystemDrive, allocationPercent, out resizeMessage);
            RestorePointPreflight after = Preflight();
            if (!after.ProtectionEnabled)
            {
                message = "Windows accepted the enable request, but protection still does not show as on for " +
                    before.SystemDrive + ", so this is not verified.\r\n" +
                    (string.IsNullOrEmpty(resizeMessage) ? string.Empty : resizeMessage + "\r\n") +
                    "\r\n" + after.Summary() +
                    "\r\n\r\nNext step: open System Protection settings and verify the drive shows On.";
                AppLog.Warn("restore-point", "enable returned 0 but protection not verified");
                return false;
            }

            message = "System Protection is now verified on for " + before.SystemDrive + "." +
                (resizeOk
                    ? " Shadow-storage allocation was set to " +
                      allocationPercent.ToString(CultureInfo.InvariantCulture) + "%."
                    : " Allocation was not changed: " + resizeMessage) +
                "\r\n\r\n" + after.Summary();
            AppLog.Info("restore-point", "protection enabled verified drive=" + before.SystemDrive +
                " allocationPercent=" + allocationPercent.ToString(CultureInfo.InvariantCulture) +
                " resizeOk=" + resizeOk);
            return resizeOk;
        }

        internal static bool OpenSystemProtectionSettings(out string message)
        {
            try
            {
                string systemRoot = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string exe = Path.Combine(systemRoot, "SystemPropertiesProtection.exe");
                if (!File.Exists(exe))
                    exe = Path.Combine(systemRoot, "SystemPropertiesProtection.exe");
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
                message = "Opened Windows System Protection settings.";
                AppLog.Info("restore-point", "opened SystemPropertiesProtection.exe");
                return true;
            }
            catch (Exception ex)
            {
                message = "Could not open System Protection settings: " + ex.Message +
                    " Search Windows for 'Create a restore point' instead.";
                AppLog.Error("restore-point", ex);
                return false;
            }
        }

        static bool ResizeShadowStorage(string drive, int allocationPercent, out string message)
        {
            message = string.Empty;
            try
            {
                string systemRoot = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string exe = Path.Combine(systemRoot, "vssadmin.exe");
                ProcessStartInfo start = new ProcessStartInfo(exe,
                    "resize shadowstorage /for=" + drive + " /on=" + drive +
                    " /maxsize=" + allocationPercent.ToString(CultureInfo.InvariantCulture) + "%")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (Process process = Process.Start(start))
                {
                    if (process == null)
                    {
                        message = "vssadmin could not be started.";
                        return false;
                    }
                    string output = process.StandardOutput.ReadToEnd();
                    string error = process.StandardError.ReadToEnd();
                    if (!process.WaitForExit(60000))
                    {
                        try { process.Kill(); } catch { }
                        message = "vssadmin timed out after 60 seconds.";
                        return false;
                    }
                    string combined = ((output ?? string.Empty) + " " + (error ?? string.Empty)).Trim();
                    if (process.ExitCode != 0)
                    {
                        message = "vssadmin exit code " +
                            process.ExitCode.ToString(CultureInfo.InvariantCulture) +
                            (string.IsNullOrEmpty(combined) ? "." : ": " + combined);
                        AppLog.Warn("restore-point", "vssadmin resize failed: " + OneLine(message));
                        return false;
                    }
                    message = combined;
                    return true;
                }
            }
            catch (Exception ex)
            {
                message = ex.Message;
                AppLog.Error("restore-point", ex);
                return false;
            }
        }

        static bool InvokeSystemRestoreMethod(string method,
            Dictionary<string, object> parameters, out uint returnCode,
            out int? hresult, out string error)
        {
            returnCode = 0;
            hresult = null;
            error = string.Empty;
            try
            {
                ManagementScope scope = new ManagementScope(@"\\localhost\root\default");
                scope.Options.EnablePrivileges = true;
                scope.Connect();
                ManagementPath path = new ManagementPath("SystemRestore");
                using (ManagementClass restoreClass =
                    new ManagementClass(scope, path, new ObjectGetOptions()))
                using (ManagementBaseObject inParams = restoreClass.GetMethodParameters(method))
                {
                    foreach (KeyValuePair<string, object> parameter in parameters)
                        inParams[parameter.Key] = parameter.Value;
                    using (ManagementBaseObject outParams =
                        restoreClass.InvokeMethod(method, inParams, null))
                    {
                        object value = outParams == null ? null : outParams["ReturnValue"];
                        returnCode = value == null ? 1u : Convert.ToUInt32(value, CultureInfo.InvariantCulture);
                        return true;
                    }
                }
            }
            catch (ManagementException ex)
            {
                hresult = ex.ErrorCode == ManagementStatus.NoError ? (int?)null : (int)ex.ErrorCode;
                error = "WMI " + method + " failed: " + ex.Message +
                    (hresult.HasValue
                        ? " (ManagementStatus " + ex.ErrorCode + ", 0x" +
                          hresult.Value.ToString("X8", CultureInfo.InvariantCulture) + ")"
                        : string.Empty) +
                    ". " + DescribeHResult(hresult);
                AppLog.Error("restore-point", ex);
                return false;
            }
            catch (Exception ex)
            {
                hresult = ex.HResult;
                error = method + " failed: " + ex.Message +
                    " (HRESULT 0x" + ex.HResult.ToString("X8", CultureInfo.InvariantCulture) +
                    "). " + DescribeHResult(hresult);
                AppLog.Error("restore-point", ex);
                return false;
            }
        }

        static string DescribeReturnCode(uint code)
        {
            string name;
            string meaning;
            switch (code)
            {
                case 0:
                    name = "ERROR_SUCCESS"; meaning = "the call succeeded"; break;
                case 10:
                    name = "ERROR_BAD_ENVIRONMENT"; meaning = "called in Safe Mode"; break;
                case 13:
                    name = "ERROR_INVALID_DATA"; meaning = "invalid data or sequence number"; break;
                case 80:
                    name = "ERROR_FILE_EXISTS"; meaning = "pending file-rename operations may exist"; break;
                case 112:
                    name = "ERROR_DISK_FULL"; meaning = "System Restore standby because disk space is low"; break;
                case 1058:
                    name = "ERROR_SERVICE_DISABLED"; meaning = "System Restore or a required service is disabled"; break;
                case 1359:
                    name = "ERROR_INTERNAL_ERROR"; meaning = "Windows reported an internal System Restore error"; break;
                case 1460:
                    name = "ERROR_TIMEOUT"; meaning = "timed out waiting for the restore-point mutex; another creation may be running"; break;
                default:
                    name = "Win32 code"; meaning = "see preflight and Event Viewer for the cause"; break;
            }
            return code.ToString(CultureInfo.InvariantCulture) + " (" + name + "): " + meaning + ".";
        }

        static string DescribeHResult(int? hresult)
        {
            if (!hresult.HasValue) return string.Empty;
            switch (unchecked((uint)hresult.Value))
            {
                case 0x80070422:
                    return "0x80070422 means a required service is disabled or cannot be started; check System Protection, VSS and swprv.";
                case 0x80041003:
                    return "0x80041003 is WMI access denied; run as administrator.";
                case 0x80041010:
                    return "0x80041010 is WMI invalid class; System Restore may be unavailable on this Windows edition/installation.";
                case 0x80042302:
                    return "0x80042302 is a VSS provider error; check VSS writers/services and Event Viewer.";
                case 0x81000203:
                    return "0x81000203 means System Protection could not start; check policy and shadow-copy services.";
                default:
                    return "Check the preflight state and Event Viewer System log for this HRESULT.";
            }
        }

        static string NextStep(RestorePointPreflight preflight)
        {
            if (!preflight.IsAdministrator)
                return "restart this app as administrator, then retry.";
            if (preflight.PolicyDisabled)
                return "ask an administrator to review the System Restore Group Policy; do not bypass policy.";
            if (preflight.ServiceDisabled)
                return "set VSS and Microsoft Software Shadow Copy Provider to Manual in Services, then retry.";
            if (preflight.NeedsEnable)
                return "use Enable System Protection in this tab (with confirmation) or open Windows System Protection settings, then retry creation.";
            if (preflight.ThrottleLikely)
                return "check whether the latest recent point already covers the planned change; otherwise wait for the frequency window.";
            return "review the preflight values above and retry.";
        }

        static string GetSystemDrive()
        {
            try
            {
                string root = Path.GetPathRoot(Environment.SystemDirectory);
                if (!string.IsNullOrEmpty(root) && root.Length >= 2)
                    return root.Substring(0, 2).ToUpperInvariant();
            }
            catch { }
            return "C:";
        }

        static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    return identity != null &&
                        new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        static int? ReadRegistryDword(string keyPath, string valueName)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(keyPath, false))
                {
                    if (key == null) return null;
                    object value = key.GetValue(valueName, null);
                    if (value == null) return null;
                    return Convert.ToInt32(value, CultureInfo.InvariantCulture);
                }
            }
            catch { return null; }
        }

        static void ReadService(string serviceName, out string status,
            out string startType, RestorePointPreflight result)
        {
            status = "Unknown";
            startType = "Unknown";
            try
            {
                using (ServiceController service = new ServiceController(serviceName))
                {
                    status = service.Status.ToString();
                    startType = service.StartType.ToString();
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("Could not read service " + serviceName + ": " + ex.Message);
            }
        }

        static void ReadDriveSpace(RestorePointPreflight result)
        {
            try
            {
                DriveInfo drive = new DriveInfo(result.SystemDrive + "\\");
                if (drive.IsReady)
                {
                    result.DriveTotalBytes = drive.TotalSize;
                    result.DriveFreeBytes = drive.AvailableFreeSpace;
                }
            }
            catch (Exception ex)
            {
                result.Warnings.Add("Could not read system-drive free space: " + ex.Message);
            }
        }

        static void ReadShadowStorage(RestorePointPreflight result)
        {
            try
            {
                string volumeDeviceId = GetVolumeDeviceId(result.SystemDrive);
                ManagementScope scope = new ManagementScope(@"\\localhost\root\cimv2");
                scope.Options.EnablePrivileges = true;
                ObjectQuery query = new ObjectQuery(
                    "SELECT Volume, DiffVolume, UsedSpace, AllocatedSpace, MaxSpace FROM Win32_ShadowStorage");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject item in results)
                    {
                        using (item)
                        {
                            string volume = Convert.ToString(item["Volume"], CultureInfo.InvariantCulture);
                            if (!VolumeMatches(volume, volumeDeviceId, result.SystemDrive))
                                continue;
                            result.ShadowStorageFound = true;
                            result.ShadowUsedBytes = ToUInt64(item["UsedSpace"]);
                            result.ShadowAllocatedBytes = ToUInt64(item["AllocatedSpace"]);
                            result.ShadowMaxBytes = ToUInt64(item["MaxSpace"]);
                            break;
                        }
                    }
                }
                result.ProtectionKnown = true;
                result.ProtectionEnabled = result.ShadowStorageFound;
            }
            catch (Exception ex)
            {
                result.ProtectionKnown = false;
                result.ProtectionEnabled = false;
                result.Warnings.Add("Could not read Win32_ShadowStorage, so protection state is unknown: " +
                    ex.Message);
                AppLog.Warn("restore-point", "shadow storage read failed: " + ex.Message);
            }
        }

        static string GetVolumeDeviceId(string drive)
        {
            try
            {
                ManagementScope scope = new ManagementScope(@"\\localhost\root\cimv2");
                ObjectQuery query = new ObjectQuery(
                    "SELECT DeviceID, DriveLetter FROM Win32_Volume WHERE DriveLetter = '" +
                    drive.Replace("'", string.Empty) + "'");
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject item in results)
                    {
                        using (item)
                            return Convert.ToString(item["DeviceID"], CultureInfo.InvariantCulture);
                    }
                }
            }
            catch { }
            return string.Empty;
        }

        static bool VolumeMatches(string volumeReference, string deviceId, string drive)
        {
            if (string.IsNullOrEmpty(volumeReference)) return false;
            if (!string.IsNullOrEmpty(deviceId) &&
                volumeReference.IndexOf(deviceId, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return volumeReference.IndexOf("DriveLetter=\"" + drive + "\"",
                    StringComparison.OrdinalIgnoreCase) >= 0 ||
                volumeReference.IndexOf("DriveLetter='" + drive + "'",
                    StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static ulong ToUInt64(object value)
        {
            if (value == null) return 0;
            try { return Convert.ToUInt64(value, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        static string OneLine(string text)
        {
            return (text ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
        }
    }
}
