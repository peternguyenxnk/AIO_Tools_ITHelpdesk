using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Optimizer {
    /// <summary>
    /// Cloud readiness (Remaining Batch R3, WAITING_LIST section 2) - local
    /// preparation only, NO fake backend:
    /// - A settings record for a future HTTPS endpoint, disabled by default,
    ///   stored locally. Saving/validating it makes NO network call, and
    ///   this build contains no code that sends anything to the endpoint.
    /// - Local previews of the three payload shapes documented in
    ///   CLOUD_ROADMAP.md + docs/cloud/*.schema.json (fleet inventory,
    ///   alert, audit), generated from this PC only, never transmitted.
    /// - A local verifier for a future signed-script package: manifest
    ///   JSON + script file, SHA-256 must match, and the script's
    ///   Authenticode signature must be WinVerifyTrust-trusted AND match a
    ///   signer thumbprint the admin pinned out-of-band. The manifest's
    ///   own "signature" field is a documented placeholder: without a
    ///   pinned trust anchor it proves nothing, and the verifier says so.
    ///   Verified scripts are never executed by this build.
    /// Server components (fleet sync service, RBAC, script push, alert
    /// forwarding, central audit) remain WAITING - see CLOUD_ROADMAP.md.
    /// P3 hardening: pure rules live in CloudReadinessCore (unit-tested
    /// via Optimizer.Tests); this class keeps IO + audit + AppLog.
    /// AppLog category 'cloud' records decisions only (enabled /
    /// endpointConfigured / verdict code) - never the endpoint value,
    /// group label, script path, or thumbprints.
    /// </summary>
    internal static class CloudReadinessHelper {
        internal sealed class CloudSettings {
            [JsonProperty("enabled")] public bool Enabled { get; set; }
            // No invented default endpoint: empty until the owner
            // configures a real, approved server (P3 rule).
            [JsonProperty("endpoint")] public string Endpoint { get; set; } =
                CloudReadinessCore.DefaultEndpoint;
            [JsonProperty("deviceGroup")] public string DeviceGroup { get; set; } =
                CloudReadinessCore.DefaultDeviceGroup;
            [JsonProperty("note")] public string Note { get; set; } =
                "Readiness only: this build never sends data to the endpoint.";
        }

        internal sealed class ScriptVerifyResult {
            public bool ManifestParsed { get; set; }
            public bool HashMatches { get; set; }
            public bool AuthenticodeTrusted { get; set; }
            public bool SignerPinnedMatch { get; set; }
            public string ScriptName { get; set; } = "-";
            public string ScriptVersion { get; set; } = "-";
            public string ExpectedSha256 { get; set; } = "-";
            public string ActualSha256 { get; set; } = "-";
            public string SignerThumbprint { get; set; } = "-";
            public string Verdict { get; set; } = string.Empty;
            public string VerdictCode { get; set; } =
                CloudReadinessCore.VerdictManifestInvalid;

            public string Describe()
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Script package: " + ScriptName + " " + ScriptVersion);
                sb.AppendLine("Manifest SHA-256: " + ExpectedSha256);
                sb.AppendLine("Actual file SHA-256: " + ActualSha256);
                sb.AppendLine("Hash match: " + (HashMatches ? "YES" : "NO"));
                sb.AppendLine("Authenticode (WinVerifyTrust): " +
                    (AuthenticodeTrusted ? "TRUSTED" : "NOT TRUSTED / unsigned"));
                sb.AppendLine("Signer thumbprint: " + SignerThumbprint);
                sb.AppendLine("Matches admin-pinned thumbprint: " +
                    (SignerPinnedMatch ? "YES" : "NO (or none pinned)"));
                sb.AppendLine("Verdict: " + Verdict);
                sb.AppendLine("This build never executes the script; verification is local and read-only.");
                return sb.ToString().TrimEnd();
            }
        }

        static string SettingsPath
        {
            get
            {
                return Path.Combine(SecretProtectionHelper.AppDataFolder,
                    "cloud-readiness.json");
            }
        }

        internal static CloudSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    CloudSettings loaded = JsonConvert.DeserializeObject<CloudSettings>(
                        File.ReadAllText(SettingsPath, Encoding.UTF8));
                    if (loaded != null)
                    {
                        if (loaded.Endpoint == null) loaded.Endpoint = string.Empty;
                        if (loaded.DeviceGroup == null) loaded.DeviceGroup = string.Empty;
                        // Fail closed: a hand-edited/corrupt settings
                        // file must never leave the readiness flag ON
                        // with an invalid endpoint.
                        string error = CloudReadinessCore.ValidateSettings(
                            loaded.Enabled, loaded.Endpoint, loaded.DeviceGroup);
                        if (error != null)
                        {
                            AppLog.Warn("cloud",
                                "stored cloud settings invalid; readiness flag forced OFF (no network call)");
                            loaded.Enabled = false;
                            if (CloudReadinessCore.ValidateHttpsEndpoint(
                                    loaded.Endpoint.Trim()) != null &&
                                loaded.Endpoint.Trim().Length > 0)
                                loaded.Endpoint = string.Empty;
                        }
                        else
                        {
                            loaded.Endpoint =
                                CloudReadinessCore.NormalizeEndpoint(loaded.Endpoint);
                            loaded.DeviceGroup = loaded.DeviceGroup.Trim();
                        }
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("CloudReadinessHelper.LoadSettings", ex.Message, ex.StackTrace);
                AppLog.Warn("cloud",
                    "cloud settings unreadable; defaults applied (disabled, no endpoint)");
            }
            return new CloudSettings
            {
                Enabled = CloudReadinessCore.DefaultEnabled,
                Endpoint = CloudReadinessCore.DefaultEndpoint,
                DeviceGroup = CloudReadinessCore.DefaultDeviceGroup
            };
        }

        /// <summary>
        /// Validates and saves settings locally. Returns an error string,
        /// or null on success. No network call is made in either case.
        /// </summary>
        internal static string SaveSettings(CloudSettings settings)
        {
            if (settings == null) return "No settings to save.";
            string endpoint = (settings.Endpoint ?? string.Empty).Trim();
            string error = CloudReadinessCore.ValidateSettings(
                settings.Enabled, endpoint, settings.DeviceGroup);
            if (error != null)
            {
                AppLog.Warn("cloud",
                    "cloud settings rejected by validation (nothing saved, no network call)");
                return error;
            }
            endpoint = CloudReadinessCore.NormalizeEndpoint(endpoint);
            settings.Endpoint = endpoint;
            settings.DeviceGroup = (settings.DeviceGroup ?? string.Empty).Trim();
            try
            {
                Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
                string temp = SettingsPath + ".tmp";
                File.WriteAllText(temp,
                    JsonConvert.SerializeObject(settings, Formatting.Indented),
                    new UTF8Encoding(false));
                if (File.Exists(SettingsPath)) File.Delete(SettingsPath);
                File.Move(temp, SettingsPath);
                AuditChainHelper.Append("CloudReadinessSettings",
                    "enabled=" + (settings.Enabled ? "yes" : "no") +
                    " endpointConfigured=" + (endpoint.Length > 0 ? "yes" : "no") +
                    " (local save only, no network call)");
                AppLog.Info("cloud",
                    "cloud settings saved locally enabled=" +
                    (settings.Enabled ? "yes" : "no") +
                    " endpointConfigured=" + (endpoint.Length > 0 ? "yes" : "no") +
                    " (no network call)");
                return null;
            }
            catch (Exception ex)
            {
                return "Could not save settings locally: " + ex.Message;
            }
        }

        /// <summary>
        /// HTTPS-only endpoint validation, delegated to the pure
        /// CloudReadinessCore (unit-tested): rejects http, embedded
        /// credentials, query/fragment, placeholder example domains
        /// and loopback hosts. Syntax only, no network call.
        /// </summary>
        internal static string ValidateHttpsEndpoint(string endpoint)
        {
            return CloudReadinessCore.ValidateHttpsEndpoint(endpoint);
        }

        // ---- local payload previews (schemas in docs/cloud/) ----

        internal static string FleetInventoryPreview(CloudSettings settings)
        {
            JObject payload = new JObject
            {
                ["schema"] = CloudReadinessCore.FleetInventorySchema,
                ["schemaVersion"] = CloudReadinessCore.PayloadSchemaVersion,
                ["generatedUtc"] = UtcNow(),
                ["device"] = new JObject
                {
                    ["machineName"] = Environment.MachineName,
                    ["os"] = Environment.OSVersion.VersionString,
                    ["group"] = settings == null ? string.Empty : settings.DeviceGroup,
                    ["agentVersion"] = Program.GetCurrentVersionTostring()
                },
                ["inventory"] = new JObject
                {
                    ["note"] = "Preview shape only. Full collectors (hardware, software, posture) " +
                               "already exist locally; which fields may leave the PC is a privacy " +
                               "decision for the future cloud design, so nothing is sent."
                }
            };
            return payload.ToString(Formatting.Indented);
        }

        internal static string AlertPreview()
        {
            JObject payload = new JObject
            {
                ["schema"] = CloudReadinessCore.AlertSchema,
                ["schemaVersion"] = CloudReadinessCore.PayloadSchemaVersion,
                ["generatedUtc"] = UtcNow(),
                ["device"] = new JObject { ["machineName"] = Environment.MachineName },
                ["alert"] = new JObject
                {
                    ["kind"] = "disk-free-low (example)",
                    ["severity"] = "warning",
                    ["summary"] = "Example of the local threshold-alert shape from Alerts & Audit.",
                    ["acknowledged"] = false
                }
            };
            return payload.ToString(Formatting.Indented);
        }

        internal static string AuditPreview()
        {
            List<AuditChainEntry> recent = AuditChainHelper.LoadRecent(1);
            JObject payload = new JObject
            {
                ["schema"] = CloudReadinessCore.AuditSchema,
                ["schemaVersion"] = CloudReadinessCore.PayloadSchemaVersion,
                ["generatedUtc"] = UtcNow(),
                ["device"] = new JObject { ["machineName"] = Environment.MachineName },
                ["audit"] = recent.Count > 0
                    ? new JObject
                    {
                        ["seq"] = recent[0].Seq,
                        ["utc"] = recent[0].Utc,
                        ["action"] = recent[0].Action,
                        ["hash"] = recent[0].Hash,
                        ["prevHash"] = recent[0].PrevHash,
                        ["note"] = "Hash-chained local entry shape; detail text stays local by default."
                    }
                    : new JObject { ["note"] = "No local audit entries yet." }
            };
            return payload.ToString(Formatting.Indented);
        }

        // ---- signed-script package local verifier ----

        /// <summary>
        /// Verifies a script package manifest (JSON: name, version, sha256,
        /// optional signerThumbprint, optional signature placeholder)
        /// against the script file. Pass requires ALL of: hash match,
        /// WinVerifyTrust-trusted Authenticode, and signer thumbprint
        /// equal to the admin-pinned value supplied out-of-band.
        /// </summary>
        internal static ScriptVerifyResult VerifyScriptPackage(
            string manifestPath, string scriptPath, string pinnedThumbprint)
        {
            ScriptVerifyResult result = new ScriptVerifyResult();
            try
            {
                if (string.IsNullOrEmpty(manifestPath) || !File.Exists(manifestPath))
                {
                    result.Verdict = "FAIL - manifest file not found.";
                    return result;
                }
                if (string.IsNullOrEmpty(scriptPath) || !File.Exists(scriptPath))
                {
                    result.Verdict = "FAIL - script file not found.";
                    return result;
                }

                JObject manifest = JObject.Parse(
                    File.ReadAllText(manifestPath, Encoding.UTF8));
                result.ManifestParsed = true;
                result.ScriptName = Text(manifest, "name", Path.GetFileName(scriptPath));
                result.ScriptVersion = Text(manifest, "version", "-");
                result.ExpectedSha256 = Text(manifest, "sha256", string.Empty)
                    .Trim().ToLowerInvariant();
                string manifestThumbprint = Text(manifest, "signerThumbprint", string.Empty);
                string manifestError = CloudReadinessCore.ValidateScriptManifest(
                    Text(manifest, "name", string.Empty),
                    Text(manifest, "version", string.Empty),
                    result.ExpectedSha256,
                    Text(manifest, "scriptFile", string.Empty),
                    Path.GetFileName(scriptPath));
                if (manifestError != null)
                {
                    result.VerdictCode = CloudReadinessCore.VerdictManifestInvalid;
                    result.Verdict = "FAIL - invalid manifest: " + manifestError +
                        " Do not run the script.";
                    AppLog.Warn("cloud",
                        "script package verification verdict=" + result.VerdictCode);
                    return result;
                }

                DriverInstallHelper.AuthenticodeResult auth =
                    DriverInstallHelper.VerifyAuthenticode(scriptPath);
                result.ActualSha256 = auth.Sha256Hex;
                result.AuthenticodeTrusted = auth.WinVerifyTrustOk;
                result.SignerThumbprint = auth.SignerThumbprint;
                result.HashMatches = result.ExpectedSha256.Length == 64 &&
                    string.Equals(result.ExpectedSha256, result.ActualSha256,
                        StringComparison.OrdinalIgnoreCase);

                result.SignerPinnedMatch = CloudReadinessCore.ThumbprintsMatch(
                    pinnedThumbprint, auth.SignerThumbprint);
                result.VerdictCode = CloudReadinessCore.EvaluateScriptTrust(
                    result.HashMatches, result.AuthenticodeTrusted,
                    result.SignerPinnedMatch);

                if (!result.HashMatches)
                {
                    result.Verdict = "FAIL - script bytes do not match the manifest SHA-256 " +
                        "(altered or wrong file). Do not run it.";
                }
                else if (!result.AuthenticodeTrusted)
                {
                    result.Verdict = "FAIL - hash matches the manifest, but the script has no " +
                        "Windows-trusted Authenticode signature. A manifest alone is not a trust anchor.";
                }
                else if (!result.SignerPinnedMatch)
                {
                    result.Verdict = "NOT APPROVED - signature is Windows-trusted, but the signer " +
                        "does not match an admin-pinned thumbprint" +
                        (manifestThumbprint.Length > 0
                            ? " (the manifest claims " + manifestThumbprint +
                              "; a self-claimed thumbprint inside the package proves nothing - pin it out-of-band)."
                            : ". Pin the expected signer thumbprint out-of-band first.");
                }
                else
                {
                    result.Verdict = "PASS (local verification only) - hash, trusted signature, " +
                        "and pinned signer all match. Execution policy/approval remains a future " +
                        "cloud design decision; this build does not run the script.";
                }

                AuditChainHelper.Append("CloudScriptVerify",
                    "script=" + result.ScriptName + " hashMatch=" +
                    (result.HashMatches ? "yes" : "no") + " trusted=" +
                    (result.AuthenticodeTrusted ? "yes" : "no") + " pinned=" +
                    (result.SignerPinnedMatch ? "yes" : "no"));
                AppLog.Info("cloud",
                    "script package verification verdict=" + result.VerdictCode +
                    " hashMatch=" + (result.HashMatches ? "yes" : "no") +
                    " trusted=" + (result.AuthenticodeTrusted ? "yes" : "no") +
                    " pinned=" + (result.SignerPinnedMatch ? "yes" : "no") +
                    " (local only, script not executed)");
                return result;
            }
            catch (Exception ex)
            {
                result.Verdict = "FAIL - verification error: " + ex.Message;
                return result;
            }
        }

        static string Text(JObject obj, string key, string fallback)
        {
            JToken token = obj[key];
            if (token == null || token.Type == JTokenType.Null) return fallback;
            string value = token.ToString().Trim();
            return value.Length == 0 ? fallback : value;
        }


        static string UtcNow()
        {
            return DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ",
                CultureInfo.InvariantCulture);
        }
    }
}
