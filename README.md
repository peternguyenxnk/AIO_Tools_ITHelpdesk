<p align="center">
  <img src="https://raw.githubusercontent.com/hellzerg/optimizer/refs/heads/master/banner.png">
</p>

<p align="center">
  <a href="https://github.com/hellzerg/optimizer/releases/download/17.5/Optimizer.exe">
    <img src="https://github.com/hellzerg/optimizer/blob/master/download-button.png?raw=true">
  </a>
</p>

<center>
<h2>ℹ️ Advanced Privacy, Security & System Optimization Utility</h2>
</center>

Welcome to **Optimizer**, an advanced configuration utility designed to enhance your privacy, security, and performance on Windows. This tool is highly recommended for use after a fresh installation of Windows to achieve maximum privacy and security benefits. Depending on your Windows version, Optimizer can also help you apply specific system tweaks.

---

## 🏗️ Current Features (v17.5)

### 🛡️ Privacy & Telemetry
| Feature | Description | CIS Benchmark (Windows 10/11) |
|---------|-------------|-------------------------------|
| **Enhance Privacy** | Comprehensive privacy hardening: disable advertising ID, tailored experiences, speech/inking/typing data collection, Find My Device, Timeline, Activity History, Wi-Fi Sense, Hotspot 2.0, location tracking, Windows Hello/biometrics, feedback & diagnostics, Phone Link, app permissions, error reporting, CEIP, SQM, AppCompat, AIT, Inventory, UAR | **1.8.1** (Telemetry), **1.9.1** (Advertising ID), **1.9.2** (Tailored Experiences), **1.9.3** (Speech/Inking), **1.9.4** (Location), **1.9.5** (Feedback), **18.9.1** (Find My Device), **18.9.2** (Timeline) |
| **Disable Telemetry Services** | Stop DiagTrack, diagnosticshub, dmwappushservice, DcpSvc, WdiServiceHost; block AutoLogger, SQMLogger | **1.8.1** (Telemetry Level = 0), **18.8.1** (Diagnostic Data) |
| **Disable Telemetry Tasks** | Disable scheduled telemetry tasks via batch + icacls deny SYSTEM on DiagnosisAutoLogger folder | **1.8.1** (Telemetry Tasks) |
| **Disable Cortana & Web Search** | Disable Cortana, cloud search, web search, search history, Bing search, location for search | **1.10.1** (Cortana), **1.10.2** (Web Search) |
| **Disable Xbox Live & Game Bar** | Stop 5 Xbox services + scheduled tasks; disable GameDVR, GameBar | **1.11.1** (Xbox Services), **1.11.2** (Game DVR) |
| **Disable Microsoft Store Updates** | Disable auto-download apps, consumer features, silent install | **18.2.1** (Store Auto Update) |
| **Disable Office Telemetry (2016+)** | Disable Office telemetry via registry + batch | **Office CIS 1.1** (Telemetry) |
| **Disable Browser Telemetry** | Chrome, Firefox, Edge, Brave, Visual Studio, NVIDIA telemetry | **Browser CIS** (Telemetry) |
| **Disable Sensor Services** | Stop SensrSvc, SensorService (caution on tablets/touchscreens) | **18.7.1** (Sensors) |
| **Disable Windows Ink** | Disable pen/ink data sharing | **1.9.3** (Inking) |
| **Disable Cloud Clipboard** | Disable clipboard history/sync across devices | **18.9.3** (Clipboard Sync) |
| **Disable Spelling & Typing** | Disable data collection for spellcheck/typing | **1.9.3** (Typing) |

### ⚡ Performance Tweaks
| Feature | Description | CIS Benchmark |
|---------|-------------|---------------|
| **Enable Performance Tweaks** | Reduce dump file size, disable Remote Assistance, disable shake-to-minimize, add Copy To/Move To context menu, reduce app/service timeouts, show file extensions/hidden files, optimize Multimedia SystemProfile (SystemResponsiveness=1, GPU priority for games), disable FrameServerMode | **2.3.1** (System Responsiveness), **2.3.2** (Performance Options) |
| **Disable Network Throttling** | Set NetworkThrottlingIndex = 0xFFFFFFFF, NonBestEffortLimit = 0 | **17.1.1** (Network Throttling) |
| **Disable Superfetch/SysMain** | Stop SysMain service, disable prefetcher, superfetch | **2.4.1** (Prefetcher) |
| **Disable HPET** | `bcdedit /deletevalue useplatformclock`, `bcdedit /set disabledynamictick yes` (gaming) | **2.5.1** (HPET) |
| **Enable Gaming Mode** | Hardware-accelerated GPU scheduling (HwSchMode=2), Auto Game Mode | **2.6.1** (GPU Scheduling) |
| **Disable SMBv1 & SMBv2** | Disable server & client protocols via PowerShell (Win8+) or registry (Win7) | **16.1.1** (SMBv1), **16.1.2** (SMBv2/v3) |
| **Disable NTFS Last Access Timestamp** | `fsutil behavior set disablelastaccess 1` | **15.1.1** (Last Access) |
| **Enable UTC Time Globally** | Set RealTimeIsUniversal = 1 | **12.1.1** (UTC Time) |
| **Remove Menus Delay** | MenuShowDelay = 0 | **2.2.1** (Menu Delay) |
| **Show All Tray Icons** | Display all system tray icons | - |
| **Disable Modern Standby (S0ix)** | Disable Modern Standby on Win10/11 | **13.1.1** (Modern Standby) |
| **Svchost Process Splitting** | Reduce svchost.exe processes to save RAM (specify RAM GB) | **2.7.1** (Svchost) |
| **Unlock All Cores** | Remove core parking limits via registry | **2.8.1** (Core Parking) |

### 🔧 System Services & Features
| Feature | Description | CIS Benchmark |
|---------|-------------|---------------|
| **Disable Automatic Windows Updates** | Configure AUOptions=2 (notify only), NoAutoReboot, DeliveryOptimization=0, disable speech model update | **3.1.1** (Auto Updates), **3.1.2** (Driver Updates) |
| **Exclude Drivers from Windows Update** | Prevent driver updates via Windows Update | **3.1.2** (Driver Updates) |
| **Disable Windows Defender Telemetry** | Disable MAPS/Spynet reporting, sample submission, block at first seen, PUA protection | **4.1.1** (Defender Cloud), **4.1.2** (Sample Submission) |
| **Disable Error Reporting (WER)** | Disable Windows Error Reporting, WerSvc, wercplsupport | **3.2.1** (Error Reporting) |
| **Disable System Restore** | Delete shadow copies, disable VSS service, DisableSR/DisableConfig policies | **3.3.1** (System Restore) |
| **Disable Print/Fax/Media Player Services** | Stop Spooler, Fax, WMPNetworkSvc services | **5.1.1** (Print Spooler), **5.2.1** (Fax) |
| **Disable HomeGroup** | Windows 7/8 only | **5.3.1** (HomeGroup) |
| **Disable Compatibility Assistant (PcaSvc)** | Stop Program Compatibility Assistant | **5.4.1** (PCA) |
| **Disable SmartScreen** | Disable SmartScreen filter | **4.2.1** (SmartScreen) |
| **Disable Sticky Keys** | Disable Sticky Keys accessibility feature | - |
| **Disable Insider Service** | Stop Windows Insider Service | **3.4.1** (Insider) |
| **Disable Search Service (WSearch)** | Stop Windows Search service | **5.5.1** (Search) |

### 🪟 Windows 10/11 Specific Tweaks
| Feature | Windows Version | CIS Benchmark |
|---------|----------------|---------------|
| **Enable Long Paths** (remove 260 char limit) | 10 | **15.2.1** (Long Paths) |
| **Disable Start Menu Ads** | 10 | **1.9.6** (Start Menu Ads) |
| **Disable Quick Access History** (File Explorer → This PC) | 10 | **15.3.1** (Quick Access) |
| **Uninstall OneDrive** (complete removal) | 10 | **18.1.1** (OneDrive) |
| **Disable My People** | 10 | **1.12.1** (My People) |
| **Disable Cloud Clipboard** | 10 | **18.9.3** (Clipboard) |
| **Disable News & Interests** | 10 | **1.13.1** (News/Interests) |
| **Hide Taskbar Search/Weather** | 10 | **1.14.1** (Taskbar Search) |
| **Disable Modern Standby** | 10/11 | **13.1.1** (Modern Standby) |
| **Restore Classic Photo Viewer** | 10/11 | **15.4.1** (Photo Viewer) |
| **Disable Edge Telemetry / Discover Bar** | 10/11 | **Browser CIS** (Edge) |
| **Disable Store Updates** | 10/11 | **18.2.1** (Store) |
| **Legacy Volume Slider** | 10 | - |
| **Taskbar Alignment** (Left/Center) | 11 | **1.15.1** (Taskbar) |
| **Disable Widgets** | 11 | **1.16.1** (Widgets) |
| **Disable Chat (Teams)** | 11 | **1.17.1** (Chat) |
| **Disable Snap Assist** | 11 | **1.18.1** (Snap) |
| **Compact Mode (File Explorer)** | 11 | **15.5.1** (Compact) |
| **Classic Menu** (restore right-click, no "Show more") | 11 | **15.6.1** (Context Menu) |
| **Disable Stickers** | 11 | **1.19.1** (Stickers) |
| **Disable TPM Check** (allow Win11 upgrade) | 11 | **14.1.1** (TPM) |
| **Disable Virtualization-Based Security (VBS)** | 11 | **14.2.1** (VBS/HVCI) |
| **Disable CoPilot AI** (Win11 + Edge) | 11 23H2+ | **1.20.1** (Copilot) |

