using System;
using System.Collections.Generic;
using System.Management;
using System.ServiceProcess;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// CIS Benchmark scoring profiles. Windows 11 is the default;
    /// Windows 10 is an explicit user choice persisted in Options
    /// (Options.CisScoringProfile). A profile only decides which of
    /// the probed subset controls are counted in the app score; it
    /// never claims the full CIS Benchmark for either Windows version.
    /// </summary>
    internal enum CisScoringProfile {
        Windows11 = 0,
        Windows10 = 1
    }

    /// <summary>
    /// How a control's live state is probed. RegistryOrService is the
    /// original engine (single DWORD or service Start value, with the
    /// confirmed per-item Apply/Restore). The two WMI kinds are
    /// read-only status checks added by the expansion group: the app
    /// reports the real state and remediation guidance, but never
    /// changes accounts or virtualization-based security itself.
    /// </summary>
    internal enum CisProbeKind {
        RegistryOrService = 0,
        GuestAccountStatus = 1,
        CredentialGuardStatus = 2
    }

    /// <summary>
    /// CIS Benchmark Engine &amp; Safety Restore Point / Default Rollback Helper.
    /// Every control probes live Windows Registry, Service or WMI state and documents operational impact.
    /// The catalog is a 31-control subset originally recorded against
    /// Windows 11; the Windows 10 profile counts the 30 controls whose
    /// probed setting also exists on Windows 10 and does not count the
    /// Windows Copilot control (see AppliesToWindows10). CIS IDs are
    /// shown exactly as recorded in the app data; numbering in the
    /// official Windows 10 Benchmark may differ and is not invented here.
    /// </summary>
    internal static class CisBenchmarkHelper {
        internal sealed class CisControl {
            public string CisId { get; set; }
            public string Level { get; set; }        // L1 or L2
            public string Category { get; set; }
            public string Title { get; set; }
            public string RiskLevel { get; set; }    // Low, Medium, High
            public string ImpactComment { get; set; }
            public string RegistryDisplayPath { get; set; }

            public bool IsService { get; set; }
            public string ServiceName { get; set; }
            public int DefaultServiceStart { get; set; } // 2=Auto, 3=Manual, 4=Disabled

            public RegistryHive Hive { get; set; }
            public string SubKey { get; set; }
            public string ValueName { get; set; }
            public int CompliantValue { get; set; }
            public int DefaultValue { get; set; }
            public bool DeleteOnDefault { get; set; }
            public bool PassWhenNotEqual { get; set; } // e.g., DisableRealtimeMonitoring != 1
            public bool PassWhenLessOrEqual { get; set; } // e.g., InactivityTimeoutSecs <= 900 && > 0
            // Absent value is the secure Windows default (e.g. WDigest
            // UseLogonCredential not set = plaintext credentials are
            // not kept), so absence is a PASS with that evidence shown,
            // never silently assumed for other controls.
            public bool PassWhenAbsent { get; set; }
            // Optional plain-language labels for evidence values, e.g.
            // ConsentPromptBehaviorAdmin 5 = prompt for consent for
            // non-Windows binaries. Display only; probing compares the
            // numeric value exactly as before.
            public Dictionary<int, string> ValueLabels { get; set; }

            // Read-only status check (WMI): probed and scored like any
            // other control, but Apply/Restore/bulk/global-restore
            // never change it. ExpectedText is its expected-state
            // label because there is no single registry DWORD.
            public CisProbeKind ProbeKind { get; set; }
            public bool IsReadOnly { get; set; }
            public string ExpectedTextEn { get; set; }
            public string ExpectedTextVn { get; set; }

            // Scoring-profile applicability of this probed setting.
            // Both default to true; a control is only marked false
            // when the probed setting itself is specific to one
            // Windows version in this subset (currently only the
            // Windows Copilot policy, Windows 11 profile only).
            public bool AppliesToWindows11 { get; set; } = true;
            public bool AppliesToWindows10 { get; set; } = true;

            public bool AppliesTo(CisScoringProfile profile)
            {
                return profile == CisScoringProfile.Windows10
                    ? AppliesToWindows10 : AppliesToWindows11;
            }

            // True after ProbeAll(controls, profile) when this control
            // is not counted in the selected profile. It is shown as
            // N/A and excluded from the score denominator, never as
            // PASS, and Apply/Restore from the CIS tab are blocked
            // until the user switches to a profile that counts it.
            public bool ExcludedByProfile { get; set; }

            public bool IsCompliant { get; set; }
            public string CurrentValueText { get; set; }
            // Batch 2 (v1.0.3): N/A = cannot / need not be assessed on this
            // machine (service not installed, probe error). N/A items are
            // excluded from the score denominator, never counted as PASS.
            public bool IsNotApplicable { get; set; }
            public string StatusText
            {
                get { return IsNotApplicable ? "N/A" : (IsCompliant ? "PASS" : "FAIL"); }
            }
        }

        // Full probed catalog (31 controls), regardless of scoring
        // profile. The CIS tab shows every row and marks controls the
        // selected profile does not count, instead of hiding them.
        internal static List<CisControl> GetCatalogControls()
        {
            return new List<CisControl>
            {
                new CisControl
                {
                    CisId = "2.3.7.4",
                    Level = "L1",
                    Category = "Interactive Logon",
                    Title = "Machine Inactivity Lock Limit (<= 15 min / 900s)",
                    RiskLevel = "Low",
                    ImpactComment = "Automatically locks the screen after 15 minutes of inactivity. Safe for all office workstations; users only need to re-enter PIN/password.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\InactivityTimeoutSecs",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    ValueName = "InactivityTimeoutSecs",
                    CompliantValue = 900,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    PassWhenLessOrEqual = true
                },
                new CisControl
                {
                    CisId = "2.3.10.2",
                    Level = "L1",
                    Category = "Network Access",
                    Title = "Do Not Allow Anonymous Enumeration of SAM Accounts",
                    RiskLevel = "Low",
                    ImpactComment = "Blocks unauthenticated users from listing local accounts/groups over SMB. Recommended on all endpoints with zero impact on normal apps.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\RestrictAnonymousSAM",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "RestrictAnonymousSAM",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "2.3.10.3",
                    Level = "L1",
                    Category = "Network Access",
                    Title = "Do Not Allow Anonymous Enumeration of SAM & Shares",
                    RiskLevel = "Low",
                    ImpactComment = "Prevents anonymous network users from enumerating shared folders. May affect very old legacy NAS/scanner anonymous shares.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\RestrictAnonymous",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "RestrictAnonymous",
                    CompliantValue = 1,
                    DefaultValue = 0
                },
                new CisControl
                {
                    CisId = "2.3.11.7",
                    Level = "L1",
                    Category = "Network Security",
                    Title = "LAN Manager Auth Level: Send NTLMv2 Only (Refuse LM & NTLM)",
                    RiskLevel = "Medium",
                    ImpactComment = "Forces strong NTLMv2 authentication (value 5). CAUTION: Very old Samba/NAS devices or legacy printers using NTLMv1 may fail to connect.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\LmCompatibilityLevel",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "LmCompatibilityLevel",
                    CompliantValue = 5,
                    DefaultValue = 3
                },
                new CisControl
                {
                    CisId = "2.3.17.1",
                    Level = "L1",
                    Category = "User Account Control",
                    Title = "UAC: Run All Administrators in Admin Approval Mode",
                    RiskLevel = "Low",
                    ImpactComment = "Keeps User Account Control enabled (EnableLUA=1) so malware cannot silently elevate. Requires reboot if toggled.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\EnableLUA",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    ValueName = "EnableLUA",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "5.2",
                    Level = "L1",
                    Category = "System Services",
                    Title = "Disable Remote Registry Service (RemoteRegistry)",
                    RiskLevel = "Low",
                    ImpactComment = "Prevents remote computers from modifying this PC's Registry. Safe for workstations; only disable if your enterprise asset scanner does not rely on RemoteRegistry.",
                    RegistryDisplayPath = @"Service: RemoteRegistry (Start = 4 / Disabled)",
                    IsService = true,
                    ServiceName = "RemoteRegistry",
                    DefaultServiceStart = 3
                },
                new CisControl
                {
                    CisId = "5.1",
                    Level = "L2",
                    Category = "System Services",
                    Title = "Disable Print Spooler Service (Spooler)",
                    RiskLevel = "High",
                    ImpactComment = "HIGH IMPACT: Eliminates PrintNightmare attack surface, BUT COMPLETELY DISABLES ALL PRINTING (local, USB, network, and Print-to-PDF). Only enable on machines that never print!",
                    RegistryDisplayPath = @"Service: Spooler (Start = 4 / Disabled)",
                    IsService = true,
                    ServiceName = "Spooler",
                    DefaultServiceStart = 2
                },
                new CisControl
                {
                    CisId = "9.1.1",
                    Level = "L1",
                    Category = "Windows Firewall",
                    Title = "Windows Defender Firewall: Domain Profile Enabled",
                    RiskLevel = "Low",
                    ImpactComment = "Ensures Windows Firewall is active on corporate Domain networks. Safe unless replaced by a managed 3rd-party firewall.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\DomainProfile\EnableFirewall",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\DomainProfile",
                    ValueName = "EnableFirewall",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "9.2.1",
                    Level = "L1",
                    Category = "Windows Firewall",
                    Title = "Windows Defender Firewall: Private Profile Enabled",
                    RiskLevel = "Low",
                    ImpactComment = "Ensures Windows Firewall is active on Private/Office networks. Safe unless managed by a 3rd-party endpoint firewall.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile\EnableFirewall",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile",
                    ValueName = "EnableFirewall",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "9.3.1",
                    Level = "L1",
                    Category = "Windows Firewall",
                    Title = "Windows Defender Firewall: Public Profile Enabled",
                    RiskLevel = "Low",
                    ImpactComment = "Strongly recommended for laptops on coffee-shop/airport/guest Wi-Fi networks. Blocks unsolicited inbound connections.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile\EnableFirewall",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile",
                    ValueName = "EnableFirewall",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "18.4.1",
                    Level = "L1",
                    Category = "AutoPlay Policies",
                    Title = "Turn Off AutoPlay / AutoRun on All Drives",
                    RiskLevel = "Low",
                    ImpactComment = "Stops USB sticks and optical media from auto-executing programs (NoDriveTypeAutoRun=255). Users can still open USB drives manually in File Explorer.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\NoDriveTypeAutoRun",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer",
                    ValueName = "NoDriveTypeAutoRun",
                    CompliantValue = 255,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "18.5.4.1",
                    Level = "L1",
                    Category = "Network Hardening",
                    Title = "Turn Off Multicast Name Resolution (LLMNR)",
                    RiskLevel = "Low",
                    ImpactComment = "Blocks LLMNR spoofing/Responder credential theft on LANs (EnableMulticast=0). Safe for all DNS-backed networks.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows NT\DNSClient\EnableMulticast",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows NT\DNSClient",
                    ValueName = "EnableMulticast",
                    CompliantValue = 0,
                    DefaultValue = 1,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "18.9.4.1",
                    Level = "L1",
                    Category = "Network Hardening",
                    Title = "Disable Legacy SMBv1 Server Protocol",
                    RiskLevel = "Medium",
                    ImpactComment = "Closes EternalBlue/WannaCry SMBv1 vulnerability (SMB1=0). CAUTION: Legacy XP/2003 file shares or very old multifunction scanners requiring SMBv1 will not connect.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters\SMB1",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters",
                    ValueName = "SMB1",
                    CompliantValue = 0,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "18.9.16.1",
                    Level = "L1",
                    Category = "Privacy & Telemetry",
                    Title = "Restrict Windows Diagnostic Telemetry Data (Security/Basic)",
                    RiskLevel = "Low",
                    ImpactComment = "Sets AllowTelemetry=0 (Security level on Enterprise, minimum on Pro). Safe; Windows Insider Program flights require telemetry if used.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection\AllowTelemetry",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows\DataCollection",
                    ValueName = "AllowTelemetry",
                    CompliantValue = 0,
                    DefaultValue = 1,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "18.9.47.1",
                    Level = "L1",
                    Category = "Microsoft Defender",
                    Title = "Ensure Defender Real-Time Protection Is Not Disabled",
                    RiskLevel = "Low",
                    ImpactComment = "Verifies policy DisableRealtimeMonitoring is not set to 1. Keeps baseline antivirus protection active.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection\DisableRealtimeMonitoring",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows Defender\Real-Time Protection",
                    ValueName = "DisableRealtimeMonitoring",
                    CompliantValue = 0,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    PassWhenNotEqual = true
                },
                new CisControl
                {
                    CisId = "18.9.47.5",
                    Level = "L1",
                    Category = "Microsoft Defender",
                    Title = "Enable Potentially Unwanted Application (PUA) Blocking",
                    RiskLevel = "Low",
                    ImpactComment = "Blocks adware, crypto-miners, and bundled crapware installers (PUAProtection=1). Very helpful for end-user laptops.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows Defender\PUAProtection",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows Defender",
                    ValueName = "PUAProtection",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "18.10.56.1",
                    Level = "L1",
                    Category = "Remote Access",
                    Title = "Disable Solicited Remote Assistance (fAllowToGetHelp = 0)",
                    RiskLevel = "Medium",
                    ImpactComment = "Disables legacy Windows Remote Assistance invitations. Does NOT disable RDP, TeamViewer, AnyDesk, or Quick Assist.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Remote Assistance\fAllowToGetHelp",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Remote Assistance",
                    ValueName = "fAllowToGetHelp",
                    CompliantValue = 0,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "18.10.75.1",
                    Level = "L1",
                    Category = "Audit & Logging",
                    Title = "Enable PowerShell Script Block Logging",
                    RiskLevel = "Low",
                    ImpactComment = "Records deobfuscated PowerShell script blocks in Event Viewer for forensic/IR triage. Minimal disk/CPU overhead.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\PowerShell\ScriptBlockLogging\EnableScriptBlockLogging",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows\PowerShell\ScriptBlockLogging",
                    ValueName = "EnableScriptBlockLogging",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "18.10.93.1",
                    Level = "L1",
                    Category = "AI & Privacy",
                    Title = "Turn Off Windows Copilot AI Assistant",
                    RiskLevel = "Low",
                    // Windows 11 profile only in this subset: the
                    // probed TurnOffWindowsCopilot policy targets the
                    // Windows 11 Copilot sidebar, so the Windows 10
                    // profile does not count this control.
                    AppliesToWindows10 = false,
                    ImpactComment = "Prevents corporate data from being pasted into consumer Windows Copilot sidebar. Safe for all enterprise Windows 11 endpoints. Not counted in the Windows 10 scoring profile.",
                    RegistryDisplayPath = @"HKCU\Software\Policies\Microsoft\Windows\WindowsCopilot\TurnOffWindowsCopilot",
                    Hive = RegistryHive.CurrentUser,
                    SubKey = @"Software\Policies\Microsoft\Windows\WindowsCopilot",
                    ValueName = "TurnOffWindowsCopilot",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                // ===== Expansion group 1 (1.0.2): sign-in, credential
                // and network-authentication hardening. Ten controls
                // reuse the confirmed single-DWORD Apply/Restore above
                // (Medium-risk ones stay individual-only, never bulk);
                // Guest account and Credential Guard are read-only WMI
                // status checks with remediation guidance, because
                // changing accounts or virtualization-based security
                // from this tab (or from global restore) would not be
                // safe. Restore for policy-style values deletes the
                // value (back to not-configured / OS default) instead
                // of writing a weaker explicit value; where the modern
                // Windows default is itself the compliant value
                // (NoLMHash, PromptOnSecureDesktop) restore writes
                // that default, so restore never weakens below it.
                new CisControl
                {
                    CisId = "2.3.1.3",
                    Level = "L1",
                    Category = "Account Policies",
                    Title = "Accounts: Guest Account Status Is Disabled (read-only status)",
                    RiskLevel = "Medium",
                    ImpactComment = "Read-only WMI status check; this app never enables or disables accounts. Remediation: if enabled, disable the built-in Guest account in Computer Management or by Group Policy.",
                    RegistryDisplayPath = @"WMI: Win32_UserAccount (local account, SID ending -501) Disabled",
                    ProbeKind = CisProbeKind.GuestAccountStatus,
                    IsReadOnly = true,
                    ExpectedTextEn = "Disabled",
                    ExpectedTextVn = "Đã tắt"
                },
                new CisControl
                {
                    CisId = "2.3.2.1",
                    Level = "L1",
                    Category = "Audit & Logging",
                    Title = "Audit: Force Audit Policy Subcategory Settings (Override Legacy Categories)",
                    RiskLevel = "Medium",
                    ImpactComment = "Advanced audit subcategories win over legacy audit categories (SCENoApplyLegacyAuditPolicy=1), so subcategory settings are what actually apply. CAUTION: if IT still deploys legacy category audit policy, effective auditing can change; coordinate first.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\SCENoApplyLegacyAuditPolicy",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "SCENoApplyLegacyAuditPolicy",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    ValueLabels = new Dictionary<int, string>
                    {
                        { 0, "legacy categories may apply" },
                        { 1, "subcategories forced" }
                    }
                },
                new CisControl
                {
                    CisId = "2.3.7.1",
                    Level = "L1",
                    Category = "Interactive Logon",
                    Title = "Interactive Logon: Do Not Display Last Signed-In User Name",
                    RiskLevel = "Low",
                    ImpactComment = "Sign-in screen does not show the last signed-in user name (DontDisplayLastUserName=1); users type their user name or use Windows Hello. Minor convenience loss; blocks user-name harvesting at the console.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\DontDisplayLastUserName",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    ValueName = "DontDisplayLastUserName",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    ValueLabels = new Dictionary<int, string>
                    {
                        { 0, "last user name shown" },
                        { 1, "last user name hidden" }
                    }
                },
                new CisControl
                {
                    CisId = "2.3.8.1",
                    Level = "L1",
                    Category = "Network Security",
                    Title = "Microsoft Network Client: Digitally Sign Communications (Always) - SMB Signing",
                    RiskLevel = "Medium",
                    ImpactComment = "This PC as SMB client refuses unsigned SMB sessions (LanmanWorkstation RequireSecuritySignature=1), blocking relay/tampering. CAUTION: old NAS/Samba/print servers that cannot sign SMB will fail to connect; test shares first. Restore removes the value (OS default applies).",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters\RequireSecuritySignature",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters",
                    ValueName = "RequireSecuritySignature",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "2.3.9.2",
                    Level = "L1",
                    Category = "Network Security",
                    Title = "Microsoft Network Server: Digitally Sign Communications (Always) - SMB Signing",
                    RiskLevel = "Medium",
                    ImpactComment = "This PC as SMB server refuses unsigned SMB sessions (LanManServer RequireSecuritySignature=1). CAUTION: clients/scanners that cannot sign SMB cannot connect to shares on this PC, and signing adds slight CPU overhead. Restore removes the value (OS default applies).",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Services\LanManServer\Parameters\RequireSecuritySignature",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Services\LanManServer\Parameters",
                    ValueName = "RequireSecuritySignature",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "2.3.10.4",
                    Level = "L1",
                    Category = "Network Access",
                    Title = "Network Access: Do Not Allow Storage of Passwords/Credentials for Network Authentication",
                    RiskLevel = "Medium",
                    ImpactComment = "Windows will not store domain/network passwords for later network authentication (DisableDomainCreds=1). CAUTION: saved mapped-drive/NAS credentials stop working and users are prompted each time; warn users first.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\DisableDomainCreds",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "DisableDomainCreds",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "2.3.11.4",
                    Level = "L1",
                    Category = "Network Security",
                    Title = "Network Security: Do Not Store LAN Manager Hash on Next Password Change",
                    RiskLevel = "Low",
                    ImpactComment = "The weak LAN Manager hash is not stored at the next password change (NoLMHash=1, already the modern Windows default). Only very old clients that need LM authentication are affected.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\NoLMHash",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "NoLMHash",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "2.3.17.3",
                    Level = "L1",
                    Category = "User Account Control",
                    Title = "UAC: Admin Elevation Prompt = Prompt for Consent on the Secure Desktop (2)",
                    RiskLevel = "Medium",
                    ImpactComment = "Administrators are prompted for consent on the secure desktop for every elevation, including Windows binaries (ConsentPromptBehaviorAdmin=2, 'Always notify'). More UAC prompts than the Windows default (5). Value 1 (credentials on secure desktop) is stricter but is not the recorded CIS value, so it shows FAIL here.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\ConsentPromptBehaviorAdmin",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    ValueName = "ConsentPromptBehaviorAdmin",
                    CompliantValue = 2,
                    DefaultValue = 5,
                    ValueLabels = new Dictionary<int, string>
                    {
                        { 0, "elevate without prompting" },
                        { 1, "prompt credentials on secure desktop" },
                        { 2, "prompt consent on secure desktop" },
                        { 3, "prompt credentials" },
                        { 4, "prompt consent" },
                        { 5, "prompt consent for non-Windows binaries (default)" }
                    }
                },
                new CisControl
                {
                    CisId = "2.3.17.8",
                    Level = "L1",
                    Category = "User Account Control",
                    Title = "UAC: Switch to the Secure Desktop When Prompting for Elevation",
                    RiskLevel = "Low",
                    ImpactComment = "UAC prompts appear on the dimmed secure desktop (PromptOnSecureDesktop=1, already the Windows default), which other programs cannot click or spoof.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\PromptOnSecureDesktop",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    ValueName = "PromptOnSecureDesktop",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "18.4.8",
                    Level = "L1",
                    Category = "Credential Protection",
                    Title = "WDigest Authentication Disabled (No Plaintext Logon Credentials in Memory)",
                    RiskLevel = "Low",
                    ImpactComment = "WDigest does not keep plaintext logon passwords in LSASS memory (UseLogonCredential=0 or not set, the modern default). CAUTION: rare old SSO/digest-auth apps that need WDigest will fail.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\SecurityProviders\WDigest\UseLogonCredential",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\SecurityProviders\WDigest",
                    ValueName = "UseLogonCredential",
                    CompliantValue = 0,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    PassWhenAbsent = true,
                    ValueLabels = new Dictionary<int, string>
                    {
                        { 0, "disabled" },
                        { 1, "plaintext credentials kept" }
                    }
                },
                new CisControl
                {
                    CisId = "18.9.5.5",
                    Level = "L1",
                    Category = "Credential Protection",
                    Title = "Credential Guard Is Running (read-only status)",
                    RiskLevel = "Medium",
                    ImpactComment = "Read-only status from Win32_DeviceGuard; this app never enables virtualization-based security. Remediation: enable via Group Policy/Intune (System > Device Guard > Turn On Virtualization Based Security > Credential Guard) on supported editions/hardware, then reboot.",
                    RegistryDisplayPath = @"WMI: root\Microsoft\Windows\DeviceGuard\Win32_DeviceGuard SecurityServicesRunning",
                    ProbeKind = CisProbeKind.CredentialGuardStatus,
                    IsReadOnly = true,
                    ExpectedTextEn = "Running",
                    ExpectedTextVn = "Đang chạy"
                },
                new CisControl
                {
                    CisId = "18.10.57.3.9.4",
                    Level = "L1",
                    Category = "Remote Access",
                    Title = "Remote Desktop: Require Network Level Authentication (NLA)",
                    RiskLevel = "Medium",
                    ImpactComment = "RDP connections must authenticate before a session is created (policy UserAuthentication=1), blocking unauthenticated RDP exposure. CAUTION: very old RDP clients without NLA cannot connect. This probes the policy value; NLA left on only by the System Properties default, with no policy set, shows FAIL until the policy is set.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services\UserAuthentication",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services",
                    ValueName = "UserAuthentication",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    ValueLabels = new Dictionary<int, string>
                    {
                        { 0, "NLA not required" },
                        { 1, "NLA required" }
                    }
                }
            };
        }

        // Compatibility wrapper: existing callers (MainForm global
        // restore) restore defaults for the whole catalog, whatever
        // scoring profile the CIS tab currently shows.
        internal static List<CisControl> GetWindows11Controls()
        {
            return GetCatalogControls();
        }

        internal static string ProfileName(CisScoringProfile profile)
        {
            return profile == CisScoringProfile.Windows10 ? "Windows 10" : "Windows 11";
        }

        internal static int CountForProfile(List<CisControl> controls, CisScoringProfile profile)
        {
            if (controls == null) return 0;
            int count = 0;
            foreach (var c in controls)
                if (c.AppliesTo(profile)) count++;
            return count;
        }

        // Persisted profile choice. Stored as a readable string in
        // Options.CisScoringProfile ("Windows11" default / "Windows10")
        // so existing settings files without the field keep the
        // Windows 11 default and unknown values fall back to it.
        internal static CisScoringProfile LoadSavedProfile()
        {
            try
            {
                string saved = OptionsHelper.CurrentOptions == null
                    ? null : OptionsHelper.CurrentOptions.CisScoringProfile;
                if (string.Equals(saved, "Windows10", StringComparison.OrdinalIgnoreCase))
                    return CisScoringProfile.Windows10;
            }
            catch { }
            return CisScoringProfile.Windows11;
        }

        internal static void SaveProfile(CisScoringProfile profile)
        {
            try
            {
                if (OptionsHelper.CurrentOptions == null) return;
                OptionsHelper.CurrentOptions.CisScoringProfile =
                    profile == CisScoringProfile.Windows10 ? "Windows10" : "Windows11";
                OptionsHelper.SaveSettings();
            }
            catch { }
        }

        internal static void ProbeAll(List<CisControl> controls)
        {
            ProbeAll(controls, CisScoringProfile.Windows11);
        }

        internal static void ProbeAll(List<CisControl> controls, CisScoringProfile profile)
        {
            if (controls == null) return;
            foreach (var c in controls)
            {
                if (!c.AppliesTo(profile))
                {
                    // Honest subset difference: shown, labelled and
                    // excluded from the score, never probed as if
                    // the setting applied to this profile.
                    c.ExcludedByProfile = true;
                    c.IsCompliant = false;
                    c.IsNotApplicable = true;
                    c.CurrentValueText = "Not counted in " + ProfileName(profile) + " profile";
                    continue;
                }
                c.ExcludedByProfile = false;
                ProbeControl(c);
            }
        }

        internal static void ProbeControl(CisControl c)
        {
            c.ExcludedByProfile = false;
            c.IsNotApplicable = false;
            if (c.ProbeKind == CisProbeKind.GuestAccountStatus)
            {
                ProbeGuestAccount(c);
                return;
            }
            if (c.ProbeKind == CisProbeKind.CredentialGuardStatus)
            {
                ProbeCredentialGuard(c);
                return;
            }
            if (c.IsService)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + c.ServiceName, false))
                    {
                        if (key == null)
                        {
                            c.IsCompliant = false;
                            c.IsNotApplicable = true;
                            c.CurrentValueText = "Service Not Installed";
                            return;
                        }
                        object startObj = key.GetValue("Start");
                        int startVal = startObj != null ? Convert.ToInt32(startObj) : -1;
                        c.IsCompliant = (startVal == 4);
                        c.CurrentValueText = startVal == 4 ? "Disabled (4)" : (startVal == 3 ? "Manual (3)" : (startVal == 2 ? "Automatic (2)" : ("Start=" + startVal)));
                    }
                }
                catch (Exception ex)
                {
                    c.IsCompliant = false;
                    c.IsNotApplicable = true;
                    c.CurrentValueText = "Error: " + ex.Message;
                }
                return;
            }

            try
            {
                RegistryKey root = c.Hive == RegistryHive.CurrentUser ? Registry.CurrentUser : Registry.LocalMachine;
                using (var key = root.OpenSubKey(c.SubKey, false))
                {
                    object raw = key != null ? key.GetValue(c.ValueName, null) : null;
                    if (raw == null)
                    {
                        if (c.PassWhenAbsent)
                        {
                            // Absence is the secure default for this
                            // control (recorded in its impact note);
                            // evidence says so instead of hiding it.
                            c.IsCompliant = true;
                            c.CurrentValueText = "(Not Set - default is compliant)";
                        }
                        else if (c.PassWhenNotEqual && c.CisId == "18.9.47.1" && !DefenderServicePresent())
                        {
                            // Absent policy + absent Defender is NOT a
                            // pass; there is no protection to verify.
                            c.IsCompliant = false;
                            c.IsNotApplicable = true;
                            c.CurrentValueText = "(Defender service not found - not assessed)";
                        }
                        else if (c.PassWhenNotEqual)
                        {
                            c.IsCompliant = true;
                            c.CurrentValueText = "(Not Set — Active)";
                        }
                        else
                        {
                            c.IsCompliant = false;
                            c.CurrentValueText = "(Not Configured)";
                        }
                        return;
                    }

                    int val = Convert.ToInt32(raw);
                    c.CurrentValueText = ValueText(c, val);

                    if (c.PassWhenNotEqual)
                    {
                        c.IsCompliant = (val != 1);
                    }
                    else if (c.PassWhenLessOrEqual)
                    {
                        c.IsCompliant = (val > 0 && val <= c.CompliantValue);
                    }
                    else
                    {
                        c.IsCompliant = (val == c.CompliantValue);
                    }
                }
            }
            catch (Exception ex)
            {
                c.IsCompliant = false;
                c.IsNotApplicable = true;
                c.CurrentValueText = "Error: " + ex.Message;
            }
        }

        // Evidence text for a probed DWORD: the number always, plus
        // its plain-language label when the control records one.
        static string ValueText(CisControl c, int val)
        {
            string label;
            if (c.ValueLabels != null && c.ValueLabels.TryGetValue(val, out label)
                && !string.IsNullOrEmpty(label))
                return val.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " (" + label + ")";
            return val.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // Read-only: built-in Guest account (RID 501, whatever it was
        // renamed to) must be disabled. Account not found or WMI
        // failure is N/A (not assessed), never a PASS.
        static void ProbeGuestAccount(CisControl c)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT Name, SID, Disabled FROM Win32_UserAccount WHERE LocalAccount = True"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject account in results)
                    {
                        using (account)
                        {
                            string sid = Convert.ToString(account["SID"]);
                            if (string.IsNullOrEmpty(sid)
                                || !sid.EndsWith("-501", StringComparison.OrdinalIgnoreCase))
                                continue;
                            string name = Convert.ToString(account["Name"]);
                            bool disabled = Convert.ToBoolean(account["Disabled"]);
                            c.IsCompliant = disabled;
                            c.CurrentValueText = (string.IsNullOrEmpty(name) ? "Guest" : name)
                                + " (" + sid + "): " + (disabled ? "Disabled" : "Enabled");
                            return;
                        }
                    }
                }
                c.IsCompliant = false;
                c.IsNotApplicable = true;
                c.CurrentValueText = "(Guest account SID *-501 not found - not assessed)";
            }
            catch (Exception ex)
            {
                c.IsCompliant = false;
                c.IsNotApplicable = true;
                c.CurrentValueText = "Error: " + ex.Message;
            }
        }

        // Read-only: Credential Guard (security service 1) must be
        // running under virtualization-based security. No DeviceGuard
        // instance (unsupported edition/hardware) or WMI failure is
        // N/A, never a PASS. Evidence shows the raw VBS status and
        // configured/running service lists exactly as WMI reports.
        static void ProbeCredentialGuard(CisControl c)
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    @"root\Microsoft\Windows\DeviceGuard",
                    "SELECT VirtualizationBasedSecurityStatus, SecurityServicesConfigured, " +
                    "SecurityServicesRunning FROM Win32_DeviceGuard"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject deviceGuard in results)
                    {
                        using (deviceGuard)
                        {
                            int vbs = Convert.ToInt32(
                                deviceGuard["VirtualizationBasedSecurityStatus"]);
                            int[] configured = ToIntArray(
                                deviceGuard["SecurityServicesConfigured"]);
                            int[] running = ToIntArray(
                                deviceGuard["SecurityServicesRunning"]);
                            bool credentialGuardRunning = Array.IndexOf(running, 1) >= 0;
                            c.IsCompliant = credentialGuardRunning;
                            c.CurrentValueText =
                                "VBS status " + vbs + " (" + VbsStatusText(vbs) + ")" +
                                "; configured [" + JoinInts(configured) + "]" +
                                "; running [" + JoinInts(running) + "]" +
                                "; Credential Guard (1) " +
                                (credentialGuardRunning ? "running" : "not running");
                            return;
                        }
                    }
                }
                c.IsCompliant = false;
                c.IsNotApplicable = true;
                c.CurrentValueText = "(Win32_DeviceGuard returned no instance - not assessed)";
            }
            catch (Exception ex)
            {
                c.IsCompliant = false;
                c.IsNotApplicable = true;
                c.CurrentValueText = "Error: " + ex.Message;
            }
        }

        static string VbsStatusText(int vbs)
        {
            if (vbs == 2) return "running";
            if (vbs == 1) return "enabled, not running";
            if (vbs == 0) return "off";
            return "unknown";
        }

        static int[] ToIntArray(object raw)
        {
            Array array = raw as Array;
            if (array == null) return new int[0];
            int[] values = new int[array.Length];
            for (int i = 0; i < array.Length; i++)
                values[i] = Convert.ToInt32(array.GetValue(i));
            return values;
        }

        static string JoinInts(int[] values)
        {
            if (values == null || values.Length == 0) return "none";
            string[] parts = new string[values.Length];
            for (int i = 0; i < values.Length; i++)
                parts[i] = values[i].ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
            return string.Join(", ", parts);
        }

        static bool DefenderServicePresent()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\WinDefend", false))
                    return key != null;
            }
            catch { return false; }
        }

        internal static bool ApplyControl(CisControl c, out string error)
        {
            error = string.Empty;
            if (c != null && c.ExcludedByProfile)
            {
                error = "This control is not counted in the selected scoring profile; " +
                    "switch the CIS Benchmark scoring profile to apply it.";
                return false;
            }
            if (c != null && c.IsReadOnly)
            {
                // Status-only check: changing accounts or
                // virtualization-based security is deliberately not
                // automated here; the item's remediation guidance is
                // the supported path.
                error = "This is a read-only status check; the app does not change it. " +
                    "See the remediation guidance for this item.";
                return false;
            }
            try
            {
                if (c.IsService)
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + c.ServiceName, true))
                    {
                        if (key == null)
                        {
                            error = "Service '" + c.ServiceName + "' is not installed; nothing was applied.";
                            return false;
                        }
                        key.SetValue("Start", 4, RegistryValueKind.DWord);
                        object verify = key.GetValue("Start");
                        if (verify == null || Convert.ToInt32(verify) != 4)
                        {
                            error = "Service '" + c.ServiceName + "' Start value did not verify as Disabled (4).";
                            return false;
                        }
                    }
                    try
                    {
                        using (var sc = new ServiceController(c.ServiceName))
                        {
                            if (sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending)
                            {
                                sc.Stop();
                                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(5));
                            }
                        }
                    }
                    catch { }
                    return true;
                }

                RegistryKey root = c.Hive == RegistryHive.CurrentUser ? Registry.CurrentUser : Registry.LocalMachine;
                using (var key = root.CreateSubKey(c.SubKey))
                {
                    key.SetValue(c.ValueName, c.CompliantValue, RegistryValueKind.DWord);
                    object verify = key.GetValue(c.ValueName);
                    if (verify == null || Convert.ToInt32(verify) != c.CompliantValue)
                    {
                        error = "Registry value did not verify after write (policy may override it).";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Logger.LogError("CisBenchmarkHelper.ApplyControl", ex.Message, ex.StackTrace);
                return false;
            }
        }

        internal static bool RestoreControlDefault(CisControl c, out string error)
        {
            error = string.Empty;
            if (c != null && c.ExcludedByProfile)
            {
                error = "This control is not counted in the selected scoring profile; " +
                    "switch the CIS Benchmark scoring profile to restore it from this tab.";
                return false;
            }
            if (c != null && c.IsReadOnly)
            {
                // Never "restore" a status check: that would mean
                // re-enabling the Guest account or turning off
                // Credential Guard, which global restore must not do.
                error = "This is a read-only status check; there is nothing to restore. " +
                    "See the remediation guidance for this item.";
                return false;
            }
            try
            {
                if (c.IsService)
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + c.ServiceName, true))
                    {
                        if (key == null)
                        {
                            error = "Service '" + c.ServiceName + "' is not installed; nothing was restored.";
                            return false;
                        }
                        key.SetValue("Start", c.DefaultServiceStart, RegistryValueKind.DWord);
                    }
                    return true;
                }

                RegistryKey root = c.Hive == RegistryHive.CurrentUser ? Registry.CurrentUser : Registry.LocalMachine;
                using (var key = root.OpenSubKey(c.SubKey, true))
                {
                    if (key == null) return true;
                    if (c.DeleteOnDefault)
                    {
                        key.DeleteValue(c.ValueName, false);
                    }
                    else
                    {
                        key.SetValue(c.ValueName, c.DefaultValue, RegistryValueKind.DWord);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Logger.LogError("CisBenchmarkHelper.RestoreControlDefault", ex.Message, ex.StackTrace);
                return false;
            }
        }


        // ===== Batch 2 (v1.0.3) Detailed CIS checklist metadata =====
        // Honesty rules (see README/CHECKPOINT): the 31 controls below are
        // the subset this app probes; this is NOT the full CIS
        // Microsoft Windows 11 Benchmark, and the Windows 10 scoring
        // profile (30 counted controls) is NOT the full CIS Microsoft
        // Windows 10 Benchmark either. Level (L1/L2) is the profile
        // recorded in the existing app data. Per CIS (cisecurity.org
        // Benchmarks FAQ), Level 1 is the base profile that can be applied
        // fairly promptly without extensive impact, and Level 2 is
        // "defense in depth" for security-paramount environments and can
        // have an adverse effect if applied without due care; CIS also
        // recommends testing in a test environment first. The existing
        // data records NO scored/not-scored flag and no pinned Benchmark
        // version, so scored status is shown as not recorded and every
        // applicable item is weighted equally (see ScoreMethodology).
        // No CIS IDs are invented here: the catalog is keyed by the
        // CisId values in GetCatalogControls(). Expansion-group IDs
        // follow the section numbering used in recent CIS Windows 11
        // Benchmark editions (2.3.x security options are stable across
        // editions; 18.4.8 / 18.9.5.5 / 18.10.57.3.9.4 as numbered
        // there); numbering can shift between editions, so an ID is a
        // locator for the setting, not a compliance claim.

        internal const string ScoreMethodology =
            "Score = PASS / applicable items x 100. Applicable = probed PASS or FAIL in the selected scoring profile; " +
            "N/A items (service not installed, probe error, or not counted in the selected profile) are excluded from the denominator, never counted as PASS. " +
            "Every applicable item has equal weight (100 / applicable count) because the app data records no CIS scored/not-scored flag or per-item weight. " +
            "This is an app score over the probed subset only, not a full CIS Benchmark score or compliance claim.";

        // Profile-specific methodology line for the CIS tab header and
        // hover text. Counts are computed from the real catalog, so
        // the text can never claim more controls than the app probes.
        // Single-language display (owner rule 2026-12-19): every CIS
        // description follows the app language only - EN or VN, never
        // both side by side. Stored/catalog values (RiskLevel, Level,
        // Category, Title, ImpactComment) stay canonical English data;
        // the *Text helpers below localize them for display only.
        internal const string ScoreMethodologyVn =
            "Điểm = PASS / số mục áp dụng được x 100. Áp dụng được = mục PASS hoặc FAIL được kiểm tra trong hồ sơ chấm điểm đã chọn; " +
            "mục N/A (dịch vụ không cài, lỗi kiểm tra, hoặc không tính trong hồ sơ đã chọn) bị loại khỏi mẫu số, không bao giờ tính là PASS. " +
            "Mỗi mục áp dụng được có trọng số bằng nhau (100 / số mục áp dụng được) vì dữ liệu ứng dụng không ghi cờ scored/not-scored hay trọng số riêng của CIS. " +
            "Đây là điểm của ứng dụng trên tập con được kiểm tra, không phải điểm hay tuyên bố tuân thủ toàn bộ CIS Benchmark.";

        internal static string ScoreMethodologyFor(List<CisControl> controls, CisScoringProfile profile)
        {
            return ScoreMethodologyFor(controls, profile, false);
        }

        internal static string ScoreMethodologyFor(List<CisControl> controls, CisScoringProfile profile, bool vn)
        {
            int catalog = controls == null ? 0 : controls.Count;
            int counted = CountForProfile(controls, profile);
            int notCounted = catalog - counted;
            if (vn)
            {
                string textVn = "Hồ sơ " + ProfileName(profile) + ": tính " + counted + " trong " + catalog +
                    " mục trong danh mục";
                if (notCounted > 0)
                    textVn += ", " + notCounted + " mục không tính trong hồ sơ này (hiển thị N/A, loại khỏi điểm)";
                textVn += ". " + ScoreMethodologyVn;
                if (profile == CisScoringProfile.Windows10)
                    textVn += " Mã CIS hiển thị như dữ liệu ứng dụng đã ghi; cách đánh số trong Benchmark Windows 10 chính thức có thể khác.";
                return textVn;
            }
            string text = ProfileName(profile) + " profile: " + counted + " of " + catalog +
                " catalog controls counted";
            if (notCounted > 0)
                text += ", " + notCounted + " not counted in this profile (shown as N/A, excluded from the score)";
            text += ". " + ScoreMethodology;
            if (profile == CisScoringProfile.Windows10)
                text += " CIS IDs are shown as recorded in the app data; numbering in the official Windows 10 Benchmark may differ.";
            return text;
        }

        internal static string ProfileApplicabilityText(CisControl c, CisScoringProfile profile)
        {
            return ProfileApplicabilityText(c, profile, false);
        }

        internal static string ProfileApplicabilityText(CisControl c, CisScoringProfile profile, bool vn)
        {
            if (c == null) return string.Empty;
            if (!c.AppliesTo(profile))
                return vn
                    ? "Không tính trong hồ sơ " + ProfileName(profile) +
                      " (loại khỏi điểm, không bao giờ tính là PASS)."
                    : "Not counted in the " + ProfileName(profile) +
                      " profile (excluded from the score, never counted as PASS).";
            return vn
                ? "Được tính trong hồ sơ " + ProfileName(profile) + "."
                : "Counted in the " + ProfileName(profile) + " profile.";
        }

        internal static string RiskText(CisControl c, bool vn)
        {
            if (c == null || string.IsNullOrEmpty(c.RiskLevel)) return "-";
            if (!vn) return c.RiskLevel;
            if (c.RiskLevel == "High") return "Cao";
            if (c.RiskLevel == "Medium") return "Trung bình";
            if (c.RiskLevel == "Low") return "Thấp";
            return c.RiskLevel;
        }

        internal static string CategoryText(CisControl c, bool vn)
        {
            if (c == null || string.IsNullOrEmpty(c.Category)) return "-";
            if (!vn) return c.Category;
            switch (c.Category)
            {
                case "Interactive Logon": return "Đăng nhập tương tác";
                case "Network Access": return "Truy cập mạng";
                case "Network Security": return "Bảo mật mạng";
                case "User Account Control": return "Kiểm soát tài khoản người dùng";
                case "System Services": return "Dịch vụ hệ thống";
                case "Windows Firewall": return "Tường lửa Windows";
                case "AutoPlay Policies": return "Chính sách AutoPlay";
                case "Network Hardening": return "Tăng cường bảo mật mạng";
                case "Privacy & Telemetry": return "Quyền riêng tư & dữ liệu chẩn đoán";
                case "Microsoft Defender": return "Microsoft Defender";
                case "Remote Access": return "Truy cập từ xa";
                case "Audit & Logging": return "Kiểm toán & ghi nhật ký";
                case "AI & Privacy": return "AI & quyền riêng tư";
                case "Account Policies": return "Chính sách tài khoản";
                case "Credential Protection": return "Bảo vệ thông tin đăng nhập";
                default: return c.Category;
            }
        }

        internal static string TitleText(CisControl c, bool vn)
        {
            if (c == null) return string.Empty;
            if (!vn) return c.Title ?? string.Empty;
            CisCheckDetail detail = GetDetail(c);
            return string.IsNullOrEmpty(detail.TitleVn) ? (c.Title ?? string.Empty) : detail.TitleVn;
        }

        internal static string ImpactText(CisControl c, bool vn)
        {
            if (c == null) return string.Empty;
            if (!vn) return c.ImpactComment ?? string.Empty;
            CisCheckDetail detail = GetDetail(c);
            return string.IsNullOrEmpty(detail.ImpactVn)
                ? (c.ImpactComment ?? string.Empty) : detail.ImpactVn;
        }

        internal sealed class CisCheckDetail {
            public string MeaningEn { get; set; }
            public string MeaningVn { get; set; }
            public string BreakRiskEn { get; set; }
            public string BreakRiskVn { get; set; }
            public string TitleVn { get; set; }
            public string ImpactVn { get; set; }
            // How to fix a FAIL, recorded for the expansion group
            // (including the manual path for read-only status checks).
            // Null for the original controls, whose apply/restore
            // guidance already covers remediation.
            public string RemediationEn { get; set; }
            public string RemediationVn { get; set; }

            public string Meaning(bool vn) { return vn ? MeaningVn : MeaningEn; }
            public string BreakRisk(bool vn) { return vn ? BreakRiskVn : BreakRiskEn; }
            public string Remediation(bool vn) { return vn ? RemediationVn : RemediationEn; }
        }

        internal sealed class CisScore {
            public int Total { get; set; }
            public int Applicable { get; set; }
            public int Pass { get; set; }
            public int Fail { get; set; }
            public int NotApplicable { get; set; }
            // Subset of NotApplicable excluded only because the
            // selected scoring profile does not count the control.
            public int ExcludedByProfile { get; set; }
            public int Percent { get; set; }
            public double PerItemWeightPercent { get; set; }
            public int Level1Pass { get; set; }
            public int Level1Applicable { get; set; }
            public int Level2Pass { get; set; }
            public int Level2Applicable { get; set; }
        }

        internal static CisScore ComputeScore(List<CisControl> controls)
        {
            CisScore score = new CisScore();
            if (controls == null) return score;
            score.Total = controls.Count;
            foreach (CisControl c in controls)
            {
                if (c.IsNotApplicable)
                {
                    score.NotApplicable++;
                    if (c.ExcludedByProfile) score.ExcludedByProfile++;
                    continue;
                }
                score.Applicable++;
                if (c.IsCompliant) score.Pass++; else score.Fail++;
                if (c.Level == "L1")
                {
                    score.Level1Applicable++;
                    if (c.IsCompliant) score.Level1Pass++;
                }
                else if (c.Level == "L2")
                {
                    score.Level2Applicable++;
                    if (c.IsCompliant) score.Level2Pass++;
                }
            }
            score.Percent = score.Applicable > 0
                ? (int)Math.Round(score.Pass * 100.0 / score.Applicable) : 0;
            score.PerItemWeightPercent = score.Applicable > 0
                ? 100.0 / score.Applicable : 0;
            return score;
        }

        internal static string ExpectedValueText(CisControl c)
        {
            return ExpectedValueText(c, false);
        }

        internal static string ExpectedValueText(CisControl c, bool vn)
        {
            if (c == null) return "-";
            if (c.IsReadOnly)
            {
                string expected = vn ? c.ExpectedTextVn : c.ExpectedTextEn;
                return string.IsNullOrEmpty(expected) ? "-" : expected;
            }
            if (c.IsService) return vn ? "Đã tắt (4)" : "Disabled (4)";
            if (c.PassWhenNotEqual) return vn ? "Khác 1 (0 hoặc chưa đặt)" : "Not 1 (0 or not set)";
            if (c.PassWhenLessOrEqual) return (vn ? "1 đến " : "1 to ") + c.CompliantValue;
            if (c.PassWhenAbsent)
                return ValueText(c, c.CompliantValue) + (vn ? " hoặc chưa đặt" : " or not set");
            return ValueText(c, c.CompliantValue);
        }

        internal static string ProfileText(CisControl c)
        {
            return ProfileText(c, false);
        }

        internal static string ProfileText(CisControl c, bool vn)
        {
            if (c == null || string.IsNullOrEmpty(c.Level))
                return vn ? "Chưa phân loại trong dữ liệu hiện tại"
                          : "Unclassified in current data";
            if (c.Level == "L1") return vn ? "Cấp 1 (L1) - hồ sơ cơ bản"
                                           : "Level 1 (L1) - base profile";
            if (c.Level == "L2") return vn ? "Cấp 2 (L2) - phòng thủ theo chiều sâu"
                                           : "Level 2 (L2) - defense in depth";
            return c.Level + (vn ? " (như dữ liệu hiện tại đã ghi)"
                                 : " (as recorded in current data)");
        }

        // Risky = needs individual confirmation, never bulk-applied.
        internal static bool IsRisky(CisControl c)
        {
            return c != null && (c.Level == "L2" || c.RiskLevel == "Medium"
                || c.RiskLevel == "High" || c.IsReadOnly);
        }

        // Bulk apply is limited to the distinguishable safe subset:
        // Level 1 + Low risk. Everything else is per-item only.
        internal static bool IsSafeForBulk(CisControl c)
        {
            return c != null && !c.ExcludedByProfile && !c.IsNotApplicable
                && !c.IsReadOnly
                && c.Level == "L1" && c.RiskLevel == "Low";
        }

        static CisCheckDetail Detail(string meaningEn, string meaningVn, string breakEn, string breakVn)
        {
            return Detail(meaningEn, meaningVn, breakEn, breakVn, null, null);
        }

        static CisCheckDetail Detail(string meaningEn, string meaningVn, string breakEn, string breakVn,
            string titleVn, string impactVn)
        {
            return new CisCheckDetail
            {
                MeaningEn = meaningEn, MeaningVn = meaningVn,
                BreakRiskEn = breakEn, BreakRiskVn = breakVn,
                TitleVn = titleVn, ImpactVn = impactVn
            };
        }

        // Expansion-group detail with explicit remediation guidance.
        static CisCheckDetail DetailR(string meaningEn, string meaningVn, string breakEn, string breakVn,
            string remediationEn, string remediationVn)
        {
            return new CisCheckDetail
            {
                MeaningEn = meaningEn, MeaningVn = meaningVn,
                BreakRiskEn = breakEn, BreakRiskVn = breakVn,
                RemediationEn = remediationEn, RemediationVn = remediationVn
            };
        }

        static readonly Dictionary<string, CisCheckDetail> DetailCatalog =
            new Dictionary<string, CisCheckDetail>
        {
            { "2.3.7.4", Detail(
                "Windows locks the screen by itself after at most 15 minutes without keyboard/mouse use, so a walked-away PC does not stay open.",
                "Windows tự khóa màn hình sau tối đa 15 phút không dùng bàn phím/chuột, để máy bỏ trống không bị mở sẵn.",
                "Low break risk: presentations, dashboards or kiosk screens will lock and need PIN/password again. Skip or lengthen only for true kiosk/display machines.",
                "Rủi ro thấp: máy trình chiếu/bảng điều khiển/kiosk sẽ bị khóa và phải nhập lại PIN/mật khẩu. Chỉ bỏ qua với máy kiosk/màn hình hiển thị thật sự.") },
            { "2.3.10.2", Detail(
                "People who have not signed in cannot list this PC's local accounts over the network, which makes guessing usernames harder.",
                "Người chưa đăng nhập không thể liệt kê tài khoản cục bộ của máy qua mạng, giúp khó đoán tên đăng nhập hơn.",
                "Very low break risk for normal apps and file sharing with signed-in users.",
                "Rủi ro rất thấp với ứng dụng và chia sẻ file cho người đã đăng nhập.") },
            { "2.3.10.3", Detail(
                "Unauthenticated network users cannot enumerate shared folders and accounts on this PC.",
                "Người dùng mạng chưa xác thực không thể liệt kê thư mục chia sẻ và tài khoản trên máy này.",
                "Very old NAS boxes or scanners that browse shares anonymously (without a username/password) may stop seeing the shares.",
                "NAS/máy scan rất cũ duyệt chia sẻ ẩn danh (không tên/mật khẩu) có thể không thấy chia sẻ nữa.") },
            { "2.3.11.7", Detail(
                "Windows only sends the stronger NTLMv2 sign-in response and refuses the old LM/NTLMv1 responses that are easier to crack or relay.",
                "Windows chỉ gửi phản hồi đăng nhập NTLMv2 mạnh hơn và từ chối LM/NTLMv1 cũ dễ bị bẻ khóa/chuyển tiếp hơn.",
                "MEDIUM: very old Samba/NAS devices, legacy printers or old apps that only speak NTLMv1 will fail to connect. Test file/print access to old devices first; restore this one item if they break.",
                "TRUNG BÌNH: Samba/NAS rất cũ, máy in cũ hoặc ứng dụng cũ chỉ dùng NTLMv1 sẽ không kết nối được. Hãy thử truy cập file/in tới thiết bị cũ trước; nếu hỏng thì khôi phục riêng mục này.") },
            { "2.3.17.1", Detail(
                "User Account Control stays on: admin actions ask for approval, so malware cannot silently gain full control.",
                "User Account Control vẫn bật: thao tác quản trị phải xin phê duyệt, để mã độc không âm thầm chiếm quyền toàn bộ.",
                "Low break risk: users see UAC prompts (that is the protection working). Changing this setting needs a reboot to take full effect.",
                "Rủi ro thấp: người dùng thấy hộp thoại UAC (đó là bảo vệ đang hoạt động). Đổi mục này cần khởi động lại để có hiệu lực đầy đủ.") },
            { "5.2", Detail(
                "The Remote Registry service is disabled, so other computers cannot read or change this PC's registry remotely.",
                "Dịch vụ Remote Registry bị tắt, để máy khác không đọc/sửa registry của máy này từ xa được.",
                "Low break risk on workstations. Some enterprise asset scanners / remote admin tools use Remote Registry; if IT's scanner stops reporting this PC, restore this item.",
                "Rủi ro thấp trên máy trạm. Một số công cụ quét tài sản/quản trị từ xa dùng Remote Registry; nếu máy không còn báo cáo về hệ thống IT, hãy khôi phục mục này.") },
            { "5.1", Detail(
                "The Print Spooler service is disabled, removing a historically attacked printing service from machines that never print.",
                "Dịch vụ Print Spooler bị tắt, loại bỏ dịch vụ in ấn từng bị tấn công nhiều trên máy không bao giờ in.",
                "HIGH - BLIND-TICK WARNING: this disables ALL printing (USB, network, Print to PDF). Only apply on machines that truly never print. Never bulk-apply; restore this item to get printing back.",
                "CAO - CẢNH BÁO TICK MÙ: mục này tắt TOÀN BỘ in ấn (USB, mạng, Print to PDF). Chỉ áp dụng cho máy thật sự không bao giờ in. Không bao giờ áp dụng hàng loạt; khôi phục mục này để in lại.") },
            { "9.1.1", Detail(
                "Windows Firewall is on for the Domain (corporate network) profile, blocking unsolicited inbound connections.",
                "Windows Firewall bật cho hồ sơ Domain (mạng công ty), chặn kết nối đến không được yêu cầu.",
                "Low break risk unless a managed third-party firewall replaces Windows Firewall; then coordinate with IT instead of stacking both.",
                "Rủi ro thấp trừ khi đã có tường lửa bên thứ ba thay thế; khi đó hãy phối hợp với IT thay vì bật cả hai.") },
            { "9.2.1", Detail(
                "Windows Firewall is on for the Private (home/office) profile.",
                "Windows Firewall bật cho hồ sơ Private (nhà/văn phòng).",
                "Low break risk; an app that must accept inbound connections may need a specific firewall allow rule rather than turning the firewall off.",
                "Rủi ro thấp; ứng dụng cần nhận kết nối đến có thể cần luật cho phép riêng thay vì tắt tường lửa.") },
            { "9.3.1", Detail(
                "Windows Firewall is on for the Public profile (coffee-shop, airport, guest Wi-Fi), where inbound attacks are most likely.",
                "Windows Firewall bật cho hồ sơ Public (quán cà phê, sân bay, Wi-Fi khách), nơi dễ bị tấn công từ bên ngoài nhất.",
                "Low break risk; file/printer sharing to nearby devices on public networks will stay blocked, which is intended.",
                "Rủi ro thấp; chia sẻ file/máy in cho thiết bị gần trên mạng công cộng sẽ bị chặn, đúng như thiết kế.") },
            { "18.4.1", Detail(
                "USB sticks and discs do not auto-run programs when plugged in; you open them manually in File Explorer.",
                "USB và đĩa không tự chạy chương trình khi cắm vào; bạn tự mở bằng File Explorer.",
                "Very low break risk: installer USBs/discs no longer start by themselves - open them and run setup manually.",
                "Rủi ro rất thấp: USB/đĩa cài đặt không tự khởi động nữa - hãy tự mở và chạy setup.") },
            { "18.5.4.1", Detail(
                "LLMNR name lookups are off, closing a spoofing trick (Responder) used to steal sign-in hashes on office LANs. Normal DNS still works.",
                "Tra cứu tên LLMNR bị tắt, đóng một mẹo giả mạo (Responder) dùng để đánh cắp hash đăng nhập trên LAN văn phòng. DNS bình thường vẫn hoạt động.",
                "Low break risk on DNS-backed networks. Devices reached only by a bare name without DNS (rare home setups) may need their IP address instead.",
                "Rủi ro thấp trên mạng có DNS. Thiết bị chỉ gọi bằng tên trần không qua DNS (hiếm) có thể phải dùng địa chỉ IP.") },
            { "18.9.4.1", Detail(
                "The old SMBv1 file-sharing server protocol is off, closing the EternalBlue/WannaCry class of holes. Modern SMB2/3 sharing is unaffected.",
                "Giao thức chia sẻ file SMBv1 cũ bị tắt, đóng lỗ hổng kiểu EternalBlue/WannaCry. Chia sẻ SMB2/3 hiện đại không bị ảnh hưởng.",
                "MEDIUM: very old devices that only speak SMBv1 (XP/2003-era shares, some old multifunction scanners saving to a share) will not connect. Test scan-to-folder and old NAS access first; restore this item if they break.",
                "TRUNG BÌNH: thiết bị rất cũ chỉ dùng SMBv1 (chia sẻ thời XP/2003, một số máy scan đa năng cũ lưu vào thư mục chia sẻ) sẽ không kết nối được. Hãy thử scan-to-folder và NAS cũ trước; nếu hỏng thì khôi phục mục này.") },
            { "18.9.16.1", Detail(
                "Windows diagnostic telemetry is restricted to the minimum level, so less usage/diagnostic data leaves the PC.",
                "Dữ liệu chẩn đoán (telemetry) của Windows bị giới hạn ở mức tối thiểu, để ít dữ liệu sử dụng/chẩn đoán rời khỏi máy hơn.",
                "Low break risk: Windows Insider preview builds need telemetry; some Microsoft support diagnostics may ask for more data temporarily.",
                "Rủi ro thấp: bản xem trước Windows Insider cần telemetry; hỗ trợ Microsoft đôi khi cần thêm dữ liệu chẩn đoán tạm thời.") },
            { "18.9.47.1", Detail(
                "Policy does not disable Microsoft Defender real-time antivirus protection, so files are scanned as they are opened/downloaded.",
                "Chính sách không tắt bảo vệ thời gian thực của Microsoft Defender, để file được quét khi mở/tải xuống.",
                "Low break risk. If a managed third-party antivirus is the real protection, Defender normally steps aside by itself; do not force this on top of it without IT guidance.",
                "Rủi ro thấp. Nếu đã có antivirus bên thứ ba là bảo vệ chính, Defender thường tự nhường; đừng ép mục này khi chưa có hướng dẫn IT.") },
            { "18.9.47.5", Detail(
                "Defender also blocks potentially unwanted applications: adware, bundled installers and coin miners.",
                "Defender còn chặn ứng dụng không mong muốn: adware, trình cài đặt kèm và đào coin.",
                "Low break risk: a borderline free tool may be blocked; check Defender protection history before assuming the download is broken.",
                "Rủi ro thấp: một công cụ miễn phí ở ranh giới có thể bị chặn; hãy xem lịch sử bảo vệ Defender trước khi nghi file tải hỏng.") },
            { "18.10.56.1", Detail(
                "Legacy Windows Remote Assistance invitations are disabled, so nobody can be invited in through that old channel.",
                "Lời mời Windows Remote Assistance cũ bị tắt, để không ai được mời vào qua kênh cũ đó.",
                "MEDIUM for helpdesk workflow: this does NOT disable RDP, Quick Assist, TeamViewer or AnyDesk, but anyone still using old Remote Assistance invitations must switch tools.",
                "TRUNG BÌNH với quy trình helpdesk: mục này KHÔNG tắt RDP, Quick Assist, TeamViewer hay AnyDesk, nhưng ai còn dùng lời mời Remote Assistance cũ phải đổi công cụ.") },
            { "18.10.75.1", Detail(
                "PowerShell script-block logging records what scripts actually ran (even decoded ones) in Event Viewer for incident investigation.",
                "Ghi nhật ký script-block của PowerShell ghi lại script thực sự đã chạy (kể cả đã giải mã) trong Event Viewer để điều tra sự cố.",
                "Low break risk: small extra disk/CPU use, and logs can contain sensitive script content - treat event logs as sensitive.",
                "Rủi ro thấp: tốn thêm ít đĩa/CPU, và nhật ký có thể chứa nội dung script nhạy cảm - hãy coi nhật ký sự kiện là dữ liệu nhạy cảm.") },
            { "18.10.93.1", Detail(
                "The consumer Windows Copilot sidebar is turned off for the current user, reducing accidental pasting of company data into it.",
                "Thanh bên Windows Copilot bản tiêu dùng bị tắt cho người dùng hiện tại, giảm việc lỡ dán dữ liệu công ty vào đó.",
                "Low break risk: Copilot sidebar users lose it; this does not remove Microsoft 365 Copilot in Office apps. Applies per-user (HKCU). Counted in the Windows 11 profile only; not counted in the Windows 10 profile.",
                "Rủi ro thấp: người dùng thanh bên Copilot sẽ mất nó; mục này không gỡ Microsoft 365 Copilot trong ứng dụng Office. Áp dụng theo từng người dùng (HKCU). Chỉ tính trong hồ sơ Windows 11; không tính trong hồ sơ Windows 10.") },
            // Expansion group 1 details (meaning / break risk / remediation).
            { "2.3.1.3", DetailR(
                "The built-in Guest account (SID ending -501, even if renamed) is disabled, so nobody can sign in or reach shares as Guest. This is a read-only WMI status check; the app never changes accounts.",
                "Tài khoản Guest tích hợp (SID kết thúc -501, kể cả đã đổi tên) đang bị tắt, để không ai đăng nhập hoặc truy cập chia sẻ với tư cách Guest. Đây là kiểm tra trạng thái chỉ đọc qua WMI; ứng dụng không bao giờ thay đổi tài khoản.",
                "MEDIUM if you remediate blindly: a kiosk, training room or legacy share that deliberately relies on Guest access will stop working. Check who uses Guest first; normal signed-in users are unaffected.",
                "TRUNG BÌNH nếu khắc phục mù: kiosk, phòng đào tạo hoặc chia sẻ cũ cố ý dựa vào quyền Guest sẽ ngừng hoạt động. Hãy kiểm tra ai đang dùng Guest trước; người dùng đăng nhập bình thường không bị ảnh hưởng.",
                "Manual remediation (not automated here): disable Guest in Computer Management > Local Users and Groups > Users, or by Group Policy (Security Options > Accounts: Guest account status = Disabled). Then Re-Scan; the evidence shows the account name and SID found.",
                "Khắc phục thủ công (không tự động tại đây): tắt Guest trong Computer Management > Local Users and Groups > Users, hoặc bằng Group Policy (Security Options > Accounts: Guest account status = Disabled). Sau đó bấm Kiểm tra lại; bằng chứng hiển thị tên tài khoản và SID tìm thấy.") },
            { "2.3.2.1", DetailR(
                "Detailed audit subcategories (for example Logon, Account Management) are what Windows actually applies, instead of the old broad audit categories silently overriding them.",
                "Các tiểu mục kiểm toán chi tiết (ví dụ Logon, Account Management) là thứ Windows thực sự áp dụng, thay vì các danh mục kiểm toán rộng cũ âm thầm ghi đè chúng.",
                "MEDIUM in managed environments: if IT still deploys legacy category audit policy, forcing subcategories changes what gets logged and can create audit gaps or extra log volume. Coordinate with whoever owns audit policy first.",
                "TRUNG BÌNH trong môi trường có quản lý: nếu IT vẫn triển khai chính sách kiểm toán theo danh mục cũ, ép tiểu mục sẽ thay đổi nội dung được ghi và có thể tạo khoảng trống kiểm toán hoặc thêm dung lượng nhật ký. Hãy phối hợp với người phụ trách chính sách kiểm toán trước.",
                "Apply Item writes SCENoApplyLegacyAuditPolicy=1, or set Group Policy Security Options > Audit: Force audit policy subcategory settings = Enabled. Verify with auditpol /get /category:* after gpupdate/reboot.",
                "Áp dụng mục sẽ ghi SCENoApplyLegacyAuditPolicy=1, hoặc đặt Group Policy Security Options > Audit: Force audit policy subcategory settings = Enabled. Kiểm chứng bằng auditpol /get /category:* sau gpupdate/khởi động lại.") },
            { "2.3.7.1", DetailR(
                "The sign-in screen does not reveal the last user name, so someone at the keyboard cannot harvest a valid account name to attack.",
                "Màn hình đăng nhập không lộ tên người dùng gần nhất, để người ngồi trước bàn phím không thu thập được tên tài khoản hợp lệ để tấn công.",
                "Low break risk: users type their user name (or use Windows Hello PIN/biometrics) instead of clicking their name. Shared/kiosk PCs lose a small convenience.",
                "Rủi ro thấp: người dùng tự gõ tên đăng nhập (hoặc dùng Windows Hello PIN/sinh trắc) thay vì bấm vào tên của mình. Máy dùng chung/kiosk mất một tiện lợi nhỏ.",
                "Apply Item writes DontDisplayLastUserName=1 (safe L1/Low, may be bulk-applied), or set Group Policy Security Options > Interactive logon: Do not display last signed-in = Enabled. Takes effect at next sign-in screen.",
                "Áp dụng mục sẽ ghi DontDisplayLastUserName=1 (L1/rủi ro thấp an toàn, có thể áp dụng hàng loạt), hoặc đặt Group Policy Security Options > Interactive logon: Do not display last signed-in = Enabled. Có hiệu lực ở màn hình đăng nhập tiếp theo.") },
            { "2.3.8.1", DetailR(
                "When this PC connects to file shares, it requires SMB packet signing, so traffic cannot be tampered with or relayed to another server.",
                "Khi máy này kết nối tới chia sẻ file, nó yêu cầu ký gói SMB, để lưu lượng không bị sửa đổi hoặc chuyển tiếp sang máy chủ khác.",
                "MEDIUM: old NAS boxes, Samba servers or multifunction printers that cannot sign SMB will fail to connect from this PC. Test every mapped drive and scan-to-folder target first; restore this one item if they break.",
                "TRUNG BÌNH: NAS cũ, máy chủ Samba hoặc máy in đa năng không ký được SMB sẽ không kết nối được từ máy này. Hãy thử mọi ổ đĩa mạng và đích scan-to-folder trước; nếu hỏng thì khôi phục riêng mục này.",
                "Apply Item (individual confirmation) writes LanmanWorkstation RequireSecuritySignature=1, or set Group Policy Security Options > Microsoft network client: Digitally sign communications (always) = Enabled. Reconnect shares and re-test; a reboot may be needed.",
                "Áp dụng mục (xác nhận riêng) sẽ ghi LanmanWorkstation RequireSecuritySignature=1, hoặc đặt Group Policy Security Options > Microsoft network client: Digitally sign communications (always) = Enabled. Kết nối lại chia sẻ và thử lại; có thể cần khởi động lại.") },
            { "2.3.9.2", DetailR(
                "When other devices connect to shares on this PC, SMB packet signing is required, so sessions cannot be hijacked or tampered with.",
                "Khi thiết bị khác kết nối tới chia sẻ trên máy này, ký gói SMB là bắt buộc, để phiên không bị chiếm hoặc sửa đổi.",
                "MEDIUM: old clients/scanners that cannot sign SMB cannot connect to this PC's shares, and signing adds slight CPU overhead on busy file sharing. Test inbound share access first; restore this one item if it breaks.",
                "TRUNG BÌNH: máy khách/máy scan cũ không ký được SMB sẽ không kết nối được tới chia sẻ của máy này, và ký gói tốn thêm ít CPU khi chia sẻ file bận rộn. Hãy thử truy cập chia sẻ đến trước; nếu hỏng thì khôi phục riêng mục này.",
                "Apply Item (individual confirmation) writes LanManServer RequireSecuritySignature=1, or set Group Policy Security Options > Microsoft network server: Digitally sign communications (always) = Enabled. Re-test inbound shares; a reboot may be needed.",
                "Áp dụng mục (xác nhận riêng) sẽ ghi LanManServer RequireSecuritySignature=1, hoặc đặt Group Policy Security Options > Microsoft network server: Digitally sign communications (always) = Enabled. Thử lại chia sẻ đến; có thể cần khởi động lại.") },
            { "2.3.10.4", DetailR(
                "Windows does not keep domain/network passwords in Credential Manager for later network sign-ins, so stolen stored credentials cannot be replayed.",
                "Windows không giữ mật khẩu domain/mạng trong Credential Manager cho lần đăng nhập mạng sau, để thông tin đã lưu bị đánh cắp không bị phát lại.",
                "MEDIUM for convenience workflows: saved mapped-drive, NAS or printer credentials stop working and users are prompted every time. Warn users and check helpdesk scripts that rely on stored credentials first.",
                "TRUNG BÌNH với quy trình tiện lợi: thông tin đã lưu cho ổ đĩa mạng, NAS hoặc máy in sẽ ngừng hoạt động và người dùng bị hỏi mỗi lần. Hãy báo trước cho người dùng và kiểm tra script helpdesk dựa vào thông tin đã lưu.",
                "Apply Item (individual confirmation) writes DisableDomainCreds=1, or set Group Policy Security Options > Network access: Do not allow storage of passwords and credentials for network authentication = Enabled. Existing stored credentials should also be reviewed in Credential Manager.",
                "Áp dụng mục (xác nhận riêng) sẽ ghi DisableDomainCreds=1, hoặc đặt Group Policy Security Options > Network access: Do not allow storage of passwords and credentials for network authentication = Enabled. Cũng nên rà soát thông tin đã lưu hiện có trong Credential Manager.") },
            { "2.3.11.4", DetailR(
                "At the next password change, Windows does not store the weak LAN Manager hash, which is fast to crack if the account database leaks.",
                "Ở lần đổi mật khẩu tiếp theo, Windows không lưu hash LAN Manager yếu, thứ rất nhanh bị bẻ khóa nếu cơ sở dữ liệu tài khoản bị lộ.",
                "Low break risk: this is already the modern Windows default. Only very old clients that require LM authentication would be affected, and only after a password change.",
                "Rủi ro thấp: đây đã là mặc định của Windows hiện đại. Chỉ máy khách rất cũ yêu cầu xác thực LM mới bị ảnh hưởng, và chỉ sau khi đổi mật khẩu.",
                "Apply Item writes NoLMHash=1 (safe L1/Low, may be bulk-applied), or set Group Policy Security Options > Network security: Do not store LAN Manager hash value on next password change = Enabled. It takes effect at the next password change.",
                "Áp dụng mục sẽ ghi NoLMHash=1 (L1/rủi ro thấp an toàn, có thể áp dụng hàng loạt), hoặc đặt Group Policy Security Options > Network security: Do not store LAN Manager hash value on next password change = Enabled. Có hiệu lực ở lần đổi mật khẩu tiếp theo.") },
            { "2.3.17.3", DetailR(
                "Every administrator elevation asks for consent on the secure desktop (the 'Always notify' UAC level), including elevations by Windows' own binaries.",
                "Mọi lần nâng quyền quản trị đều xin đồng ý trên màn hình bảo mật (mức UAC 'Always notify'), kể cả nâng quyền bởi chính chương trình của Windows.",
                "MEDIUM for workflow: noticeably more UAC prompts than the Windows default (5). Value 1 (type credentials on the secure desktop) is stricter but is not the recorded CIS value, so it shows FAIL here - do not 'fix' a deliberate value 1 without IT agreement.",
                "TRUNG BÌNH với quy trình làm việc: hộp thoại UAC nhiều hơn rõ rệt so với mặc định Windows (5). Giá trị 1 (gõ thông tin đăng nhập trên màn hình bảo mật) nghiêm ngặt hơn nhưng không phải giá trị CIS đã ghi, nên hiển thị KHÔNG ĐẠT tại đây - đừng 'sửa' một giá trị 1 có chủ ý khi chưa thống nhất với IT.",
                "Apply Item (individual confirmation) writes ConsentPromptBehaviorAdmin=2, or set Group Policy Security Options > User Account Control: Behavior of the elevation prompt for administrators = Prompt for consent on the secure desktop. Test your main admin tools afterwards.",
                "Áp dụng mục (xác nhận riêng) sẽ ghi ConsentPromptBehaviorAdmin=2, hoặc đặt Group Policy Security Options > User Account Control: Behavior of the elevation prompt for administrators = Prompt for consent on the secure desktop. Sau đó hãy thử các công cụ quản trị chính.") },
            { "2.3.17.8", DetailR(
                "UAC prompts appear on the dimmed secure desktop, a separate screen other programs cannot click, read or spoof.",
                "Hộp thoại UAC xuất hiện trên màn hình bảo mật bị làm mờ, một màn hình riêng mà chương trình khác không thể bấm, đọc hoặc giả mạo.",
                "Low break risk: this is already the Windows default; the screen dims briefly at each prompt. Remote-support tools may need the user to click the prompt themselves.",
                "Rủi ro thấp: đây đã là mặc định của Windows; màn hình mờ đi trong chốc lát ở mỗi hộp thoại. Công cụ hỗ trợ từ xa có thể cần người dùng tự bấm hộp thoại.",
                "Apply Item writes PromptOnSecureDesktop=1 (safe L1/Low, may be bulk-applied), or set Group Policy Security Options > User Account Control: Switch to the secure desktop when prompting for elevation = Enabled.",
                "Áp dụng mục sẽ ghi PromptOnSecureDesktop=1 (L1/rủi ro thấp an toàn, có thể áp dụng hàng loạt), hoặc đặt Group Policy Security Options > User Account Control: Switch to the secure desktop when prompting for elevation = Enabled.") },
            { "18.4.8", DetailR(
                "WDigest does not keep your plaintext logon password in memory (LSASS), where credential-theft tools look for it. Not set is the modern secure default and counts as PASS with that evidence shown.",
                "WDigest không giữ mật khẩu đăng nhập dạng rõ trong bộ nhớ (LSASS), nơi công cụ đánh cắp thông tin đăng nhập tìm kiếm. Chưa đặt là mặc định an toàn hiện đại và được tính ĐẠT với bằng chứng đó được hiển thị.",
                "Low break risk: rare old single-sign-on or digest-authentication apps that require WDigest will fail to sign in. Test legacy SSO after applying if you use it.",
                "Rủi ro thấp: ứng dụng đăng nhập một lần hoặc xác thực digest cũ hiếm hoi yêu cầu WDigest sẽ không đăng nhập được. Nếu có dùng SSO cũ, hãy thử lại sau khi áp dụng.",
                "Apply Item writes UseLogonCredential=0 (safe L1/Low, may be bulk-applied), or deploy the MS Security Guide 'WDigest Authentication' = Disabled policy. A reboot/sign-out is needed to clear already-cached credentials.",
                "Áp dụng mục sẽ ghi UseLogonCredential=0 (L1/rủi ro thấp an toàn, có thể áp dụng hàng loạt), hoặc triển khai chính sách MS Security Guide 'WDigest Authentication' = Disabled. Cần khởi động lại/đăng xuất để xóa thông tin đã lưu trong bộ nhớ.") },
            { "18.9.5.5", DetailR(
                "Credential Guard is actually running (not just configured): logon secrets are isolated in a virtualization-based container, so LSASS credential theft is much harder. Read-only WMI status; the app never enables it.",
                "Credential Guard thực sự đang chạy (không chỉ được cấu hình): bí mật đăng nhập được cô lập trong vùng chứa dựa trên ảo hóa, nên đánh cắp thông tin từ LSASS khó hơn nhiều. Trạng thái chỉ đọc qua WMI; ứng dụng không bao giờ bật nó.",
                "MEDIUM if you remediate blindly: Credential Guard needs supported edition/hardware (UEFI Secure Boot, virtualization) and a reboot, and can affect some drivers, smart-card or legacy authentication. Pilot on one machine first. On unsupported editions this may stay FAIL or N/A - that is reported honestly, not hidden.",
                "TRUNG BÌNH nếu khắc phục mù: Credential Guard cần phiên bản/phần cứng hỗ trợ (UEFI Secure Boot, ảo hóa) và khởi động lại, và có thể ảnh hưởng một số driver, thẻ thông minh hoặc xác thực cũ. Hãy thử trên một máy trước. Trên phiên bản không hỗ trợ, mục này có thể vẫn KHÔNG ĐẠT hoặc N/A - điều đó được báo trung thực, không che giấu.",
                "Manual remediation (not automated here): Group Policy/Intune Computer Configuration > Administrative Templates > System > Device Guard > Turn On Virtualization Based Security = Enabled with Credential Guard Configuration = Enabled with UEFI lock (or without lock per IT policy), then reboot and Re-Scan. Evidence shows VBS status and configured/running service lists (1 = Credential Guard).",
                "Khắc phục thủ công (không tự động tại đây): Group Policy/Intune Computer Configuration > Administrative Templates > System > Device Guard > Turn On Virtualization Based Security = Enabled với Credential Guard Configuration = Enabled with UEFI lock (hoặc không khóa theo chính sách IT), rồi khởi động lại và Kiểm tra lại. Bằng chứng hiển thị trạng thái VBS và danh sách dịch vụ đã cấu hình/đang chạy (1 = Credential Guard).") },
            { "18.10.57.3.9.4", DetailR(
                "Remote Desktop requires Network Level Authentication: users prove who they are before Windows creates a session, so unauthenticated attackers cannot reach the logon screen. This probes the policy value specifically.",
                "Remote Desktop yêu cầu Network Level Authentication: người dùng chứng minh danh tính trước khi Windows tạo phiên, để kẻ tấn công chưa xác thực không tới được màn hình đăng nhập. Mục này kiểm tra cụ thể giá trị chính sách.",
                "MEDIUM: very old RDP clients without NLA cannot connect. Also note the honest limit: a PC with NLA on only via the System Properties default, but no policy value set, shows FAIL here until the policy is set - that is the CIS policy check, not proof NLA is off.",
                "TRUNG BÌNH: máy khách RDP rất cũ không có NLA sẽ không kết nối được. Cũng lưu ý giới hạn trung thực: máy chỉ bật NLA qua mặc định System Properties mà chưa đặt giá trị chính sách sẽ hiển thị KHÔNG ĐẠT tại đây cho tới khi chính sách được đặt - đó là kiểm tra chính sách CIS, không phải bằng chứng NLA đang tắt.",
                "Apply Item (individual confirmation) writes the Terminal Services policy UserAuthentication=1, or set Group Policy Administrative Templates > Windows Components > Remote Desktop Services > Remote Desktop Session Host > Security > Require user authentication for remote connections by using Network Level Authentication = Enabled. Test RDP from your oldest client afterwards.",
                "Áp dụng mục (xác nhận riêng) sẽ ghi chính sách Terminal Services UserAuthentication=1, hoặc đặt Group Policy Administrative Templates > Windows Components > Remote Desktop Services > Remote Desktop Session Host > Security > Require user authentication for remote connections by using Network Level Authentication = Enabled. Sau đó hãy thử RDP từ máy khách cũ nhất.") },
        };

        // VN display title + impact note per control (single-language
        // rule: VN UI/report shows these, EN shows Title/ImpactComment;
        // canonical catalog data above is unchanged).
        static CisBenchmarkHelper()
        {
            SetVn("2.3.7.4", "Giới hạn khóa màn hình khi không dùng máy (<= 15 phút / 900 giây)",
                "Tự khóa màn hình sau 15 phút không hoạt động. An toàn cho mọi máy văn phòng; người dùng chỉ cần nhập lại PIN/mật khẩu.");
            SetVn("2.3.10.2", "Không cho phép liệt kê ẩn danh tài khoản SAM",
                "Chặn người dùng chưa xác thực liệt kê tài khoản/nhóm cục bộ qua SMB. Khuyên dùng trên mọi máy, không ảnh hưởng ứng dụng thông thường.");
            SetVn("2.3.10.3", "Không cho phép liệt kê ẩn danh tài khoản SAM & chia sẻ",
                "Ngăn người dùng mạng ẩn danh liệt kê thư mục chia sẻ. Có thể ảnh hưởng NAS/máy scan rất cũ dùng chia sẻ ẩn danh.");
            SetVn("2.3.11.7", "Mức xác thực LAN Manager: chỉ gửi NTLMv2 (từ chối LM & NTLM)",
                "Ép xác thực NTLMv2 mạnh (giá trị 5). LƯU Ý: thiết bị Samba/NAS rất cũ hoặc máy in cũ dùng NTLMv1 có thể không kết nối được.");
            SetVn("2.3.17.1", "UAC: chạy mọi quản trị viên ở chế độ phê duyệt",
                "Giữ User Account Control bật (EnableLUA=1) để mã độc không âm thầm nâng quyền. Cần khởi động lại nếu thay đổi.");
            SetVn("5.2", "Tắt dịch vụ Remote Registry (RemoteRegistry)",
                "Ngăn máy từ xa sửa Registry của máy này. An toàn cho máy trạm; chỉ tắt nếu công cụ quét tài sản của doanh nghiệp không dựa vào RemoteRegistry.");
            SetVn("5.1", "Tắt dịch vụ Print Spooler (Spooler)",
                "TÁC ĐỘNG CAO: loại bỏ bề mặt tấn công PrintNightmare, NHƯNG TẮT TOÀN BỘ IN ẤN (cục bộ, USB, mạng và Print-to-PDF). Chỉ bật trên máy không bao giờ in!");
            SetVn("9.1.1", "Tường lửa Windows Defender: bật hồ sơ Domain",
                "Đảm bảo Tường lửa Windows hoạt động trên mạng Domain của công ty. An toàn trừ khi đã thay bằng tường lửa bên thứ ba được quản lý.");
            SetVn("9.2.1", "Tường lửa Windows Defender: bật hồ sơ Private",
                "Đảm bảo Tường lửa Windows hoạt động trên mạng Private/văn phòng. An toàn trừ khi đã có tường lửa đầu cuối bên thứ ba quản lý.");
            SetVn("9.3.1", "Tường lửa Windows Defender: bật hồ sơ Public",
                "Rất nên dùng cho laptop ở quán cà phê/sân bay/Wi-Fi khách. Chặn kết nối đến không được yêu cầu.");
            SetVn("18.4.1", "Tắt AutoPlay / AutoRun trên mọi ổ đĩa",
                "Ngăn USB và đĩa quang tự chạy chương trình (NoDriveTypeAutoRun=255). Người dùng vẫn mở USB thủ công bằng File Explorer.");
            SetVn("18.5.4.1", "Tắt phân giải tên multicast (LLMNR)",
                "Chặn giả mạo LLMNR/đánh cắp thông tin đăng nhập kiểu Responder trên LAN (EnableMulticast=0). An toàn trên mọi mạng có DNS.");
            SetVn("18.9.4.1", "Tắt giao thức máy chủ SMBv1 cũ",
                "Đóng lỗ hổng EternalBlue/WannaCry của SMBv1 (SMB1=0). LƯU Ý: chia sẻ thời XP/2003 hoặc máy scan đa năng rất cũ cần SMBv1 sẽ không kết nối được.");
            SetVn("18.9.16.1", "Giới hạn dữ liệu chẩn đoán Windows (Security/Basic)",
                "Đặt AllowTelemetry=0 (mức Security trên Enterprise, tối thiểu trên Pro). An toàn; bản Windows Insider cần dữ liệu chẩn đoán nếu dùng.");
            SetVn("18.9.47.1", "Đảm bảo bảo vệ thời gian thực của Defender không bị tắt",
                "Kiểm tra chính sách DisableRealtimeMonitoring không đặt là 1. Giữ bảo vệ antivirus cơ bản luôn hoạt động.");
            SetVn("18.9.47.5", "Bật chặn ứng dụng có thể không mong muốn (PUA)",
                "Chặn adware, đào coin và trình cài đặt kèm phần mềm rác (PUAProtection=1). Rất hữu ích cho laptop người dùng cuối.");
            SetVn("18.10.56.1", "Tắt Remote Assistance theo lời mời (fAllowToGetHelp = 0)",
                "Tắt lời mời Windows Remote Assistance cũ. KHÔNG tắt RDP, TeamViewer, AnyDesk hay Quick Assist.");
            SetVn("18.10.75.1", "Bật ghi nhật ký script-block của PowerShell",
                "Ghi lại script-block PowerShell đã giải mã trong Event Viewer để điều tra sự cố. Tốn rất ít đĩa/CPU.");
            SetVn("18.10.93.1", "Tắt trợ lý AI Windows Copilot",
                "Ngăn dữ liệu công ty bị dán vào thanh bên Windows Copilot bản tiêu dùng. An toàn cho mọi máy Windows 11 doanh nghiệp. Không tính trong hồ sơ chấm điểm Windows 10.");
            SetVn("2.3.1.3", "Tài khoản: trạng thái tài khoản Guest đang tắt (trạng thái chỉ đọc)",
                "Kiểm tra trạng thái chỉ đọc qua WMI; ứng dụng không bao giờ bật/tắt tài khoản. Khắc phục: nếu đang bật, hãy tắt tài khoản Guest tích hợp trong Computer Management hoặc bằng Group Policy.");
            SetVn("2.3.2.1", "Kiểm toán: ép cài đặt tiểu mục chính sách kiểm toán (ghi đè danh mục cũ)",
                "Tiểu mục kiểm toán nâng cao thắng danh mục kiểm toán cũ (SCENoApplyLegacyAuditPolicy=1), để cài đặt tiểu mục là thứ thực sự áp dụng. LƯU Ý: nếu IT vẫn triển khai chính sách kiểm toán theo danh mục cũ, kiểm toán hiệu lực có thể thay đổi; hãy phối hợp trước.");
            SetVn("2.3.7.1", "Đăng nhập tương tác: không hiển thị tên người dùng đã đăng nhập gần nhất",
                "Màn hình đăng nhập không hiển thị tên người dùng gần nhất (DontDisplayLastUserName=1); người dùng tự gõ tên hoặc dùng Windows Hello. Mất một tiện lợi nhỏ; chặn thu thập tên đăng nhập tại máy.");
            SetVn("2.3.8.1", "Máy khách mạng Microsoft: ký số mọi giao tiếp (luôn luôn) - ký SMB",
                "Máy này với vai trò máy khách SMB từ chối phiên SMB không ký (LanmanWorkstation RequireSecuritySignature=1), chặn chuyển tiếp/sửa đổi. LƯU Ý: NAS/Samba/máy in cũ không ký được SMB sẽ không kết nối được; hãy thử chia sẻ trước. Khôi phục sẽ xóa giá trị (mặc định hệ điều hành áp dụng).");
            SetVn("2.3.9.2", "Máy chủ mạng Microsoft: ký số mọi giao tiếp (luôn luôn) - ký SMB",
                "Máy này với vai trò máy chủ SMB từ chối phiên SMB không ký (LanManServer RequireSecuritySignature=1). LƯU Ý: máy khách/máy scan không ký được SMB không kết nối được tới chia sẻ trên máy này, và ký gói tốn thêm ít CPU. Khôi phục sẽ xóa giá trị (mặc định hệ điều hành áp dụng).");
            SetVn("2.3.10.4", "Truy cập mạng: không cho phép lưu mật khẩu/thông tin đăng nhập cho xác thực mạng",
                "Windows sẽ không lưu mật khẩu domain/mạng cho xác thực mạng lần sau (DisableDomainCreds=1). LƯU Ý: thông tin đã lưu cho ổ đĩa mạng/NAS ngừng hoạt động và người dùng bị hỏi mỗi lần; hãy báo trước.");
            SetVn("2.3.11.4", "Bảo mật mạng: không lưu hash LAN Manager ở lần đổi mật khẩu tiếp theo",
                "Hash LAN Manager yếu không được lưu ở lần đổi mật khẩu tiếp theo (NoLMHash=1, đã là mặc định Windows hiện đại). Chỉ máy khách rất cũ cần xác thực LM mới bị ảnh hưởng.");
            SetVn("2.3.17.3", "UAC: hộp thoại nâng quyền quản trị = xin đồng ý trên màn hình bảo mật (2)",
                "Quản trị viên được xin đồng ý trên màn hình bảo mật cho mọi lần nâng quyền, kể cả chương trình của Windows (ConsentPromptBehaviorAdmin=2, 'Always notify'). Nhiều hộp thoại UAC hơn mặc định Windows (5). Giá trị 1 (thông tin đăng nhập trên màn hình bảo mật) nghiêm ngặt hơn nhưng không phải giá trị CIS đã ghi, nên hiển thị KHÔNG ĐẠT tại đây.");
            SetVn("2.3.17.8", "UAC: chuyển sang màn hình bảo mật khi xin nâng quyền",
                "Hộp thoại UAC xuất hiện trên màn hình bảo mật bị làm mờ (PromptOnSecureDesktop=1, đã là mặc định Windows), thứ chương trình khác không thể bấm hoặc giả mạo.");
            SetVn("18.4.8", "Tắt xác thực WDigest (không giữ thông tin đăng nhập dạng rõ trong bộ nhớ)",
                "WDigest không giữ mật khẩu đăng nhập dạng rõ trong bộ nhớ LSASS (UseLogonCredential=0 hoặc chưa đặt, mặc định hiện đại). LƯU Ý: ứng dụng SSO/xác thực digest cũ hiếm hoi cần WDigest sẽ lỗi.");
            SetVn("18.9.5.5", "Credential Guard đang chạy (trạng thái chỉ đọc)",
                "Trạng thái chỉ đọc từ Win32_DeviceGuard; ứng dụng không bao giờ bật bảo mật dựa trên ảo hóa. Khắc phục: bật qua Group Policy/Intune (System > Device Guard > Turn On Virtualization Based Security > Credential Guard) trên phiên bản/phần cứng hỗ trợ, rồi khởi động lại.");
            SetVn("18.10.57.3.9.4", "Remote Desktop: yêu cầu Network Level Authentication (NLA)",
                "Kết nối RDP phải xác thực trước khi tạo phiên (chính sách UserAuthentication=1), chặn phơi bày RDP chưa xác thực. LƯU Ý: máy khách RDP rất cũ không có NLA sẽ không kết nối được. Mục này kiểm tra giá trị chính sách; NLA chỉ bật qua mặc định System Properties mà chưa có chính sách sẽ hiển thị KHÔNG ĐẠT cho tới khi chính sách được đặt.");
        }

        static void SetVn(string cisId, string titleVn, string impactVn)
        {
            CisCheckDetail detail;
            if (DetailCatalog.TryGetValue(cisId, out detail))
            {
                detail.TitleVn = titleVn;
                detail.ImpactVn = impactVn;
            }
        }

        internal static CisCheckDetail GetDetail(CisControl c)
        {
            CisCheckDetail detail;
            if (c != null && c.CisId != null && DetailCatalog.TryGetValue(c.CisId, out detail))
                return detail;
            // Honest generic fallback: never invent a specific effect.
            return Detail(
                "No detailed explanation is recorded for this item in the current data. Read the impact comment and test on one machine first.",
                "Chưa có giải thích chi tiết cho mục này trong dữ liệu hiện tại. Hãy đọc ghi chú tác động và thử trên một máy trước.",
                "Unknown break risk in current data: apply to one test machine, verify printing, file sharing, sign-in and your main apps, and keep the per-item restore ready.",
                "Chưa rõ rủi ro hỏng trong dữ liệu hiện tại: hãy áp dụng trên một máy thử, kiểm tra in ấn, chia sẻ file, đăng nhập và ứng dụng chính, và sẵn sàng khôi phục riêng mục này.");
        }

        internal static bool CreateSystemRestorePoint(string description, out string message)
        {
            // Single implementation in RestorePointHelper: preflight plus
            // verification by new sequence number. No generic swallowed
            // System Protection message and no unverified success.
            RestorePointCreateResult result = RestorePointHelper.CreateVerified(description);
            message = result.Message;
            return result.Success;
        }
    }
}
