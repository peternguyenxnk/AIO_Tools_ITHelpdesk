using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Optimizer {
    /// <summary>
    /// Safe Browser Quick Inspection (Security / Browser).
    /// Hard safety boundary: saved passwords are never extracted,
    /// restored, listed or queried; cookie values and session tokens
    /// are never selected, displayed, exported or logged. Cookie work
    /// uses metadata only (host, expiry, Secure/HttpOnly/persistent
    /// flags and counts). History/download inspection reads URL,
    /// title, visit/download metadata from a temporary copy of the
    /// browser database, opened read-only through the Windows system
    /// SQLite library (winsqlite3.dll). Selective cookie deletion and
    /// bookmark merge are the only writes: both require the browser
    /// to be closed, create a timestamped backup first, and are
    /// confirmed by the panel before calling here.
    /// </summary>
    internal sealed class BrowserProfileRef {
        public string Browser = string.Empty;   // Chrome / Edge / Firefox
        public string Profile = string.Empty;   // folder name
        public string ProfilePath = string.Empty;
        public bool IsFirefox;
        public string ProcessName = string.Empty;
        public string Key { get { return Browser + "|" + ProfilePath; } }
        public string Display { get { return Browser + " / " + Profile; } }
    }

    internal sealed class BrowserDomainStat {
        public string Domain = string.Empty;
        public int Visits;
        public int Urls;
        public DateTime LastVisitLocal;
        public bool HasLastVisit;
    }

    internal sealed class BrowserDownloadStat {
        public string FileName = string.Empty;
        public string SourceDomain = string.Empty;
        public long Bytes = -1;
        public DateTime StartedLocal;
        public bool HasStarted;
        public string State = string.Empty;
    }

    internal sealed class CookieHostStat {
        public string Host = string.Empty;
        public int Count;
        public int SecureCount;
        public int HttpOnlyCount;
        public int PersistentCount;
        public int ExpiredCount;
        public DateTime EarliestExpiryLocal;
        public DateTime LatestExpiryLocal;
        public bool HasExpiry;
        public bool ThirdPartyLike;
    }

    internal sealed class BrowserInspectionResult {
        public BrowserProfileRef Profile;
        public int HistoryUrls;
        public int HistoryVisits;
        public readonly List<BrowserDomainStat> TopDomains =
            new List<BrowserDomainStat>();
        public readonly List<BrowserDownloadStat> Downloads =
            new List<BrowserDownloadStat>();
        public int ExtensionCount = -1;
        public string StartupSummary = string.Empty;
        public string SearchSummary = string.Empty;
        public readonly List<string> HijackFindings = new List<string>();
        public readonly List<CookieHostStat> CookieHosts =
            new List<CookieHostStat>();
        public int CookieTotal;
        public int CookieThirdPartyLike;
        public int CookieExpired;
        public readonly List<string> Notes = new List<string>();
    }

    internal sealed class UrlVerdict {
        public string Url = string.Empty;
        public string Domain = string.Empty;
        public int Score; // 0 clean .. 100 high attention (heuristic)
        public string Level = "LOW"; // LOW / REVIEW / HIGH-ATTENTION / BLOCKED / ALLOWED
        public readonly List<string> Reasons = new List<string>();
    }

    internal sealed class UrlPolicy {
        public readonly List<string> Allow = new List<string>();
        public readonly List<string> Block = new List<string>();
    }

    internal sealed class BookmarkItem {
        public string Title = string.Empty;
        public string Url = string.Empty;
        public string Folder = string.Empty;
    }

    internal sealed class BookmarkImportPreview {
        public int Total;
        public int NewCount;
        public int DuplicateCount;
        public int UnsafeCount;
        public readonly List<BookmarkItem> NewItems =
            new List<BookmarkItem>();
        public readonly List<string> Notes = new List<string>();
    }

    internal static class BrowserQuickInspectionHelper {
        const int MaxProfiles = 30;
        const int MaxHistoryRows = 20000;
        const int MaxCookieHosts = 500;
        const long MaxDbBytes = 256L * 1024 * 1024;
        const long MaxJsonBytes = 16L * 1024 * 1024;

        static readonly string[] ShortlinkHosts = {
            "bit.ly", "tinyurl.com", "t.co", "goo.gl", "ow.ly",
            "is.gd", "buff.ly", "rebrand.ly", "cutt.ly", "shorturl.at",
            "rb.gy", "s.id", "lnkd.in", "dlvr.it", "ift.tt"
        };
        static readonly string[] SuspiciousTlds = {
            ".zip", ".mov", ".top", ".xyz", ".click", ".loan",
            ".work", ".gq", ".tk", ".ml", ".cf", ".ga"
        };
        static readonly string[] BrandWords = {
            "paypal", "microsoft", "apple", "google", "amazon",
            "facebook", "netflix", "bank", "vietcombank", "techcombank",
            "mbbank", "bidv", "agribank", "zalo", "shopee", "lazada"
        };

        // ---------- profile discovery ----------

        public static List<BrowserProfileRef> FindProfiles()
        {
            List<BrowserProfileRef> list = new List<BrowserProfileRef>();
            string local = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData);
            AddChromiumProfiles(list, "Chrome", "chrome",
                Path.Combine(local, @"Google\Chrome\User Data"));
            AddChromiumProfiles(list, "Edge", "msedge",
                Path.Combine(local, @"Microsoft\Edge\User Data"));
            AddFirefoxProfiles(list,
                Path.Combine(roaming, @"Mozilla\Firefox\Profiles"));
            string packages = Path.Combine(local, "Packages");
            foreach (string pkg in SafeDirs(packages, "Mozilla.Firefox*"))
                AddFirefoxProfiles(list, Path.Combine(pkg,
                    @"LocalCache\Roaming\Mozilla\Firefox\Profiles"));
            if (list.Count > MaxProfiles)
                list.RemoveRange(MaxProfiles, list.Count - MaxProfiles);
            return list;
        }

        static void AddChromiumProfiles(List<BrowserProfileRef> list,
            string browser, string process, string root)
        {
            if (!Directory.Exists(root)) return;
            foreach (string dir in SafeDirs(root, "*"))
            {
                string name = Path.GetFileName(dir);
                if (name != "Default" &&
                    !name.StartsWith("Profile ", StringComparison.Ordinal))
                    continue;
                if (!File.Exists(Path.Combine(dir, "Preferences")) &&
                    !File.Exists(Path.Combine(dir, "History")))
                    continue;
                list.Add(new BrowserProfileRef {
                    Browser = browser, Profile = name,
                    ProfilePath = dir, IsFirefox = false,
                    ProcessName = process });
            }
        }

        static void AddFirefoxProfiles(List<BrowserProfileRef> list,
            string root)
        {
            if (!Directory.Exists(root)) return;
            foreach (string dir in SafeDirs(root, "*"))
            {
                if (!File.Exists(Path.Combine(dir, "places.sqlite")) &&
                    !File.Exists(Path.Combine(dir, "prefs.js")))
                    continue;
                list.Add(new BrowserProfileRef {
                    Browser = "Firefox",
                    Profile = Path.GetFileName(dir),
                    ProfilePath = dir, IsFirefox = true,
                    ProcessName = "firefox" });
            }
        }

        static string[] SafeDirs(string root, string pattern)
        {
            try
            {
                if (!Directory.Exists(root)) return new string[0];
                return Directory.GetDirectories(root, pattern);
            }
            catch { return new string[0]; }
        }

        public static bool IsBrowserRunning(BrowserProfileRef profile)
        {
            if (profile == null) return false;
            try
            {
                return Process.GetProcessesByName(
                    profile.ProcessName).Length > 0;
            }
            catch { return false; }
        }

        // ---------- inspection ----------

        public static BrowserInspectionResult Inspect(
            BrowserProfileRef profile)
        {
            BrowserInspectionResult r = new BrowserInspectionResult {
                Profile = profile };
            if (profile == null) return r;
            try
            {
                if (profile.IsFirefox) InspectFirefox(r);
                else InspectChromium(r);
            }
            catch (Exception ex)
            {
                r.Notes.Add("Inspection failed: " + ex.GetType().Name +
                    ": " + ex.Message);
            }
            // Third-party-like: cookie registrable domain never seen
            // in history domains. Heuristic label, never a verdict.
            HashSet<string> historyDomains =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BrowserDomainStat d in r.TopDomains)
                historyDomains.Add(RegistrableDomain(d.Domain));
            foreach (CookieHostStat c in r.CookieHosts)
            {
                c.ThirdPartyLike = historyDomains.Count > 0 &&
                    !historyDomains.Contains(
                        RegistrableDomain(c.Host.TrimStart('.')));
                if (c.ThirdPartyLike) r.CookieThirdPartyLike += c.Count;
            }
            r.CookieHosts.Sort((a, b) => b.Count.CompareTo(a.Count));
            if (r.CookieHosts.Count > MaxCookieHosts)
                r.CookieHosts.RemoveRange(MaxCookieHosts,
                    r.CookieHosts.Count - MaxCookieHosts);
            return r;
        }

        static void InspectChromium(BrowserInspectionResult r)
        {
            string dir = r.Profile.ProfilePath;
            string history = Path.Combine(dir, "History");
            QueryDbCopy(history, db =>
            {
                foreach (object[] row in Query(db,
                    "SELECT url, visit_count, last_visit_time FROM urls " +
                    "ORDER BY last_visit_time DESC LIMIT " + MaxHistoryRows))
                {
                    string url = Str(row, 0);
                    int visits = Int(row, 1);
                    r.HistoryUrls++;
                    r.HistoryVisits += visits;
                    AddDomain(r, DomainOf(url), visits,
                        ChromeTime(Long(row, 2)));
                }
                try
                {
                    foreach (object[] row in Query(db,
                        "SELECT target_path, total_bytes, start_time, state " +
                        "FROM downloads ORDER BY start_time DESC LIMIT 50"))
                    {
                        r.Downloads.Add(new BrowserDownloadStat {
                            FileName = Path.GetFileName(Str(row, 0)),
                            Bytes = Long(row, 1),
                            StartedLocal = ChromeTime(Long(row, 2)),
                            HasStarted = Long(row, 2) > 0,
                            State = DownloadState(Int(row, 3)) });
                    }
                }
                catch { r.Notes.Add("Downloads table not readable."); }
                try
                {
                    Dictionary<long, string> chains =
                        new Dictionary<long, string>();
                    foreach (object[] row in Query(db,
                        "SELECT id, url FROM downloads_url_chains"))
                        chains[Long(row, 0)] = Str(row, 1);
                    // Source domains only; full URLs stay out of the UI.
                    int i = 0;
                    foreach (object[] row in Query(db,
                        "SELECT id FROM downloads ORDER BY start_time DESC LIMIT 50"))
                    {
                        string u;
                        if (i < r.Downloads.Count &&
                            chains.TryGetValue(Long(row, 0), out u))
                            r.Downloads[i].SourceDomain = DomainOf(u);
                        i++;
                    }
                }
                catch { }
            }, r.Notes, "History");

            string cookies = Path.Combine(dir, @"Network\Cookies");
            if (!File.Exists(cookies))
                cookies = Path.Combine(dir, "Cookies");
            QueryDbCopy(cookies, db =>
            {
                // Metadata columns only. Cookie values and names
                // are deliberately never selected.
                foreach (object[] row in Query(db,
                    "SELECT host_key, expires_utc, is_secure, " +
                    "is_httponly, has_expires FROM cookies"))
                {
                    AddCookie(r, Str(row, 0), ChromeTime(Long(row, 1)),
                        Long(row, 1) > 0, Int(row, 2) != 0,
                        Int(row, 3) != 0, Int(row, 4) != 0);
                }
            }, r.Notes, "Cookies");

            r.ExtensionCount = CountChromiumExtensions(dir);
            ReadChromiumStartupSearch(r, dir);
        }

        static void InspectFirefox(BrowserInspectionResult r)
        {
            string dir = r.Profile.ProfilePath;
            QueryDbCopy(Path.Combine(dir, "places.sqlite"), db =>
            {
                foreach (object[] row in Query(db,
                    "SELECT url, visit_count, last_visit_date " +
                    "FROM moz_places WHERE visit_count > 0 " +
                    "ORDER BY last_visit_date DESC LIMIT " + MaxHistoryRows))
                {
                    string url = Str(row, 0);
                    int visits = Int(row, 1);
                    r.HistoryUrls++;
                    r.HistoryVisits += visits;
                    DateTime last = Long(row, 2) > 0
                        ? DateTimeOffset.FromUnixTimeMilliseconds(
                            Long(row, 2) / 1000).LocalDateTime
                        : DateTime.MinValue;
                    AddDomain(r, DomainOf(url), visits, last);
                }
            }, r.Notes, "Places");
            QueryDbCopy(Path.Combine(dir, "cookies.sqlite"), db =>
            {
                // Metadata columns only; value / name never selected.
                foreach (object[] row in Query(db,
                    "SELECT host, expiry, isSecure, isHttpOnly " +
                    "FROM moz_cookies"))
                {
                    long expiry = Long(row, 1);
                    AddCookie(r, Str(row, 0),
                        expiry > 0 ? DateTimeOffset
                            .FromUnixTimeSeconds(expiry).LocalDateTime
                            : DateTime.MinValue,
                        expiry > 0, Int(row, 2) != 0,
                        Int(row, 3) != 0, expiry > 0);
                }
            }, r.Notes, "Cookies");
            r.ExtensionCount = CountFirefoxExtensions(dir);
            ReadFirefoxStartupSearch(r, dir);
            r.Notes.Add("Firefox downloads are shown from history " +
                "domains; the download list itself is not parsed.");
        }

        static void AddDomain(BrowserInspectionResult r, string domain,
            int visits, DateTime last)
        {
            if (string.IsNullOrEmpty(domain)) return;
            BrowserDomainStat stat = r.TopDomains.Find(d =>
                string.Equals(d.Domain, domain,
                    StringComparison.OrdinalIgnoreCase));
            if (stat == null)
            {
                if (r.TopDomains.Count >= 2000) return;
                stat = new BrowserDomainStat { Domain = domain };
                r.TopDomains.Add(stat);
            }
            stat.Urls++;
            stat.Visits += visits;
            if (last > DateTime.MinValue &&
                (!stat.HasLastVisit || last > stat.LastVisitLocal))
            {
                stat.LastVisitLocal = last;
                stat.HasLastVisit = true;
            }
        }

        static void AddCookie(BrowserInspectionResult r, string host,
            DateTime expiry, bool hasExpiry, bool secure, bool httpOnly,
            bool persistent)
        {
            if (string.IsNullOrEmpty(host)) return;
            r.CookieTotal++;
            CookieHostStat stat = r.CookieHosts.Find(c =>
                string.Equals(c.Host, host,
                    StringComparison.OrdinalIgnoreCase));
            if (stat == null)
            {
                stat = new CookieHostStat { Host = host };
                r.CookieHosts.Add(stat);
            }
            stat.Count++;
            if (secure) stat.SecureCount++;
            if (httpOnly) stat.HttpOnlyCount++;
            if (persistent) stat.PersistentCount++;
            if (hasExpiry && expiry > DateTime.MinValue)
            {
                if (!stat.HasExpiry || expiry < stat.EarliestExpiryLocal)
                    stat.EarliestExpiryLocal = expiry;
                if (!stat.HasExpiry || expiry > stat.LatestExpiryLocal)
                    stat.LatestExpiryLocal = expiry;
                stat.HasExpiry = true;
                if (expiry < DateTime.Now)
                {
                    stat.ExpiredCount++;
                    r.CookieExpired++;
                }
            }
        }

        static int CountChromiumExtensions(string profileDir)
        {
            string root = Path.Combine(profileDir, "Extensions");
            if (!Directory.Exists(root)) return 0;
            int count = 0;
            foreach (string id in SafeDirs(root, "*"))
                if (SafeDirs(id, "*").Length > 0) count++;
            return count;
        }

        static int CountFirefoxExtensions(string profileDir)
        {
            JObject root = ReadJson(Path.Combine(profileDir,
                "extensions.json"));
            JArray addons = root == null ? null : root["addons"] as JArray;
            return addons == null ? -1 : addons.Count;
        }

        static void ReadChromiumStartupSearch(
            BrowserInspectionResult r, string dir)
        {
            JObject prefs = ReadJson(Path.Combine(dir, "Preferences"));
            if (prefs == null)
            {
                r.Notes.Add("Preferences not readable.");
                return;
            }
            JObject session = prefs["session"] as JObject;
            int restore = session == null ? -1 :
                (int?)session["restore_on_startup"] ?? -1;
            List<string> startupUrls = new List<string>();
            JArray urls = session == null ? null :
                session["startup_urls"] as JArray;
            if (urls != null)
                foreach (JToken t in urls) startupUrls.Add((string)t);
            string homepage = (string)prefs["homepage"] ?? string.Empty;
            r.StartupSummary = "restore_on_startup=" +
                (restore < 0 ? "default" : restore.ToString(
                    CultureInfo.InvariantCulture)) +
                (startupUrls.Count > 0
                    ? "; startup: " + string.Join(", ",
                        startupUrls.ToArray()) : string.Empty) +
                (homepage.Length > 0 ? "; homepage: " + homepage
                    : string.Empty);
            foreach (string u in startupUrls) CheckHijackUrl(r, u,
                "Startup page");
            if (homepage.Length > 0) CheckHijackUrl(r, homepage,
                "Homepage");

            JObject provider = prefs["default_search_provider"] as JObject;
            string name = provider == null ? string.Empty :
                (string)provider["name"] ?? string.Empty;
            string searchUrl = provider == null ? string.Empty :
                (string)provider["search_url"] ?? string.Empty;
            r.SearchSummary = name.Length > 0
                ? name + (searchUrl.Length > 0
                    ? " (" + DomainOf(searchUrl) + ")" : string.Empty)
                : "default";
            if (searchUrl.Length > 0) CheckHijackUrl(r, searchUrl,
                "Search provider");
            if (name.Length > 0 && !IsKnownSearchName(name))
                r.HijackFindings.Add("Unusual default search provider: " +
                    name + " - confirm the user chose it.");
        }

        static void ReadFirefoxStartupSearch(
            BrowserInspectionResult r, string dir)
        {
            string prefsPath = Path.Combine(dir, "prefs.js");
            Dictionary<string, string> prefs =
                new Dictionary<string, string>(
                    StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(prefsPath))
                    foreach (string line in File.ReadAllLines(prefsPath))
                    {
                        Match m = Regex.Match(line,
                            "^user_pref\\(\"([^\"]+)\",\\s*\"([^\"]*)\"\\)");
                        if (m.Success) prefs[m.Groups[1].Value] =
                            m.Groups[2].Value;
                    }
            }
            catch { r.Notes.Add("prefs.js not readable."); }
            string homepage = Get(prefs, "browser.startup.homepage");
            string newTab = Get(prefs, "browser.newtab.url");
            r.StartupSummary = homepage.Length > 0
                ? "homepage: " + homepage : "default homepage";
            if (newTab.Length > 0)
                r.StartupSummary += "; new tab: " + newTab;
            if (homepage.Length > 0) CheckHijackUrl(r, homepage,
                "Homepage");
            if (newTab.Length > 0) CheckHijackUrl(r, newTab,
                "New tab page");
            string engine = Get(prefs, "browser.search.defaultenginename");
            string keyword = Get(prefs, "keyword.URL");
            r.SearchSummary = engine.Length > 0 ? engine : "default";
            if (keyword.Length > 0)
            {
                r.SearchSummary += " (" + DomainOf(keyword) + ")";
                CheckHijackUrl(r, keyword, "Search provider");
            }
            if (engine.Length > 0 && !IsKnownSearchName(engine))
                r.HijackFindings.Add("Unusual default search engine: " +
                    engine + " - confirm the user chose it.");
        }

        static string Get(Dictionary<string, string> map, string key)
        {
            string value;
            return map.TryGetValue(key, out value) ? value : string.Empty;
        }

        static bool IsKnownSearchName(string name)
        {
            string n = name.ToLowerInvariant();
            foreach (string known in new[] { "google", "bing",
                "duckduckgo", "yahoo", "ecosia", "brave", "startpage",
                "coccoc", "cốc cốc", "yandex", "baidu" })
                if (n.Contains(known)) return true;
            return false;
        }

        static void CheckHijackUrl(BrowserInspectionResult r,
            string url, string what)
        {
            UrlVerdict verdict = EvaluateUrl(url, null);
            if (verdict.Score >= 30)
                r.HijackFindings.Add(what + " needs review: " + url +
                    " (" + string.Join("; ",
                        verdict.Reasons.ToArray()) + ")");
        }

        // ---------- URL heuristics + policy ----------

        public static UrlVerdict EvaluateUrl(string url, UrlPolicy policy)
        {
            UrlVerdict v = new UrlVerdict { Url = url ?? string.Empty };
            Uri uri;
            if (!Uri.TryCreate(v.Url, UriKind.Absolute, out uri) ||
                (uri.Scheme != "http" && uri.Scheme != "https"))
            {
                v.Score = 80;
                v.Level = "HIGH-ATTENTION";
                v.Reasons.Add("Not a valid http/https URL");
                return v;
            }
            v.Domain = uri.Host.ToLowerInvariant();
            if (policy != null)
            {
                if (PolicyMatches(policy.Block, v.Domain))
                {
                    v.Score = 100;
                    v.Level = "BLOCKED";
                    v.Reasons.Add("Domain is on the local block list");
                    return v;
                }
                if (PolicyMatches(policy.Allow, v.Domain))
                {
                    v.Score = 0;
                    v.Level = "ALLOWED";
                    v.Reasons.Add("Domain is on the local allow list");
                    return v;
                }
            }
            if (uri.Scheme != "https")
            {
                v.Score += 30;
                v.Reasons.Add("Plain HTTP, not HTTPS");
            }
            System.Net.IPAddress ip;
            if (System.Net.IPAddress.TryParse(uri.Host, out ip))
            {
                v.Score += 35;
                v.Reasons.Add("IP address instead of a domain name");
            }
            if (uri.Host.Contains("xn--"))
            {
                v.Score += 25;
                v.Reasons.Add("Punycode domain (possible look-alike)");
            }
            foreach (string shortHost in ShortlinkHosts)
                if (v.Domain == shortHost ||
                    v.Domain.EndsWith("." + shortHost,
                        StringComparison.Ordinal))
                {
                    v.Score += 30;
                    v.Reasons.Add("URL shortener hides the real target");
                    break;
                }
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                v.Score += 40;
                v.Reasons.Add("Contains @ user-info trick");
            }
            string[] labels = v.Domain.Split('.');
            if (labels.Length >= 5)
            {
                v.Score += 15;
                v.Reasons.Add("Many subdomains");
            }
            foreach (string tld in SuspiciousTlds)
                if (v.Domain.EndsWith(tld, StringComparison.Ordinal))
                {
                    v.Score += 20;
                    v.Reasons.Add("High-abuse top-level domain " + tld);
                    break;
                }
            string registrable = RegistrableDomain(v.Domain);
            foreach (string brand in BrandWords)
                if (v.Domain.Contains(brand) &&
                    !registrable.StartsWith(brand + ".",
                        StringComparison.Ordinal))
                {
                    v.Score += 40;
                    v.Reasons.Add("Brand name '" + brand +
                        "' inside a different domain");
                    break;
                }
            if (v.Url.Length > 180)
            {
                v.Score += 10;
                v.Reasons.Add("Very long URL");
            }
            if (uri.Port != 80 && uri.Port != 443 && !uri.IsDefaultPort)
            {
                v.Score += 15;
                v.Reasons.Add("Non-standard port " + uri.Port);
            }
            if (v.Score > 100) v.Score = 100;
            v.Level = v.Score >= 60 ? "HIGH-ATTENTION"
                : v.Score >= 30 ? "REVIEW" : "LOW";
            if (v.Reasons.Count == 0)
                v.Reasons.Add("HTTPS domain with no heuristic flags " +
                    "(not a safety guarantee)");
            return v;
        }

        static bool PolicyMatches(List<string> domains, string host)
        {
            foreach (string d in domains)
            {
                string domain = NormalizeDomain(d);
                if (domain.Length == 0) continue;
                if (host == domain || host.EndsWith("." + domain,
                    StringComparison.Ordinal)) return true;
            }
            return false;
        }

        public static string NormalizeDomain(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            string s = input.Trim().ToLowerInvariant();
            Uri uri;
            if (Uri.TryCreate(s, UriKind.Absolute, out uri) &&
                uri.Host.Length > 0) s = uri.Host;
            else
            {
                s = s.TrimStart('.');
                int slash = s.IndexOf('/');
                if (slash >= 0) s = s.Substring(0, slash);
            }
            s = s.TrimEnd('.');
            if (s.StartsWith("www.", StringComparison.Ordinal))
                s = s.Substring(4);
            return Regex.IsMatch(s, "^[a-z0-9.-]+\\.[a-z]{2,}$")
                ? s : string.Empty;
        }

        public static string DomainOf(string url)
        {
            Uri uri;
            return Uri.TryCreate(url ?? string.Empty,
                UriKind.Absolute, out uri)
                ? uri.Host.ToLowerInvariant() : string.Empty;
        }

        public static string RegistrableDomain(string host)
        {
            if (string.IsNullOrEmpty(host)) return string.Empty;
            string[] labels = host.TrimStart('.')
                .ToLowerInvariant().Split('.');
            if (labels.Length <= 2) return string.Join(".", labels);
            // Common two-part public suffixes seen in VN/CN support.
            string lastTwo = labels[labels.Length - 2] + "." +
                labels[labels.Length - 1];
            foreach (string suffix in new[] { "com.vn", "net.vn",
                "org.vn", "edu.vn", "gov.vn", "com.cn", "net.cn",
                "org.cn", "co.uk", "com.au", "co.jp" })
                if (lastTwo == suffix)
                    return labels[labels.Length - 3] + "." + lastTwo;
            return lastTwo;
        }

        static string PolicyPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData),
                @"AIO_Helpdesk");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "browser-url-policy.json");
        }

        public static UrlPolicy LoadPolicy()
        {
            UrlPolicy policy = new UrlPolicy();
            try
            {
                string path = PolicyPath();
                if (!File.Exists(path)) return policy;
                JObject root = JObject.Parse(File.ReadAllText(path));
                ReadPolicyList(root["allow"] as JArray, policy.Allow);
                ReadPolicyList(root["block"] as JArray, policy.Block);
            }
            catch { }
            return policy;
        }

        static void ReadPolicyList(JArray array, List<string> target)
        {
            if (array == null) return;
            foreach (JToken t in array)
            {
                string domain = NormalizeDomain((string)t);
                if (domain.Length > 0 && !target.Contains(domain))
                    target.Add(domain);
            }
        }

        public static void SavePolicy(UrlPolicy policy)
        {
            JObject root = new JObject {
                ["allow"] = new JArray(policy.Allow.ToArray()),
                ["block"] = new JArray(policy.Block.ToArray())
            };
            File.WriteAllText(PolicyPath(),
                root.ToString(Newtonsoft.Json.Formatting.Indented),
                new UTF8Encoding(false));
        }

        // ---------- bookmarks ----------

        public static List<BookmarkItem> ReadBookmarks(
            BrowserProfileRef profile)
        {
            List<BookmarkItem> items = new List<BookmarkItem>();
            if (profile == null) return items;
            if (profile.IsFirefox)
            {
                QueryDbCopy(Path.Combine(profile.ProfilePath,
                    "places.sqlite"), db =>
                {
                    foreach (object[] row in Query(db,
                        "SELECT b.title, p.url FROM moz_bookmarks b " +
                        "JOIN moz_places p ON p.id = b.fk " +
                        "WHERE b.type = 1 AND p.url LIKE 'http%'"))
                        items.Add(new BookmarkItem {
                            Title = Str(row, 0), Url = Str(row, 1),
                            Folder = "Firefox" });
                }, new List<string>(), "Bookmarks");
                return items;
            }
            JObject root = ReadJson(Path.Combine(profile.ProfilePath,
                "Bookmarks"));
            JObject roots = root == null ? null : root["roots"] as JObject;
            if (roots != null)
                foreach (JProperty prop in roots.Properties())
                    WalkBookmarks(prop.Value as JObject, prop.Name, items);
            return items;
        }

        static void WalkBookmarks(JObject node, string folder,
            List<BookmarkItem> items)
        {
            if (node == null) return;
            string type = (string)node["type"] ?? string.Empty;
            string name = (string)node["name"] ?? string.Empty;
            if (type == "url")
            {
                items.Add(new BookmarkItem {
                    Title = name,
                    Url = (string)node["url"] ?? string.Empty,
                    Folder = folder });
                return;
            }
            JArray children = node["children"] as JArray;
            if (children == null) return;
            string next = name.Length > 0 && folder != name
                ? folder + "/" + name : folder;
            foreach (JToken child in children)
                WalkBookmarks(child as JObject, next, items);
        }

        public static string ExportBookmarksHtml(
            List<BookmarkItem> items)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE NETSCAPE-Bookmark-file-1>");
            sb.AppendLine("<META HTTP-EQUIV=\"Content-Type\" " +
                "CONTENT=\"text/html; charset=UTF-8\">");
            sb.AppendLine("<TITLE>Bookmarks</TITLE>");
            sb.AppendLine("<H1>Bookmarks</H1>");
            sb.AppendLine("<DL><p>");
            foreach (BookmarkItem item in items)
            {
                if (!IsSafeBookmarkUrl(item.Url)) continue;
                sb.AppendLine("    <DT><A HREF=\"" +
                    EscapeHtml(item.Url) + "\">" +
                    EscapeHtml(item.Title.Length > 0
                        ? item.Title : item.Url) + "</A>");
            }
            sb.AppendLine("</DL><p>");
            return sb.ToString();
        }

        public static List<BookmarkItem> ParseBookmarkFile(string path)
        {
            List<BookmarkItem> items = new List<BookmarkItem>();
            string text = File.ReadAllText(path);
            if (text.TrimStart().StartsWith("{", StringComparison.Ordinal))
            {
                JObject root = JObject.Parse(text);
                JObject roots = root["roots"] as JObject;
                if (roots != null)
                    foreach (JProperty prop in roots.Properties())
                        WalkBookmarks(prop.Value as JObject,
                            prop.Name, items);
                return items;
            }
            foreach (Match m in Regex.Matches(text,
                "<A\\s+[^>]*HREF=\"([^\"]+)\"[^>]*>(.*?)</A>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                items.Add(new BookmarkItem {
                    Url = System.Net.WebUtility.HtmlDecode(
                        m.Groups[1].Value),
                    Title = System.Net.WebUtility.HtmlDecode(
                        Regex.Replace(m.Groups[2].Value, "<[^>]+>", ""))
                        .Trim(),
                    Folder = "Imported" });
            }
            return items;
        }

        public static BookmarkImportPreview PreviewBookmarkImport(
            BrowserProfileRef profile, List<BookmarkItem> incoming)
        {
            BookmarkImportPreview preview = new BookmarkImportPreview();
            HashSet<string> existing = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (BookmarkItem item in ReadBookmarks(profile))
                existing.Add(item.Url.Trim());
            foreach (BookmarkItem item in incoming)
            {
                preview.Total++;
                if (!IsSafeBookmarkUrl(item.Url))
                {
                    preview.UnsafeCount++;
                    continue;
                }
                if (existing.Contains(item.Url.Trim()))
                {
                    preview.DuplicateCount++;
                    continue;
                }
                existing.Add(item.Url.Trim());
                preview.NewItems.Add(item);
                preview.NewCount++;
            }
            return preview;
        }

        static bool IsSafeBookmarkUrl(string url)
        {
            Uri uri;
            return Uri.TryCreate(url ?? string.Empty,
                UriKind.Absolute, out uri) &&
                (uri.Scheme == "http" || uri.Scheme == "https");
        }

        static string EscapeHtml(string s)
        {
            return (s ?? string.Empty).Replace("&", "&amp;")
                .Replace("<", "&lt;").Replace(">", "&gt;")
                .Replace("\"", "&quot;");
        }

        /// <summary>Merge previewed bookmarks into a Chromium
        /// profile. Browser must be closed; the Bookmarks file is
        /// backed up first. Returns backup path.</summary>
        public static string MergeBookmarks(BrowserProfileRef profile,
            List<BookmarkItem> newItems, out int added)
        {
            added = 0;
            if (profile == null || profile.IsFirefox)
                throw new InvalidOperationException(
                    "Bookmark merge supports Chrome/Edge profiles; " +
                    "for Firefox use the exported HTML in Firefox " +
                    "Library > Import Bookmarks.");
            if (IsBrowserRunning(profile))
                throw new InvalidOperationException(
                    profile.Browser + " is running. Close it first.");
            string path = Path.Combine(profile.ProfilePath, "Bookmarks");
            JObject root = ReadJson(path);
            if (root == null)
                throw new InvalidOperationException(
                    "Bookmarks file not readable.");
            string backup = BackupFile(path, profile);
            JObject roots = root["roots"] as JObject;
            JObject bar = roots == null ? null :
                roots["bookmark_bar"] as JObject;
            if (bar == null)
                throw new InvalidOperationException(
                    "Bookmark bar root not found.");
            JArray children = bar["children"] as JArray;
            if (children == null)
            {
                children = new JArray();
                bar["children"] = children;
            }
            JArray imported = new JArray();
            foreach (BookmarkItem item in newItems)
            {
                if (!IsSafeBookmarkUrl(item.Url)) continue;
                imported.Add(new JObject {
                    ["type"] = "url",
                    ["name"] = item.Title.Length > 0
                        ? item.Title : item.Url,
                    ["url"] = item.Url
                });
                added++;
            }
            children.Add(new JObject {
                ["type"] = "folder",
                ["name"] = "Imported " + DateTime.Now.ToString(
                    "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                ["children"] = imported
            });
            File.WriteAllText(path,
                root.ToString(Newtonsoft.Json.Formatting.None),
                new UTF8Encoding(false));
            return backup;
        }

        // ---------- selective cookie deletion ----------

        /// <summary>Delete cookies for one exact host_key/host.
        /// Browser must be closed; database backed up first; cookie
        /// values are never read. Returns deleted row count.</summary>
        public static int DeleteCookiesForHost(
            BrowserProfileRef profile, string host,
            out string backupPath)
        {
            backupPath = string.Empty;
            if (profile == null || string.IsNullOrEmpty(host))
                throw new ArgumentException("Profile and host required.");
            if (IsBrowserRunning(profile))
                throw new InvalidOperationException(
                    profile.Browser + " is running. Close it first so " +
                    "the cookie database is not locked or rewritten.");
            string dbPath = CookieDbPath(profile);
            if (!File.Exists(dbPath))
                throw new FileNotFoundException(
                    "Cookie database not found.", dbPath);
            backupPath = BackupFile(dbPath, profile);
            string sql = profile.IsFirefox
                ? "DELETE FROM moz_cookies WHERE host = ?1"
                : "DELETE FROM cookies WHERE host_key = ?1";
            using (SqliteDb db = SqliteDb.Open(dbPath, false))
            {
                db.ExecuteWithText(sql, host);
                return db.Changes();
            }
        }

        static string CookieDbPath(BrowserProfileRef profile)
        {
            if (profile.IsFirefox)
                return Path.Combine(profile.ProfilePath, "cookies.sqlite");
            string network = Path.Combine(profile.ProfilePath,
                @"Network\Cookies");
            return File.Exists(network) ? network
                : Path.Combine(profile.ProfilePath, "Cookies");
        }

        static string BackupFile(string path, BrowserProfileRef profile)
        {
            string dir = Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData),
                @"AIO_Helpdesk\browser-backups");
            Directory.CreateDirectory(dir);
            string backup = Path.Combine(dir,
                profile.Browser + "-" + profile.Profile + "-" +
                Path.GetFileName(path) + "-" + DateTime.Now.ToString(
                    "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
                ".bak");
            File.Copy(path, backup, false);
            return backup;
        }

        // ---------- helpers ----------

        static JObject ReadJson(string path)
        {
            try
            {
                FileInfo info = new FileInfo(path);
                if (!info.Exists || info.Length > MaxJsonBytes)
                    return null;
                return JObject.Parse(File.ReadAllText(path));
            }
            catch { return null; }
        }

        static DateTime ChromeTime(long microseconds)
        {
            if (microseconds <= 0) return DateTime.MinValue;
            try
            {
                return new DateTime(1601, 1, 1, 0, 0, 0,
                    DateTimeKind.Utc).AddTicks(microseconds * 10)
                    .ToLocalTime();
            }
            catch { return DateTime.MinValue; }
        }

        static string DownloadState(int state)
        {
            switch (state)
            {
                case 1: return "complete";
                case 2: return "cancelled";
                case 3: return "interrupted";
                case 4: return "in progress";
                default: return state.ToString(
                    CultureInfo.InvariantCulture);
            }
        }

        static string Str(object[] row, int i)
        {
            return i < row.Length && row[i] != null
                ? Convert.ToString(row[i], CultureInfo.InvariantCulture)
                : string.Empty;
        }
        static int Int(object[] row, int i)
        {
            return i < row.Length && row[i] != null
                ? Convert.ToInt32(row[i], CultureInfo.InvariantCulture)
                : 0;
        }
        static long Long(object[] row, int i)
        {
            return i < row.Length && row[i] != null
                ? Convert.ToInt64(row[i], CultureInfo.InvariantCulture)
                : 0;
        }

        static void QueryDbCopy(string path, Action<SqliteDb> work,
            List<string> notes, string label)
        {
            if (!File.Exists(path))
            {
                notes.Add(label + " database not found.");
                return;
            }
            FileInfo info = new FileInfo(path);
            if (info.Length > MaxDbBytes)
            {
                notes.Add(label + " database too large to inspect (" +
                    (info.Length / 1048576) + " MB).");
                return;
            }
            string temp = Path.Combine(Path.GetTempPath(),
                "aio-browser-" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                // Copy first: the live profile is never opened, so a
                // running browser cannot be locked or modified.
                File.Copy(path, temp, false);
                foreach (string suffix in new[] { "-wal", "-shm" })
                    if (File.Exists(path + suffix))
                        File.Copy(path + suffix, temp + suffix, false);
                using (SqliteDb db = SqliteDb.Open(temp, true))
                    work(db);
            }
            catch (Exception ex)
            {
                notes.Add(label + " not readable: " +
                    ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                foreach (string suffix in new[] { "", "-wal", "-shm",
                    "-journal" })
                    try { File.Delete(temp + suffix); } catch { }
            }
        }

        static List<object[]> Query(SqliteDb db, string sql)
        {
            return db.Query(sql);
        }

        /// <summary>Minimal winsqlite3 wrapper. Only the fixed
        /// allowlisted queries in this file are ever executed.</summary>
        sealed class SqliteDb : IDisposable {
            IntPtr _db;
            SqliteDb(IntPtr db) { _db = db; }

            public static SqliteDb Open(string path, bool readOnly)
            {
                IntPtr db;
                int flags = readOnly ? 1 : 2; // READONLY / READWRITE
                int rc = sqlite3_open_v2(path, out db, flags, null);
                if (rc != 0)
                {
                    string message = db != IntPtr.Zero
                        ? Marshal.PtrToStringAnsi(sqlite3_errmsg(db))
                        : "sqlite open failed";
                    if (db != IntPtr.Zero) sqlite3_close(db);
                    throw new InvalidOperationException(message);
                }
                return new SqliteDb(db);
            }

            public List<object[]> Query(string sql)
            {
                List<object[]> rows = new List<object[]>();
                IntPtr stmt;
                int rc = sqlite3_prepare_v2(_db, sql, -1, out stmt,
                    IntPtr.Zero);
                if (rc != 0) throw new InvalidOperationException(
                    Marshal.PtrToStringAnsi(sqlite3_errmsg(_db)));
                try
                {
                    int columns = sqlite3_column_count(stmt);
                    while ((rc = sqlite3_step(stmt)) == 100) // ROW
                    {
                        object[] row = new object[columns];
                        for (int i = 0; i < columns; i++)
                        {
                            int type = sqlite3_column_type(stmt, i);
                            if (type == 1)
                                row[i] = sqlite3_column_int64(stmt, i);
                            else if (type == 2)
                                row[i] = sqlite3_column_double(stmt, i);
                            else if (type == 3)
                            {
                                IntPtr text = sqlite3_column_text(stmt, i);
                                int bytes = sqlite3_column_bytes(stmt, i);
                                row[i] = text == IntPtr.Zero
                                    ? string.Empty
                                    : Encoding.UTF8.GetString(
                                        ReadBytes(text, bytes));
                            }
                            else row[i] = null;
                        }
                        rows.Add(row);
                    }
                    if (rc != 101) // DONE
                        throw new InvalidOperationException(
                            Marshal.PtrToStringAnsi(sqlite3_errmsg(_db)));
                }
                finally { sqlite3_finalize(stmt); }
                return rows;
            }

            public void ExecuteWithText(string sql, string value)
            {
                IntPtr stmt;
                int rc = sqlite3_prepare_v2(_db, sql, -1, out stmt,
                    IntPtr.Zero);
                if (rc != 0) throw new InvalidOperationException(
                    Marshal.PtrToStringAnsi(sqlite3_errmsg(_db)));
                try
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(value);
                    rc = sqlite3_bind_text(stmt, 1, bytes, bytes.Length,
                        new IntPtr(-1)); // SQLITE_TRANSIENT
                    if (rc != 0) throw new InvalidOperationException(
                        Marshal.PtrToStringAnsi(sqlite3_errmsg(_db)));
                    rc = sqlite3_step(stmt);
                    if (rc != 101)
                        throw new InvalidOperationException(
                            Marshal.PtrToStringAnsi(sqlite3_errmsg(_db)));
                }
                finally { sqlite3_finalize(stmt); }
            }

            public int Changes() { return sqlite3_changes(_db); }

            static byte[] ReadBytes(IntPtr ptr, int count)
            {
                byte[] bytes = new byte[count];
                Marshal.Copy(ptr, bytes, 0, count);
                return bytes;
            }

            public void Dispose()
            {
                if (_db != IntPtr.Zero)
                {
                    sqlite3_close(_db);
                    _db = IntPtr.Zero;
                }
            }

            [DllImport("winsqlite3.dll", CharSet = CharSet.Ansi)]
            static extern int sqlite3_open_v2(string filename,
                out IntPtr db, int flags, string vfs);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_close(IntPtr db);
            [DllImport("winsqlite3.dll")]
            static extern IntPtr sqlite3_errmsg(IntPtr db);
            [DllImport("winsqlite3.dll", CharSet = CharSet.Ansi)]
            static extern int sqlite3_prepare_v2(IntPtr db, string sql,
                int bytes, out IntPtr stmt, IntPtr tail);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_step(IntPtr stmt);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_finalize(IntPtr stmt);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_column_count(IntPtr stmt);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_column_type(IntPtr stmt, int i);
            [DllImport("winsqlite3.dll")]
            static extern long sqlite3_column_int64(IntPtr stmt, int i);
            [DllImport("winsqlite3.dll")]
            static extern double sqlite3_column_double(IntPtr stmt, int i);
            [DllImport("winsqlite3.dll")]
            static extern IntPtr sqlite3_column_text(IntPtr stmt, int i);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_column_bytes(IntPtr stmt, int i);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_bind_text(IntPtr stmt, int index,
                byte[] value, int bytes, IntPtr destructor);
            [DllImport("winsqlite3.dll")]
            static extern int sqlite3_changes(IntPtr db);
        }
    }
}