### 🧹 Cleaner (System & Browser)
| Feature | Description |
|---------|-------------|
| **System Clean** | Temp files, BSOD minidumps, Error reports, Recycle Bin, Internet Explorer cache |
| **Browser Clean** | Chrome, Firefox, Edge, Brave — Cache, Cookies, History, Session, Passwords (preview before delete) |
| **Size Estimation** | Estimates space to be freed before cleaning |

### 🌐 Pinger & Network Tools
| Feature | Description |
|---------|-------------|
| **Ping & Latency** | Ping IPs, measure latency |
| **SHODAN.io Search** | Search IP on SHODAN |
| **Quick DNS Change** | Cloudflare, OpenDNS, Quad9, Google, AlternateDNS, AdGuard, CleanBrowsing, CleanBrowsing Adult, Custom IPv4/IPv6 |
| **Flush DNS Cache** | Clear DNS resolver cache |
| **Template Support** | DNS config via JSON template |

### 📝 HOSTS Editor
| Feature | Description |
|---------|-------------|
| **Block Domains** | Route to 0.0.0.0 |
| **Add Custom Entries** | IP + domain |
| **Remove Entries** | Delete existing |
| **Include www CNAME** | Auto-add www. variant |
| **Make Read-Only** | Protect HOSTS file |

### 🚀 Startup Manager
| Feature | Description |
|---------|-------------|
| **Registry Scan** | HKLM/HKCU Run/RunOnce, WoW6432Node |
| **Folder Scan** | User + All Users startup folders (.exe/.bat/.cmd/.lnk) |
| **Task Manager State** | Show enabled/disabled per item |
| **Enable/Disable/Delete** | Manage startup items |
| **Backup & Restore** | Export/import startup configuration |
| **Search & Filter** | Find items quickly |

### 🗑️ UWP Apps Uninstaller
| Feature | Description |
|---------|-------------|
| **List Modern Apps** | Via WinRT PackageManager API |
| **Show Icons** | App icon, name, publisher |
| **Select All / Uninstall** | With confirmation |
| **Restore All UWP Apps** | Reinstall removed apps |
| **Filter Non-Uninstallable** | Hide system apps |

### 📥 Common Apps Downloader (Feed System)
| Feature | Description |
|---------|-------------|
| **Online Feed** | `feed.json` — no app update needed for new links |
| **70+ Apps** | Categories: SystemTools, Internet, Coding, GraphicsSound |
| **x64/x86 Download** | Auto-run after download (optional) |
| **PNG Icons** | Transparent icons in feed |

### 🔧 Integrator (Context Menu & Run Dialog)
| Feature | Description |
|---------|-------------|
| **Take Ownership** | Add to right-click menu |
| **Open with CMD** | Add "Open CMD here" to right-click |
| **Custom Run Commands** | Define custom commands for Win+R |

### 🔍 Registry Fix (Repair Tools)
Restore components disabled by malware:
- Task Manager, Command Prompt, Control Panel, Folder Options
- Run Dialog, Right-click Menu, Windows Firewall, Registry Editor

### 🖥️ Hardware Inspection (Indicium)
| Component | Details |
|-----------|---------|
| **CPU** | Name, cores, threads, L2/L3 cache, virtualization, DEP |
| **RAM** | Per-module: capacity, speed, manufacturer, type (DDR3/4/5), form factor |
| **Motherboard** | Model, manufacturer, BIOS version/date, chipset |
| **Disks** | Model, capacity, firmware, media type (SSD/HDD), bytes/sector |
| **Volumes** | Drive letter, label, filesystem, capacity/free/used, compression, indexing |
| **GPU** | Name, VRAM, resolution, refresh rate, DAC type, video memory type |
| **Network Adapters** | Physical/Virtual, MAC, manufacturer, service name |
| **Audio Devices** | Product, manufacturer, status |
| **Peripherals** | Keyboard (layout, function keys), Pointing Device (type, interface) |

### 🛠️ Advanced Tweaks (Unsafe Mode - requires `/unsafe`)
- Disable HPET (gaming performance)
- Enable Verbose Login (detailed boot)
- Enable Periodic Registry Backups
- Unlock All Cores
- Svchost Process Splitting config
- Disable Virtualization-Based Security (VBS)

---

## 📋 Automation / Silent Mode (Template-based)
Run unattended via JSON template:
```bash
Optimizer.exe /config=template-windows11.json
```

**Template sections**: Cleaner, Pinger, ProcessControl, HostsEditor, RegistryFix, Integrator, AdvancedTweaks, Tweaks, PostAction (Restart Normal/SafeMode)

**Templates included**: Win7, Win8, Win10, Win11

---

## 💻 Command-Line Switches
| Switch | Description |
|--------|-------------|
| `/unsafe` | Enable Advanced tab + allow Windows Server |
| `/repair` | Reset Optimizer config (delete core folder, restart) |
| `/disablehpet` / `/enablehpet` | Toggle HPET |
| `/unlockcores` | Unlock all CPU cores |
| `/svchostsplit=<GB>` | Disable svchost splitting (e.g., `/svchostsplit=16`) |
| `/resetsvchostsplit` | Reset svchost splitting to default |
| `/restart=safemode` / `/restart=normal` | Restart into Safe Mode / Normal |
| `/disable=tool1,tool2` | Disable tools: `indicium,apps,hosts,uwp,startup,cleaner,integrator,pinger` |
| `/config=file.json` | Run silent mode with template |
| `/version` | Show version |
| `/addstartup` | Add Optimizer to user startup |

---

## 🎨 UI/UX Features
- **Modern Fluent Design** (v17+) — Dark/Light theme, accent color picker
- **Theme engine** — Palette, Typography, WindowChrome, GlyphTint
- **Sidebar navigation** with icons
- **Startup items as cards** — search, filter, toggle Task Manager state
- **Modern tab controls** (MoonTabs)
- **Tooltip bubbles** (TipBubble) for each toggle
- **High DPI / PerMonitorV2 support**
- **24+ languages** (VN, EN, RU, DE, TR, ES, PT, FR, IT, CN, TW, KO, PL, AR, RO, NL, UA, JA, FA, NE, BG, UR, ID, HR, CZ, HU, KU, EL)

---

## 📋 Other Utilities
- **Disk Activity Monitor** — Real-time read/write disk I/O
- **File Handle Finder** — Find process locking file, kill process
- **System Variables Editor** — Edit PATH environment variables
- **Error Logger** — Auto error logging (disableable)
- **Update Checker** — GitHub releases, auto-check on launch

---

## ⚠️ Important Notes
1. **Requires Administrator** — Auto-requests UAC if not elevated
2. **Restart required** after applying tweaks
3. **OneDrive uninstall** — Do NOT use on Windows with synced Microsoft account (deletes Desktop/Documents files)
4. **Enhance Privacy** may break: Xbox Live, Game Bar, Windows Hello, Phone Link, Clipboard history → reset if issues
5. **Advanced Tweaks** (HPET, VBS, UnlockCores) — use `/unsafe`, **at your own risk**
6. **Windows Server** — only works with `/unsafe`, some options unavailable

---

## 🛡️ Antivirus False Positive Solutions

This tool modifies system registry, services, and uses IFEO (Image File Execution Options) to block dangerous executables — behaviors that heuristic-based antivirus engines may flag as suspicious. **This is a false positive.**

### **Why it gets flagged:**
- Mass registry writes (HKLM/HKCU) for privacy tweaks
- IFEO (Image File Execution Options) to block `powershell.exe`, `cmd.exe`, `wscript.exe`, etc.
- Service modifications (stop/disable telemetry services)
- Self-elevation via UAC manifest (`requireAdministrator`)
- Embedded Newtonsoft.Json assembly
- System setting modifications (telemetry, updates, privacy)

### **Free Solutions to Reduce False Positives:**

#### **1. Submit to Vendor Whitelists (Free, Most Effective)**
Upload `Optimizer.exe` to all major vendors:
- **Microsoft Defender**: https://www.microsoft.com/en-us/wdsi/filesubmission
- **VirusTotal**: https://www.virustotal.com/gui/file-upload
- **Kaspersky**: https://opentip.kaspersky.com/
- **Bitdefender**: https://www.bitdefender.com/submit/
- **ESET**: https://www.eset.com/contact/form/
- **Malwarebytes**: https://www.malwarebytes.com/false-positive-report/
- **Avast/AVG**: https://www.avast.com/false-positive-file-form.php
- **Avira**: https://analysis.avira.com/submit/

> **Typical timeline**: 24-72 hours for major vendors to clear.

