<p align="center">
  <img src="https://img.shields.io/badge/AIO%20Tools%20IT%20Helpdesk-v1.0.2-blue?style=for-the-badge&logo=windows&logoColor=white" alt="AIO Tools IT Helpdesk">
  <br>
  <img src="https://img.shields.io/badge/Windows-7%2F8%2F10%2F11-blue?style=flat-square&logo=windows&logoColor=white" alt="Windows Support">
  <img src="https://img.shields.io/badge/.NET%20Framework-4.8-purple?style=flat-square&logo=.net&logoColor=white" alt=".NET Framework 4.8">
  <img src="https://img.shields.io/badge/License-MIT-green?style=flat-square" alt="MIT License">
  <img src="https://img.shields.io/badge/Language-English%20%7C%20Vietnamese-orange?style=flat-square&logo=googletranslate&logoColor=white" alt="Languages">
</p>

<p align="center">
  <a href="https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/releases/latest">
    <img src="https://img.shields.io/badge/Download-Latest%20Release-brightgreen?style=for-the-badge&logo=github&logoColor=white" alt="Download">
  </a>
  <a href="mailto:phuong.nguyenxnk@gmail.com">
    <img src="https://img.shields.io/badge/Contact-Email-red?style=flat-square&logo=gmail&logoColor=white" alt="Email">
  </a>
  <a href="https://wa.me/84968677889">
    <img src="https://img.shields.io/badge/WhatsApp-0968677889-green?style=flat-square&logo=whatsapp&logoColor=white" alt="WhatsApp">
  </a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/nguyenthephuong/AIO_Tools_ITHelpdesk/main/assets/logo.png" alt="AIO Tools IT Helpdesk Logo" width="200">
</p>

<h1 align="center">AIO Tools IT Helpdesk</h1>
<h3 align="center">Advanced Windows Privacy, Security & System Optimization Utility for IT Professionals</h3>

<p align="center">
  <strong>Version 1.0.2</strong> | <strong>Default Language:</strong> English | <strong>Tiếng Việt:</strong> Có sẵn (Chuyển đổi trong Settings)
</p>

---

## 🎯 Project Introduction

**AIO Tools IT Helpdesk** là bộ công cụ toàn diện (All-in-One) được thiết kế riêng cho **IT Helpdesk, System Administrator, Network Administrator** và **IT Support** để quản trị, tối ưu hóa, bảo mật và giám sát hệ thống Windows một cách hiệu quả nhất.

### 🎯 Mục tiêu dự án
- **Tự động hóa** các tác vụ quản trị Windows lặp lại hàng ngày
- **Bảo mật tối đa** cho endpoint Windows (Privacy, Telemetry, Execution Control)
- **Giám sát mạng** real-time: quét thiết bị, giám sát kết nối, phát hiện mối đe dọa
- **Tối ưu hiệu suất** hệ thống: dọn dẹp, tinh chỉnh registry, services, network
- **Tuân thủ tiêu chuẩn**: CIS Benchmarks, ISO 27001 audit reporting
- **Automation**: Chạy silent mode qua template JSON cho deployment hàng loạt

### 🎯 Đối tượng sử dụng
- **IT Helpdesk / IT Support** - Xử lý sự cố nhanh, dọn dẹp máy user
- **System Administrator** - Hardening, monitoring, deployment hàng loạt
- **Network Administrator** - Quét mạng, giám sát thiết bị, phân tích lưu lượng
- **Security Analyst** - Execution control, audit reporting, ISO 27001 compliance
- **Managed Service Provider (MSP)** - Deployment hàng loạt qua silent template

---

## 🎯 Version Information

| Version | Release Date | Key Changes |
|---------|--------------|-------------|
| **1.0.2** | 2025-12-18 | Network Scanner, Advanced Network Monitoring, Local IP Scanner |
| **1.0.1** | 2025-12-15 | Multi-language (EN/VI), Execution Control UI, ISO 27001 Report |
| **1.0.0** | 2025-12-10 | Baseline release: Privacy, Performance, Cleanup, Execution Control |

> **Chính sách**: Không loại bỏ bất kỳ tính năng nào khi nâng cấp phiên bản mới. Muốn bỏ tính năng nào phải có xác nhận từ Admin.

---

