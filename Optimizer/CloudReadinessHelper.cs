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
    /// </summary>
    internal static class CloudReadinessHelper {
        internal sealed class CloudSettings {
            [JsonProperty("enabled")] public bool Enabled { get; set; }
            [JsonProperty("endpoint")] public string Endpoint { get; set; } = string.Empty;
            [JsonProperty("deviceGroup")] public string DeviceGroup { get; set; } = string.Empty;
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
                        return loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("CloudReadinessHelper.LoadSettings", ex.Message, ex.StackTrace);
            }
            return new CloudSettings { Enabled = false, Endpoint = string.Empty };
        }

        /// <summary>
        /// Validates and saves settings locally. Returns an error string,
        /// or null on success. No network call is made in either case.
        /// </summary>
        internal static string SaveSettings(CloudSettings settings)
        {
            if (settings == null) return "No settings to save.";
            string endpoint = (settings.Endpoint ?? string.Empty).Trim();
            if (settings.Enabled || endpoint.Length > 0)
            {
                string error = ValidateHttpsEndpoint(endpoint);
                if (error != null) return error;
            }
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
                return null;
            }
            catch (Exception ex)
            {
                return "Could not save settings locally: " + ex.Message;
            }
        }

        /// <summary>
        /// HTTPS-only endpoint validation. Rejects http, embedded
        /// credentials, fragments, and non-absolute URIs. This is syntax
        /// validation only; reachability/trust of a future server is a
        /// separate design (TLS pinning, auth, RBAC) in CLOUD_ROADMAP.md.
        /// </summary>
        internal static string ValidateHttpsEndpoint(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
                return "Endpoint is empty. Leave it empty and disabled, or enter an https:// URL.";
            Uri uri;
            if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out uri))
                return "Endpoint is not a valid absolute URL.";
            if (!uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                return "Endpoint must use https:// (plain http is refused).";
            if (uri.Host.Length == 0)
                return "Endpoint has no host.";
            if (!string.IsNullOrEmpty(uri.UserInfo))
                return "Endpoint must not contain embedded credentials (user:pass@).";
            if (!string.IsNullOrEmpty(uri.Fragment))
                return "Endpoint must not contain a #fragment.";
            return null;
        }

        // ---- local payload previews (schemas in docs/cloud/) ----

        internal static string FleetInventoryPreview(CloudSettings settings)
        {
            JObject payload = new JObject
            {
                ["schema"] = "aio.fleet-inventory",
                ["schemaVersion"] = 1,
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
                ["schema"] = "aio.alert",
                ["schemaVersion"] = 1,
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
                ["schema"] = "aio.audit",
                ["schemaVersion"] = 1,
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

                DriverInstallHelper.AuthenticodeResult auth =
                    DriverInstallHelper.VerifyAuthenticode(scriptPath);
                result.ActualSha256 = auth.Sha256Hex;
                result.AuthenticodeTrusted = auth.WinVerifyTrustOk;
                result.SignerThumbprint = auth.SignerThumbprint;
                result.HashMatches = result.ExpectedSha256.Length == 64 &&
                    string.Equals(result.ExpectedSha256, result.ActualSha256,
                        StringComparison.OrdinalIgnoreCase);

                string pinned = NormalizeThumbprint(pinnedThumbprint);
                result.SignerPinnedMatch = pinned.Length > 0 &&
                    string.Equals(pinned, NormalizeThumbprint(auth.SignerThumbprint),
                        StringComparison.OrdinalIgnoreCase);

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

        static string NormalizeThumbprint(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            StringBuilder sb = new StringBuilder();
            foreach (char c in value)
            {
                if (Uri.IsHexDigit(c)) sb.Append(char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }

        static string UtcNow()
        {
            return DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ",
                CultureInfo.InvariantCulture);
        }
    }
}
