using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Weekly scheduled / silent report sending (Batch C, item 10).
    ///
    /// Uses the Windows Task Scheduler command-line tool schtasks.exe as a
    /// child process (no shell, every argument individually quoted, timeout,
    /// captured output). Flags verified against Microsoft Learn before
    /// coding (Evidence Rule - never assume CLI flags):
    ///   schtasks /create /sc WEEKLY /d MON-SUN /st HH:mm (24-hour)
    ///            /tn &lt;name&gt; /tr &lt;program + args&gt; /it /rl HIGHEST /f
    ///   schtasks /query  /tn &lt;name&gt; /fo LIST /v
    ///   schtasks /delete /tn &lt;name&gt; /f
    /// Sources: learn.microsoft.com "schtasks create", "schtasks query",
    /// "schtasks delete" (Windows commands reference).
    ///   /it  = run only when the run-as user is logged on (interactive
    ///          only). No /ru and no /rp are passed, so NO password is ever
    ///          stored by this app or by Task Scheduler for this task.
    ///          Limitation, by design: if nobody is logged on at the
    ///          scheduled time, the run is skipped (it does not wake the PC
    ///          or run as SYSTEM).
    ///   /rl HIGHEST = highest privileges. Required here because the app
    ///          manifest is requireAdministrator: with LIMITED the silent
    ///          run would stop at a UAC prompt instead of sending. The task
    ///          still runs as the same logged-on user, just elevated, and
    ///          creating it requires the admin rights the app already has.
    ///   /f   = overwrite an existing task with the same name (create) /
    ///          suppress the confirmation prompt (delete). The UI asks for
    ///          its own strong confirmation before either call.
    ///
    /// The task runs the current executable (published name
    /// AIO_Helpdesk_Tools_VERSION.exe; build output Optimizer.exe) with
    /// /sendreport. The exe path is always resolved from the running
    /// process, never a hard-coded file name, so the packaging rename
    /// cannot break the registered task.
    /// Program.cs handles /sendreport before the single-instance mutex and
    /// before any UI, so it works while the GUI is open and never shows a
    /// window. RunSilentReportAsync below generates the ISO 27001 report,
    /// notes the asset change-diff count (item 9) in the operator note,
    /// dispatches to every enabled + valid channel through the Batch B
    /// delivery log / offline retry queue, retries due queued deliveries,
    /// and refreshes the asset snapshot baseline.
    /// Exit codes: 0 = generated and every attempted channel succeeded;
    /// 3 = generated but at least one channel failed (queued for retry);
    /// 2 = generated locally but no enabled+valid channel to send to;
    /// 1 = report generation failed.
    /// </summary>
    internal sealed class SchtasksResult {
        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string Output { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }

    internal static class ScheduledReportHelper {
        internal const string TaskName = "AIO Tools IT Helpdesk Weekly Report";
        internal const string SilentSwitch = "/sendreport";
        const int SchtasksTimeoutMs = 30000;

        internal static string CurrentExePath
        {
            get
            {
                try
                {
                    using (Process current = Process.GetCurrentProcess())
                    {
                        if (current.MainModule != null &&
                            !string.IsNullOrWhiteSpace(current.MainModule.FileName))
                        {
                            return current.MainModule.FileName;
                        }
                    }
                }
                catch { }
                // Fallback must not assume the build-output name: the
                // published exe is renamed at packaging time
                // (AIO_Helpdesk_Tools_VERSION.exe). FriendlyName is the file
                // name of the running executable, whatever it is called.
                string baseDir = AppDomain.CurrentDomain.BaseDirectory ?? Environment.CurrentDirectory;
                string exeName = AppDomain.CurrentDomain.FriendlyName;
                if (string.IsNullOrWhiteSpace(exeName))
                {
                    return baseDir;
                }
                return Path.Combine(baseDir, exeName);
            }
        }

        internal static string DayCode(DayOfWeek day)
        {
            switch (day)
            {
                case DayOfWeek.Monday: return "MON";
                case DayOfWeek.Tuesday: return "TUE";
                case DayOfWeek.Wednesday: return "WED";
                case DayOfWeek.Thursday: return "THU";
                case DayOfWeek.Friday: return "FRI";
                case DayOfWeek.Saturday: return "SAT";
                default: return "SUN";
            }
        }

        // Builds the exact argument string (also shown in the confirmation
        // dialog so the owner sees precisely what will be registered).
        // The /tr value itself contains a quoted exe path, so it is quoted
        // as one argument with inner quotes backslash-escaped - the standard
        // Windows command-line quoting rule schtasks parses with.
        internal static string BuildCreateArguments(DayOfWeek day, TimeSpan time, string exePath)
        {
            string taskRun = "\"" + exePath + "\" " + SilentSwitch;
            string startTime = string.Format(CultureInfo.InvariantCulture,
                "{0:00}:{1:00}", time.Hours, time.Minutes);
            return "/create" +
                   " /tn " + QuoteArg(TaskName) +
                   " /tr " + QuoteArg(taskRun) +
                   " /sc WEEKLY" +
                   " /d " + DayCode(day) +
                   " /st " + startTime +
                   " /it" +
                   " /rl HIGHEST" +
                   " /f";
        }

        internal static SchtasksResult CreateWeeklyTask(DayOfWeek day, TimeSpan time)
        {
            string exePath = CurrentExePath;
            if (!File.Exists(exePath))
            {
                return new SchtasksResult
                {
                    Success = false,
                    ExitCode = -1,
                    Message = "Executable not found at " + exePath +
                              " - keep the app in a stable folder before scheduling."
                };
            }
            SchtasksResult result = RunSchtasks(BuildCreateArguments(day, time, exePath));
            result.Message = result.Success
                ? "Weekly task created: every " + day + " at " +
                  string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", time.Hours, time.Minutes) +
                  " (only while you are logged on, no password stored)."
                : "schtasks /create failed (exit " + result.ExitCode + "). " + FirstLine(result.Output);
            return result;
        }

        internal static SchtasksResult QueryTask()
        {
            SchtasksResult result = RunSchtasks(
                "/query /tn " + QuoteArg(TaskName) + " /fo LIST /v");
            result.Message = result.Success
                ? "Task exists."
                : "Task not found (not scheduled yet, or already removed).";
            return result;
        }

        internal static SchtasksResult DeleteTask()
        {
            SchtasksResult result = RunSchtasks(
                "/delete /tn " + QuoteArg(TaskName) + " /f");
            result.Message = result.Success
                ? "Weekly task removed. No further automatic reports will be sent."
                : "schtasks /delete failed (exit " + result.ExitCode + "). " + FirstLine(result.Output);
            return result;
        }

        // Internal (not private) so ScheduledYaraScanHelper (Batch D item 13)
        // reuses the exact same System32/no-shell/timeout runner.
        internal static SchtasksResult RunSchtasks(string arguments)
        {
            // Absolute System32 path: never resolve schtasks.exe via PATH,
            // so a planted schtasks.exe beside the app cannot be executed.
            string system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
            string schtasksPath = Path.Combine(system32, "schtasks.exe");
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = schtasksPath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            try
            {
                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return new SchtasksResult
                        {
                            Success = false, ExitCode = -1,
                            Message = "schtasks.exe could not be started."
                        };
                    }
                    // Read both streams asynchronously: reading one to the end
                    // before the other can deadlock if the child fills a pipe.
                    Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
                    Task<string> stderrTask = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(SchtasksTimeoutMs))
                    {
                        try { process.Kill(); }
                        catch { }
                        return new SchtasksResult
                        {
                            Success = false, ExitCode = -1,
                            Message = "schtasks.exe timed out after 30 seconds and was stopped."
                        };
                    }
                    string output = SafeResult(stdoutTask) + SafeResult(stderrTask);
                    return new SchtasksResult
                    {
                        Success = process.ExitCode == 0,
                        ExitCode = process.ExitCode,
                        Output = output.Trim()
                    };
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ScheduledReportHelper.RunSchtasks",
                    "schtasks.exe invocation failed (arguments not logged).", ex.GetType().Name);
                return new SchtasksResult
                {
                    Success = false, ExitCode = -1,
                    Message = "schtasks.exe could not be run: " + ex.GetType().Name
                };
            }
        }

        static string SafeResult(Task<string> task)
        {
            try { return task.GetAwaiter().GetResult() ?? string.Empty; }
            catch { return string.Empty; }
        }

        // Standard Windows quoting: wrap in quotes, backslash-escape inner
        // quotes, and double backslashes that precede a quote or the end.
        internal static string QuoteArg(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                }
                backslashes = 0;
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : string.Empty;
        }

        // ---- Silent run (/sendreport) ----

        internal static async Task<int> RunSilentReportAsync()
        {
            string configPath = string.Empty;
            string loadWarning = string.Empty;
            ReportAppConfig config = ConfigJsHelper.Load(out configPath, out loadWarning);
            if (config == null) config = new ReportAppConfig();
            config.EnsureDefaults();
            if (!string.IsNullOrWhiteSpace(loadWarning))
            {
                Logger.LogError("ScheduledReportHelper.RunSilentReport",
                    "Config load warning during silent run (no secret values).", "warning");
            }

            List<string> channelKeys = EnabledValidChannels(config);

            // Item 9 integration (low-risk): the diff count rides in the
            // operator note; full diff detail stays in the Asset & Schedule
            // tab / diff export, so the report digest format is unchanged.
            string note = "Scheduled weekly report (" + SilentSwitch + ").";
            AssetInventory inventory = null;
            try
            {
                inventory = AssetInventoryHelper.Collect(null, null);
                AssetInventory previous = AssetInventoryHelper.LoadSnapshot();
                AssetDiff diff = AssetInventoryHelper.Diff(previous, inventory);
                note += diff.IsBaseline
                    ? " Asset baseline established (" + inventory.AssetIdShort + ")."
                    : " Asset changes since previous snapshot: " +
                      diff.ChangeCount.ToString(CultureInfo.InvariantCulture) +
                      " (see Asset & Schedule tab for detail).";
            }
            catch (Exception ex)
            {
                Logger.LogError("ScheduledReportHelper.RunSilentReport",
                    "Asset inventory failed during silent run; report still sent.",
                    ex.GetType().Name);
                note += " Asset inventory unavailable this run.";
            }

            GeneratedAuditReport report;
            try
            {
                report = AuditReportGenerator.BuildAndSave(config, note);
            }
            catch (Exception ex)
            {
                Logger.LogError("ScheduledReportHelper.RunSilentReport",
                    "Report generation failed during silent run.", ex.GetType().Name);
                return 1;
            }

            // Snapshot baseline advances only AFTER successful delivery
            // (below). Saving it here would erase the diff if delivery
            // then failed, and the next report would claim "no changes".
            if (channelKeys.Count == 0)
            {
                Logger.LogError("ScheduledReportHelper.RunSilentReport",
                    "Silent report generated locally but no enabled+valid channel is configured.",
                    "no-channel");
                await RetryDueQuietlyAsync(config).ConfigureAwait(false);
                return 2;
            }

            int failures = 0;
            foreach (string channelKey in channelKeys)
            {
                // Batch B path: logged, and failures queue for offline retry.
                ChannelDeliveryResult result = await ReportDeliveryService.SendChannelAsync(
                    channelKey, config, report, false).ConfigureAwait(false);
                if (result == null || !result.Success) failures++;
            }

            if (failures == 0 && inventory != null)
            {
                try { AssetInventoryHelper.SaveSnapshot(inventory); }
                catch (Exception ex)
                {
                    Logger.LogError("ScheduledReportHelper.RunSilentReport",
                        "Asset snapshot save failed after successful delivery.", ex.GetType().Name);
                }
            }
            else if (failures > 0)
            {
                Logger.LogError("ScheduledReportHelper.RunSilentReport",
                    "Delivery failed; asset snapshot baseline NOT advanced, so the diff is reported again next run.", "snapshot-held");
            }

            await RetryDueQuietlyAsync(config).ConfigureAwait(false);
            return failures == 0 ? 0 : 3;
        }

        static async Task RetryDueQuietlyAsync(ReportAppConfig config)
        {
            try
            {
                foreach (DeliveryLogEntry entry in DeliveryLogStore.DueEntries(DateTime.UtcNow))
                {
                    await ReportDeliveryService.RetryEntryAsync(entry, config)
                        .ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("ScheduledReportHelper.RetryDue",
                    "Due-delivery retry failed during silent run.", ex.GetType().Name);
            }
        }

        internal static List<string> EnabledValidChannels(ReportAppConfig config)
        {
            List<string> keys = new List<string>();
            if (config == null) return keys;
            config.EnsureDefaults();
            string reason = string.Empty;
            if (config.Channels.MsTeams.IsValid(out reason)) keys.Add("msteams");
            if (config.Channels.Slack.IsValid(out reason)) keys.Add("slack");
            if (config.Channels.Discord.IsValid(out reason)) keys.Add("discord");
            if (config.Channels.Telegram.IsValid(out reason)) keys.Add("telegram");
            if (config.Channels.Email.IsValid(out reason)) keys.Add("email");
            return keys;
        }
    }
}
