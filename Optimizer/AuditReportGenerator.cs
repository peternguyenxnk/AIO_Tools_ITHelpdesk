using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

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
    }

    internal static class AuditReportGenerator {
        sealed class PolicyAuditRow {
            public string Domain { get; set; }
            public string ControlName { get; set; }
            public bool IsApplied { get; set; }
            public string IsoControl { get; set; }
            public string CisRef { get; set; }
            public bool IsSecurityExceptionWhenApplied { get; set; }
        }

        internal static GeneratedAuditReport BuildAndSave(ReportAppConfig appConfig, string operatorNote)
        {
            if (appConfig == null) appConfig = new ReportAppConfig();
            appConfig.EnsureDefaults();

            DateTime utcNow = DateTime.UtcNow;
            DateTime localNow = utcNow.ToLocalTime();
            string reportId = "AUD-" + utcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
            string hostName = SafeGet(() => Environment.MachineName, "UNKNOWN-HOST");
            string operatorName = SafeGet(() => Environment.UserDomainName + "\\" + Environment.UserName, Environment.UserName);
            bool isElevated = IsProcessElevated();
            string osDetails = SafeGet(() => Utilities.GetWindowsDetails(), Environment.OSVersion.ToString());
            string netFw = SafeGet(() => Utilities.GetNETFramework(), Environment.Version.ToString());
            string toolVer = SafeGet(() => Program.GetCurrentVersionTostring(), "17.5");
            string bitness = Environment.Is64BitOperatingSystem ? "x64 (64-bit)" : "x86 (32-bit)";
            int cpuThreads = Environment.ProcessorCount;
            string sysDriveSummary = GetSystemDriveSummary();
            List<string> nicSummaries = GetActiveNetworkSummaries();
            List<string> customHosts = GetCustomHostsEntries();

            Options opts = OptionsHelper.CurrentOptions ?? new Options();
            List<PolicyAuditRow> rows = BuildPolicyRows(opts);

            List<string> blockedExts = opts.BlockedExtensions ?? new List<string>();
            List<string> blockedInts = opts.BlockedInterpreters ?? new List<string>();
            List<string> blockedLols = opts.BlockedLOLBins ?? new List<string>();
            string extAction = string.IsNullOrWhiteSpace(opts.BlockExtensionAction) ? "OpenWithNotepad" : opts.BlockExtensionAction;

            int activeCount = rows.Count(r => r.IsApplied) +
                              (blockedExts.Count > 0 ? 1 : 0) +
                              (blockedInts.Count > 0 ? 1 : 0) +
                              (blockedLols.Count > 0 ? 1 : 0);

            List<PolicyAuditRow> exceptions = rows.Where(r => r.IsApplied && r.IsSecurityExceptionWhenApplied).ToList();
            bool cmdBlocked = blockedInts.Any(x => string.Equals(x, "cmd.exe", StringComparison.OrdinalIgnoreCase));
            int exceptionCount = exceptions.Count + (cmdBlocked ? 1 : 0);

            // Latest YARA triage scan (if any) is attached to this report and covered by the digest.
            YaraScannerHelper.ScanResult yara = YaraScannerHelper.ReportStore.Last;

            StringBuilder canonical = new StringBuilder();
            canonical.AppendLine("REPORT_ID=" + reportId);
            canonical.AppendLine("UTC=" + utcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            canonical.AppendLine("ORG=" + appConfig.Organization);
            canonical.AppendLine("HOST=" + hostName);
            canonical.AppendLine("OPERATOR=" + operatorName);
            canonical.AppendLine("OS=" + osDetails);
            canonical.AppendLine("TOOL=" + toolVer);
            canonical.AppendLine("ACTIVE_CONTROLS=" + activeCount);
            canonical.AppendLine("EXCEPTIONS=" + exceptionCount);
            foreach (PolicyAuditRow r in rows)
            {
                canonical.AppendLine(r.IsoControl + "|" + r.ControlName + "=" + (r.IsApplied ? "1" : "0"));
            }
            canonical.AppendLine("EXT_BLOCK=" + string.Join(",", blockedExts) + "|" + extAction);
            canonical.AppendLine("INT_BLOCK=" + string.Join(",", blockedInts));
            canonical.AppendLine("LOL_BLOCK=" + string.Join(",", blockedLols));
            canonical.AppendLine("HOSTS_CUSTOM_COUNT=" + customHosts.Count);
            if (yara != null)
            {
                canonical.AppendLine("YARA_ENGINE=" + yara.EnginePath + "|" + yara.EngineVersion);
                canonical.AppendLine("YARA_TARGETS=" + yara.TargetsDescription);
                canonical.AppendLine("YARA_FINDINGS=" + yara.Findings.Count);
                foreach (YaraScannerHelper.Finding finding in yara.Findings)
                {
                    canonical.AppendLine("YARA_MATCH=" + finding.RuleName + "|" + finding.Target + "|" + finding.Sha256);
                }
            }

            string sha256 = ComputeSha256Hex(canonical.ToString());

            string html = RenderHtml(
                reportId, utcNow, localNow, appConfig, hostName, operatorName, isElevated,
                osDetails, bitness, netFw, toolVer, cpuThreads, sysDriveSummary,
                nicSummaries, customHosts, rows, exceptions, cmdBlocked,
                blockedExts, blockedInts, blockedLols, extAction,
                activeCount, exceptionCount, sha256, operatorNote);

            string outDir = ResolveOutputFolder(appConfig);
            Directory.CreateDirectory(outDir);
            string safeHost = SanitizeFileToken(hostName);
            string fileName = string.Format(CultureInfo.InvariantCulture, "ISO27001_Audit_{0}_{1}.html", safeHost, utcNow.ToString("yyyyMMdd_HHmmssZ", CultureInfo.InvariantCulture));
            string fullPath = Path.Combine(outDir, fileName);
            File.WriteAllText(fullPath, html, new UTF8Encoding(false));

            StringBuilder summary = new StringBuilder();
            summary.AppendFormat(CultureInfo.InvariantCulture, "[ISO/IEC 27001 Endpoint Audit] {0}", reportId).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture, "Org: {0} | Host: {1} | Operator: {2}", appConfig.Organization, hostName, operatorName).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture, "UTC: {0} | OS: {1}", utcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture), osDetails).AppendLine();
            summary.AppendFormat(CultureInfo.InvariantCulture, "Active Controls: {0} | Audit Exceptions/Warnings: {1} | Custom HOSTS: {2}", activeCount, exceptionCount, customHosts.Count).AppendLine();
            if (yara != null)
            {
                summary.AppendFormat(CultureInfo.InvariantCulture, "YARA Triage: {0} match(es) on {1}", yara.Findings.Count, yara.TargetsDescription).AppendLine();
            }
            if (!string.IsNullOrWhiteSpace(operatorNote))
            {
                summary.AppendFormat(CultureInfo.InvariantCulture, "Note: {0}", operatorNote.Trim()).AppendLine();
            }
            summary.AppendFormat(CultureInfo.InvariantCulture, "SHA-256: {0}", sha256);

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
                PlainSummary = summary.ToString()
            };
        }

        static string RenderHtml(
            string reportId, DateTime utcNow, DateTime localNow, ReportAppConfig cfg,
            string hostName, string operatorName, bool isElevated, string osDetails,
            string bitness, string netFw, string toolVer, int cpuThreads, string sysDrive,
            List<string> nics, List<string> customHosts, List<PolicyAuditRow> rows,
            List<PolicyAuditRow> exceptions, bool cmdBlocked,
            List<string> blockedExts, List<string> blockedInts, List<string> blockedLols,
            string extAction, int activeCount, int exceptionCount, string sha256, string operatorNote)
        {
            StringBuilder sb = new StringBuilder(16384);
            YaraScannerHelper.ScanResult yara = YaraScannerHelper.ReportStore.Last;
            int reviewCount = exceptionCount + (yara != null && yara.Findings.Count > 0 ? 1 : 0);
            string statusBadgeClass = reviewCount == 0 ? "badge-ok" : "badge-warn";
            string statusText = reviewCount == 0 ? "BASELINE CLEAN (0 EXCEPTIONS)" : (reviewCount + " ITEM(S) REQUIRE REVIEW");

            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            sb.AppendFormat("<title>ISO/IEC 27001 Endpoint Audit — {0}</title>\n", E(reportId));
            sb.AppendLine("<style>");
            sb.AppendLine(":root{--bg:#0f172a;--panel:#1e293b;--card:#111827;--border:#334155;--text:#f1f5f9;--muted:#94a3b8;--accent:#38bdf8;--ok:#22c55e;--warn:#f59e0b;--err:#ef4444;}");
            sb.AppendLine("*{box-sizing:border-box;}body{margin:0;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;background:var(--bg);color:var(--text);font-size:13.5px;line-height:1.5;}");
            sb.AppendLine(".shell{display:flex;min-height:100vh;}.nav{width:245px;background:var(--card);border-right:1px solid var(--border);padding:18px 12px;flex-shrink:0;}");
            sb.AppendLine(".brand{font-size:14px;font-weight:700;color:var(--accent);padding:0 10px 12px;border-bottom:1px solid var(--border);margin-bottom:12px;}");
            sb.AppendLine(".brand small{display:block;color:var(--muted);font-weight:400;font-size:11.5px;margin-top:3px;}");
            sb.AppendLine(".nav button{display:block;width:100%;text-align:left;background:transparent;border:1px solid transparent;color:var(--muted);padding:9px 11px;margin-bottom:4px;border-radius:6px;cursor:pointer;font-size:13px;font-weight:500;}");
            sb.AppendLine(".nav button:hover{background:var(--panel);color:var(--text);}.nav button.active{background:rgba(56,189,248,.14);border-color:rgba(56,189,248,.4);color:var(--accent);font-weight:600;}");
            sb.AppendLine(".main{flex:1;padding:22px 28px;max-width:1120px;}.hdr{display:flex;justify-content:space-between;align-items:flex-start;gap:14px;padding-bottom:14px;border-bottom:1px solid var(--border);margin-bottom:18px;flex-wrap:wrap;}");
            sb.AppendLine(".hdr h1{margin:0;font-size:19px;}.hdr p{margin:4px 0 0;color:var(--muted);font-size:12.5px;}");
            sb.AppendLine(".badge{display:inline-block;padding:4px 10px;border-radius:999px;font-size:11.5px;font-weight:700;letter-spacing:.3px;}");
            sb.AppendLine(".badge-ok{background:rgba(34,197,94,.16);color:var(--ok);border:1px solid rgba(34,197,94,.4);}");
            sb.AppendLine(".badge-warn{background:rgba(245,158,11,.16);color:var(--warn);border:1px solid rgba(245,158,11,.45);}");
            sb.AppendLine(".badge-off{background:rgba(148,163,184,.12);color:var(--muted);border:1px solid var(--border);}");
            sb.AppendLine(".grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,1fr));gap:12px;margin-bottom:16px;}");
            sb.AppendLine(".kpi{background:var(--panel);border:1px solid var(--border);border-radius:8px;padding:12px 14px;}.kpi span{display:block;color:var(--muted);font-size:11.5px;}.kpi strong{font-size:17px;margin-top:3px;display:block;}");
            sb.AppendLine(".sec{display:none;background:var(--panel);border:1px solid var(--border);border-radius:8px;padding:16px 18px;margin-bottom:16px;}.sec.active{display:block;}");
            sb.AppendLine(".sec h2{margin:0 0 6px;font-size:15.5px;color:var(--accent);}.sec p.sub{margin:0 0 12px;color:var(--muted);font-size:12.5px;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;font-size:12.8px;}th,td{text-align:left;padding:7px 9px;border-bottom:1px solid var(--border);vertical-align:top;}th{color:var(--muted);font-weight:600;background:rgba(15,23,42,.45);}");
            sb.AppendLine("code{font-family:Consolas,Menlo,monospace;font-size:12px;background:rgba(15,23,42,.65);padding:2px 6px;border-radius:4px;word-break:break-all;}");
            sb.AppendLine(".chips{display:flex;flex-wrap:wrap;gap:6px;margin:8px 0 14px;}.chip{background:rgba(56,189,248,.13);border:1px solid rgba(56,189,248,.35);padding:3px 8px;border-radius:5px;font-family:Consolas,monospace;font-size:12px;}");
            sb.AppendLine("@media print{body{background:#fff;color:#111;}.nav{display:none;}.shell{display:block;}.sec{display:block!important;background:#fff;border:1px solid #ccc;page-break-inside:avoid;}code{background:#f3f4f6;}}");
            sb.AppendLine("</style></head><body><div class=\"shell\">");

            sb.AppendLine("<nav class=\"nav\" aria-label=\"Audit Submenu\">");
            sb.AppendFormat("<div class=\"brand\">{0}<small>ISO/IEC 27001:2022 Audit Artifact</small></div>\n", E(cfg.Organization));
            sb.AppendLine("<button type=\"button\" class=\"active\" onclick=\"showSec('s-overview',this)\">1. Executive Summary</button>");
            sb.AppendLine("<button type=\"button\" onclick=\"showSec('s-asset',this)\">2. Asset Baseline (A.5.9 / A.8.1)</button>");
            sb.AppendLine("<button type=\"button\" onclick=\"showSec('s-policies',this)\">3. Hardening Posture (A.8.9)</button>");
            sb.AppendLine("<button type=\"button\" onclick=\"showSec('s-exec',this)\">4. Execution Control (A.8.7)</button>");
            sb.AppendLine("<button type=\"button\" onclick=\"showSec('s-net',this)\">5. Network &amp; HOSTS (A.8.20)</button>");
            sb.AppendFormat("<button type=\"button\" onclick=\"showSec('s-exc',this)\">6. Audit Exceptions ({0})</button>\n", exceptionCount);
            if (yara != null)
            {
                sb.AppendFormat("<button type=\"button\" onclick=\"showSec('s-yara',this)\">7. YARA Triage (A.8.7) — {0} match(es)</button>\n", yara.Findings.Count);
            }
            sb.AppendLine("</nav>");

            sb.AppendLine("<main class=\"main\">");
            sb.AppendLine("<header class=\"hdr\"><div>");
            sb.AppendFormat("<h1>Endpoint Configuration &amp; Hardening Audit Report</h1><p>Report ID: <code>{0}</code> &middot; Generated: <code>{1}</code></p></div>",
                E(reportId), E(utcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture)));
            sb.AppendFormat("<span class=\"badge {0}\">{1}</span></header>\n", statusBadgeClass, E(statusText));

            sb.AppendLine("<div class=\"grid\">");
            sb.AppendFormat("<div class=\"kpi\"><span>Endpoint Hostname</span><strong>{0}</strong></div>", E(hostName));
            sb.AppendFormat("<div class=\"kpi\"><span>Operator &amp; Privilege</span><strong>{0} ({1})</strong></div>", E(operatorName), isElevated ? "Admin" : "Standard");
            sb.AppendFormat("<div class=\"kpi\"><span>Active Controls Applied</span><strong>{0}</strong></div>", activeCount);
            sb.AppendFormat("<div class=\"kpi\"><span>Audit Exceptions Flagged</span><strong>{0}</strong></div>", exceptionCount);
            sb.AppendLine("</div>");

            // Section 1: Overview
            sb.AppendLine("<section id=\"s-overview\" class=\"sec active\">");
            sb.AppendLine("<h2>1. Executive Summary &amp; Audit Provenance (Annex A.8.15 / A.8.17)</h2>");
            sb.AppendLine("<p class=\"sub\">Immutable audit metadata, timestamp correlation, and SHA-256 tamper-detection digest.</p>");
            sb.AppendLine("<table><tbody>");
            AppendKvRow(sb, "Organization / Scope", E(cfg.Organization));
            AppendKvRow(sb, "Report Identifier", "<code>" + E(reportId) + "</code>");
            AppendKvRow(sb, "Timestamp (UTC / ISO 8601)", "<code>" + E(utcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)) + "</code>");
            AppendKvRow(sb, "Timestamp (Local Endpoint)", E(localNow.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)));
            AppendKvRow(sb, "Operator Account", "<code>" + E(operatorName) + "</code> (" + (isElevated ? "Elevated Administrator" : "Standard User") + ")");
            AppendKvRow(sb, "Utility &amp; Runtime Version", "AIO Tools IT Helpdesk (Optimizer core " + E(toolVer) + ") on .NET Framework " + E(netFw));
            if (!string.IsNullOrWhiteSpace(cfg.AuditorReplyEmail))
            {
                AppendKvRow(sb, "Audit Inquiry / Reply-To", E(cfg.AuditorReplyEmail));
            }
            if (!string.IsNullOrWhiteSpace(operatorNote))
            {
                AppendKvRow(sb, "Operator Change Note", E(operatorNote));
            }
            AppendKvRow(sb, "Payload SHA-256 Integrity Digest", "<code>" + E(sha256) + "</code>");
            sb.AppendLine("</tbody></table></section>");

            // Section 2: Asset Baseline
            sb.AppendLine("<section id=\"s-asset\" class=\"sec\">");
            sb.AppendLine("<h2>2. Asset &amp; Endpoint Baseline (Annex A.5.9 / A.8.1)</h2>");
            sb.AppendLine("<p class=\"sub\">Hardware, operating system build, storage posture, and active physical/IPv4 network interfaces.</p>");
            sb.AppendLine("<table><tbody>");
            AppendKvRow(sb, "Hostname", "<code>" + E(hostName) + "</code>");
            AppendKvRow(sb, "Operating System", E(osDetails) + " (" + E(bitness) + ")");
            AppendKvRow(sb, "Logical CPU Threads", cpuThreads.ToString(CultureInfo.InvariantCulture));
            AppendKvRow(sb, "System Volume Capacity", E(sysDrive));
            AppendKvRow(sb, "Active Network Interfaces", nics.Count == 0 ? "None detected" : string.Join("<br>", nics.Select(E)));
            sb.AppendLine("</tbody></table></section>");

            // Section 3: Hardening Posture
            sb.AppendLine("<section id=\"s-policies\" class=\"sec\">");
            sb.AppendLine("<h2>3. Configuration &amp; Hardening Posture (Annex A.8.9)</h2>");
            sb.AppendLine("<p class=\"sub\">Recorded policy toggles mapped to ISO/IEC 27001:2022 Annex A and CIS Windows Benchmark domains.</p>");
            sb.AppendLine("<table><thead><tr><th>Domain</th><th>Control / Policy</th><th>State</th><th>ISO 27001</th><th>CIS Ref</th></tr></thead><tbody>");
            foreach (PolicyAuditRow r in rows)
            {
                string stateHtml = string.Empty;
                if (!r.IsApplied)
                {
                    stateHtml = "<span class=\"badge badge-off\">OS Default</span>";
                }
                else if (r.IsSecurityExceptionWhenApplied)
                {
                    stateHtml = "<span class=\"badge badge-warn\">Applied (Exception)</span>";
                }
                else
                {
                    stateHtml = "<span class=\"badge badge-ok\">Applied</span>";
                }
                sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td><td><code>{3}</code></td><td>{4}</td></tr>\n",
                    E(r.Domain), E(r.ControlName), stateHtml, E(r.IsoControl), E(r.CisRef));
            }
            sb.AppendLine("</tbody></table></section>");

            // Section 4: Execution Control
            sb.AppendLine("<section id=\"s-exec\" class=\"sec\">");
            sb.AppendLine("<h2>4. Script, Interpreter &amp; LOLBin Execution Control (Annex A.8.7 / A.8.9)</h2>");
            sb.AppendFormat("<p class=\"sub\">File-association block action: <code>{0}</code>. Prevents accidental or unauthorized script execution.</p>\n", E(extAction));
            AppendChipList(sb, "Blocked Script Extensions (" + blockedExts.Count + ")", blockedExts);
            AppendChipList(sb, "Blocked Interpreters via IFEO (" + blockedInts.Count + ")", blockedInts);
            AppendChipList(sb, "Blocked LOLBins via IFEO (" + blockedLols.Count + ")", blockedLols);
            sb.AppendLine("</section>");

            // Section 5: Network & HOSTS
            sb.AppendLine("<section id=\"s-net\" class=\"sec\">");
            sb.AppendLine("<h2>5. Network, DNS &amp; HOSTS File Posture (Annex A.8.20 / A.8.22)</h2>");
            sb.AppendFormat("<p class=\"sub\">Active custom HOSTS overrides count: <strong>{0}</strong> (showing up to 40 sanitized entries).</p>\n", customHosts.Count);
            if (customHosts.Count == 0)
            {
                sb.AppendLine("<p>No non-comment custom entries present in system <code>hosts</code> file.</p>");
            }
            else
            {
                sb.AppendLine("<table><thead><tr><th>#</th><th>HOSTS Entry</th></tr></thead><tbody>");
                int limit = Math.Min(40, customHosts.Count);
                for (int i = 0; i < limit; i++)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td><code>{1}</code></td></tr>\n", i + 1, E(customHosts[i]));
                }
                sb.AppendLine("</tbody></table>");
            }
            sb.AppendLine("</section>");

            // Section 6: Compliance Exceptions
            sb.AppendLine("<section id=\"s-exc\" class=\"sec\">");
            sb.AppendLine("<h2>6. Security Exceptions &amp; Audit Review Items (Annex A.8.7 / A.8.8 / A.8.13)</h2>");
            sb.AppendLine("<p class=\"sub\">Controls below reduce default OS protections or local recovery capability and require documented risk acceptance during an ISO 27001 audit.</p>");
            if (exceptionCount == 0)
            {
                sb.AppendLine("<p><span class=\"badge badge-ok\">PASS</span> No protective Windows security, update, or recovery controls are flagged as disabled.</p>");
            }
            else
            {
                sb.AppendLine("<table><thead><tr><th>Flagged Control</th><th>ISO 27001 Impact</th><th>Auditor Action Required</th></tr></thead><tbody>");
                foreach (PolicyAuditRow exRow in exceptions)
                {
                    sb.AppendFormat("<tr><td><strong>{0}</strong></td><td><code>{1}</code></td><td>Verify compensating control or formal change-ticket approval.</td></tr>\n",
                        E(exRow.ControlName), E(exRow.IsoControl));
                }
                if (cmdBlocked)
                {
                    sb.AppendLine("<tr><td><strong>cmd.exe blocked via IFEO</strong></td><td><code>A.8.9</code></td><td>Confirm administrative recovery shell remains accessible.</td></tr>");
                }
                sb.AppendLine("</tbody></table>");
            }
            sb.AppendLine("</section>");

            // Section 7: YARA triage findings attached from YaraScannerPanel (when a scan ran)
            if (yara != null)
            {
                sb.AppendLine("<section id=\"s-yara\" class=\"sec\">");
                sb.AppendLine(YaraScannerHelper.BuildHtmlSection(yara));
                sb.AppendLine("</section>");
            }

            sb.AppendLine("</main></div>");
            sb.AppendLine("<script>function showSec(id,btn){var s=document.querySelectorAll('.sec');for(var i=0;i<s.length;i++)s[i].classList.remove('active');var b=document.querySelectorAll('.nav button');for(var j=0;j<b.length;j++)b[j].classList.remove('active');var el=document.getElementById(id);if(el)el.classList.add('active');if(btn)btn.classList.add('active');}</script>");
            sb.AppendLine("</body></html>");

            return sb.ToString();
        }

        static void AppendKvRow(StringBuilder sb, string keyHtml, string valHtml)
        {
            sb.AppendFormat("<tr><th style=\"width:250px\">{0}</th><td>{1}</td></tr>\n", keyHtml, valHtml);
        }

        static void AppendChipList(StringBuilder sb, string title, List<string> items)
        {
            sb.AppendFormat("<h3 style=\"font-size:13.5px;margin:10px 0 6px\">{0}</h3>", E(title));
            if (items == null || items.Count == 0)
            {
                sb.AppendLine("<p style=\"color:var(--muted);margin:0 0 10px\">None configured.</p>");
                return;
            }
            sb.AppendLine("<div class=\"chips\">");
            foreach (string item in items)
            {
                sb.AppendFormat("<span class=\"chip\">{0}</span>", E(item));
            }
            sb.AppendLine("</div>");
        }

        static List<PolicyAuditRow> BuildPolicyRows(Options o)
        {
            return new List<PolicyAuditRow>
            {
                new PolicyAuditRow { Domain = "Privacy & Telemetry", ControlName = "Enhance PrivacyHardening", IsApplied = o.DisablePrivacyOptions, IsoControl = "A.8.9", CisRef = "CIS 1.8 / 1.9" },
                new PolicyAuditRow { Domain = "Privacy & Telemetry", ControlName = "Disable Telemetry Services", IsApplied = o.DisableTelemetryServices, IsoControl = "A.8.9", CisRef = "CIS 1.8.1" },
                new PolicyAuditRow { Domain = "Privacy & Telemetry", ControlName = "Disable Telemetry Scheduled Tasks", IsApplied = o.DisableTelemetryTasks, IsoControl = "A.8.9", CisRef = "CIS 1.8.1" },
                new PolicyAuditRow { Domain = "Privacy & Telemetry", ControlName = "Disable Cortana & Cloud Search", IsApplied = o.DisableCortana, IsoControl = "A.8.9", CisRef = "CIS 1.10" },
                new PolicyAuditRow { Domain = "Privacy & Telemetry", ControlName = "Disable Cloud Clipboard Sync", IsApplied = o.DisableCloudClipboard, IsoControl = "A.8.12", CisRef = "CIS 18.9.3" },
                new PolicyAuditRow { Domain = "Privacy & Telemetry", ControlName = "Disable CoPilot AI Integration", IsApplied = o.DisableCoPilotAI, IsoControl = "A.8.9", CisRef = "CIS 1.20.1" },
                new PolicyAuditRow { Domain = "Network Hardening", ControlName = "Disable Legacy SMBv1 Protocol", IsApplied = o.DisableSMB1, IsoControl = "A.8.20", CisRef = "CIS 16.1.1" },
                new PolicyAuditRow { Domain = "Network Hardening", ControlName = "Disable SMBv2 Protocol", IsApplied = o.DisableSMB2, IsoControl = "A.8.20", CisRef = "CIS 16.1.2" },
                new PolicyAuditRow { Domain = "System Baseline", ControlName = "Enable Global UTC Hardware Clock", IsApplied = o.EnableUtcTime, IsoControl = "A.8.17", CisRef = "CIS 12.1.1" },
                new PolicyAuditRow { Domain = "System Baseline", ControlName = "Enable Periodic Registry Backups", IsApplied = o.EnableRegistryBackups, IsoControl = "A.8.13", CisRef = "Recovery" },
                new PolicyAuditRow { Domain = "System Baseline", ControlName = "Disable Print Spooler Service", IsApplied = o.DisablePrintService, IsoControl = "A.8.9", CisRef = "CIS 5.1.1" },
                new PolicyAuditRow { Domain = "Security Exceptions", ControlName = "Disable SmartScreen Filter", IsApplied = o.DisableSmartScreen, IsoControl = "A.8.7", CisRef = "CIS 4.2.1", IsSecurityExceptionWhenApplied = true },
                new PolicyAuditRow { Domain = "Security Exceptions", ControlName = "Disable Automatic Windows Updates", IsApplied = o.DisableAutomaticUpdates, IsoControl = "A.8.8", CisRef = "CIS 3.1.1", IsSecurityExceptionWhenApplied = true },
                new PolicyAuditRow { Domain = "Security Exceptions", ControlName = "Disable System Restore / VSS", IsApplied = o.DisableSystemRestore, IsoControl = "A.8.13", CisRef = "CIS 3.3.1", IsSecurityExceptionWhenApplied = true },
                new PolicyAuditRow { Domain = "Security Exceptions", ControlName = "Disable Defender Cloud/Telemetry", IsApplied = o.DisableDefenderTelemetry, IsoControl = "A.8.7", CisRef = "CIS 4.1.1", IsSecurityExceptionWhenApplied = true },
                new PolicyAuditRow { Domain = "Security Exceptions", ControlName = "Disable Virtualization-Based Security (VBS)", IsApplied = o.DisableVBS, IsoControl = "A.8.9", CisRef = "CIS 14.2.1", IsSecurityExceptionWhenApplied = true }
            };
        }

        static string ResolveOutputFolder(ReportAppConfig cfg)
        {
            if (!string.IsNullOrWhiteSpace(cfg.ReportOutputFolder))
            {
                return cfg.ReportOutputFolder.Trim();
            }
            string baseDir = AppDomain.CurrentDomain.BaseDirectory ?? Environment.CurrentDirectory;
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

        static string GetSystemDriveSummary()
        {
            try
            {
                string sysRoot = Path.GetPathRoot(Environment.SystemDirectory);
                if (string.IsNullOrEmpty(sysRoot)) return "Unavailable";
                DriveInfo di = new DriveInfo(sysRoot);
                if (!di.IsReady) return sysRoot + " (Not Ready)";
                double totalGiB = di.TotalSize / (1024.0 * 1024.0 * 1024.0);
                double freeGiB = di.AvailableFreeSpace / (1024.0 * 1024.0 * 1024.0);
                return string.Format(CultureInfo.InvariantCulture, "{0} ({1}) — {2:F1} GiB free of {3:F1} GiB", di.Name, di.DriveFormat, freeGiB, totalGiB);
            }
            catch
            {
                return "Unavailable";
            }
        }

        static List<string> GetActiveNetworkSummaries()
        {
            List<string> result = new List<string>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    IPInterfaceProperties ipProps = nic.GetIPProperties();
                    List<string> dnsList = new List<string>();
                    foreach (IPAddress dns in ipProps.DnsAddresses)
                    {
                        if (dns.AddressFamily == AddressFamily.InterNetwork)
                        {
                            dnsList.Add(dns.ToString());
                        }
                    }
                    string dnsInfo = dnsList.Count > 0 ? ("DNS: " + string.Join(", ", dnsList)) : "DNS: Auto/IPv6";
                    result.Add(string.Format(CultureInfo.InvariantCulture, "{0} [{1}] — {2}", nic.Name, nic.Description, dnsInfo));
                }
            }
            catch { }
            return result;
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
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                StringBuilder hex = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return hex.ToString();
            }
        }

        static string SanitizeFileToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "HOST";
            StringBuilder sb = new StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "HOST";
        }

        static string E(string value)
        {
            return WebUtility.HtmlEncode(value ?? string.Empty);
        }

        static string SafeGet(Func<string> getter, string fallback)
        {
            try
            {
                string v = getter();
                return string.IsNullOrWhiteSpace(v) ? fallback : v;
            }
            catch
            {
                return fallback;
            }
        }
    }
}
