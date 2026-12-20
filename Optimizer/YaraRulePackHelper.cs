using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// YARA rule-pack catalog / download / import / enable-disable /
    /// rollback (Task C). Data/file layer; YaraScannerPanel owns dialogs
    /// and the user confirmation before anything is downloaded.
    ///
    /// Assessment of the previous design (why this changed):
    ///  - Import required an app-invented manifest.json with a SHA-256
    ///    per rule file. No public rule pack ships that format, so in
    ///    practice no real pack could be imported, and there was no
    ///    built-in catalog: the user had to know a URL and a hash.
    ///  - Installing replaced the whole rules\ folder, deleting the
    ///    shipped template and any manually imported rules.
    ///  - There was no enable/disable per pack.
    ///
    /// Current design:
    ///  - Curated catalog (Catalog below). Only YARA Forge tiers are
    ///    downloadable in-app: weekly GitHub releases from YARAHQ,
    ///    resolved through the GitHub API so the exact release tag and
    ///    the asset SHA-256 digest published by GitHub are verified
    ///    before import. If the API returns no digest, the download is
    ///    refused rather than installing unverified rules.
    ///    signature-base and Elastic are documented in the catalog but
    ///    deliberately NOT offered as direct downloads (see notes).
    ///  - Packs install additively under rules\packs\&lt;pack-id&gt;\ with a
    ///    generated pack.json (source, license, version, ZIP hash,
    ///    per-file SHA-256). Manual/template rules are never touched.
    ///  - Local ZIP/folder import still verifies manifest.json hashes
    ///    when a manifest is present; without one (the normal case for
    ///    community packs) the panel asks the user to confirm the
    ///    source, then per-file hashes are recorded in pack.json.
    ///  - Safety: HTTPS only (including the final URL after redirects,
    ///    no URL credentials), size caps (ZIP 50 MB, 2000 entries,
    ///    32 MB per rule file - YARA Forge is one large .yar - and
    ///    100 MB total), ZIP traversal / absolute path / drive letter /
    ///    ADS / duplicate / symlink-entry rejection, executable or
    ///    script payloads abort the import, other non-rule files are
    ///    skipped (never installed) except README/LICENSE/NOTICE/
    ///    manifest.json which are kept for attribution.
    ///  - Staging validation: every rule must compile with the real
    ///    yara64.exe, together with the already-enabled rules (so a
    ///    duplicate rule name cannot break later scans), BEFORE the
    ///    pack folder is swapped in. No engine = no install.
    ///  - Enable/disable renames rule files to *.yar.disabled, so
    ///    manual scans, scheduled scans and any other consumer of
    ///    rules\ all honour it. Enabling re-validates compilation.
    ///    Packs in the same family (YARA Forge core/extended/full
    ///    overlap) are mutually exclusive: enabling one disables the
    ///    others, because duplicate rule names would not compile.
    ///  - The previous version of a pack is backed up under
    ///    %APPDATA%\AIO_Tools_ITHelpdesk\rulepack-backups\ (local only,
    ///    never committed) and RollbackPack restores it after backing
    ///    up the current version first. The legacy whole-rules
    ///    Rollback() is kept for backups made by the old design.
    ///  - Nothing is ever downloaded automatically.
    /// </summary>
    internal sealed class RulePackResult {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string PackName { get; set; } = string.Empty;
        public string PackVersion { get; set; } = string.Empty;
        public string PackId { get; set; } = string.Empty;
        public int RuleCount { get; set; }
    }

    internal sealed class RulePackCatalogEntry {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Family { get; set; }
        public bool Downloadable { get; set; }
        public string AssetName { get; set; }
        public string ReleaseApiUrl { get; set; }
        public string HomepageUrl { get; set; }
        public string License { get; set; }
        public string Note { get; set; }
    }

    internal sealed class InstalledRulePack {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string Family { get; set; } = string.Empty;
        public string SourceUrl { get; set; } = string.Empty;
        public string License { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        public int RuleFileCount { get; set; }
        public string Folder { get; set; } = string.Empty;
        public bool Bundled { get; set; }
    }

    internal static class YaraRulePackHelper {
        const long MaxZipBytes = 50L * 1024 * 1024;
        const long MaxRuleBytes = 32L * 1024 * 1024;
        const long MaxTotalBytes = 100L * 1024 * 1024;
        const int MaxEntries = 2000;
        const string UserAgent = "AIO-Tools-ITHelpdesk-YaraRulePack";

        // Curated sources, verified 2026-12-19 by web search:
        //  - YARAHQ/yara-forge: public repo, GPL-3.0 tool, weekly
        //    releases with yara-forge-rules-{core,extended,full}.zip;
        //    collects 45+ vetted repositories, per-rule upstream
        //    licenses are retained in rule metadata.
        //  - Neo23x0/signature-base: Detection Rule License 1.1, but a
        //    subset of rules needs LOKI/THOR external variables and
        //    fails standalone compilation; its rules are already
        //    included (deduplicated) in YARA Forge.
        //  - elastic/protections-artifacts: Elastic License 2.0 and
        //    designed for Elastic Endpoint; not redistributed here.
        internal static readonly RulePackCatalogEntry[] Catalog =
        {
            new RulePackCatalogEntry
            {
                Id = "yara-forge-core",
                Name = "YARA Forge Core (recommended)",
                Family = "yara-forge",
                Downloadable = true,
                AssetName = "yara-forge-rules-core.zip",
                ReleaseApiUrl = "https://api.github.com/repos/YARAHQ/yara-forge/releases/latest",
                HomepageUrl = "https://github.com/yarahq/yara-forge",
                License = "Per-rule upstream licenses retained in rule metadata (YARA Forge tool: GPL-3.0). Keep author/license metadata when sharing.",
                Note = "Highest-quality tier, lowest false positives. A pinned Core release (" + Constants.YARA_FORGE_BUNDLED_TAG + ") is bundled with the app and works offline; downloading here updates it to the latest weekly release. Exact tag and SHA-256 are taken from the GitHub API and verified."
            },
            new RulePackCatalogEntry
            {
                Id = "yara-forge-extended",
                Name = "YARA Forge Extended",
                Family = "yara-forge",
                Downloadable = true,
                AssetName = "yara-forge-rules-extended.zip",
                ReleaseApiUrl = "https://api.github.com/repos/YARAHQ/yara-forge/releases/latest",
                HomepageUrl = "https://github.com/yarahq/yara-forge",
                License = "Per-rule upstream licenses retained in rule metadata (YARA Forge tool: GPL-3.0). Keep author/license metadata when sharing.",
                Note = "Broader coverage than Core, some extra noise. Enabling it disables the other YARA Forge tiers (they overlap)."
            },
            new RulePackCatalogEntry
            {
                Id = "yara-forge-full",
                Name = "YARA Forge Full (research / hunting)",
                Family = "yara-forge",
                Downloadable = true,
                AssetName = "yara-forge-rules-full.zip",
                ReleaseApiUrl = "https://api.github.com/repos/YARAHQ/yara-forge/releases/latest",
                HomepageUrl = "https://github.com/yarahq/yara-forge",
                License = "Per-rule upstream licenses retained in rule metadata (YARA Forge tool: GPL-3.0). Keep author/license metadata when sharing.",
                Note = "Maximum coverage, highest false-positive rate. For investigation, not routine helpdesk scans."
            },
            new RulePackCatalogEntry
            {
                Id = "signature-base",
                Name = "Neo23x0 signature-base (documented, not offered)",
                Family = "signature-base",
                Downloadable = false,
                HomepageUrl = "https://github.com/Neo23x0/signature-base",
                License = "Detection Rule License (DRL) 1.1; individual rules may state another license in metadata.",
                Note = "Not downloaded directly: part of the set needs LOKI/THOR external variables and does not compile standalone. Its rules are already included in YARA Forge. A local copy can still be imported manually and will be compile-checked."
            },
            new RulePackCatalogEntry
            {
                Id = "elastic-protections",
                Name = "Elastic protections-artifacts (documented, not offered)",
                Family = "elastic",
                Downloadable = false,
                HomepageUrl = "https://github.com/elastic/protections-artifacts/tree/prod_1_0_99/yara",
                License = "Elastic License 2.0.",
                Note = "Not downloaded directly: the rules are designed for Elastic Endpoint under the Elastic License 2.0, so this app does not fetch or redistribute them."
            }
        };

        static string StagingRoot
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "rulepack-staging"); }
        }

        internal static string BackupsRoot
        {
            get { return Path.Combine(SecretProtectionHelper.AppDataFolder, "rulepack-backups"); }
        }

        internal static string PacksDirectory
        {
            get { return Path.Combine(YaraScannerHelper.RulesDirectory, "packs"); }
        }

        // ------------------------------------------------------------------ installed packs

        internal static List<InstalledRulePack> ListInstalledPacks()
        {
            List<InstalledRulePack> packs = new List<InstalledRulePack>();
            try
            {
                if (!Directory.Exists(PacksDirectory)) return packs;
                foreach (string folder in Directory.GetDirectories(PacksDirectory))
                {
                    string id = Path.GetFileName(folder);
                    if (id.StartsWith(".", StringComparison.Ordinal)) continue;
                    InstalledRulePack pack = ReadPackMetadata(folder, id);
                    if (pack != null) packs.Add(pack);
                }
            }
            catch { }
            packs.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return packs;
        }

        static InstalledRulePack ReadPackMetadata(string folder, string fallbackId)
        {
            InstalledRulePack pack = new InstalledRulePack
            {
                Id = fallbackId,
                Name = fallbackId,
                Version = "(unknown)",
                Folder = folder,
                Enabled = true
            };
            try
            {
                string metaPath = Path.Combine(folder, "pack.json");
                if (File.Exists(metaPath))
                {
                    JObject meta = JObject.Parse(File.ReadAllText(metaPath, Encoding.UTF8));
                    pack.Id = Text(meta, "id", fallbackId);
                    pack.Name = Text(meta, "name", fallbackId);
                    pack.Version = Text(meta, "version", "(unknown)");
                    pack.Family = Text(meta, "family", string.Empty);
                    pack.SourceUrl = Text(meta, "sourceUrl", string.Empty);
                    pack.License = Text(meta, "license", string.Empty);
                    JToken bundled = meta["bundled"];
                    if (bundled != null && bundled.Type == JTokenType.Boolean)
                        pack.Bundled = (bool)bundled;
                    JToken enabled = meta["enabled"];
                    if (enabled != null && enabled.Type == JTokenType.Boolean)
                        pack.Enabled = (bool)enabled;
                }
            }
            catch { }
            int enabledFiles = 0, disabledFiles = 0;
            try
            {
                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (IsRuleFile(file)) enabledFiles++;
                    else if (IsDisabledRuleFile(file)) disabledFiles++;
                }
            }
            catch { }
            pack.RuleFileCount = enabledFiles + disabledFiles;
            if (pack.RuleFileCount > 0) pack.Enabled = enabledFiles > 0;
            return pack;
        }

        static string Text(JObject obj, string key, string fallback)
        {
            string value = (string)obj[key];
            return string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
        }

        internal static string CurrentPackDescription()
        {
            List<InstalledRulePack> packs = ListInstalledPacks();
            if (packs.Count == 0)
            {
                string legacy = LegacyManifestDescription();
                return legacy ?? "No rule pack installed yet. Download YARA Forge Core from the catalog, " +
                                 "or import a pack ZIP/folder. Manual rules in rules\\ are untouched by packs.";
            }
            List<string> parts = new List<string>();
            foreach (InstalledRulePack pack in packs)
                parts.Add(pack.Name + " " + pack.Version +
                          (pack.Bundled ? " (bundled, works offline)" : string.Empty) +
                          (pack.Enabled ? " (enabled)" : " (disabled)"));
            return "Installed packs: " + string.Join("; ", parts.ToArray()) +
                   ". Use Download Catalog Pack to update to a newer weekly release.";
        }

        /// <summary>True when the pack staged by packaging (pinned
        /// YARA Forge Core) is present, so scans work offline before
        /// any catalog download.</summary>
        internal static bool HasBundledPack()
        {
            foreach (InstalledRulePack pack in ListInstalledPacks())
                if (pack.Bundled && pack.RuleFileCount > 0) return true;
            return false;
        }

        /// <summary>Beginner false-positive note, EN/VI/zh-Hans.</summary>
        internal static string FalsePositiveNote()
        {
            return AboutContent.Pick(
                "Note: a YARA match is a clue, not proof of malware. Legitimate tools " +
                "(installers, admin utilities, packed software) can match a rule - this is " +
                "called a false positive. Check the file source and your antivirus verdict " +
                "before deleting anything; quarantine first if unsure.",
                "Lưu ý: khớp YARA chỉ là dấu hiệu, không phải bằng chứng mã độc. Phần mềm hợp lệ " +
                "(trình cài đặt, công cụ quản trị, phần mềm đóng gói) cũng có thể khớp luật - gọi là " +
                "báo nhầm (false positive). Hãy kiểm tra nguồn file và kết quả của phần mềm diệt virus " +
                "trước khi xoá; nếu chưa chắc, hãy cách ly (quarantine) trước.",
                "注意：YARA 匹配只是线索，并非恶意软件的证据。合法工具（安装程序、管理工具、" +
                "加壳软件）也可能匹配规则，这称为误报。删除前请核查文件来源和杀毒软件的判定；" +
                "不确定时先隔离。");
        }

        static string LegacyManifestDescription()
        {
            try
            {
                string manifestPath = Path.Combine(YaraScannerHelper.RulesDirectory, "manifest.json");
                if (!File.Exists(manifestPath)) return null;
                JObject manifest = JObject.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                string name = Text(manifest, "name", "(unnamed pack)");
                string version = Text(manifest, "version", "(no version)");
                return "Installed rules: legacy pack " + name + " version " + version +
                       " (installed by the old whole-rules import; new packs install side by side).";
            }
            catch { return "Installed rules: manifest.json exists but could not be read."; }
        }

        // ------------------------------------------------------------------ catalog download

        internal static async Task<RulePackResult> DownloadCatalogPackAsync(
            RulePackCatalogEntry entry, string enginePath)
        {
            if (entry == null || !entry.Downloadable)
                return Fail("This catalog entry is documented only and is not downloaded by the app. " +
                            (entry == null ? string.Empty : entry.Note));
            string tempZip = null;
            try
            {
                ReleaseAsset asset = await ResolveLatestAssetAsync(entry).ConfigureAwait(false);
                if (asset.Error != null) return Fail(asset.Error);
                DownloadOutcome download = await DownloadZipAsync(asset.DownloadUrl, asset.Sha256)
                    .ConfigureAwait(false);
                if (download.Error != null) return Fail(download.Error);
                tempZip = download.TempPath;
                PackIdentity identity = new PackIdentity
                {
                    Id = entry.Id,
                    Name = entry.Name,
                    Version = asset.Tag,
                    Family = entry.Family,
                    SourceUrl = entry.HomepageUrl,
                    License = entry.License,
                    ZipSha256 = asset.Sha256
                };
                return ImportZipAs(tempZip, enginePath, identity);
            }
            catch (Exception ex)
            {
                return Fail("Rule-pack download failed (" + ex.GetType().Name + "): " + ex.Message);
            }
            finally { TryDeleteFile(tempZip); }
        }

        sealed class ReleaseAsset {
            public string Error;
            public string Tag = string.Empty;
            public string DownloadUrl = string.Empty;
            public string Sha256 = string.Empty;
        }

        static async Task<ReleaseAsset> ResolveLatestAssetAsync(RulePackCatalogEntry entry)
        {
            Uri apiUri;
            if (!IsHttpsUrl(entry.ReleaseApiUrl, out apiUri) ||
                !string.Equals(apiUri.Host, "api.github.com", StringComparison.OrdinalIgnoreCase))
                return new ReleaseAsset { Error = "Catalog release endpoint is not a valid https://api.github.com URL." };
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
            using (HttpClient client = NewHttpClient())
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, apiUri))
            {
                request.Headers.TryAddWithoutValidation("Accept", "application/vnd.github+json");
                using (HttpResponseMessage response = await client.SendAsync(
                           request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        return new ReleaseAsset
                        {
                            Error = "Could not check the latest " + entry.Name + " release: HTTP " +
                                    (int)response.StatusCode + " from api.github.com. Nothing was downloaded."
                        };
                    string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (json.Length > 2 * 1024 * 1024)
                        return new ReleaseAsset { Error = "Release metadata was unexpectedly large and was discarded." };
                    JObject release = JObject.Parse(json);
                    string tag = Text(release, "tag_name", string.Empty);
                    JArray assets = release["assets"] as JArray;
                    if (tag.Length == 0 || assets == null)
                        return new ReleaseAsset { Error = "Latest release metadata had no tag/assets. Nothing was downloaded." };
                    foreach (JToken token in assets)
                    {
                        JObject asset = token as JObject;
                        if (asset == null) continue;
                        if (!string.Equals((string)asset["name"], entry.AssetName,
                                StringComparison.OrdinalIgnoreCase)) continue;
                        string url = (string)asset["browser_download_url"] ?? string.Empty;
                        Uri downloadUri;
                        if (!IsHttpsUrl(url, out downloadUri) ||
                            !string.Equals(downloadUri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
                            return new ReleaseAsset { Error = "Release asset URL was not an https://github.com URL and was refused." };
                        long size = 0;
                        JToken sizeToken = asset["size"];
                        if (sizeToken != null && sizeToken.Type == JTokenType.Integer)
                            size = (long)sizeToken;
                        if (size > MaxZipBytes)
                            return new ReleaseAsset { Error = "Release asset is larger than the 50 MB cap and was not downloaded." };
                        string digest = ((string)asset["digest"] ?? string.Empty).Trim().ToLowerInvariant();
                        if (digest.StartsWith("sha256:", StringComparison.Ordinal))
                            digest = digest.Substring("sha256:".Length);
                        if (!IsSha256Hex(digest))
                            return new ReleaseAsset
                            {
                                Error = "GitHub published no SHA-256 digest for " + entry.AssetName +
                                        " in release " + tag + ", so the pack was NOT downloaded unverified. " +
                                        "Download it from the project page yourself and import the ZIP manually if you trust it."
                            };
                        return new ReleaseAsset { Tag = tag, DownloadUrl = url, Sha256 = digest };
                    }
                    return new ReleaseAsset
                    {
                        Error = "Latest release " + tag + " has no asset named " + entry.AssetName +
                                ". Nothing was downloaded."
                    };
                }
            }
        }

        // ------------------------------------------------------------------ local import / user URL

        internal static RulePackResult ImportZip(string zipPath, string enginePath)
        {
            string name = Path.GetFileNameWithoutExtension(zipPath ?? string.Empty);
            return ImportZipAs(zipPath, enginePath, LocalIdentity(name, "local ZIP import"));
        }

        internal static RulePackResult ImportFolder(string folderPath, string enginePath)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
                return Fail("Rule-pack folder not found.");
            string staging = NewStagingFolder();
            try
            {
                string error = CopyFolder(folderPath, staging);
                if (error != null) return Fail(error);
                string name = new DirectoryInfo(folderPath).Name;
                return VerifyAndInstall(staging, enginePath, LocalIdentity(name, "local folder import"));
            }
            finally { TryDeleteFolder(staging); }
        }

        static PackIdentity LocalIdentity(string rawName, string source)
        {
            string name = string.IsNullOrWhiteSpace(rawName) ? "Imported rule pack" : rawName.Trim();
            return new PackIdentity
            {
                Id = Slugify(name),
                Name = name,
                Version = "local import " + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Family = string.Empty,
                SourceUrl = source,
                License = "As stated by the pack author (local import; check the pack's LICENSE/README).",
                ZipSha256 = string.Empty
            };
        }

        static RulePackResult ImportZipAs(string zipPath, string enginePath, PackIdentity identity)
        {
            if (string.IsNullOrWhiteSpace(zipPath) || !File.Exists(zipPath))
                return Fail("Rule-pack ZIP not found.");
            if (new FileInfo(zipPath).Length > MaxZipBytes)
                return Fail("Rule-pack ZIP is larger than 50 MB and was not imported.");
            if (string.IsNullOrEmpty(identity.ZipSha256))
                identity.ZipSha256 = YaraScannerHelper.ComputeSha256(zipPath);
            string staging = NewStagingFolder();
            try
            {
                string error = ExtractZip(zipPath, staging);
                if (error != null) return Fail(error);
                return VerifyAndInstall(staging, enginePath, identity);
            }
            finally { TryDeleteFolder(staging); }
        }

        internal static async Task<RulePackResult> DownloadAndImportAsync(
            string url, string expectedSha256, string enginePath)
        {
            Uri uri;
            if (!IsHttpsUrl(url, out uri))
                return Fail("Enter a valid https:// URL for the rule-pack ZIP (plain http and URLs with credentials are refused).");
            string expected = (expectedSha256 ?? string.Empty).Trim().ToLowerInvariant();
            if (!IsSha256Hex(expected))
                return Fail("Enter the expected SHA-256 of the ZIP (64 hex characters) from the pack publisher.");
            DownloadOutcome download = await DownloadZipAsync(url.Trim(), expected).ConfigureAwait(false);
            if (download.Error != null) return Fail(download.Error);
            try
            {
                PackIdentity identity = LocalIdentity("Downloaded rule pack", uri.Host);
                identity.Id = "downloaded-pack";
                identity.SourceUrl = url.Trim();
                identity.ZipSha256 = expected;
                return ImportZipAs(download.TempPath, enginePath, identity);
            }
            finally { TryDeleteFile(download.TempPath); }
        }

        sealed class DownloadOutcome {
            public string Error;
            public string TempPath;
        }

        static HttpClient NewHttpClient()
        {
            HttpClient client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(180);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
            return client;
        }

        static bool IsHttpsUrl(string url, out Uri uri)
        {
            uri = null;
            if (!Uri.TryCreate((url ?? string.Empty).Trim(), UriKind.Absolute, out uri)) return false;
            return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                   string.IsNullOrEmpty(uri.UserInfo);
        }

        static async Task<DownloadOutcome> DownloadZipAsync(string url, string expectedSha256)
        {
            Uri uri;
            if (!IsHttpsUrl(url, out uri))
                return new DownloadOutcome { Error = "Refused non-HTTPS download URL." };
            string tempZip = Path.Combine(Path.GetTempPath(),
                "aio_rulepack_" + Guid.NewGuid().ToString("N") + ".zip");
            bool keepFile = false;
            try
            {
                try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; } catch { }
                using (HttpClient client = NewHttpClient())
                using (HttpResponseMessage response = await client
                           .GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                        return new DownloadOutcome
                        {
                            Error = "Download failed: HTTP " + (int)response.StatusCode + ". Nothing was installed."
                        };
                    Uri finalUri = response.RequestMessage == null ? null : response.RequestMessage.RequestUri;
                    if (finalUri != null &&
                        !string.Equals(finalUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                        return new DownloadOutcome
                        {
                            Error = "Download redirected to a non-HTTPS URL and was discarded."
                        };
                    using (Stream input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (FileStream output = new FileStream(tempZip, FileMode.CreateNew,
                               FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[81920];
                        long total = 0;
                        int read;
                        while ((read = await input.ReadAsync(buffer, 0, buffer.Length)
                                   .ConfigureAwait(false)) > 0)
                        {
                            total += read;
                            if (total > MaxZipBytes)
                                return new DownloadOutcome
                                {
                                    Error = "Download exceeded the 50 MB cap and was discarded."
                                };
                            output.Write(buffer, 0, read);
                        }
                    }
                }
                string actual = YaraScannerHelper.ComputeSha256(tempZip);
                if (!string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    return new DownloadOutcome
                    {
                        Error = "Downloaded ZIP SHA-256 does not match the expected hash, so it was " +
                                "discarded without importing.\nExpected: " + expectedSha256 +
                                "\nActual:   " + actual
                    };
                keepFile = true;
                return new DownloadOutcome { TempPath = tempZip };
            }
            catch (Exception ex)
            {
                return new DownloadOutcome
                {
                    Error = "Rule-pack download failed (" + ex.GetType().Name + "): " + ex.Message
                };
            }
            finally
            {
                if (!keepFile) TryDeleteFile(tempZip);
            }
        }

        // ------------------------------------------------------------------ staging extraction

        static string NewStagingFolder()
        {
            string staging = Path.Combine(StagingRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            return staging;
        }

        static string ExtractZip(string zipPath, string staging)
        {
            try
            {
                using (FileStream stream = new FileStream(zipPath, FileMode.Open,
                           FileAccess.Read, FileShare.Read))
                using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    if (archive.Entries.Count > MaxEntries)
                        return "Rule pack has more than " + MaxEntries + " entries and was rejected.";
                    long total = 0;
                    HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = NormalizeRelative(entry.FullName);
                        if (relative == null)
                            return "Rejected unsafe path in ZIP: " + entry.FullName;
                        if (relative.Length == 0) continue;
                        if (!seen.Add(relative))
                            return "Rejected duplicate path in ZIP: " + relative;
                        if (IsSymlinkEntry(entry))
                            return "Rejected symbolic-link entry in ZIP: " + relative;
                        string payloadError = PayloadError(relative);
                        if (payloadError != null) return payloadError;
                        if (!IsKeptPayload(relative)) continue;
                        if (entry.Length > MaxRuleBytes && IsRuleFile(relative))
                            return "Rule file larger than 32 MB rejected: " + relative;
                        total += entry.Length;
                        if (total > MaxTotalBytes)
                            return "Rule pack uncompressed size exceeds 100 MB and was rejected.";
                        string destination = SafeCombine(staging, relative);
                        if (destination == null)
                            return "Rejected path escaping the staging folder: " + entry.FullName;
                        Directory.CreateDirectory(Path.GetDirectoryName(destination));
                        using (Stream input = entry.Open())
                        using (FileStream output = new FileStream(destination, FileMode.CreateNew,
                                   FileAccess.Write, FileShare.None))
                        {
                            CopyCapped(input, output, MaxTotalBytes);
                        }
                    }
                }
                return null;
            }
            catch (InvalidDataException)
            {
                return "That file is not a readable ZIP archive.";
            }
            catch (IOException ex)
            {
                return "Could not extract the rule pack (" + ex.Message + ").";
            }
            catch (Exception ex)
            {
                return "Could not extract the rule pack (" + ex.GetType().Name + ").";
            }
        }

        static bool IsSymlinkEntry(ZipArchiveEntry entry)
        {
            int unixMode = (entry.ExternalAttributes >> 16) & 0xFFFF;
            return (unixMode & 0xF000) == 0xA000;
        }

        static string CopyFolder(string sourceRoot, string staging)
        {
            string root = Path.GetFullPath(sourceRoot);
            string[] files;
            try { files = Directory.GetFiles(root, "*", SearchOption.AllDirectories); }
            catch (Exception ex) { return "Could not read the rule-pack folder (" + ex.GetType().Name + ")."; }
            if (files.Length > MaxEntries)
                return "Rule-pack folder has more than " + MaxEntries + " files and was rejected.";
            long total = 0;
            foreach (string file in files)
            {
                FileInfo info = new FileInfo(file);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
                    return "Rejected link/reparse-point in rule-pack folder: " + file;
                string relative = NormalizeRelative(file.Substring(root.Length));
                if (relative == null || relative.Length == 0)
                    return "Rejected unsafe path in folder: " + file;
                string payloadError = PayloadError(relative);
                if (payloadError != null) return payloadError;
                if (!IsKeptPayload(relative)) continue;
                if (info.Length > MaxRuleBytes && IsRuleFile(relative))
                    return "Rule file larger than 32 MB rejected: " + relative;
                total += info.Length;
                if (total > MaxTotalBytes)
                    return "Rule pack total size exceeds 100 MB and was rejected.";
                string destination = SafeCombine(staging, relative);
                if (destination == null) return "Rejected path escaping the staging folder: " + file;
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, false);
            }
            return null;
        }

        static void CopyCapped(Stream input, Stream output, long cap)
        {
            byte[] buffer = new byte[81920];
            long total = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > cap) throw new IOException("Entry exceeds the size cap.");
                output.Write(buffer, 0, read);
            }
        }

        static string NormalizeRelative(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            string p = path.Trim().Replace('\\', '/').TrimStart('/');
            if (p.Length == 0) return string.Empty;
            if (p.IndexOf(':') >= 0) return null;
            List<string> parts = new List<string>();
            foreach (string part in p.Split('/'))
            {
                if (part.Length == 0 || part == ".") continue;
                if (part == "..") return null;
                parts.Add(part);
            }
            return string.Join("/", parts.ToArray());
        }

        static string SafeCombine(string root, string relativeForwardSlash)
        {
            string fullRoot = Path.GetFullPath(root);
            string combined = Path.GetFullPath(Path.Combine(fullRoot,
                relativeForwardSlash.Replace('/', Path.DirectorySeparatorChar)));
            string prefix = fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? fullRoot : fullRoot + Path.DirectorySeparatorChar;
            return combined.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? combined : null;
        }

        static bool IsRuleFile(string relative)
        {
            return relative.EndsWith(".yar", StringComparison.OrdinalIgnoreCase) ||
                   relative.EndsWith(".yara", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsDisabledRuleFile(string path)
        {
            return path.EndsWith(".yar.disabled", StringComparison.OrdinalIgnoreCase) ||
                   path.EndsWith(".yara.disabled", StringComparison.OrdinalIgnoreCase);
        }

        static readonly string[] DangerousExtensions =
        {
            ".exe", ".dll", ".com", ".scr", ".msi", ".bat", ".cmd", ".ps1", ".psm1",
            ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".jar", ".class",
            ".sh", ".py", ".pl", ".rb", ".php", ".asp", ".aspx", ".jsp", ".cpl",
            ".ocx", ".sys", ".drv", ".lnk", ".url", ".reg", ".inf", ".gadget"
        };

        static string PayloadError(string relative)
        {
            string ext = Path.GetExtension(relative);
            foreach (string dangerous in DangerousExtensions)
                if (string.Equals(ext, dangerous, StringComparison.OrdinalIgnoreCase))
                    return "Rejected executable/script payload in rule pack: " + relative +
                           ". A rule pack must contain rules only; nothing was installed.";
            return null;
        }

        static bool IsKeptPayload(string relative)
        {
            if (IsRuleFile(relative)) return true;
            string name = Path.GetFileName(relative);
            if (string.Equals(name, "manifest.json", StringComparison.OrdinalIgnoreCase)) return true;
            string upper = name.ToUpperInvariant();
            return upper.StartsWith("README", StringComparison.Ordinal) ||
                   upper.StartsWith("LICENSE", StringComparison.Ordinal) ||
                   upper.StartsWith("LICENCE", StringComparison.Ordinal) ||
                   upper.StartsWith("NOTICE", StringComparison.Ordinal) ||
                   upper.StartsWith("COPYING", StringComparison.Ordinal) ||
                   upper.StartsWith("CHANGELOG", StringComparison.Ordinal);
        }

        // ------------------------------------------------------------------ verify + install

        sealed class PackIdentity {
            public string Id;
            public string Name;
            public string Version;
            public string Family;
            public string SourceUrl;
            public string License;
            public string ZipSha256;
        }

        sealed class PackFile {
            public string RelativePath;
            public string Sha256;
        }

        static RulePackResult VerifyAndInstall(string staging, string enginePath, PackIdentity identity)
        {
            string packRoot = UnwrapSingleFolder(staging);

            List<string> presentRules = new List<string>();
            foreach (string file in Directory.GetFiles(packRoot, "*", SearchOption.AllDirectories))
            {
                string relative = NormalizeRelative(
                    file.Substring(Path.GetFullPath(packRoot).Length));
                if (relative != null && IsRuleFile(relative)) presentRules.Add(relative);
            }
            if (presentRules.Count == 0)
                return Fail("No .yar/.yara rule files were found in the pack. Nothing was installed.");

            string manifestPath = Path.Combine(packRoot, "manifest.json");
            bool manifestVerified = false;
            if (File.Exists(manifestPath))
            {
                string manifestError = VerifyManifest(manifestPath, packRoot, presentRules, identity);
                if (manifestError != null) return Fail(manifestError);
                manifestVerified = true;
            }

            List<string> stagedRulePaths = new List<string>();
            List<PackFile> packFiles = new List<PackFile>();
            presentRules.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string relative in presentRules)
            {
                string full = SafeCombine(packRoot, relative);
                if (full == null || !File.Exists(full))
                    return Fail("Rule file vanished during staging: " + relative);
                stagedRulePaths.Add(full);
                packFiles.Add(new PackFile
                {
                    RelativePath = relative,
                    Sha256 = YaraScannerHelper.ComputeSha256(full)
                });
            }

            if (string.IsNullOrEmpty(enginePath) || !File.Exists(enginePath))
                return Fail("yara64.exe was not found, so the pack's rules cannot be validated. " +
                            "Unvalidated rules are not installed; place the engine in tools\\ first.");
            List<string> compileSet = new List<string>(stagedRulePaths);
            compileSet.AddRange(EnabledRulePathsOutside(identity.Id, identity.Family));
            string diagnostics;
            if (!YaraScannerHelper.ValidateRules(enginePath, compileSet, out diagnostics))
                return Fail("Rule-pack validation FAILED (rules do not compile with the enabled rules). " +
                            "Nothing was installed.\nCompiler output: " + diagnostics);

            string installError = InstallPackFolder(packRoot, identity, packFiles);
            if (installError != null) return Fail(installError);

            List<string> disabledSiblings = DisableFamilySiblings(identity);
            string message = "Rule pack installed: " + identity.Name + " version " + identity.Version +
                " (" + packFiles.Count + " rule file(s), " +
                (manifestVerified ? "manifest SHA-256 verified, " : "per-file SHA-256 recorded, ") +
                "compiled with the enabled rules). Installed under rules\\packs\\" + identity.Id +
                "\\; manual rules were not touched. The previous version (if any) was backed up " +
                "locally; use Rollback Previous Version to undo.";
            if (disabledSiblings.Count > 0)
                message += " Disabled overlapping pack(s): " + string.Join(", ", disabledSiblings.ToArray()) + ".";
            AppLog.Info("yara", "rulepack installed id=" + identity.Id + " version=" + identity.Version +
                                " files=" + packFiles.Count);
            return new RulePackResult
            {
                Success = true,
                PackId = identity.Id,
                PackName = identity.Name,
                PackVersion = identity.Version,
                RuleCount = packFiles.Count,
                Message = message
            };
        }

        static string UnwrapSingleFolder(string staging)
        {
            try
            {
                string[] files = Directory.GetFiles(staging);
                string[] subdirs = Directory.GetDirectories(staging);
                if (files.Length == 0 && subdirs.Length == 1)
                {
                    string[] inner = Directory.GetFiles(subdirs[0], "*", SearchOption.AllDirectories);
                    foreach (string file in inner)
                        if (IsRuleFile(file)) return subdirs[0];
                }
            }
            catch { }
            return staging;
        }

        static string VerifyManifest(string manifestPath, string packRoot,
                                     List<string> presentRules, PackIdentity identity)
        {
            string name, version;
            List<PackFile> manifestFiles;
            string parseError = ParseManifest(manifestPath, out name, out version, out manifestFiles);
            if (parseError != null) return parseError;
            if (manifestFiles.Count == 0)
                return "manifest.json lists no rule files. Nothing was installed.";
            Dictionary<string, string> expected = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (PackFile file in manifestFiles)
            {
                string normalized = NormalizeRelative(file.RelativePath);
                if (normalized == null || normalized.Length == 0 || !IsRuleFile(normalized))
                    return "manifest.json lists an invalid rule path: " + file.RelativePath;
                if (!IsSha256Hex(file.Sha256))
                    return "manifest.json has an invalid SHA-256 for: " + normalized;
                if (expected.ContainsKey(normalized))
                    return "manifest.json lists a file twice: " + normalized;
                expected[normalized] = file.Sha256.Trim().ToLowerInvariant();
            }
            foreach (string relative in presentRules)
                if (!expected.ContainsKey(relative))
                    return "Rule file is present but not listed (with a hash) in manifest.json: " +
                           relative + ". Nothing was installed.";
            foreach (KeyValuePair<string, string> pair in expected)
            {
                string full = SafeCombine(packRoot, pair.Key);
                if (full == null || !File.Exists(full))
                    return "manifest.json lists a missing rule file: " + pair.Key;
                string actual = YaraScannerHelper.ComputeSha256(full);
                if (!string.Equals(actual, pair.Value, StringComparison.OrdinalIgnoreCase))
                    return "SHA-256 mismatch for " + pair.Key +
                           " - the pack is corrupt or tampered with. Nothing was installed." +
                           "\nManifest: " + pair.Value + "\nActual:   " + actual;
            }
            if (string.IsNullOrEmpty(identity.Family))
            {
                identity.Name = name;
                identity.Version = version;
                identity.Id = Slugify(name);
            }
            return null;
        }

        static string ParseManifest(string manifestPath, out string name, out string version,
                                    out List<PackFile> files)
        {
            name = string.Empty; version = string.Empty; files = new List<PackFile>();
            try
            {
                JObject manifest = JObject.Parse(File.ReadAllText(manifestPath, Encoding.UTF8));
                name = ((string)manifest["name"] ?? string.Empty).Trim();
                version = ((string)manifest["version"] ?? string.Empty).Trim();
                if (name.Length == 0 || version.Length == 0)
                    return "manifest.json must contain a non-empty \"name\" and \"version\".";
                JToken filesToken = manifest["files"];
                JArray array = filesToken as JArray;
                if (array != null)
                {
                    foreach (JToken item in array)
                    {
                        JObject obj = item as JObject;
                        if (obj == null) return "manifest.json \"files\" entries must be objects with path + sha256.";
                        files.Add(new PackFile
                        {
                            RelativePath = (string)obj["path"] ?? string.Empty,
                            Sha256 = (string)obj["sha256"] ?? string.Empty
                        });
                    }
                    return null;
                }
                JObject map = filesToken as JObject;
                if (map != null)
                {
                    foreach (JProperty property in map.Properties())
                        files.Add(new PackFile
                        {
                            RelativePath = property.Name,
                            Sha256 = (string)property.Value ?? string.Empty
                        });
                    return null;
                }
                return "manifest.json must contain a \"files\" list with path + sha256 per rule file.";
            }
            catch (JsonException ex)
            {
                return "manifest.json is not valid JSON: " + ex.Message;
            }
            catch (IOException ex)
            {
                return "manifest.json could not be read: " + ex.Message;
            }
            catch (Exception ex)
            {
                return "manifest.json could not be understood (" + ex.GetType().Name + ").";
            }
        }

        static bool IsSha256Hex(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Trim().Length != 64) return false;
            foreach (char c in value.Trim())
            {
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return false;
            }
            return true;
        }

        internal static string Slugify(string name)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in (name ?? string.Empty).ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) sb.Append(c);
                else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
                if (sb.Length >= 48) break;
            }
            string slug = sb.ToString().Trim('-');
            return slug.Length == 0 ? "imported-pack" : slug;
        }

        static List<string> EnabledRulePathsOutside(string excludePackId, string excludeFamily)
        {
            List<string> paths = new List<string>();
            string rulesDir = YaraScannerHelper.RulesDirectory;
            if (!Directory.Exists(rulesDir)) return paths;
            HashSet<string> excludedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (InstalledRulePack pack in ListInstalledPacks())
            {
                if (string.Equals(pack.Id, excludePackId, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(excludeFamily) &&
                     string.Equals(pack.Family, excludeFamily, StringComparison.OrdinalIgnoreCase)))
                    excludedFolders.Add(Path.GetFullPath(pack.Folder));
            }
            foreach (YaraScannerHelper.RuleFile rule in YaraScannerHelper.ListRules())
            {
                string full = Path.GetFullPath(rule.Path);
                bool excluded = false;
                foreach (string folder in excludedFolders)
                    if (full.StartsWith(folder + Path.DirectorySeparatorChar,
                            StringComparison.OrdinalIgnoreCase)) { excluded = true; break; }
                if (excluded) continue;
                paths.Add(full);
            }
            return paths;
        }

        static string InstallPackFolder(string packRoot, PackIdentity identity, List<PackFile> packFiles)
        {
            string packsDir = PacksDirectory;
            string destination = Path.Combine(packsDir, identity.Id);
            string incoming = Path.Combine(packsDir, ".installing-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(packsDir);
                Directory.CreateDirectory(incoming);
                CopyTree(packRoot, incoming, null);
                WritePackMetadata(incoming, identity, packFiles, true);

                string backupError = BackupPackFolder(identity.Id, "before installing " +
                                                      identity.Name + " " + identity.Version);
                if (backupError != null) return backupError;

                if (Directory.Exists(destination)) Directory.Delete(destination, true);
                Directory.Move(incoming, destination);
                return null;
            }
            catch (Exception ex)
            {
                try
                {
                    if (!Directory.Exists(destination))
                    {
                        string backup = NewestPackBackup(identity.Id);
                        if (backup != null) CopyTree(backup, destination, "backup-info.json");
                    }
                }
                catch { }
                return "Installing the rule pack failed (" + ex.GetType().Name + "): " + ex.Message + ".";
            }
            finally { TryDeleteFolder(incoming); }
        }

        static void WritePackMetadata(string folder, PackIdentity identity,
                                      List<PackFile> packFiles, bool enabled)
        {
            JArray files = new JArray();
            foreach (PackFile file in packFiles)
                files.Add(new JObject { ["path"] = file.RelativePath, ["sha256"] = file.Sha256 });
            JObject meta = new JObject
            {
                ["id"] = identity.Id,
                ["name"] = identity.Name,
                ["version"] = identity.Version,
                ["family"] = identity.Family ?? string.Empty,
                ["sourceUrl"] = identity.SourceUrl ?? string.Empty,
                ["license"] = identity.License ?? string.Empty,
                ["zipSha256"] = identity.ZipSha256 ?? string.Empty,
                ["installedUtc"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                ["enabled"] = enabled,
                ["files"] = files
            };
            File.WriteAllText(Path.Combine(folder, "pack.json"),
                meta.ToString(Formatting.Indented), new UTF8Encoding(false));
        }

        static void UpdatePackEnabledFlag(string folder, bool enabled)
        {
            try
            {
                string metaPath = Path.Combine(folder, "pack.json");
                if (!File.Exists(metaPath)) return;
                JObject meta = JObject.Parse(File.ReadAllText(metaPath, Encoding.UTF8));
                meta["enabled"] = enabled;
                File.WriteAllText(metaPath, meta.ToString(Formatting.Indented),
                    new UTF8Encoding(false));
            }
            catch { }
        }

        // ------------------------------------------------------------------ enable / disable

        internal static RulePackResult SetPackEnabled(string packId, bool enabled, string enginePath)
        {
            InstalledRulePack pack = FindPack(packId);
            if (pack == null) return Fail("Rule pack not found: " + packId);
            if (pack.Enabled == enabled)
                return new RulePackResult
                {
                    Success = true, PackId = pack.Id, PackName = pack.Name, PackVersion = pack.Version,
                    RuleCount = pack.RuleFileCount,
                    Message = pack.Name + " is already " + (enabled ? "enabled." : "disabled.")
                };
            try
            {
                if (enabled)
                {
                    if (string.IsNullOrEmpty(enginePath) || !File.Exists(enginePath))
                        return Fail("yara64.exe was not found, so the pack cannot be validated before enabling.");
                    List<string> compileSet = PackRulePaths(pack.Folder, true);
                    compileSet.AddRange(EnabledRulePathsOutside(pack.Id, pack.Family));
                    string diagnostics;
                    if (!YaraScannerHelper.ValidateRules(enginePath, compileSet, out diagnostics))
                        return Fail("Enabling " + pack.Name + " was refused: its rules do not compile " +
                                    "with the enabled rules.\nCompiler output: " + diagnostics);
                    RenamePackRules(pack.Folder, true);
                    UpdatePackEnabledFlag(pack.Folder, true);
                    PackIdentity identity = new PackIdentity { Id = pack.Id, Family = pack.Family };
                    List<string> disabled = DisableFamilySiblings(identity);
                    string message = pack.Name + " " + pack.Version + " enabled (" +
                                     pack.RuleFileCount + " rule file(s)).";
                    if (disabled.Count > 0)
                        message += " Disabled overlapping pack(s): " +
                                   string.Join(", ", disabled.ToArray()) + ".";
                    AppLog.Info("yara", "rulepack enabled id=" + pack.Id);
                    return new RulePackResult
                    {
                        Success = true, PackId = pack.Id, PackName = pack.Name,
                        PackVersion = pack.Version, RuleCount = pack.RuleFileCount, Message = message
                    };
                }
                RenamePackRules(pack.Folder, false);
                UpdatePackEnabledFlag(pack.Folder, false);
                AppLog.Info("yara", "rulepack disabled id=" + pack.Id);
                return new RulePackResult
                {
                    Success = true, PackId = pack.Id, PackName = pack.Name,
                    PackVersion = pack.Version, RuleCount = pack.RuleFileCount,
                    Message = pack.Name + " disabled. Its rule files were renamed to *.disabled, " +
                              "so manual and scheduled scans no longer use them."
                };
            }
            catch (Exception ex)
            {
                return Fail("Changing the pack state failed (" + ex.GetType().Name + "): " + ex.Message);
            }
        }

        static InstalledRulePack FindPack(string packId)
        {
            foreach (InstalledRulePack pack in ListInstalledPacks())
                if (string.Equals(pack.Id, packId, StringComparison.OrdinalIgnoreCase)) return pack;
            return null;
        }

        static List<string> PackRulePaths(string folder, bool includeDisabled)
        {
            List<string> paths = new List<string>();
            if (!Directory.Exists(folder)) return paths;
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                if (IsRuleFile(file) || (includeDisabled && IsDisabledRuleFile(file))) paths.Add(file);
            paths.Sort(StringComparer.OrdinalIgnoreCase);
            return paths;
        }

        static void RenamePackRules(string folder, bool enable)
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
            {
                if (enable && IsDisabledRuleFile(file))
                {
                    string target = file.Substring(0, file.Length - ".disabled".Length);
                    if (!File.Exists(target)) File.Move(file, target);
                }
                else if (!enable && IsRuleFile(file))
                {
                    string target = file + ".disabled";
                    if (!File.Exists(target)) File.Move(file, target);
                }
            }
        }

        static List<string> DisableFamilySiblings(PackIdentity identity)
        {
            List<string> disabled = new List<string>();
            if (string.IsNullOrEmpty(identity.Family)) return disabled;
            foreach (InstalledRulePack pack in ListInstalledPacks())
            {
                if (string.Equals(pack.Id, identity.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(pack.Family, identity.Family, StringComparison.OrdinalIgnoreCase)) continue;
                if (!pack.Enabled) continue;
                try
                {
                    RenamePackRules(pack.Folder, false);
                    UpdatePackEnabledFlag(pack.Folder, false);
                    disabled.Add(pack.Name);
                }
                catch { }
            }
            return disabled;
        }

        // ------------------------------------------------------------------ backup / rollback

        static string PackBackupPrefix(string packId)
        {
            return "pack-" + Slugify(packId) + "-";
        }

        static string BackupPackFolder(string packId, string reason)
        {
            string source = Path.Combine(PacksDirectory, packId);
            if (!Directory.Exists(source)) return null;
            try
            {
                Directory.CreateDirectory(BackupsRoot);
                string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) +
                               "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                string backupDir = Path.Combine(BackupsRoot, PackBackupPrefix(packId) + stamp);
                Directory.CreateDirectory(backupDir);
                CopyTree(source, backupDir);
                JObject info = new JObject
                {
                    ["backedUpUtc"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    ["reason"] = reason ?? string.Empty,
                    ["packId"] = packId
                };
                File.WriteAllText(Path.Combine(backupDir, "backup-info.json"),
                    info.ToString(Formatting.Indented), new UTF8Encoding(false));
                return null;
            }
            catch (Exception ex)
            {
                return "Could not back up the current version of the pack (" + ex.GetType().Name +
                       "), so the new pack was not installed.";
            }
        }

        static List<string> PackBackupsNewestFirst(string packId)
        {
            List<string> folders = new List<string>();
            if (!Directory.Exists(BackupsRoot)) return folders;
            string prefix = PackBackupPrefix(packId);
            foreach (string folder in Directory.GetDirectories(BackupsRoot))
                if (Path.GetFileName(folder).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    folders.Add(folder);
            folders.Sort((a, b) => string.Compare(
                Path.GetFileName(b), Path.GetFileName(a), StringComparison.OrdinalIgnoreCase));
            return folders;
        }

        static string NewestPackBackup(string packId)
        {
            List<string> backups = PackBackupsNewestFirst(packId);
            return backups.Count > 0 ? backups[0] : null;
        }

        internal static bool HasPreviousVersion(string packId)
        {
            return NewestPackBackup(packId) != null;
        }

        internal static RulePackResult RollbackPack(string packId, string enginePath)
        {
            InstalledRulePack pack = FindPack(packId);
            if (pack == null) return Fail("Rule pack not found: " + packId);
            List<string> backups = PackBackupsNewestFirst(packId);
            if (backups.Count == 0)
                return Fail("No previous version of " + pack.Name + " is backed up yet. " +
                            "A backup is created automatically before each pack update.");
            string restoreFrom = backups[0];
            List<string> backupRules = PackRulePaths(restoreFrom, true);
            if (backupRules.Count > 0 && !string.IsNullOrEmpty(enginePath) && File.Exists(enginePath))
            {
                List<string> compileSet = new List<string>(backupRules);
                compileSet.AddRange(EnabledRulePathsOutside(pack.Id, pack.Family));
                string diagnostics;
                if (!YaraScannerHelper.ValidateRules(enginePath, compileSet, out diagnostics))
                    return Fail("The previous version's rules do not compile with the enabled rules, " +
                                "so rollback was refused.\nCompiler output: " + diagnostics);
            }
            string backupError = BackupPackFolder(packId, "before rollback of " + pack.Name);
            if (backupError != null) return Fail(backupError);
            try
            {
                if (Directory.Exists(pack.Folder)) Directory.Delete(pack.Folder, true);
                Directory.CreateDirectory(pack.Folder);
                CopyTree(restoreFrom, pack.Folder, "backup-info.json");
            }
            catch (Exception ex)
            {
                return Fail("Rollback failed (" + ex.GetType().Name + "): " + ex.Message);
            }
            InstalledRulePack restored = ReadPackMetadata(pack.Folder, pack.Id);
            AppLog.Info("yara", "rulepack rollback id=" + pack.Id + " version=" + restored.Version);
            return new RulePackResult
            {
                Success = true, PackId = pack.Id, PackName = restored.Name,
                PackVersion = restored.Version, RuleCount = restored.RuleFileCount,
                Message = "Rolled back " + restored.Name + " to version " + restored.Version +
                          " (" + restored.RuleFileCount + " rule file(s), " +
                          (restored.Enabled ? "enabled" : "disabled") +
                          "). The version you replaced was backed up first, so this can be undone."
            };
        }

        // Legacy whole-rules backup/rollback (pre-Task-C installs
        // replaced rules\ entirely). Kept so existing backups remain
        // restorable; new pack installs never touch manual rules.
        static string BackupCurrentRules(string reason)
        {
            try
            {
                string rulesDir = YaraScannerHelper.RulesDirectory;
                Directory.CreateDirectory(BackupsRoot);
                string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) +
                               "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                string backupDir = Path.Combine(BackupsRoot, stamp);
                Directory.CreateDirectory(backupDir);
                if (Directory.Exists(rulesDir))
                    CopyTree(rulesDir, backupDir);
                JObject info = new JObject
                {
                    ["backedUpUtc"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    ["reason"] = reason ?? string.Empty,
                    ["previousPack"] = CurrentPackDescription()
                };
                File.WriteAllText(Path.Combine(backupDir, "backup-info.json"),
                    info.ToString(Formatting.Indented), new UTF8Encoding(false));
                return null;
            }
            catch (Exception ex)
            {
                return "Could not back up the current rules (" + ex.GetType().Name + ").";
            }
        }

        internal static RulePackResult Rollback(string enginePath)
        {
            string newest = NewestBackupFolder();
            if (newest == null)
                return Fail("No legacy whole-rules backup exists. New packs roll back per pack " +
                            "with Rollback Previous Version.");
            List<string> backupRules = new List<string>();
            foreach (string file in Directory.GetFiles(newest, "*", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (string.Equals(name, "backup-info.json", StringComparison.OrdinalIgnoreCase)) continue;
                if (IsRuleFile(name)) backupRules.Add(file);
            }
            if (backupRules.Count > 0 && !string.IsNullOrEmpty(enginePath) && File.Exists(enginePath))
            {
                string diagnostics;
                if (!YaraScannerHelper.ValidateRules(enginePath, backupRules, out diagnostics))
                    return Fail("The newest backup's rules do not compile, so rollback was refused.\n" +
                                "Compiler output: " + diagnostics);
            }
            string backupError = BackupCurrentRules("before rollback");
            if (backupError != null) return Fail(backupError);
            string error = RestoreNewestBackup(true);
            if (error != null) return Fail(error);
            return new RulePackResult
            {
                Success = true,
                RuleCount = backupRules.Count,
                Message = "Rolled back to the previous rules (" + backupRules.Count +
                          " rule file(s)). " + CurrentPackDescription() +
                          " The rules you replaced were also backed up first."
            };
        }

        static string RestoreNewestBackup(bool skipNewest)
        {
            List<string> backups = BackupFoldersNewestFirst();
            int index = skipNewest ? 1 : 0;
            if (backups.Count <= index) return "No backup folder is available to restore.";
            try
            {
                string rulesDir = YaraScannerHelper.RulesDirectory;
                ClearFolder(rulesDir);
                CopyTree(backups[index], rulesDir, "backup-info.json");
                return null;
            }
            catch (Exception ex)
            {
                return "Restoring the backup failed (" + ex.GetType().Name + "): " + ex.Message;
            }
        }

        static string NewestBackupFolder()
        {
            List<string> backups = BackupFoldersNewestFirst();
            return backups.Count > 0 ? backups[0] : null;
        }

        static List<string> BackupFoldersNewestFirst()
        {
            List<string> folders = new List<string>();
            if (!Directory.Exists(BackupsRoot)) return folders;
            foreach (string folder in Directory.GetDirectories(BackupsRoot))
            {
                if (Path.GetFileName(folder).StartsWith("pack-", StringComparison.OrdinalIgnoreCase))
                    continue;
                folders.Add(folder);
            }
            folders.Sort((a, b) => string.Compare(
                Path.GetFileName(b), Path.GetFileName(a), StringComparison.OrdinalIgnoreCase));
            return folders;
        }

        static void ClearFolder(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                File.Delete(file);
            string[] subdirs = Directory.GetDirectories(folder, "*", SearchOption.AllDirectories);
            Array.Sort(subdirs, (a, b) => b.Length.CompareTo(a.Length));
            foreach (string dir in subdirs)
            {
                try { Directory.Delete(dir, false); } catch { }
            }
        }

        static void CopyTree(string sourceRoot, string destinationRoot)
        {
            CopyTree(sourceRoot, destinationRoot, null);
        }

        static void CopyTree(string sourceRoot, string destinationRoot, string skipFileName)
        {
            string root = Path.GetFullPath(sourceRoot);
            Directory.CreateDirectory(destinationRoot);
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                if (skipFileName != null &&
                    string.Equals(Path.GetFileName(file), skipFileName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(Path.GetDirectoryName(file), root, StringComparison.OrdinalIgnoreCase))
                    continue;
                string relative = file.Substring(root.Length).TrimStart('\\', '/');
                string destination = Path.Combine(destinationRoot, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, false);
            }
        }

        static void TryDeleteFolder(string folder)
        {
            try { if (folder != null && Directory.Exists(folder)) Directory.Delete(folder, true); } catch { }
        }

        static void TryDeleteFile(string path)
        {
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); } catch { }
        }

        static RulePackResult Fail(string message)
        {
            return new RulePackResult { Success = false, Message = message };
        }
    }
}
