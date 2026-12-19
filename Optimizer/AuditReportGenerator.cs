using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;

namespace Optimizer {
    internal sealed class GeneratedAuditReport {
        public string ReportId { get; set; }
        public DateTime GeneratedUtc { get; set; }
        public DateTime GeneratedLocal { get; set; }
        public string Organization { get; set; }
        public string HostName { get; set; }
        public string OperatorName { get; set; }
        public string OsSummary { get; set; }
        public string ToolVersion { get; set; }
        public int ActiveControlsCount { get; set; }
        public int ExceptionsCount { get; set; }
        public string Sha256Digest { get; set; }
        public string FilePath { get; set; }
        public string HtmlContent { get; set; }
        public string PlainSummary { get; set; }
        public string RedactionSummary { get; set; }
        // Batch G additions (additive; dispatch code ignores them).
        public string AssetIdShort { get; set; }
        public int PostureScore { get; set; }
        public int RiskCount { get; set; }
    }

    /// <summary>
    /// Comprehensive standards-based system report orchestrator (Batch G).
    /// Layers are separated for troubleshooting:
    ///   SystemReportCollectors  - evidence collection only
    ///   SystemReportAssessment  - ISO table, risks, score, roadmap
    ///   SystemReportHtmlRenderer- self-contained HTML rendering only
    /// This class wires them together, applies Batch B redaction BEFORE
    /// the SHA-256 digest over the canonical payload (which now covers
    /// every new section), writes the HTML artifact, and keeps the exact
    /// GeneratedAuditReport contract ReportDeliveryService and the silent
    /// /sendreport path already use.
    /// </summary>
    internal static class AuditReportGenerator {
        internal static GeneratedAuditReport BuildAndSave(
            ReportAppConfig appConfig, string operatorNote)
        {
            return BuildAndSave(appConfig, operatorNote, null);
        }

