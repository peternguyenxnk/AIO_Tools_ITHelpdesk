using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Windows Task Scheduler integration for Copy Queue jobs.
    /// Tasks live under \AIO_Tools_ITHelpdesk\CopyQueue\&lt;job name&gt;
    /// so they are visible and manageable in taskschd.msc.
    /// Registration uses schtasks /create /xml because the
    /// StartWhenAvailable ("run missed task as soon as possible")
    /// setting and multi-time daily triggers cannot be expressed with
    /// plain schtasks switches. No password is stored: the task runs
    /// as the logged-on user (InteractiveToken) at highest available
    /// privileges, matching the app's requireAdministrator manifest.
    /// Limitation, by design: if nobody is logged on, the run waits
    /// until logon (StartWhenAvailable) instead of running as SYSTEM.
    /// Edits made directly in Task Scheduler are respected: refresh
    /// reads the real task state; re-registering from the app
    /// overwrites the task definition with the app's job parameters.
    /// </summary>
    internal enum CopyScheduleKind { Hourly, Daily, Weekly }

    internal sealed class CopyScheduleSpec {
        public CopyScheduleKind Kind { get; set; }
        public int IntervalHours { get; set; }
        // "HH:mm" entries; daily supports several times per day.
        public List<string> Times { get; set; }
        // DayOfWeek values as ints for stable JSON.
        public List<int> Days { get; set; }
        public bool StartWhenAvailable { get; set; }

        public CopyScheduleSpec()
        {
            Kind = CopyScheduleKind.Daily;
            IntervalHours = 2;
            Times = new List<string> { "12:00", "17:30" };
            Days = new List<int> { 1, 2, 3, 4, 5 }; // Mon-Fri
            StartWhenAvailable = true;
        }
    }

    internal sealed class CopyScheduledTaskInfo {
        public string TaskPath;
        public bool Exists;
        public bool? Enabled;
        public string State;
        public string NextRun;
        public string LastRun;
        public string LastResult;
        public string RawDetail;
    }

    internal static class CopyQueueScheduleHelper {
        internal const string TaskFolder = "\\AIO_Tools_ITHelpdesk\\CopyQueue";

        internal static string SanitizeTaskName(string name)
        {
            string cleaned = (name ?? "Job").Trim();
            foreach (char c in new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' })
                cleaned = cleaned.Replace(c, '-');
            if (cleaned.Length == 0) cleaned = "Job";
            if (cleaned.Length > 80) cleaned = cleaned.Substring(0, 80);
            return cleaned;
        }

        internal static string TaskPathFor(CopyJob job)
        {
            return TaskFolder + "\\" + SanitizeTaskName(job.Name);
        }

        internal static string JobPresetPath(CopyJob job)
        {
            string folder = Path.Combine(CopyQueueHelper.AppDataFolder, "jobs");
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, job.Id + ".json");
        }

        static string XmlEscape(string text)
        {
            return SecurityElement.Escape(text ?? string.Empty);
        }

        static bool TryParseTime(string text, out int hour, out int minute)
        {
            hour = 0; minute = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Trim().Split(':');
            if (parts.Length != 2) return false;
            return int.TryParse(parts[0], out hour) &&
                   int.TryParse(parts[1], out minute) &&
                   hour >= 0 && hour <= 23 && minute >= 0 && minute <= 59;
        }

        internal static string ValidateSpec(CopyScheduleSpec spec)
        {
            if (spec == null) return "No schedule.";
            if (spec.Kind == CopyScheduleKind.Hourly)
            {
                if (spec.IntervalHours < 1 || spec.IntervalHours > 23)
                    return "Hourly interval must be 1-23 hours.";
                return null;
            }
            if (spec.Times == null || spec.Times.Count == 0)
                return "Add at least one time (HH:mm).";
            foreach (string time in spec.Times)
            {
                int h, m;
                if (!TryParseTime(time, out h, out m))
                    return "Invalid time '" + time + "' - use HH:mm (24-hour).";
            }
            if (spec.Kind == CopyScheduleKind.Weekly &&
                (spec.Days == null || spec.Days.Count == 0))
                return "Pick at least one weekday.";
            return null;
        }

        static string DayElement(int day)
        {
            switch ((DayOfWeek)day)
            {
                case DayOfWeek.Sunday: return "Sunday";
                case DayOfWeek.Monday: return "Monday";
                case DayOfWeek.Tuesday: return "Tuesday";
                case DayOfWeek.Wednesday: return "Wednesday";
                case DayOfWeek.Thursday: return "Thursday";
                case DayOfWeek.Friday: return "Friday";
                default: return "Saturday";
            }
        }

        internal static string BuildTaskXml(CopyJob job, string exePath,
            string presetPath)
        {
            CopyScheduleSpec spec = job.Schedule ?? new CopyScheduleSpec();
            DateTime today = DateTime.Today;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-16\"?>");
            sb.AppendLine("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">");
            sb.AppendLine("  <RegistrationInfo>");
            sb.AppendLine("    <Description>Copy Queue job: " +
                          XmlEscape(job.Name) + "</Description>");
            sb.AppendLine("    <URI>" + XmlEscape(TaskPathFor(job)) + "</URI>");
            sb.AppendLine("  </RegistrationInfo>");
            sb.AppendLine("  <Triggers>");
            if (spec.Kind == CopyScheduleKind.Hourly)
            {
                string start = today.ToString("yyyy-MM-dd",
                    CultureInfo.InvariantCulture) + "T00:00:00";
                sb.AppendLine("    <TimeTrigger>");
                sb.AppendLine("      <StartBoundary>" + start + "</StartBoundary>");
                sb.AppendLine("      <Enabled>true</Enabled>");
                sb.AppendLine("      <Repetition>");
                sb.AppendLine("        <Interval>PT" + spec.IntervalHours + "H</Interval>");
                sb.AppendLine("        <StopAtDurationEnd>false</StopAtDurationEnd>");
                sb.AppendLine("      </Repetition>");
                sb.AppendLine("    </TimeTrigger>");
            }
            else
            {
                foreach (string time in spec.Times)
                {
                    int h, m;
                    if (!TryParseTime(time, out h, out m)) continue;
                    string start = today.ToString("yyyy-MM-dd",
                        CultureInfo.InvariantCulture) + string.Format(
                        CultureInfo.InvariantCulture, "T{0:00}:{1:00}:00", h, m);
                    sb.AppendLine("    <CalendarTrigger>");
                    sb.AppendLine("      <StartBoundary>" + start + "</StartBoundary>");
                    sb.AppendLine("      <Enabled>true</Enabled>");
                    if (spec.Kind == CopyScheduleKind.Daily)
                    {
                        sb.AppendLine("      <ScheduleByDay>");
                        sb.AppendLine("        <DaysInterval>1</DaysInterval>");
                        sb.AppendLine("      </ScheduleByDay>");
                    }
                    else
                    {
                        sb.AppendLine("      <ScheduleByWeek>");
                        sb.AppendLine("        <WeeksInterval>1</WeeksInterval>");
                        sb.AppendLine("        <DaysOfWeek>");
                        foreach (int day in spec.Days)
                            sb.AppendLine("          <" + DayElement(day) + " />");
                        sb.AppendLine("        </DaysOfWeek>");
                        sb.AppendLine("      </ScheduleByWeek>");
                    }
                    sb.AppendLine("    </CalendarTrigger>");
                }
            }
            sb.AppendLine("  </Triggers>");
            sb.AppendLine("  <Principals>");
            sb.AppendLine("    <Principal id=\"Author\">");
            string userId = string.Empty;
            try { userId = WindowsIdentity.GetCurrent().Name; } catch { }
            if (userId.Length > 0)
                sb.AppendLine("      <UserId>" + XmlEscape(userId) + "</UserId>");
            sb.AppendLine("      <LogonType>InteractiveToken</LogonType>");
            sb.AppendLine("      <RunLevel>HighestAvailable</RunLevel>");
            sb.AppendLine("    </Principal>");
            sb.AppendLine("  </Principals>");
            sb.AppendLine("  <Settings>");
            sb.AppendLine("    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>");
            sb.AppendLine("    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>");
            sb.AppendLine("    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>");
            sb.AppendLine("    <AllowHardTerminate>true</AllowHardTerminate>");
            sb.AppendLine("    <StartWhenAvailable>" +
                          (spec.StartWhenAvailable ? "true" : "false") +
                          "</StartWhenAvailable>");
            sb.AppendLine("    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>");
            sb.AppendLine("    <AllowStartOnDemand>true</AllowStartOnDemand>");
            sb.AppendLine("    <Enabled>true</Enabled>");
            sb.AppendLine("    <Hidden>false</Hidden>");
            sb.AppendLine("    <RunOnlyIfIdle>false</RunOnlyIfIdle>");
            sb.AppendLine("    <WakeToRun>false</WakeToRun>");
            sb.AppendLine("    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>");
            sb.AppendLine("    <Priority>7</Priority>");
            sb.AppendLine("  </Settings>");
            sb.AppendLine("  <Actions Context=\"Author\">");
            sb.AppendLine("    <Exec>");
            sb.AppendLine("      <Command>" + XmlEscape(exePath) + "</Command>");
            sb.AppendLine("      <Arguments>" + XmlEscape(
                CopyQueueHelper.HeadlessSwitch + "\"" + presetPath + "\"") +
                "</Arguments>");
            sb.AppendLine("      <WorkingDirectory>" + XmlEscape(
                Path.GetDirectoryName(exePath) ?? string.Empty) +
                "</WorkingDirectory>");
            sb.AppendLine("    </Exec>");
            sb.AppendLine("  </Actions>");
            sb.AppendLine("</Task>");
            return sb.ToString();
        }

        /// <summary>Register or modify (overwrite) the task for a job.</summary>
        internal static SchtasksResult RegisterOrModify(CopyJob job)
        {
            string specError = ValidateSpec(job.Schedule);
            if (specError != null)
                return new SchtasksResult { Success = false, ExitCode = -1, Message = specError };
            string exePath = ScheduledReportHelper.CurrentExePath;
            if (!File.Exists(exePath))
                return new SchtasksResult {
                    Success = false, ExitCode = -1,
                    Message = "Executable not found at " + exePath +
                              " - keep the app in a stable folder before scheduling."
                };
            string presetPath = JobPresetPath(job);
            // Local scheduled preset keeps the DPAPI blob (never
            // plaintext); exported presets strip it.
            CopyQueueHelper.SavePreset(presetPath,
                new List<CopyJob> { job }, true);
            string xmlPath = Path.Combine(Path.GetTempPath(),
                "copyqueue-task-" + job.Id + ".xml");
            try
            {
                File.WriteAllText(xmlPath, BuildTaskXml(job, exePath, presetPath),
                    Encoding.Unicode);
                SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                    "/create /tn " + ScheduledReportHelper.QuoteArg(TaskPathFor(job)) +
                    " /xml " + ScheduledReportHelper.QuoteArg(xmlPath) + " /f");
                result.Message = result.Success
                    ? "Scheduled task registered: " + TaskPathFor(job)
                    : "schtasks /create failed (exit " + result.ExitCode + "). " +
                      FirstLine(result.Output);
                return result;
            }
            finally { try { File.Delete(xmlPath); } catch { } }
        }

        internal static SchtasksResult DeleteTask(string taskPath)
        {
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                "/delete /tn " + ScheduledReportHelper.QuoteArg(taskPath) + " /f");
            result.Message = result.Success
                ? "Scheduled task deleted: " + taskPath
                : "schtasks /delete failed (exit " + result.ExitCode + "). " +
                  FirstLine(result.Output);
            return result;
        }

        internal static SchtasksResult SetEnabled(string taskPath, bool enabled)
        {
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                "/change /tn " + ScheduledReportHelper.QuoteArg(taskPath) +
                (enabled ? " /enable" : " /disable"));
            result.Message = result.Success
                ? (enabled ? "Task enabled: " : "Task disabled: ") + taskPath
                : "schtasks /change failed (exit " + result.ExitCode + "). " +
                  FirstLine(result.Output);
            return result;
        }

        internal static SchtasksResult RunNow(string taskPath)
        {
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                "/run /tn " + ScheduledReportHelper.QuoteArg(taskPath));
            result.Message = result.Success
                ? "Task started: " + taskPath
                : "schtasks /run failed (exit " + result.ExitCode + "). " +
                  FirstLine(result.Output);
            return result;
        }

        /// <summary>
        /// Reads the real Task Scheduler state for one task. Field
        /// labels in schtasks output follow the Windows display
        /// language; when a label is not recognized the raw detail is
        /// kept so the UI can show it honestly instead of guessing.
        /// </summary>
        internal static CopyScheduledTaskInfo QueryTask(string taskPath)
        {
            CopyScheduledTaskInfo info = new CopyScheduledTaskInfo {
                TaskPath = taskPath, Exists = false,
                State = string.Empty, NextRun = string.Empty,
                LastRun = string.Empty, LastResult = string.Empty,
                RawDetail = string.Empty
            };
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                "/query /tn " + ScheduledReportHelper.QuoteArg(taskPath) +
                " /fo LIST /v");
            if (!result.Success) return info;
            info.Exists = true;
            info.RawDetail = result.Output;
            foreach (string line in result.Output.Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string key = line.Substring(0, colon).Trim();
                string value = line.Substring(colon + 1).Trim();
                if (key.Equals("Status", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("State", StringComparison.OrdinalIgnoreCase))
                    info.State = value;
                else if (key.Equals("Next Run Time", StringComparison.OrdinalIgnoreCase))
                    info.NextRun = value;
                else if (key.Equals("Last Run Time", StringComparison.OrdinalIgnoreCase))
                    info.LastRun = value;
                else if (key.Equals("Last Result", StringComparison.OrdinalIgnoreCase))
                    info.LastResult = value;
                else if (key.Equals("Scheduled Task State",
                             StringComparison.OrdinalIgnoreCase))
                {
                    info.Enabled = value.IndexOf("Enabled",
                        StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            if (info.State.Length == 0)
                info.State = info.Enabled == false ? "Disabled" : "Ready";
            return info;
        }

        /// <summary>
        /// Lists task paths in the CopyQueue folder, including orphan
        /// tasks whose job is no longer in the app list.
        /// </summary>
        internal static List<string> ListFolderTaskPaths()
        {
            List<string> paths = new List<string>();
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                "/query /fo CSV /nh");
            if (!result.Success) return paths;
            foreach (string line in result.Output.Split('\n'))
            {
                string trimmed = line.Trim();
                if (!trimmed.StartsWith("\"", StringComparison.Ordinal)) continue;
                int end = trimmed.IndexOf('"', 1);
                if (end <= 1) continue;
                string path = trimmed.Substring(1, end - 1);
                if (path.StartsWith(TaskFolder + "\\",
                        StringComparison.OrdinalIgnoreCase) &&
                    !paths.Contains(path))
                    paths.Add(path);
            }
            return paths;
        }

        internal static string LatestLogPath()
        {
            string folder = Path.Combine(CopyQueueHelper.AppDataFolder, "logs");
            if (!Directory.Exists(folder)) return null;
            string latest = null;
            DateTime latestTime = DateTime.MinValue;
            foreach (string file in Directory.GetFiles(folder, "copyqueue-*.log"))
            {
                DateTime time = File.GetLastWriteTimeUtc(file);
                if (time > latestTime) { latestTime = time; latest = file; }
            }
            return latest;
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string[] lines = text.Split('\n');
            foreach (string line in lines)
                if (line.Trim().Length > 0) return line.Trim();
            return string.Empty;
        }
    }
}
