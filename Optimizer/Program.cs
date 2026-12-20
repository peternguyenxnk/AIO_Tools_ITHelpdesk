using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Optimizer {
    static class Program {
        /// <summary>
        /// Version properties. Do NOT leave them empty
        /// </summary>
        internal readonly static float Major = 1;
        internal readonly static float Minor = 2;
        internal readonly static bool EXPERIMENTAL_BUILD = false;

        // Single source of truth for the displayed version is the
        // assembly version (Properties/AssemblyInfo.cs, kept in sync
        // with version.txt and the published exe name). The legacy
        // Major/Minor floats above said 1.2 while the product was
        // 1.0.1, so the header/status bar showed the wrong version
        // (owner report 2026-12-19); never display them again.
        internal static string GetCurrentVersionTostring()
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null)
                    return string.Format(CultureInfo.InvariantCulture,
                        "{0}.{1}.{2}", v.Major, v.Minor, Math.Max(0, v.Build));
            }
            catch { }
            return "1.0.2";
        }

        // Build stamp shown next to the version: exe file write time
        // (UTC), so the owner can tell two downloads of the same version apart.
        internal static string GetBuildStampString()
        {
            try
            {
                string path = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    return File.GetLastWriteTimeUtc(path).ToString(
                        "yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
            }
            catch { }
            return string.Empty;
        }

        internal static float GetCurrentVersionToFloat()
        {
            // Legacy float form (major.minor) only; the full x.y.z
            // string does not parse as a float.
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null) return v.Major + v.Minor / 10f;
            }
            catch { }
            return Major + Minor / 10f;
        }

        internal static bool SILENT_MODE = false;
        internal static int DPI_PREFERENCE;

        // Enables the corresponding Windows tab for Windows Server machines,
        // as well as the Advanced tweaks tab
        internal static bool UNSAFE_MODE = false;

        const string _jsonAssembly = @"Optimizer.Newtonsoft.Json.dll";

        internal static MainForm _MainForm;

        static string _adminMissingMessage = Constants.APP_NAME + " needs to be run as administrator!\nApp will now close...";
        static string _unsupportedMessage = Constants.APP_NAME + " works with Windows 7 and higher!\nApp will now close...";

        static string _confInvalidVersionMsg = "Windows version does not match!";
        static string _confInvalidFormatMsg = "Config file is in invalid format!";
        static string _confNotFoundMsg = "Config file does not exist!";
        static string _argInvalidMsg = "Invalid argument! Example: AIOToolsITHelpdesk.exe /config=win10.json";
        static string _alreadyRunningMsg = Constants.APP_NAME + " is already running in the background!";

        // Legacy mutex name kept so an older build and this build still
        // detect each other as the same single-instance app.
        const string MUTEX_GUID = @"{AITOOLS-OPTIMIZER-0EFC7B8A-D1FC-467F-B4B1-0117C643FE19}";
        internal static Mutex MUTEX;
        static bool _notRunning;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        // Startup trace + crash + runtime log: AppLog writes to a
        // "logs" folder next to the exe (fallback %APPDATA%\AIO_Helpdesk\logs
        // when the exe folder is not writable) and never throws, so a
        // silent startup failure still leaves evidence for troubleshooting.
        internal static string TraceLogPath
        {
            get { return AppLog.StartupTracePath; }
        }

        internal static void Trace(string step)
        {
            AppLog.Trace(step);
        }

        static void Fatal(string where, Exception ex, int exitCode)
        {
            Trace("FATAL " + where + ": " + ex.GetType().FullName + ": " + ex.Message);
            try { Logger.LogError(where, ex.Message, ex.StackTrace); } catch { }
            AppLog.Crash(where, ex);
            if (!SILENT_MODE)
            {
                try
                {
                    MessageBox.Show(Constants.APP_NAME + " could not start.\n\n" + ex.GetType().Name + ": " + ex.Message
                        + "\n\nDetails were written to the logs folder:\n" + AppLog.LogDirectory,
                        Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            }
            Environment.Exit(exitCode);
        }

        [STAThread]
        static void Main(string[] switches)
        {
            Trace("Main entered, args=" + switches.Length);
            try { MainInner(switches); }
            catch (Exception ex) { Fatal("Program.Main", ex, 13); }
        }

        static void MainInner(string[] switches)
        {
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                AppLog.Error("Program.ThreadException", e.Exception);
                try { Logger.LogError("Program.ThreadException", e.Exception.Message, e.Exception.StackTrace); } catch { }
            };
            AppDomain.CurrentDomain.AssemblyResolve += CurrentDomain_AssemblyResolve;
            EmbeddedAssembly.Load(_jsonAssembly, _jsonAssembly.Replace("Optimizer.", string.Empty));

            int dpiValue;
            object dpiRaw = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\ThemeManager", "LastLoadedDPI", "96");
            DPI_PREFERENCE = int.TryParse(Convert.ToString(dpiRaw, CultureInfo.InvariantCulture), out dpiValue) ? dpiValue : 96;
            Trace("embedded assembly + DPI ok, dpi=" + DPI_PREFERENCE);
            bool elevated = false;
            try { elevated = Utilities.IsAdmin(); } catch { }
            AppLog.LogSessionStart(elevated, switches.Length == 1 ? "switch" : "gui");
            if (DPI_PREFERENCE <= 0)
            {
                DPI_PREFERENCE = 96;
            }

            if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Batch C item 10: silent scheduled report. Handled BEFORE the
            // single-instance mutex and before any UI so the weekly Task
            // Scheduler run works while the GUI is open and never shows a
            // window. The task runs elevated (/rl HIGHEST, /it logged-on
            // only, no stored password - see ScheduledReportHelper), which
            // satisfies the requireAdministrator manifest without a UAC
            // prompt. Exit codes: 0 sent, 3 some channels failed (queued),
            // 2 no enabled+valid channel, 1 generation failed.
            if (switches.Length == 1 &&
                string.Equals(switches[0].Trim(), ScheduledReportHelper.SilentSwitch,
                              StringComparison.OrdinalIgnoreCase))
            {
                SILENT_MODE = true;
                if (!Utilities.IsCompatible())
                {
                    Environment.Exit(1);
                    return;
                }
                CoreHelper.Deploy();
                LoadSettings();
                AppLog.Info("dispatch", "silent scheduled report started");
                int exitCode = ScheduledReportHelper.RunSilentReportAsync()
                    .GetAwaiter().GetResult();
                AppLog.Info("dispatch", "silent scheduled report finished, exit=" + exitCode);
                Environment.Exit(exitCode);
                return;
            }

            // Batch D item 13: silent weekly YARA scan. Same placement as
            // /sendreport: before the single-instance mutex and before any
            // UI, so it works while the GUI is open and never shows a
            // window. Exit codes: 0 no matches, 4 matches found, 3 dispatch
            // failed (queued), 1 scan could not run. See
            // ScheduledYaraScanHelper.
            if (switches.Length == 1 &&
                string.Equals(switches[0].Trim(), ScheduledYaraScanHelper.SilentSwitch,
                              StringComparison.OrdinalIgnoreCase))
            {
                SILENT_MODE = true;
                if (!Utilities.IsCompatible())
                {
                    Environment.Exit(1);
                    return;
                }
                CoreHelper.Deploy();
                LoadSettings();
                AppLog.Info("yara", "silent scheduled scan started");
                int yaraExitCode = ScheduledYaraScanHelper.RunSilentScanAsync()
                    .GetAwaiter().GetResult();
                AppLog.Info("yara", "silent scheduled scan finished, exit=" + yaraExitCode);
                Environment.Exit(yaraExitCode);
                return;
            }

            // Copy Queue headless scheduled run: /copyqueue="<preset>"
            // (or /copyqueue-selftest). Same placement as /sendreport:
            // before the single-instance mutex and before any UI.
            // Exit codes: 0 ok, 3 finished with errors, 2 invalid
            // preset/job or unconfirmed dangerous mode, 1 failure.
            if (switches.Length == 1 &&
                (switches[0].Trim().StartsWith(CopyQueueHelper.HeadlessSwitch,
                     StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(switches[0].Trim(), CopyQueueHelper.SelfTestSwitch,
                     StringComparison.OrdinalIgnoreCase)))
            {
                SILENT_MODE = true;
                if (!Utilities.IsCompatible())
                {
                    Environment.Exit(1);
                    return;
                }
                CoreHelper.Deploy();
                LoadSettings();
                if (string.Equals(switches[0].Trim(),
                        CopyQueueHelper.SelfTestSwitch,
                        StringComparison.OrdinalIgnoreCase))
                {
                    Environment.Exit(CopyQueueHelper.RunSelfTests());
                    return;
                }
                string presetPath = switches[0].Trim()
                    .Substring(CopyQueueHelper.HeadlessSwitch.Length)
                    .Trim().Trim('"');
                AppLog.Info("copyqueue", "headless run started");
                int copyExitCode = CopyQueueHelper.RunHeadless(presetPath);
                AppLog.Info("copyqueue",
                    "headless run finished, exit=" + copyExitCode);
                Environment.Exit(copyExitCode);
                return;
            }

            // Elevation FIRST, mutex second. Previously the non-elevated
            // parent held the mutex while spawning the elevated child; the
            // child could see "already running" and exit silently (and a
            // medium-integrity process opening a high-integrity mutex can
            // throw UnauthorizedAccessException). The embedded
            // requireAdministrator manifest normally makes this fallback
            // unreachable.
            if (!Utilities.IsAdmin())
            {
                Trace("not admin, relaunching elevated");
                try
                {
                    string file = Process.GetCurrentProcess().MainModule.FileName;
                    ProcessStartInfo p = new ProcessStartInfo(file);
                    p.Verb = "runas";
                    p.UseShellExecute = true;
                    p.WorkingDirectory = Path.GetDirectoryName(file);
                    p.Arguments = string.Join(" ", switches.Select(s => s.Contains(" ") ? "\"" + s + "\"" : s));
                    Process.Start(p);
                }
                catch (Exception ex)
                {
                    Trace("elevation failed: " + ex.GetType().Name + ": " + ex.Message);
                    MessageBox.Show(_adminMissingMessage, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Environment.Exit(11);
                }
                Environment.Exit(0);
                return;
            }
            Trace("admin ok");

            // single-instance mechanism (after elevation)
            try
            {
                MUTEX = new Mutex(false, MUTEX_GUID);
                try { _notRunning = MUTEX.WaitOne(3000); }
                catch (AbandonedMutexException) { _notRunning = true; }
            }
            catch (UnauthorizedAccessException ex)
            {
                Trace("mutex access denied (another integrity level instance?): " + ex.Message);
                _notRunning = false;
            }
            Trace("mutex acquired=" + _notRunning);

            if (!_notRunning)
            {
                MessageBox.Show(_alreadyRunningMsg + "\n\nCheck the system tray (overflow arrow). If no window appears, end AIO_Helpdesk_Tools in Task Manager > Details, then launch again.",
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Environment.Exit(10);
                return;
            }

            if (!Utilities.IsCompatible())
            {
                HelperForm f = new HelperForm(null, MessageType.Error, _unsupportedMessage);
                f.ShowDialog();
                Environment.Exit(0);
                return;
            }

            CoreHelper.Deploy();

            if (switches.Length > 1)
            {
                // Multiple switches were silently ignored (GUI opened).
                // Refuse honestly with a usage exit code instead.
                Trace("multiple arguments refused: " + switches.Length);
                MessageBox.Show(_argInvalidMsg + "\n\nOnly one switch at a time is supported.",
                    Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Environment.Exit(2);
                return;
            }

            if (switches.Length == 1)
            {
                string rawArg = switches[0].Trim();
                string arg = rawArg.ToLowerInvariant();

                // UNSAFE mode switch (allows running on Windows Server 2008+)
                if (arg == "/unsafe")
                {
                    UNSAFE_MODE = true;
                    StartMainForm();
                    return;
                }

                if (arg == "/repair")
                {
                    Utilities.Repair(true);
                    return;
                }

                if (arg == "/disablehpet")
                {
                    Utilities.DisableHPET();
                    Environment.Exit(0);
                    return;
                }
                if (arg == "/enablehpet")
                {
                    Utilities.EnableHPET();
                    Environment.Exit(0);
                    return;
                }

                // [!!!] unlock all cores instruction 
                if (arg == "/unlockcores")
                {
                    Utilities.UnlockAllCores();
                    Environment.Exit(0);
                    return;
                }

                if (arg.StartsWith("/svchostsplit="))
                {
                    string x = arg.Substring("/svchostsplit=".Length);
                    int result;
                    if (x.Length == 0 || x.Any(c => !char.IsDigit(c)) ||
                        !int.TryParse(x, out result))
                    {
                        MessageBox.Show(_argInvalidMsg + "\n\n/svchostsplit= needs a number (RAM in KB).",
                            Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        Environment.Exit(2);
                        return;
                    }
                    Utilities.DisableSvcHostProcessSplitting(result);
                    Environment.Exit(0);
                    return;
                }

                if (arg == "/resetsvchostsplit")
                {
                    Utilities.EnableSvcHostProcessSplitting();
                    Environment.Exit(0);
                    return;
                }

                if (arg == "/version")
                {
                    if (!EXPERIMENTAL_BUILD) FluentMessageBox.Show($"{Constants.APP_NAME}: {GetCurrentVersionTostring()}\n\nBy: {Constants.AUTHOR}\n\n{Constants.GITHUB_REPO}", Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    else FluentMessageBox.Show($"{Constants.APP_NAME}: EXPERIMENTAL BUILD. PLEASE DELETE AFTER TESTING.\n\nBy: {Constants.AUTHOR}\n\n{Constants.GITHUB_REPO}", Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);

                    Environment.Exit(0);
                    return;
                }
                // instruct to restart in safe-mode
                if (arg == "/restart=safemode")
                {
                    RestartInSafeMode();
                }

                // instruct to restart normally
                if (arg == "/restart=normal")
                {
                    RestartInNormalMode();
                }

                // other options for disabling specific tools
                if (arg.StartsWith("/disable="))
                {
                    string x = arg.Substring("/disable=".Length);
                    string[] opts = x.Split(',');
                    string[] knownTools = { Constants.INDICIUM_TOOL, Constants.UNINSTALL_TOOL, Constants.UWP_TOOL,
                        Constants.APPS_TOOL, Constants.HOSTS_EDITOR, Constants.STARTUP_TOOL,
                        Constants.CLEANER_TOOL, Constants.INTEGRATOR_TOOL, Constants.PINGER_TOOL };
                    string unknownTool = opts.FirstOrDefault(o => !knownTools.Contains(o.Trim()));
                    if (unknownTool != null)
                    {
                        MessageBox.Show(_argInvalidMsg + "\n\nUnknown tool in /disable=: " + unknownTool +
                            "\nKnown: " + string.Join(", ", knownTools),
                            Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        Environment.Exit(2);
                        return;
                    }

                    bool? o1, o2, o3, o4, o5, o6, o7, o8;
                    if (opts.Contains(Constants.INDICIUM_TOOL)) o1 = true; else o1 = null;
                    if (opts.Contains(Constants.UNINSTALL_TOOL) || opts.Contains(Constants.UWP_TOOL)) o2 = true; else o2 = null;
                    if (opts.Contains(Constants.APPS_TOOL)) o3 = true; else o3 = null;
                    if (opts.Contains(Constants.HOSTS_EDITOR)) o4 = true; else o4 = null;
                    if (opts.Contains(Constants.STARTUP_TOOL)) o5 = true; else o5 = null;
                    if (opts.Contains(Constants.CLEANER_TOOL)) o6 = true; else o6 = null;
                    if (opts.Contains(Constants.INTEGRATOR_TOOL)) o7 = true; else o7 = null;
                    if (opts.Contains(Constants.PINGER_TOOL)) o8 = true; else o8 = null;

                    StartMainForm(new bool?[] { o1, o2, o3, o4, o5, o6, o7, o8 });
                    return;
                }

                if (arg.StartsWith("/config="))
                {
                    UNSAFE_MODE = true;
                    // Preserve the file name's case: lowercasing the whole
                    // argument broke case-sensitive paths/names.
                    string fileName = rawArg.Substring("/config=".Length).Trim().Trim('"');

                    if (!File.Exists(fileName))
                    {
                        FluentMessageBox.Show(_confNotFoundMsg, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Environment.Exit(2);
                        return;
                    }

                    SilentOps.GetSilentConfig(fileName);

                    if (SilentOps.CurrentSilentConfig == null)
                    {
                        FluentMessageBox.Show(_confInvalidFormatMsg, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Environment.Exit(2);
                        return;
                    }
                    if (!SilentOps.ProcessWindowsVersionCompatibility())
                    {
                        FluentMessageBox.Show(_confInvalidVersionMsg, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Information);
                        Environment.Exit(2);
                        return;
                    }
                    SILENT_MODE = true;
                    LoadSettings();
                    SilentOps.ProcessAllActions();
                    OptionsHelper.SaveSettings();
                    return;
                }

                // Unknown switch: refuse with a usage exit code instead of
                // opening the GUI as if the switch had worked.
                Trace("unknown argument refused");
                MessageBox.Show(_argInvalidMsg, Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Environment.Exit(2);
                return;
            }
            else
            {
                StartMainForm();
            }
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception error = e.ExceptionObject as Exception;
            if (error == null) { Trace("UnhandledException non-Exception object"); return; }
            AppLog.Crash("Program.Main-UnhandledException", error);
            try { Logger.LogError("Program.Main-UnhandledException", error.Message, error.StackTrace); } catch { }
            if (!SILENT_MODE)
            {
                try
                {
                    MessageBox.Show(Constants.APP_NAME + " hit an unexpected error and will close.\n\n"
                        + error.GetType().Name + ": " + error.Message
                        + "\n\nDetails were written to the logs folder:\n" + AppLog.LogDirectory,
                        Constants.APP_NAME, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            }
        }

        private static void LoadSettings()
        {
            // for backward compatibility
            OptionsHelper.LegacyCheck();

            // load settings, if there is no settings, load defaults
            try
            {
                // show FirstRunForm/Language Selector if app is running first time
                if (!File.Exists(OptionsHelper.SettingsFile))
                {
                    OptionsHelper.LoadSettings();
                    if (!SILENT_MODE)
                    {
                        FirstRunForm frf = new FirstRunForm();
                        frf.ShowDialog();
                    }
                }
                else
                {
                    OptionsHelper.LoadSettings();
                }

                //if (!Options.CurrentOptions.DisableOptimizerTelemetry)
                //{
                //    TelemetryHelper.EnableTelemetryService();
                //}

                // ideal place to replace internal messages from translation list
                _adminMissingMessage = OptionsHelper.TranslationList["adminMissingMsg"];
                _unsupportedMessage = OptionsHelper.TranslationList["unsupportedMsg"];
                _confInvalidFormatMsg = OptionsHelper.TranslationList["confInvalidFormatMsg"];
                _confInvalidVersionMsg = OptionsHelper.TranslationList["confInvalidVersionMsg"];
                _confNotFoundMsg = OptionsHelper.TranslationList["confNotFoundMsg"];
                _argInvalidMsg = OptionsHelper.TranslationList["argInvalidMsg"];
                _alreadyRunningMsg = OptionsHelper.TranslationList["alreadyRunningMsg"];
            }
            catch (Exception ex)
            {
                // Was: silent Environment.Exit(0) before MainForm.
                Fatal("Program.Main-LoadSettings", ex, 12);
            }
        }

        internal static void RestartInSafeMode()
        {
            Utilities.RunCommand("bcdedit /set {current} safeboot Minimal");
            Thread.Sleep(500);
            Utilities.Reboot();

            Environment.Exit(0);
        }

        internal static void RestartInNormalMode()
        {
            Utilities.RunCommand("bcdedit /deletevalue {current} safeboot");
            Thread.Sleep(500);
            Utilities.Reboot();

            Environment.Exit(0);
        }

        private static void StartMainForm()
        {
            Trace("LoadSettings start");
            LoadSettings();
            Trace("LoadSettings ok, MainForm ctor start");
            _MainForm = new MainForm();
            Trace("MainForm ctor ok, Application.Run");
            _MainForm.Load += MainForm_Load;
            Application.Run(_MainForm);
            AppLog.Info("session", "main window closed, exiting");
            Trace("Application.Run returned");
        }

        private static void StartMainForm(bool?[] codes)
        {
            LoadSettings();
            _MainForm = new MainForm(codes[0], codes[3], codes[2], codes[1], codes[4], codes[5], codes[6], codes[7]);
            _MainForm.Load += MainForm_Load;
            Application.Run(_MainForm);
        }

        private static void MainForm_Load(object sender, EventArgs e)
        {
            // Computer Health Report: Before snapshot at app open
            // (background, in-memory only; see ComputerHealthReport).
            ComputerHealthReport.CaptureBeforeInBackground();
            _MainForm.TopMost = true;
            _MainForm.Activate();
            _MainForm.TopMost = false;
        }

        private static Assembly CurrentDomain_AssemblyResolve(object sender, ResolveEventArgs args)
        {
            return EmbeddedAssembly.Get(args.Name);
        }
    }
}