## 🌐 Language Support (v1.0.1+)
| Tính năng | Chi tiết |
|-----------|----------|
| **Ngôn ngữ mặc định** | English |
| **Ngôn ngữ hỗ trợ** | English, Vietnamese (Tiếng Việt) |
| **Chuyển đổi** | Options → Language → English / Tiếng Việt |
| **Lưu trữ** | Tự động lưu config, giữ nguyên sau restart |
| **Phạm vi** | Toàn bộ UI, tooltip, message, help, error |

> **Lưu ý**: Chuyển đổi ngôn ngữ cần restart ứng dụng để áp dụng đầy đủ. System-level messages (UAC, Windows dialogs) giữ nguyên ngôn ngữ hệ thống.

---

## 🔴 Version 1.0.2 - Network Scanner & Monitoring (Mới nhất)

### 🔴 CRITICAL - Network Monitoring & Visibility

| Feature | Why Needed | Implementation Hint |
|---------|------------|---------------------|
| **Real-time Network Adapter Monitor** | Bandwidth/utilization per NIC, detect saturation | `NetworkInterface.GetAllNetworkInterfaces()` + `IPv4InterfaceStatistics` |
| **Active Connections Viewer** | Netstat-like: TCP/UDP, PID, process name, remote IP:port | `IPGlobalProperties.GetActiveTcpConnections()` + `GetProcessById()` |
| **Listening Ports Scanner** | Detect unauthorized services, compare to baseline | `IPGlobalProperties.GetActiveTcpListeners()` |
| **ARP Table Monitor** | Detect ARP poisoning, MAC spoofing | `GetIpNetTable` (iphlpapi.dll) |
| **DNS Cache Viewer/Flusher** | Troubleshoot resolution, detect poisoning | `DnsGetCacheDataTable` or `ipconfig /displaydns` parsing |
| **Bandwidth Usage per Process** | Identify bandwidth hogs | `NetIOCounters` per process (requires ETW/NDIS) |
| **Wireless Signal/Channel Analyzer** | Optimize WiFi, detect interference | `WlanGetAvailableNetworkList` (wlanapi.dll) |

### 🔍 Local Network Scanner (v1.0.2 - Advanced Network Scan)

> ⚠️ **Status**: Core scan functionality implemented. Full device identification requires additional implementation.

| Feature | Description | Implementation | Status |
|---------|-------------|----------------|--------|
| **Local IP Range Scan** | Scan local subnet (e.g., 192.168.1.0/24) for active hosts | `Ping` + `ARP` + parallel async | ✅ Implemented |
| **Device Discovery** | Discover all devices on network (IoT, printers, phones, PCs) | ARP + NetBIOS + mDNS + UPnP + SNMP | ⚠️ Partial - ARP only |
| **Device Identification** | Show device name, manufacturer (via MAC OUI), OS fingerprint | MAC OUI lookup + NetBIOS + MDNS + SNMP | ⚠️ Partial - Basic OUI lookup |
| **Online Duration Tracking** | Track how long each device has been online | Periodic ARP/Ping + timestamp logging | ⚠️ Not implemented |
| **Device Details Panel** | IP, MAC, Hostname, Vendor, OS, Open Ports, Services, Response Time | Aggregated from scan results | ⚠️ Partial - No UI yet |
| **Network Topology Map** | Visual map of network connections | Graph visualization | ⚠️ Not implemented |
| **New Device Alert** | Notify when unknown device joins network | MAC tracking + notification | ⚠️ Not implemented |
| **Offline Device Detection** | Detect when known device goes offline | Periodic polling + alert | ⚠️ Not implemented |
| **Bandwidth per Device** | Per-device bandwidth usage (if router supports) | SNMP / Router API / NetFlow | ⚠️ Not implemented |
| **Port Scanner per Device** | Quick port scan on discovered devices | Parallel TCP SYN scan (top 1000 ports) | ⚠️ Not implemented |
| **Service Detection** | Identify services running on open ports | Banner grabbing + service fingerprinting | ⚠️ Not implemented |
| **Vulnerability Hints** | Flag devices with known vulnerable services/ports | CVE database cross-reference | ⚠️ Not implemented |
| **Export Reports** | CSV/JSON/HTML export for documentation | Export functionality | ⚠️ Not implemented |

### 📊 Admin-Focused Device Information

