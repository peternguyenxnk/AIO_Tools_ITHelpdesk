using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>One row parsed from winget search / upgrade table output.</summary>
    internal sealed class WingetPackage {
        internal string Name = string.Empty;
        internal string Id = string.Empty;
        internal string Version = string.Empty;
        internal string Available = string.Empty;
        internal string Source = string.Empty;
    }

    /// <summary>Outcome of one winget invocation. ExitCode is null when the
    /// process never started, timed out, or was cancelled, so callers can
    /// report those cases honestly instead of inventing a code.</summary>
    internal sealed class WingetRunResult {
        internal bool Started;
        internal int? ExitCode;
        internal bool TimedOut;
        internal bool Cancelled;
        internal string Output = string.Empty;
        internal string Error = string.Empty;

        internal bool Success { get { return Started && ExitCode.HasValue && ExitCode.Value == 0; } }
    }

    /// <summary>
    /// Thin, honest wrapper around the winget CLI (Windows Package Manager).
    /// Nothing here installs anything on its own: every mutating command is
    /// built from a validated package id and is only run by the panel after
    /// an explicit user confirmation that lists the ids.
    /// </summary>
    internal static class WingetHelper {
        // Package ids are publisher.name style tokens. Reject anything with
        // spaces or shell/argument metacharacters before it reaches a
        // command line (ids can come from an imported JSON file).
        static readonly Regex IdPattern = new Regex(
            @"^[A-Za-z0-9][A-Za-z0-9._+\-]*$", RegexOptions.Compiled);

        internal static bool IsValidPackageId(string id)
        {
            return !string.IsNullOrWhiteSpace(id) && id.Length <= 128 &&
                   IdPattern.IsMatch(id.Trim());
        }

        /// <summary>Locate winget.exe via PATH, then the per-user
        /// WindowsApps alias. Returns null when winget is not present.</summary>
        internal static string FindWinget()
        {
            try
            {
                string pathVar = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
                foreach (string dir in pathVar.Split(';'))
                {
                    string d = dir.Trim().Trim('"');
                    if (d.Length == 0) continue;
                    string candidate = Path.Combine(d, "winget.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                string local = Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(local))
                {
                    string alias = Path.Combine(local, "Microsoft", "WindowsApps", "winget.exe");
                    if (File.Exists(alias)) return alias;
                }
            }
            catch
            {
                // Detection failure is reported as "not found" by the caller.
            }
            return null;
        }

        static string Quote(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (arg.IndexOfAny(new[] { ' ', '"', '\t' }) < 0) return arg;
            return "\"" + arg.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }

        internal static string VersionArgs { get { return "--version"; } }

        internal static string SearchArgs(string query)
        {
            return "search --query " + Quote(query) +
                   " --accept-source-agreements --disable-interactivity";
        }

        internal static string UpgradeListArgs
        {
            get { return "upgrade --accept-source-agreements --disable-interactivity"; }
        }

        internal static string InstallArgs(string id)
        {
            return "install --id " + Quote(id) + " --exact --silent" +
                   " --accept-package-agreements --accept-source-agreements" +
                   " --disable-interactivity";
        }

        internal static string UpgradeArgs(string id)
        {
            return "upgrade --id " + Quote(id) + " --exact --silent" +
                   " --accept-package-agreements --accept-source-agreements" +
                   " --disable-interactivity";
        }

        /// <summary>
        /// Run winget with captured output, a hard timeout, and cooperative
        /// cancellation (the process is killed; a child installer already
        /// launched by winget may keep running, which the panel logs).
        /// onLine receives output lines as they arrive (background thread).
        /// </summary>
        internal static async Task<WingetRunResult> RunAsync(
            string exe, string args, int timeoutMs,
            CancellationToken token, Action<string> onLine)
        {
            var result = new WingetRunResult();
            var output = new StringBuilder();
            object gate = new object();

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using (var proc = new Process { StartInfo = psi, EnableRaisingEvents = true })
            {
                DataReceivedEventHandler handler = (s, e) =>
                {
                    if (e.Data == null) return;
                    lock (gate) output.AppendLine(e.Data);
                    if (onLine != null)
                    {
                        try { onLine(e.Data); } catch { }
                    }
                };
                proc.OutputDataReceived += handler;
                proc.ErrorDataReceived += handler;

                try
                {
                    proc.Start();
                    result.Started = true;
                }
                catch (Exception ex)
                {
                    result.Error = ex.Message;
                    return result;
                }
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                var exited = new TaskCompletionSource<bool>();
                proc.Exited += (s, e) => exited.TrySetResult(true);
                if (proc.HasExited) exited.TrySetResult(true);

                Task timeout = Task.Delay(timeoutMs);
                Task cancelWait = Task.Delay(Timeout.Infinite, token);
                Task done = await Task.WhenAny(exited.Task, timeout, cancelWait)
                    .ConfigureAwait(false);

                if (done != exited.Task)
                {
                    result.Cancelled = done == cancelWait && token.IsCancellationRequested;
                    result.TimedOut = !result.Cancelled;
                    try { if (!proc.HasExited) proc.Kill(); } catch { }
                    // Give the killed process a moment to flush/close pipes.
                    await Task.WhenAny(exited.Task, Task.Delay(3000)).ConfigureAwait(false);
                }
                else
                {
                    // WaitForExit() with no timeout also flushes the async
                    // output readers, so no trailing lines are lost.
                    try { proc.WaitForExit(); } catch { }
                    try { result.ExitCode = proc.ExitCode; } catch { }
                }

                lock (gate) result.Output = output.ToString();
                return result;
            }
        }

        /// <summary>
        /// Parse winget's fixed-width table(s). Column boundaries come from
        /// the header row above each dashed separator line, so localized
        /// headers and truncated ("...") names still parse by position.
        /// Sections after the first (e.g. packages that require explicit
        /// targeting, pinned packages) are parsed too and de-duplicated
        /// by id. Summary/footer lines are ignored.
        /// </summary>
        internal static List<WingetPackage> ParseTable(string output)
        {
            var packages = new List<WingetPackage>();
            if (string.IsNullOrEmpty(output)) return packages;

            string[] lines = output.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 1; i < lines.Length; i++)
            {
                if (!IsSeparator(lines[i])) continue;
                string header = lines[i - 1];
                int[] starts = ColumnStarts(header);
                if (starts.Length < 2) continue;

                // Identify columns by header token when possible (winget
                // keeps these tokens in English in practice); fall back to
                // the upgrade layout: Name, Id, Version, Available, Source.
                // Search layout is Name, Id, Version, Match, Source, so the
                // Match column must not be shown as "Available".
                int idCol = 1, versionCol = 2, availableCol = 3, sourceCol = 4;
                for (int c = 0; c < starts.Length; c++)
                {
                    string token = Slice(header, starts, c).Trim();
                    if (Eq(token, "Id")) idCol = c;
                    else if (Eq(token, "Version")) versionCol = c;
                    else if (Eq(token, "Available")) availableCol = c;
                    else if (Eq(token, "Source")) sourceCol = c;
                    else if (Eq(token, "Match")) availableCol = -1;
                }

                for (int r = i + 1; r < lines.Length; r++)
                {
                    string line = lines[r];
                    if (string.IsNullOrWhiteSpace(line)) break;
                    if (IsSeparator(line)) break;
                    // A following section header sits directly above its
                    // own separator; stop so the outer loop re-reads it.
                    if (r + 1 < lines.Length && IsSeparator(lines[r + 1])) break;

                    var pkg = new WingetPackage
                    {
                        Name = Slice(line, starts, 0).Trim(),
                        Id = Slice(line, starts, idCol).Trim(),
                        Version = Slice(line, starts, versionCol).Trim(),
                        Available = Slice(line, starts, availableCol).Trim(),
                        Source = Slice(line, starts, sourceCol).Trim()
                    };
                    // Only a plausible id makes a row actionable; truncated
                    // ids ("Publisher.VeryLong...") are skipped rather
                    // than guessed at.
                    if (!IsValidPackageId(pkg.Id)) continue;
                    if (!seen.Add(pkg.Id)) continue;
                    if (pkg.Name.Length == 0) pkg.Name = pkg.Id;
                    packages.Add(pkg);
                }
            }
            return packages;
        }

        static bool Eq(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        static bool IsSeparator(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return false;
            string t = line.Trim();
            if (t.Length < 8) return false;
            foreach (char ch in t)
                if (ch != '-' && ch != ' ') return false;
            return t.IndexOf('-') >= 0;
        }

        static int[] ColumnStarts(string header)
        {
            var starts = new List<int>();
            bool inToken = false;
            for (int i = 0; i < header.Length; i++)
            {
                bool space = header[i] == ' ' || header[i] == '\t';
                if (!space && !inToken)
                {
                    starts.Add(i);
                    inToken = true;
                }
                else if (space)
                {
                    inToken = false;
                }
            }
            // Winget aligns the first column at column 0; keep slicing
            // anchored there even if a stray leading space appears.
            if (starts.Count > 0) starts[0] = 0;
            return starts.ToArray();
        }

        static string Slice(string line, int[] starts, int col)
        {
            if (col < 0 || col >= starts.Length || starts[col] >= line.Length)
                return string.Empty;
            int start = starts[col];
            int end = col + 1 < starts.Length ? Math.Min(starts[col + 1], line.Length) : line.Length;
            return end > start ? line.Substring(start, end - start) : string.Empty;
        }

        // ---------- company standard list (JSON) ----------

        /// <summary>Serialize ids (+ optional names) as a standard-list
        /// document: { "packages": [ { "id": ..., "name": ... } ] }.</summary>
        internal static string ExportStandardList(IEnumerable<WingetPackage> packages)
        {
            var arr = new JArray();
            foreach (WingetPackage p in packages)
            {
                if (!IsValidPackageId(p.Id)) continue;
                var item = new JObject { ["id"] = p.Id.Trim() };
                if (!string.IsNullOrWhiteSpace(p.Name) && p.Name != p.Id)
                    item["name"] = p.Name.Trim();
                arr.Add(item);
            }
            var root = new JObject { ["packages"] = arr };
            return root.ToString(Formatting.Indented);
        }

        /// <summary>
        /// Parse a standard-list document. Accepts the exported shape,
        /// { "packages": ["Publisher.App", ...] }, or a bare JSON array of
        /// strings/objects. Invalid ids are collected in <paramref name="skipped"/>
        /// instead of being silently dropped or, worse, executed.
        /// </summary>
        internal static List<WingetPackage> ImportStandardList(string json, out List<string> skipped)
        {
            skipped = new List<string>();
            var packages = new List<WingetPackage>();
            JToken root = JToken.Parse(json);
            JArray arr = root as JArray;
            if (arr == null)
            {
                JObject obj = root as JObject;
                if (obj != null) arr = obj["packages"] as JArray;
            }
            if (arr == null)
                throw new FormatException("No \"packages\" array found.");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (JToken token in arr)
            {
                string id = null;
                string name = null;
                if (token.Type == JTokenType.String)
                {
                    id = (string)token;
                }
                else if (token is JObject)
                {
                    id = (string)token["id"];
                    name = (string)token["name"];
                }
                if (!IsValidPackageId(id))
                {
                    skipped.Add(id ?? token.ToString(Formatting.None));
                    continue;
                }
                id = id.Trim();
                if (!seen.Add(id)) continue;
                packages.Add(new WingetPackage
                {
                    Id = id,
                    Name = string.IsNullOrWhiteSpace(name) ? id : name.Trim()
                });
            }
            return packages;
        }
    }
}
