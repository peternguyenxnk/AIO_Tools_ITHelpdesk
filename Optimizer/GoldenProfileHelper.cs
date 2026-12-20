using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Golden Profile Export, Dry-Run Preview &amp; Safe Apply (v1.0.2 Enterprise IT).
    /// Captures live Windows toggle states from ToggleCatalog via ToggleStateReader,
    /// previews exact differences before changing anything, and creates a verified
    /// System Restore Point + TweakUndoHelper log before applying changes.
    /// </summary>
    internal static class GoldenProfileHelper {
        internal sealed class GoldenProfile {
            public string ProfileVersion { get; set; }
            public string AppVersion { get; set; }
            public string SourceHost { get; set; }
            public string SourceOs { get; set; }
            public string CreatedLocal { get; set; }
            public Dictionary<string, bool> Toggles { get; set; }

            public GoldenProfile()
            {
                ProfileVersion = "1.0";
                Toggles = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            }
        }

        internal enum DiffStatus { AlreadyMatches, WillChange, SkippedReadOnly, Unknown }

        internal sealed class DryRunItem {
            public string Id;
            public string Name;
            public string Category;
            public ToggleDefinition Definition;
            public bool CurrentOn;
            public bool TargetOn;
            public DiffStatus Status;
            public string Note;
        }

        internal sealed class DryRunReport {
            public bool Success;
            public string Error;
            public GoldenProfile Profile;
            public readonly List<DryRunItem> Items = new List<DryRunItem>();
            public int ChangeCount;
            public int MatchCount;
            public int SkippedCount;
        }

        internal sealed class ApplyReport {
            public bool RestorePointOk;
            public string RestorePointMessage;
            public int AppliedCount;
            public int FailedCount;
            public readonly List<string> Lines = new List<string>();
        }

        internal static string DefaultFileName()
        {
            string host = Environment.MachineName;
            string stamp = DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            return string.Format(CultureInfo.InvariantCulture, "AIO_Golden_Profile_{0}_{1}.json", host, stamp);
        }

        internal static bool Export(string targetPath, out int toggleCount, out string error, Action<string> progress = null)
        {
            toggleCount = 0;
            error = string.Empty;
            try
            {
                GoldenProfile profile = new GoldenProfile
                {
                    AppVersion = Program.GetCurrentVersionTostring(),
                    SourceHost = Environment.MachineName,
                    SourceOs = Utilities.GetOS(),
                    CreatedLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                };

                foreach (ToggleDefinition def in ToggleCatalog.All)
                {
                    if (def == null || def.GuidanceOnly) continue;
                    ToggleReading reading = ToggleStateReader.Read(def);
                    if (reading.State == ToggleLiveState.On || reading.State == ToggleLiveState.Off)
                    {
                        profile.Toggles[def.Id] = reading.State == ToggleLiveState.On;
                        toggleCount++;
                    }
                }

                if (progress != null) progress("Writing JSON profile (" + toggleCount + " live toggles)...");
                string json = JsonConvert.SerializeObject(profile, Formatting.Indented);
                File.WriteAllText(targetPath, json, new UTF8Encoding(false));
                AuditChainHelper.Append("GoldenProfileExport", "Exported Golden Profile (" + toggleCount + " toggles) to " + Path.GetFileName(targetPath));
                AppLog.Info("golden-profile", "exported " + toggleCount + " toggles to " + targetPath);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                AppLog.Error("golden-profile", "export failed: " + ex.Message);
                return false;
            }
        }

        internal static DryRunReport DryRun(string profilePath, bool vn, Action<string> progress = null)
        {
            DryRunReport report = new DryRunReport();
            try
            {
                if (!File.Exists(profilePath))
                {
                    report.Error = "Profile file not found.";
                    return report;
                }
                string raw = File.ReadAllText(profilePath, Encoding.UTF8);
                GoldenProfile profile = JsonConvert.DeserializeObject<GoldenProfile>(raw);
                if (profile == null || profile.Toggles == null || profile.Toggles.Count == 0)
                {
                    report.Error = "Invalid or empty Golden Profile JSON.";
                    return report;
                }
                report.Profile = profile;

                Dictionary<string, ToggleDefinition> byId = new Dictionary<string, ToggleDefinition>(StringComparer.OrdinalIgnoreCase);
                foreach (ToggleDefinition def in ToggleCatalog.All)
                {
                    if (def != null && !string.IsNullOrEmpty(def.Id)) byId[def.Id] = def;
                }

                if (progress != null) progress("Comparing " + profile.Toggles.Count + " profile toggles against live Windows state...");

                foreach (KeyValuePair<string, bool> kv in profile.Toggles)
                {
                    ToggleDefinition def;
                    if (!byId.TryGetValue(kv.Key, out def))
                    {
                        report.Items.Add(new DryRunItem
                        {
                            Id = kv.Key,
                            Name = kv.Key,
                            TargetOn = kv.Value,
                            Status = DiffStatus.Unknown,
                            Note = "Not found in current catalog"
                        });
                        report.SkippedCount++;
                        continue;
                    }

                    ToggleReading live = ToggleStateReader.Read(def);
                    bool changeable = !def.GuidanceOnly && (live.State == ToggleLiveState.On || live.State == ToggleLiveState.Off);
                    if (!changeable)
                    {
                        report.Items.Add(new DryRunItem
                        {
                            Id = def.Id,
                            Name = def.Name(vn),
                            Category = def.Category,
                            Definition = def,
                            TargetOn = kv.Value,
                            Status = DiffStatus.SkippedReadOnly,
                            Note = "State=" + live.State + " (read-only / unsupported on this OS)"
                        });
                        report.SkippedCount++;
                        continue;
                    }

                    bool currentOn = live.State == ToggleLiveState.On;
                    bool matches = currentOn == kv.Value;
                    report.Items.Add(new DryRunItem
                    {
                        Id = def.Id,
                        Name = def.Name(vn),
                        Category = def.Category,
                        Definition = def,
                        CurrentOn = currentOn,
                        TargetOn = kv.Value,
                        Status = matches ? DiffStatus.AlreadyMatches : DiffStatus.WillChange,
                        Note = matches ? "Already matches" : ((currentOn ? "ON" : "OFF") + " -> " + (kv.Value ? "ON" : "OFF"))
                    });
                    if (matches) report.MatchCount++;
                    else report.ChangeCount++;
                }

                report.Success = true;
            }
            catch (Exception ex)
            {
                report.Success = false;
                report.Error = ex.Message;
            }
            return report;
        }

        internal static ApplyReport ApplyDiff(DryRunReport dryRun, bool vn, Action<string> progress = null)
        {
            ApplyReport result = new ApplyReport();
            if (dryRun == null || !dryRun.Success) return result;

            if (progress != null) progress("Creating verified System Restore Point before applying profile...");
            string rpMsg;
            result.RestorePointOk = TweakUndoHelper.CreateRestorePointVerified("AIO Tools Golden Profile Apply", out rpMsg);
            result.RestorePointMessage = rpMsg ?? string.Empty;
            result.Lines.Add("[Restore Point] " + (result.RestorePointOk ? "OK: " : "Note: ") + result.RestorePointMessage);

            foreach (DryRunItem item in dryRun.Items)
            {
                if (item.Status != DiffStatus.WillChange || item.Definition == null) continue;
                if (progress != null) progress("Applying: " + item.Name + "...");
                string msg;
                bool ok = ToggleStateReader.Apply(item.Definition, item.TargetOn, out msg);
                if (ok)
                {
                    result.AppliedCount++;
                    TweakUndoHelper.RecordChange("profile:" + item.Id, item.Name, item.Category ?? "Golden Profile", item.CurrentOn, item.TargetOn);
                    result.Lines.Add("  [OK]   " + item.Name + " (" + (item.CurrentOn ? "ON" : "OFF") + " -> " + (item.TargetOn ? "ON" : "OFF") + ")");
                }
                else
                {
                    result.FailedCount++;
                    result.Lines.Add("  [FAIL] " + item.Name + " — " + (msg ?? "Apply returned false"));
                }
            }

            AuditChainHelper.Append("GoldenProfileApply",
                "Applied Golden Profile: ok=" + result.AppliedCount + ", failed=" + result.FailedCount);
            AppLog.Info("golden-profile", "applied ok=" + result.AppliedCount + " failed=" + result.FailedCount);
            return result;
        }
    }
}
