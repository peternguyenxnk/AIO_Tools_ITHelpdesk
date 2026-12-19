using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace Optimizer {
    /// <summary>
    /// Headless P0 verification gate: "AIO_Helpdesk_&lt;Version&gt;.exe /selftest".
    ///
    /// Separated logic only (no UI): Program.MainInner routes the switch here
    /// BEFORE the single-instance mutex, the elevation fallback, settings
    /// loading and any window, so the check itself needs no GUI and can run
    /// while the main window is open. Honest limit: the embedded manifest is
    /// requireAdministrator, so Windows still shows a UAC prompt for ANY
    /// launch of this exe, including /selftest; the checks below perform no
    /// privileged operation. CI runners (admin, UAC off) run it unattended
    /// against the packaged folder as a release gate.
    ///
    /// Checks (counts/names only, never secrets or config values):
    ///   1. version - assembly version present; when the exe carries the
    ///      published AIO_Helpdesk_X.Y.Z.exe name, X.Y.Z must match the
    ///      assembly version; version.txt beside the exe, when present,
    ///      must match too (the packaged ZIP does not ship version.txt).
    ///   2. logs writable - create/write/delete a probe file in
    ///      AppLog.LogDirectory (probe contains no secret).
    ///   3. tools/rules presence - tools\yara64.exe,
    ///      tools\yara-release.json, rules\helpdesk_template.yar and at
    ///      least one rules\*.yar beside the exe (packaged ZIP layout;
    ///      a bare dev bin\ folder is expected to FAIL this on purpose).
    ///   4. i18n EN/VN key parity - embedded EN and VN resources parse and
    ///      expose exactly the same key set.
    ///   5. hover catalog - FeatureDescriptions has no duplicate
    ///      scope+label key and no empty EN/VN text.
    ///   6. PDF library - the pinned PDFsharp-GDI 6.2.4 (MIT) DLL
    ///      closure sits beside the exe and actually loads: a 1-page
    ///      probe PDF is created in temp, reopened and deleted. This
    ///      is the CI proof that NuGet restore + CopyLocal + packaging
    ///      shipped a working PDF library (docs/PDF_LIBRARY_DECISION.md).
    ///
    /// Output: one PASS/FAIL/INFO line per check to the parent console
    /// (AttachConsole, best effort - this is a WinExe) and to
    /// logs\selftest.log, plus an AppLog summary line.
    /// Exit code: 0 = every check passed, 1 = at least one FAIL.
    /// </summary>
    internal static class SelfTestHelper {
        internal const string Switch = "/selftest";

        // ATTACH_PARENT_PROCESS (-1): documented kernel32 AttachConsole
        // value that attaches this GUI-subsystem process to the console of
        // its parent (cmd/PowerShell/CI) so PASS/FAIL lines are visible.
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool AttachConsole(int processId);

        sealed class Result {
            internal string Name;
            internal bool Passed;
            internal bool IsInfo;
            internal string Detail;
        }

        internal static bool IsSelfTestSwitch(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return false;
            string a = arg.Trim();
            return string.Equals(a, Switch, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase);
        }

        internal static int Run()
        {
            try { AttachConsole(-1); } catch { }
            List<Result> results = new List<Result>();
            string exeDir = ExeDirectory();

            CheckVersion(results, exeDir);
            CheckLogsWritable(results);
            CheckToolsAndRules(results, exeDir);
            CheckI18nParity(results);
            CheckHoverCatalog(results);
            CheckPdfLibrary(results, exeDir);

            int failures = 0;
            StringBuilder report = new StringBuilder();
            report.AppendLine("AIO Tools IT Helpdesk /selftest - " +
                DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            report.AppendLine("Exe folder: " + (exeDir ?? "(unknown)"));
            for (int i = 0; i < results.Count; i++)
            {
                Result r = results[i];
                if (!r.Passed && !r.IsInfo) failures++;
                string tag = r.IsInfo ? "INFO" : (r.Passed ? "PASS" : "FAIL");
                report.AppendLine(tag + " " + r.Name + " - " + r.Detail);
            }
            report.AppendLine(failures == 0
                ? "SELFTEST PASS (exit 0)"
                : "SELFTEST FAIL: " + failures + " check(s) failed (exit 1)");

            string text = report.ToString();
            try { Console.WriteLine(text); } catch { }
            WriteSelfTestLog(text);
            try
            {
                if (failures == 0) AppLog.Info("selftest", "PASS, checks=" + results.Count);
                else AppLog.Warn("selftest", "FAIL, failures=" + failures + " of " + results.Count);
            }
            catch { }
            return failures == 0 ? 0 : 1;
        }

        static string ExeDirectory()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(dir)) return dir.TrimEnd('\\', '/');
            }
            catch { }
            try
            {
                return Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
            }
            catch { return null; }
        }

        static void Add(List<Result> results, string name, bool passed, string detail)
        {
            results.Add(new Result { Name = name, Passed = passed, IsInfo = false, Detail = detail });
        }

        static void AddInfo(List<Result> results, string name, string detail)
        {
            results.Add(new Result { Name = name, Passed = true, IsInfo = true, Detail = detail });
        }

        static void CheckPdfLibrary(List<Result> results, string exeDir)
        {
            // Exact runtime closure of PDFsharp-GDI 6.2.4 on net48
            // (see Optimizer.csproj references + docs/PDF_LIBRARY_DECISION.md).
            string[] dlls =
            {
                "PdfSharp-gdi.dll", "PdfSharp.Shared.dll", "PdfSharp.System.dll",
                "Microsoft.Extensions.Logging.Abstractions.dll",
                "Microsoft.Extensions.DependencyInjection.Abstractions.dll",
                "Microsoft.Bcl.AsyncInterfaces.dll",
                "System.Threading.Tasks.Extensions.dll",
                "System.Memory.dll", "System.Buffers.dll",
                "System.Numerics.Vectors.dll",
                "System.Runtime.CompilerServices.Unsafe.dll"
            };
            try
            {
                if (string.IsNullOrEmpty(exeDir))
                {
                    Add(results, "pdf library", false, "exe folder unknown");
                    return;
                }
                List<string> missing = new List<string>();
                foreach (string dll in dlls)
                    if (!File.Exists(Path.Combine(exeDir, dll))) missing.Add(dll);
                if (missing.Count > 0)
                {
                    Add(results, "pdf library", false,
                        "missing beside the exe: " + string.Join(", ", missing.ToArray()) +
                        " (packaging must ship the PDFsharp 6.2.4 DLL closure)");
                    return;
                }
                string detail;
                bool ok = PdfLibraryHelper.ProbeLibrary(out detail);
                Add(results, "pdf library", ok, detail);
            }
            catch (Exception ex)
            {
                Add(results, "pdf library", false,
                    ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void CheckVersion(List<Result> results, string exeDir)
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v == null)
                {
                    Add(results, "version", false, "assembly version is missing");
                    return;
                }
                string assemblyVersion = v.Major + "." + v.Minor + "." + v.Build;
                string exeName = null;
                try { exeName = Path.GetFileName(Process.GetCurrentProcess().MainModule.FileName); }
                catch { }
                string named;
                if (BuildStampNaming.TryParsePublishedExeVersion(exeName, out named))
                {
                    Add(results, "version", named == assemblyVersion,
                        "exe name version " + named + ", assembly version " + assemblyVersion +
                        (named == assemblyVersion ? "" : " (MISMATCH)"));
                }
                else
                {
                    Add(results, "version", true,
                        "assembly version " + assemblyVersion + ", exe name '" +
                        (exeName ?? "?") + "' is not the published AIO_Helpdesk_X.Y.Z.exe name (dev build?)");
                }

                if (!string.IsNullOrEmpty(exeDir))
                {
                    string versionFile = Path.Combine(exeDir, "version.txt");
                    if (File.Exists(versionFile))
                    {
                        string fileVersion = BuildStampNaming.NormalizeVersion(
                            File.ReadAllText(versionFile));
                        Add(results, "version.txt", fileVersion == assemblyVersion,
                            "version.txt=" + fileVersion + ", assembly=" + assemblyVersion);
                    }
                    else
                    {
                        AddInfo(results, "version.txt",
                            "not beside the exe (expected in the packaged ZIP; version.txt is a repo file)");
                    }
                }
            }
            catch (Exception ex)
            {
                Add(results, "version", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void CheckLogsWritable(List<Result> results)
        {
            string probe = null;
            try
            {
                string dir = AppLog.LogDirectory;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                {
                    Add(results, "logs writable", false,
                        "log directory missing: " + (dir ?? "(null)"));
                    return;
                }
                probe = Path.Combine(dir,
                    "selftest-probe-" + Process.GetCurrentProcess().Id + ".tmp");
                File.WriteAllText(probe, "selftest probe, no secrets\r\n");
                string readBack = File.ReadAllText(probe);
                bool ok = readBack.IndexOf("selftest probe", StringComparison.Ordinal) >= 0;
                Add(results, "logs writable", ok,
                    dir + (AppLog.UsingFallback ? " (fallback location)" : ""));
            }
            catch (Exception ex)
            {
                Add(results, "logs writable", false, ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                try { if (probe != null && File.Exists(probe)) File.Delete(probe); }
                catch { }
            }
        }

        static void CheckToolsAndRules(List<Result> results, string exeDir)
        {
            try
            {
                if (string.IsNullOrEmpty(exeDir))
                {
                    Add(results, "tools/rules presence", false, "exe folder unknown");
                    return;
                }
                string yara = Path.Combine(exeDir, "tools", "yara64.exe");
                string yaraManifest = Path.Combine(exeDir, "tools", "yara-release.json");
                string template = Path.Combine(exeDir, "rules", "helpdesk_template.yar");
                string rulesDir = Path.Combine(exeDir, "rules");
                int ruleCount = 0;
                if (Directory.Exists(rulesDir))
                {
                    ruleCount = Directory.GetFiles(rulesDir, "*.yar").Length
                              + Directory.GetFiles(rulesDir, "*.yara").Length;
                }
                List<string> missing = new List<string>();
                if (!File.Exists(yara)) missing.Add("tools\\yara64.exe");
                if (!File.Exists(yaraManifest)) missing.Add("tools\\yara-release.json");
                if (!File.Exists(template)) missing.Add("rules\\helpdesk_template.yar");
                if (ruleCount == 0) missing.Add("rules\\*.yar (none found)");
                if (missing.Count == 0)
                {
                    Add(results, "tools/rules presence", true,
                        "tools\\yara64.exe + yara-release.json + " + ruleCount + " rule file(s) in rules\\");
                }
                else
                {
                    Add(results, "tools/rules presence", false,
                        "missing beside the exe: " + string.Join(", ", missing.ToArray()) +
                        " - run /selftest from the extracted release ZIP folder");
                }
            }
            catch (Exception ex)
            {
                Add(results, "tools/rules presence", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void CheckI18nParity(List<Result> results)
        {
            try
            {
                JObject en = JObject.Parse(Properties.Resources.EN);
                JObject vn = JObject.Parse(Properties.Resources.VN);
                HashSet<string> enKeys = new HashSet<string>(StringComparer.Ordinal);
                HashSet<string> vnKeys = new HashSet<string>(StringComparer.Ordinal);
                foreach (JProperty p in en.Properties()) enKeys.Add(p.Name);
                foreach (JProperty p in vn.Properties()) vnKeys.Add(p.Name);
                List<string> onlyEn = new List<string>();
                List<string> onlyVn = new List<string>();
                foreach (string k in enKeys) if (!vnKeys.Contains(k)) onlyEn.Add(k);
                foreach (string k in vnKeys) if (!enKeys.Contains(k)) onlyVn.Add(k);
                onlyEn.Sort(StringComparer.Ordinal);
                onlyVn.Sort(StringComparer.Ordinal);
                if (onlyEn.Count == 0 && onlyVn.Count == 0)
                {
                    Add(results, "i18n EN/VN parity", true,
                        enKeys.Count + " keys in both EN and VN");
                }
                else
                {
                    Add(results, "i18n EN/VN parity", false,
                        "EN=" + enKeys.Count + " VN=" + vnKeys.Count +
                        ", only EN: " + PreviewKeys(onlyEn) +
                        ", only VN: " + PreviewKeys(onlyVn));
                }
            }
            catch (Exception ex)
            {
                Add(results, "i18n EN/VN parity", false, ex.GetType().Name + ": " + ex.Message);
            }
        }

        static string PreviewKeys(List<string> keys)
        {
            if (keys.Count == 0) return "(none)";
            int shown = Math.Min(keys.Count, 10);
            string s = string.Join(", ", keys.GetRange(0, shown).ToArray());
            if (keys.Count > shown) s += ", ... (+" + (keys.Count - shown) + " more)";
            return s;
        }

        static void CheckHoverCatalog(List<Result> results)
        {
            try
            {
                string detail;
                bool ok = FeatureDescriptions.ValidateCatalog(out detail);
                Add(results, "hover catalog duplicates", ok, detail);
            }
            catch (Exception ex)
            {
                Add(results, "hover catalog duplicates", false,
                    ex.GetType().Name + ": " + ex.Message);
            }
        }

        static void WriteSelfTestLog(string text)
        {
            try
            {
                string path = Path.Combine(AppLog.LogDirectory, "selftest.log");
                File.AppendAllText(path, text + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }
}
