using System;
using System.Collections.Generic;
using System.Management;
using System.ServiceProcess;
using Microsoft.Win32;

namespace Optimizer {
    /// <summary>
    /// Windows 11 CIS Benchmark Engine &amp; Safety Restore Point / Default Rollback Helper.
    /// Every control probes live Windows Registry or Service state and documents operational impact.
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
            // P2 expansion: alternate compliant values (e.g. RunAsPPL 1 or 2),
            // source honesty label, and per-item restore only where safe.
            public int[] AlternateCompliantValues { get; set; }
            public string Source { get; set; }
            public bool RestoreSupported { get; set; }
            public CisControl() { RestoreSupported = true; }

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

        internal static List<CisControl> GetWindows11Controls()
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
                    Category = "Windows 11 AI & Privacy",
                    Title = "Turn Off Windows Copilot AI Assistant",
                    RiskLevel = "Low",
                    ImpactComment = "Prevents corporate data from being pasted into consumer Windows Copilot sidebar. Safe for all enterprise Windows 11 endpoints.",
                    RegistryDisplayPath = @"HKCU\Software\Policies\Microsoft\Windows\WindowsCopilot\TurnOffWindowsCopilot",
                    Hive = RegistryHive.CurrentUser,
                    SubKey = @"Software\Policies\Microsoft\Windows\WindowsCopilot",
                    ValueName = "TurnOffWindowsCopilot",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                }
                ,
                // ===== P2 expansion (2026-12-19): Microsoft baseline /
                // security settings. No CIS ID is claimed for these
                // (CisId is an app-local MS-BL-xx label, Level "MS");
                // each registry value was verified against Microsoft
                // Learn primary documentation before coding (see
                // README/CHECKPOINT P2 entry for the source list).
                new CisControl
                {
                    CisId = "MS-BL-01",
                    Level = "MS",
                    Category = "Credential Protection",
                    Title = "LSA Protection: LSASS runs as protected process (RunAsPPL 1 or 2)",
                    RiskLevel = "Medium",
                    ImpactComment = "RunAsPPL=1 (UEFI lock) or 2 (without UEFI lock, Windows 11 22H2+) runs LSASS as a protected process so unprotected code cannot read credential memory. Apply writes 2 (reversible, no UEFI variable); reboot required; verify WinInit Event 12. Unsigned LSA plug-ins/drivers will stop loading - audit first on managed fleets.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\RunAsPPL",
                    Source = "Microsoft baseline/security setting (LSA protection) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "RunAsPPL",
                    CompliantValue = 2,
                    AlternateCompliantValues = new[] { 1 },
                    DefaultValue = 0
                },
                new CisControl
                {
                    CisId = "MS-BL-02",
                    Level = "MS",
                    Category = "Credential Protection",
                    Title = "Do Not Store LAN Manager (LM) Hash on Next Password Change (NoLMHash)",
                    RiskLevel = "Low",
                    ImpactComment = "NoLMHash=1 stops Windows storing the weak LM password hash. Only pre-NTLM clients (Windows 95/98 era) could be affected; the new hash state applies at next password change.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\NoLMHash",
                    Source = "Microsoft baseline/security setting (Network security: Do not store LAN Manager hash) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "NoLMHash",
                    CompliantValue = 1,
                    DefaultValue = 1,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "MS-BL-03",
                    Level = "MS",
                    Category = "Credential Protection",
                    Title = "WDigest Plain-Text Credential Caching Disabled (UseLogonCredential not 1)",
                    RiskLevel = "Low",
                    ImpactComment = "UseLogonCredential must not be 1: when 1, LSASS keeps a copy of the plain-text password in memory for WDigest SSO, where credential-theft tools can dump it. Not set is the modern Windows default and passes; apply writes 0 explicitly.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\SecurityProviders\WDigest\UseLogonCredential",
                    Source = "Microsoft baseline/security setting (WDigest Authentication, MS Security Guide) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\SecurityProviders\WDigest",
                    ValueName = "UseLogonCredential",
                    CompliantValue = 0,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    PassWhenNotEqual = true
                },
                new CisControl
                {
                    CisId = "MS-BL-04",
                    Level = "MS",
                    Category = "Interactive Logon",
                    Title = "Do Not Display Last Signed-In User Name (DontDisplayLastUserName)",
                    RiskLevel = "Low",
                    ImpactComment = "The sign-in screen does not pre-fill the last username, so an attacker at the keyboard must know a valid account name too. Users type their username each sign-in; Windows Hello PIN/biometric sign-in still works for the enrolled user.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\DontDisplayLastUserName",
                    Source = "Microsoft baseline/security setting (Interactive logon: Do not display last user name) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System",
                    ValueName = "DontDisplayLastUserName",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "MS-BL-05",
                    Level = "MS",
                    Category = "Accounts",
                    Title = "Limit Blank-Password Accounts to Console Sign-In Only (LimitBlankPasswordUse)",
                    RiskLevel = "Low",
                    ImpactComment = "LimitBlankPasswordUse=1 means a local account with an empty password can only sign in at the physical console, never over the network/RDP. This is already the Windows default; the check catches it being weakened.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Lsa\LimitBlankPasswordUse",
                    Source = "Microsoft baseline/security setting (Accounts: Limit local account use of blank passwords) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Lsa",
                    ValueName = "LimitBlankPasswordUse",
                    CompliantValue = 1,
                    DefaultValue = 1,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "MS-BL-06",
                    Level = "MS",
                    Category = "Application Control",
                    Title = "Windows Installer Must Not Always Install Elevated (AlwaysInstallElevated not 1)",
                    RiskLevel = "Low",
                    ImpactComment = "AlwaysInstallElevated=1 in the machine policy lets any user install MSI packages with SYSTEM privileges - Microsoft calls this equivalent to granting full administrative rights. Not set passes; apply writes 0. Note the per-user value must also be 1 for the full bypass, so also audit HKCU on suspect machines.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Installer\AlwaysInstallElevated",
                    Source = "Microsoft baseline/security setting (Always install with elevated privileges) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows\Installer",
                    ValueName = "AlwaysInstallElevated",
                    CompliantValue = 0,
                    DefaultValue = 0,
                    DeleteOnDefault = true,
                    PassWhenNotEqual = true
                },
                new CisControl
                {
                    CisId = "MS-BL-07",
                    Level = "MS",
                    Category = "Microsoft Defender",
                    Title = "Windows Defender SmartScreen Policy Enabled (EnableSmartScreen)",
                    RiskLevel = "Low",
                    ImpactComment = "EnableSmartScreen=1 turns SmartScreen on for all users: downloaded unrecognized/malicious programs get a warning before running. Not configured also defaults on, but users can then turn it off; this check requires the policy. Some file/program info is sent to Microsoft when SmartScreen is on.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\System\EnableSmartScreen",
                    Source = "Microsoft baseline/security setting (Configure Windows Defender SmartScreen) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows\System",
                    ValueName = "EnableSmartScreen",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "MS-BL-08",
                    Level = "MS",
                    Category = "Interactive Logon",
                    Title = "Prevent Enabling Lock Screen Camera (NoLockScreenCamera)",
                    RiskLevel = "Low",
                    ImpactComment = "NoLockScreenCamera=1 disables the lock-screen camera toggle and prevents invoking a camera from the lock screen, so a locked PC cannot be used to take photos. The camera works normally after sign-in.",
                    RegistryDisplayPath = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\Personalization\NoLockScreenCamera",
                    Source = "Microsoft baseline/security setting (Prevent enabling lock screen camera) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SOFTWARE\Policies\Microsoft\Windows\Personalization",
                    ValueName = "NoLockScreenCamera",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                },
                new CisControl
                {
                    CisId = "MS-BL-09",
                    Level = "MS",
                    Category = "Remote Access",
                    Title = "Remote Desktop Host Disabled (fDenyTSConnections = 1)",
                    RiskLevel = "Medium",
                    ImpactComment = "fDenyTSConnections=1 means this PC does not accept incoming Remote Desktop (RDP) sessions. CAUTION: if IT/helpdesk remotes in by RDP, applying this cuts that access. A Group Policy value under SOFTWARE\\Policies\\Microsoft\\Windows NT\\Terminal Services can override this local value. Per-item restore is intentionally NOT offered: restoring would re-enable the RDP listener; re-enable in Settings > System > Remote Desktop if truly needed.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Control\Terminal Server\fDenyTSConnections",
                    Source = "Microsoft baseline/security setting (Remote Desktop host) - no CIS ID claimed",
                    RestoreSupported = false,
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Control\Terminal Server",
                    ValueName = "fDenyTSConnections",
                    CompliantValue = 1,
                    DefaultValue = 1
                },
                new CisControl
                {
                    CisId = "MS-BL-10",
                    Level = "MS",
                    Category = "Network Security",
                    Title = "SMB Client Always Digitally Signs Communications (RequireSecuritySignature)",
                    RiskLevel = "Medium",
                    ImpactComment = "RequireSecuritySignature=1 on the SMB client requires SMB signing, protecting file-share traffic from tampering/relay. CAUTION: very old NAS/Samba servers that cannot sign may refuse connections; test scan-to-folder and legacy shares first, restore this one item if they break.",
                    RegistryDisplayPath = @"HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters\RequireSecuritySignature",
                    Source = "Microsoft baseline/security setting (Microsoft network client: Digitally sign communications (always)) - no CIS ID claimed",
                    Hive = RegistryHive.LocalMachine,
                    SubKey = @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters",
                    ValueName = "RequireSecuritySignature",
                    CompliantValue = 1,
                    DefaultValue = 0,
                    DeleteOnDefault = true
                }

            };
        }

        internal static void ProbeAll(List<CisControl> controls)
        {
            foreach (var c in controls)
            {
                ProbeControl(c);
            }
        }

        internal static void ProbeControl(CisControl c)
        {
            c.IsNotApplicable = false;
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
                        if (c.PassWhenNotEqual)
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
                    c.CurrentValueText = val.ToString();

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
                        if (!c.IsCompliant && c.AlternateCompliantValues != null)
                        {
                            foreach (int alternate in c.AlternateCompliantValues)
                                if (val == alternate) { c.IsCompliant = true; break; }
                        }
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

        internal static bool ApplyControl(CisControl c, out string error)
        {
            error = string.Empty;
            try
            {
                if (c.IsService)
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + c.ServiceName, true))
                    {
                        if (key != null) key.SetValue("Start", 4, RegistryValueKind.DWord);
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
            if (c != null && !c.RestoreSupported)
            {
                // Per-item restore only where safe (P2): e.g. restoring
                // MS-BL-09 would re-enable the RDP listener.
                error = "Per-item restore is not offered for this item because " +
                    "restoring would weaken the machine (see its impact note). " +
                    "Change it manually in Windows Settings if truly needed.";
                return false;
            }
            try
            {
                if (c.IsService)
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + c.ServiceName, true))
                    {
                        if (key != null) key.SetValue("Start", c.DefaultServiceStart, RegistryValueKind.DWord);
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
        // Honesty rules (see README/CHECKPOINT): the original 19 controls are
        // the subset this app has always probed; this is NOT the full CIS
        // Microsoft Windows 11 Benchmark. Level (L1/L2) is the profile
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
        // CisId values already present in GetWindows11Controls().

        internal const string ScoreMethodology =
            "Score = PASS / applicable items x 100. Applicable = probed PASS or FAIL; " +
            "N/A items (service not installed or probe error) are excluded from the denominator, never counted as PASS. " +
            "Every applicable item has equal weight (100 / applicable count) because the app data records no CIS scored/not-scored flag or per-item weight. " +
            "This is an app score over the 29 probed controls only (19 existing CIS-labelled controls + 10 Microsoft baseline/security settings labelled MS-BL, for which no CIS ID is claimed), not a full CIS Benchmark score or compliance claim.";

        internal sealed class CisCheckDetail {
            public string MeaningEn { get; set; }
            public string MeaningVn { get; set; }
            public string BreakRiskEn { get; set; }
            public string BreakRiskVn { get; set; }
        }

        internal sealed class CisScore {
            public int Total { get; set; }
            public int Applicable { get; set; }
            public int Pass { get; set; }
            public int Fail { get; set; }
            public int NotApplicable { get; set; }
            public int Percent { get; set; }
            public double PerItemWeightPercent { get; set; }
            public int Level1Pass { get; set; }
            public int Level1Applicable { get; set; }
            public int Level2Pass { get; set; }
            public int Level2Applicable { get; set; }
            public int MicrosoftPass { get; set; }
            public int MicrosoftApplicable { get; set; }
        }

        internal static CisScore ComputeScore(List<CisControl> controls)
        {
            // Pure scoring lives in CisScoreHelper (unit-tested); this
            // adapter only projects the probed controls onto it.
            if (controls == null) return new CisScore();
            List<CisScoreInput> inputs = new List<CisScoreInput>(controls.Count);
            foreach (CisControl c in controls)
            {
                inputs.Add(new CisScoreInput
                {
                    Level = c.Level,
                    IsCompliant = c.IsCompliant,
                    IsNotApplicable = c.IsNotApplicable
                });
            }
            CisScoreResult r = CisScoreHelper.Compute(inputs);
            return new CisScore
            {
                Total = r.Total,
                Applicable = r.Applicable,
                Pass = r.Pass,
                Fail = r.Fail,
                NotApplicable = r.NotApplicable,
                Percent = r.Percent,
                PerItemWeightPercent = r.PerItemWeightPercent,
                Level1Pass = r.Level1Pass,
                Level1Applicable = r.Level1Applicable,
                Level2Pass = r.Level2Pass,
                Level2Applicable = r.Level2Applicable,
                MicrosoftPass = r.MicrosoftPass,
                MicrosoftApplicable = r.MicrosoftApplicable
            };
        }

        internal static string ExpectedValueText(CisControl c)
        {
            if (c == null) return "-";
            if (c.IsService) return "Disabled (4)";
            if (c.PassWhenNotEqual) return "Not 1 (0 or not set)";
            if (c.PassWhenLessOrEqual) return "1 to " + c.CompliantValue;
            if (c.AlternateCompliantValues != null && c.AlternateCompliantValues.Length > 0)
            {
                string text = c.CompliantValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
                foreach (int alternate in c.AlternateCompliantValues)
                    text += " or " + alternate.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return text;
            }
            return c.CompliantValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        // Honest display label: MS-BL items never get a "CIS" prefix.
        internal static string DisplayId(CisControl c)
        {
            if (c == null) return "-";
            return c.Level == "MS" ? c.CisId + " (Microsoft baseline)" : "CIS " + c.CisId;
        }

        internal static string ProfileText(CisControl c)
        {
            if (c == null || string.IsNullOrEmpty(c.Level))
                return "Unclassified in current data";
            if (c.Level == "L1") return "Level 1 (L1) - base profile";
            if (c.Level == "L2") return "Level 2 (L2) - defense in depth";
            if (c.Level == "MS") return "Microsoft baseline/security setting (no CIS ID claimed)";
            return c.Level + " (as recorded in current data)";
        }

        // Risky = needs individual confirmation, never bulk-applied.
        internal static bool IsRisky(CisControl c)
        {
            return c != null && (c.Level == "L2" || c.RiskLevel == "Medium" || c.RiskLevel == "High");
        }

        // Bulk apply is limited to the distinguishable safe subset:
        // Level 1 or Microsoft-baseline (MS) + Low risk. Medium/High
        // and Level 2 are per-item only, never bulk-applied.
        internal static bool IsSafeForBulk(CisControl c)
        {
            return c != null && (c.Level == "L1" || c.Level == "MS") && c.RiskLevel == "Low";
        }

        static CisCheckDetail Detail(string meaningEn, string meaningVn, string breakEn, string breakVn)
        {
            return new CisCheckDetail
            {
                MeaningEn = meaningEn, MeaningVn = meaningVn,
                BreakRiskEn = breakEn, BreakRiskVn = breakVn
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
                "Low break risk: Copilot sidebar users lose it; this does not remove Microsoft 365 Copilot in Office apps. Applies per-user (HKCU).",
                "Rủi ro thấp: người dùng thanh bên Copilot sẽ mất nó; mục này không gỡ Microsoft 365 Copilot trong ứng dụng Office. Áp dụng theo từng người dùng (HKCU).") },
            { "MS-BL-01", Detail(
                "LSASS (the process holding sign-in secrets) runs as a protected process, so normal programs - even many admin-level tools - cannot read passwords/hashes from its memory. Microsoft baseline setting; no CIS ID is claimed for this item.",
                "LSASS (tiến trình giữ bí mật đăng nhập) chạy như tiến trình được bảo vệ, để chương trình thường - kể cả nhiều công cụ quyền quản trị - không đọc được mật khẩu/hash từ bộ nhớ của nó. Cài đặt baseline của Microsoft; mục này không khẳng định mã CIS.",
                "MEDIUM - BLIND-TICK WARNING: needs a reboot; unsigned LSA plug-ins/drivers (some smart-card, fingerprint or security products) stop loading and sign-in features can break. Apply writes RunAsPPL=2 (no UEFI lock, reversible by Restore Item + reboot); a pre-existing UEFI-locked value 1 cannot be removed by registry restore alone. Verify WinInit Event 12 after reboot.",
                "TRUNG BÌNH - CẢNH BÁO TICK MÙ: cần khởi động lại; plug-in/driver LSA không có chữ ký (một số sản phẩm thẻ thông minh, vân tay, bảo mật) sẽ ngừng tải và tính năng đăng nhập có thể hỏng. Áp dụng ghi RunAsPPL=2 (không khóa UEFI, khôi phục được bằng Restore Item + khởi động lại); giá trị 1 đã khóa UEFI từ trước không gỡ được chỉ bằng khôi phục registry. Kiểm tra WinInit Event 12 sau khi khởi động lại.") },
            { "MS-BL-02", Detail(
                "Windows stops storing the old, weak LM password hash when passwords change, so a stolen hash database is much harder to crack. Microsoft baseline setting; no CIS ID is claimed.",
                "Windows ngừng lưu hash mật khẩu LM cũ và yếu khi đổi mật khẩu, để cơ sở dữ liệu hash bị đánh cắp khó bẻ khóa hơn nhiều. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "Very low break risk: only Windows 95/98-era clients without NTLM could fail to authenticate. Existing LM hashes remain until each password is changed.",
                "Rủi ro rất thấp: chỉ máy khách thời Windows 95/98 không có NTLM mới có thể không xác thực được. Hash LM cũ vẫn còn cho tới khi từng mật khẩu được đổi.") },
            { "MS-BL-03", Detail(
                "Windows does not keep a plain-text copy of your password in memory for the old WDigest sign-in method, closing a favourite credential-theft trick. Not set already passes on modern Windows. Microsoft baseline setting; no CIS ID is claimed.",
                "Windows không giữ bản sao mật khẩu dạng rõ trong bộ nhớ cho phương thức đăng nhập WDigest cũ, đóng một mẹo đánh cắp thông tin đăng nhập phổ biến. Chưa đặt giá trị đã đạt trên Windows hiện đại. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "Low break risk: a rare old web app relying on WDigest SSO may ask for credentials again instead of signing in silently.",
                "Rủi ro thấp: ứng dụng web cũ hiếm hoi dựa vào WDigest SSO có thể hỏi lại thông tin đăng nhập thay vì tự đăng nhập.") },
            { "MS-BL-04", Detail(
                "The sign-in screen does not show who signed in last, so someone at the keyboard must know a valid username as well as the password. Microsoft baseline setting; no CIS ID is claimed.",
                "Màn hình đăng nhập không hiện người đăng nhập lần trước, để người ngồi ở bàn phím phải biết cả tên đăng nhập hợp lệ lẫn mật khẩu. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "Low break risk, mostly convenience: users type their username at sign-in. Shared/kiosk PCs and users who forget their exact username feel this most; PIN/biometric unlock for the enrolled user still works.",
                "Rủi ro thấp, chủ yếu bất tiện: người dùng phải gõ tên đăng nhập. Máy dùng chung/kiosk và người hay quên tên đăng nhập cảm nhận rõ nhất; mở khóa PIN/sinh trắc cho người đã đăng ký vẫn hoạt động.") },
            { "MS-BL-05", Detail(
                "A local account with an empty password can only sign in sitting at this PC, never over the network or Remote Desktop. Microsoft baseline setting; no CIS ID is claimed.",
                "Tài khoản cục bộ mật khẩu trống chỉ đăng nhập được khi ngồi tại máy này, không bao giờ qua mạng hay Remote Desktop. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "Very low break risk - this is already the Windows default. It only breaks setups that deliberately use a blank-password account over the network, which should be given a real password instead.",
                "Rủi ro rất thấp - đây đã là mặc định của Windows. Nó chỉ ảnh hưởng cấu hình cố ý dùng tài khoản mật khẩu trống qua mạng, trường hợp đó nên đặt mật khẩu thật.") },
            { "MS-BL-06", Detail(
                "Windows Installer is not allowed to install every MSI package with full SYSTEM privileges for any user - a setting Microsoft says equals granting full admin rights. Microsoft baseline setting; no CIS ID is claimed.",
                "Windows Installer không được phép cài mọi gói MSI với quyền SYSTEM đầy đủ cho bất kỳ người dùng nào - cài đặt mà Microsoft nói tương đương cấp quyền quản trị toàn bộ. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "Low break risk: normal installs still ask for admin approval when needed. Software deployment that relied on silent always-elevated installs will start prompting/failing and must use proper managed deployment.",
                "Rủi ro thấp: cài đặt bình thường vẫn xin phê duyệt quản trị khi cần. Triển khai phần mềm dựa vào cài đặt luôn nâng quyền âm thầm sẽ bắt đầu hỏi/thất bại và phải dùng triển khai quản lý đúng cách.") },
            { "MS-BL-07", Detail(
                "SmartScreen warns before running downloaded programs that are unrecognized or known malicious, for every user on the PC. Microsoft baseline setting; no CIS ID is claimed.",
                "SmartScreen cảnh báo trước khi chạy chương trình tải về chưa được nhận diện hoặc đã biết là độc hại, cho mọi người dùng trên máy. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "Low break risk: legitimate new/unsigned internal tools may show a SmartScreen warning users must consciously bypass. Some information about files/programs run is sent to Microsoft while SmartScreen is on - that is how it checks reputation.",
                "Rủi ro thấp: công cụ nội bộ mới/không chữ ký hợp lệ có thể hiện cảnh báo SmartScreen mà người dùng phải chủ động bỏ qua. Một số thông tin về file/chương trình đã chạy được gửi về Microsoft khi SmartScreen bật - đó là cách nó kiểm tra uy tín.") },
            { "MS-BL-08", Detail(
                "Nobody can open the camera from the lock screen of a locked PC; the camera works normally after sign-in. Microsoft baseline setting; no CIS ID is claimed.",
                "Không ai mở được camera từ màn hình khóa của máy đã khóa; camera hoạt động bình thường sau khi đăng nhập. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "Very low break risk: only the lock-screen camera shortcut/toggle disappears.",
                "Rủi ro rất thấp: chỉ phím tắt/công tắc camera ở màn hình khóa biến mất.") },
            { "MS-BL-09", Detail(
                "This PC does not accept incoming Remote Desktop (RDP) connections, closing a heavily attacked remote-access door. Microsoft baseline setting; no CIS ID is claimed.",
                "Máy này không chấp nhận kết nối Remote Desktop (RDP) đến, đóng một cửa truy cập từ xa hay bị tấn công. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "MEDIUM - BLIND-TICK WARNING: if IT/helpdesk or the user remotes into this PC by RDP, that access stops (Quick Assist/TeamViewer/AnyDesk are unaffected). Per-item restore is deliberately not offered because it would re-enable the RDP listener; re-enable manually in Settings > System > Remote Desktop only if truly needed, ideally with NLA + firewall scoping. Group Policy can override this local value.",
                "TRUNG BÌNH - CẢNH BÁO TICK MÙ: nếu IT/helpdesk hoặc người dùng remote vào máy này bằng RDP, truy cập đó sẽ dừng (Quick Assist/TeamViewer/AnyDesk không bị ảnh hưởng). Khôi phục riêng mục cố ý không được cung cấp vì nó sẽ bật lại RDP; chỉ bật lại thủ công trong Settings > System > Remote Desktop khi thật cần, tốt nhất kèm NLA + giới hạn tường lửa. Group Policy có thể ghi đè giá trị cục bộ này.") },
            { "MS-BL-10", Detail(
                "File-share (SMB) traffic from this PC must be digitally signed, so it cannot be silently tampered with or relayed on the network. Microsoft baseline setting; no CIS ID is claimed.",
                "Lưu lượng chia sẻ file (SMB) từ máy này phải được ký số, để không bị sửa âm thầm hay chuyển tiếp trên mạng. Cài đặt baseline của Microsoft; không khẳng định mã CIS.",
                "MEDIUM: very old NAS/Samba servers or multifunction scanners that cannot sign SMB may refuse connections (scan-to-folder is the classic break). Test legacy shares first; Restore Item returns this one setting to not-configured.",
                "TRUNG BÌNH: NAS/Samba rất cũ hoặc máy scan đa năng không ký được SMB có thể từ chối kết nối (scan-to-folder là lỗi kinh điển). Hãy thử chia sẻ cũ trước; Restore Item đưa riêng cài đặt này về chưa cấu hình.") },
        };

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
            try
            {
                ManagementScope scope = new ManagementScope(@"\\localhost\root\default");
                ManagementPath path = new ManagementPath("SystemRestore");
                using (ManagementClass restoreClass = new ManagementClass(scope, path, new ObjectGetOptions()))
                {
                    ManagementBaseObject inParams = restoreClass.GetMethodParameters("CreateRestorePoint");
                    inParams["Description"] = string.IsNullOrWhiteSpace(description) ? "AIO Tools IT Helpdesk Pre-Change Checkpoint" : description;
                    inParams["RestorePointType"] = 12; // MODIFY_SETTINGS
                    inParams["EventType"] = 100;       // BEGIN_SYSTEM_CHANGE

                    ManagementBaseObject outParams = restoreClass.InvokeMethod("CreateRestorePoint", inParams, null);
                    uint ret = outParams != null && outParams["ReturnValue"] != null ? Convert.ToUInt32(outParams["ReturnValue"]) : 1;
                    if (ret == 0)
                    {
                        message = "Windows System Restore Point created successfully.";
                        return true;
                    }
                    message = "System Restore returned code " + ret + " (ensure System Protection is enabled on C:).";
                    return false;
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("CisBenchmarkHelper.CreateSystemRestorePoint", ex.Message, ex.StackTrace);
                message = "Could not create Restore Point: " + ex.Message;
                return false;
            }
        }
    }
}