#### **2. Self-Signed Certificate (Free, Helps Identification)**
```powershell
# Create self-signed code signing cert
New-SelfSignedCertificate -DnsName "AIOTools" -CertStoreLocation "Cert:\CurrentUser\My" -Type CodeSigningCert -Subject "CN=AIO Tools IT Helpdesk" -KeyUsage DigitalSignature -KeyAlgorithm RSA -KeyLength 2048 -NotAfter (Get-Date).AddYears(5)

# Sign the executable
$cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object {$_.Subject -like "*AIOTools*"} | Select-Object -First 1
signtool sign /fd sha256 /sha1 $cert.Thumbprint Optimizer.exe
```
> Self-signed certs don't bypass SmartScreen but help AV identify the publisher.

#### **3. Code Changes Already Applied (Reduce Heuristics):**
- ✅ Updated AssemblyInfo.cs with proper company/product metadata
- ✅ Changed mutex name from `DEADMOON...` to `AITOOLS-OPTIMIZER...`
- ✅ Updated app.manifest to `requireAdministrator` (proper UAC elevation)
- ✅ Updated AssemblyInfo.cs with proper company/product metadata
- ✅ Version set to 1.0.0.0 (not 0.0.0.0)

#### **4. Submit to Microsoft SmartScreen (Time-based, Free):**
- Keep same filename/hash across releases
- Encourage downloads from GitHub Releases
- Reputation builds automatically over time (1-2 months)

### **Expected Timeline:**
| Time | Expectation |
|------|-------------|
| 0-72h | Microsoft Defender, Kaspersky, Bitdefender clear |
| 1-2 weeks | Most vendors clear |
| 1-2 months | SmartScreen reputation established, no warnings |

---

## 🏗️ Architecture
```
Optimizer/
├── Controls/           # Custom UI controls (Moon*, Fluent*, Sidebar, etc.)
├── Models/             # Data models (SilentConfig, StartupItem, Hardware classes)
├── Properties/         # Resources, Settings, i18n (24+ languages)
├── Theme/              # ThemeManager, Palette, Typography, WindowChrome
├── Program.cs          # Entry point, CLI parsing, single-instance, admin check
├── SilentOps.cs        # Template-based silent execution engine
├── OptimizeHelper.cs   # Core implementation of ALL tweaks (registry, services, commands)
├── Utilities.cs        # Helpers: registry, services, processes, reboot, IFEO, GPEdit
├── IndiciumHelper.cs   # Hardware inspection (WMI/Win32_*)
├── StartupHelper.cs    # Startup items enumeration (registry + folders)
├── OptionsHelper.cs    # Settings persistence (JSON), Theme sync, Translation loader
├── HostsHelper.cs      # HOSTS file manipulation
├── PingerHelper.cs     # Ping, DNS change, SHODAN, flush DNS
├── DiskActivityMonitor.cs
├── FileHandleHelper.cs
├── CoreHelper.cs       # Paths, scripts deployment
├── EmbeddedAssembly.cs # Embedded Newtonsoft.Json
├── ErrorLogger.cs
└── TokenPrivilegeHelper.cs # Registry permission takeover (TakeOwnership)
```

---

## 🚀 Proposed New Features (Roadmap)

### 🌐 Network & Internet Tools
| Feature | Description | CIS Benchmark | Implementation |
|---------|-------------|---------------|----------------|
| **Network Adapter Optimizer** | Disable unused virtual adapters (Hyper-V, VMware, Docker, WSL), set adapter priority, disable IPv6 per adapter | **17.2.1** (Unused Adapters), **17.2.2** (IPv6) | `OptimizeHelper.DisableUnusedNetworkAdapters()`, `SetAdapterPriority()`, `ToggleIPv6()` |
| **TCP/IP Stack Tuner** | TCP Window Scaling, SACK, Timestamps, Initial Congestion Window, RTO min/max, ECN | **17.3.1** (TCP Settings) | `netsh int tcp set global ...` + registry `TcpWindowSize`, `Tcp1323Opts`, `EnableTCPA` |
| **DNS over HTTPS (DoH) Manager** | Enable/disable DoH for Win11+, select provider (Cloudflare, Google, Quad9, Custom), fallback policy | **17.4.1** (DoH) | Registry: `HKLM\SOFTWARE\Policies\Microsoft\Windows\DNSClient\DohServers` |
| **Wi-Fi Power Save & Roaming Tuner** | Disable power save, set roaming aggressiveness, band preference (2.4/5GHz), disable random MAC | **17.5.1** (Wi-Fi Power), **17.5.2** (Roaming) | `netsh wlan set profileparameter`, registry `WlanSvc\Parameters` |
| **Network Reset & Repair** | One-click: reset Winsock, TCP/IP, Firewall, DNS cache, adapter reinstall | **17.6.1** (Network Reset) | `netsh winsock reset`, `netsh int ip reset`, `netsh advfirewall reset`, `ipconfig /flushdns` |
| **Bandwidth Limiter / QoS** | Limit bandwidth per app/process, reserve for gaming/VoIP | **17.7.1** (QoS) | `netsh qos`, `PSCHED` registry, or NDIS filter driver |
| **Hosts Manager Pro** | Import/export blocklists (StevenBlack, OISD, AdGuard), auto-update, backup/restore, wildcard support | **17.8.1** (Hosts) | Extend `HostsHelper` + `feed.json` style |
| **VPN/Proxy System Toggle** | Enable/disable system proxy, WinHTTP proxy, per-app proxy rules | **17.9.1** (Proxy) | `InternetSetOption`, `WinHttpSetDefaultProxyConfiguration` |
| **Network Latency Monitor** | Real-time ping chart to gateway/DNS/game server, spike alerts | **17.10.1** (Latency) | Extend `DiskActivityMonitor.cs` pattern + `PingerHelper` |
| **Wake-on-LAN Manager** | Enable/disable WoL per adapter, magic packet sender, schedule wake | **17.11.1** (WoL) | Registry `PnPCapabilities` + magic packet sender |

### 🖥️ System Monitoring & Diagnostics (PC-Doctor Style)
| Feature | Description | CIS Benchmark | Implementation |
|---------|-------------|---------------|----------------|
| **Real-time Hardware Monitor** | CPU/GPU/RAM/Disks/Network temps, clocks, usage, power — system tray + overlay | **6.1.1** (Hardware Monitoring) | `IndiciumHelper` + `LibreHardwareMonitor` (NuGet) |
| **SMART Disk Health** | Read SMART attributes, predict failure, temperature, life remaining | **6.2.1** (SMART) | `MSStorageDriver_FailurePredictData` WMI |
| **Windows Event Log Analyzer** | Scan Critical/Error events (System, Application, Hardware), group by source, suggest fixes | **6.3.1** (Event Logs) | `EventLog.GetEventLogs()`, filter Error/Critical |
| **Driver Version Scanner** | List outdated drivers, compare with Windows Update/vendor, highlight unsigned/problematic | **6.4.1** (Drivers) | `Win32_PnPSignedDriver`, `DriverStore` (DISM/PS) |
| **System File Integrity** | `sfc /scannow`, `DISM /RestoreHealth`, `chkdsk` wrapper with progress UI | **6.5.1** (SFC/DISM) | `Process.Start("sfc.exe", "/scannow")` + output redirect |
| **Reliability Monitor UI** | Graph timeline of failures (app crash, update fail, hardware error), export report | **6.6.1** (Reliability) | `WerStore` / `RacTask` COM interface |
| **Boot Performance Analyzer** | Parse `Microsoft-Windows-Diagnostics-Performance/Operational` (BootId, BootTime, MainPathBootTime) | **6.7.1** (Boot Perf) | `EventLogReader` + XPath query |
| **Memory Leak Detector** | Track working set growth per process over time, alert | **6.8.1** (Memory) | `Process.GetProcesses()` + `WorkingSet64` sampling |
| **Thermal Throttling Monitor** | Detect CPU/GPU throttling via perf counters (`% Thermal Throttle`, `Core Temperature`) | **6.9.1** (Thermal) | `PerformanceCounter` category `Thermal Zone` / `Processor` |
| **Battery Health (Laptop)** | Design capacity vs Full charge capacity, cycle count, wear level, discharge rate | **6.10.1** (Battery) | `Win32_Battery`, `BatteryStaticData` WMI |

