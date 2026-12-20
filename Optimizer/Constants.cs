namespace Optimizer {
    internal static class Constants {
        // ===== BRANDING (AIO Tools IT Helpdesk) =====
        internal static string APP_NAME = "AIO Tools IT Helpdesk";
        internal static string AUTHOR = "Nguyen The Phuong";
        internal static string GITHUB_REPO = "https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk";
        internal static string CONTACT_EMAIL = "phuong.nguyenxnk@gmail.com";
        internal static string CONTACT_WHATSAPP = "0968677889";
        internal static string CONTACT_TELEGRAM = "0968677889";
        // International form of the numbers above (Vietnam +84, leading
        // 0 dropped) for wa.me / t.me deep links on the support page.
        internal static string CONTACT_PHONE_INTL = "84968677889";
        internal static string SUPPORT_WHATSAPP_URL = "https://wa.me/" + CONTACT_PHONE_INTL;
        internal static string SUPPORT_TELEGRAM_URL = "https://t.me/+" + CONTACT_PHONE_INTL;
        internal static string SUPPORT_EMAIL_URL = "mailto:" + CONTACT_EMAIL;

        // Bundled YARA Forge Core rule pack (offline out of the box).
        // Pinned release tag; scripts/package-release.ps1 must use the
        // same tag (it fails packaging on drift) and verifies the
        // downloaded asset against the SHA-256 digest GitHub publishes
        // for that exact release before staging it. In-app catalog
        // update to a newer weekly release stays available.
        internal static string YARA_FORGE_BUNDLED_TAG = "20261213";
        internal static string YARA_FORGE_BUNDLED_ASSET = "yara-forge-rules-core.zip";
        internal static string YARA_FORGE_SOURCE_URL = "https://github.com/YARAHQ/yara-forge";
        internal static string YARA_FORGE_BUNDLED_SHA256 = "798f55f48546b5ee37d05b5b848ac875260d4aabb245b4b1f02976df52f337a2";

        internal static string INTERNAL_DNS = "1.1.1.1";
        internal static string THEME_FLAG = "themeable";
        internal static int CONTRAST_THRESHOLD = 149;

        internal static string INDICIUM_TOOL = "indicium";
        internal static string UWP_TOOL = "uwp"; // legacy /disable alias
        internal static string UNINSTALL_TOOL = "uninstall";
        internal static string APPS_TOOL = "apps";
        internal static string HOSTS_EDITOR = "hosts";
        internal static string STARTUP_TOOL = "startup";
        internal static string CLEANER_TOOL = "cleaner";
        internal static string INTEGRATOR_TOOL = "integrator";
        internal static string PINGER_TOOL = "pinger";

        internal static string ENGLISH = "English";
        internal static string RUSSIAN = "Русский";
        internal static string TURKISH = "Türkçe";
        internal static string HELLENIC = "Ελληνικά";
        internal static string GERMAN = "Deutsch";
        internal static string PORTUGUESE = "Português";
        internal static string FRENCH = "Français";
        internal static string SPANISH = "Español";
        internal static string ITALIAN = "Italiano";
        internal static string CHINESE = "简体中文";
        internal static string TAIWANESE = "繁體中文";
        internal static string CZECH = "Čeština";
        internal static string KOREAN = "한국어";
        internal static string POLISH = "Polski";
        internal static string ARABIC = "العربية";
        internal static string KURDISH = "کوردی";
        internal static string HUNGARIAN = "Magyar";
        internal static string ROMANIAN = "Română";
        internal static string DUTCH = "Nederlands";
        internal static string UKRAINIAN = "українська";
        internal static string JAPANESE = "日本語";
        internal static string PERSIAN = "فارسی";
        internal static string NEPALI = "नेपाली";
        internal static string BULGARIAN = "български";
        internal static string VIETNAMESE = "Tiếng Việt";
        internal static string URDU = "لشکری ‍زبان";
        internal static string INDONESIAN = "Bahasa Indonesia";
        internal static string CROATIAN = "Hrvat";

        internal static string CloudflareDNS = "Cloudflare";
        internal static string OpenDNS = "OpenDNS";
        internal static string Quad9DNS = "Quad9";
        internal static string GoogleDNS = "Google";
        internal static string AlternateDNS = "AlternateDNS";
        internal static string AdguardDNS = "Adguard";
        internal static string CleanBrowsingDNS = "CleanBrowsing";
        internal static string CleanBrowsingAdultFilterDNS = "CleanBrowsing (adult filter)";
        internal static string AutomaticDNS = "Automatic";
        internal static string CustomDNS = "Custom";
    }
}
