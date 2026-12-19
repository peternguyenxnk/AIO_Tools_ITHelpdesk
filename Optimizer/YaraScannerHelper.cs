using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Data/process layer for YaraScannerPanel.
    ///
    /// Design decisions (documented so they are not "fixed" by accident):
    ///  - The official yara64.exe CLI is invoked as an external process. No native libyara
    ///    P/Invoke: the ABI/bitness coupling would crash a .NET Framework 4.8 process.
    ///  - The engine is NEVER downloaded automatically (supply-chain safety). The panel
    ///    locates a user-supplied binary next to the app, in tools\, or on PATH, and links
    ///    to the official VirusTotal releases page.
    ///  - "-C" in YARA means "compiled rules", it is NOT a validation flag. Rule validation
    ///    therefore runs the selected rules against a harmless empty temp file.
    ///  - Best-practice sidecar flags (docs/YARA_BEST_PRACTICE.md): -w (no warnings),
    ///    -p 2 (bounded threads), -a 20 by default for a single-path ScanPathAsync,
    ///    -r for directories, plus -N (do not follow symlinks) and -z (skip oversized
    ///    files). The helpdesk multi-target scan keeps the operator timeout (default
    ///    300 s, minimum 20 s) as its -a value because -a aborts the WHOLE directory
    ///    scan; a hard outer timeout then kills the child cleanly. Arguments are
    ///    quoted individually; no shell is involved, so paths with spaces or quotes
    ///    cannot inject extra arguments. Stdout/stderr are read as UTF-8.
    ///  - A match NEVER auto-deletes or auto-quarantines anything. Quarantine is a
    ///    separate, manual, confirmed action in YaraQuarantineHelper.
    /// </summary>
    internal static class YaraScannerHelper {
        internal enum TargetKind { File, Folder, Process }

        /// <summary>
        /// Single verdict model for every YARA status surface (findings
        /// Status column, summary bar, scan bar, per-process rows,
        /// scheduled latest.json, app.log). Green NoMatch is only ever
        /// produced by a scan that ran to completion with no findings
        /// and no errors; anything cancelled / timed out / errored is
        /// Incomplete (amber), never clean.
        /// </summary>
        internal enum ScanVerdict { NotScanned, Running, NoMatch, Match, Incomplete }

        internal static bool IsIncomplete(ScanResult result)
        {
            return result == null || result.Cancelled || result.TimedOut ||
                   (result.Errors != null && result.Errors.Count > 0);
        }

        internal static ScanVerdict VerdictOf(ScanResult result)
        {
            if (result == null) return ScanVerdict.NotScanned;
            if (result.Findings != null && result.Findings.Count > 0)
                return ScanVerdict.Match;
            return IsIncomplete(result) ? ScanVerdict.Incomplete : ScanVerdict.NoMatch;
        }

        internal static string VerdictToken(ScanVerdict verdict)
        {
            switch (verdict)
            {
                case ScanVerdict.NoMatch: return "no-match";
                case ScanVerdict.Match: return "match";
                case ScanVerdict.Incomplete: return "incomplete";
                case ScanVerdict.Running: return "running";
                default: return "not-scanned";
            }
        }

        internal static ScanVerdict VerdictFromToken(string token)
        {
            switch ((token ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "no-match": return ScanVerdict.NoMatch;
                case "match": return ScanVerdict.Match;
                case "incomplete": return ScanVerdict.Incomplete;
                case "running": return ScanVerdict.Running;
                default: return ScanVerdict.NotScanned;
            }
        }

        internal sealed class YaraTarget {
            public TargetKind Kind { get; set; }
            public string Path { get; set; }
            public int ProcessId { get; set; }
            public string Display { get; set; }
        }

        internal sealed class RuleFile {
            public string Path { get; set; }
            public string Name { get; set; }
            public string Category { get; set; }
            public long SizeBytes { get; set; }
            public DateTime ModifiedLocal { get; set; }
        }

        internal sealed class Finding {
            public string RuleName { get; set; }
            public string Target { get; set; }
            public string Sha256 { get; set; }
            public long SizeBytes { get; set; }
            // Set for process-memory findings so the panel can mark the
            // exact scanned process red without parsing the display
            // target text (which is not a stable identifier).
            public int ProcessId { get; set; }
        }

        internal sealed class ScanResult {
            public DateTime StartedUtc { get; set; }
            public DateTime FinishedUtc { get; set; }
            public string EnginePath { get; set; }
            public string EngineVersion { get; set; }
            public string TargetsDescription { get; set; }
            public List<string> RuleFiles { get; set; }
            public List<Finding> Findings { get; set; }
            public List<string> Errors { get; set; }
            public bool Cancelled { get; set; }
            public bool TimedOut { get; set; }
            public int ExitCode { get; set; }
        }

        /// <summary>Best-practice sidecar match model (one rule x one target).
        /// Finding remains the legacy/report shape; conversions are lossless.</summary>
        internal sealed class YaraMatch {
            public string RuleName { get; set; }
            public string FilePath { get; set; }
            public string Sha256 { get; set; }
            public long SizeBytes { get; set; }
            public int ProcessId { get; set; }
            internal Finding ToFinding()
            {
                return new Finding { RuleName = RuleName, Target = FilePath,
                    Sha256 = Sha256, SizeBytes = SizeBytes, ProcessId = ProcessId };
            }
            internal static YaraMatch FromFinding(Finding f)
            {
                return f == null ? null : new YaraMatch { RuleName = f.RuleName,
                    FilePath = f.Target, Sha256 = f.Sha256,
                    SizeBytes = f.SizeBytes, ProcessId = f.ProcessId };
            }
        }

        /// <summary>Options for ScanPathAsync / ScanTargetsAsync. Defaults are
        /// the best-practice sidecar values: -w -p 2 -a 20, recursive for
        /// directories, hard kill 10 s after the engine timeout.</summary>
        internal sealed class YaraScanOptions {
            public int EngineTimeoutSeconds { get; set; }
            public int HardTimeoutSeconds { get; set; }
            public int Threads { get; set; }
            public bool Recursive { get; set; }
            public int MaxFileSizeMb { get; set; }
            public YaraScanOptions()
            {
                EngineTimeoutSeconds = 20;
                HardTimeoutSeconds = 0; // 0 = engine timeout + 10 s grace
                Threads = 2;
                Recursive = true;
                MaxFileSizeMb = 256;
            }
        }

        /// <summary>Best-practice sidecar result model. Completed is true only
        /// when the engine ran to completion (not cancelled/timed out/errored);
        /// only then may a zero-match result be shown green.</summary>
        internal sealed class YaraScanResult {
            public DateTime StartedUtc { get; set; }
            public DateTime FinishedUtc { get; set; }
            public string EnginePath { get; set; }
            public string EngineVersion { get; set; }
            public string TargetsDescription { get; set; }
            public List<string> RuleFiles { get; set; }
            public List<YaraMatch> Matches { get; set; }
            public List<string> Errors { get; set; }
            public bool Cancelled { get; set; }
            public bool TimedOut { get; set; }
            public int ExitCode { get; set; }
            public bool Completed
            {
                get { return !Cancelled && !TimedOut &&
                    (Errors == null || Errors.Count == 0); }
            }
            public ScanVerdict Verdict
            {
                get {
                    if (Matches != null && Matches.Count > 0)
                        return ScanVerdict.Match;
                    return Completed ? ScanVerdict.NoMatch
                        : ScanVerdict.Incomplete;
                }
            }
            internal ScanResult ToScanResult()
            {
                ScanResult r = new ScanResult {
                    StartedUtc = StartedUtc, FinishedUtc = FinishedUtc,
                    EnginePath = EnginePath, EngineVersion = EngineVersion,
                    TargetsDescription = TargetsDescription,
                    RuleFiles = RuleFiles ?? new List<string>(),
                    Findings = new List<Finding>(),
                    Errors = Errors ?? new List<string>(),
                    Cancelled = Cancelled, TimedOut = TimedOut,
                    ExitCode = ExitCode };
                if (Matches != null)
                    foreach (YaraMatch m in Matches) r.Findings.Add(m.ToFinding());
                return r;
            }
            internal static YaraScanResult FromScanResult(ScanResult r)
            {
                YaraScanResult y = new YaraScanResult {
                    StartedUtc = r.StartedUtc, FinishedUtc = r.FinishedUtc,
                    EnginePath = r.EnginePath, EngineVersion = r.EngineVersion,
                    TargetsDescription = r.TargetsDescription,
                    RuleFiles = r.RuleFiles ?? new List<string>(),
                    Matches = new List<YaraMatch>(),
                    Errors = r.Errors ?? new List<string>(),
                    Cancelled = r.Cancelled, TimedOut = r.TimedOut,
                    ExitCode = r.ExitCode };
                if (r.Findings != null)
                    foreach (Finding f in r.Findings)
                        y.Matches.Add(YaraMatch.FromFinding(f));
                return y;
            }
        }

        internal sealed class ProcessInfo {
            public int Id { get; set; }
            public string Name { get; set; }
            public string Path { get; set; }
            public long WorkingSetBytes { get; set; }
            // Process start time (UTC ticks, 0 if unreadable). Part of
            // the per-process status identity so a recycled PID never
            // inherits another process's green/red verdict.
            public long StartTimeUtcTicks { get; set; }
        }

        /// <summary>Last scan result, consumed by AuditReportGenerator for the ISO 27001 report.</summary>
        internal static class ReportStore {
            static readonly object Gate = new object();
            static ScanResult _last;
            internal static ScanResult Last
            {
                get { lock (Gate) return _last; }
                set { lock (Gate) _last = value; }
            }
        }

        internal const string OfficialReleasesUrl = "https://github.com/VirusTotal/yara/releases";
        const long MaxRuleFileBytes = 10L * 1024 * 1024;

        internal static string BaseDirectory
        {
            get { return AppDomain.CurrentDomain.BaseDirectory ?? Environment.CurrentDirectory; }
        }

        internal static string RulesDirectory
        {
            get { return Path.Combine(BaseDirectory, "rules"); }
        }

        // ------------------------------------------------------------------ engine discovery

        internal static string LocateEngine(string preferredPath)
        {
            List<string> candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(preferredPath)) candidates.Add(preferredPath.Trim());
            candidates.Add(Path.Combine(BaseDirectory, "yara64.exe"));
            candidates.Add(Path.Combine(BaseDirectory, "yara.exe"));
            candidates.Add(Path.Combine(BaseDirectory, "tools", "yara64.exe"));
            candidates.Add(Path.Combine(BaseDirectory, "tools", "yara.exe"));
            candidates.Add(Path.Combine(BaseDirectory, "yara", "yara64.exe"));

            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                candidates.Add(Path.Combine(dir.Trim(), "yara64.exe"));
                candidates.Add(Path.Combine(dir.Trim(), "yara.exe"));
            }

            foreach (string candidate in candidates)
            {
                try { if (File.Exists(candidate)) return Path.GetFullPath(candidate); }
                catch { /* malformed PATH entry: skip */ }
            }
            return null;
        }

        internal static string GetEngineVersion(string enginePath)
        {
            if (string.IsNullOrEmpty(enginePath) || !File.Exists(enginePath)) return null;
            ProcessResult result = RunProcess(enginePath, new[] { "--version" }, 10, CancellationToken.None, null);
            string text = (result.StdOut + " " + result.StdErr).Trim();
            return text.Length == 0 ? null : FirstLine(text);
        }

        // ------------------------------------------------------------------ rule management

        internal static List<RuleFile> ListRules()
        {
            List<RuleFile> rules = new List<RuleFile>();
            string root = RulesDirectory;
            if (!Directory.Exists(root)) return rules;

            foreach (string pattern in new[] { "*.yar", "*.yara" })
            {
                string[] files;
                try { files = Directory.GetFiles(root, pattern, SearchOption.AllDirectories); }
                catch { continue; }
                foreach (string file in files)
                {
                    try
                    {
                        FileInfo info = new FileInfo(file);
                        string relativeDir = Path.GetDirectoryName(file.Substring(root.Length).TrimStart('\\', '/'));
                        rules.Add(new RuleFile
                        {
                            Path = file,
                            Name = info.Name,
                            Category = string.IsNullOrEmpty(relativeDir) ? "(root)" : relativeDir,
                            SizeBytes = info.Length,
                            ModifiedLocal = info.LastWriteTime
                        });
                    }
                    catch { /* file vanished while listing */ }
                }
            }
            rules.Sort((a, b) => string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase));
            return rules;
        }

        /// <summary>Copies a user-picked rule file into rules\. Never overwrites an existing rule.</summary>
        internal static string ImportRule(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                throw new FileNotFoundException("Rule file not found.", sourcePath ?? string.Empty);
            string ext = Path.GetExtension(sourcePath);
            if (!ext.Equals(".yar", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".yara", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Only .yar / .yara rule files can be imported.");
            FileInfo info = new FileInfo(sourcePath);
            if (info.Length > MaxRuleFileBytes)
                throw new InvalidOperationException("Rule file is larger than 10 MB and was not imported.");

            Directory.CreateDirectory(RulesDirectory);
            string destination = Path.Combine(RulesDirectory, info.Name);
            if (File.Exists(destination))
            {
                string stem = Path.GetFileNameWithoutExtension(info.Name);
                destination = Path.Combine(RulesDirectory,
                    stem + "_" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ext);
            }
            File.Copy(sourcePath, destination, false);
            return destination;
        }

        /// <summary>
        /// Validates rule syntax by scanning an empty temp file. Exit code 0 means the rules
        /// compiled; compiler diagnostics are returned in <paramref name="diagnostics"/>.
        /// </summary>
        internal static bool ValidateRules(string enginePath, IList<string> rulePaths, out string diagnostics)
        {
            diagnostics = string.Empty;
            List<string> inputErrors = ValidateScanInputs(enginePath, rulePaths,
                new List<YaraTarget> { new YaraTarget {
                    Kind = TargetKind.File, Path = BaseDirectory,
                    Display = "validation probe" } }, true);
            // The probe target itself is created below; only engine/rule
            // errors block validation here.
            inputErrors.RemoveAll(e => e.IndexOf("target",
                StringComparison.OrdinalIgnoreCase) >= 0);
            if (inputErrors.Count > 0)
            {
                diagnostics = string.Join(Environment.NewLine,
                    inputErrors.ToArray());
                return false;
            }
            string probe = Path.Combine(Path.GetTempPath(),
                "aio_yara_probe_" + Guid.NewGuid().ToString("N") + ".tmp");
            string indexFile = null;
            try
            {
                File.WriteAllBytes(probe, new byte[0]);
                List<string> args = new List<string>();
                args.AddRange(RuleArguments(rulePaths, out indexFile));
                args.Add(probe);
                // Large packs (e.g. YARA Forge core, thousands of
                // rules in one file) need longer than the old 60 s
                // compile probe on slow helpdesk PCs.
                ProcessResult result = RunProcess(enginePath, args.ToArray(), 180, CancellationToken.None, null);
                diagnostics = (result.StdErr + Environment.NewLine + result.StdOut).Trim();
                return result.ExitCode == 0 && !result.TimedOut;
            }
            finally
            {
                try { if (File.Exists(probe)) File.Delete(probe); } catch { }
                try { if (indexFile != null && File.Exists(indexFile)) File.Delete(indexFile); } catch { }
            }
        }

        /// <summary>
        /// Rule file arguments for the engine. With many rule files
        /// (community packs can hold hundreds) the Windows command
        /// line (~32k characters) overflows, so a temporary index
        /// file with YARA include statements is passed instead.
        /// The caller deletes <paramref name="indexFile"/> afterwards.
        /// </summary>
        static List<string> RuleArguments(IList<string> rulePaths, out string indexFile)
        {
            indexFile = null;
            long totalLength = 0;
            foreach (string path in rulePaths) totalLength += (path ?? string.Empty).Length + 3;
            if (rulePaths.Count <= 20 && totalLength <= 8000)
                return new List<string>(rulePaths);
            indexFile = Path.Combine(Path.GetTempPath(),
                "aio_yara_index_" + Guid.NewGuid().ToString("N") + ".yar");
            StringBuilder sb = new StringBuilder();
            foreach (string path in rulePaths)
            {
                string escaped = Path.GetFullPath(path)
                    .Replace("\\", "\\\\").Replace("\"", "\\\"");
                sb.Append("include \"").Append(escaped).AppendLine("\"");
            }
            File.WriteAllText(indexFile, sb.ToString(), new UTF8Encoding(false));
            return new List<string> { indexFile };
        }

        // ------------------------------------------------------------------ scan targets

        internal static string DownloadsFolder
        {
            get
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return string.IsNullOrEmpty(profile) ? string.Empty : Path.Combine(profile, "Downloads");
            }
        }

        internal static List<YaraTarget> StartupTargets()
        {
            List<YaraTarget> targets = new List<YaraTarget>();
            string userStartup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            string commonStartup = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);
            if (!string.IsNullOrEmpty(userStartup) && Directory.Exists(userStartup))
                targets.Add(new YaraTarget { Kind = TargetKind.Folder, Path = userStartup, Display = "Startup (current user)" });
            if (!string.IsNullOrEmpty(commonStartup) && Directory.Exists(commonStartup) &&
                !commonStartup.Equals(userStartup, StringComparison.OrdinalIgnoreCase))
                targets.Add(new YaraTarget { Kind = TargetKind.Folder, Path = commonStartup, Display = "Startup (all users)" });
            return targets;
        }

        internal static List<ProcessInfo> ListProcesses()
        {
            List<ProcessInfo> list = new List<ProcessInfo>();
            foreach (Process process in Process.GetProcesses())
            {
                using (process)
                {
                    ProcessInfo info = new ProcessInfo
                    {
                        Id = process.Id,
                        Name = SafeProcessName(process),
                        Path = string.Empty,
                        WorkingSetBytes = 0
                    };
                    try { info.WorkingSetBytes = process.WorkingSet64; } catch { }
                    try { info.StartTimeUtcTicks = process.StartTime.ToUniversalTime().Ticks; } catch { }
                    try
                    {
                        if (process.MainModule != null) info.Path = process.MainModule.FileName ?? string.Empty;
                    }
                    catch { /* protected / other-session process: path stays blank */ }
                    list.Add(info);
                }
            }
            list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        static string SafeProcessName(Process process)
        {
            try { return process.ProcessName; }
            catch { return "(unknown)"; }
        }

        // ------------------------------------------------------------------ scanning

        internal static ScanResult Scan(string enginePath, IList<string> rulePaths,
            IList<YaraTarget> targets, bool recursive, int timeoutSeconds, int maxFileSizeMb,
            CancellationToken cancellationToken, Action<string> progress)
        {
            AppLog.Info("yara", "scan start targets=" + (targets == null ? 0 : targets.Count) + " rules=" + (rulePaths == null ? 0 : rulePaths.Count) + " recursive=" + recursive);
            ScanResult result = new ScanResult
            {
                StartedUtc = DateTime.UtcNow,
                EnginePath = enginePath ?? string.Empty,
                EngineVersion = GetEngineVersion(enginePath) ?? string.Empty,
                RuleFiles = new List<string>(rulePaths ?? new List<string>()),
                Findings = new List<Finding>(),
                Errors = new List<string>(),
                TargetsDescription = DescribeTargets(targets)
            };

            // Validate engine, every rule file and every target BEFORE
            // spawning anything: a missing engine/rule/target is an
            // honest Incomplete, never a half-started scan.
            result.Errors.AddRange(ValidateScanInputs(
                enginePath, result.RuleFiles, targets, false));
            if (result.Errors.Count > 0)
                return FinishScan(result);

            Dictionary<string, Finding> hashCache = new Dictionary<string, Finding>(StringComparer.OrdinalIgnoreCase);
            // Bounded sidecar threads: -p 2 regardless of CPU count, so a
            // helpdesk scan never saturates the user's machine.
            const int threads = 2;
            long maxBytes = (long)Math.Max(1, maxFileSizeMb) * 1024L * 1024L;

            foreach (YaraTarget target in targets)
            {
                if (cancellationToken.IsCancellationRequested) { result.Cancelled = true; break; }
                if (progress != null) progress("Scanning " + target.Display + " …");

                List<string> args = new List<string>
                {
                    "-w",                                            // no warnings
                    "-N",                                            // do not follow symlinks
                    "-a", Math.Max(20, timeoutSeconds).ToString(CultureInfo.InvariantCulture),
                    "-z", maxBytes.ToString(CultureInfo.InvariantCulture),
                    "-p", threads.ToString(CultureInfo.InvariantCulture)
                };
                if (target.Kind == TargetKind.Folder && recursive) args.Add("-r");
                string indexFile;
                args.AddRange(RuleArguments(result.RuleFiles, out indexFile));
                args.Add(target.Kind == TargetKind.Process
                    ? target.ProcessId.ToString(CultureInfo.InvariantCulture)
                    : target.Path);

                // Outer guard is longer than the engine timeout so YARA can exit on its own first.
                ProcessResult run = RunProcess(enginePath, args.ToArray(),
                    Math.Max(30, timeoutSeconds + 30), cancellationToken, progress);
                if (run.Cancelled) result.Cancelled = true;
                if (run.TimedOut) result.TimedOut = true;
                result.ExitCode = run.ExitCode;

                int findingsBefore = result.Findings.Count;
                foreach (string line in SplitLines(run.StdOut))
                    ParseFindingLine(line, target, result, hashCache);

                string stderr = run.StdErr.Trim();
                if (stderr.Length > 0)
                    result.Errors.Add(target.Display + ": " + FirstLines(stderr, 5));
                // Per-target check: findings from an earlier target must
                // not mask this target's engine failure (that hid the
                // amber incomplete warning behind a red match summary).
                if (run.ExitCode != 0 && result.Findings.Count == findingsBefore &&
                    stderr.Length == 0 && !run.Cancelled && !run.TimedOut)
                    result.Errors.Add(target.Display + ": yara64.exe exited with code " + run.ExitCode + ".");
                try { if (indexFile != null && File.Exists(indexFile)) File.Delete(indexFile); } catch { }
            }

            return FinishScan(result);
        }

        /// <summary>Pre-spawn validation shared by Scan, ScanPathAsync and
        /// ValidateRules. Returns human-readable errors; empty = safe to
        /// spawn. Never throws for bad user input.</summary>
        internal static List<string> ValidateScanInputs(string enginePath,
            IList<string> rulePaths, IList<YaraTarget> targets,
            bool skipTargetExistence)
        {
            List<string> errors = new List<string>();
            if (string.IsNullOrWhiteSpace(enginePath) || !File.Exists(enginePath))
                errors.Add("Engine trust: only the bundled tools\\yara64.exe (hash-verified in CI) is trusted; a yara64.exe found via PATH or a custom path is executed as-is - verify its source/hash yourself. " +
                    "yara64.exe was not found. Place the official binary next to the app, " +
                    "in tools\\, or browse to it in the Rules & Engine tab.");
            if (rulePaths == null || rulePaths.Count == 0)
                errors.Add("No YARA rule files selected.");
            else
                foreach (string rule in rulePaths)
                {
                    if (string.IsNullOrWhiteSpace(rule) || !File.Exists(rule))
                    { errors.Add("Rule file not found: " + (rule ?? "(null)")); continue; }
                    string ext = Path.GetExtension(rule);
                    if (!ext.Equals(".yar", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".yara", StringComparison.OrdinalIgnoreCase))
                        errors.Add("Not a .yar/.yara rule file: " + rule);
                    else
                        try {
                            if (new FileInfo(rule).Length == 0)
                                errors.Add("Rule file is empty: " + rule);
                        } catch { errors.Add("Rule file unreadable: " + rule); }
                }
            if (targets == null || targets.Count == 0)
                errors.Add("No scan target selected.");
            else if (!skipTargetExistence)
                foreach (YaraTarget target in targets)
                {
                    if (target == null)
                    { errors.Add("Scan target is missing."); continue; }
                    if (target.Kind == TargetKind.Process)
                    {
                        if (target.ProcessId <= 0)
                            errors.Add("Process target has no valid PID: " +
                                (target.Display ?? "?"));
                    }
                    else if (string.IsNullOrWhiteSpace(target.Path) ||
                        (!File.Exists(target.Path) &&
                         !Directory.Exists(target.Path)))
                        errors.Add("Scan target not found: " +
                            (target.Path ?? target.Display ?? "(null)"));
                    else if (target.Kind == TargetKind.Folder &&
                        !Directory.Exists(target.Path))
                        errors.Add("Scan target folder not found: " + target.Path);
                    else if (target.Kind == TargetKind.File &&
                        !File.Exists(target.Path))
                        errors.Add("Scan target file not found: " + target.Path);
                }
            return errors;
        }

        /// <summary>Async single-path scan (best-practice sidecar API).
        /// Defaults: -w -p 2 -a 20, -r when the path is a directory.
        /// Cancellation kills the engine child cleanly and returns an
        /// Incomplete result instead of throwing. Matches never trigger
        /// delete/quarantine here.</summary>
        internal static Task<YaraScanResult> ScanPathAsync(string enginePath,
            IList<string> rulePaths, string targetPath,
            YaraScanOptions options, CancellationToken cancellationToken,
            Action<string> progress)
        {
            YaraScanOptions opt = options ?? new YaraScanOptions();
            bool isFolder = !string.IsNullOrWhiteSpace(targetPath) &&
                Directory.Exists(targetPath);
            List<YaraTarget> targets = new List<YaraTarget> {
                new YaraTarget {
                    Kind = isFolder ? TargetKind.Folder : TargetKind.File,
                    Path = targetPath, Display = targetPath } };
            return ScanTargetsAsync(enginePath, rulePaths, targets,
                opt.Recursive, opt.EngineTimeoutSeconds, opt.MaxFileSizeMb,
                cancellationToken, progress);
        }

        /// <summary>Async multi-target scan used by the panel. Runs the
        /// validated sync core on a thread-pool thread; the caller awaits
        /// it, so the UI stays responsive and Cancel stays live. The
        /// CancellationToken is deliberately NOT passed to Task.Run, so a
        /// cancelled scan still returns its Incomplete result.</summary>
        internal static Task<YaraScanResult> ScanTargetsAsync(
            string enginePath, IList<string> rulePaths,
            IList<YaraTarget> targets, bool recursive, int timeoutSeconds,
            int maxFileSizeMb, CancellationToken cancellationToken,
            Action<string> progress)
        {
            return Task.Run(() => YaraScanResult.FromScanResult(Scan(
                enginePath, rulePaths, targets, recursive, timeoutSeconds,
                maxFileSizeMb, cancellationToken, progress)));
        }

        /// <summary>
        /// Every scan exit path (completed, cancelled, timed out, engine
        /// missing, no rules, no target) stamps the finish time, logs
        /// the verdict token and publishes the result for the ISO 27001
        /// report. Previously the early-error returns skipped all three,
        /// so an incomplete scan left no verdict in app.log or reports.
        /// </summary>
        static ScanResult FinishScan(ScanResult result)
        {
            result.FinishedUtc = DateTime.UtcNow;
            AppLog.Info("yara", "scan finish verdict=" + VerdictToken(VerdictOf(result)) +
                " findings=" + result.Findings.Count + " errors=" + result.Errors.Count +
                " cancelled=" + result.Cancelled + " timedOut=" + result.TimedOut +
                " targets=" + result.TargetsDescription);
            ReportStore.Last = result;
            return result;
        }

        static void ParseFindingLine(string line, YaraTarget target, ScanResult result,
            Dictionary<string, Finding> hashCache)
        {
            // YARA stdout format: "<rule_name> <target>" — target paths may contain spaces,
            // so only the first token is the rule name and the remainder is the target.
            string trimmed = (line ?? string.Empty).Trim();
            int split = trimmed.IndexOfAny(new[] { ' ', '\t' });
            if (split <= 0) return;
            string rule = trimmed.Substring(0, split).Trim();
            string matched = trimmed.Substring(split + 1).Trim();
            if (rule.Length == 0 || matched.Length == 0) return;

            Finding finding = new Finding
            {
                RuleName = rule,
                Target = matched,
                Sha256 = string.Empty,
                SizeBytes = -1,
                ProcessId = target.Kind == TargetKind.Process ? target.ProcessId : 0
            };
            if (target.Kind != TargetKind.Process && File.Exists(matched))
            {
                Finding cached;
                if (hashCache.TryGetValue(matched, out cached))
                {
                    finding.Sha256 = cached.Sha256;
                    finding.SizeBytes = cached.SizeBytes;
                }
                else
                {
                    finding.Sha256 = ComputeSha256(matched);
                    try { finding.SizeBytes = new FileInfo(matched).Length; } catch { }
                    hashCache[matched] = finding;
                }
            }
            result.Findings.Add(finding);
        }

        internal static string ComputeSha256(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (SHA256 sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(stream);
                    StringBuilder sb = new StringBuilder(hash.Length * 2);
                    foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                    return sb.ToString();
                }
            }
            catch { return string.Empty; }
        }

        static string DescribeTargets(IList<YaraTarget> targets)
        {
            if (targets == null || targets.Count == 0) return "(none)";
            List<string> names = new List<string>();
            foreach (YaraTarget t in targets) names.Add(t.Display);
            return string.Join("; ", names.ToArray());
        }

        // ------------------------------------------------------------------ process runner

        sealed class ProcessResult {
            public int ExitCode = -1;
            public string StdOut = string.Empty;
            public string StdErr = string.Empty;
            public bool TimedOut;
            public bool Cancelled;
        }

        /// <summary>
        /// Runs a process without a shell, draining stdout/stderr asynchronously (a full pipe
        /// buffer would otherwise deadlock the child), with timeout + cancellation that kill
        /// the child instead of leaving an orphan scanner behind.
        /// </summary>
        static ProcessResult RunProcess(string exePath, string[] args, int timeoutSeconds,
            CancellationToken cancellationToken, Action<string> progress)
        {
            ProcessResult result = new ProcessResult();
            StringBuilder stdout = new StringBuilder();
            StringBuilder stderr = new StringBuilder();
            object gate = new object();

            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = JoinArguments(args),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardErrorEncoding = new UTF8Encoding(false),
                WorkingDirectory = BaseDirectory
            };

            using (Process process = new Process { StartInfo = startInfo, EnableRaisingEvents = true })
            {
                process.OutputDataReceived += (s, e) =>
                {
                    if (e.Data == null) return;
                    lock (gate) stdout.AppendLine(e.Data);
                };
                process.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data == null) return;
                    lock (gate) stderr.AppendLine(e.Data);
                };

                try { process.Start(); }
                catch (Exception ex)
                {
                    result.StdErr = "Could not start " + exePath + ": " + ex.Message;
                    return result;
                }
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                DateTime deadlineUtc = DateTime.UtcNow.AddSeconds(Math.Max(1, timeoutSeconds));
                while (!process.WaitForExit(250))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        result.Cancelled = true;
                        KillQuietly(process);
                        break;
                    }
                    if (DateTime.UtcNow >= deadlineUtc)
                    {
                        result.TimedOut = true;
                        KillQuietly(process);
                        break;
                    }
                }
                // Bounded clean exit: after a kill the child must not
                // hang the scan forever on a stuck pipe. Give it 5 s,
                // then stop draining and report what was captured.
                try {
                    if (!process.WaitForExit(5000))
                    {
                        try { process.CancelOutputRead(); } catch { }
                        try { process.CancelErrorRead(); } catch { }
                        process.WaitForExit(1000);
                    }
                    // Parameterless WaitForExit flushes async readers.
                    else process.WaitForExit();
                } catch { }
                try { result.ExitCode = process.ExitCode; } catch { result.ExitCode = -1; }
            }

            lock (gate)
            {
                result.StdOut = stdout.ToString();
                result.StdErr = stderr.ToString();
            }
            return result;
        }

        static void KillQuietly(Process process)
        {
            try { if (!process.HasExited) process.Kill(); } catch { }
        }

        /// <summary>Windows command-line quoting (CommandLineToArgvW rules).</summary>
        internal static string QuoteArgument(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { backslashes++; continue; }
                if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(c);
                }
                backslashes = 0;
            }
            sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        static string JoinArguments(string[] args)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < args.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(QuoteArgument(args[i]));
            }
            return sb.ToString();
        }

        static IEnumerable<string> SplitLines(string text)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            foreach (string line in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                yield return line;
        }

        static string FirstLine(string text)
        {
            foreach (string line in SplitLines(text)) return line.Trim();
            return string.Empty;
        }

        static string FirstLines(string text, int count)
        {
            List<string> lines = new List<string>();
            foreach (string line in SplitLines(text))
            {
                lines.Add(line.Trim());
                if (lines.Count >= count) break;
            }
            return string.Join(" | ", lines.ToArray());
        }

        // ------------------------------------------------------------------ ISO 27001 reporting

        /// <summary>HTML section fragment embedded into the ISO/IEC 27001 audit report.</summary>
        internal static string BuildHtmlSection(ScanResult result)
        {
            // Standalone export heading (no report section number).
            return BuildHtmlSection(result,
                "YARA Malware &amp; IOC Triage (A.8.7 / A.5.24)");
        }

        /// <summary>
        /// Section fragment with a caller-supplied heading. Batch G embeds
        /// this as subsection 7.4 of the comprehensive report's security
        /// posture section; the standalone export keeps working unchanged.
        /// </summary>
        internal static string BuildHtmlSection(ScanResult result, string headingHtml)
        {
            if (result == null) return string.Empty;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<h4>" + headingHtml + "</h4>");
            sb.AppendLine("<p class=\"sub\">Rule-based triage scan performed with the official YARA CLI. " +
                          "A match is an indicator for investigation, not proof of compromise.</p>");
            sb.AppendLine("<table>");
            AppendRow(sb, "Scan Window (UTC)",
                E(result.StartedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)) +
                " → " + E(result.FinishedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
            AppendRow(sb, "Engine", "<code>" + E(result.EnginePath) + "</code> " + E(result.EngineVersion));
            AppendRow(sb, "Targets", E(result.TargetsDescription));
            AppendRow(sb, "Rule Files", result.RuleFiles.Count == 0
                ? "None"
                : string.Join("<br>", result.RuleFiles.ConvertAll(f => "<code>" + E(f) + "</code>").ToArray()));
            AppendRow(sb, "Findings", result.Findings.Count.ToString(CultureInfo.InvariantCulture) +
                (result.Cancelled ? " (scan cancelled by operator)" : string.Empty) +
                (result.TimedOut ? " (scan timed out)" : string.Empty));
            sb.AppendLine("</table>");

            if (result.Findings.Count > 0)
            {
                sb.AppendLine("<table><tr><th>Rule</th><th>Matched Target</th><th>SHA-256</th><th>Size</th></tr>");
                foreach (Finding f in result.Findings)
                {
                    sb.AppendFormat(CultureInfo.InvariantCulture,
                        "<tr><td><code>{0}</code></td><td><code>{1}</code></td><td><code>{2}</code></td><td>{3}</td></tr>\n",
                        E(f.RuleName), E(f.Target), E(f.Sha256),
                        f.SizeBytes >= 0 ? f.SizeBytes.ToString("N0", CultureInfo.InvariantCulture) + " B" : "N/A");
                }
                sb.AppendLine("</table>");
            }
            if (result.Errors.Count > 0)
            {
                sb.AppendLine("<p class=\"sub\">Scan notes / errors:</p><ul>");
                foreach (string error in result.Errors)
                    sb.AppendLine("<li>" + E(error) + "</li>");
                sb.AppendLine("</ul>");
            }
            return sb.ToString();
        }

        internal static string BuildStandaloneHtml(ScanResult result)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.AppendLine("<title>YARA Triage Report — " + E(Environment.MachineName) + "</title>");
            sb.AppendLine("<style>body{margin:24px;font-family:'Segoe UI',Roboto,sans-serif;background:#0f172a;color:#f1f5f9;font-size:13.5px;line-height:1.5}" +
                          "h2,h4{color:#38bdf8}h4{font-size:16px}.sub{color:#94a3b8}table{width:100%;border-collapse:collapse;margin:12px 0}" +
                          "th,td{text-align:left;padding:7px 9px;border-bottom:1px solid #334155;vertical-align:top}" +
                          "code{font-family:Consolas,monospace;font-size:12px;word-break:break-all}</style>");
            sb.AppendLine("</head><body>");
            sb.AppendLine(BuildHtmlSection(result));
            sb.AppendLine("<p class=\"sub\">Generated by AIO Tools IT Helpdesk. Attach this file to the ISO/IEC 27001 audit report, " +
                          "or generate the audit report after scanning so this section is embedded automatically.</p>");
            sb.AppendLine("</body></html>");
            return sb.ToString();
        }

        static void AppendRow(StringBuilder sb, string key, string valueHtml)
        {
            sb.AppendFormat("<tr><th style=\"width:210px\">{0}</th><td>{1}</td></tr>\n", E(key), valueHtml);
        }

        static string E(string value)
        {
            return WebUtility.HtmlEncode(value ?? string.Empty);
        }
    }
}
