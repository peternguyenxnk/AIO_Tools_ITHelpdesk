using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Compact Portable Apps catalog: a small, pinned list of essential
    /// input-method / archiver / remote-support tools. Only UniKey and
    /// 7-Zip for Windows are bundled in the portable_apps folder of the
    /// release ZIP (staged and hash verified by
    /// scripts/package-release.ps1 from portable_apps/manifest.json)
    /// and can be copied offline. Every other item is an official-page
    /// link or a built-in-OS guide: this app never downloads or copies
    /// it. Nothing is ever run automatically.
    /// </summary>
    internal static class PortableAppsCatalog {
        internal enum Kind { Bundled, Download, Guide, Link }
        internal enum Platform { Windows, Mac }

        internal sealed class Entry {
            public string Id;
            public string Name;
            public string Version;
            public Platform Platform;
            public Kind Kind;
            // English source strings; the panel localizes through I18n.
            public string Description;
            public string Note;
            // Optional VI / zh-Hans overrides for entries whose wording
            // changed after the I18n table was written; the panel falls
            // back to I18n.T(Description/Note) when these are empty.
            public string DescriptionVi;
            public string DescriptionZh;
            public string NoteVi;
            public string NoteZh;
            public string SizeText;
            public string License;
            public string SourceName;
            public string OfficialPage;
            // Legacy download pins, kept for source compatibility only:
            // no entry populates them and nothing downloads any more.
            public string DownloadUrl;
            public string FileName;
            public string Sha256;
            public long SizeBytes;
            // Bundled items only: path under portable_apps next to the exe
            // (a folder for UniKey, the installer file for 7-Zip).
            public string BundledRelativePath;
            // Guide items only: optional Windows Settings URI to open.
            public string SettingsUri;
            public string Keywords;
            public bool Warning;
        }

        internal static readonly Entry[] Entries = {
            new Entry {
                Id = "unikey-win", Name = "UniKey", Version = "4.6 RC2 (build 230919)",
                Platform = Platform.Windows, Kind = Kind.Bundled,
                Description = "Vietnamese input method (Telex / VNI / VIQR). Portable: extract-free, runs as-is, no installation.",
                Note = "Bundled unmodified from the official site. Only ever get UniKey from unikey.org - look-alike sites bundle malware. Run only one Vietnamese input method at a time.",
                SizeText = "0.7 MB", License = "Free; input core under GPL",
                SourceName = "unikey.org",
                OfficialPage = "https://www.unikey.org/en/download.html",
                BundledRelativePath = "UniKey",
                Keywords = "unikey vietnamese telex vni go tieng viet bo go"
            },
            new Entry {
                Id = "evkey-win", Name = "EVKey", Version = "6.2.0",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Vietnamese input method with per-app exclusion. Official link only: download it yourself from the author's official release page.",
                DescriptionVi = "Bộ gõ tiếng Việt, loại trừ theo từng ứng dụng. Chỉ có link chính thức: hãy tự tải từ trang phát hành chính thức của tác giả.",
                DescriptionZh = "越南语输入法，支持按应用排除。仅提供官方链接：请自行从作者的官方发布页下载。",
                Note = "Not bundled: the project publishes no license file, so redistribution rights are unclear. Run only one Vietnamese input method at a time.",
                SizeText = "1.0 MB", License = "Free; no license file published",
                SourceName = "github.com/lamquangminh/EVKey",
                OfficialPage = "https://github.com/lamquangminh/EVKey/releases",
                Keywords = "evkey vietnamese telex go tieng viet bo go"
            },
            new Entry {
                Id = "7zip-win", Name = "7-Zip", Version = "26.06",
                Platform = Platform.Windows, Kind = Kind.Bundled,
                Description = "File archiver: creates 7z/ZIP (AES-256 optional), extracts RAR, ISO, TAR and more. The official x64 installer is bundled; copy it to your folder and run it there.",
                Note = "Bundled unmodified with its LGPL notice. Only ever get 7-Zip from 7-zip.org or the official GitHub releases.",
                SizeText = "1.6 MB", License = "LGPL-2.1+ (unRAR part has its own restriction)",
                SourceName = "7-zip.org",
                OfficialPage = "https://7-zip.org/",
                BundledRelativePath = "7-Zip\\7z2606-x64.exe",
                Keywords = "7zip 7-zip archive zip rar nen giai nen"
            },
            new Entry {
                Id = "pinyin-win", Name = "Microsoft Pinyin", Version = "Built into Windows",
                Platform = Platform.Windows, Kind = Kind.Guide,
                Description = "Chinese (Simplified) Pinyin input, already part of Windows - nothing to download. Add it under Settings > Time & language > Language & region > Add a language > Chinese (Simplified), then switch input with Win+Space.",
                Note = "Lightest and most common Chinese input on Windows. The language pack downloads from Microsoft through Windows itself.",
                SizeText = "0 MB", License = "Windows component",
                SourceName = "Windows Settings",
                OfficialPage = "https://support.microsoft.com/windows",
                SettingsUri = "ms-settings:regionlanguage",
                Keywords = "pinyin chinese microsoft input tieng hoa bo go trung quoc"
            },
            new Entry {
                Id = "rime-win", Name = "Rime Weasel", Version = "0.18.0",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Optional, highly customizable Chinese input method (schema-based). Official link only: download it yourself from the official release page. Needs installation and configuration; Microsoft Pinyin above is the simple default.",
                DescriptionVi = "Bộ gõ tiếng Hoa tùy biến cao (theo schema), tùy chọn. Chỉ có link chính thức: hãy tự tải từ trang phát hành chính thức. Cần cài đặt và cấu hình; Microsoft Pinyin ở trên là lựa chọn đơn giản mặc định.",
                DescriptionZh = "可选的高度可定制中文输入法（方案式）。仅提供官方链接：请自行从官方发布页下载。需要安装和配置；上方的 Microsoft 拼音是简单的默认选择。",
                Note = "Installer, not portable. Only needed if you want custom schemas/dictionaries.",
                SizeText = "12.6 MB", License = "GPL-3.0 (librime BSD-3-Clause)",
                SourceName = "github.com/rime/weasel",
                OfficialPage = "https://rime.im/download/",
                Keywords = "rime weasel chinese pinyin tieng hoa bo go"
            },
            new Entry {
                Id = "ultraviewer-win", Name = "UltraViewer", Version = "6.6.124",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Remote desktop / remote support for Windows. Link only: this app never bundles or downloads it - get it from the official page and check the address bar says ultraviewer.net.",
                Note = "REMOTE ACCESS SAFETY: anyone with your ID and password can control this PC. Never install or share the password because a stranger on the phone/email asked you to - that is a common scam. Close it when the session ends.",
                SizeText = "3.5 MB", License = "Free / paid plans; no redistribution",
                SourceName = "ultraviewer.net",
                OfficialPage = "https://www.ultraviewer.net/en/download.html",
                Warning = true,
                Keywords = "ultraviewer remote desktop support dieu khien tu xa"
            },
            new Entry {
                Id = "evkey-mac", Name = "EVKey for Mac", Version = "3.3.10",
                Platform = Platform.Mac, Kind = Kind.Link,
                Description = "Vietnamese input method for macOS. Official link only: download it yourself from the author's official release page. On the Mac it needs Accessibility permission (System Settings > Privacy & Security > Accessibility).",
                DescriptionVi = "Bộ gõ tiếng Việt cho macOS. Chỉ có link chính thức: hãy tự tải từ trang phát hành chính thức của tác giả. Trên Mac cần quyền Accessibility (System Settings > Privacy & Security > Accessibility).",
                DescriptionZh = "macOS 越南语输入法。仅提供官方链接：请自行从作者的官方发布页下载。在 Mac 上需要辅助功能权限（系统设置 > 隐私与安全性 > 辅助功能）。",
                Note = "Official link only - this app does not download or copy it. Not bundled: no license file is published.",
                SizeText = "1.0 MB", License = "Free; no license file published",
                SourceName = "github.com/lamquangminh/EVKey",
                OfficialPage = "https://github.com/lamquangminh/EVKey/releases",
                Keywords = "evkey mac macos vietnamese telex go tieng viet"
            },
            new Entry {
                Id = "unikey-mac", Name = "UniKey on Mac (built-in)", Version = "Built into macOS",
                Platform = Platform.Mac, Kind = Kind.Guide,
                Description = "There is no official standalone UniKey app for Mac: the UniKey input core has been built into macOS Vietnamese input since 2007. On the Mac: System Settings > Keyboard > Input Sources > Edit/+ > Vietnamese > Telex (or Simple Telex / VNI), then switch with Control+Space.",
                Note = "Beware of 'UniKey for Mac' download sites - they are not from the UniKey author.",
                SizeText = "0 MB", License = "macOS component (UniKey core GPL)",
                SourceName = "macOS System Settings",
                OfficialPage = "https://www.unikey.org/en/",
                Keywords = "unikey mac macos vietnamese telex go tieng viet"
            },
            new Entry {
                Id = "7zip-mac", Name = "7-Zip for Mac", Version = "26.06",
                Platform = Platform.Mac, Kind = Kind.Link,
                Description = "Official 7-Zip for macOS is a console (Terminal) build, .tar.xz, no graphical app: 7z2606-mac.tar.xz for Apple Silicon, 7z2606-mac-x64.tar.xz for Intel. Link only - pick the right file on the official release page.",
                Note = "For everyday archives, macOS Archive Utility already opens ZIP; use this only when you need 7z/RAR in Terminal.",
                SizeText = "1.0 MB", License = "LGPL-2.1+ (unRAR part has its own restriction)",
                SourceName = "github.com/ip7z/7zip",
                OfficialPage = "https://github.com/ip7z/7zip/releases/tag/26.06",
                Keywords = "7zip 7-zip mac macos archive zip rar nen"
            },
            new Entry {
                Id = "pinyin-mac", Name = "macOS Pinyin", Version = "Built into macOS",
                Platform = Platform.Mac, Kind = Kind.Guide,
                Description = "Chinese (Simplified) Pinyin input, already part of macOS - nothing to download. On the Mac: System Settings > Keyboard > Input Sources > Edit/+ > Simplified Chinese > Pinyin, then switch with Control+Space.",
                Note = "Lightest and most common Chinese input on a Mac.",
                SizeText = "0 MB", License = "macOS component",
                SourceName = "macOS System Settings",
                OfficialPage = "https://support.apple.com/mac",
                Keywords = "pinyin chinese mac macos input tieng hoa bo go"
            },
            new Entry {
                Id = "rime-mac", Name = "Rime Squirrel", Version = "1.1.2",
                Platform = Platform.Mac, Kind = Kind.Link,
                Description = "Optional, highly customizable Chinese input method for macOS 13+. Official link only: download it yourself from the official release page. Installing the .pkg on the Mac needs an administrator account; log out and back in afterwards.",
                DescriptionVi = "Bộ gõ tiếng Hoa tùy biến cao cho macOS 13+, tùy chọn. Chỉ có link chính thức: hãy tự tải từ trang phát hành chính thức. Cài file .pkg trên Mac cần tài khoản quản trị; đăng xuất rồi đăng nhập lại sau khi cài.",
                DescriptionZh = "适用于 macOS 13+ 的可选高度可定制中文输入法。仅提供官方链接：请自行从官方发布页下载。在 Mac 上安装 .pkg 需要管理员账户；安装后注销并重新登录。",
                Note = "Official link only - this app does not download or copy it. macOS Pinyin above is the simple default.",
                SizeText = "24.3 MB", License = "GPL-3.0 (librime BSD-3-Clause)",
                SourceName = "github.com/rime/squirrel",
                OfficialPage = "https://rime.im/download/",
                Keywords = "rime squirrel mac macos chinese pinyin tieng hoa"
            },
            new Entry {
                Id = "rufus-win", Name = "Rufus", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Create bootable USB drives from ISO images (Windows/Linux installers, rescue tools). Official link only.",
                DescriptionVi = "Tạo USB khởi động từ file ISO (bộ cài Windows/Linux, công cụ cứu hộ). Chỉ có link chính thức.",
                DescriptionZh = "从 ISO 镜像创建可启动 USB（Windows/Linux 安装程序、救援工具）。仅提供官方链接。",
                Note = "Creating a bootable USB ERASES that USB stick. Double-check the target device and ISO source/hash before writing. Link checked 2026-12-20.",
                NoteVi = "Tạo USB khởi động sẽ XÓA SẠCH USB đó. Kiểm tra kỹ thiết bị đích và nguồn/hash ISO trước khi ghi. Link kiểm chứng 2026-12-20.",
                NoteZh = "创建可启动 USB 会擦除该 U 盘。写入前仔细核对目标设备和 ISO 来源/哈希。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "GPL-3.0",
                SourceName = "rufus.ie",
                OfficialPage = "https://rufus.ie/en/",
                Warning = true,
                Keywords = "rufus bootable usb iso create usb boot tao usb khoi dong"
            },
            new Entry {
                Id = "sumatrapdf-win", Name = "SumatraPDF", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Small, fast PDF/eBook reader (PDF, EPUB, MOBI, CHM, XPS). Official link only.",
                DescriptionVi = "Trình đọc PDF/eBook nhỏ, nhanh (PDF, EPUB, MOBI, CHM, XPS). Chỉ có link chính thức.",
                DescriptionZh = "小巧快速的 PDF/电子书阅读器（PDF、EPUB、MOBI、CHM、XPS）。仅提供官方链接。",
                Note = "Portable build is available on the official page; get it only from sumatrapdfreader.org. Link checked 2026-12-20.",
                NoteVi = "Bản portable có trên trang chính thức; chỉ lấy từ sumatrapdfreader.org. Link kiểm chứng 2026-12-20.",
                NoteZh = "官方页面提供便携版；仅从 sumatrapdfreader.org 获取。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "GPL-3.0",
                SourceName = "sumatrapdfreader.org",
                OfficialPage = "https://www.sumatrapdfreader.org/download-free-pdf-viewer",
                Keywords = "sumatrapdf pdf reader ebook doc pdf"
            },
            new Entry {
                Id = "notepadpp-win", Name = "Notepad++", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Source-code and text editor with syntax highlighting. Official link only.",
                DescriptionVi = "Trình soạn thảo mã nguồn và văn bản, tô sáng cú pháp. Chỉ có link chính thức.",
                DescriptionZh = "带语法高亮的源代码和文本编辑器。仅提供官方链接。",
                Note = "Download only from notepad-plus-plus.org; look-alike sites bundle adware. Link checked 2026-12-20.",
                NoteVi = "Chỉ tải từ notepad-plus-plus.org; trang giả mạo kèm adware. Link kiểm chứng 2026-12-20.",
                NoteZh = "仅从 notepad-plus-plus.org 下载；仿冒站捆绑广告软件。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "GPL-3.0",
                SourceName = "notepad-plus-plus.org",
                OfficialPage = "https://notepad-plus-plus.org/downloads/",
                Keywords = "notepad++ editor text code soan thao van ban"
            },
            new Entry {
                Id = "vlc-win", Name = "VLC media player", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Free media player for almost every audio/video format. Official link only.",
                DescriptionVi = "Trình phát media miễn phí cho gần mọi định dạng audio/video. Chỉ có link chính thức.",
                DescriptionZh = "免费媒体播放器，支持几乎所有音频/视频格式。仅提供官方链接。",
                Note = "Get VLC only from videolan.org; fake VLC sites are a common malware route. Link checked 2026-12-20.",
                NoteVi = "Chỉ lấy VLC từ videolan.org; trang VLC giả là đường mã độc phổ biến. Link kiểm chứng 2026-12-20.",
                NoteZh = "仅从 videolan.org 获取 VLC；假 VLC 站是常见恶意软件渠道。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "GPL-2.0+",
                SourceName = "videolan.org",
                OfficialPage = "https://www.videolan.org/vlc/",
                Keywords = "vlc media player video audio phat video"
            },
            new Entry {
                Id = "everything-win", Name = "Everything (voidtools)", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Instant file-name search across NTFS volumes. Official link only.",
                DescriptionVi = "Tìm tên file tức thì trên ổ NTFS. Chỉ có link chính thức.",
                DescriptionZh = "在 NTFS 卷上即时搜索文件名。仅提供官方链接。",
                Note = "Indexes file names (not contents) via the NTFS journal; the service/index needs admin rights to install. Link checked 2026-12-20.",
                NoteVi = "Lập chỉ mục tên file (không phải nội dung) qua NTFS journal; cài dịch vụ/chỉ mục cần quyền quản trị. Link kiểm chứng 2026-12-20.",
                NoteZh = "通过 NTFS 日志索引文件名（非内容）；安装服务/索引需要管理员权限。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "Freeware",
                SourceName = "voidtools.com",
                OfficialPage = "https://www.voidtools.com/downloads/",
                Keywords = "everything search file name tim file nhanh voidtools"
            },
            new Entry {
                Id = "cpuz-win", Name = "CPU-Z", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "CPU, motherboard, memory and graphics hardware identification. Official link only.",
                DescriptionVi = "Nhận diện phần cứng CPU, bo mạch, bộ nhớ và đồ họa. Chỉ có link chính thức.",
                DescriptionZh = "识别 CPU、主板、内存和显卡硬件。仅提供官方链接。",
                Note = "Free for personal use; the official page also offers a portable ZIP. Avoid bundled offers in third-party installers. Link checked 2026-12-20.",
                NoteVi = "Miễn phí cho cá nhân; trang chính thức cũng có ZIP portable. Tránh ưu đãi kèm trong bộ cài bên thứ ba. Link kiểm chứng 2026-12-20.",
                NoteZh = "个人使用免费；官方页面也提供便携 ZIP。避免第三方安装程序的捆绑优惠。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "Freeware",
                SourceName = "cpuid.com",
                OfficialPage = "https://www.cpuid.com/softwares/cpu-z.html",
                Keywords = "cpu-z cpu hardware info thong tin phan cung"
            },
            new Entry {
                Id = "hwinfo-win", Name = "HWiNFO", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Detailed hardware inventory and sensor monitoring (temperatures, voltages, fans when exposed). Official link only.",
                DescriptionVi = "Kiểm kê phần cứng chi tiết và theo dõi cảm biến (nhiệt độ, điện áp, quạt khi công khai). Chỉ có link chính thức.",
                DescriptionZh = "详细的硬件清单和传感器监控（温度、电压、风扇，视公开情况）。仅提供官方链接。",
                Note = "Free for personal use; sensor values depend on the board - N/A or implausible readings happen on unsupported hardware. Link checked 2026-12-20.",
                NoteVi = "Miễn phí cho cá nhân; giá trị cảm biến tùy bo mạch - phần cứng không hỗ trợ có thể N/A hoặc số vô lý. Link kiểm chứng 2026-12-20.",
                NoteZh = "个人使用免费；传感器值取决于主板 - 不支持的硬件可能 N/A 或读数不合理。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "Free for personal use",
                SourceName = "hwinfo.com",
                OfficialPage = "https://www.hwinfo.com/download/",
                Keywords = "hwinfo hardware sensors temperature cam bien nhiet do"
            },
            new Entry {
                Id = "malwarebytes-win", Name = "Malwarebytes", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Second-opinion anti-malware scanner. Official link only.",
                DescriptionVi = "Trình quét chống mã độc bổ sung (ý kiến thứ hai). Chỉ có link chính thức.",
                DescriptionZh = "第二意见反恶意软件扫描器。仅提供官方链接。",
                Note = "Complements, never replaces, your main antivirus. Decline trial/upsell screens you do not want, and uninstall after the check if policy requires. Link checked 2026-12-20.",
                NoteVi = "Bổ trợ, không thay thế antivirus chính. Từ chối màn hình dùng thử/bán thêm không muốn, và gỡ sau khi kiểm tra nếu chính sách yêu cầu. Link kiểm chứng 2026-12-20.",
                NoteZh = "补充而非替代主杀毒软件。拒绝不需要的试用/推销界面，如政策要求，检查后卸载。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "Free / paid plans",
                SourceName = "malwarebytes.com",
                OfficialPage = "https://www.malwarebytes.com/mwb-download",
                Warning = true,
                Keywords = "malwarebytes malware scanner quet ma doc virus"
            },
            new Entry {
                Id = "eset-online-win", Name = "ESET Online Scanner", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "One-time online malware scan from ESET, no full antivirus install. Official link only.",
                DescriptionVi = "Quét mã độc trực tuyến một lần của ESET, không cài antivirus đầy đủ. Chỉ có link chính thức.",
                DescriptionZh = "ESET 一次性在线恶意软件扫描，无需安装完整杀毒软件。仅提供官方链接。",
                Note = "Needs internet to download signatures. A second-opinion scan complements your main antivirus; it does not replace it. Link checked 2026-12-20.",
                NoteVi = "Cần internet để tải chữ ký. Quét bổ sung chỉ bổ trợ antivirus chính; không thay thế. Link kiểm chứng 2026-12-20.",
                NoteZh = "需要互联网下载签名。第二意见扫描补充主杀毒软件；不能替代。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "Free one-time scan",
                SourceName = "eset.com",
                OfficialPage = "https://www.eset.com/int/home/online-scanner/",
                Warning = true,
                Keywords = "eset online scanner malware quet virus truc tuyen"
            },
            new Entry {
                Id = "macrium-win", Name = "Macrium Reflect", Version = "Official page",
                Platform = Platform.Windows, Kind = Kind.Link,
                Description = "Disk imaging and backup (system image, rescue media). Official link only.",
                DescriptionVi = "Tạo image ổ và sao lưu (image hệ thống, phương tiện cứu hộ). Chỉ có link chính thức.",
                DescriptionZh = "磁盘镜像和备份（系统镜像、救援介质）。仅提供官方链接。",
                Note = "An image is only as good as its tested restore: create rescue media and test-boot it before you need it. Check current edition/licensing on the official page. Link checked 2026-12-20.",
                NoteVi = "Image chỉ tốt khi khôi phục đã test: tạo phương tiện cứu hộ và test khởi động trước khi cần. Kiểm tra phiên bản/giấy phép hiện hành trên trang chính thức. Link kiểm chứng 2026-12-20.",
                NoteZh = "镜像的好坏取决于经过测试的恢复：创建救援介质并在需要前测试启动。在官方页面查看当前版本/许可。 链接于 2026-12-20 检查。",
                SizeText = "-", License = "Free / paid editions",
                SourceName = "macrium.com",
                OfficialPage = "https://www.macrium.com/reflectfree",
                Warning = true,
                Keywords = "macrium reflect backup image clone sao luu image o"
            },
        };

        internal static string BundledRoot
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "portable_apps"); }
        }

        internal static string BundledPath(Entry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.BundledRelativePath)) return null;
            return Path.Combine(BundledRoot, entry.BundledRelativePath);
        }

        internal static bool BundledAvailable(Entry entry)
        {
            string path = BundledPath(entry);
            return path != null && (File.Exists(path) || Directory.Exists(path));
        }

        // Nothing is downloadable any more: only the two bundled
        // Windows items copy offline; the rest are official links.
        internal static bool IsDownloadable(Entry entry)
        {
            return false;
        }

        internal static bool IsCopyable(Entry entry)
        {
            return entry != null && entry.Kind == Kind.Bundled;
        }

        // Accent-insensitive search so "go tieng viet" finds the input
        // methods and "nen" finds 7-Zip, in any UI language.
        internal static bool Matches(Entry entry, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string haystack = Fold(entry.Name + " " + entry.Version + " " +
                entry.Description + " " + entry.Keywords + " " + entry.SourceName);
            foreach (string word in Fold(query).Split(
                new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (haystack.IndexOf(word, StringComparison.Ordinal) < 0) return false;
            }
            return true;
        }

        internal static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string decomposed = text.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;
                sb.Append(c == 'đ' || c == 'Đ' ? 'd' : c);
            }
            return sb.ToString().ToLowerInvariant();
        }

        internal sealed class Result {
            public bool Ok;
            public string Message;
            public string DestinationPath;
        }

        /// <summary>
        /// Copies one bundled entry into the destination folder from
        /// portable_apps (offline). Link/guide entries are refused:
        /// they are never downloaded or copied by this app. Existing
        /// destination files are never overwritten silently: a
        /// numbered copy is created instead and reported.
        /// </summary>
        internal static async Task<Result> CopyToAsync(
            Entry entry, string destinationFolder,
            Action<int, string> progress, CancellationToken token)
        {
            try
            {
                if (entry == null) return Fail("No item selected.");
                if (string.IsNullOrWhiteSpace(destinationFolder))
                    return Fail("Choose a destination folder first.");
                Directory.CreateDirectory(destinationFolder);

                if (entry.Kind == Kind.Bundled)
                {
                    string source = BundledPath(entry);
                    if (!BundledAvailable(entry))
                        return Fail(entry.Name + ": bundled files not found next to the app (portable_apps folder missing). Re-extract the full ZIP.");
                    if (progress != null) progress(50, entry.Name + ": copying bundled files...");
                    string dest = await Task.Run(
                        () => CopyBundled(source, destinationFolder, token), token)
                        .ConfigureAwait(false);
                    if (progress != null) progress(100, entry.Name + ": copied.");
                    return new Result { Ok = true, DestinationPath = dest,
                        Message = entry.Name + " copied to " + dest };
                }

                return Fail(entry.Name + " is an official-link/guide item - open its official page instead; nothing is downloaded or copied.");
            }
            catch (OperationCanceledException)
            {
                return Fail(entry.Name + ": cancelled.");
            }
            catch (Exception ex)
            {
                return Fail(entry.Name + ": " + ex.Message);
            }
        }

        static Result Fail(string message)
        {
            return new Result { Ok = false, Message = message };
        }

        static string CopyBundled(string source, string destinationFolder,
            CancellationToken token)
        {
            if (File.Exists(source))
            {
                string destFile = UniquePath(Path.Combine(
                    destinationFolder, Path.GetFileName(source)));
                File.Copy(source, destFile, false);
                return destFile;
            }
            string destDir = UniquePath(Path.Combine(
                destinationFolder, Path.GetFileName(source.TrimEnd(
                    Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))));
            CopyDirectory(source, destDir, token);
            return destDir;
        }

        static void CopyDirectory(string source, string dest, CancellationToken token)
        {
            Directory.CreateDirectory(dest);
            foreach (string file in Directory.GetFiles(source))
            {
                token.ThrowIfCancellationRequested();
                File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), false);
            }
            foreach (string dir in Directory.GetDirectories(source))
            {
                token.ThrowIfCancellationRequested();
                CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)), token);
            }
        }

        internal static string UniquePath(string path)
        {
            if (!File.Exists(path) && !Directory.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path);
            string name = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);
            for (int i = 2; i < 1000; i++)
            {
                string candidate = Path.Combine(dir,
                    name + " (" + i.ToString(CultureInfo.InvariantCulture) + ")" + ext);
                if (!File.Exists(candidate) && !Directory.Exists(candidate))
                    return candidate;
            }
            return path;
        }

        internal static string Sha256Of(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        internal static void OpenOfficialPage(Entry entry)
        {
            if (entry != null && !string.IsNullOrEmpty(entry.OfficialPage))
                Process.Start(new ProcessStartInfo(entry.OfficialPage) { UseShellExecute = true });
        }

        internal static void OpenSettings(Entry entry)
        {
            if (entry != null && !string.IsNullOrEmpty(entry.SettingsUri))
                Process.Start(new ProcessStartInfo(entry.SettingsUri) { UseShellExecute = true });
        }
    }
}