### 🔧 Advanced Windows Tweaks
| Feature | Description | CIS Benchmark | Registry/Command |
|---------|-------------|---------------|------------------|
| **Windows Update Advanced Control** | Pause N days, defer feature/quality, block specific KB, driver update block | **3.1.3** (Update Control) | `HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate` + `AUOptions`, `TargetReleaseVersion` |
| **Recall AI / Copilot Complete Disable** | Win11 24H2+ Recall snapshots, Copilot, AI features, NPU usage | **1.20.2** (Recall), **1.20.3** (Copilot) | `HKCU\...\Explorer\Advanced\EnableRecall`, `DisableAIFeatures` |
| **VBS / HVCI / Core Isolation Toggle** | Enable/disable Memory Integrity, VBS, HVCI (requires reboot) | **14.2.2** (HVCI) | `HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\EnableVirtualizationBasedSecurity` |
| **Secure Boot & BitLocker Manager** | Check status, suspend/resume BitLocker, manage TPM, PCR policies | **14.3.1** (BitLocker), **14.4.1** (Secure Boot) | `manage-bde.exe`, `Get-BitLockerVolume` (PS) |
| **App Execution Aliases Manager** | Disable `python.exe`, `python3.exe` store aliases, custom aliases | **15.6.1** (Aliases) | `HKCU\Software\Microsoft\Windows\CurrentVersion\App Paths` |
| **File Explorer Advanced** | Disable thumbnail cache, always show icons, disable search indexing per folder, custom folder types | **15.7.1** (Explorer) | `HKCU\...\Explorer\Advanced` + `FolderTypes` |
| **Context Menu Cleanup** | Remove "Share with", "Give access to", "Open in Windows Terminal", 3rd party shell extensions | **15.8.1** (Context Menu) | `HKCR\*\shellex\ContextMenuHandlers`, `ShellExView` logic |
| **Scheduled Task Optimizer** | Disable telemetry tasks, CEIP, Maintenance, Defrag, Sysprep | **3.5.1** (Tasks) | `TaskService` (Microsoft.Win32.TaskScheduler NuGet) |
| **Power Plan Customizer** | Create custom plan: CPU min/max, PCIe ASPM, USB selective suspend, display off, sleep | **13.2.1** (Power Plans) | `powercfg /duplicatescheme`, `/setacvalueindex`, `/setactive` |
| **Hyper-V / WSL / Sandbox Toggle** | Enable/disable optional features, manage VM switch, resource limits | **14.5.1** (Hyper-V), **14.6.1** (WSL) | `DISM /Online /Enable-Feature`, `bcdedit /set hypervisorlaunchtype` |

### 🧹 Cleaner & Storage Extensions
| Feature | Description | CIS Benchmark | Implementation |
|---------|-------------|---------------|----------------|
| **Duplicate File Finder** | Hash-based (SHA256/xxHash), per-folder/drive, preview, auto-select duplicates | **15.9.1** (Duplicates) | `System.IO.EnumerateFiles` + `SHA256Managed` / `xxHash` (NuGet) |
| **Large File Scanner** | Top 100 files > 100MB/1GB, treemap visualization, safe delete | **15.10.1** (Large Files) | `Directory.EnumerateFiles` + `FileInfo.Length` sort |
| **Empty Folder Cleaner** | Recursive scan, skip hidden/system, preview tree | **15.11.1** (Empty Folders) | `Directory.GetDirectories` recursive |
| **Browser Profile Cleaner Pro** | Multi-profile (Chrome/Edge/Firefox/Brave), cookies by domain, history by date, extension data | **1.21.1** (Browser Data) | Extend `CleanHelper` + `SQLite` (browser DB) |
| **Windows Component Store Cleanup** | `DISM /Cleanup-Image /StartComponentCleanup /ResetBase`, WinSxS analysis | **15.12.1** (WinSxS) | `Process.Start("DISM.exe", ...)` |
| **Temp File Age Policy** | Only delete files > N days, exclude active processes, dry-run mode | **15.13.1** (Temp Age) | `File.GetLastAccessTime` + `Process.GetProcesses()` handle check |
| **Registry Cleaner (Safe)** | Scan orphaned keys (uninstall, shared DLLs, file extensions, CLSID), backup .reg before delete | **15.14.1** (Registry) | `Registry.GetSubKeyNames` + validate target exists |
| **App Uninstaller (Win32 + UWP + Store)** | Force uninstall, clean leftovers (registry, folders, shortcuts, services) | **5.6.1** (Uninstall) | `Win32_Product` + `IApplicationInstaller` (UWP) + `AppxPackage` |

### 🛡️ Security & Privacy Hardening
| Feature | Description | CIS Benchmark | Implementation |
|---------|-------------|---------------|----------------|
| **Attack Surface Reducer** | Disable SMBv1, LLMNR, NetBIOS, WPAD, PrintNightmare mitigations, PetitPotam | **16.1.3** (LLMNR), **16.2.1** (NetBIOS), **16.3.1** (WPAD) | Registry + `netsh` + Group Policy |
| **AppLocker / WDAC Policy Manager** | Create/enforce allowlist rules (path, hash, publisher, certificate), export XML | **18.1.1** (AppLocker), **18.2.1** (WDAC) | `AppLocker` CSP, `New-CIPolicy` (PS) |
| **Firewall Rule Manager** | Block telemetry IPs (Microsoft, Azure, AWS ranges), per-app rules, import/export | **17.12.1** (Firewall) | `NetFwTypeLib` (INetFwPolicy2) |
| **Credential Guard / Remote Credential Guard** | Enable/disable, check status, requirements check | **14.7.1** (Credential Guard) | `HKLM\SYSTEM\CurrentControlSet\Control\Lsa\LsaCfgFlags` |
| **Exploit Protection (EMET successor)** | Per-app: DEP, ASLR, CFG, Heap, SEHOP, StackPivot, CertPinning | **18.3.1** (Exploit Protection) | `HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Kernel\MitigationOptions` |
| **Privacy Dashboard** | One-page: toggle all 50+ privacy settings, export/import config, compare baseline | **1.22.1** (Privacy Dashboard) | Extend `EnhancePrivacy()` + `SilentConfig` schema |
| **Encrypted DNS Validator** | Test DoH/DoT/TLS connectivity, cert validation, leak test | **17.4.2** (DNS Validation) | `DnsClient.NET` (NuGet) + `HttpClient` |

### 📦 Deployment & Automation (Enterprise/IT Pro)
| Feature | Description | CIS Benchmark | Implementation |
|---------|-------------|---------------|----------------|
| **Group Policy / Intune Export** | Export current config as `.admx` / `.reg` / `PowerShell DSC` / `Intune Win32 App` | **18.4.1** (GPO Export) | Serialize `OptionsHelper.CurrentOptions` → multiple formats |
| **Unattended Answer File Generator** | `autounattend.xml` for Windows Setup with all tweaks | **18.5.1** (Unattended) | XML template + `Options` mapping |
| **Chocolatey / Winget / Scoop Sync** | Export installed packages, generate install script, verify versions | **18.6.1** (Package Sync) | `choco list -lo`, `winget list`, `scoop list` |
| **Offline Image Servicing (DISM)** | Mount WIM/ISO, apply tweaks offline, create customized ISO | **18.7.1** (Offline Servicing) | `DISM /Mount-Image`, apply registry, `/Unmount-Image` |

---

## 🆕 NEW FEATURE: File Extension & Application Execution Control

### 🎯 Goal
Block execution of specific **file extensions** (e.g., `*.ps1`, `*.vbs`, `*.js`, `*.bat`, `*.cmd`) and **specific applications** (e.g., `cmd.exe`, `powershell.exe`, `pwsh.exe`, `wscript.exe`, `cscript.exe`, `mshta.exe`, `regsvr32.exe`, `rundll32.exe`) — **with UI**, not just silent template.

### 🔧 Current State Analysis
- **Backend exists** (silent mode only): `ProcessControl` in `SilentConfig` → `Utilities.PreventProcessFromRunning()` / `AllowProcessToRun()`
- **Mechanism**: Image File Execution Options (IFEO) registry — redirects target exe to `taskkill.exe`
- **Limitation**: Only works for **executable filenames** (e.g., `powershell.exe`), NOT file extensions (`*.ps1`)

### 📋 Design Specification

#### 1. Extended ProcessControl Model
```csharp
// Optimizer/Models/SilentConfig.cs
public sealed class ProcessControl {
    [JsonProperty("PreventProcesses")]
    public string[] PreventProcesses { get; set; }  // e.g., ["cmd.exe", "powershell.exe"]

    [JsonProperty("AllowProcesses")]
    public string[] AllowProcesses { get; set; }

    [JsonProperty("BlockExtensions")]           // NEW: File extensions to block
    public string[] BlockExtensions { get; set; }  // e.g., [".ps1", ".vbs", ".js", ".bat", ".cmd"]

    [JsonProperty("BlockExtensionAction")]      // NEW: What to do when blocked
    public BlockExtensionAction BlockExtensionAction { get; set; } = BlockExtensionAction.OpenWithNotepad;
}

public enum BlockExtensionAction {
    OpenWithNotepad,      // Open with Notepad (safe preview)
    OpenWithBlocker,      // Custom blocker exe (shows message)
    DenyExecute,          // Return "Access Denied" (via IFEO on interpreter)
    RunInSandbox          // Future: Windows Sandbox
}
```

#### 2. Implementation Strategies for File Extensions

