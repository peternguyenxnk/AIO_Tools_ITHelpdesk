using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace Optimizer {
    /// <summary>
    /// Real installed-software inventory for the Uninstall Software tab.
    /// Desktop programs come from the documented registry Uninstall keys
    /// (HKLM + HKCU, 64-bit and 32-bit/WOW6432 views) - the same source
    /// Windows "Programs and Features" reads. Packaged apps come from
    /// UWPHelper (WinRT PackageManager, Appx PowerShell fallback).
    /// Missing values stay missing (shown as N/A); size is the registry
    /// EstimatedSize, date is the registry InstallDate, purpose is the
    /// registry Comments / package Description or a small known-mapping
    /// table for well-known runtimes. Nothing is invented.
    /// </summary>
    internal static class SoftwareInventoryHelper {
        const string UninstallKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        /// <summary>
        /// Loads desktop + UWP entries. When onlyUninstallable is true,
        /// entries that cannot be removed here (NoRemove, no uninstall
        /// command, non-removable/framework packages) are hidden.
        /// System components and child updates (ParentKeyName) are always
        /// hidden, matching Windows Programs and Features.
        /// </summary>
        internal static List<InstalledSoftware> GetInstalledSoftware(bool onlyUninstallable)
        {
            List<InstalledSoftware> result = new List<InstalledSoftware>();
            Dictionary<string, InstalledSoftware> seen =
                new Dictionary<string, InstalledSoftware>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, Image> iconCache =
                new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);

            foreach (RegistryHive hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
            {
                foreach (RegistryView view in Views())
                {
                    try { ReadUninstallKey(hive, view, result, seen, iconCache); }
                    catch (Exception ex)
                    {
                        Logger.LogError("SoftwareInventoryHelper.Registry",
                            hive + "/" + view + ": " + ex.Message, ex.StackTrace);
                    }
                }
            }

            try
            {
                foreach (UwpApp app in UWPHelper.GetUWPApps(true))
                {
                    InstalledSoftware entry = new InstalledSoftware
                    {
                        Name = app.Title,
                        Publisher = app.Publisher,
                        InstalledOn = app.InstalledOn,
                        SizeBytes = null, // PackageManager reports no size; honest N/A
                        Version = app.Version,
                        Purpose = app.Description,
                        Source = SoftwareSource.Uwp,
                        Icon = app.Logo,
                        NoRemove = !app.IsRemovable,
                        Scope = "User",
                        Uwp = app
                    };
                    string key = "UWP|" + (app.Name ?? entry.Name);
                    if (!seen.ContainsKey(key))
                    {
                        seen.Add(key, entry);
                        result.Add(entry);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("SoftwareInventoryHelper.Uwp", ex.Message, ex.StackTrace);
            }

            if (onlyUninstallable)
                result.RemoveAll(e => !e.CanUninstall);

            result.Sort((a, b) => string.Compare(a.Name, b.Name,
                StringComparison.CurrentCultureIgnoreCase));
            return result;
        }

        static IEnumerable<RegistryView> Views()
        {
            yield return RegistryView.Registry64;
            if (Environment.Is64BitOperatingSystem)
                yield return RegistryView.Registry32;
        }

        static void ReadUninstallKey(RegistryHive hive, RegistryView view,
            List<InstalledSoftware> result,
            Dictionary<string, InstalledSoftware> seen,
            Dictionary<string, Image> iconCache)
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
            using (RegistryKey uninstall = baseKey.OpenSubKey(UninstallKeyPath))
            {
                if (uninstall == null) return;
                foreach (string subName in uninstall.GetSubKeyNames())
                {
                    try
                    {
                        using (RegistryKey key = uninstall.OpenSubKey(subName))
                        {
                            if (key == null) continue;
                            string name = Str(key, "DisplayName");
                            if (string.IsNullOrWhiteSpace(name)) continue;
                            if (Int(key, "SystemComponent") == 1) continue;
                            if (!string.IsNullOrWhiteSpace(Str(key, "ParentKeyName"))) continue;

                            string publisher = Str(key, "Publisher");
                            string version = Str(key, "DisplayVersion");
                            string uninstallString = Str(key, "UninstallString");
                            string dedupe = name + "|" + publisher + "|" + version + "|" + uninstallString;
                            if (seen.ContainsKey(dedupe)) continue;

                            long? size = null;
                            object estimated = key.GetValue("EstimatedSize");
                            if (estimated != null)
                            {
                                long kb;
                                if (long.TryParse(estimated.ToString(), out kb) && kb > 0)
                                    size = kb * 1024L;
                            }

                            InstalledSoftware entry = new InstalledSoftware
                            {
                                Name = name.Trim(),
                                Publisher = publisher,
                                InstalledOn = ParseInstallDate(Str(key, "InstallDate")),
                                SizeBytes = size,
                                Version = version,
                                Purpose = PurposeFor(name, Str(key, "Comments")),
                                Source = SoftwareSource.Desktop,
                                Icon = LoadIcon(Str(key, "DisplayIcon"), iconCache),
                                UninstallString = uninstallString,
                                RegistryKeyPath = hive + "\\" + UninstallKeyPath + "\\" + subName,
                                NoRemove = Int(key, "NoRemove") == 1,
                                Architecture = view == RegistryView.Registry32
                                    ? "32-bit"
                                    : Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit",
                                Scope = hive == RegistryHive.LocalMachine ? "Machine" : "User",
                                InstallLocation = Str(key, "InstallLocation"),
                                Website = Str(key, "URLInfoAbout") ?? Str(key, "HelpLink")
                            };
                            seen.Add(dedupe, entry);
                            result.Add(entry);
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.LogError("SoftwareInventoryHelper.Entry",
                            subName + ": " + ex.Message, ex.StackTrace);
                    }
                }
            }
        }

        static string Str(RegistryKey key, string valueName)
        {
            object value = key.GetValue(valueName);
            string text = value == null ? null : value.ToString().Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        static int Int(RegistryKey key, string valueName)
        {
            object value = key.GetValue(valueName);
            int parsed;
            return value != null && int.TryParse(value.ToString(), out parsed) ? parsed : 0;
        }

        /// <summary>InstallDate is documented as yyyyMMdd; a few vendors
        /// write other shapes, which are tried before giving up (N/A).</summary>
        internal static DateTime? ParseInstallDate(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            raw = raw.Trim();
            string[] formats = { "yyyyMMdd", "yyyy-MM-dd", "yyyy/MM/dd", "MM/dd/yyyy", "dd/MM/yyyy" };
            DateTime parsed;
            foreach (string format in formats)
            {
                if (DateTime.TryParseExact(raw, format, CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out parsed) && parsed.Year >= 1990)
                    return parsed.Date;
            }
            return null;
        }

        /// <summary>Purpose: registry Comments first; otherwise only a
        /// known mapping for well-known runtimes/components.</summary>
        internal static string PurposeFor(string name, string comments)
        {
            if (!string.IsNullOrWhiteSpace(comments)) return comments.Trim();
            if (string.IsNullOrEmpty(name)) return null;
            string n = name.ToLowerInvariant();
            if (n.Contains("visual c++") && n.Contains("redistributable"))
                return "Microsoft C/C++ runtime libraries required by many desktop apps.";
            if (n.Contains(".net") && (n.Contains("runtime") || n.Contains("desktop runtime") || n.Contains("framework")))
                return "Microsoft .NET runtime required by .NET applications.";
            if (n.Contains("webview2"))
                return "Microsoft Edge WebView2 runtime for embedded web content in apps.";
            if (n.Contains("directx"))
                return "Microsoft DirectX graphics/multimedia runtime.";
            if (n.StartsWith("java") || n.Contains("jdk") || n.Contains("jre"))
                return "Java runtime/development kit for Java applications.";
            if (n.StartsWith("python"))
                return "Python programming language runtime.";
            if (n.Contains("microsoft edge"))
                return "Microsoft Edge web browser.";
            if (n.Contains("google chrome"))
                return "Google Chrome web browser.";
            if (n.Contains("mozilla firefox"))
                return "Mozilla Firefox web browser.";
            if (n.Contains("microsoft office") || n.Contains("microsoft 365"))
                return "Microsoft Office productivity suite.";
            if (n.Contains("windows driver") || n.EndsWith(" driver"))
                return "Device driver package.";
            return null;
        }

        static Image LoadIcon(string displayIcon, Dictionary<string, Image> cache)
        {
            if (string.IsNullOrWhiteSpace(displayIcon)) return null;
            string path = displayIcon.Trim().Trim('"');
            int comma = path.LastIndexOf(',');
            if (comma > 0)
            {
                int index;
                if (int.TryParse(path.Substring(comma + 1).Trim(), out index))
                    path = path.Substring(0, comma).Trim().Trim('"');
            }
            try { path = Environment.ExpandEnvironmentVariables(path); }
            catch { return null; }

            Image cached;
            if (cache.TryGetValue(path, out cached)) return cached;
            Image icon = null;
            try
            {
                if (File.Exists(path))
                {
                    using (Icon extracted = Icon.ExtractAssociatedIcon(path))
                    {
                        if (extracted != null) icon = extracted.ToBitmap();
                    }
                }
            }
            catch { icon = null; }
            cache[path] = icon;
            return icon;
        }

        /// <summary>
        /// Splits an UninstallString into executable + arguments without
        /// a shell. Handles quoted paths and unquoted paths containing
        /// spaces (longest existing .exe prefix wins). Returns false
        /// when no plausible executable can be identified.
        /// </summary>
        internal static bool TryParseUninstallString(string raw, out string exe, out string args)
        {
            exe = null;
            args = string.Empty;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            raw = Environment.ExpandEnvironmentVariables(raw.Trim());

            if (raw.StartsWith("\"", StringComparison.Ordinal))
            {
                int close = raw.IndexOf('"', 1);
                if (close <= 1) return false;
                exe = raw.Substring(1, close - 1).Trim();
                args = raw.Substring(close + 1).Trim();
                return exe.Length > 0;
            }

            // Unquoted: try progressively longer prefixes ending in .exe
            // so "C:\Program Files\App\unins000.exe /SILENT" parses right.
            int searchFrom = 0;
            string bestExe = null;
            string bestArgs = string.Empty;
            while (true)
            {
                int idx = raw.IndexOf(".exe", searchFrom, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) break;
                string candidate = raw.Substring(0, idx + 4).Trim();
                string rest = raw.Substring(idx + 4).Trim();
                if (rest.Length == 0 || rest.StartsWith("/", StringComparison.Ordinal) ||
                    rest.StartsWith("-", StringComparison.Ordinal))
                {
                    bestExe = candidate;
                    bestArgs = rest;
                    if (File.Exists(candidate)) break;
                }
                searchFrom = idx + 4;
            }
            if (bestExe == null) return false;
            exe = bestExe;
            args = bestArgs;
            return true;
        }

        /// <summary>
        /// Runs a desktop uninstaller directly (no cmd/shell, so shell
        /// metacharacters in arguments are inert). MSI maintenance
        /// strings (/I{guid}) are converted to uninstall (/X{guid}),
        /// like Windows Programs and Features. Waits for exit; returns
        /// null on success or an error message. Call off the UI thread.
        /// </summary>
        internal static string UninstallDesktop(InstalledSoftware entry)
        {
            string exe, args;
            if (entry == null || !TryParseUninstallString(entry.UninstallString, out exe, out args))
                return "No usable uninstall command is registered for this program.";

            string fileName = Path.GetFileName(exe);
            bool isMsi = string.Equals(fileName, "msiexec.exe", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(fileName, "msiexec", StringComparison.OrdinalIgnoreCase);
            if (isMsi)
            {
                args = ConvertMsiArgs(args);
            }
            else if (!File.Exists(exe))
            {
                return "Uninstaller not found: " + exe;
            }

            try
            {
                ProcessStartInfo start = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = args,
                    UseShellExecute = true, // allows the UAC prompt; no shell is involved
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? string.Empty
                };
                using (Process process = Process.Start(start))
                {
                    if (process == null) return "The uninstaller could not be started.";
                    process.WaitForExit();
                }
                return null;
            }
            catch (Exception ex)
            {
                Logger.LogError("SoftwareInventoryHelper.UninstallDesktop",
                    entry.Name + ": " + ex.Message, ex.StackTrace);
                return ex.Message;
            }
        }

        static string ConvertMsiArgs(string args)
        {
            if (string.IsNullOrWhiteSpace(args)) return args;
            string trimmed = args.TrimStart();
            if (trimmed.StartsWith("/I", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("/i", StringComparison.Ordinal))
                return "/X" + trimmed.Substring(2);
            return args;
        }
    }
}
