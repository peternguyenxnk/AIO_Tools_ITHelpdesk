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

            public bool IsCompliant { get; set; }
            public string CurrentValueText { get; set; }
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
            if (c.IsService)
            {
                try
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + c.ServiceName, false))
                    {
                        if (key == null)
                        {
                            c.IsCompliant = true;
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
                    }
                }
            }
            catch (Exception ex)
            {
                c.IsCompliant = false;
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