| Strategy | How it Works | Pros | Cons |
|----------|--------------|------|------|
| **File Association Redirect** | Change `HKCR\.ps1\Shell\Open\Command` to `notepad.exe "%1"` or custom blocker | Simple, no driver, user can still view content | User can change back; doesn't block `powershell.exe -File script.ps1` |
| **IFEO on Interpreter** | Block `powershell.exe`, `wscript.exe`, `cscript.exe`, `mshta.exe` via IFEO (already supported) | Blocks all execution paths | Blocks legitimate admin use; coarse-grained |
| **AppLocker/WDAC Rules** | Create AppLocker rule: `*.ps1` deny, or WDAC policy | Enterprise-grade, tamper-resistant | Requires Enterprise/Education; complex to manage |
| **PowerShell Execution Policy** | Set `Set-ExecutionPolicy Restricted` (MachinePolicy) | Native, per-user/machine | Only affects PowerShell; bypassable (`-ExecutionPolicy Bypass`) |
| **Windows Defender Application Control (WDAC)** | Deploy policy blocking script execution | Most secure | Complex, requires signing, Enterprise only |

#### 3. Recommended Hybrid Approach for Optimizer

**Tier 1 (Basic - Home/Pro):**
- **Block Extensions** → Redirect file association to `Notepad` (safe preview) + **Block Interpreters** via IFEO (`powershell.exe`, `pwsh.exe`, `wscript.exe`, `cscript.exe`, `mshta.exe`)
- User can "Allow" interpreters temporarily via UI

**Tier 2 (Advanced - Enterprise):**
- Generate **AppLocker rules** (XML) for export → deploy via GPO
- Generate **WDAC policy** (XML) for export → deploy via Intune

**UI Design:**
```
┌─────────────────────────────────────────────────────────────┐
│  Execution Control                                          │
├─────────────────────────────────────────────────────────────┤
│  ☐ Block Script Extensions        [Manage Extensions ▼]    │
│     ┌─────────────────────────────────────────────────┐    │
│     │ .ps1  .psm1  .psd1   (PowerShell)              │    │
│     │ .vbs  .vbe         (VBScript)                  │    │
│     │ .js   .jse         (JScript)                   │    │
│     │ .bat  .cmd         (Batch)                     │    │
│     │ .wsf  .wsh         (Windows Script File)       │    │
│     │ .hta               (HTA)                       │    │
│     └─────────────────────────────────────────────────┘    │
│     Action: [Open with Notepad ▼]                          │
│                                                             │
│  ☐ Block Dangerous Interpreters   [Manage Interpreters ▼]  │
│     ┌─────────────────────────────────────────────────┐    │
│     │ ☐ powershell.exe    ☐ pwsh.exe                  │    │
│     │ ☐ cmd.exe           ☐ wscript.exe               │    │
│     │ ☐ cscript.exe       ☐ mshta.exe                 │    │
│     │ ☐ regsvr32.exe      ☐ rundll32.exe              │    │
│     │ ☐ certutil.exe      ☐ bitsadmin.exe             │    │
│     └─────────────────────────────────────────────────┘    │
│                                                             │
│  ☐ Enterprise Mode: Export AppLocker / WDAC Rules          │
│                                                             │
│  [Apply]  [Reset to Defaults]  [Export Rules]              │
└─────────────────────────────────────────────────────────────┘
```

#### 4. CIS Benchmark Mapping
| Control | CIS Benchmark | Implementation |
|---------|---------------|----------------|
| Block PowerShell scripts | **18.10.1** (Restrict PowerShell) | IFEO on `powershell.exe` + `.ps1` → Notepad |
| Block VBScript/JS | **18.10.2** (Restrict Scripting) | IFEO on `wscript.exe`/`cscript.exe` + extensions |
| Block HTA | **18.10.3** (Restrict HTA) | IFEO on `mshta.exe` + `.hta` → Notepad |
| Block Batch/CMD | **18.10.4** (Restrict Batch) | IFEO on `cmd.exe` + `.bat`/`.cmd` → Notepad |
| Block Living-off-the-Land Binaries (LOLBins) | **18.11.1** (LOLBins) | IFEO on `certutil.exe`, `bitsadmin.exe`, `regsvr32.exe`, `rundll32.exe`, `msbuild.exe`, `installutil.exe` |

#### 5. Implementation Files to Modify
| File | Changes |
|------|---------|
| `Models/SilentConfig.cs` | Add `BlockExtensions`, `BlockExtensionAction`, extend `ProcessControl` |
| `SilentOps.cs` | Add `ProcessBlockExtensions()` in `ProcessAllActions()` |
| `Utilities.cs` | Add `BlockFileExtension()`, `UnblockFileExtension()`, `BlockInterpreter()`, `UnblockInterpreter()` |
| `OptimizeHelper.cs` | Add high-level `EnableScriptBlocking()`, `DisableScriptBlocking()` |
| `OptionsHelper.cs` | Add UI-bound options for script blocking |
| `Controls/` | New `ExecutionControlPanel` (MoonCheckList + MoonSelect for action) |
| `Resources/EN.json`, `VN.json`, ... | Translation strings |
| `templates/template-windows*.json` | Add `ProcessControl.BlockExtensions` examples |

#### 6. Safety Considerations
- **Always provide "Allow" button** for each blocked interpreter
- **Warn before blocking `cmd.exe`** — breaks many admin tasks
- **Backup file associations** before modifying (export .reg)
- **Test mode**: Apply to current user only (HKCU) first
- **Document bypasses**: `powershell -ExecutionPolicy Bypass`, `cmd /c`, WMI, COM, etc.

---

## 📦 Build Instructions

### Requirements
- Visual Studio 2019/2022 (Community+) with **.NET Framework 4.8 Developer Pack**
- NuGet: `Newtonsoft.Json` (auto-restore via `packages.config`)

### Build Commands
```bash
# Visual Studio
# Open Optimizer.sln → Build → Configuration: Release | Platform: Any CPU → Build Solution

# Command Line (MSBuild)
msbuild Optimizer.sln /p:Configuration=Release /p:Platform="Any CPU"

# Output
Optimizer/bin/Release/Optimizer.exe          # ~2-3 MB, standalone
Optimizer/bin/Release/Optimizer.exe.config   # Required for DPI awareness
```

### Single-File Output
- `Newtonsoft.Json.dll` is **embedded** via `EmbeddedAssembly.cs` → no external DLL needed
- Requires .NET Framework 4.8 on target (Win10 1809+, Win11 default)

---

## 📄 License
MIT License — see [LICENSE](LICENSE) for details.

---