| Information | Source | Use Case |
|-------------|--------|----------|
| **Device Name / Hostname** | NetBIOS, mDNS, DNS, DHCP | Identify device purpose |
| **Manufacturer / Vendor** | MAC OUI lookup (IEEE database) | Identify device type (Apple, Samsung, Cisco, etc.) |
| **MAC Address** | ARP table | Unique identifier |
| **IP Address (IPv4/IPv6)** | ARP/DHCP/DNS | Network addressing |
| **Operating System** | TTL, TCP fingerprint, SNMP, WMI | OS identification |
| **Open Ports & Services** | Port scan + banner grab | Security audit |
| **Online Since / Uptime** | ARP timestamp + periodic polling | Track device availability |
| **Last Seen** | Last successful ping/ARP | Detect offline devices |
| **Response Time (RTT)** | Ping latency | Network health |
| **Signal Strength (WiFi)** | WLAN API / RSSI | WiFi optimization |
| **Channel / Frequency (WiFi)** | WLAN API | Interference detection |
| **SSID / BSSID** | WLAN API | Network mapping |
| **DHCP Lease Info** | DHCP server query / ARP | Lease management |

---

## 🏗️ Current Features (v1.0.2)

### 🛡️ Privacy & Telemetry
| Feature | Description | CIS Benchmark |
|---------|-------------|---------------|
| **Enhance Privacy** | Disable advertising ID, tailored experiences, speech/inking/typing, Find My Device, Timeline, Wi-Fi Sense, location tracking, Windows Hello, feedback, Phone Link, app permissions, error reporting, CEIP, SQM, AppCompat, AIT, Inventory, UAR | 1.8.1, 1.9.1-5, 18.9.1-2 |
| **Disable Telemetry Services** | Stop DiagTrack, diagnosticshub, dmwappushservice, DcpSvc, WdiServiceHost; block AutoLogger, SQMLogger | 1.8.1, 18.8.1 |
| **Disable Telemetry Tasks** | Disable scheduled telemetry tasks via batch + icacls deny SYSTEM | 1.8.1 |
| **Disable Cortana & Web Search** | Disable Cortana, cloud search, web search, Bing search, location for search | 1.10.1, 1.10.2 |
| **Disable Xbox Live & Game Bar** | Stop 5 Xbox services + scheduled tasks; disable GameDVR, GameBar | 1.11.1, 1.11.2 |
| **Disable Microsoft Store Updates** | Disable auto-download apps, consumer features, silent install | 18.2.1 |
| **Disable Office Telemetry (2016+)** | Disable Office telemetry via registry + batch | Office CIS 1.1 |
| **Disable Browser Telemetry** | Chrome, Firefox, Edge, Brave, Visual Studio, NVIDIA | Browser CIS |
| **Disable Sensor Services** | Stop SensrSvc, SensorService (caution on tablets) | 18.7.1 |
| **Disable Windows Ink** | Disable pen/ink data sharing | 1.9.3 |
| **Disable Cloud Clipboard** | Disable clipboard history/sync across devices | 18.9.3 |
| **Disable Spelling & Typing** | Disable data collection for spellcheck/typing | 1.9.3 |

### ⚡ Performance Tweaks
| Feature | Description | CIS Benchmark |
|---------|-------------|---------------|
| **Enable Performance Tweaks** | Reduce dump file size, disable Remote Assistance, shake-to-minimize, add Copy To/Move To context menu, optimize Multimedia SystemProfile | 2.3.1, 2.3.2 |
| **Disable Network Throttling** | Set NetworkThrottlingIndex = 0xFFFFFFFF | 17.1.1 |
| **Disable Superfetch/SysMain** | Stop SysMain service, disable prefetcher | 2.4.1 |
| **Disable HPET** | `bcdedit /deletevalue useplatformclock` | 2.5.1 |
| **Enable Gaming Mode** | Hardware-accelerated GPU scheduling (HwSchMode=2) | 2.6.1 |
| **Disable SMBv1 & SMBv2** | Disable server & client protocols | 16.1.1, 16.1.2 |
| **Disable NTFS Last Access** | `fsutil behavior set disablelastaccess 1` | 15.1.1 |
| **Enable UTC Time** | Set RealTimeIsUniversal = 1 | 12.1.1 |
| **Disable Modern Standby (S0ix)** | Disable Modern Standby on Win10/11 | 13.1.1 |

