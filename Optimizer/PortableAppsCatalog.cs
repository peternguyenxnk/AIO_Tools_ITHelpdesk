using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Compact Portable Apps catalog: a small, pinned list of essential
    /// input-method / archiver / remote-support tools. Bundled items ship
    /// in the portable_apps folder of the release ZIP (staged and hash
    /// verified by scripts/package-release.ps1 from
    /// portable_apps/manifest.json); download items are fetched only from
    /// the official source pinned here and are deleted when the SHA-256
    /// does not match; guide/link items never download anything by
    /// themselves. Nothing is ever run automatically.
    /// </summary>
    internal static class PortableAppsCatalog {
        internal enum Kind { Bundled, Download, Guide }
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
            public string SizeText;
            public string License;
            public string SourceName;
            public string OfficialPage;
            // Download items only.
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
                Platform = Platform.Windows, Kind = Kind.Download,
                Description = "Vietnamese input method with per-app exclusion. Downloaded on demand from the author's official release, SHA-256 verified, then copied to your folder.",
                Note = "Not bundled: the project publishes no license file, so redistribution rights are unclear. Run only one Vietnamese input method at a time.",
                SizeText = "1.0 MB", License = "Free; no license file published",
                SourceName = "github.com/lamquangminh/EVKey",
                OfficialPage = "https://github.com/lamquangminh/EVKey/releases",
                DownloadUrl = "https://github.com/lamquangminh/EVKey/releases/download/Release/EVKey.zip",
                FileName = "EVKey.zip",
                Sha256 = "65f497586de4591b9fefd4c17a4f0ea3fa6c73a188e25b2cb49fb5bd90455d7a",
                SizeBytes = 1090842,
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
                Platform = Platform.Windows, Kind = Kind.Download,
                Description = "Optional, highly customizable Chinese input method (schema-based). Downloaded on demand from the official release, SHA-256 verified, then copied to your folder. Needs installation and configuration; Microsoft Pinyin above is the simple default.",
                Note = "Installer, not portable. Only needed if you want custom schemas/dictionaries.",
                SizeText = "12.6 MB", License = "GPL-3.0 (librime BSD-3-Clause)",
                SourceName = "github.com/rime/weasel",
                OfficialPage = "https://rime.im/download/",
                DownloadUrl = "https://github.com/rime/weasel/releases/download/0.18.0/weasel-0.18.0.0-installer.exe",
                FileName = "weasel-0.18.0.0-installer.exe",
                Sha256 = "f2eebdc008df4516a3392fb581885974a1af4a66aef8609bbdc9f7910b9943a8",
                SizeBytes = 13225678,
                Keywords = "rime weasel chinese pinyin tieng hoa bo go"
            },
            new Entry {
                Id = "ultraviewer-win", Name = "UltraViewer", Version = "6.6.124",
                Platform = Platform.Windows, Kind = Kind.Download,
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
                Platform = Platform.Mac, Kind = Kind.Download,
                Description = "Vietnamese input method for macOS. Downloaded on demand from the author's official release, SHA-256 verified, then copied to your folder/USB for use on a Mac. On the Mac it needs Accessibility permission (System Settings > Privacy & Security > Accessibility).",
                Note = "Windows cannot run this file; it is only copied. Not bundled: no license file is published.",
                SizeText = "1.0 MB", License = "Free; no license file published",
                SourceName = "github.com/lamquangminh/EVKey",
                OfficialPage = "https://github.com/lamquangminh/EVKey/releases",
                DownloadUrl = "https://github.com/lamquangminh/EVKey/releases/download/Release/EVKeyMac.zip",
                FileName = "EVKeyMac.zip",
                Sha256 = "00dd48bd33c8fe61fe07e8b5aa1f820d552a0ca8795e4694677357667ff58437",
                SizeBytes = 991911,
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
                Platform = Platform.Mac, Kind = Kind.Download,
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
                Platform = Platform.Mac, Kind = Kind.Download,
                Description = "Optional, highly customizable Chinese input method for macOS 13+. Downloaded on demand from the official release, SHA-256 verified, then copied to your folder/USB. Installing the .pkg on the Mac needs an administrator account; log out and back in afterwards.",
                Note = "Windows cannot run this file; it is only copied. macOS Pinyin above is the simple default.",
                SizeText = "24.3 MB", License = "GPL-3.0 (librime BSD-3-Clause)",
                SourceName = "github.com/rime/squirrel",
                OfficialPage = "https://rime.im/download/",
                DownloadUrl = "https://github.com/rime/squirrel/releases/download/1.1.2/Squirrel-1.1.2.pkg",
                FileName = "Squirrel-1.1.2.pkg",
                Sha256 = "614746013212937623d5bbab9901e9c43d1ec937aa32307d6b6092a05e308287",
                SizeBytes = 25498033,
                Keywords = "rime squirrel mac macos chinese pinyin tieng hoa"
            }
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

        internal static bool IsDownloadable(Entry entry)
        {
            return entry != null && entry.Kind == Kind.Download &&
                !string.IsNullOrEmpty(entry.DownloadUrl) &&
                !string.IsNullOrEmpty(entry.Sha256);
        }

        internal static bool IsCopyable(Entry entry)
        {
            return entry != null &&
                (entry.Kind == Kind.Bundled || IsDownloadable(entry));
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
        /// Copies one entry into the destination folder. Bundled items are
        /// copied from portable_apps; download items are fetched to a temp
        /// file, SHA-256 verified (deleted on mismatch), then copied.
        /// Existing destination files are never overwritten silently: a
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

                if (IsDownloadable(entry))
                {
                    string temp = Path.Combine(Path.GetTempPath(),
                        "aio-portable-" + Guid.NewGuid().ToString("N") + "-" + entry.FileName);
                    try
                    {
                        await DownloadAsync(entry, temp, progress, token)
                            .ConfigureAwait(false);
                        if (progress != null)
                            progress(95, entry.Name + ": verifying SHA-256...");
                        string actual = await Task.Run(() => Sha256Of(temp), token)
                            .ConfigureAwait(false);
                        if (!string.Equals(actual, entry.Sha256,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            TryDelete(temp);
                            return Fail(entry.Name + ": SHA-256 mismatch - the downloaded file does not match the official release and was deleted. Nothing was copied. Expected " +
                                entry.Sha256 + ", got " + actual + ".");
                        }
                        string dest = UniquePath(Path.Combine(destinationFolder, entry.FileName));
                        File.Copy(temp, dest, false);
                        if (progress != null) progress(100, entry.Name + ": verified and copied.");
                        return new Result { Ok = true, DestinationPath = dest,
                            Message = entry.Name + " downloaded from " + entry.SourceName +
                                ", SHA-256 verified, copied to " + dest };
                    }
                    finally { TryDelete(temp); }
                }

                return Fail(entry.Name + " is a guide/link item - nothing to copy.");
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

        static async Task DownloadAsync(Entry entry, string tempPath,
            Action<int, string> progress, CancellationToken token)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (HttpClient client = new HttpClient())
            {
                client.Timeout = TimeSpan.FromMinutes(10);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("AIO-Tools-ITHelpdesk");
                using (HttpResponseMessage response = await client.GetAsync(
                    entry.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, token)
                    .ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    long total = response.Content.Headers.ContentLength ??
                        entry.SizeBytes;
                    using (Stream input = await response.Content.ReadAsStreamAsync()
                        .ConfigureAwait(false))
                    using (FileStream output = new FileStream(tempPath,
                        FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[81920];
                        long done = 0;
                        int read;
                        while ((read = await input.ReadAsync(buffer, 0,
                            buffer.Length, token).ConfigureAwait(false)) > 0)
                        {
                            await output.WriteAsync(buffer, 0, read, token)
                                .ConfigureAwait(false);
                            done += read;
                            if (progress != null && total > 0)
                            {
                                int pct = (int)Math.Min(90, done * 90 / total);
                                progress(pct, entry.Name + ": downloading from " +
                                    entry.SourceName + " " +
                                    PanelUi.FormatBytes(done) + " / " +
                                    PanelUi.FormatBytes(total));
                            }
                        }
                    }
                }
            }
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

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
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
