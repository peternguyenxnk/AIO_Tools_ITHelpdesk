using System;
using System.Globalization;

namespace Optimizer {
    /// <summary>
    /// P3 cloud-readiness core (2026-12-19): pure, dependency-free rules
    /// extracted from CloudReadinessHelper so Optimizer.Tests can link
    /// and exercise them (same pattern as CisScoreHelper /
    /// BuildStampNaming). No network, no file IO, no WinForms, no
    /// Newtonsoft: syntax/policy decisions only.
    ///
    /// Honest scope: there is NO server, NO default endpoint, and NO
    /// code path that transmits anything. These rules only decide
    /// whether a user-typed future endpoint / payload envelope /
    /// signed-script package is well-formed enough to store or trust
    /// locally. Server design: docs/cloud/README.md + CLOUD_ROADMAP.md.
    /// </summary>
    internal static class CloudReadinessCore {
        // ---- opt-in defaults: no invented endpoint, ever ----
        internal const bool DefaultEnabled = false;
        internal const string DefaultEndpoint = "";
        internal const string DefaultDeviceGroup = "";
        internal const int MaxDeviceGroupLength = 64;
        internal const int MaxEndpointLength = 512;

        // ---- payload schema versioning (docs/cloud/*.schema.json) ----
        // v1 is the only version this build emits or accepts. Additive
        // optional fields may extend v1; removing/redefining a field
        // requires version 2 plus a dual-read period on any future
        // server (CLOUD_ROADMAP.md). Unknown schema/version = reject,
        // never guess.
        internal const int PayloadSchemaVersion = 1;
        internal const string FleetInventorySchema = "aio.fleet-inventory";
        internal const string AlertSchema = "aio.alert";
        internal const string AuditSchema = "aio.audit";
        internal const string ScriptPackageSchema = "aio.script-package";

        internal static bool IsKnownPayloadSchema(string schema)
        {
            return string.Equals(schema, FleetInventorySchema, StringComparison.Ordinal) ||
                   string.Equals(schema, AlertSchema, StringComparison.Ordinal) ||
                   string.Equals(schema, AuditSchema, StringComparison.Ordinal);
        }

        internal static bool IsSupportedPayloadVersion(string schema, int schemaVersion)
        {
            return IsKnownPayloadSchema(schema) &&
                   schemaVersion == PayloadSchemaVersion;
        }

        /// <summary>
        /// Validates the shared payload envelope fields. Returns an
        /// error string, or null when the envelope is acceptable.
        /// generatedUtc must be ISO 8601 UTC ending in 'Z' (the shape
        /// previews emit); offsets are rejected so a future server
        /// never has to guess the sender's timezone.
        /// </summary>
        internal static string ValidatePayloadEnvelope(
            string schema, int schemaVersion, string generatedUtc)
        {
            if (!IsKnownPayloadSchema(schema))
                return "Unknown payload schema '" + (schema ?? string.Empty) +
                       "'. Known: " + FleetInventorySchema + ", " +
                       AlertSchema + ", " + AuditSchema + ".";
            if (schemaVersion != PayloadSchemaVersion)
                return "Unsupported schemaVersion " +
                       schemaVersion.ToString(CultureInfo.InvariantCulture) +
                       " for " + schema + "; this build supports version " +
                       PayloadSchemaVersion.ToString(CultureInfo.InvariantCulture) +
                       " only (no silent downgrade/upgrade).";
            if (string.IsNullOrWhiteSpace(generatedUtc) ||
                !generatedUtc.Trim().EndsWith("Z", StringComparison.Ordinal))
                return "generatedUtc must be ISO 8601 UTC ending in 'Z'.";
            DateTime parsed;
            if (!DateTime.TryParse(generatedUtc.Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                    out parsed))
                return "generatedUtc is not a parseable ISO 8601 timestamp.";
            return null;
        }

        // ---- endpoint + settings validation (opt-in, HTTPS only) ----