### 🔧 System Services & Features
| Feature | Description | CIS Benchmark |
|---------|-------------|---------------|
| **Disable Automatic Windows Updates** | AUOptions=2 (notify only), NoAutoReboot, DeliveryOptimization=0 | 3.1.1, 3.1.2 |
| **Exclude Drivers from Windows Update** | Prevent driver updates via Windows Update | 3.1.2 |
| **Disable Windows Defender Telemetry** | Disable MAPS/Spynet, sample submission, PUA protection | 4.1.1, 4.1.2 |
| **Disable Error Reporting (WER)** | Disable WerSvc, wercplsupport | 3.2.1 |
| **Disable System Restore** | Delete shadow copies, disable VSS service | 3.3.1 |
| **Disable Print/Fax/Media Player Services** | Stop Spooler, Fax, WMPNetworkSvc | 5.1.1, 5.2.1 |
| **Disable Search Service (WSearch)** | Stop Windows Search service | 5.5.1 |

### 🪟 Windows 10/11 Specific Tweaks
| Feature | Windows Version | CIS Benchmark |
|---------|----------------|---------------|
| **Enable Long Paths** (remove 260 char limit) | 10 | 15.2.1 |
| **Disable Start Menu Ads** | 10 | 1.9.6 |
| **Disable Quick Access History** | 10 | 15.3.1 |
| **Uninstall OneDrive** (complete removal) | 10 | 18.1.1 |
| **Disable Cloud Clipboard** | 10 | 18.9.3 |
| **Disable News & Interests** | 10 | 1.13.1 |
| **Taskbar Alignment** (Left/Center) | 11 | 1.15.1 |
| **Disable Widgets** | 11 | 1.16.1 |
| **Disable Chat (Teams)** | 11 | 1.17.1 |
| **Disable Snap Assist** | 11 | 1.18.1 |
| **Compact Mode (File Explorer)** | 11 | 15.5.1 |
| **Classic Menu** (restore right-click) | 11 | 15.6.1 |
| **Disable TPM Check** (allow Win11 upgrade) | 11 | 14.1.1 |
| **Disable Virtualization-Based Security (VBS)** | 11 | 14.2.1 |
| **Disable CoPilot AI** (Win11 + Edge) | 11 23H2+ | 1.20.1 |

### 🧹 Cleaner (System & Browser)
| Feature | Description |
|---------|-------------|
| **System Clean** | Temp files, BSOD minidumps, Error reports, Recycle Bin, IE cache |
| **Browser Clean** | Chrome, Firefox, Edge, Brave — Cache, Cookies, History, Session, Passwords (preview before delete) |
| **Size Estimation** | Estimates space to be freed before cleaning |

### 🌐 Pinger & Network Tools
| Feature | Description |
|---------|-------------|
| **Ping & Latency** | Ping IPs, measure latency |
| **SHODAN.io Search** | Search IP on SHODAN |
| **Quick DNS Change** | Cloudflare, OpenDNS, Quad9, Google, AdGuard, CleanBrowsing, Custom IPv4/IPv6 |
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
| **Folder Scan** | User + All Users startup folders |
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

### 🛡️ Execution Control (v1.0.1+)
- Block file extensions (.ps1, .vbs, .js, .bat, .cmd, .wsf, .hta, .scr, .reg, .inf)
- Block interpreters (powershell.exe, pwsh.exe, cmd.exe, wscript.exe, cscript.exe, mshta.exe, rundll32.exe, regsvr32.exe)
- Block LOLBins (certutil.exe, bitsadmin.exe, msbuild.exe, installutil.exe, reg.exe, schtasks.exe, wmic.exe)
- Action selector: OpenWithNotepad / OpenWithBlocker / DenyExecute
- Test Mode (HKCU only)
- Import/Export JSON settings

---

## 📋 Automation / Silent Mode (Template-based)
Run unattended via JSON template:
```bash
AIOToolsITHelpdesk.exe /config=template-windows11.json
```

**Template sections**: Cleaner, Pinger, ProcessControl, HostsEditor, RegistryFix, Integrator, AdvancedTweaks, Tweaks, PostAction (Restart Normal/SafeMode)

**Templates included**: Win7, Win8, Win10, Win11

---

