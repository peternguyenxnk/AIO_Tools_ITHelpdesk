using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Weekly scheduled YARA scan (Batch D, item 13).
    ///
    /// Reuses the Batch C schtasks pattern exactly (ScheduledReportHelper):
    /// schtasks.exe from System32 as a child process, no shell, individually
    /// quoted arguments. Flags verified against Microsoft Learn
    /// ("schtasks create/query/delete", Windows commands reference):
    ///   /create /tn &lt;name&gt; /tr "&lt;exe&gt; /yarascan" /sc WEEKLY
    ///           /d MON-SUN /st HH:mm /it /rl HIGHEST /f
    ///   /query  /tn &lt;name&gt; /fo LIST /v
    ///   /delete /tn &lt;name&gt; /f
    /// /it = runs only while the user is logged on; no /ru and no /rp are
    /// passed, so NO password is stored. Off/logged-out weeks are skipped
    /// and the PC is not woken. /rl HIGHEST is required by the
    /// requireAdministrator manifest (LIMITED would stop at a UAC prompt).
    ///
    /// The silent /yarascan run (handled in Program.cs before the
    /// single-instance mutex, so it works while the GUI is open) scans the
    /// Downloads folder and the Startup folders recursively with every rule
    /// in rules\ and the bundled tools\yara64.exe, saves JSON + HTML results
    /// under %APPDATA%\AIO_Tools_ITHelpdesk\yara-scans\, and - only when
    /// there are matches or scan errors - dispatches a summary through the
    /// Batch B delivery log / retry queue to every enabled + valid channel.
    /// A clean scan stays local, so channels are not spammed weekly.
    /// Exit codes: 0 = scan completed, no matches; 4 = matches found;
    /// 3 = scan completed but at least one dispatch failed (queued for
    /// retry); 1 = scan could not run (engine/rules/targets missing or
    /// results could not be saved). Precedence: 1, then 3, then 4, then 0.
    /// </summary>
    internal static class ScheduledYaraScanHelper {
        internal const string TaskName = "AIO Tools IT Helpdesk Weekly YARA Scan";
        internal const string SilentSwitch = "/yarascan";
        const int ScanTimeoutSeconds = 600;
        const int MaxFileSizeMb = 256;

        internal static string ResultsFolder
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "yara-scans"); }
        }

        /// <summary>Last scheduled-scan verdict, read back for the panel status bar.</summary>
        internal sealed class LatestScheduledResult {
            public bool Exists { get; set; }
            public YaraScannerHelper.ScanVerdict Verdict { get; set; }
            public string FinishedUtc { get; set; }
            public int FindingCount { get; set; }
            public int ErrorCount { get; set; }
            public string Targets { get; set; }
        }

        /// <summary>
        /// Reads latest.json written by the silent /yarascan run so the
        /// Rule Pack &amp; Weekly Scan tab can show the scheduled verdict
        /// (green no-match / red match / amber incomplete, or grey when
        /// no scheduled scan has ever run). Previously the file was
        /// written but never read back, so the scheduled status bar
        /// could never show a scan result. Old files without a verdict
        /// field are classified from finding/error/cancelled fields.
        /// </summary>
        internal static LatestScheduledResult LoadLatest()
        {
            LatestScheduledResult latest = new LatestScheduledResult
            {
                Exists = false,
                Verdict = YaraScannerHelper.ScanVerdict.NotScanned,
                FinishedUtc = string.Empty,
                Targets = string.Empty
            };
            try
            {
                string path = Path.Combine(ResultsFolder, "latest.json");
                if (!File.Exists(path)) return latest;
                JObject doc = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
                latest.Exists = true;
                latest.FinishedUtc = (string)doc["finishedUtc"] ?? string.Empty;
                latest.Targets = (string)doc["targets"] ?? string.Empty;
                latest.FindingCount = (int?)doc["findingCount"] ?? 0;
                JArray errors = doc["errors"] as JArray;
                latest.ErrorCount = errors == null ? 0 : errors.Count;
                string token = (string)doc["verdict"];
                if (!string.IsNullOrEmpty(token))
                {
                    latest.Verdict = YaraScannerHelper.VerdictFromToken(token);
                }
                else if (latest.FindingCount > 0)
                {
                    latest.Verdict = YaraScannerHelper.ScanVerdict.Match;
                }
                else if (latest.ErrorCount > 0 ||
                         ((bool?)doc["cancelled"] ?? false) ||
                         ((bool?)doc["timedOut"] ?? false))
                {
                    latest.Verdict = YaraScannerHelper.ScanVerdict.Incomplete;
                }
                else
                {
                    latest.Verdict = YaraScannerHelper.ScanVerdict.NoMatch;
                }
            }
            catch
            {
                // Unreadable/corrupt latest.json is an incomplete state,
                // never silently presented as clean or not-scanned.
                latest.Exists = true;
                latest.Verdict = YaraScannerHelper.ScanVerdict.Incomplete;
            }
            return latest;
        }

        internal static string BuildCreateArguments(DayOfWeek day, TimeSpan time, string exePath)
        {
            string taskRun = "\"" + exePath + "\" " + SilentSwitch;
            string startTime = string.Format(CultureInfo.InvariantCulture,
                "{0:00}:{1:00}", time.Hours, time.Minutes);
            return "/create" +
                   " /tn " + ScheduledReportHelper.QuoteArg(TaskName) +
                   " /tr " + ScheduledReportHelper.QuoteArg(taskRun) +
                   " /sc WEEKLY" +
                   " /d " + ScheduledReportHelper.DayCode(day) +
                   " /st " + startTime +
                   " /it" +
                   " /rl HIGHEST" +
                   " /f";
        }

        internal static SchtasksResult CreateWeeklyTask(DayOfWeek day, TimeSpan time)
        {
            string exePath = ScheduledReportHelper.CurrentExePath;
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
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                BuildCreateArguments(day, time, exePath));
            result.Message = result.Success
                ? "Weekly YARA scan scheduled: every " + day + " at " +
                  string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", time.Hours, time.Minutes) +
                  " (Downloads + Startup folders, only while you are logged on, no password stored)."
                : "schtasks /create failed (exit " + result.ExitCode + "). " + FirstLine(result.Output);
            return result;
        }

        internal static SchtasksResult QueryTask()
        {
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                "/query /tn " + ScheduledReportHelper.QuoteArg(TaskName) + " /fo LIST /v");
            result.Message = result.Success
                ? "Weekly YARA scan task exists."
                : "Weekly YARA scan is not scheduled yet (or was already removed).";
            return result;
        }

        internal static SchtasksResult DeleteTask()
        {
            SchtasksResult result = ScheduledReportHelper.RunSchtasks(
                "/delete /tn " + ScheduledReportHelper.QuoteArg(TaskName) + " /f");
            result.Message = result.Success
                ? "Weekly YARA scan removed. No further automatic scans will run."
                : "schtasks /delete failed (exit " + result.ExitCode + "). " + FirstLine(result.Output);
            return result;
        }

        static string FirstLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            string[] lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            return lines.Length > 0 ? lines[0].Trim() : string.Empty;
        }

        // ---- Silent run (/yarascan) ----

        internal static async Task<int> RunSilentScanAsync()
        {
            string engine = YaraScannerHelper.LocateEngine(null);
            List<string> rulePaths = new List<string>();
            foreach (YaraScannerHelper.RuleFile rule in YaraScannerHelper.ListRules())
                rulePaths.Add(rule.Path);

            List<YaraScannerHelper.YaraTarget> targets = new List<YaraScannerHelper.YaraTarget>();
            string downloads = YaraScannerHelper.DownloadsFolder;
            if (!string.IsNullOrEmpty(downloads) && Directory.Exists(downloads))
                targets.Add(new YaraScannerHelper.YaraTarget
                {
                    Kind = YaraScannerHelper.TargetKind.Folder,
                    Path = downloads,
                    Display = "Downloads"
                });
            targets.AddRange(YaraScannerHelper.StartupTargets());

            YaraScannerHelper.ScanResult result = YaraScannerHelper.Scan(
                engine, rulePaths, targets, true, ScanTimeoutSeconds, MaxFileSizeMb,
                CancellationToken.None, null);

            bool couldNotRun = string.IsNullOrEmpty(engine) || rulePaths.Count == 0 ||
                               targets.Count == 0;
            string jsonPath = string.Empty;
            string htmlPath = string.Empty;
            try
            {
                SaveResults(result, out jsonPath, out htmlPath);
            }
            catch (Exception ex)
            {
                Logger.LogError("ScheduledYaraScanHelper.RunSilentScan",
                    "Saving scheduled scan results failed.", ex.GetType().Name);
                return 1;
            }
            AppLog.Info("yara", "scheduled scan verdict=" +
                YaraScannerHelper.VerdictToken(YaraScannerHelper.VerdictOf(result)) +
                " findings=" + result.Findings.Count + " errors=" + result.Errors.Count +
                " couldNotRun=" + couldNotRun);
            if (couldNotRun)
            {
                Logger.LogError("ScheduledYaraScanHelper.RunSilentScan",
                    "Scheduled YARA scan could not run (engine, rules or targets missing); " +
                    "details saved to the local result file.", "could-not-run");
                return 1;
            }

            int dispatchFailures = 0;
            bool worthDispatching = result.Findings.Count > 0 || result.Errors.Count > 0;
            if (worthDispatching)
                dispatchFailures = await DispatchSummaryAsync(result, htmlPath).ConfigureAwait(false);

            if (dispatchFailures > 0) return 3;
            return result.Findings.Count > 0 ? 4 : 0;
        }

        static void SaveResults(YaraScannerHelper.ScanResult result,
                                out string jsonPath, out string htmlPath)
        {
            Directory.CreateDirectory(ResultsFolder);
            string stamp = result.FinishedUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            jsonPath = Path.Combine(ResultsFolder, "yara-scan-" + stamp + ".json");
            htmlPath = Path.Combine(ResultsFolder, "yara-scan-" + stamp + ".html");

            JArray findings = new JArray();
            foreach (YaraScannerHelper.Finding finding in result.Findings)
            {
                findings.Add(new JObject
                {
                    ["rule"] = finding.RuleName ?? string.Empty,
                    ["target"] = finding.Target ?? string.Empty,
                    ["sha256"] = finding.Sha256 ?? string.Empty,
                    ["sizeBytes"] = finding.SizeBytes
                });
            }
            JObject document = new JObject
            {
                ["kind"] = "scheduled-yara-scan",
                ["startedUtc"] = result.StartedUtc.ToString("o", CultureInfo.InvariantCulture),
                ["finishedUtc"] = result.FinishedUtc.ToString("o", CultureInfo.InvariantCulture),
                ["enginePath"] = result.EnginePath ?? string.Empty,
                ["engineVersion"] = result.EngineVersion ?? string.Empty,
                ["targets"] = result.TargetsDescription ?? string.Empty,
                ["ruleFiles"] = new JArray(result.RuleFiles.ToArray()),
                ["verdict"] = YaraScannerHelper.VerdictToken(YaraScannerHelper.VerdictOf(result)),
                ["findingCount"] = result.Findings.Count,
                ["findings"] = findings,
                ["errors"] = new JArray(result.Errors.ToArray()),
                ["cancelled"] = result.Cancelled,
                ["timedOut"] = result.TimedOut,
                ["note"] = "A YARA match is an indicator for investigation, not proof of compromise."
            };
            string json = document.ToString(Formatting.Indented);
            File.WriteAllText(jsonPath, json, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(ResultsFolder, "latest.json"), json, new UTF8Encoding(false));
            File.WriteAllText(htmlPath, YaraScannerHelper.BuildStandaloneHtml(result),
                              new UTF8Encoding(false));
        }

        static async Task<int> DispatchSummaryAsync(YaraScannerHelper.ScanResult result, string htmlPath)
        {
            string configPath = string.Empty;
            string loadWarning = string.Empty;
            ReportAppConfig config = ConfigJsHelper.Load(out configPath, out loadWarning);
            if (config == null) config = new ReportAppConfig();
            config.EnsureDefaults();
            if (!string.IsNullOrWhiteSpace(loadWarning))
            {
                Logger.LogError("ScheduledYaraScanHelper.DispatchSummary",
                    "Config load warning during silent scan (no secret values).", "warning");
            }

            List<string> channelKeys = ScheduledReportHelper.EnabledValidChannels(config);
            if (channelKeys.Count == 0) return 0; // local-only is a valid setup

            StringBuilder summary = new StringBuilder();
            summary.AppendLine("[YARA Weekly Scan] " + result.Findings.Count +
                               " match(es), " + result.Errors.Count + " note(s).");
            summary.AppendLine("Host: " + Environment.MachineName +
                               " | Targets: " + result.TargetsDescription +
                               " | Engine: " + result.EngineVersion);
            int shown = 0;
            foreach (YaraScannerHelper.Finding finding in result.Findings)
            {
                if (shown >= 10) { summary.AppendLine("... and more (see attached HTML)."); break; }
                summary.AppendLine("- " + finding.RuleName + " -> " + finding.Target +
                                   (string.IsNullOrEmpty(finding.Sha256)
                                       ? string.Empty : " (SHA-256 " + finding.Sha256 + ")"));
                shown++;
            }
            foreach (string error in result.Errors)
                summary.AppendLine("Note: " + error);
            summary.AppendLine("A YARA match is an indicator for investigation, not proof of " +
                               "compromise. Quarantine is manual, from the YARA Scanner tab.");

            string html = string.Empty;
            try { html = File.ReadAllText(htmlPath, Encoding.UTF8); } catch { }
            GeneratedAuditReport report = new GeneratedAuditReport
            {
                ReportId = "YARA-" + result.FinishedUtc.ToString("yyyyMMdd-HHmmss",
                               CultureInfo.InvariantCulture),
                GeneratedUtc = result.FinishedUtc,
                GeneratedLocal = result.FinishedUtc.ToLocalTime(),
                Organization = string.IsNullOrWhiteSpace(config.Organization)
                    ? "MyLabs InfraOps" : config.Organization.Trim(),
                HostName = Environment.MachineName,
                OperatorName = Environment.UserName,
                OsSummary = Environment.OSVersion.ToString(),
                ToolVersion = Program.GetCurrentVersionTostring(),
                ActiveControlsCount = result.RuleFiles.Count,
                ExceptionsCount = result.Findings.Count,
                Sha256Digest = YaraScannerHelper.ComputeSha256(htmlPath),
                FilePath = htmlPath,
                HtmlContent = html,
                PlainSummary = summary.ToString(),
                RedactionSummary = "Scheduled YARA scan summary; no channel secrets included."
            };

            int failures = 0;
            foreach (string channelKey in channelKeys)
            {
                // Batch B path: logged, failures queue for offline retry and
                // the retry re-reads the local HTML artifact above.
                ChannelDeliveryResult delivery = await ReportDeliveryService
                    .SendChannelAsync(channelKey, config, report, false).ConfigureAwait(false);
                if (delivery == null || !delivery.Success) failures++;
            }
            return failures;
        }
    }
}
