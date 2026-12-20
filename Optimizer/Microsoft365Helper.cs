using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Microsoft 365 Repair Center (1.1): read-only diagnostics for Office,
    /// Outlook, Teams and OneDrive, plus signature/rules backup and a
    /// reversible Teams cache cleanup.
    ///
    /// Honesty rules, same as the rest of the app:
    /// - Diagnostics never read mail or document content.
    /// - Signature backup covers classic Outlook files under
    ///   %APPDATA%\Microsoft\Signatures. New Outlook keeps signatures in
    ///   the cloud; an empty local folder is reported as such, never as a
    ///   successful backup.
    /// - Outlook rules for Exchange/Microsoft 365 mostly live server-side
    ///   with the mailbox. This module never automates Outlook or reads
    ///   mailbox data; the user exports a .rwz file in Outlook and this
    ///   module only packs that chosen file into the backup ZIP.
    /// - Cache cleanup renames folders to timestamped backups. Nothing is
    ///   deleted, and the latest backup can be restored.
    /// </summary>
    internal static class Microsoft365Helper {
        internal sealed class DiagnosticItem {
            public string Component { get; set; } = string.Empty;
            public string Status { get; set; } = string.Empty;
            public string Detail { get; set; } = string.Empty;
        }

        internal sealed class Result {
            public bool Ok { get; set; }
            public string Message { get; set; } = string.Empty;

            internal static Result Success(string message)
            {
                return new Result { Ok = true, Message = message };
            }

            internal static Result Failure(string message)
            {
                return new Result { Ok = false, Message = message };
            }
        }

        static string AppDataRoaming
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); }
        }

        static string AppDataLocal
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
        }

        internal static string SignaturesFolder
        {
            get { return Path.Combine(AppDataRoaming, "Microsoft", "Signatures"); }
        }

        // ---------- diagnostics (read-only) ----------

        internal static List<DiagnosticItem> Diagnose()
        {
            List<DiagnosticItem> items = new List<DiagnosticItem>();
            DiagnoseOffice(items);
            DiagnoseOfficeProcesses(items);
            DiagnoseOfficeCache(items);
            DiagnoseOutlook(items);
            DiagnoseTeams(items);
            DiagnoseOneDrive(items);
            return items;
        }

        static void DiagnoseOffice(List<DiagnosticItem> items)
        {
            string version = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "VersionToReport");
            if (string.IsNullOrEmpty(version))
            {
                string installRoot = RegistryText(Registry.LocalMachine,
                    @"SOFTWARE\Microsoft\Office\16.0\Common\InstallRoot", "Path");
                items.Add(new DiagnosticItem
                {
                    Component = "Office",
                    Status = string.IsNullOrEmpty(installRoot)
                        ? "Not detected" : "Detected (MSI/legacy)",
                    Detail = string.IsNullOrEmpty(installRoot)
                        ? "No Click-to-Run configuration and no Office 16.0 install root found."
                        : "Install root: " + RedactPath(installRoot)
                });
                return;
            }
            string products = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "ProductReleaseIds");
            string platform = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "Platform");
            string channel = RegistryText(Registry.LocalMachine,
                @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration",
                "UpdateChannel");
            items.Add(new DiagnosticItem
            {
                Component = "Office (Click-to-Run)",
                Status = "Version " + version,
                Detail = "Products: " + ValueOr(products, "unknown") +
                    " | Platform: " + ValueOr(platform, "unknown") +
                    " | Update channel: " + ChannelName(channel)
            });
        }

        // Office apps left open for days without a shutdown are the usual
        // reason users ask for a "reset": memory grows, add-ins wedge and
        // the document cache bloats. Show real uptime and memory so the
        // decision to close and clear cache is based on numbers.
        static readonly string[] OfficeProcessNames =
        {
            "WINWORD", "EXCEL", "POWERPNT", "OUTLOOK", "MSACCESS", "MSPUB",
            "VISIO", "WINPROJ", "ONENOTE"
        };

        static void DiagnoseOfficeProcesses(List<DiagnosticItem> items)
        {
            List<string> running = new List<string>();
            double longestHours = 0;
            foreach (string name in OfficeProcessNames)
            {
                try
                {
                    foreach (Process process in Process.GetProcessesByName(name))
                    {
                        using (process)
                        {
                            double hours = 0;
                            try
                            {
                                hours = (DateTime.Now - process.StartTime)
                                    .TotalHours;
                            }
                            catch { }
                            if (hours > longestHours) longestHours = hours;
                            long memory = 0;
                            try { memory = process.WorkingSet64; } catch { }
                            running.Add(name + ".EXE up " +
                                hours.ToString("0.0",
                                    CultureInfo.InvariantCulture) +
                                " h, " + FormatBytes(memory));
                        }
                    }
                }
                catch
                {
                    // Best-effort diagnostics.
                }
            }
            items.Add(new DiagnosticItem
            {
                Component = "Office apps running",
                Status = running.Count == 0
                    ? "None running"
                    : running.Count + " process(es), longest " +
                      longestHours.ToString("0.0",
                          CultureInfo.InvariantCulture) + " h",
                Detail = running.Count == 0
                    ? "Word, Excel, Outlook and friends are all closed; " +
                      "cache cleanup can run now."
                    : string.Join(" | ", running.ToArray()) +
                      (longestHours >= 72
                          ? " | Over 72 h without closing: save work, " +
                            "close the apps, then clear Office cache."
                          : " | Close these apps before clearing cache.")
            });
        }

        // Cache folders that are safe to move aside: Office recreates
        // them. Deliberately NOT included: OST/PST data files, Word /
        // Excel AutoRecover folders (unsaved work), Outlook profile
        // settings (.srs, navigation pane) and signatures.
        static List<KeyValuePair<string, string>> OfficeCacheTargets()
        {
            List<KeyValuePair<string, string>> targets =
                new List<KeyValuePair<string, string>>();
            foreach (string version in new[] { "16.0", "15.0" })
            {
                targets.Add(new KeyValuePair<string, string>(
                    "Office document cache " + version,
                    Path.Combine(AppDataLocal, "Microsoft", "Office",
                        version, "OfficeFileCache")));
            }
            // RoamCache (autocomplete addresses) is deliberately not a
            // cache target: it holds user data, and touching it looks
            // like address harvesting to endpoint protection.
            targets.Add(new KeyValuePair<string, string>(
                "Outlook Offline Address Book",
                Path.Combine(AppDataLocal, "Microsoft", "Outlook",
                    "Offline Address Books")));
            targets.Add(new KeyValuePair<string, string>(
                "Outlook attachment temp cache",
                Path.Combine(AppDataLocal, "Microsoft", "Windows",
                    "INetCache", "Content.Outlook")));
            return targets;
        }

        static void DiagnoseOfficeCache(List<DiagnosticItem> items)
        {
            List<string> parts = new List<string>();
            long total = 0;
            foreach (KeyValuePair<string, string> target in OfficeCacheTargets())
            {
                if (!Directory.Exists(target.Value)) continue;
                long size = DirectorySize(target.Value);
                total += size;
                parts.Add(target.Key + ": " + FormatBytes(size));
            }
            items.Add(new DiagnosticItem
            {
                Component = "Office cache (Excel/Word/Outlook)",
                Status = parts.Count == 0
                    ? "No cache folders found"
                    : "Total " + FormatBytes(total),
                Detail = parts.Count == 0
                    ? "Nothing to clear."
                    : string.Join(" | ", parts.ToArray()) +
                      " | Clearing renames these to timestamped backups; " +
                      "OST/PST and AutoRecover are never touched."
            });
        }

        internal static Result ClearOfficeCache()
        {
            List<string> running = RunningOfficeApps();
            if (running.Count > 0)
                return Result.Failure(
                    "These Office apps are still running: " +
                    string.Join(", ", running.ToArray()) +
                    ". Save your work and close them completely, then " +
                    "try again. Nothing was changed.");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture);
            List<string> renamed = new List<string>();
            List<string> failed = new List<string>();
            long freed = 0;
            foreach (KeyValuePair<string, string> target in OfficeCacheTargets())
            {
                if (!Directory.Exists(target.Value)) continue;
                long size = DirectorySize(target.Value);
                try
                {
                    Directory.Move(target.Value,
                        target.Value + ".bak-" + stamp);
                    renamed.Add(target.Key + " (" + FormatBytes(size) + ")");
                    freed += size;
                }
                catch (Exception ex)
                {
                    failed.Add(target.Key + " (" + ex.Message + ")");
                }
            }
            AuditChainHelper.Append("M365ClearOfficeCache",
                "renamed=" + renamed.Count + " failed=" + failed.Count +
                " bytes=" + freed);
            if (renamed.Count == 0)
                return Result.Failure(
                    "No Office cache folders were moved aside." +
                    (failed.Count > 0
                        ? " Failed: " + string.Join(", ", failed.ToArray())
                        : " Cache may already be empty."));
            return Result.Success(
                "Office cache reset. Moved aside (not deleted), total " +
                FormatBytes(freed) + ":" + Environment.NewLine +
                string.Join(Environment.NewLine, renamed.ToArray()) +
                Environment.NewLine +
                "Backup suffix: .bak-" + stamp + Environment.NewLine +
                (failed.Count > 0
                    ? "Could not rename: " +
                      string.Join(", ", failed.ToArray()) +
                      Environment.NewLine
                    : string.Empty) +
                "Open Excel/Word/Outlook again; caches rebuild " +
                "automatically. First Outlook start may re-download the " +
                "address book. " +
                "Use Restore Office Cache if something looks wrong, " +
                "and delete the .bak folders later once all is well.");
        }

        internal static Result RestoreOfficeCache()
        {
            List<string> running = RunningOfficeApps();
            if (running.Count > 0)
                return Result.Failure(
                    "These Office apps are still running: " +
                    string.Join(", ", running.ToArray()) +
                    ". Close them completely first. Nothing was changed.");
            List<string> restored = new List<string>();
            foreach (KeyValuePair<string, string> target in OfficeCacheTargets())
            {
                string parent = Path.GetDirectoryName(target.Value);
                string name = Path.GetFileName(target.Value);
                if (string.IsNullOrEmpty(parent) ||
                    !Directory.Exists(parent))
                    continue;
                string latest = LatestBackupFolder(parent, name);
                if (latest == null) continue;
                try
                {
                    if (Directory.Exists(target.Value))
                    {
                        string aside = target.Value + ".replaced-" +
                            DateTime.Now.ToString("yyyyMMdd-HHmmss",
                                CultureInfo.InvariantCulture);
                        Directory.Move(target.Value, aside);
                    }
                    Directory.Move(latest, target.Value);
                    restored.Add(target.Key);
                }
                catch
                {
                    // Report exactly what came back below.
                }
            }
            AuditChainHelper.Append("M365RestoreOfficeCache",
                "restored=" + restored.Count);
            return restored.Count == 0
                ? Result.Failure(
                    "No Office cache backup (.bak-*) found to restore.")
                : Result.Success(
                    "Restored Office cache folder(s): " +
                    string.Join(", ", restored.ToArray()));
        }

        static List<string> RunningOfficeApps()
        {
            List<string> running = new List<string>();
            foreach (string name in OfficeProcessNames)
                if (IsProcessRunning(name)) running.Add(name + ".EXE");
            return running;
        }

        static void DiagnoseOutlook(List<DiagnosticItem> items)
        {
            List<string> profiles = OutlookProfiles();
            string defaultProfile = RegistryText(Registry.CurrentUser,
                @"Software\Microsoft\Office\16.0\Outlook", "DefaultProfile");
            items.Add(new DiagnosticItem
            {
                Component = "Outlook profiles",
                Status = profiles.Count == 0
                    ? "None found" : profiles.Count + " profile(s)",
                Detail = profiles.Count == 0
                    ? "No classic Outlook profile in the registry. New Outlook " +
                      "does not use these profiles."
                    : string.Join(", ", profiles.ToArray()) +
                      (string.IsNullOrEmpty(defaultProfile)
                          ? string.Empty : " | Default: " + defaultProfile)
            });

            List<string> accounts = OutlookAccountEmails();
            items.Add(new DiagnosticItem
            {
                Component = "Outlook mail sign-in",
                Status = accounts.Count == 0
                    ? "No account found"
                    : accounts.Count + " account(s)",
                Detail = accounts.Count == 0
                    ? "No mail account email found in classic Outlook " +
                      "profiles or Office identity. New Outlook keeps " +
                      "accounts in the cloud profile."
                    : string.Join(", ", accounts.ToArray()) +
                      ". Stored passwords are never read or shown; " +
                      "use Check Mail Sign-in for the password-prompt " +
                      "checklist."
            });

            List<string> dataFiles = new List<string>();
            long totalBytes = 0;
            CollectDataFiles(Path.Combine(AppDataLocal, "Microsoft", "Outlook"),
                dataFiles, ref totalBytes);
            CollectDataFiles(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Outlook Files"), dataFiles, ref totalBytes);
            items.Add(new DiagnosticItem
            {
                Component = "Outlook data files (OST/PST)",
                Status = dataFiles.Count == 0
                    ? "None found"
                    : dataFiles.Count + " file(s), " + FormatBytes(totalBytes),
                Detail = dataFiles.Count == 0
                    ? "No OST/PST in the standard locations."
                    : string.Join(Environment.NewLine, dataFiles.ToArray()) +
                      (totalBytes > 40L * 1024 * 1024 * 1024
                          ? Environment.NewLine +
                            "Warning: total over 40 GiB; very large OST files " +
                            "are a common cause of Outlook slowness."
                          : string.Empty)
            });

            List<string> signatures = SignatureNames();
            items.Add(new DiagnosticItem
            {
                Component = "Outlook signatures (local)",
                Status = signatures.Count == 0
                    ? "None found locally" : signatures.Count + " signature(s)",
                Detail = signatures.Count == 0
                    ? "No .htm signature in %APPDATA%\\Microsoft\\Signatures. " +
                      "New Outlook stores signatures in the cloud, so there " +
                      "may be nothing local to back up."
                    : string.Join(", ", signatures.ToArray())
            });
        }

        static void DiagnoseTeams(List<DiagnosticItem> items)
        {
            string classic = Path.Combine(AppDataRoaming, "Microsoft", "Teams");
            bool classicExists = Directory.Exists(classic);
            string newTeams = NewTeamsFolder();
            bool running = IsProcessRunning("Teams") || IsProcessRunning("ms-teams");
            if (!classicExists && newTeams == null)
            {
                items.Add(new DiagnosticItem
                {
                    Component = "Teams",
                    Status = "Not detected",
                    Detail = "Neither classic Teams data nor the new Teams " +
                        "package folder was found."
                });
                return;
            }
            List<string> parts = new List<string>();
            if (classicExists)
                parts.Add("Classic cache data: " +
                    FormatBytes(DirectorySize(classic)));
            if (newTeams != null)
                parts.Add("New Teams data: " +
                    FormatBytes(DirectorySize(newTeams)));
            items.Add(new DiagnosticItem
            {
                Component = "Teams",
                Status = running ? "Running" : "Not running",
                Detail = string.Join(" | ", parts.ToArray()) +
                    (running
                        ? " | Close Teams before clearing cache."
                        : string.Empty)
            });
        }

        static void DiagnoseOneDrive(List<DiagnosticItem> items)
        {
            bool running = IsProcessRunning("OneDrive");
            List<string> folders = new List<string>();
            foreach (string account in new[] { "Personal", "Business1", "Business2" })
            {
                string folder = RegistryText(Registry.CurrentUser,
                    @"Software\Microsoft\OneDrive\Accounts\" + account,
                    "UserFolder");
                if (!string.IsNullOrEmpty(folder))
                    folders.Add(account + ": " + RedactPath(folder) +
                        (Directory.Exists(folder) ? string.Empty : " (missing)"));
            }
            items.Add(new DiagnosticItem
            {
                Component = "OneDrive",
                Status = folders.Count == 0
                    ? "Not configured"
                    : (running ? "Running" : "Not running"),
                Detail = folders.Count == 0
                    ? "No OneDrive account folder in the registry."
                    : string.Join(Environment.NewLine, folders.ToArray())
            });
        }

        internal static string BuildDiagnosticReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Microsoft 365 diagnostic report");
            sb.AppendLine("Machine: " + Environment.MachineName);
            sb.AppendLine("Generated (UTC): " + DateTime.UtcNow.ToString(
                "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            sb.AppendLine("Note: no mail or document content was read. " +
                "User profile paths are redacted.");
            sb.AppendLine();
            foreach (DiagnosticItem item in Diagnose())
            {
                sb.AppendLine("[" + item.Component + "] " + item.Status);
                sb.AppendLine(item.Detail);
                sb.AppendLine();
            }
            return sb.ToString();
        }

        // ---------- signature + rules backup / restore ----------

        // Rules backup without automating Outlook: the user exports a
        // .rwz file in Outlook themselves and picks it here; this code
        // only packs that file next to the signatures. No COM, no MAPI,
        // no reading of mailbox data.
        internal static Result BackupSignaturesAndRules(string zipPath,
            string rulesFilePath)
        {
            if (string.IsNullOrWhiteSpace(zipPath))
                return Result.Failure("No destination file chosen.");
            bool includeRules = !string.IsNullOrWhiteSpace(rulesFilePath);
            if (includeRules && !File.Exists(rulesFilePath))
                return Result.Failure(
                    "Rules file not found: " + rulesFilePath);
            List<string> signatureFiles = SignatureFiles();
            if (signatureFiles.Count == 0 && !includeRules)
            {
                return Result.Failure(
                    "Nothing to back up: no local signature files found " +
                    "and no exported rules (.rwz) file was chosen. " +
                    "New Outlook keeps signatures and rules in the cloud.");
            }

            try
            {
                string folder = Path.GetDirectoryName(Path.GetFullPath(zipPath));
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                JArray manifestFiles = new JArray();
                using (FileStream stream = new FileStream(zipPath, FileMode.Create,
                    FileAccess.Write, FileShare.None))
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (string file in signatureFiles)
                    {
                        string relative = RelativePath(SignaturesFolder, file);
                        string entryName = "Signatures/" +
                            relative.Replace('\\', '/');
                        AddFileToZip(zip, file, entryName);
                        manifestFiles.Add(new JObject
                        {
                            ["entry"] = entryName,
                            ["sha256"] = Sha256Hex(file),
                            ["bytes"] = new FileInfo(file).Length
                        });
                    }
                    if (includeRules)
                    {
                        AddFileToZip(zip, rulesFilePath, "rules.rwz");
                        manifestFiles.Add(new JObject
                        {
                            ["entry"] = "rules.rwz",
                            ["sha256"] = Sha256Hex(rulesFilePath),
                            ["bytes"] = new FileInfo(rulesFilePath).Length
                        });
                    }
                    AddTextToZip(zip, "README.txt",
                        "Outlook signature + rules backup\r\n" +
                        "Created (UTC): " + DateTime.UtcNow.ToString(
                            "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                        "\r\nMachine: " + Environment.MachineName + "\r\n\r\n" +
                        "Signatures: restore with AIO Tools IT Helpdesk > " +
                        "Microsoft 365 Repair > Restore Signatures, or copy " +
                        "the Signatures folder content to " +
                        "%APPDATA%\\Microsoft\\Signatures.\r\n" +
                        "Rules: " + (includeRules
                            ? "rules.rwz was exported by the user in Outlook. " +
                              "Import it in Outlook: File > Manage Rules " +
                              "& Alerts > Options > Import Rules.\r\n"
                            : "no rules file was included. Export one in " +
                              "Outlook: File > Manage Rules & Alerts > " +
                              "Options > Export Rules.\r\n") +
                        "Exchange/Microsoft 365 rules mostly live " +
                        "server-side with the mailbox and follow the " +
                        "account.\r\n");
                    JObject manifest = new JObject
                    {
                        ["schema"] = "aio.outlook-backup",
                        ["schemaVersion"] = 2,
                        ["createdUtc"] = DateTime.UtcNow.ToString(
                            "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                        ["machineName"] = Environment.MachineName,
                        ["signatureFileCount"] = signatureFiles.Count,
                        ["rulesFileIncluded"] = includeRules,
                        ["files"] = manifestFiles
                    };
                    AddTextToZip(zip, "manifest.json",
                        manifest.ToString(Formatting.Indented));
                }
                AuditChainHelper.Append("M365BackupSignaturesRules",
                    "signatureFiles=" + signatureFiles.Count +
                    " rulesFile=" + (includeRules ? "yes" : "no"));
                return Result.Success(
                    "Backup written to " + zipPath + Environment.NewLine +
                    "Signature files: " + signatureFiles.Count +
                    Environment.NewLine +
                    (includeRules
                        ? "Rules file packed as rules.rwz."
                        : "No rules file included. Export .rwz in " +
                          "Outlook and run backup again to include it."));
            }
            catch (Exception ex)
            {
                return Result.Failure("Backup failed: " + ex.Message);
            }
        }

        internal static Result RestoreSignatures(string zipPath)
        {
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
                return Result.Failure("Backup file not found.");
            try
            {
                List<KeyValuePair<string, byte[]>> entries =
                    new List<KeyValuePair<string, byte[]>>();
                using (FileStream stream = new FileStream(zipPath, FileMode.Open,
                    FileAccess.Read, FileShare.Read))
                using (ZipArchive zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        string name = entry.FullName.Replace('\\', '/');
                        if (!name.StartsWith("Signatures/",
                                StringComparison.OrdinalIgnoreCase))
                            continue;
                        string relative = name.Substring("Signatures/".Length);
                        if (relative.Length == 0 || relative.EndsWith("/"))
                            continue;
                        // Zip-slip guard: never write outside the
                        // signatures folder, whatever the package claims.
                        string destination = Path.GetFullPath(Path.Combine(
                            SignaturesFolder,
                            relative.Replace('/', Path.DirectorySeparatorChar)));
                        string root = Path.GetFullPath(SignaturesFolder) +
                            Path.DirectorySeparatorChar;
                        if (!destination.StartsWith(root,
                                StringComparison.OrdinalIgnoreCase))
                            return Result.Failure(
                                "Backup package contains an unsafe path: " +
                                entry.FullName + ". Restore refused.");
                        using (Stream entryStream = entry.Open())
                        using (MemoryStream memory = new MemoryStream())
                        {
                            entryStream.CopyTo(memory);
                            entries.Add(new KeyValuePair<string, byte[]>(
                                destination, memory.ToArray()));
                        }
                    }
                }
                if (entries.Count == 0)
                    return Result.Failure(
                        "This package contains no signature files under " +
                        "Signatures/. Nothing was changed.");

                string backupNote = string.Empty;
                if (Directory.Exists(SignaturesFolder) &&
                    Directory.GetFiles(SignaturesFolder, "*",
                        SearchOption.AllDirectories).Length > 0)
                {
                    string backupFolder = SignaturesFolder + ".bak-" +
                        DateTime.Now.ToString("yyyyMMdd-HHmmss",
                            CultureInfo.InvariantCulture);
                    Directory.Move(SignaturesFolder, backupFolder);
                    backupNote = "Previous signatures kept at " +
                        RedactPath(backupFolder) + Environment.NewLine;
                }
                Directory.CreateDirectory(SignaturesFolder);
                foreach (KeyValuePair<string, byte[]> entry in entries)
                {
                    string dir = Path.GetDirectoryName(entry.Key);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllBytes(entry.Key, entry.Value);
                }
                AuditChainHelper.Append("M365RestoreSignatures",
                    "files=" + entries.Count);
                return Result.Success(
                    "Restored " + entries.Count + " signature file(s) to " +
                    "%APPDATA%\\Microsoft\\Signatures." + Environment.NewLine +
                    backupNote +
                    "Restart classic Outlook, then pick the signature in " +
                    "File > Options > Mail > Signatures if it is not " +
                    "selected automatically.");
            }
            catch (Exception ex)
            {
                return Result.Failure("Restore failed: " + ex.Message);
            }
        }

        // Guidance only. This module never automates Outlook or reads
        // mailbox rules itself; the user exports/imports .rwz in
        // Outlook, which keeps the feature transparent to endpoint
        // protection and to the user.
        internal static Result RulesGuidance()
        {
            return Result.Success(
                "Outlook rules are exported and imported inside Outlook:" +
                Environment.NewLine +
                "Export: File > Manage Rules & Alerts > Options > " +
                "Export Rules, save the .rwz file." + Environment.NewLine +
                "Then run Backup Signatures + Rules here and choose " +
                "that .rwz file to pack it with the signatures." +
                Environment.NewLine +
                "Import: File > Manage Rules & Alerts > Options > " +
                "Import Rules." + Environment.NewLine +
                "Note: Exchange/Microsoft 365 rules mostly live " +
                "server-side with the mailbox and follow the account " +
                "to a new PC automatically.");
        }

        // ---------- Teams cache (rename to backup, restorable) ----------

        static readonly string[] TeamsCacheFolders =
        {
            "Cache", "Code Cache", "GPUCache", "blob_storage",
            "databases", "IndexedDB", "Local Storage", "tmp"
        };

        internal static Result ClearTeamsCache()
        {
            if (IsProcessRunning("Teams") || IsProcessRunning("ms-teams"))
                return Result.Failure(
                    "Teams is still running. Close Teams completely " +
                    "(including the tray icon), then try again. " +
                    "Nothing was changed.");
            string classic = Path.Combine(AppDataRoaming, "Microsoft", "Teams");
            if (!Directory.Exists(classic))
                return Result.Failure(
                    "Classic Teams data folder not found. New Teams cache " +
                    "lives in its app package and is reset through " +
                    "Windows Settings > Apps > Microsoft Teams > " +
                    "Advanced options > Reset. Nothing was changed.");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss",
                CultureInfo.InvariantCulture);
            List<string> renamed = new List<string>();
            List<string> failed = new List<string>();
            foreach (string name in TeamsCacheFolders)
            {
                string source = Path.Combine(classic, name);
                if (!Directory.Exists(source)) continue;
                try
                {
                    Directory.Move(source, source + ".bak-" + stamp);
                    renamed.Add(name);
                }
                catch (Exception ex)
                {
                    failed.Add(name + " (" + ex.Message + ")");
                }
            }
            AuditChainHelper.Append("M365ClearTeamsCache",
                "renamed=" + renamed.Count + " failed=" + failed.Count);
            if (renamed.Count == 0)
                return Result.Failure(
                    "No Teams cache folders were renamed." +
                    (failed.Count > 0
                        ? " Failed: " + string.Join(", ", failed.ToArray())
                        : " Cache may already be empty."));
            return Result.Success(
                "Teams cache moved aside (not deleted): " +
                string.Join(", ", renamed.ToArray()) + Environment.NewLine +
                "Backup suffix: .bak-" + stamp + Environment.NewLine +
                (failed.Count > 0
                    ? "Could not rename: " +
                      string.Join(", ", failed.ToArray()) + Environment.NewLine
                    : string.Empty) +
                "Start Teams and sign in again if asked. Use Restore " +
                "Teams Cache if something looks wrong.");
        }

        internal static Result RestoreTeamsCache()
        {
            if (IsProcessRunning("Teams") || IsProcessRunning("ms-teams"))
                return Result.Failure(
                    "Teams is still running. Close Teams completely " +
                    "first. Nothing was changed.");
            string classic = Path.Combine(AppDataRoaming, "Microsoft", "Teams");
            if (!Directory.Exists(classic))
                return Result.Failure("Classic Teams data folder not found.");
            List<string> restored = new List<string>();
            foreach (string name in TeamsCacheFolders)
            {
                string latest = LatestBackupFolder(classic, name);
                if (latest == null) continue;
                string target = Path.Combine(classic, name);
                try
                {
                    if (Directory.Exists(target))
                    {
                        string aside = target + ".replaced-" +
                            DateTime.Now.ToString("yyyyMMdd-HHmmss",
                                CultureInfo.InvariantCulture);
                        Directory.Move(target, aside);
                    }
                    Directory.Move(latest, target);
                    restored.Add(name);
                }
                catch
                {
                    // Keep going with the other folders; the summary
                    // below reports exactly what came back.
                }
            }
            AuditChainHelper.Append("M365RestoreTeamsCache",
                "restored=" + restored.Count);
            return restored.Count == 0
                ? Result.Failure(
                    "No Teams cache backup (.bak-*) found to restore.")
                : Result.Success(
                    "Restored Teams cache folder(s): " +
                    string.Join(", ", restored.ToArray()));
        }

        static string LatestBackupFolder(string parent, string name)
        {
            string latest = null;
            try
            {
                foreach (string dir in Directory.GetDirectories(
                    parent, name + ".bak-*"))
                {
                    if (latest == null ||
                        string.Compare(dir, latest,
                            StringComparison.OrdinalIgnoreCase) > 0)
                        latest = dir;
                }
            }
            catch
            {
                return null;
            }
            return latest;
        }

        // ---------- open Windows/Office dialogs ----------

        internal static Result CheckMailSignIn()
        {
            List<string> accounts = OutlookAccountEmails();
            List<string> profiles = OutlookProfiles();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Outlook mail sign-in check");
            sb.AppendLine("Profiles: " + (profiles.Count == 0
                ? "none found (classic Outlook)"
                : string.Join(", ", profiles.ToArray())));
            sb.AppendLine("Accounts: " + (accounts.Count == 0
                ? "none found in profile/Office identity"
                : string.Join(", ", accounts.ToArray())));
            sb.AppendLine();
            sb.AppendLine("Stored passwords are not read or displayed. " +
                "Modern Microsoft 365 sign-in uses OAuth/MFA tokens, " +
                "so there is often no reusable mail password on the PC " +
                "to check, and typing the password into a checker " +
                "would not prove Outlook can sign in.");
            sb.AppendLine();
            sb.AppendLine("If Outlook keeps asking for the password:");
            sb.AppendLine("1. Confirm the same account signs in at " +
                "outlook.office.com, including MFA.");
            sb.AppendLine("2. Open Credential Manager and remove stale " +
                "MicrosoftOffice / Outlook / MS.Outlook entries for " +
                "that account, then restart Outlook and sign in once.");
            sb.AppendLine("3. In Outlook: File > Account Settings > " +
                "check the account; for Exchange/M365 it should use " +
                "modern authentication, not an app password.");
            sb.AppendLine("4. Ctrl+right-click the Outlook tray icon > " +
                "Connection Status to see whether it is Connected, " +
                "Disconnected or Needs Password.");
            sb.AppendLine("5. If only this PC fails, create a new " +
                "Outlook profile from Mail Profiles and test before " +
                "deleting the old one.");
            return Result.Success(sb.ToString());
        }

        internal static Result OpenCredentialManager()
        {
            return OpenExternal("control.exe",
                "/name Microsoft.CredentialManager",
                "Opened Windows Credential Manager. Under Windows " +
                "Credentials, look for MicrosoftOffice / Outlook / " +
                "MS.Outlook entries. Remove only stale entries for " +
                "the affected account, then restart Outlook.");
        }

        static List<string> OutlookAccountEmails()
        {
            List<string> emails = new List<string>();
            foreach (string version in new[] { "16.0", "15.0" })
            {
                CollectEmailsFromRegistry(
                    @"Software\Microsoft\Office\" + version +
                    @"\Outlook\Profiles", emails, 0);
                CollectEmailsFromRegistry(
                    @"Software\Microsoft\Office\" + version +
                    @"\Common\Identity\Identities", emails, 0);
            }
            emails.Sort(StringComparer.OrdinalIgnoreCase);
            return emails;
        }

        static void CollectEmailsFromRegistry(string path,
            List<string> emails, int depth)
        {
            if (depth > 5) return;
            try
            {
                using (RegistryKey key =
                    Registry.CurrentUser.OpenSubKey(path))
                {
                    if (key == null) return;
                    foreach (string valueName in key.GetValueNames())
                    {
                        object value = key.GetValue(valueName);
                        string text = value as string;
                        byte[] bytes = value as byte[];
                        if (text == null && bytes != null)
                        {
                            text = Encoding.Unicode.GetString(bytes) +
                                " " + Encoding.ASCII.GetString(bytes);
                        }
                        if (string.IsNullOrEmpty(text)) continue;
                        foreach (Match match in Regex.Matches(text,
                            @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+" +
                            @"\.[A-Za-z]{2,}"))
                        {
                            string email = match.Value.Trim();
                            if (!emails.Exists(e => string.Equals(e,
                                    email,
                                    StringComparison.OrdinalIgnoreCase)))
                                emails.Add(email);
                        }
                    }
                    foreach (string sub in key.GetSubKeyNames())
                        CollectEmailsFromRegistry(path + "\\" + sub,
                            emails, depth + 1);
                }
            }
            catch
            {
                // Best-effort diagnostics; never fail the scan.
            }
        }

        internal static Result OpenMailProfiles()
        {
            return OpenExternal("control.exe", "mlcfg32.cpl",
                "Opened the Mail (Outlook profile) dialog. If it does not " +
                "appear, classic Outlook may not be installed.");
        }

        internal static Result OpenOfficeRepair()
        {
            return OpenExternal("control.exe", "appwiz.cpl",
                "Opened Programs and Features. Select Microsoft 365 / " +
                "Office > Change > Quick Repair first; Online Repair " +
                "reinstalls and takes longer.");
        }

        static Result OpenExternal(string fileName, string arguments,
            string successMessage)
        {
            try
            {
                Process.Start(new ProcessStartInfo(fileName, arguments)
                {
                    UseShellExecute = true
                });
                return Result.Success(successMessage);
            }
            catch (Exception ex)
            {
                return Result.Failure(
                    "Could not open " + fileName + " " + arguments +
                    ": " + ex.Message);
            }
        }

        // ---------- internals ----------

        static List<string> OutlookProfiles()
        {
            List<string> profiles = new List<string>();
            foreach (string version in new[] { "16.0", "15.0" })
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Office\" + version +
                        @"\Outlook\Profiles"))
                    {
                        if (key == null) continue;
                        foreach (string name in key.GetSubKeyNames())
                            if (!profiles.Contains(name)) profiles.Add(name);
                    }
                }
                catch
                {
                    // Registry access is best-effort diagnostics.
                }
            }
            return profiles;
        }

        static List<string> SignatureNames()
        {
            List<string> names = new List<string>();
            try
            {
                if (!Directory.Exists(SignaturesFolder)) return names;
                foreach (string file in Directory.GetFiles(
                    SignaturesFolder, "*.htm"))
                    names.Add(Path.GetFileNameWithoutExtension(file));
            }
            catch
            {
                // Best-effort diagnostics.
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        static List<string> SignatureFiles()
        {
            List<string> files = new List<string>();
            try
            {
                if (!Directory.Exists(SignaturesFolder)) return files;
                files.AddRange(Directory.GetFiles(SignaturesFolder, "*",
                    SearchOption.AllDirectories));
            }
            catch
            {
                return new List<string>();
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        static void CollectDataFiles(string folder, List<string> results,
            ref long totalBytes)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                foreach (string pattern in new[] { "*.ost", "*.pst" })
                {
                    foreach (string file in Directory.GetFiles(folder, pattern))
                    {
                        long size = 0;
                        try { size = new FileInfo(file).Length; } catch { }
                        totalBytes += size;
                        results.Add(RedactPath(file) + " (" +
                            FormatBytes(size) + ")");
                    }
                }
            }
            catch
            {
                // Best-effort diagnostics.
            }
        }

        static string NewTeamsFolder()
        {
            try
            {
                string packages = Path.Combine(AppDataLocal, "Packages");
                if (!Directory.Exists(packages)) return null;
                foreach (string dir in Directory.GetDirectories(
                    packages, "MSTeams_*"))
                    return dir;
            }
            catch
            {
                return null;
            }
            return null;
        }

        static bool IsProcessRunning(string name)
        {
            try
            {
                Process[] processes = Process.GetProcessesByName(name);
                bool running = processes.Length > 0;
                foreach (Process process in processes) process.Dispose();
                return running;
            }
            catch
            {
                return false;
            }
        }

        static long DirectorySize(string folder)
        {
            long total = 0;
            try
            {
                foreach (string file in Directory.GetFiles(folder, "*",
                    SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(file).Length; } catch { }
                }
            }
            catch
            {
                // Locked/unreadable files make the size a lower bound;
                // diagnostics wording already treats it as data size.
            }
            return total;
        }

        static string RegistryText(RegistryKey root, string path, string name)
        {
            try
            {
                using (RegistryKey key = root.OpenSubKey(path))
                {
                    if (key == null) return string.Empty;
                    object value = key.GetValue(name);
                    return value == null ? string.Empty : value.ToString().Trim();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        static string ChannelName(string channelUrl)
        {
            if (string.IsNullOrEmpty(channelUrl)) return "unknown";
            if (channelUrl.IndexOf("492350f6", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Current";
            if (channelUrl.IndexOf("55338b82", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Monthly Enterprise";
            if (channelUrl.IndexOf("7ffbc6bf", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Semi-Annual Enterprise";
            if (channelUrl.IndexOf("5445d1f5", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Beta";
            if (channelUrl.IndexOf("b8f9b850", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Current (Preview)";
            return channelUrl;
        }

        static void AddFileToZip(ZipArchive zip, string file, string entryName)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryName,
                CompressionLevel.Optimal);
            using (Stream entryStream = entry.Open())
            using (FileStream fileStream = new FileStream(file, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite))
            {
                fileStream.CopyTo(entryStream);
            }
        }

        static void AddTextToZip(ZipArchive zip, string entryName, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryName,
                CompressionLevel.Optimal);
            using (Stream entryStream = entry.Open())
            using (StreamWriter writer = new StreamWriter(entryStream,
                new UTF8Encoding(false)))
            {
                writer.Write(text);
            }
        }

        static string RelativePath(string root, string file)
        {
            string fullRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string fullFile = Path.GetFullPath(file);
            return fullFile.StartsWith(fullRoot,
                    StringComparison.OrdinalIgnoreCase)
                ? fullFile.Substring(fullRoot.Length)
                : Path.GetFileName(file);
        }

        static string Sha256Hex(string file)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(file, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                    sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static string RedactPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            string user = Environment.UserName;
            if (!string.IsNullOrEmpty(user))
                path = path.Replace("\\" + user + "\\", "\\<user>\\");
            return path;
        }

        static string ValueOr(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        internal static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "N/A";
            string[] units = { "B", "KiB", "MiB", "GiB", "TiB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            return value.ToString(unit == 0 ? "0" : "0.0",
                CultureInfo.InvariantCulture) + " " + units[unit];
        }

    }
}
