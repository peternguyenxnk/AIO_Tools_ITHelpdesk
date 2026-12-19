using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Optimizer {
    /// <summary>
    /// Batch G: assessment layer for the comprehensive system report.
    /// Turns collected evidence (SystemReportCollectors) into:
    ///  1. an ISO/IEC 27001:2022 Annex A assessment table,
    ///  2. an ISO/IEC 27005-style risk register (asset / threat /
    ///     vulnerability / likelihood / impact / rating),
    ///  3. a prioritized recommendation roadmap, and
    ///  4. a transparent posture score with stated methodology.
    ///
    /// Honesty rules: a control is Pass/Partial/Fail only when this tool
    /// actually probed evidence for it. Controls that need policy, people,
    /// physical or process evidence are "Not Assessed" - never a fake Pass.
    /// Annex A numbers/titles below were verified against the published
    /// ISO/IEC 27001:2022 Annex A control list (93 controls, themes A.5-A.8;
    /// ISO/IEC 27002:2022 carries the same control set with guidance).
    /// NIST CSF 2.0 categories (GV/ID/PR/DE/RS/RC), NIST SP 800-53 Rev. 5
    /// families, and CIS Controls v8 are frameworks, not ISO standards, and
    /// are labelled as cross-reference mappings only. No CVSS scores are
    /// assigned: this tool has no CVE feed, so severity is the qualitative
    /// likelihood x impact rating defined here, not a CVSS base score.
    /// </summary>
    internal sealed class IsoAssessmentRow {
        public string Control { get; set; }      // e.g. A.8.7
        public string Title { get; set; }
        public string Status { get; set; }       // Pass/Partial/Fail/N/A/Not Assessed
        public string Evidence { get; set; }
        public string Recommendation { get; set; }
        public string FrameworkMap { get; set; } // NIST CSF / SP 800-53 / CIS v8
    }

    internal sealed class RiskItem {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Asset { get; set; }
        public string Threat { get; set; }
        public string Vulnerability { get; set; }
        public int Likelihood { get; set; }  // 1-5
        public int Impact { get; set; }      // 1-5
        public string Evidence { get; set; }
        public string ControlMap { get; set; }
        public string Recommendation { get; set; }
        public string Effort { get; set; }   // Small / Medium / Large

        public int Rating { get { return Likelihood * Impact; } }

        public string Band
        {
            get
            {
                int rating = Rating;
                if (rating >= 15) return "Critical";
                if (rating >= 10) return "High";
                if (rating >= 5) return "Medium";
                return "Low";
            }
        }
    }

    internal sealed class PostureScore {
        public int Score { get; set; }           // 0-100, renormalized
        public string Grade { get; set; }
        public List<string> Components { get; set; }
        public string Methodology { get; set; }

        public PostureScore()
        {
            Components = new List<string>();
            Methodology = string.Empty;
            Grade = "Not scored";
        }
    }

    internal sealed class SystemReportAssessment {
        public List<IsoAssessmentRow> IsoRows { get; set; }
        public List<RiskItem> Risks { get; set; }
        public PostureScore Score { get; set; }
        public int CisPass { get; set; }
        public int CisTotal { get; set; }

        public SystemReportAssessment()
        {
            IsoRows = new List<IsoAssessmentRow>();
            Risks = new List<RiskItem>();
            Score = new PostureScore();
        }
    }

    internal static class SystemReportAssessor {
        internal static SystemReportAssessment Assess(
            SystemReportData data,
            List<ReportPolicyRow> policyRows,
            List<string> blockedExtensions,
            List<string> blockedInterpreters,
            List<string> blockedLolBins,
            int customHostsCount,
            YaraScannerHelper.ScanResult yara)
        {
            SystemReportAssessment result = new SystemReportAssessment();
            if (data == null) data = new SystemReportData();
            if (policyRows == null) policyRows = new List<ReportPolicyRow>();

            // Batch 2: N/A items (service not installed / probe error) are
            // excluded from the denominator, never counted as PASS or FAIL.
            result.CisTotal = data.Cis.Count(c => !c.IsNotApplicable);
            result.CisPass = data.Cis.Count(c => !c.IsNotApplicable && c.IsCompliant);
            double cisPercent = result.CisTotal > 0
                ? result.CisPass * 100.0 / result.CisTotal : -1;

            BuildRisks(result, data, policyRows, customHostsCount, yara, cisPercent);
            BuildIsoRows(result, data, policyRows, blockedExtensions,
                blockedInterpreters, blockedLolBins, yara, cisPercent);
            result.Score = ComputeScore(result, data, cisPercent);
            return result;
        }

        // ------------------------------------------------------------ risks

        static void BuildRisks(SystemReportAssessment result, SystemReportData data,
            List<ReportPolicyRow> policyRows, int customHostsCount,
            YaraScannerHelper.ScanResult yara, double cisPercent)
        {
            List<RiskItem> risks = new List<RiskItem>();
            SecurityPosture sec = data.Security;

            if (yara != null && yara.Findings.Count > 0)
            {
                risks.Add(Risk("YARA rule match(es) need investigation",
                    "Endpoint files/process memory",
                    "Malware or attacker tooling matching an IOC rule",
                    yara.Findings.Count + " YARA match(es) on " + yara.TargetsDescription,
                    4, 5,
                    "YARA findings in Section 7 (rule, target, SHA-256). A match is an indicator, not proof of compromise.",
                    "A.8.7 / A.5.24; NIST CSF DE.CM, RS.MA; CIS Control 10",
                    "Isolate the matched file(s) from execution, scan with updated antivirus/EDR, check the SHA-256 against your threat-intel source, and follow your incident process before deleting evidence.",
                    "Medium"));
            }

            if (sec.DefenderRealTimeOn == false &&
                sec.AntivirusPresent != true)
            {
                risks.Add(Risk("No active real-time antimalware protection detected",
                    "Endpoint operating system and user files",
                    "Malware execution without real-time blocking",
                    "Defender real-time protection is OFF and no registered antivirus was found",
                    4, 5, sec.DefenderText + " " + sec.AntivirusText,
                    "A.8.7; NIST CSF PR.PS, DE.CM; CIS Control 10",
                    "Enable Microsoft Defender real-time protection (or confirm the managed third-party antivirus is primary and healthy), update signatures, then run a full scan.",
                    "Small"));
            }
            else if (sec.DefenderRealTimeOn == false)
            {
                risks.Add(Risk("Defender real-time protection off (third-party AV present)",
                    "Endpoint operating system",
                    "Protection gap if the third-party antivirus is unhealthy",
                    "Defender is passive/off while another antivirus is registered",
                    2, 4, sec.DefenderText + " " + sec.AntivirusText,
                    "A.8.7; NIST CSF PR.PS; CIS Control 10",
                    "Confirm the registered antivirus is the managed primary product, its real-time protection is on, and signatures are current.",
                    "Small"));
            }

            if (sec.FirewallAllOn == false)
            {
                risks.Add(Risk("Windows Firewall profile disabled",
                    "Network-facing services on this endpoint",
                    "Unsolicited inbound network connections",
                    "At least one firewall profile (Domain/Private/Public) is OFF",
                    4, 4, string.Join("; ", sec.FirewallProfiles.ToArray()),
                    "A.8.20; NIST CSF PR.PS; CIS Control 4",
                    "Turn on all three Windows Defender Firewall profiles unless a managed third-party firewall replaces them; then re-check listening ports in Section 6.",
                    "Small"));
            }

            if (sec.BitLockerProtected == false)
            {
                risks.Add(Risk("Disk encryption protection not on",
                    "Data at rest on local volumes",
                    "Laptop theft / offline disk reading",
                    "No BitLocker-protected volume was detected",
                    3, 5, string.Join("; ", sec.BitLockerVolumes.ToArray()),
                    "A.8.24; NIST CSF PR.DS; CIS Control 3",
                    "Enable BitLocker on the OS volume with TPM (+PIN where policy requires), escrow the recovery key in your approved store, and verify protection status is ON.",
                    "Medium"));
            }

            if (sec.SecureBootOn == false)
            {
                risks.Add(Risk("UEFI Secure Boot disabled",
                    "Boot chain / firmware trust",
                    "Bootkit or unsigned boot loader persistence",
                    "UEFISecureBootEnabled is 0",
                    2, 5, sec.SecureBootText,
                    "A.8.24 / A.8.9; NIST CSF PR.PS; CIS Control 4",
                    "Enable Secure Boot in UEFI firmware (restore factory keys if needed) and confirm the OS still boots; record any exception for unsigned drivers/tools.",
                    "Medium"));
            }

            if (sec.UacOn == false)
            {
                risks.Add(Risk("User Account Control disabled",
                    "Administrative privilege boundary",
                    "Silent privilege escalation by malware or scripts",
                    "EnableLUA is 0",
                    4, 4, sec.UacText,
                    "A.8.2 / A.5.15; NIST CSF PR.AA; CIS Controls 5, 6",
                    "Set EnableLUA=1 (CIS 2.3.17.1 in this tool), reboot, and use a standard account for daily work.",
                    "Small"));
            }

            foreach (ReportPolicyRow row in policyRows)
            {
                if (!row.IsApplied || !row.IsSecurityExceptionWhenApplied) continue;
                risks.Add(Risk("Security exception applied: " + row.ControlName,
                    "Endpoint protection baseline",
                    "Weakened default Windows protection",
                    row.ControlName + " is applied in this tool's policy state",
                    row.IsoControl == "A.8.8" ? 4 : 3, 4,
                    "Policy row in Section 7 (" + row.IsoControl + ", " + row.CisRef + ").",
                    row.IsoControl + "; NIST CSF PR.PS; CIS Control 4",
                    "Remove the exception unless a documented, approved compensating control exists; record the risk acceptance with an expiry date.",
                    "Small"));
            }

            foreach (CisBenchmarkHelper.CisControl control in data.Cis)
            {
                if (control.IsCompliant || control.IsNotApplicable) continue;
                int likelihood = control.RiskLevel == "High" ? 4
                    : control.RiskLevel == "Medium" ? 3 : 2;
                int impact = control.RiskLevel == "High" ? 4
                    : control.RiskLevel == "Medium" ? 3 : 2;
                risks.Add(Risk("Hardening checklist check failed: " + control.Title,
                    "Endpoint configuration",
                    "Attack technique the checklist item is designed to block",
                    CisBenchmarkHelper.DisplayId(control) + " (" + control.Level + ") current value: " +
                        (string.IsNullOrEmpty(control.CurrentValueText)
                            ? "not compliant" : control.CurrentValueText),
                    likelihood, impact,
                    "Section 3, " + CisBenchmarkHelper.DisplayId(control) + " at " + control.RegistryDisplayPath +
                        ". Impact note: " + control.ImpactComment,
                    "A.8.9; NIST CSF PR.PS; CIS Control 4 (Secure Configuration)",
                    "Apply " + CisBenchmarkHelper.DisplayId(control) + " from the CIS / Microsoft-baseline panel after reading its impact comment, create a restore point first, and re-probe.",
                    "Small"));
            }

            List<NetworkMonitor.ListeningPort> exposed = data.Listening
                .Where(p => IsRiskyPort(p.Port) && !IsLoopback(p.Address))
                .ToList();
            if (exposed.Count > 0)
            {
                string detail = string.Join("; ", exposed.Take(8)
                    .Select(p => p.Protocol + " " + p.Address + ":" + p.Port +
                        " (" + p.ProcessName + " PID " + p.ProcessId + ")").ToArray());
                risks.Add(Risk("Sensitive service port(s) listening beyond loopback",
                    "Network services on this endpoint",
                    "Remote exploitation or credential attack against exposed services (e.g. SMB/RDP/remote admin)",
                    exposed.Count + " sensitive listening endpoint(s) not bound to loopback",
                    3, 4, detail + " - full list in Section 6.",
                    "A.8.20 / A.8.21; NIST CSF PR.PS; CIS Controls 4, 13",
                    "Confirm each service is required, patch it, restrict it with firewall scope rules to admin subnets, and disable legacy protocols (SMBv1/Telnet) if present.",
                    "Medium"));
            }

            int enabledAdmins = data.Accounts.Count(a => a.IsAdministrator && !a.Disabled);
            if (enabledAdmins > 2)
            {
                risks.Add(Risk("Many enabled local administrator accounts",
                    "Local privileged accounts",
                    "Credential theft or misuse of standing admin rights",
                    enabledAdmins + " enabled account(s) in the local Administrators group",
                    3, 4,
                    "Account list in Section 7 (membership by group name; localized Windows may under-report).",
                    "A.8.2 / A.5.15; NIST CSF PR.AA; CIS Controls 5, 6",
                    "Remove standing admin membership that is not required, disable unused accounts, and use just-in-time elevation (e.g. LAPS-managed local admin) per your policy.",
                    "Medium"));
            }

            DateTime newestHotfix = DateTime.MinValue;
            foreach (HotfixItem hotfix in data.Hotfixes)
            {
                DateTime parsed = SystemReportCollectors.ParseLooseDate(hotfix.InstalledOn);
                if (parsed > newestHotfix) newestHotfix = parsed;
            }
            if (newestHotfix != DateTime.MinValue &&
                newestHotfix < DateTime.Now.AddDays(-60))
            {
                risks.Add(Risk("No recent Windows update recorded (possible patch lag)",
                    "Operating system vulnerabilities",
                    "Exploitation of patched-elsewhere Windows flaws",
                    "Newest Win32_QuickFixEngineering InstalledOn is " +
                        newestHotfix.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    3, 4,
                    "Update list in Section 4. Note: this class lists CBS updates only, so confirm in Windows Update history before concluding.",
                    "A.8.8; NIST CSF ID.RA, PR.PS; CIS Control 7",
                    "Run Windows Update, install pending security updates, reboot if required, and check for update-service errors if nothing installs.",
                    "Small"));
            }

            int noPublisher = data.Software.Count(s =>
                string.IsNullOrWhiteSpace(s.Publisher));
            if (data.SoftwareTotal > 0 && noPublisher >= 5)
            {
                risks.Add(Risk("Installed software with no publisher recorded",
                    "Software inventory quality",
                    "Unapproved or unsupported software staying invisible to patching",
                    noPublisher + " of the listed program(s) have no Publisher value in the uninstall registry",
                    2, 3,
                    "Software table in Section 4. This is an inventory-quality observation, not proof the software is unsafe or outdated (no version feed is available offline).",
                    "A.5.9 / A.8.19; NIST CSF ID.AM; CIS Control 2",
                    "Review each program: keep and document it, update it from the vendor, or uninstall it. Record the approved-software decision.",
                    "Medium"));
            }

            if (data.ProcessObservationCount > 0)
            {
                risks.Add(Risk("Running process observations to review",
                    "Running code on this endpoint",
                    "User-writable-path execution or unsigned tooling",
                    data.ProcessObservationCount +
                        " process(es) flagged (user-writable path, no publisher text, or path not exposed)",
                    2, 3,
                    "Process table in Section 5. Legitimate updaters/per-user apps also run from AppData; signer chain was not verified.",
                    "A.8.7 / A.8.16; NIST CSF DE.CM; CIS Control 10",
                    "Spot-check flagged processes you do not recognize: verify publisher/signature in file Properties, scan the file, and remove unknown persistence (startup/tasks).",
                    "Small"));
            }

            int startupFlagged = data.Startup.Count(s =>
                !string.IsNullOrEmpty(s.Observation));
            if (startupFlagged > 0)
            {
                risks.Add(Risk("Startup item(s) launching from user-writable folders",
                    "Logon persistence",
                    "Malware persistence or unwanted auto-start software",
                    startupFlagged + " startup item(s) flagged in Section 5",
                    2, 3,
                    "Startup table in Section 5 (Run keys + Startup folders).",
                    "A.8.9 / A.8.16; NIST CSF PR.PS, DE.CM; CIS Control 4",
                    "Verify each flagged item belongs to approved software; disable/remove unknown entries and scan the target file.",
                    "Small"));
            }

            if (customHostsCount > 0)
            {
                risks.Add(Risk("Custom HOSTS file overrides present",
                    "Name resolution integrity",
                    "DNS redirection bypassing normal resolvers",
                    customHostsCount + " non-comment HOSTS entr(ies)",
                    2, 3,
                    "HOSTS entries in Section 6 (redaction may mask addresses).",
                    "A.8.20; NIST CSF PR.PS; CIS Control 4",
                    "Confirm every override is documented and still needed; remove stale or unknown entries.",
                    "Small"));
            }

            foreach (DeviceDriverHelper.HealthAlertItem alert in data.Health)
            {
                if (alert.Severity == "Error")
                {
                    risks.Add(Risk("Health error: " + alert.Area,
                        "Endpoint availability / data safety",
                        "Failure or data loss if the condition worsens",
                        alert.Summary,
                        3, 4, alert.Area + ": " + alert.Summary + " (" + alert.Details + ")",
                        "A.5.30; NIST CSF PR.IR; CIS Control 11",
                        "Act on the health item now (free disk space / replace failing hardware / fix the device), then re-run the report.",
                        "Medium"));
                }
            }

            foreach (HardwareDiagnosticsHelper.DiagnosticResult diag in data.Diagnostics)
            {
                if (diag.ResultStatus == HardwareDiagnosticsHelper.Status.Fail)
                {
                    risks.Add(Risk("Diagnostic failure: " + diag.TestName,
                        "Hardware reliability",
                        "Disk/battery failure and data loss",
                        diag.Metric,
                        3, 5, diag.Category + " / " + diag.TestName + ": " +
                            diag.Metric + " - " + diag.Detail,
                        "A.5.30; NIST CSF PR.IR; CIS Control 11",
                        "Back up user data immediately, run the vendor diagnostic, and plan hardware replacement.",
                        "Medium"));
                }
            }

            int bugchecks = data.History.Count(h =>
                h.Category != null &&
                h.Category.IndexOf("Bugcheck", StringComparison.OrdinalIgnoreCase) >= 0);
            int shutdowns = data.History.Count(h =>
                h.Category != null &&
                h.Category.IndexOf("Shutdown", StringComparison.OrdinalIgnoreCase) >= 0);
            if (bugchecks > 0 || shutdowns >= 3)
            {
                risks.Add(Risk("Crash / unexpected-shutdown history (30 days)",
                    "Endpoint availability",
                    "Recurring driver, hardware or power fault",
                    bugchecks + " bugcheck(s), " + shutdowns +
                        " unexpected shutdown event(s) in the last 30 days",
                    3, 3,
                    "Reliability timeline in Section 8.",
                    "A.5.30 / A.8.16; NIST CSF PR.IR, DE.CM",
                    "Check the newest crash dump/driver updates, disk health and power supply; correlate with recent driver or Windows updates.",
                    "Medium"));
            }

            if (cisPercent >= 0 && cisPercent < 50 && data.Cis.Count > 0)
            {
                risks.Add(Risk("Overall CIS Benchmark compliance is low",
                    "Endpoint configuration baseline",
                    "Multiple known hardening gaps at once",
                    "Only " + result.CisPass + "/" + result.CisTotal +
                        " probed CIS controls pass",
                    4, 3,
                    "CIS detail in Section 3. This is a subset (29 checks: 19 CIS-labelled + 10 Microsoft baseline MS-BL, no CIS ID claimed for MS-BL), not the full CIS Benchmark.",
                    "A.8.9; NIST CSF PR.PS; CIS Control 4",
                    "Work through Section 3 failures in Risk order (High first), with a restore point, then re-probe.",
                    "Medium"));
            }

            risks = risks
                .OrderByDescending(r => r.Rating)
                .ThenByDescending(r => r.Impact)
                .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
            for (int i = 0; i < risks.Count; i++)
                risks[i].Id = "R-" + (i + 1).ToString("00", CultureInfo.InvariantCulture);
            result.Risks = risks;
        }

        static RiskItem Risk(string title, string asset, string threat,
            string vulnerability, int likelihood, int impact, string evidence,
            string controlMap, string recommendation, string effort)
        {
            return new RiskItem
            {
                Title = title,
                Asset = asset,
                Threat = threat,
                Vulnerability = vulnerability,
                Likelihood = likelihood,
                Impact = impact,
                Evidence = evidence,
                ControlMap = controlMap,
                Recommendation = recommendation,
                Effort = effort
            };
        }

        static bool IsLoopback(string address)
        {
            if (string.IsNullOrEmpty(address)) return false;
            return address == "127.0.0.1" || address == "::1" ||
                   address.StartsWith("127.", StringComparison.Ordinal);
        }

        static bool IsRiskyPort(int port)
        {
            // Well-known remote-admin / file-sharing / legacy ports. A
            // listening entry is an observation to confirm, not a finding
            // that the service is vulnerable.
            switch (port)
            {
                case 21:   // FTP
                case 23:   // Telnet
                case 135:  // RPC endpoint mapper
                case 139:  // NetBIOS session
                case 445:  // SMB
                case 1433: // SQL Server
                case 3389: // RDP
                case 5900: // VNC
                case 5985: // WinRM HTTP
                case 5986: // WinRM HTTPS
                    return true;
                default:
                    return false;
            }
        }

        // -------------------------------------------------------- ISO table

        static void BuildIsoRows(SystemReportAssessment result, SystemReportData data,
            List<ReportPolicyRow> policyRows,
            List<string> blockedExtensions, List<string> blockedInterpreters,
            List<string> blockedLolBins,
            YaraScannerHelper.ScanResult yara, double cisPercent)
        {
            SecurityPosture sec = data.Security;
            List<IsoAssessmentRow> rows = new List<IsoAssessmentRow>();
            int exceptions = policyRows.Count(r =>
                r.IsApplied && r.IsSecurityExceptionWhenApplied);
            int enabledAdmins = data.Accounts.Count(a =>
                a.IsAdministrator && !a.Disabled);
            int blockTotal = (blockedExtensions == null ? 0 : blockedExtensions.Count) +
                             (blockedInterpreters == null ? 0 : blockedInterpreters.Count) +
                             (blockedLolBins == null ? 0 : blockedLolBins.Count);

            rows.Add(Row("A.5.9", "Inventory of information and other associated assets",
                data.Asset == null ? "Not Assessed"
                    : data.SoftwareTotal > 0 ? "Pass" : "Partial",
                data.Asset == null
                    ? "Asset collector failed; see collector notes."
                    : "Asset " + data.Asset.AssetIdShort + " (" + data.Asset.AssetIdBasis +
                      "), hardware/network inventory and " + data.SoftwareTotal +
                      " installed program(s) in Section 4.",
                "Keep the inventory current (weekly scheduled report), assign an owner/department, and review unknown software.",
                "NIST CSF ID.AM; SP 800-53 CM-8; CIS Controls 1, 2; ISO/IEC 20000-1 Clause 8.2 asset management"));

            rows.Add(Row("A.5.15", "Access control",
                sec.UacOn == false ? "Fail"
                    : sec.UacOn == true && enabledAdmins <= 2 ? "Pass"
                    : sec.UacOn == true ? "Partial" : "Not Assessed",
                sec.UacText + " Enabled local administrators detected: " + enabledAdmins +
                    " (group-name based; localized Windows may under-report).",
                "Daily work on a standard account, UAC on, minimal standing local admins.",
                "NIST CSF PR.AA; SP 800-53 AC family; CIS Controls 5, 6"));

            rows.Add(Row("A.5.24",
                "Information security incident management planning and preparation",
                "Not Assessed",
                "This endpoint tool can triage (YARA Section 7, history Section 8) but holds no evidence of your incident plan, roles or exercises.",
                "Assess separately against your incident management plan; use this report as endpoint evidence during an incident.",
                "NIST CSF RS.MA; SP 800-53 IR family; CIS Control 17"));

            bool restoreDisabled = policyRows.Any(r =>
                r.IsApplied && r.ControlName.IndexOf("System Restore",
                    StringComparison.OrdinalIgnoreCase) >= 0);
            rows.Add(Row("A.5.30", "ICT readiness for business continuity",
                restoreDisabled ? "Fail" : "Partial",
                restoreDisabled
                    ? "System Restore/VSS is disabled by policy exception; backup state itself is not collected."
                    : "No restore exception detected, but backup jobs/restore tests are not collected by this tool, so readiness cannot be marked Pass.",
                "Prove a recent backup and a test restore; keep System Restore or an equivalent recovery path enabled.",
                "NIST CSF RC.RP, PR.IR; SP 800-53 CP family; CIS Control 11"));

            rows.Add(Row("A.8.1", "User endpoint devices",
                cisPercent < 0 ? "Not Assessed"
                    : cisPercent >= 80 && sec.FirewallAllOn != false ? "Pass"
                    : cisPercent >= 50 ? "Partial" : "Fail",
                cisPercent < 0
                    ? "CIS probe did not run."
                    : "CIS subset " + result.CisPass + "/" + result.CisTotal +
                      " pass; Defender/firewall/encryption detail in Section 7.",
                "Close CIS failures and protection gaps in Sections 3 and 7.",
                "NIST CSF PR.PS; SP 800-53 CM family; CIS Control 4"));

            rows.Add(Row("A.8.2", "Privileged access rights",
                sec.UacOn == false ? "Fail"
                    : enabledAdmins > 2 ? "Partial"
                    : sec.UacOn == true ? "Pass" : "Not Assessed",
                "UAC: " + sec.UacText + " Enabled local admins: " + enabledAdmins + ".",
                "Least privilege: remove standing admin rights, manage the local admin password (e.g. LAPS).",
                "NIST CSF PR.AA; SP 800-53 AC-6; CIS Controls 5, 6"));

            string malwareStatus;
            if (yara != null && yara.Findings.Count > 0) malwareStatus = "Partial";
            else if (sec.DefenderRealTimeOn == true || sec.AntivirusPresent == true)
                malwareStatus = "Pass";
            else if (sec.DefenderRealTimeOn == false) malwareStatus = "Fail";
            else malwareStatus = "Not Assessed";
            rows.Add(Row("A.8.7", "Protection against malware",
                malwareStatus,
                sec.DefenderText + " " + sec.AntivirusText + " Execution-control blocks configured: " +
                    blockTotal + ". YARA: " + (yara == null
                        ? "no scan attached to this report."
                        : yara.Findings.Count + " match(es)."),
                "Keep real-time protection on and signatures current; investigate any YARA match; review execution-control coverage.",
                "NIST CSF PR.PS, DE.CM; SP 800-53 SI family; CIS Control 10"));

            bool updatesDisabled = policyRows.Any(r =>
                r.IsApplied && r.ControlName.IndexOf("Automatic Windows Updates",
                    StringComparison.OrdinalIgnoreCase) >= 0);
            rows.Add(Row("A.8.8", "Management of technical vulnerabilities",
                updatesDisabled ? "Fail"
                    : data.Hotfixes.Count > 0 ? "Partial" : "Not Assessed",
                updatesDisabled
                    ? "Automatic Windows Updates disabled by policy exception."
                    : data.Hotfixes.Count + " CBS update(s) listed (Section 4); no CVE/vulnerability scan is performed, so this cannot be marked Pass on patch evidence alone.",
                "Keep automatic updates on, review patch lag monthly, and run a vulnerability scanner for CVE coverage.",
                "NIST CSF ID.RA; SP 800-53 SI-2, RA family; CIS Control 7"));

            rows.Add(Row("A.8.9", "Configuration management",
                cisPercent < 0 ? "Not Assessed"
                    : cisPercent >= 80 ? "Pass"
                    : cisPercent >= 50 ? "Partial" : "Fail",
                cisPercent < 0 ? "CIS probe did not run."
                    : "Probed CIS subset compliance " +
                      cisPercent.ToString("0", CultureInfo.InvariantCulture) +
                      "% (" + result.CisPass + "/" + result.CisTotal +
                      "); policy toggles and exceptions in Section 7 (" +
                      exceptions + " exception(s)).",
                "Baseline the endpoint, document exceptions with expiry, re-probe after changes.",
                "NIST CSF PR.PS; SP 800-53 CM family; CIS Control 4; ISO/IEC 20000-1 Clause 8.2 configuration management"));

            rows.Add(Row("A.8.13", "Information backup",
                restoreDisabled ? "Fail" : "Not Assessed",
                restoreDisabled
                    ? "System Restore/VSS disabled; no backup evidence collected."
                    : "Backup jobs, retention and restore tests are not collected by this tool.",
                "Assess with backup-tool evidence; test restores on a schedule.",
                "NIST CSF RC.RP; SP 800-53 CP family; CIS Control 11"));

            CisBenchmarkHelper.CisControl scriptLogging = data.Cis.FirstOrDefault(c =>
                c.CisId == "18.10.75.1");
            rows.Add(Row("A.8.15", "Logging",
                data.History.Count > 0 || scriptLogging != null ? "Partial" : "Not Assessed",
                "Reliability/event history collected: " + data.History.Count +
                    " event(s) in 30 days. PowerShell Script Block Logging CIS check: " +
                    (scriptLogging == null ? "not probed"
                        : scriptLogging.StatusText) +
                    ". Log retention/protection/SIEM forwarding are not assessed.",
                "Enable script-block logging, protect and forward logs per policy, review them.",
                "NIST CSF DE.CM; SP 800-53 AU family; CIS Control 8"));

            rows.Add(Row("A.8.16", "Monitoring activities",
                "Partial",
                "Point-in-time monitoring evidence only (history, listening ports, process observations, optional YARA). Continuous monitoring/alerting is not assessed.",
                "Feed endpoint telemetry to your monitoring/SIEM and define alert response.",
                "NIST CSF DE.CM, DE.AE; SP 800-53 SI-4; CIS Control 13"));

            rows.Add(Row("A.8.17", "Clock synchronization",
                "Not Assessed",
                "Time source/NTP state is not probed by this tool (report timestamps show UTC + local offset for correlation).",
                "Verify Windows Time/NTP sync to an approved source (w32tm query) as separate evidence.",
                "NIST CSF PR.PS; SP 800-53 AU family; CIS Control 8"));

            rows.Add(Row("A.8.19", "Installation of software on operational systems",
                data.SoftwareTotal > 0 ? "Partial" : "Not Assessed",
                data.SoftwareTotal + " installed program(s) inventoried; execution-control blocks: " +
                    blockTotal + ". Software approval process itself is not assessed.",
                "Maintain an approved-software list, remove unapproved/unsupported programs, control admin install rights.",
                "NIST CSF ID.AM, PR.PS; SP 800-53 CM family; CIS Control 2"));

            rows.Add(Row("A.8.20", "Networks security",
                sec.FirewallAllOn == false ? "Fail"
                    : sec.FirewallAllOn == true ? "Pass" : "Partial",
                "Firewall: " + string.Join("; ", sec.FirewallProfiles.ToArray()) +
                    " Listening endpoints listed: " + data.Listening.Count + ".",
                "Keep all firewall profiles on, scope inbound rules, disable legacy protocols.",
                "NIST CSF PR.PS; SP 800-53 SC family; CIS Controls 4, 13"));

            rows.Add(Row("A.8.21", "Security of network services",
                data.Listening.Count > 0 || data.Services.Count > 0 ? "Partial" : "Not Assessed",
                data.Listening.Count + " listening endpoint(s) with owning process and " +
                    data.RunningServiceCount + " running service(s) inventoried (Sections 5-6). Service-level requirements are not assessed.",
                "Confirm every listening service is required, patched and access-scoped.",
                "NIST CSF PR.PS; SP 800-53 SC family; CIS Control 13"));

            rows.Add(Row("A.8.22", "Segregation of networks",
                "Not Assessed",
                "Network segmentation is an architecture property; a single-endpoint report cannot assess it.",
                "Assess with network architecture/firewall evidence.",
                "NIST CSF PR.IR; SP 800-53 SC-7; CIS Control 13"));

            rows.Add(Row("A.8.24", "Use of cryptography",
                sec.BitLockerProtected == true && sec.SecureBootOn != false ? "Pass"
                    : sec.BitLockerProtected == false ? "Fail" : "Partial",
                "BitLocker: " + string.Join("; ", sec.BitLockerVolumes.ToArray()) +
                    " " + sec.SecureBootText + " " + sec.TpmText,
                "Encrypt the OS volume, escrow recovery keys, enable Secure Boot/TPM.",
                "NIST CSF PR.DS; SP 800-53 SC family; CIS Control 3"));

            rows.Add(Row("A.8.32", "Change management",
                data.Diff == null ? "Not Assessed" : "Partial",
                data.Diff == null
                    ? "No asset snapshot diff available."
                    : data.Diff.IsBaseline
                        ? "First snapshot baseline created; future reports will diff against it (Section 10). Change approval process is not assessed."
                        : data.Diff.ChangeCount +
                          " change(s) vs previous snapshot (Section 10). Change approval process is not assessed.",
                "Review diffs after maintenance windows; link changes to tickets.",
                "NIST CSF ID.IM; SP 800-53 CM-3; CIS Control 4; ISO/IEC 20000-1 change management (Clause 8.5)"));

            rows.Add(Row("A.5.1 / A.6 / A.7",
                "Policies, people and physical controls (themes)",
                "Not Assessed",
                "Organizational, people and physical Annex A themes need document/interview/site evidence this endpoint tool does not collect.",
                "Assess in your ISMS audit programme; do not infer them from this report.",
                "NIST CSF GV family (governance cross-reference only)"));

            result.IsoRows = rows;
        }

        static IsoAssessmentRow Row(string control, string title, string status,
            string evidence, string recommendation, string frameworkMap)
        {
            return new IsoAssessmentRow
            {
                Control = control,
                Title = title,
                Status = status,
                Evidence = evidence,
                Recommendation = recommendation,
                FrameworkMap = frameworkMap
            };
        }

        // ------------------------------------------------------------ score

        static PostureScore ComputeScore(SystemReportAssessment result,
            SystemReportData data, double cisPercent)
        {
            PostureScore score = new PostureScore();
            score.Methodology =
                "Internal posture score (not an ISO grade): CIS subset pass rate " +
                "40 points + ISO assessed rows (Pass=1, Partial=0.5, Fail=0; " +
                "Not Assessed/N/A excluded) 30 points + key protections " +
                "(Defender real-time, antivirus present, firewall all profiles, " +
                "BitLocker, Secure Boot, UAC; unknown excluded) 20 points + " +
                "health/reliability (10 minus 2 per health Error and 1 per " +
                "Warning, floor 0) 10 points. Missing components are " +
                "renormalized to 100 so uncollected data neither rewards nor " +
                "punishes. Compare scores only between reports from this tool " +
                "with the same collector set.";

            double earned = 0;
            double possible = 0;

            if (cisPercent >= 0)
            {
                double points = cisPercent / 100.0 * 40.0;
                earned += points;
                possible += 40;
                score.Components.Add("CIS Benchmark subset: " +
                    Points(points) + " / 40 (" + result.CisPass + "/" +
                    result.CisTotal + " checks pass)");
            }
            else score.Components.Add("CIS Benchmark subset: not scored (probe did not run)");

            List<IsoAssessmentRow> assessed = result.IsoRows
                .Where(r => r.Status == "Pass" || r.Status == "Partial" ||
                            r.Status == "Fail")
                .ToList();
            if (assessed.Count > 0)
            {
                double value = assessed.Sum(r =>
                    r.Status == "Pass" ? 1.0 : r.Status == "Partial" ? 0.5 : 0.0);
                double points = value / assessed.Count * 30.0;
                earned += points;
                possible += 30;
                score.Components.Add("ISO/IEC 27001 Annex A assessed rows: " +
                    Points(points) + " / 30 (" + assessed.Count +
                    " controls assessed, Not Assessed excluded)");
            }

            SecurityPosture sec = data.Security;
            bool?[] protections =
            {
                sec.DefenderRealTimeOn, sec.AntivirusPresent, sec.FirewallAllOn,
                sec.BitLockerProtected, sec.SecureBootOn, sec.UacOn
            };
            int known = protections.Count(p => p != null);
            if (known > 0)
            {
                int on = protections.Count(p => p == true);
                double points = on * 20.0 / known;
                earned += points;
                possible += 20;
                score.Components.Add("Key protections: " + Points(points) +
                    " / 20 (" + on + "/" + known + " known protections on)");
            }
            else score.Components.Add("Key protections: not scored (none exposed)");

            if (data.Health.Count > 0)
            {
                int errors = data.Health.Count(h => h.Severity == "Error");
                int warnings = data.Health.Count(h => h.Severity == "Warning");
                double points = Math.Max(0, 10 - errors * 2 - warnings);
                earned += points;
                possible += 10;
                score.Components.Add("Health/reliability: " + Points(points) +
                    " / 10 (" + errors + " error(s), " + warnings + " warning(s))");
            }
            else score.Components.Add("Health/reliability: not scored (no health data)");

            if (possible <= 0)
            {
                score.Score = 0;
                score.Grade = "Not scored";
                return score;
            }
            score.Score = (int)Math.Round(earned / possible * 100.0);
            if (score.Score >= 90) score.Grade = "Strong (internal scale)";
            else if (score.Score >= 75) score.Grade = "Good (internal scale)";
            else if (score.Score >= 55) score.Grade = "Fair - improvements needed";
            else if (score.Score >= 35) score.Grade = "Weak - act on High risks";
            else score.Grade = "Poor - act on Critical/High risks first";
            return score;
        }

        static string Points(double points)
        {
            return points.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
