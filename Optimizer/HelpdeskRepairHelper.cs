using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.ServiceProcess;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Safe, reversible IT Helpdesk daily quick-repair utilities:
    /// - Print Spooler queue reset
    /// - DNS cache flush & registration
    /// - Domain / GPO & NTP time status check + gpupdate
    /// - Microsoft Teams cache cleanup (never touches user documents or credentials)
    /// </summary>
    internal static class HelpdeskRepairHelper {
        internal sealed class RepairResult {
            public bool Success;
            public string Output;
        }

        /// <summary>
        /// Stops Print Spooler, removes stuck .SPL/.SHD queue files, and restarts Spooler.
        /// </summary>
        internal static RepairResult ResetPrintSpooler()
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                sb.AppendLine("[1/3] Stopping Print Spooler service...");
                using (ServiceController sc = new ServiceController("Spooler"))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending)
                    {
                        sc.Stop();
                        sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
                    }
                    sb.AppendLine("      Spooler status: " + sc.Status);

                    sb.AppendLine("[2/3] Clearing stuck print queue files...");
                    string spoolDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "spool", "PRINTERS");
                    int removed = 0;
                    if (Directory.Exists(spoolDir))
                    {
                        foreach (string file in Directory.GetFiles(spoolDir))
                        {
                            try
                            {
                                File.Delete(file);
                                removed++;
                            }
                            catch (Exception ex)
                            {
                                sb.AppendLine("      Skipped " + Path.GetFileName(file) + ": " + ex.Message);
                            }
                        }
                    }
                    sb.AppendLine("      Removed " + removed + " queued job file(s).");

                    sb.AppendLine("[3/3] Starting Print Spooler service...");
                    sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(15));
                    sb.AppendLine("      Spooler status: " + sc.Status);
                }

                AppLog.Info("helpdesk-repair", "ResetPrintSpooler succeeded");
                return new RepairResult { Success = true, Output = sb.ToString() };
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex.Message);
                AppLog.Error("helpdesk-repair", "ResetPrintSpooler failed: " + ex.Message);
                return new RepairResult { Success = false, Output = sb.ToString() };
            }
        }

        /// <summary>
        /// Safe non-destructive DNS flush + client DNS re-registration.
        /// </summary>
        internal static RepairResult FlushDnsAndRegister()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== ipconfig /flushdns ===");
            sb.AppendLine(SupportBundleHelper.RunCommandCapture("ipconfig.exe", "/flushdns", 10000).Trim());
            sb.AppendLine();
            sb.AppendLine("=== ipconfig /registerdns ===");
            sb.AppendLine(SupportBundleHelper.RunCommandCapture("ipconfig.exe", "/registerdns", 15000).Trim());
            AppLog.Info("helpdesk-repair", "FlushDnsAndRegister completed");
            return new RepairResult { Success = true, Output = sb.ToString() };
        }

        /// <summary>
        /// Read-only Domain / Time Sync health check + optional Group Policy refresh (gpupdate /force).
        /// </summary>
        internal static RepairResult CheckDomainAndRefreshGpo(bool runGpUpdate)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== DOMAIN & TIME STATUS ===");
            sb.AppendLine("Machine : " + Environment.MachineName);
            sb.AppendLine("Domain  : " + Environment.UserDomainName);
            sb.AppendLine();
            sb.AppendLine("--- w32tm /query /status ---");
            sb.AppendLine(SupportBundleHelper.RunCommandCapture("w32tm.exe", "/query /status", 10000).Trim());

            if (runGpUpdate)
            {
                sb.AppendLine();
                sb.AppendLine("--- gpupdate /force ---");
                sb.AppendLine(SupportBundleHelper.RunCommandCapture("gpupdate.exe", "/force", 30000).Trim());
            }

            AppLog.Info("helpdesk-repair", "CheckDomainAndRefreshGpo runGpUpdate=" + runGpUpdate);
            return new RepairResult { Success = true, Output = sb.ToString() };
        }

        /// <summary>
        /// Clears Microsoft Teams (New & Classic) local cache folders safely.
        /// Only removes cache subdirectories; never touches user files or OS folders.
        /// </summary>
        internal static RepairResult ClearTeamsCache()
        {
            StringBuilder sb = new StringBuilder();
            try
            {
                // Warn if Teams is currently running
                Process[] running = Process.GetProcessesByName("ms-teams");
                Process[] runningClassic = Process.GetProcessesByName("Teams");
                if (running.Length > 0 || runningClassic.Length > 0)
                {
                    sb.AppendLine("NOTE: Microsoft Teams is currently running. Close Teams completely first so locked cache files can be removed.");
                }

                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string roamingApp = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

                string[] targets =
                {
                    Path.Combine(localApp, "Packages", "MSTeams_8wekyb3d8bbwe", "LocalCache", "Microsoft", "MSTeams"),
                    Path.Combine(roamingApp, "Microsoft", "Teams", "Cache"),
                    Path.Combine(roamingApp, "Microsoft", "Teams", "Code Cache"),
                    Path.Combine(roamingApp, "Microsoft", "Teams", "GPUCache"),
                    Path.Combine(roamingApp, "Microsoft", "Teams", "Service Worker", "CacheStorage")
                };

                int deletedFiles = 0;
                long freedBytes = 0;
                foreach (string dir in targets)
                {
                    if (!Directory.Exists(dir)) continue;
                    sb.AppendLine("Cleaning: " + dir);
                    foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    {
                        try
                        {
                            long len = new FileInfo(file).Length;
                            File.Delete(file);
                            deletedFiles++;
                            freedBytes += len;
                        }
                        catch { }
                    }
                }

                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "Done. Removed {0} cache file(s) ({1:0.0} MB freed).",
                    deletedFiles, freedBytes / (1024.0 * 1024.0)));
                AppLog.Info("helpdesk-repair", "ClearTeamsCache files=" + deletedFiles + " bytes=" + freedBytes);
                return new RepairResult { Success = true, Output = sb.ToString() };
            }
            catch (Exception ex)
            {
                sb.AppendLine("ERROR: " + ex.Message);
                AppLog.Error("helpdesk-repair", "ClearTeamsCache failed: " + ex.Message);
                return new RepairResult { Success = false, Output = sb.ToString() };
            }
        }
    }
}
