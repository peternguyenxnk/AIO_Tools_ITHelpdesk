using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Central run log for troubleshooting. Primary location is a "logs"
    /// folder next to the executable (portable ZIP layout), so a user can
    /// zip and send it. If the exe folder is not writable (e.g. installed
    /// under Program Files), it falls back to
    /// %APPDATA%\AIO_Helpdesk\logs, then %TEMP%\AIO_Helpdesk\logs
    /// (legacy fallback folder name kept so existing logs stay in
    /// one place across the AIO_Helpdesk_Tools rename).
    /// Logging NEVER throws and never blocks startup: every public method
    /// swallows its own failures. Secrets must never be passed in; as a
    /// second line of defence, token/password-style values and URL query
    /// strings are redacted and messages are truncated.
    /// Files: app.log (runtime events), startup-trace.log (startup
    /// milestones), crash.log (fatal errors). Each rotates at 5 MB,
    /// keeping 3 archives (.1/.2/.3).
    /// </summary>
    internal static class AppLog {
        const long MaxLogBytes = 5L * 1024L * 1024L;
        const int KeepArchives = 3;
        const int MaxMessageChars = 4000;

        static readonly object Sync = new object();
        static string _logDirectory;
        static bool _usingFallback;
        static bool _sessionLogged;

        internal static string LogDirectory
        {
            get { EnsureDirectory(); return _logDirectory; }
        }

        internal static bool UsingFallback
        {
            get { EnsureDirectory(); return _usingFallback; }
        }

        internal static string AppLogPath { get { return Path.Combine(LogDirectory, "app.log"); } }
        internal static string StartupTracePath { get { return Path.Combine(LogDirectory, "startup-trace.log"); } }
        internal static string CrashLogPath { get { return Path.Combine(LogDirectory, "crash.log"); } }

        static void EnsureDirectory()
        {
            if (_logDirectory != null) return;
            lock (Sync)
            {
                if (_logDirectory != null) return;

                string exeDir = null;
                try { exeDir = AppDomain.CurrentDomain.BaseDirectory; } catch { }
                if (string.IsNullOrEmpty(exeDir))
                {
                    try { exeDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName); }
                    catch { }
                }

                if (!string.IsNullOrEmpty(exeDir))
                {
                    string candidate = Path.Combine(exeDir, "logs");
                    if (TryUseDirectory(candidate))
                    {
                        _logDirectory = candidate;
                        _usingFallback = false;
                        return;
                    }
                }

                try
                {
                    string appData = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                        "AIO_Helpdesk", "logs");
                    if (TryUseDirectory(appData))
                    {
                        _logDirectory = appData;
                        _usingFallback = true;
                        return;
                    }
                }
                catch { }

                string temp = Path.Combine(Path.GetTempPath(), "AIO_Helpdesk", "logs");
                TryUseDirectory(temp);
                _logDirectory = temp;
                _usingFallback = true;
            }
        }

        // A directory counts as usable only if we can create it and write
        // + delete a probe file inside it. Protected folders (Program
        // Files without elevation, read-only media) fail here and the
        // caller falls back instead of failing startup.
        static bool TryUseDirectory(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string probe = Path.Combine(directory, ".write-probe-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch { return false; }
        }

        internal static void Info(string category, string message)
        {
            Write("app.log", "INFO", category, message);
        }

        internal static void Warn(string category, string message)
        {
            Write("app.log", "WARN", category, message);
        }

        internal static void Error(string category, string message)
        {
            Write("app.log", "ERROR", category, message);
        }

        internal static void Error(string category, Exception ex)
        {
            if (ex == null) { Error(category, "(no exception)"); return; }
            Write("app.log", "ERROR", category,
                ex.GetType().FullName + ": " + ex.Message + Environment.NewLine + ex.StackTrace);
        }

        /// <summary>Startup milestone; mirrored to app.log so one file
        /// tells the whole session story.</summary>
        internal static void Trace(string step)
        {
            Write("startup-trace.log", "TRACE", "startup", step);
            Write("app.log", "INFO", "startup", step);
        }

        internal static void Crash(string where, Exception ex)
        {
            string detail = ex == null ? "(no exception)" : ex.ToString();
            Write("crash.log", "FATAL", where, detail);
            Write("app.log", "ERROR", where, detail);
            // Full stack in the trace too: type+message alone (index -1)
            // cannot name the culprit line (owner incident 2026-12-19).
            Write("startup-trace.log", "FATAL", where, detail);
        }

        /// <summary>One header block per process: version/build, OS,
        /// architecture, elevation, log location. No user name, no
        /// hostname, no config values.</summary>
        internal static void LogSessionStart(bool elevated, string mode)
        {
            lock (Sync)
            {
                if (_sessionLogged) return;
                _sessionLogged = true;
            }
            try
            {
                string version = "?";
                try
                {
                    Assembly asm = Assembly.GetExecutingAssembly();
                    Version v = asm.GetName().Version;
                    if (v != null) version = v.ToString();
                }
                catch { }

                string exeName = "?";
                try { exeName = Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName); }
                catch { }

                Info("session", "=== AIO Tools IT Helpdesk session start ===");
                Info("session", "version=" + version
                    + " exe=" + exeName
                    + " mode=" + (string.IsNullOrEmpty(mode) ? "gui" : mode)
                    + " elevated=" + elevated);
                Info("session", "os=" + Environment.OSVersion.VersionString
                    + " process64=" + Environment.Is64BitProcess
                    + " os64=" + Environment.Is64BitOperatingSystem
                    + " clr=" + Environment.Version
                    + " cpuCount=" + Environment.ProcessorCount);
                Info("session", "logDirectory=" + LogDirectory
                    + (UsingFallback ? " (fallback: exe folder not writable)" : " (exe folder)"));
            }
            catch { }
        }

        internal static bool OpenLogFolder()
        {
            try
            {
                string dir = LogDirectory;
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
                Info("logs", "opened logs folder");
                return true;
            }
            catch (Exception ex)
            {
                Error("logs", ex);
                return false;
            }
        }

        static void Write(string fileName, string level, string category, string message)
        {
            try
            {
                EnsureDirectory();
                string line = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)
                    + " [" + level + "] pid=" + Process.GetCurrentProcess().Id
                    + " [" + Safe(category) + "] " + Safe(message) + Environment.NewLine;
                lock (Sync)
                {
                    string path = Path.Combine(_logDirectory, fileName);
                    try
                    {
                        RotateIfNeeded(path);
                        File.AppendAllText(path, line, new UTF8Encoding(false));
                    }
                    catch
                    {
                        // Folder became unwritable mid-session (removed,
                        // permission change): switch once to the fallback
                        // and retry, so later evidence is not lost.
                        if (!_usingFallback && SwitchToFallback())
                        {
                            string retry = Path.Combine(_logDirectory, fileName);
                            RotateIfNeeded(retry);
                            File.AppendAllText(retry, line, new UTF8Encoding(false));
                        }
                    }
                }
            }
            catch { }
        }

        static bool SwitchToFallback()
        {
            try
            {
                string appData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "AIO_Helpdesk", "logs");
                if (TryUseDirectory(appData))
                {
                    _logDirectory = appData;
                    _usingFallback = true;
                    return true;
                }
            }
            catch { }
            return false;
        }

        static void RotateIfNeeded(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                if (new FileInfo(path).Length < MaxLogBytes) return;

                string oldest = path + "." + KeepArchives;
                if (File.Exists(oldest)) File.Delete(oldest);
                for (int i = KeepArchives - 1; i >= 1; i--)
                {
                    string src = path + "." + i;
                    if (File.Exists(src)) File.Move(src, path + "." + (i + 1));
                }
                File.Move(path, path + ".1");
            }
            catch { }
        }

        static readonly Regex SecretPattern = new Regex(
            @"(?i)\b(token|password|passwd|secret|api[_-]?key|authorization|webhook)\b\s*[:=]\s*\S+",
            RegexOptions.Compiled);
        static readonly Regex UrlQueryPattern = new Regex(
            @"(?i)(https?://[^\s?]+)\?[^\s]+",
            RegexOptions.Compiled);

        static string Safe(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            try
            {
                text = SecretPattern.Replace(text, "$1=[redacted]");
                text = UrlQueryPattern.Replace(text, "$1?[redacted]");
            }
            catch { }
            if (text.Length > MaxMessageChars)
                text = text.Substring(0, MaxMessageChars) + " ...[truncated]";
            return text;
        }
    }
}