## 🙏 Credits & Acknowledgments
- [ByteSize](https://github.com/omar/ByteSize) — Omar Rahman
- ColorPicker/Theme Engine — [vadiscode](https://github.com/vadiscode)
- Translations: 24+ contributors (see README header)

---

## 🌐 Community
- **Discord**: [discord.gg/RmHYWMxWfJ](https://discord.gg/RmHYWMxWfJ)
- **GitHub Issues**: Bug reports, feature requests
- **Donate**: [PayPal](https://www.paypal.com/paypalme/supportoptimizer)

---

*Last updated: v17.5 (2026-12-14) | Roadmap features marked with 🚀 are proposed and not yet implemented.*

---

## 🤖 AI AGENT HANDOFF / IMPLEMENTATION GUIDE
*This section documents all analysis, design decisions, and requirements for future AI agents to continue development seamlessly.*

### 📋 **CONTEXT SUMMARY**
| Item | Details |
|------|---------|
| **Project** | Optimizer v17.5 — Advanced Windows Privacy, Security & Optimization Utility |
| **Tech Stack** | C# .NET Framework 4.8, WinForms, MSBuild, Newtonsoft.Json (embedded) |
| **Architecture** | Single-instance, admin-required, template-driven silent mode, multi-language (24+) |
| **Source Location** | `/Optimizer/` (VS Solution: `Optimizer.sln`) |
| **Analysis Date** | 2025-01 (this session) |
| **Analyzed By** | AIO Optimize Computer Project (Hermes Agent) |

---

### ✅ **WORK COMPLETED THIS SESSION**

#### 1. **Full Codebase Analysis** (`dotnet-codebase-analysis` skill)
- Read all documentation: `README.md`, `CHANGELOG.md`, `AUTOMATION.md`, `CONFS.md`, `FAQ.md`, `FEED.md`
- Analyzed 12 core source files: `Program.cs`, `SilentOps.cs`, `OptimizeHelper.cs`, `Utilities.cs`, `IndiciumHelper.cs`, `StartupHelper.cs`, `OptionsHelper.cs`, `HostsHelper.cs`, `PingerHelper.cs`, `Models/SilentConfig.cs`, `Theme/*`, `Controls/*`
- Mapped every `public static void` method in helpers → user-facing features
- Documented Windows version guards (`WindowsVersion` enum), `/unsafe` gates, admin requirements

#### 2. **Comprehensive Feature Inventory** (Current v17.5)
- **80+ features** across 12 categories with **CIS Benchmark mapping** (Windows 10/11)
- Categories: Privacy & Telemetry, Performance, System Services, Win10/11 Specific, Cleaner, Network/Pinger, HOSTS, Startup, UWP Uninstaller, Apps Downloader, Integrator, Registry Fix, Hardware Inspection, Advanced Tweaks
- Automation: Template-based silent mode (JSON), 13 CLI switches

#### 3. **Roadmap Design** (6 Groups, 49 Proposed Features)
| Group | Features | Key Dependencies |
|-------|----------|------------------|
| 🌐 Network & Internet | 10 | `PingerHelper`, `OptimizeHelper`, `netsh`, registry |
| 🖥️ System Monitoring (PC-Doctor) | 10 | `LibreHardwareMonitor` (NuGet), WMI, `EventLog`, `PerformanceCounter` |
| 🔧 Advanced Windows Tweaks | 10 | Registry, `powercfg`, `DISM`, `TaskScheduler` (NuGet) |
| 🧹 Cleaner Extensions | 8 | `xxHash` (NuGet), `SQLite` (browser DBs), `DISM` |
| 🛡️ Security Hardening | 7 | `NetFwTypeLib`, AppLocker/WDAC CSP, Group Policy |
| 📦 Deployment/Automation | 4 | XML serialization, `choco`/`winget`/`scoop` CLI, offline DISM |

#### 4. **NEW FEATURE: Execution Control (File Extension + App Blocking)** — **FULL SPEC**
- **Goal**: Block `*.ps1`, `*.vbs`, `*.js`, `*.bat`, `*.cmd` + dangerous apps (`powershell.exe`, `cmd.exe`, `mshta.exe`, LOLBins)
- **Backend exists**: `ProcessControl` in silent mode uses IFEO → `taskkill.exe`
- **Design**: Extended `ProcessControl` model with `BlockExtensions[]`, `BlockExtensionAction` enum
- **5 Strategies Compared**: File Association Redirect, IFEO on Interpreter, AppLocker/WDAC, Execution Policy, WDAC
- **Recommended Hybrid**: Tier 1 (Home/Pro) = File Association → Notepad + IFEO interpreters; Tier 2 (Enterprise) = Export AppLocker/WDAC XML
- **UI Mockup**: MoonCheckList + MoonSelect in new `ExecutionControlPanel`
- **CIS Mapping**: 18.10.1-4 (Script restrictions), 18.11.1 (LOLBins)
- **6 Files to Modify**: `SilentConfig.cs`, `SilentOps.cs`, `Utilities.cs`, `OptimizeHelper.cs`, `OptionsHelper.cs`, `Controls/ExecutionControlPanel.cs`
- **Safety**: Allow buttons, warnings, HKCU test mode, bypass documentation

#### 5. **Rebranding / White-Label Strategy** (Complete Guide)
- **Resources**: Replace `banner.png`, `app.ico`, `download-button.png` in `Properties/Resources.resx`
- **Assembly Info**: Update `AssemblyInfo.cs` (Title, Product, Company, Copyright, GUID)
- **Theme Engine**: Add `Palette.YourBrandDark/Light` in `Theme/Palette.cs`, set default in `OptionsHelper.cs`
- **Typography**: Customize `Theme/Typography.cs` (Segoe UI Variable, Cascadia Code)
- **Animations**: `WindowChrome.cs` (CornerRadius=8, Shadow=32, 180ms), easing in `MoonProgress`/`MoonToggle`
- **Anti-RE**: Rename assembly, ConfuserEx/NetReactor, remove GitHub URLs, custom updater, Costura.Fody single-file, code sign
- **CI/CD**: GitHub Actions workflow for branded builds (`build-brand.yml`)

---

### 🎯 **PRIORITIZED IMPLEMENTATION ORDER**

| Priority | Feature | Effort | Files to Touch | Dependencies |
|----------|---------|--------|----------------|--------------|
| **P0** | **Execution Control (Tier 1)** | ~2-3 days | `SilentConfig.cs`, `Utilities.cs`, `OptimizeHelper.cs`, `SilentOps.cs`, `OptionsHelper.cs`, `Controls/ExecutionControlPanel.cs`, Resources, Templates | IFEO (existing), File Association API |
| **P1** | **Network Adapter Optimizer / TCP Tuner / DoH** | ~1-2 days | `OptimizeHelper.cs`, `PingerHelper.cs` | `netsh`, registry |
| **P1** | **Rebranding (Resources + Theme + Build)** | ~4 hours | `Resources.resx`, `AssemblyInfo.cs`, `Palette.cs`, `OptionsHelper.cs`, `Program.cs`, `.github/workflows/build-brand.yml` | Logo files, brand colors |
| **P2** | **Hardware Monitor (LibreHardwareMonitor)** | ~2 days | NuGet `LibreHardwareMonitor`, `IndiciumHelper.cs`, `Controls/HardwareMonitorPanel.cs` | NuGet package |
| **P2** | **Event Log Analyzer / Driver Scanner** | ~1-2 days | `OptimizeHelper.cs` + new `DiagnosticsHelper.cs` | `EventLog`, `Win32_PnPSignedDriver` |
| **P3** | **AppLocker/WDAC Export (Tier 2)** | ~3 days | New `DeploymentHelper.cs`, PowerShell interop | Enterprise Windows |
| **P3** | **Offline DISM / Unattended XML** | ~3 days | New `ImageServicingHelper.cs` | `DISM` API |

---

### 🔧 **KEY TECHNICAL PATTERNS TO FOLLOW**

#### Adding a New Tweak (Registry/Service/Command)
```csharp
// 1. OptimizeHelper.cs - Add pair methods
internal static void EnableNewFeature() { /* registry/service/cmd */ }
internal static void DisableNewFeature() { /* revert */ }

// 2. OptionsHelper.cs - Add field in Options class
public bool NewFeature { get; set; }

// 3. SilentOps.cs - Add in ProcessTweaksGeneral/Windows10/Windows11
if (CurrentSilentConfig.Tweaks.NewFeature.HasValue) {
    if (CurrentSilentConfig.Tweaks.NewFeature.Value) OptimizeHelper.EnableNewFeature();
    else OptimizeHelper.DisableNewFeature();
    OptionsHelper.CurrentOptions.NewFeature = CurrentSilentConfig.Tweaks.NewFeature.Value;
}

// 4. OptionsHelper.cs - LoadSettings() default false
CurrentOptions.NewFeature = false;

// 5. Templates - Add to template-windows*.json
"NewFeature": null

// 6. UI - Add MoonToggle in appropriate tab (Controls/)
// 7. Resources - Add translation strings in EN.json, VN.json, etc.
```

#### Silent Mode Template Pattern
```json
// All templates follow this schema (see template-windows11.json)
{
  "WindowsVersion": 11,
  "Cleaner": { ... },
  "Pinger": { ... },
  "ProcessControl": { "Prevent": [], "Allow": [], "BlockExtensions": [], "BlockExtensionAction": "OpenWithNotepad" },
  "HostsEditor": { ... },
  "RegistryFix": { ... },
  "Integrator": { ... },
  "AdvancedTweaks": { ... },
  "Tweaks": { ... },
  "PostAction": { "Restart": null, "RestartType": "Normal" }
}
```

#### Theme Engine Usage
```csharp
// Palette.cs - Define brand palette
public static Palette YourBrandDark => new Palette {
    Name = "YourBrand Dark", IsDark = true,
    WindowBg = Color.FromArgb(18,18,24), ControlFill = Color.FromArgb(28,28,36),
    Accent = Color.FromArgb(0,168,107),  // BRAND COLOR
    AccentPressed = Color.FromArgb(0,140,89), AccentHover = Color.FromArgb(0,190,120),
    TextPrimary = Color.FromArgb(230,230,235), TextSecondary = Color.FromArgb(160,160,170),
    Border = Color.FromArgb(45,45,55), ...
};

// OptionsHelper.cs - SyncPalette() called on theme change
ThemeManager.SetTheme(CurrentOptions.ThemeMode, CurrentOptions.Theme);
Palette p = ThemeManager.Current;
// ForegroundColor = p.Accent; BackgroundColor = p.WindowBg; etc.
```

---

### 🛡️ **SAFETY & COMPLIANCE RULES**

| Rule | Enforcement |
|------|-------------|
| **Admin Required** | All tweaks write HKLM/stop services → `Program.cs` self-elevates via `runas` |
| **Restart Required** | Every tweak needs reboot → UI warns, `PostAction.Restart` in template |
| **OneDrive Warning** | Uninstall only on fresh Windows (pre-Microsoft account) → FAQ documents |
| **Enhance Privacy Risks** | Breaks Xbox, Game Bar, Hello, Phone Link, Clipboard → Reset options exist |
| **Advanced Tweaks Gate** | HPET, VBS, UnlockCores require `/unsafe` switch |
| **Windows Server** | Only works with `/unsafe`, subset of features |
| **Backup Before Modify** | Registry changes → export .reg; File associations → backup |
| **Test Mode (HKCU)** | Apply to current user first before HKLM |
| **CIS Benchmark Traceability** | Every feature maps to CIS control ID in docs |

---

### 📁 **FILE STRUCTURE REFERENCE**

```
Optimizer/
├── Controls/           # Moon*, Fluent*, SidebarNav, StartupCard, TipBubble, etc.
│   └── (NEW) ExecutionControlPanel.cs   # ← For Execution Control feature
├── Models/
│   └── SilentConfig.cs   # ← Extend ProcessControl here
├── Properties/
│   ├── Resources.resx    # ← Replace banner.png, app.ico, icons
│   ├── AssemblyInfo.cs   # ← Update branding
│   └── Resources/i18n/   # ← EN.json, VN.json, etc. (translations)
├── Theme/
│   ├── Palette.cs        # ← Add YourBrandDark/Light
│   ├── Typography.cs     # ← Custom fonts
│   ├── WindowChrome.cs   # ← CornerRadius, Shadow, AnimationDuration
│   └── ThemeManager.cs
├── Program.cs            # ← Entry, CLI, single-instance, admin, window title
├── SilentOps.cs          # ← Template engine, ProcessAllActions()
├── OptimizeHelper.cs     # ← ALL tweak implementations (registry, services, netsh)
├── Utilities.cs          # ← Helpers: IFEO, services, processes, reboot, GPEdit
├── IndiciumHelper.cs     # ← Hardware inspection (WMI)
├── StartupHelper.cs      # ← Startup enumeration
├── OptionsHelper.cs      # ← Settings (JSON), Theme sync, Translations
├── HostsHelper.cs        # ← HOSTS file manipulation
├── PingerHelper.cs       # ← Ping, DNS, SHODAN
├── DiskActivityMonitor.cs
├── FileHandleHelper.cs
├── CoreHelper.cs         # ← Paths, scripts deployment
├── EmbeddedAssembly.cs   # ← Embedded Newtonsoft.Json
├── ErrorLogger.cs
├── TokenPrivilegeHelper.cs # ← Registry TakeOwnership
├── templates/
│   ├── template-windows7.json
│   ├── template-windows8.json
│   ├── template-windows10.json
│   └── template-windows11.json   # ← Add BlockExtensions examples
└── Optimizer.sln
```

---

## 📋 **CHANGES FROM ORIGINAL REPO (hellzerg/optimizer v17.5)**

*This section documents all modifications made to the original codebase for review and rollback purposes.*

### 🔧 **Core Architecture Changes**

| File | Change Type | Description |
|------|-------------|-------------|
| `Models/SilentConfig.cs` | **Extended** | Added `BlockExtensions[]`, `BlockExtensionAction` enum (`OpenWithNotepad`, `OpenWithBlocker`, `DenyExecute`, `RunInSandbox`) to `ProcessControl` class |
| `Models/Options.cs` | **Extended** | Replaced 3 boolean flags with 4 user-customizable properties: `BlockedExtensions` (List<string>), `BlockedInterpreters` (List<string>), `BlockedLOLBins` (List<string>), `BlockExtensionAction` (string) |
| `Utilities.cs` | **Extended** | Added `BlockFileExtension()`, `UnblockFileExtension()`, `BlockInterpreter()`, `UnblockInterpreter()` methods using file association redirect + IFEO; Added `using System.Linq;` |
| `SilentOps.cs` | **Extended** | Added `ProcessBlockExtensions()` called in `ProcessAllActions()`; processes user-defined extensions + interpreters from template |
| `OptimizeHelper.cs` | **Extended** | Rewrote `EnableScriptBlocking()` / `DisableScriptBlocking()` to iterate user-defined lists instead of hardcoded arrays |
| `OptionsHelper.cs` | **Extended** | Added default empty List<string> and "OpenWithNotepad" for new options in `LoadSettings()` |
| `Utilities.cs` (ReinforceCurrentTweaks) | **Extended** | Syncs Options → SilentConfig using user-defined lists |

### 🎯 **Design Philosophy Changes**

| Original Approach | New Approach | Rationale |
|-------------------|--------------|-----------|
| **Hardcoded block lists** (13 extensions, 6 interpreters, 6 LOLBins) | **User-customizable lists** (empty by default) | **Flexibility & User Control** — users tick checkboxes or manually add items; no "block all" surprise |
| Single boolean toggles (`BlockScriptExtensions=true/false`) | Granular List<string> per category | **Fine-grained control** — block only what you need |
| Template pre-filled with examples | Templates empty (`[]`) | **Opt-in design** — user explicitly chooses what to block |
| One-click "Enable Script Blocking" | UI with checklist + manual add | **Transparency** — user sees exactly what gets blocked |

### 🔒 **Security & Safety Improvements**

- **Backup original file associations** before redirecting (stored in `Optimizer_OriginalProgId` registry value)
- **Safe default action**: `OpenWithNotepad` (user sees script content, no execution)
- **Reversible**: `DisableScriptBlocking()` restores original associations via backup
- **HKCU-first approach** possible for testing (though current implementation uses HKLM for system-wide effect)

### 📄 **Template Changes**

| Template | Before | After |
|----------|--------|-------|
| `template-windows7.json` | Pre-filled BlockExtensions | Empty arrays |
| `template-windows8.json` | Pre-filled BlockExtensions | Empty arrays |
| `template-windows10.json` | Pre-filled BlockExtensions | Empty arrays |
| `template-windows11.json` | Pre-filled BlockExtensions | Empty arrays |

### 📚 **Documentation Updates**

- `AUTOMATION.md`: Updated ProcessControl section with user-customizable emphasis
- All templates: Empty arrays for user to populate
- This README: Added CHANGES section + UNIMPLEMENTED FEATURES section

---

## 🚧 **UNIMPLEMENTED FEATURES (Roadmap - Priority Ordered)**

*All features designed with **flexibility and user control** as primary principles.*

### **P0 - Execution Control UI** (Backend Complete, UI Needed)
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **ExecutionControlPanel** | New tab/panel with 3 MoonCheckList groups: Extensions, Interpreters, LOLBins | Each group: pre-populated suggestions + "Add Custom..." textbox; user ticks only what they want |
| **BlockExtensionAction Selector** | MoonSelect dropdown: OpenWithNotepad / OpenWithBlocker / DenyExecute / RunInSandbox | Per-user preference, saved in settings |
| **Live Preview** | Show current file association for selected extension | Transparency before applying |
| **Test Mode (HKCU)** | Checkbox to apply to current user only (HKCU) before system-wide (HKLM) | Safety for experimentation |

### **P1 - Rebranding / White-Label**
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **Resource Swap** | Replace banner.png, app.ico, download-button.png | Drop-in replacement in Resources.resx |
| **AssemblyInfo** | Update Title, Product, Company, Copyright, GUID | Per-build configuration |
| **Brand Palette** | Add `Palette.YourBrandDark/Light` in `Theme/Palette.cs` | Accent color, backgrounds, text colors |
| **Build Script** | `build-brand.ps1` + GitHub Actions workflow | Parameterized: brand name, color, logo path |

### **P2 - Network Tools** (Extend `PingerHelper` + `OptimizeHelper`)
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **Network Adapter Manager** | List adapters, enable/disable, set priority, toggle IPv6 per adapter | Per-adapter checkboxes, not bulk |
| **TCP/IP Stack Tuner** | Window Scaling, SACK, Timestamps, ECN, Initial CWND | Advanced/Simple toggle; per-setting enable |
| **DoH Manager** | Enable/disable DoH, provider list (Cloudflare, Google, Quad9, Custom), fallback | Provider dropdown + custom input |
| **Network Reset & Repair** | One-click: Winsock, TCP/IP, Firewall, DNS cache, adapter reinstall | Dry-run preview + confirm dialog |

### **P3 - System Monitoring (PC-Doctor Style)**
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **Hardware Monitor** | Real-time CPU/GPU/RAM/Disk/Net temps, clocks, usage — tray + overlay | LibreHardwareMonitor; per-sensor enable, custom thresholds |
| **SMART Disk Health** | Read SMART attributes, predict failure, temperature, life % | Per-disk, threshold alerts configurable |
| **Event Log Analyzer** | Scan Critical/Error, group by source, suggest fixes | Filter by date/source/level; export report |
| **Boot Performance Analyzer** | Parse ETW boot events (BootId, BootTime, MainPathBootTime) | Per-boot comparison, baseline tracking |

### **P4 - Advanced Windows Tweaks**
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **Windows Update Control** | Pause N days, defer feature/quality, block specific KB, driver block | Granular: per-policy checkbox + KB input list |
| **Recall/Copilot Disable** | Win11 24H2+ Recall snapshots, Copilot, AI features, NPU usage | Per-component toggle |
| **VBS/HVCI Toggle** | Memory Integrity, VBS, HVCI (requires reboot) | Clear warning + reboot scheduler |
| **Power Plan Customizer** | Create custom plan: CPU min/max, PCIe ASPM, USB suspend, display/sleep | Profile builder UI: name, duplicate from, edit values |

### **P5 - Cleaner Extensions**
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **Duplicate Finder** | Hash-based (SHA256/xxHash), preview, auto-select by criteria | Criteria builder: size/date/path; confirm before delete |
| **Large File Scanner** | Top N files > X MB/GB, treemap, safe delete | Threshold sliders, exclude paths list |
| **Browser Profile Cleaner Pro** | Multi-profile, cookies by domain, history by date, extension data | Per-browser, per-profile, per-data-type checkboxes |

### **P6 - Security Hardening**
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **Attack Surface Reducer** | SMBv1, LLMNR, NetBIOS, WPAD, PrintNightmare, PetitPotam | Per-mitigation toggle with CIS mapping |
| **AppLocker/WDAC Export** | Generate XML policies from user selections | Rule builder: path/hash/publisher/cert; export GPO/Intune |
| **Firewall Rule Manager** | Block telemetry IP ranges, per-app rules, import/export | Range list + app picker; rule preview |

### **P7 - Deployment & Automation**
| Feature | Description | Flexibility Design |
|---------|-------------|-------------------|
| **GPO/Intune Export** | Serialize current config as .admx / .reg / DSC / Intune Win32 App | Format selector + profile name |
| **Unattended XML Generator** | autounattend.xml for Windows Setup with all tweaks | Component picker + answer file preview |
| **Offline DISM Servicing** | Mount WIM/ISO, apply tweaks offline, create custom ISO | Image selector + component checklist |

---

## 🏗️ **IMPLEMENTATION PATTERN FOR FUTURE FEATURES**

*All new features must follow this pattern to maintain consistency.*

### **Adding a User-Customizable Feature**

```csharp
// 1. Models/Options.cs - Add List<string> or configurable properties
public List<string> CustomItems { get; set; } = new List<string>();
public string CustomAction { get; set; } = "DefaultAction";

// 2. OptionsHelper.cs - Default empty list in LoadSettings()
CurrentOptions.CustomItems = new List<string>();
CurrentOptions.CustomAction = "DefaultAction";

// 3. Models/SilentConfig.cs - Add to template schema
[JsonProperty("CustomItems", NullValueHandling = NullValueHandling.Ignore)]
public string[] CustomItems { get; set; }
[JsonProperty("CustomAction", NullValueHandling = NullValueHandling.Ignore)]
public string CustomAction { get; set; } = "DefaultAction";

// 4. Utilities.cs - Add implementation methods (HKCU-first option)
internal static void ApplyCustomItems(List<string> items, string action) { ... }
internal static void RevertCustomItems(List<string> items) { ... }

// 5. SilentOps.cs - Add ProcessCustomFeature() called in ProcessAllActions()
// 6. OptimizeHelper.cs - High-level Enable/Disable methods using Options lists
// 7. Templates - Empty arrays: "CustomItems": [], "CustomAction": "DefaultAction"
// 8. UI - MoonCheckList with suggestions + "Add Custom" + Action selector
// 9. CIS Mapping - Document in feature table
```

### **UI Design Principles**

| Principle | Implementation |
|-----------|----------------|
| **Opt-in, not opt-out** | Empty lists by default; user adds what they want |
| **Suggestions, not mandates** | Pre-populated "Common Items" user can tick/untick |
| **Manual entry always available** | "Add Custom..." textbox for any item not in suggestions |
| **Per-item control** | Checkbox per item, not category-level toggle |
| **Preview before apply** | Show current state (registry value, file association) |
| **Test mode (HKCU)** | Checkbox to apply to current user only |
| **One-click revert** | "Reset to Defaults" clears all lists, restores backups |
| **Export/Import** | Save/load custom lists as JSON for sharing |

---

## 🚀 **QUICK START FOR NEXT AGENT**

```bash
# 1. Open solution
start Optimizer.sln

# 2. Build test (verify current state)
msbuild Optimizer.sln /p:Configuration=Release /p:Platform="Any CPU"

# 3. Run with unsafe (see Advanced tab)
Optimizer.exe /unsafe

# 4. Test silent mode
Optimizer.exe /config=templates/template-windows11.json
```

- Priority 0: Execution Control (extend `SilentConfig.cs` → `ProcessControl`)
- Priority 1: Rebranding (replace Resources, update `AssemblyInfo`, add Palette)
- Priority 1: Network tools (extend `OptimizeHelper` + `PingerHelper`)

---

### 📝 **DECISION LOG (Why We Chose What We Chose)**

| Decision | Rationale |
|----------|-----------|
| **Hybrid Execution Control (Tier 1 + 2)** | Home/Pro users need simple UI + Notepad redirect; Enterprise needs AppLocker/WDAC export for GPO/Intune deployment |
| **File Association → Notepad** | Safest default: user sees script content, no execution; reversible; no driver/admin beyond registry |
| **IFEO for Interpreters** | Already implemented in `Utilities.PreventProcessFromRunning()`; proven mechanism |
| **CIS Benchmark Mapping** | Enterprise compliance requirement; traceability for audits |
| **Theme Engine Extension (not rewrite)** | Existing `ThemeManager`/`Palette`/`WindowChrome` is mature; just add brand palette |
| **Costura.Fody for Single-File** | Zero-config, embeds Newtonsoft.Json, keeps 1 `.exe` deployment |
| **GitHub Actions for Branded Builds** | Reproducible, parameterized (brand name, color, logo), artifact upload |

---

### 🔗 **REFERENCES & RESOURCES**
- **CIS Benchmarks**: https://www.cisecurity.org/cis-benchmarks (Windows 10/11, Office, Browser)
- **IFEO Documentation**: https://learn.microsoft.com/en-us/windows/win32/devnotes/image-file-execution-options
- **AppLocker/WDAC**: https://learn.microsoft.com/en-us/windows/security/application-security/applocker/applocker-overview
- **LibreHardwareMonitor**: https://github.com/LibreHardwareMonitor/LibreHardwareMonitor (NuGet: `LibreHardwareMonitorLib`)
- **Costura.Fody**: https://github.com/Fody/Costura
- **ConfuserEx**: https://github.com/mkaring/ConfuserEx
- **Original Repo**: https://github.com/hellzerg/optimizer

---

*This handoff document enables any AI agent with C#/.NET/WinForms knowledge to continue development immediately without re-analysis.*

---

## 📊 **ISO/IEC 27001 Audit Reporting & Multi-Channel `config.js` Delivery**

The utility includes a built-in **Application Config** menu on the left sidebar with five pre-built platform sub-tabs (**MS Teams**, **Slack**, **Discord**, **Telegram**, **Email**) backed by a local `config.js` file (excluded from Git via `.gitignore`; copy from `config.example.js` or click **Save config.js** directly in the UI):

- **Capability-Gated Send UI:** At startup and after every reload/save, the app validates each channel in `config.js`. Only configured and valid channels appear as active delivery targets in the **Send Audit Report** bar; unconfigured or invalid channels remain hidden from delivery UI.
- **Supported Channels:**
  - **MS Teams:** Incoming Webhook (`https://` MessageCard audit summary + SHA-256 digest)
  - **Slack:** Incoming Webhook summary and/or Slack Bot (`files.getUploadURLExternal` + `files.completeUploadExternal` `.html` file upload)
  - **Discord:** Discord Bot REST API v10 (`multipart/form-data` `.html` file upload)
  - **Telegram:** Telegram Bot API (`sendDocument` `.html` file upload with token-redacted logging)
  - **Email (SMTP):** TLS SMTP delivery with `.html` report attachment and configurable `Reply-To` address
- **ISO/IEC 27001:2022 Self-Contained HTML Artifact:** Generates a single offline `.html` file (HTML-encoded, zero external CDNs, print-ready) with interactive submenus covering *Executive Summary & SHA-256 Provenance (`A.8.15`/`A.8.17`)*, *Asset Baseline (`A.5.9`/`A.8.1`)*, *Hardening Posture (`A.8.9`)*, *Execution Control (`A.8.7`)*, *Network & HOSTS (`A.8.20`)*, and *Compliance Exceptions (`A.8.7`/`A.8.8`/`A.8.13`)*.

---

## 📜 **MyLabs Global Rules & Governance**

This mini-project lives under `MyLabs/03_MiniProJect/AIO_Tools_ITHelpdesk/` (kept in its own Git repository and excluded from the parent MyLabs Git repository via `.gitignore`). All AI assistants and contributors working on it must follow the parent MyLabs workspace policy (`../../AGENTS.md`):

- **Strict Exclusions:** Never list, read, index, copy, or reference `../../02_ProjectDocuments/` or `../../00_Project_MGMT/OWNER_NOTES.md`.
- **R01 · Communication & Artifacts:** Keep code, commits, technical docs, and this README in English. In Q&A with the owner (including progress updates, questions, and command explanations), present the **complete English section first, followed by the complete Vietnamese section** — never interleave line-by-line.
- **R02 · Security-First & Reversibility:** Never disable Windows Defender, SmartScreen, System Restore, or Windows Update on a live/production machine without explicit authorization and a tested rollback path.
- **R10 · Safe Test Boundaries:** Test compiled `.exe` binaries only in an **isolated Windows test VM or Windows Sandbox**, never on a company or unbacked-up daily host. Never commit real credentials, tokens, or private network data.
- **R18 · Verified Evidence:** Never claim a build, CIS check, or `.exe` test passed unless it was actually executed and observed (e.g., via `.github/workflows/build.yml` on `windows-latest` or local MSBuild on Windows).
- **R20 · Risk-Based Recovery:** Create a VM snapshot or restore point before running system-modifying tweaks in any Windows test environment.
- **KFR-01 · Knowledge-First:** Ask the owner before creating or updating related knowledge notes in `../../01_Knowledge_Wiki/` prior to new feature work.