        /// <summary>
        /// HTTPS-only endpoint syntax validation. Rejects: empty,
        /// over-long, whitespace/control characters anywhere, relative
        /// URIs, non-https schemes, missing host, embedded credentials
        /// (user:pass@), query strings (tokens must never ride in a
        /// stored URL), fragments, placeholder example domains, and
        /// loopback hosts (localhost / 127.0.0.0/8 / ::1 / 0.0.0.0) -
        /// a fleet endpoint on the same PC is a configuration error,
        /// and accepting it would invite tricking a future sync into
        /// talking to a local impostor service. Private/LAN hosts are
        /// allowed: a self-hosted intranet server is a legitimate
        /// future deployment. This is syntax validation only; it
        /// makes NO network call and proves nothing about reachability
        /// or server identity (auth/TLS pinning are future design).
        /// </summary>
        internal static string ValidateHttpsEndpoint(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
                return "Endpoint is empty. Leave it empty and disabled, or enter an https:// URL.";
            string value = endpoint.Trim();
            if (value.Length > MaxEndpointLength)
                return "Endpoint is too long (max " +
                       MaxEndpointLength.ToString(CultureInfo.InvariantCulture) +
                       " characters).";
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsWhiteSpace(c) || char.IsControl(c))
                    return "Endpoint must not contain spaces or control characters.";
            }
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri))
                return "Endpoint is not a valid absolute URL.";
            if (!uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                return "Endpoint must use https:// (plain http is refused).";
            if (uri.Host.Length == 0)
                return "Endpoint has no host.";
            if (!string.IsNullOrEmpty(uri.UserInfo))
                return "Endpoint must not contain embedded credentials (user:pass@).";
            if (!string.IsNullOrEmpty(uri.Query))
                return "Endpoint must not contain a ?query string (never store tokens in a URL).";
            if (!string.IsNullOrEmpty(uri.Fragment))
                return "Endpoint must not contain a #fragment.";
            string host = uri.Host.TrimEnd('.').ToLowerInvariant();
            if (IsPlaceholderHost(host))
                return "Endpoint host '" + host + "' is a documentation placeholder, " +
                       "not a real server. Leave the endpoint empty until a real " +
                       "owner-approved server exists.";
            if (IsLoopbackHost(host))
                return "Endpoint host '" + host + "' is loopback (this PC). " +
                       "A future fleet endpoint must be a real server, not localhost.";
            return null;
        }

        static bool IsPlaceholderHost(string host)
        {
            return host == "example.com" || host == "example.org" ||
                   host == "example.net" ||
                   host.EndsWith(".example.com", StringComparison.Ordinal) ||
                   host.EndsWith(".example.org", StringComparison.Ordinal) ||
                   host.EndsWith(".example.net", StringComparison.Ordinal) ||
                   host.EndsWith(".example", StringComparison.Ordinal) ||
                   host.EndsWith(".invalid", StringComparison.Ordinal) ||
                   host.EndsWith(".test", StringComparison.Ordinal);
        }

        static bool IsLoopbackHost(string host)
        {
            if (host == "localhost" ||
                host.EndsWith(".localhost", StringComparison.Ordinal) ||
                host == "::1" || host == "0.0.0.0" || host == "::")
                return true;
            // IPv4 loopback 127.0.0.0/8, parsed by hand (no DNS, no
            // System.Net dependency for the linked test harness).
            string[] parts = host.Split('.');
            if (parts.Length != 4) return false;
            int first;
            if (!int.TryParse(parts[0], NumberStyles.None,
                    CultureInfo.InvariantCulture, out first) || first != 127)
                return false;
            for (int i = 1; i < 4; i++)
            {
                int octet;
                if (!int.TryParse(parts[i], NumberStyles.None,
                        CultureInfo.InvariantCulture, out octet) ||
                    octet < 0 || octet > 255)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Canonical stored form: trimmed, scheme/host lower-cased by
        /// Uri, default https port dropped, trailing '/' dropped.
        /// Returns the input trimmed when it does not parse (callers
        /// validate first; normalization never invents a host).
        /// </summary>
        internal static string NormalizeEndpoint(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint)) return string.Empty;
            string value = endpoint.Trim();
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri)) return value;
            string path = uri.AbsolutePath;
            if (path == "/") path = string.Empty;
            else if (path.EndsWith("/", StringComparison.Ordinal))
                path = path.TrimEnd('/');
            string port = uri.IsDefaultPort
                ? string.Empty
                : ":" + uri.Port.ToString(CultureInfo.InvariantCulture);
            return uri.Scheme.ToLowerInvariant() + "://" +
                   uri.Host.ToLowerInvariant() + port + path;
        }

        /// <summary>
        /// Whole-settings rule (opt-in semantics): disabled + empty is
        /// the valid default; enabling REQUIRES a valid endpoint; a
        /// stored endpoint must be valid even while disabled (so a
        /// bad value cannot sit dormant and activate later); the
        /// device group is a short label, not free text.
        /// </summary>
        internal static string ValidateSettings(
            bool enabled, string endpoint, string deviceGroup)
        {
            string ep = (endpoint ?? string.Empty).Trim();
            if (enabled && ep.Length == 0)
                return "Cloud readiness is enabled but no endpoint is set. " +
                       "Enter your future https:// server URL or switch it off " +
                       "(off is the default; nothing is sent either way in this build).";
            if (ep.Length > 0)
            {
                string error = ValidateHttpsEndpoint(ep);
                if (error != null) return error;
            }
            string group = (deviceGroup ?? string.Empty).Trim();
            if (group.Length > MaxDeviceGroupLength)
                return "Device group is too long (max " +
                       MaxDeviceGroupLength.ToString(CultureInfo.InvariantCulture) +
                       " characters).";
            for (int i = 0; i < group.Length; i++)
            {
                char c = group[i];
                if (!(char.IsLetterOrDigit(c) || c == ' ' || c == '-' ||
                      c == '_' || c == '.'))
                    return "Device group may contain only letters, digits, " +
                           "spaces, '-', '_' and '.'.";
            }
            return null;
        }

        // ---- signed-script package trust decision (pure) ----

        internal const string VerdictPass = "PASS";
        internal const string VerdictHashMismatch = "FAIL_HASH_MISMATCH";
        internal const string VerdictUntrustedSignature = "FAIL_UNTRUSTED_SIGNATURE";
        internal const string VerdictSignerNotPinned = "NOT_APPROVED_SIGNER_NOT_PINNED";
        internal const string VerdictManifestInvalid = "FAIL_MANIFEST_INVALID";

        internal static bool IsValidSha256Hex(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string v = value.Trim();
            if (v.Length != 64) return false;
            for (int i = 0; i < v.Length; i++)
                if (!Uri.IsHexDigit(v[i])) return false;
            return true;
        }

        /// <summary>
        /// Thumbprints are compared hex-only, case-insensitive, so
        /// spaces/colons from certificate dialogs do not matter.
        /// Anything non-hex is dropped, never interpreted.
        /// </summary>
        internal static string NormalizeThumbprint(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            char[] buffer = new char[value.Length];
            int n = 0;
            for (int i = 0; i < value.Length; i++)
                if (Uri.IsHexDigit(value[i]))
                    buffer[n++] = char.ToUpperInvariant(value[i]);
            return new string(buffer, 0, n);
        }

        internal static bool ThumbprintsMatch(string pinned, string actual)
        {
            string p = NormalizeThumbprint(pinned);
            string a = NormalizeThumbprint(actual);
            return p.Length > 0 && a.Length > 0 &&
                   string.Equals(p, a, StringComparison.Ordinal);
        }

        /// <summary>
        /// Manifest field validation (docs/cloud/
        /// script-package-manifest.schema.json): name + version +
        /// sha256 are required, sha256 must be 64 hex chars, and when
        /// the manifest names a scriptFile it must be a plain file
        /// name (no directory traversal) matching the selected file.
        /// The manifest 'signature' placeholder and self-claimed
        /// 'signerThumbprint' are deliberately NOT trust inputs.
        /// </summary>
        internal static string ValidateScriptManifest(
            string name, string version, string sha256,
            string scriptFile, string actualScriptFileName)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Manifest is missing required field 'name'.";
            if (string.IsNullOrWhiteSpace(version))
                return "Manifest is missing required field 'version'.";
            if (!IsValidSha256Hex(sha256))
                return "Manifest 'sha256' must be exactly 64 hexadecimal characters.";
            if (!string.IsNullOrWhiteSpace(scriptFile))
            {
                string declared = scriptFile.Trim();
                if (declared.IndexOf('/') >= 0 || declared.IndexOf('\\') >= 0 ||
                    declared.IndexOf("..", StringComparison.Ordinal) >= 0)
                    return "Manifest 'scriptFile' must be a plain file name, not a path.";
                if (!string.IsNullOrWhiteSpace(actualScriptFileName) &&
                    !string.Equals(declared, actualScriptFileName.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                    return "Manifest 'scriptFile' ('" + declared +
                           "') does not match the selected script file ('" +
                           actualScriptFileName.Trim() + "').";
            }
            return null;
        }

        /// <summary>
        /// The trust decision, in strict order. PASS requires ALL of:
        /// hash match, Windows-trusted Authenticode, and signer equal
        /// to the admin-pinned thumbprint. A manifest alone - or a
        /// thumbprint claimed inside the package - is never enough.
        /// Returns a stable verdict code; callers render the message.
        /// Even PASS never executes anything in this build.
        /// </summary>
        internal static string EvaluateScriptTrust(
            bool hashMatches, bool authenticodeTrusted, bool signerPinnedMatch)
        {
            if (!hashMatches) return VerdictHashMismatch;
            if (!authenticodeTrusted) return VerdictUntrustedSignature;
            if (!signerPinnedMatch) return VerdictSignerNotPinned;
            return VerdictPass;
        }
    }
}