## 💻 Command-Line Switches
| Switch | Description |
|--------|-------------|
| `/unsafe` | Enable Advanced tab + allow Windows Server |
| `/repair` | Reset config (delete core folder, restart) |
| `/disablehpet` / `/enablehpet` | Toggle HPET |
| `/unlockcores` | Unlock all CPU cores |
| `/svchostsplit=<GB>` | Disable svchost splitting (e.g., `/svchostsplit=16`) |
| `/resetsvchostsplit` | Reset svchost splitting to default |
| `/restart=safemode` / `/restart=normal` | Restart into Safe Mode / Normal |
| `/disable=tool1,tool2` | Disable tools: `indicium,apps,hosts,uwp,startup,cleaner,integrator,pinger` |
| `/config=file.json` | Run silent mode with template |
| `/version` | Show version (1.0.2) |
| `/addstartup` | Add AIO Tools IT Helpdesk to user startup |

---

## 🎨 UI/UX Features
- **Modern Fluent Design** — Dark/Light theme, accent color picker
- **Theme engine** — Palette, Typography, WindowChrome, GlyphTint
- **Sidebar navigation** with icons
- **Startup items as cards** — search, filter, toggle Task Manager state
- **Modern tab controls** (MoonTabs)
- **Tooltip bubbles** (TipBubble) for each toggle
- **High DPI / PerMonitorV2 support**
- **24+ languages** (EN, VN, RU, DE, TR, ES, PT, FR, IT, CN, TW, KO, PL, AR, RO, NL, UA, JA, FA, NE, BG, UR, ID, HR, CZ, HU, KU, EL)

### 🌐 Language Switching (v1.0.1+)
- **Default:** English
- **Switch:** Options → Language → English / Tiếng Việt
- **Restart required** for full application
- **Persisted** in user config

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
Upload `AIOToolsITHelpdesk.exe` to all major vendors:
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
signtool sign /fd sha256 /sha1 $cert.Thumbprint AIOToolsITHelpdesk.exe
```
> Self-signed certs don't bypass SmartScreen but help AV identify the publisher.

#### **3. Code Changes Already Applied (Reduce Heuristics):**
- ✅ Updated AssemblyInfo.cs with proper company/product metadata
- ✅ Changed mutex name from `DEADMOON...` to `AITOOLS-OPTIMIZER...`
- ✅ Updated app.manifest to `requireAdministrator` (proper UAC elevation)
- ✅ Updated AssemblyInfo.cs with proper company/product metadata
- ✅ Version set to 1.0.2.0 (not 0.0.0.0)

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
AIOToolsITHelpdesk/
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

## 📦 Build Instructions

### Requirements
- Visual Studio 2019/2022 (Community+) with **.NET Framework 4.8 Developer Pack**
- NuGet: `Newtonsoft.Json` (auto-restore via `packages.config`)

### Build Commands
```bash
# Visual Studio
# Open AIOToolsITHelpdesk.sln → Build → Configuration: Release | Platform: Any CPU → Build Solution

# Command Line (MSBuild)
msbuild AIOToolsITHelpdesk.sln /p:Configuration=Release /p:Platform="Any CPU"