        internal static GeneratedAuditReport BuildAndSave(
            ReportAppConfig appConfig, string operatorNote,
            Action<string> progress)
        {
            if (appConfig == null) appConfig = new ReportAppConfig();
            appConfig.EnsureDefaults();

            DateTime utcNow = DateTime.UtcNow;
            DateTime localNow = utcNow.ToLocalTime();
            string reportId = "AUD-" + utcNow.ToString("yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture) + "-" +
                Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
            string hostName = SafeGet(() => Environment.MachineName, "UNKNOWN-HOST");
            string operatorName = SafeGet(
                () => Environment.UserDomainName + "\\" + Environment.UserName,
                Environment.UserName);
            bool isElevated = IsProcessElevated();
            string osDetails = SafeGet(() => Utilities.GetWindowsDetails(),
                Environment.OSVersion.ToString());
            string netFw = SafeGet(() => Utilities.GetNETFramework(),
                Environment.Version.ToString());
            string toolVer = SafeGet(() => Program.GetCurrentVersionTostring(), "17.5");
            string bitness = Environment.Is64BitOperatingSystem
                ? "x64 (64-bit)" : "x86 (32-bit)";
            string timeZoneId;
            try { timeZoneId = TimeZoneInfo.Local.Id; }
            catch { timeZoneId = "unknown"; }
            List<string> customHosts = GetCustomHostsEntries();

            // Redaction (Batch B item 7): applied to inputs, to the
            // canonical text BEFORE the digest, and as a final HTML sweep.
            // Report language follows the app language (EN/VN full,
            // other app languages documented English fallback).
            Options optsEarly = OptionsHelper.CurrentOptions ?? new Options();
            ComputerHealthReport.ReportLanguage language =
                ComputerHealthReport.ResolveLanguage(optsEarly.LanguageCode);
            ReportRedactionOptions redaction = ReportRedactionHelper.Load();
            string redactionSummary = redaction.Describe(language.Vietnamese);
            operatorName = ReportRedactionHelper.Redact(operatorName, redaction);
            customHosts = customHosts
                .Select(h => ReportRedactionHelper.Redact(h, redaction)).ToList();

            Options opts = OptionsHelper.CurrentOptions ?? new Options();
            List<ReportPolicyRow> rows = BuildPolicyRows(opts);
            List<string> blockedExts = opts.BlockedExtensions ?? new List<string>();
            List<string> blockedInts = opts.BlockedInterpreters ?? new List<string>();
            List<string> blockedLols = opts.BlockedLOLBins ?? new List<string>();
            string extAction = string.IsNullOrWhiteSpace(opts.BlockExtensionAction)
                ? "OpenWithNotepad" : opts.BlockExtensionAction;

            int activeCount = rows.Count(r => r.IsApplied) +
                              (blockedExts.Count > 0 ? 1 : 0) +
                              (blockedInts.Count > 0 ? 1 : 0) +
                              (blockedLols.Count > 0 ? 1 : 0);
            List<ReportPolicyRow> exceptions = rows
                .Where(r => r.IsApplied && r.IsSecurityExceptionWhenApplied).ToList();
            bool cmdBlocked = blockedInts.Any(x =>
                string.Equals(x, "cmd.exe", StringComparison.OrdinalIgnoreCase));
            int exceptionCount = exceptions.Count + (cmdBlocked ? 1 : 0);

            // Latest YARA triage scan (if any) attaches as Section 7.4 and
            // is covered by the digest. Standalone YARA export is unchanged.
            YaraScannerHelper.ScanResult yara = YaraScannerHelper.ReportStore.Last;

            Report(progress, "Collecting system evidence...");
            SystemReportData data = SystemReportCollectors.Collect(progress);
            Report(progress, "Assessing ISO controls and risks...");
            SystemReportAssessment assessment = SystemReportAssessor.Assess(
                data, rows, blockedExts, blockedInts, blockedLols,
                customHosts.Count, yara, language.Vietnamese);
            Report(progress, language.Vietnamese
                ? "Thu thập sức khỏe máy tính..."
                : "Collecting computer health...");
            ComputerHealthReport.HealthData health = CollectHealthWithTimeout();
            ComputerHealthReport.SessionSnapshot before =
                ComputerHealthReport.GetBefore();
            ComputerHealthReport.SessionSnapshot after =
                ComputerHealthReport.CaptureSessionSnapshot(
                    health == null ? null : health.Overview);

            string canonical = BuildCanonical(reportId, utcNow, appConfig,
                hostName, operatorName, osDetails, toolVer, activeCount,
                exceptionCount, rows, blockedExts, blockedInts, blockedLols,
                extAction, customHosts, redactionSummary, yara, data, assessment,
                language, health, before, after);
            string sha256 = ComputeSha256Hex(
                ReportRedactionHelper.Redact(canonical, redaction));

            ReportRenderContext ctx = new ReportRenderContext
            {
                ReportId = reportId,
                GeneratedUtc = utcNow,
                GeneratedLocal = localNow,
                TimeZoneId = timeZoneId,
                Organization = appConfig.Organization,
                HostName = hostName,
                OperatorName = operatorName,
                IsElevated = isElevated,
                OsDetails = osDetails,
                Bitness = bitness,
                NetFramework = netFw,
                ToolVersion = toolVer,
                OperatorNote = operatorNote,
                AuditorReplyEmail = appConfig.AuditorReplyEmail,
                RedactionSummary = redactionSummary,
                Redaction = redaction,
                Sha256Digest = sha256,
                PolicyRows = rows,
                BlockedExtensions = blockedExts,
                BlockedInterpreters = blockedInts,
                BlockedLolBins = blockedLols,
                BlockExtensionAction = extAction,
                CustomHosts = customHosts,
                ActiveControlsCount = activeCount,
                ExceptionsCount = exceptionCount,
                Yara = yara,
                Language = language,
                Health = health,
                Before = before,
                After = after,
                Data = data,
                Assessment = assessment
            };
            Report(progress, "Rendering HTML report...");
            string html = SystemReportHtmlRenderer.Render(ctx);
            // Final sweep: covers embedded values (paths, IPs, SSIDs).
            html = ReportRedactionHelper.Redact(html, redaction);

            string outDir = ResolveOutputFolder(appConfig);
            Directory.CreateDirectory(outDir);
            string safeHost = SanitizeFileToken(hostName);
            string fileName = string.Format(CultureInfo.InvariantCulture,
                "ISO27001_Audit_{0}_{1}.html", safeHost,
                utcNow.ToString("yyyyMMdd_HHmmssZ", CultureInfo.InvariantCulture));
            string fullPath = Path.Combine(outDir, fileName);
            File.WriteAllText(fullPath, html, new UTF8Encoding(false));

            StringBuilder summary = new StringBuilder();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                "[ISO/IEC 27001 Endpoint Audit] {0}", reportId).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                "Org: {0} | Host: {1} | Operator: {2}",
                appConfig.Organization, hostName, operatorName).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                "UTC: {0} | OS: {1}",
                utcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'",
                    CultureInfo.InvariantCulture), osDetails).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                "Asset: {0} | Posture score: {1}/100 | CIS: {2}/{3} | " +
                "Risks: {4} (Critical {5}, High {6}) | Software: {7}",
                data.Asset == null ? "not collected" : data.Asset.AssetIdShort,
                assessment.Score.Score, assessment.CisPass, assessment.CisTotal,
                assessment.Risks.Count,
                assessment.Risks.Count(r => r.Band == "Critical"),
                assessment.Risks.Count(r => r.Band == "High"),
                data.SoftwareTotal).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                "Saved-option controls set: {0} (not live-probed) | Audit Exceptions/Warnings: {1} | " +
                "Custom HOSTS: {2}",
                activeCount, exceptionCount, customHosts.Count).AppendLine();
            if (assessment.Risks.Count > 0)
            {
                summary.AppendFormat(CultureInfo.InvariantCulture,
                    "Top risk: [{0}] {1}",
                    assessment.Risks[0].Band, assessment.Risks[0].Title).AppendLine();
            }
            if (yara != null)
            {
                summary.AppendFormat(CultureInfo.InvariantCulture,
                    "YARA Triage: {0} match(es) on {1}",
                    yara.Findings.Count, yara.TargetsDescription).AppendLine();
            }
            if (!string.IsNullOrWhiteSpace(operatorNote))
            {
                summary.AppendFormat(CultureInfo.InvariantCulture,
                    "Note: {0}", operatorNote.Trim()).AppendLine();
            }
            summary.AppendFormat(CultureInfo.InvariantCulture,
                language.Vietnamese
                    ? "Sức khỏe máy tính: {0} | Trước/Sau: {1}"
                    : "Computer health: {0} | Before/After: {1}",
                health == null || health.Overview == null ? "N/A"
                    : health.Overview.Score + "/100",
                (before != null && before.Available ? "Before OK" : "Before N/A") +
                " / " + (after != null && after.Available ? "After OK" : "After N/A"))
                .AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                language.Vietnamese ? "Che giấu: {0}" : "Redaction: {0}",
                redactionSummary).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                "Design by {0} - {1} - Whatsapp/Telegram: {2}",
                Constants.AUTHOR, Constants.CONTACT_EMAIL,
                Constants.CONTACT_WHATSAPP).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture,
                "SHA-256: {0}", sha256);

            Report(progress, "Report saved: " + fullPath);
            // Unified scan-history timeline (R1): counts/ID only, no report
            // body, no secrets. Record is best-effort and never throws.
            ScanHistoryStore.Record("Report", "ISO system report " + reportId,
                "generated · posture " + assessment.Score.Score + "/100 · " +
                assessment.Risks.Count + " risk(s)",
                "Host " + hostName + " · file " + fileName);
            return new GeneratedAuditReport
            {
                ReportId = reportId,
                GeneratedUtc = utcNow,
                GeneratedLocal = localNow,
                Organization = appConfig.Organization,
                HostName = hostName,
                OperatorName = operatorName,
                OsSummary = osDetails,
                ToolVersion = toolVer,
                ActiveControlsCount = activeCount,
                ExceptionsCount = exceptionCount,
                Sha256Digest = sha256,
                FilePath = fullPath,
                HtmlContent = html,
                PlainSummary = ReportRedactionHelper.Redact(
                    summary.ToString(), redaction),
                RedactionSummary = redactionSummary,
                AssetIdShort = data.Asset == null
                    ? string.Empty : data.Asset.AssetIdShort,
                PostureScore = assessment.Score.Score,
                RiskCount = assessment.Risks.Count
            };
        }

        /// <summary>
        /// Async generation for the UI: collection (WMI/registry/process
        /// probes) runs off the UI thread; progress callbacks are the
        /// caller's responsibility to marshal back to the UI thread.
        /// The silent /sendreport path keeps using the synchronous
        /// BuildAndSave, so scheduled behavior is unchanged.
        /// </summary>
        internal static Task<GeneratedAuditReport> BuildAndSaveAsync(
            ReportAppConfig appConfig, string operatorNote,
            Action<string> progress)
        {
            return Task.Run(delegate
            {
                return BuildAndSave(appConfig, operatorNote, progress);
            });
        }

        static void Report(Action<string> progress, string message)
        {
            if (progress == null) return;
            try { progress(message); }
            catch { /* progress UI must never break generation */ }
        }

        static ComputerHealthReport.HealthData CollectHealthWithTimeout()
        {
            try
            {
                Task<ComputerHealthReport.HealthData> task = Task.Run(
                    delegate { return ComputerHealthReport.CollectHealthData(); });
                if (task.Wait(TimeSpan.FromSeconds(60))) return task.Result;
                ComputerHealthReport.HealthData health =
                    new ComputerHealthReport.HealthData();
                health.Notes.Add("Computer health collector timed out after " +
                    "60 s and was abandoned; health section shows N/A where " +
                    "no other collector covers the value.");
                AppLog.Warn("report", "health collector timeout 60s");
                return health;
            }
            catch (Exception ex)
            {
                ComputerHealthReport.HealthData health =
                    new ComputerHealthReport.HealthData();
                health.Notes.Add("Computer health collector failed (" +
                    ex.GetType().Name + "); health section shows N/A where " +
                    "no other collector covers the value.");
                AppLog.Error("AuditReportGenerator.CollectHealth", ex);
                return health;
            }
        }

        static void AppendSnapshotCanonical(StringBuilder c, string tag,
            ComputerHealthReport.SessionSnapshot snap)
        {
            if (snap == null || !snap.Available)
            {
                c.AppendLine(tag + "=UNAVAILABLE");
                return;
            }
            c.AppendLine(tag + "=" + snap.CapturedLocal.ToString(
                "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) +
                "|score=" + (snap.HealthScore.HasValue
                    ? snap.HealthScore.Value.ToString(
                        CultureInfo.InvariantCulture) : "NA") +
                "|free=" + (snap.SystemDriveFreeBytes.HasValue
                    ? snap.SystemDriveFreeBytes.Value.ToString(
                        CultureInfo.InvariantCulture) : "NA") +
                "|startup=" + (snap.StartupEnabledCount.HasValue
                    ? snap.StartupEnabledCount.Value.ToString(
                        CultureInfo.InvariantCulture) : "NA") +
                "|tweaks=" + (snap.TweaksAppliedCount.HasValue
                    ? snap.TweaksAppliedCount.Value.ToString(
                        CultureInfo.InvariantCulture) : "NA") +
                "|ram=" + (snap.RamUsedPercent.HasValue
                    ? snap.RamUsedPercent.Value.ToString("0",
                        CultureInfo.InvariantCulture) : "NA"));
        }

        // Canonical payload covered by the SHA-256 digest. Includes every
        // Batch G section's evidence (counts + item lines) so changing any
        // section changes the digest. Redaction is applied by the caller
        // before hashing.
        static string BuildCanonical(
            string reportId, DateTime utcNow, ReportAppConfig appConfig,
            string hostName, string operatorName, string osDetails,
            string toolVer, int activeCount, int exceptionCount,
            List<ReportPolicyRow> rows, List<string> blockedExts,
            List<string> blockedInts, List<string> blockedLols,
            string extAction, List<string> customHosts,
            string redactionSummary, YaraScannerHelper.ScanResult yara,
            SystemReportData data, SystemReportAssessment assessment,
            ComputerHealthReport.ReportLanguage language,
            ComputerHealthReport.HealthData health,
            ComputerHealthReport.SessionSnapshot before,
            ComputerHealthReport.SessionSnapshot after)
        {
            StringBuilder c = new StringBuilder();
            c.AppendLine("REPORT_ID=" + reportId);
            c.AppendLine("UTC=" + utcNow.ToString("yyyy-MM-ddTHH:mm:ssZ",
                CultureInfo.InvariantCulture));
            c.AppendLine("ORG=" + appConfig.Organization);
            c.AppendLine("HOST=" + hostName);
            c.AppendLine("OPERATOR=" + operatorName);
            c.AppendLine("OS=" + osDetails);
            c.AppendLine("TOOL=" + toolVer);
            c.AppendLine("ACTIVE_CONTROLS=" + activeCount);
            c.AppendLine("EXCEPTIONS=" + exceptionCount);
            foreach (ReportPolicyRow r in rows)
                c.AppendLine(r.IsoControl + "|" + r.ControlName + "=" +
                    (r.IsApplied ? "1" : "0"));
            c.AppendLine("EXT_BLOCK=" + string.Join(",", blockedExts.ToArray()) +
                "|" + extAction);
            c.AppendLine("INT_BLOCK=" + string.Join(",", blockedInts.ToArray()));
            c.AppendLine("LOL_BLOCK=" + string.Join(",", blockedLols.ToArray()));
            c.AppendLine("HOSTS_CUSTOM_COUNT=" + customHosts.Count);
            foreach (string host in customHosts) c.AppendLine("HOSTS=" + host);
            c.AppendLine("REDACTION=" + redactionSummary);

            if (data.Asset != null)
            {
                c.AppendLine("ASSET_ID=" + data.Asset.AssetIdShort + "|" +
                    data.Asset.AssetIdBasis);
                c.AppendLine("ASSET_HW=" + data.Asset.CpuSummary + "|" +
                    data.Asset.RamTotalGiB.ToString(CultureInfo.InvariantCulture));
                foreach (string line in data.Asset.Disks)
                    c.AppendLine("DISK=" + line);
                foreach (string line in data.Asset.Volumes)
                    c.AppendLine("VOLUME=" + line);
            }
            c.AppendLine("POSTURE_SCORE=" + assessment.Score.Score);
            foreach (IsoAssessmentRow row in assessment.IsoRows)
                c.AppendLine("ISO=" + row.Control + "|" + row.Status);
            foreach (RiskItem risk in assessment.Risks)
                c.AppendLine("RISK=" + risk.Id + "|" + risk.Band + "|" +
                    risk.Rating + "|" + risk.Title);
            foreach (CisBenchmarkHelper.CisControl control in data.Cis)
                c.AppendLine("CIS=" + control.CisId + "|" +
                    (control.IsCompliant ? "PASS" : "FAIL") + "|" +
                    control.CurrentValueText);
            c.AppendLine("SOFTWARE_TOTAL=" + data.SoftwareTotal);
            foreach (SoftwareItem item in data.Software)
                c.AppendLine("SOFTWARE=" + item.Name + "|" + item.Version +
                    "|" + item.Publisher + "|" + item.InstallDate);
            foreach (HotfixItem hotfix in data.Hotfixes)
                c.AppendLine("HOTFIX=" + hotfix.HotFixId + "|" + hotfix.InstalledOn);
            c.AppendLine("PROCESS_TOTAL=" + data.ProcessTotal);
            foreach (ProcessItem process in data.Processes)
                c.AppendLine("PROCESS=" + process.Name + "|" + process.Pid +
                    "|" + process.Path);
            c.AppendLine("SERVICE_TOTAL=" + data.ServiceTotal +
                "|RUNNING=" + data.RunningServiceCount);
            foreach (ServiceItem service in data.Services)
                c.AppendLine("SERVICE=" + service.Name + "|" + service.Status +
                    "|" + service.StartType);
            foreach (StartupItemInfo item in data.Startup)
                c.AppendLine("STARTUP=" + item.Source + "|" + item.Name +
                    "|" + item.Command);
            c.AppendLine("TASK_TOTAL=" + data.TaskTotal);
            foreach (ScheduledTaskItem task in data.Tasks)
                c.AppendLine("TASK=" + task.Name + "|" + task.Status);
            foreach (AdapterItem adapter in data.Adapters)
                c.AppendLine("ADAPTER=" + adapter.Name + "|" + adapter.Mac +
                    "|" + adapter.Ipv4 + "|" + adapter.Gateway + "|" + adapter.Dns);
            foreach (NetworkMonitor.ListeningPort port in data.Listening)
                c.AppendLine("LISTEN=" + port.Protocol + "|" + port.Address +
                    ":" + port.Port + "|" + port.ProcessName + "|" + port.ProcessId);
            foreach (string ssid in data.WifiProfiles)
                c.AppendLine("WIFI_PROFILE=" + ssid);
            foreach (DeviceDriverHelper.DriverInfo driver in data.Drivers)
                c.AppendLine("DRIVER=" + driver.DeviceName + "|" +
                    driver.Version + "|" + driver.InfName);
            SecurityPosture sec = data.Security;
            c.AppendLine("DEFENDER=" + sec.DefenderText);
            c.AppendLine("ANTIVIRUS=" + sec.AntivirusText);
            c.AppendLine("FIREWALL=" + string.Join(";", sec.FirewallProfiles.ToArray()));
            c.AppendLine("BITLOCKER=" + string.Join(";", sec.BitLockerVolumes.ToArray()));
            c.AppendLine("SECUREBOOT=" + sec.SecureBootText);
            c.AppendLine("TPM=" + sec.TpmText);
            c.AppendLine("UAC=" + sec.UacText);
            foreach (AccountItem account in data.Accounts)
                c.AppendLine("ACCOUNT=" + account.Name + "|" +
                    (account.Disabled ? "disabled" : "enabled") + "|" +
                    (account.IsAdministrator ? "admin" : "standard"));
            foreach (DeviceDriverHelper.HealthAlertItem alert in data.Health)
                c.AppendLine("HEALTH=" + alert.Area + "|" + alert.Severity +
                    "|" + alert.Summary);
            foreach (HardwareDiagnosticsHelper.DiagnosticResult diag in data.Diagnostics)
                c.AppendLine("DIAG=" + diag.Category + "|" + diag.TestName +
                    "|" + diag.StatusText + "|" + diag.Metric);
            c.AppendLine("HISTORY_EVENTS=" + data.History.Count);
            foreach (SystemDashboardHelper.HistoryEvent ev in data.History)
                c.AppendLine("HISTORY=" + ev.TimeLocal.ToString(
                    "yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) +
                    "|" + ev.Category + "|" + ev.Source + "|" + ev.EventId);
            if (data.Diff != null)
            {
                c.AppendLine("DIFF_BASELINE=" + data.Diff.IsBaseline +
                    "|CHANGES=" + data.Diff.ChangeCount);
                foreach (AssetDiffEntry entry in data.Diff.Entries)
                    c.AppendLine("DIFF=" + entry.Section + "|" + entry.Change +
                        "|" + entry.Detail);
            }
            foreach (string note in data.CollectorNotes)
                c.AppendLine("COLLECTOR_NOTE=" + note);
            c.AppendLine("REPORT_LANGUAGE=" + language.AppLanguageName +
                "|html=" + language.HtmlLang + "|fallback=" + language.IsFallback);
            if (health != null)
            {
                OverviewHealthHelper.OverviewSnapshot ov = health.Overview;
                c.AppendLine("HEALTH_SCORE=" + (ov == null ? "NA" :
                    ov.Score.ToString(CultureInfo.InvariantCulture)));
                c.AppendLine("HEALTH_WHEA30=" + (health.WheaCount30.HasValue
                    ? health.WheaCount30.Value.ToString(
                        CultureInfo.InvariantCulture) : "NA"));
                c.AppendLine("HEALTH_DISKERR30=" +
                    (health.DiskErrorCount30.HasValue
                        ? health.DiskErrorCount30.Value.ToString(
                            CultureInfo.InvariantCulture) : "NA"));
                c.AppendLine("HEALTH_HISTORY30=" + health.History30.Count);
                c.AppendLine("HEALTH_VM=" + health.IsVirtualMachine);
                foreach (ComputerHealthReport.LicenseLine lic in health.Licenses)
                    c.AppendLine("LICENSE=" + lic.Product + "|" + lic.Status +
                        "|" + lic.MaskedKey);
                foreach (string note in health.Notes)
                    c.AppendLine("HEALTH_NOTE=" + note);
            }
            AppendSnapshotCanonical(c, "BEFORE", before);
            AppendSnapshotCanonical(c, "AFTER", after);
            if (yara != null)
            {
                c.AppendLine("YARA_ENGINE=" + yara.EnginePath + "|" + yara.EngineVersion);
                c.AppendLine("YARA_TARGETS=" + yara.TargetsDescription);
                c.AppendLine("YARA_FINDINGS=" + yara.Findings.Count);
                foreach (YaraScannerHelper.Finding finding in yara.Findings)
                    c.AppendLine("YARA_MATCH=" + finding.RuleName + "|" +
                        finding.Target + "|" + finding.Sha256);
            }
            return c.ToString();
        }

        internal static List<ReportPolicyRow> BuildPolicyRows(Options o)
        {
            return new List<ReportPolicyRow>
            {
                new ReportPolicyRow { Domain = "Privacy & Telemetry", ControlName = "Enhance PrivacyHardening", IsApplied = o.DisablePrivacyOptions, IsoControl = "A.8.9", CisRef = "CIS 1.8 / 1.9" },
                new ReportPolicyRow { Domain = "Privacy & Telemetry", ControlName = "Disable Telemetry Services", IsApplied = o.DisableTelemetryServices, IsoControl = "A.8.9", CisRef = "CIS 1.8.1" },
                new ReportPolicyRow { Domain = "Privacy & Telemetry", ControlName = "Disable Telemetry Scheduled Tasks", IsApplied = o.DisableTelemetryTasks, IsoControl = "A.8.9", CisRef = "CIS 1.8.1" },
                new ReportPolicyRow { Domain = "Privacy & Telemetry", ControlName = "Disable Cortana & Cloud Search", IsApplied = o.DisableCortana, IsoControl = "A.8.9", CisRef = "CIS 1.10" },
                new ReportPolicyRow { Domain = "Privacy & Telemetry", ControlName = "Disable Cloud Clipboard Sync", IsApplied = o.DisableCloudClipboard, IsoControl = "A.8.12", CisRef = "CIS 18.9.3" },
                new ReportPolicyRow { Domain = "Privacy & Telemetry", ControlName = "Disable CoPilot AI Integration", IsApplied = o.DisableCoPilotAI, IsoControl = "A.8.9", CisRef = "CIS 1.20.1" },
                new ReportPolicyRow { Domain = "Network Hardening", ControlName = "Disable Legacy SMBv1 Protocol", IsApplied = o.DisableSMB1, IsoControl = "A.8.20", CisRef = "CIS 16.1.1" },
                new ReportPolicyRow { Domain = "Network Hardening", ControlName = "Disable SMBv2 Protocol", IsApplied = o.DisableSMB2, IsoControl = "A.8.20", CisRef = "CIS 16.1.2" },
                new ReportPolicyRow { Domain = "System Baseline", ControlName = "Enable Global UTC Hardware Clock", IsApplied = o.EnableUtcTime, IsoControl = "A.8.17", CisRef = "CIS 12.1.1" },
                new ReportPolicyRow { Domain = "System Baseline", ControlName = "Enable Periodic Registry Backups", IsApplied = o.EnableRegistryBackups, IsoControl = "A.8.13", CisRef = "Recovery" },
                new ReportPolicyRow { Domain = "System Baseline", ControlName = "Disable Print Spooler Service", IsApplied = o.DisablePrintService, IsoControl = "A.8.9", CisRef = "CIS 5.1.1" },
                new ReportPolicyRow { Domain = "Security Exceptions", ControlName = "Disable SmartScreen Filter", IsApplied = o.DisableSmartScreen, IsoControl = "A.8.7", CisRef = "CIS 4.2.1", IsSecurityExceptionWhenApplied = true },
                new ReportPolicyRow { Domain = "Security Exceptions", ControlName = "Disable Automatic Windows Updates", IsApplied = o.DisableAutomaticUpdates, IsoControl = "A.8.8", CisRef = "CIS 3.1.1", IsSecurityExceptionWhenApplied = true },
                new ReportPolicyRow { Domain = "Security Exceptions", ControlName = "Disable System Restore / VSS", IsApplied = o.DisableSystemRestore, IsoControl = "A.8.13", CisRef = "CIS 3.3.1", IsSecurityExceptionWhenApplied = true },
                new ReportPolicyRow { Domain = "Security Exceptions", ControlName = "Disable Defender Cloud/Telemetry", IsApplied = o.DisableDefenderTelemetry, IsoControl = "A.8.7", CisRef = "CIS 4.1.1", IsSecurityExceptionWhenApplied = true },
                new ReportPolicyRow { Domain = "Security Exceptions", ControlName = "Disable Virtualization-Based Security (VBS)", IsApplied = o.DisableVBS, IsoControl = "A.8.9", CisRef = "CIS 14.2.1", IsSecurityExceptionWhenApplied = true }
            };
        }

        static string ResolveOutputFolder(ReportAppConfig cfg)
        {
            if (!string.IsNullOrWhiteSpace(cfg.ReportOutputFolder))
                return cfg.ReportOutputFolder.Trim();
            string baseDir = AppDomain.CurrentDomain.BaseDirectory ??
                             Environment.CurrentDirectory;
            return Path.Combine(baseDir, "AuditReports");
        }

        static bool IsProcessElevated()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    if (id == null) return false;
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        static List<string> GetCustomHostsEntries()
        {
            List<string> entries = new List<string>();
            try
            {
                string[] lines = HostsHelper.ReadHosts();
                if (lines == null) return entries;
                foreach (string raw in lines)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string line = raw.Trim();
                    if (line.StartsWith("#", StringComparison.Ordinal)) continue;
                    entries.Add(line);
                }
            }
            catch { }
            return entries;
        }

        static string ComputeSha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(
                    Encoding.UTF8.GetBytes(text ?? string.Empty));
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        static string SanitizeFileToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "HOST";
            StringBuilder sb = new StringBuilder();
            foreach (char ch in raw)
            {
                if (char.IsLetterOrDigit(ch) || ch == '-' || ch == '_')
                    sb.Append(ch);
            }
            return sb.Length > 0 ? sb.ToString() : "HOST";
        }

        static string SafeGet(Func<string> getter, string fallback)
        {
            try
            {
                string value = getter();
                return string.IsNullOrWhiteSpace(value) ? fallback : value;
            }
            catch
            {
                return fallback;
            }
        }
    }
}
