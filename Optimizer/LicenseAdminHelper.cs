using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Documented Microsoft licensing administration (slmgr.vbs/ospp.vbs).
    /// Local machine only, absolute cscript path, no shell. Command lines
    /// containing keys are never logged; captured output is key-redacted.
    /// KMS host values are only what the owner types (their organization
    /// server) - no public KMS endpoint is suggested or bundled.
    /// </summary>
    internal static class LicenseAdminHelper {
        internal sealed class Result {
            public bool Success;
            public string Output = string.Empty;
        }

        static readonly Regex FullKeyRegex = new Regex(
            @"\b[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}\b|\b[A-Za-z0-9]{25}\b",
            RegexOptions.Compiled);
        static readonly Regex KeyInputRegex = new Regex(
            @"^[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}$", RegexOptions.Compiled);
        static readonly Regex HostRegex = new Regex(
            @"^[A-Za-z0-9._-]{1,253}$", RegexOptions.Compiled);

        internal static bool IsValidKey(string key)
        {
            return !string.IsNullOrWhiteSpace(key) && KeyInputRegex.IsMatch(key.Trim());
        }

        internal static bool IsValidLast5(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                Regex.IsMatch(value.Trim(), @"^[A-Za-z0-9]{5}$");
        }

        internal static bool IsValidHost(string host)
        {
            return !string.IsNullOrWhiteSpace(host) && HostRegex.IsMatch(host.Trim());
        }

        internal static string Redact(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return FullKeyRegex.Replace(text, match =>
            {
                string compact = match.Value.Replace("-", string.Empty);
                return "XXXXX-XXXXX-XXXXX-XXXXX-" +
                    compact.Substring(compact.Length - 5).ToUpperInvariant();
            });
        }

        internal static string FindOspp()
        {
            string[] roots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            };
            string[] relative =
            {
                @"Microsoft Office\root\Office16\ospp.vbs",
                @"Microsoft Office\Office16\ospp.vbs",
                @"Microsoft Office\root\Office15\ospp.vbs",
                @"Microsoft Office\Office15\ospp.vbs"
            };
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                foreach (string rel in relative)
                {
                    string path = Path.Combine(root, rel);
                    if (File.Exists(path)) return path;
                }
            }
            return string.Empty;
        }

        internal static Task<Result> RunWindowsAsync(string option, string argument)
        {
            string slmgr = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "slmgr.vbs");
            return RunScriptAsync(slmgr, "/" + option, argument, option);
        }

        internal static Task<Result> RunOfficeAsync(string option, string argument)
        {
            string ospp = FindOspp();
            if (ospp.Length == 0)
            {
                return Task.FromResult(new Result
                {
                    Success = false,
                    Output = "ospp.vbs not found. Volume-license Office (LTSC/2016/2019) " +
                        "was not detected; Microsoft 365/subscription Office does not use ospp.vbs. " +
                        "Check File > Account in an Office app."
                });
            }
            string arg = string.IsNullOrEmpty(argument)
                ? "/" + option
                : "/" + option + ":" + argument;
            return RunScriptAsync(ospp, arg, null, option);
        }

        static Task<Result> RunScriptAsync(string script, string firstArg,
            string secondArg, string optionForLog)
        {
            return Task.Run(() =>
            {
                try
                {
                    string cscript = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.System),
                        "cscript.exe");
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = cscript,
                        Arguments = "//nologo \"" + script + "\" " + firstArg +
                            (string.IsNullOrEmpty(secondArg) ? string.Empty : " " + secondArg),
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    using (Process process = Process.Start(psi))
                    {
                        if (process == null)
                            return new Result { Success = false, Output = "Could not start cscript.exe." };
                        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                        Task<string> stderr = process.StandardError.ReadToEndAsync();
                        if (!process.WaitForExit(120000))
                        {
                            try { process.Kill(); } catch (Exception) { }
                            AppLog.Warn("license", "admin option " + optionForLog + " timed out");
                            return new Result
                            {
                                Success = false,
                                Output = "Timed out after 120 seconds; process stopped."
                            };
                        }
                        Task.WaitAll(new Task[] { stdout, stderr }, 5000);
                        string output = Redact((stdout.Result ?? string.Empty) +
                            (stderr.Result ?? string.Empty)).Trim();
                        bool error = output.IndexOf("Error:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            process.ExitCode != 0;
                        AppLog.Info("license", "admin option " + optionForLog +
                            " exit=" + process.ExitCode);
                        return new Result
                        {
                            Success = !error,
                            Output = output.Length > 0 ? output :
                                "Completed with exit code " + process.ExitCode + " (no output)."
                        };
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Warn("license", "admin option " + optionForLog +
                        " failed " + ex.GetType().Name);
                    return new Result
                    {
                        Success = false,
                        Output = "Failed: " + ex.GetType().Name + " - " + ex.Message
                    };
                }
            });
        }
    }
}