# Output
AIOToolsITHelpdesk/bin/Release/AIOToolsITHelpdesk.exe          # ~2-3 MB, standalone
AIOToolsITHelpdesk/bin/Release/AIOToolsITHelpdesk.exe.config   # Required for DPI awareness
```

### Single-File Output
- `Newtonsoft.Json.dll` is **embedded** via `EmbeddedAssembly.cs` → no external DLL needed
- Requires .NET Framework 4.8 on target (Win10 1809+, Win11 default)

---

## 📄 License
MIT License — see [LICENSE](LICENSE) for details.

---

## 👨‍💻 Author & Contact

| Thông tin | Chi tiết |
|-----------|---------|
| **Tác giả** | **Nguyễn Thế Phương** |
| **Email** | **phuong.nguyenxnk@gmail.com** |
| **WhatsApp** | **+84 968 677 889** |
| **GitHub** | [github.com/nguyenthephuong](https://github.com/nguyenthephuong) |
| **Project** | [AIO Tools IT Helpdesk](https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk) |

---

## 💰 Donate / Ủng hộ dự án

Nếu bạn thấy dự án hữu ích, hãy ủng hộ để mình duy trì và phát triển thêm tính năng:

### 💎 Crypto Wallets
| Coin | Address / QR |
|------|--------------|
| **Bitcoin (BTC)** | `bc1qxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx` |
| **Ethereum (ETH/ERC20)** | `0xXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX` |
| **USDT (TRC20)** | `TXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX` |
| **USDT (ERC20)** | `0xXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX` |
| **BNB (BEP20)** | `0xXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX` |
| **Solana (SOL)** | `XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX` |

> **Lưu ý**: Địa chỉ ví crypto sẽ được cập nhật sau. Hiện tại có thể ủng hộ qua PayPal hoặc chuyển khoản ngân hàng.

### 💳 PayPal
[![PayPal Donate](https://img.shields.io/badge/Donate-PayPal-blue?style=for-the-badge&logo=paypal&logoColor=white)](https://www.paypal.com/paypalme/nguyenthephuong)

### 🏦 Chuyển khoản ngân hàng (Việt Nam)
| Ngân hàng | Số tài khoản | Chủ tài khoản |
|-----------|--------------|---------------|
| **Vietcombank** | `XXXXXXXXXXXXXX` | NGUYEN THE PHUONG |
| **Techcombank** | `XXXXXXXXXXXXXX` | NGUYEN THE PHUONG |
| **MB Bank** | `XXXXXXXXXXXXXX` | NGUYEN THE PHUONG |

> **Lưu ý**: Số tài khoản sẽ được cập nhật sau. Liên hệ qua Email/WhatsApp để được hỗ trợ.

---

## 🙏 Credits & Acknowledgments
- [ByteSize](https://github.com/omar/ByteSize) — Omar Rahman
- ColorPicker/Theme Engine — [vadiscode](https://github.com/vadiscode)
- [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) — Hardware monitoring
- Translations: 24+ contributors

---

## 🌐 Community & Support

| Platform | Link |
|----------|------|
| **GitHub Issues** | [Bug reports, Feature requests](https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/issues) |
| **GitHub Discussions** | [Q&A, General discussion](https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/discussions) |
| **Email Support** | phuong.nguyenxnk@gmail.com |
| **WhatsApp** | +84 968 677 889 |

---

## 📜 License
MIT License — see [LICENSE](LICENSE) for details.

---

## 📜 MyLabs Global Rules & Governance

This mini-project lives under `MyLabs/03_MiniProJect/AIO_Tools_ITHelpdesk/` (kept in its own Git repository and excluded from the parent MyLabs Git repository via `.gitignore`). All AI assistants and contributors working on it must follow the parent MyLabs workspace policy (`../../AGENTS.md`):

- **Strict Exclusions:** Never list, read, index, copy, or reference `../../02_ProjectDocuments/` or `../../00_Project_MGMT/OWNER_NOTES.md`.
- **R01 · Communication & Artifacts:** Keep code, commits, technical docs, and this README in English. In Q&A with the owner (including progress updates, questions, and command explanations), present the **complete English section first, followed by the complete Vietnamese section** — never interleave line-by-line.
- **R02 · Security-First & Reversibility:** Never disable Windows Defender, SmartScreen, System Restore, or Windows Update on a live/production machine without explicit authorization and a tested rollback path.
- **R10 · Safe Test Boundaries:** Test compiled `.exe` binaries only in an **isolated Windows test VM or Windows Sandbox**, never on a company or unbacked-up daily host. Never commit real credentials, tokens, or private network data.
- **R18 · Verified Evidence:** Never claim a build, CIS check, or `.exe` test passed unless it was actually executed and observed (e.g., via `.github/workflows/build.yml` on `windows-latest` or local MSBuild on Windows).
- **R20 · Risk-Based Recovery:** Create a VM snapshot or restore point before running system-modifying tweaks in any Windows test environment.
- **KFR-01 · Knowledge-First:** Ask the owner before creating or updating related knowledge notes in `../../01_Knowledge_Wiki/` prior to new feature work.

---

<div align="center">
  <strong>Made with ❤️ by Nguyễn Thế Phương</strong><br>
  <em>For IT Professionals, by IT Professionals</em><br><br>
  <img src="https://img.shields.io/github/stars/nguyenthephuong/AIO_Tools_ITHelpdesk?style=social" alt="GitHub Stars">
  <img src="https://img.shields.io/github/forks/nguyenthephuong/AIO_Tools_ITHelpdesk?style=social" alt="GitHub Forks">
  <img src="https://img.shields.io/github/watchers/nguyenthephuong/AIO_Tools_ITHelpdesk?style=social" alt="GitHub Watchers">
</div>

---

*Last updated: v1.0.2 (2025-12-18) | Network Scanner & Monitoring | Roadmap features marked with 🔴 are prioritized for next release.*