using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Optimizer {
    /// <summary>One GitHub Release as the update check sees it.</summary>
    internal sealed class UpdateReleaseInfo {
        internal string TagName;
        internal string Version;          // normalized X.Y.Z or null
        internal string HtmlUrl;          // release notes page
        internal string Body;             // release notes markdown
        internal string ZipAssetName;
        internal string ZipDownloadUrl;
        internal string Sha256SumsDownloadUrl; // null when not published
    }

    /// <summary>Outcome of a user-confirmed update download.</summary>
    internal sealed class UpdateDownloadResult {
        internal string FilePath;
        internal bool HashVerified;       // SHA256SUMS matched
        internal bool HashAvailable;      // a sums entry existed at all
    }

    /// <summary>
    /// P1 auto-update readiness (2026-12-19): opt-in update check
    /// against the documented GitHub REST endpoint
    /// GET https://api.github.com/repos/{owner}/{repo}/releases/latest
    /// (docs.github.com "REST API endpoints for releases": the latest
    /// release is the most recent non-prerelease, non-draft release;
    /// assets carry name + browser_download_url). No token is sent:
    /// published releases are readable without authentication, and
    /// this app must never embed a credential.
    ///
    /// Safety contract: checking only reads metadata. Downloading
    /// happens only after an explicit user click (MainForm), lands
    /// in the user's Downloads folder as a ZIP, is SHA-256 verified
    /// against the release SHA256SUMS.txt asset when one is
    /// published (mismatch deletes the file and fails), and is NEVER
    /// extracted, executed or installed automatically. The old
    /// version.txt + replace-the-running-exe flow is removed.
    /// Pure parsing/comparison lives in UpdateCheckHelper (tested).
    /// </summary>
    internal static class UpdateService {
        internal const string LatestReleaseApiUrl =
            "https://api.github.com/repos/peternguyenxnk/" +
            "AIO_Tools_ITHelpdesk/releases/latest";
        internal const string ReleasesPageUrl =
            "https://github.com/peternguyenxnk/" +
            "AIO_Tools_ITHelpdesk/releases";

        /// <summary>
        /// Current release version X.Y.Z from the assembly version
        /// (1.0.3.0 -> "1.0.3"), matching version.txt and the
        /// published exe name. Program.GetCurrentVersionTostring()
        /// is a legacy "1.2" display value and must NOT be compared
        /// against release tags.
        /// </summary>
        internal static string CurrentVersion()
        {
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            if (v == null) return null;
            return string.Format(CultureInfo.InvariantCulture,
                "{0}.{1}.{2}", v.Major, v.Minor, Math.Max(0, v.Build));
        }

        sealed class GitHubWebClient : WebClient {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                request.Timeout = 30000;
                HttpWebRequest http = request as HttpWebRequest;
                if (http != null) http.ReadWriteTimeout = 120000;
                return request;
            }
        }

        static GitHubWebClient NewClient()
        {
            try { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
            catch { }
            GitHubWebClient client = new GitHubWebClient();
            client.Encoding = Encoding.UTF8;
            // GitHub API requires a User-Agent; Accept is the
            // documented recommended media type. No Authorization.
            client.Headers[HttpRequestHeader.UserAgent] =
                "AIO-Tools-IT-Helpdesk/" + (CurrentVersion() ?? "unknown");
            client.Headers[HttpRequestHeader.Accept] =
                "application/vnd.github+json";
            return client;
        }

        /// <summary>Fetch latest-release metadata. Throws on failure.</summary>
        internal static UpdateReleaseInfo FetchLatestRelease()
        {
            string json;
            using (GitHubWebClient client = NewClient())
            {
                json = client.DownloadString(LatestReleaseApiUrl);
            }

            JObject release = JObject.Parse(json);
            UpdateReleaseInfo info = new UpdateReleaseInfo();
            info.TagName = (string)release["tag_name"];
            info.Version = UpdateCheckHelper.NormalizeVersion(info.TagName);
            info.HtmlUrl = (string)release["html_url"];
            if (string.IsNullOrWhiteSpace(info.HtmlUrl))
                info.HtmlUrl = ReleasesPageUrl;
            info.Body = (string)release["body"] ?? string.Empty;

            List<string> names = new List<string>();
            Dictionary<string, string> urls =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            JArray assets = release["assets"] as JArray;
            if (assets != null)
            {
                foreach (JToken asset in assets)
                {
                    string name = (string)asset["name"];
                    string url = (string)asset["browser_download_url"];
                    if (string.IsNullOrWhiteSpace(name) ||
                        string.IsNullOrWhiteSpace(url))
                        continue;
                    names.Add(name);
                    urls[name] = url;
                    if (UpdateCheckHelper.IsSha256SumsAsset(name))
                        info.Sha256SumsDownloadUrl = url;
                }
            }

            info.ZipAssetName = UpdateCheckHelper.SelectZipAsset(
                names, info.Version);
            if (info.ZipAssetName != null)
                info.ZipDownloadUrl = urls[info.ZipAssetName];

            AppLog.Info("update",
                "Latest release check: tag=" + (info.TagName ?? "(none)") +
                " version=" + (info.Version ?? "(unparseable)") +
                " zip=" + (info.ZipAssetName ?? "(none)") +
                " sha256sums=" +
                (info.Sha256SumsDownloadUrl != null ? "yes" : "no") + ".");
            return info;
        }

        /// <summary>
        /// Download the release ZIP to the user's Downloads folder
        /// (created when missing) and verify SHA-256 when the
        /// release publishes SHA256SUMS.txt. Only call this after an
        /// explicit user confirmation. Never extracts or runs it.
        /// </summary>
        internal static UpdateDownloadResult DownloadZip(
            UpdateReleaseInfo info)
        {
            if (info == null || string.IsNullOrWhiteSpace(info.ZipDownloadUrl) ||
                string.IsNullOrWhiteSpace(info.ZipAssetName))
                throw new InvalidOperationException(
                    "This release has no downloadable AIO_Helpdesk ZIP asset.");

            string downloads = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads");
            Directory.CreateDirectory(downloads);
            string destination = Path.Combine(downloads,
                Path.GetFileName(info.ZipAssetName));
            string temp = destination + ".part";

            try
            {
                using (GitHubWebClient client = NewClient())
                {
                    client.DownloadFile(info.ZipDownloadUrl, temp);
                }

                UpdateDownloadResult result = new UpdateDownloadResult();
                result.FilePath = destination;

                if (!string.IsNullOrWhiteSpace(info.Sha256SumsDownloadUrl))
                {
                    string sumsText;
                    using (GitHubWebClient client = NewClient())
                    {
                        sumsText = client.DownloadString(
                            info.Sha256SumsDownloadUrl);
                    }
                    string expected = UpdateCheckHelper.FindSha256ForFile(
                        sumsText, info.ZipAssetName);
                    result.HashAvailable = expected != null;
                    if (expected != null)
                    {
                        string actual = Sha256Hex(temp);
                        if (!string.Equals(actual, expected,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            AppLog.Error("update",
                                "SHA-256 mismatch for " + info.ZipAssetName +
                                "; downloaded file deleted, nothing installed.");
                            throw new InvalidDataException(
                                "SHA-256 verification failed for " +
                                info.ZipAssetName +
                                ". The download was deleted and nothing " +
                                "was installed. Please try again or " +
                                "download manually from the release page.");
                        }
                        result.HashVerified = true;
                    }
                }

                if (File.Exists(destination)) File.Delete(destination);
                File.Move(temp, destination);
                AppLog.Info("update",
                    "Downloaded " + info.ZipAssetName + " to Downloads" +
                    (result.HashVerified
                        ? " (SHA-256 verified against SHA256SUMS.txt)."
                        : " (no SHA256SUMS entry published; unverified).") +
                    " Not extracted or installed automatically.");
                return result;
            }
            catch
            {
                try { if (File.Exists(temp)) File.Delete(temp); }
                catch { }
                throw;
            }
        }

        static string Sha256Hex(string path)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open,
                       FileAccess.Read, FileShare.Read))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2",
                        CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }
    }
}
