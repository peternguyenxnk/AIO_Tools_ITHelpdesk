using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Documented Microsoft licensing administration (slmgr.vbs/ospp.vbs)
    /// as a visible command catalog (owner, 2026-12-19).
    ///
    /// Why the previous admin buttons "seemed not to work": they ran
    /// cscript hidden (CreateNoWindow, redirected output) and dumped
    /// the result into a small detail box, while the four inputs had
    /// no visible labels (placeholder text lived only in the hover
    /// tooltip / AccessibleName, and the key box was masked), so the
    /// owner could not see what to type, what ran, or what it printed.
    ///
    /// Now every command is a card showing its exact command line
    /// in a selectable read-only box, with a Copy button beside
    /// the title (owner, 2026-12-19; row-click removed).
    /// COPY-ONLY: the Copy button copies the exact command to the
    /// clipboard and NEVER runs it - no PowerShell / CMD window is
    /// launched by this app. The owner pastes the
    /// command into their own elevated CMD/PowerShell and presses
    /// Enter themselves. Values from the top fields (product key,
    /// KMS host/port, Office last-5) are regex-validated first and
    /// substituted into the copied text only; missing/invalid
    /// values block the copy, so no placeholder or unvalidated
    /// input can reach the clipboard as a runnable command.
    /// KMS hosts are only what the owner types (their
    /// organization server); no public KMS endpoint is suggested,
    /// bundled, or defaulted. Command lines containing keys are
    /// never logged; the log records only the option name.
    ///
    /// Full-key honesty: the OA3 firmware key is the only full key
    /// Windows documents/exposes to the owner/admin
    /// (SoftwareLicensingService.OA3xOriginalProductKey). Installed
    /// Windows/Office keys are exposed as partial last-5 only
    /// (SoftwareLicensingProduct.PartialProductKey / ospp.vbs
    /// /dstatus). A digital license linked to a Microsoft account
    /// may have no full key at all. DigitalProductId is never
    /// decoded. Owners who know a full key can keep it in the
    /// optional DPAPI (CurrentUser) vault below; vault keys are
    /// never logged, exported, or included in any report.
    /// </summary>
    internal static class LicenseAdminHelper {
        internal sealed class Result {
            public bool Success;
            public string Output = string.Empty;
        }

        internal enum InputKind { None, ProductKey, KmsHostPort, KmsHost, KmsPort, OfficeLast5 }

        internal sealed class CommandDef {
            public string Id = string.Empty;          // e.g. "win-dli"
            public string Group = string.Empty;       // "Windows" | "Office" | "PowerShell"
            public string Category = string.Empty;    // "Check" | "Manage" | "KMS"
            public string Shell = "CMD";              // "CMD" | "PowerShell" (paste target)
            public string Template = string.Empty;    // fixed command (winver, slui, CIM...)
            public string Option = string.Empty;      // "dli", "dstatus", ...
            public string NameEn = string.Empty;
            public string NameVn = string.Empty;
            public string DescEn = string.Empty;
            public string DescVn = string.Empty;
            // LOW = read-only, REVIEW = changes state / network,
            // HIGH-ATTENTION = destructive. Rendered as a risk badge
            // by PanelUi's chip painter.
            public string Risk = "LOW";
            public InputKind Input = InputKind.None;
            public bool Destructive;
            // Verification against current Microsoft documentation
            // (checked 2026-12-19): "Verified" = option documented
            // as-is; "Conditional" = documented but only effective
            // under the condition in StatusNoteEn/Vn; "Deprecated"
            // = no longer in Microsoft's current option table
            // (such rows are replaced, not shipped as copyable).
            public string Status = "Verified";
            public string StatusNoteEn = string.Empty;
            public string StatusNoteVn = string.Empty;
            // Detailed card text (app language only): DescEn/Vn is
            // the purpose; these add when to use it, the expected
            // result, and how to undo / recover.
            public string WhenEn = string.Empty;
            public string WhenVn = string.Empty;
            public string ResultEn = string.Empty;
            public string ResultVn = string.Empty;
            public string UndoEn = string.Empty;
            public string UndoVn = string.Empty;
            public bool RequiresAdmin;

            internal CommandDef Detail(string status, bool requiresAdmin,
                string whenEn, string whenVn, string resultEn, string resultVn,
                string undoEn, string undoVn,
                string statusNoteEn, string statusNoteVn)
            {
                Status = status;
                RequiresAdmin = requiresAdmin;
                WhenEn = whenEn; WhenVn = whenVn;
                ResultEn = resultEn; ResultVn = resultVn;
                UndoEn = undoEn; UndoVn = undoVn;
                StatusNoteEn = statusNoteEn; StatusNoteVn = statusNoteVn;
                return this;
            }
        }

        static readonly Regex FullKeyRegex = new Regex(
            @"\b[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}\b|\b[A-Za-z0-9]{25}\b",
            RegexOptions.Compiled);
        static readonly Regex KeyInputRegex = new Regex(
            @"^[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}$", RegexOptions.Compiled);
        static readonly Regex HostRegex = new Regex(
            @"^[A-Za-z0-9._-]{1,253}$", RegexOptions.Compiled);
        static readonly Regex Last5Regex = new Regex(
            @"^[A-Za-z0-9]{5}$", RegexOptions.Compiled);

        internal static bool IsValidKey(string key)
        {
            return !string.IsNullOrWhiteSpace(key) && KeyInputRegex.IsMatch(key.Trim());
        }

        internal static bool IsValidLast5(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && Last5Regex.IsMatch(value.Trim());
        }

        internal static bool IsValidHost(string host)
        {
            return !string.IsNullOrWhiteSpace(host) && HostRegex.IsMatch(host.Trim());
        }

        internal static bool IsValidPort(string text, out int port)
        {
            port = 1688;
            if (string.IsNullOrWhiteSpace(text)) return true; // default KMS port
            return int.TryParse(text.Trim(), out port) && port >= 1 && port <= 65535;
        }

        internal static string Redact(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return FullKeyRegex.Replace(text, match =>
            {
                string compact = match.Value.Replace("-", string.Empty);
                return "XXXXX-XXXXX-XXXXX-XXXXX-" +
                    compact.Substring(compact.Length - 5).ToUpperInvariant();
            });
        }

        // ------------------------------------------------------ paths

        internal static string CscriptPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "cscript.exe");
            }
        }

        internal static string SlmgrPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.System),
                    "slmgr.vbs");
            }
        }


        /// <summary>Documented ospp.vbs locations checked, in order.
        /// Office 2016/2019/LTSC/2021 volume installs put ospp.vbs in
        /// the Office16 folder (Click-to-Run under root\Office16, MSI
        /// under Office16); Office 2013 uses Office15, 2010 Office14.
        /// Both Program Files roots are checked so 32-bit Office on
        /// 64-bit Windows is found. Microsoft 365/subscription Office
        /// may have no ospp.vbs at all - callers must say so honestly
        /// instead of inventing a path.</summary>
        internal static string[] OsppCandidatePaths()
        {
            string[] roots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
            };
            string[] relative =
            {
                @"Microsoft Office\root\Office16\ospp.vbs",
                @"Microsoft Office\Office16\ospp.vbs",
                @"Microsoft Office\root\Office15\ospp.vbs",
                @"Microsoft Office\Office15\ospp.vbs",
                @"Microsoft Office\Office14\ospp.vbs"
            };
            List<string> paths = new List<string>();
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                foreach (string rel in relative)
                {
                    string path = Path.Combine(root, rel);
                    if (!paths.Contains(path)) paths.Add(path);
                }
            }
            return paths.ToArray();
        }

        internal static string FindOspp()
        {
            foreach (string path in OsppCandidatePaths())
                if (File.Exists(path)) return path;
            return string.Empty;
        }

        internal static string OsppNotFoundText()
        {
            return OsppNotFoundText(false);
        }

        // App-language only (owner rule): never EN+VN side by side.
        internal static string OsppNotFoundText(bool vn)
        {
            if (vn)
                return "Không tìm thấy ospp.vbs. Đã kiểm tra: " +
                    string.Join("; ", OsppCandidatePaths()) +
                    ". Không phát hiện Office bản volume (LTSC/2016/2019/2021); " +
                    "Office Microsoft 365/thuê bao không dùng ospp.vbs - kiểm tra " +
                    "File > Account trong một ứng dụng Office. Không sao chép lệnh giả nào.";
            return "ospp.vbs not found. Checked: " +
                string.Join("; ", OsppCandidatePaths()) +
                ". Volume-license Office (LTSC/2016/2019/2021) was not " +
                "detected; Microsoft 365/subscription Office does not use " +
                "ospp.vbs - check File > Account in an Office app. " +
                "No fake command is copied.";
        }

        // ------------------------------------------------------ catalog

        // Curated copy-only catalog, grouped Check / Manage / KMS
        // (owner, 2026-12-19). Windows + Office rows are CMD commands
        // (cscript //nologo "<full script path>" /option); the three
        // PowerShell rows are CIM/Get-ComputerInfo checks. The Copy
        // button beside each title only copies - the owner pastes
        // into their own elevated CMD/PowerShell. Nothing auto-runs.
        //
        // Verified 2026-12-19 against Microsoft Learn: "Slmgr.vbs
        // Options for Volume Activation" (all 11 slmgr options),
        // "Tools to manage volume activation of Office" (ospp.vbs
        // for volume Office LTSC 2024/2021/2019/2016, NOT Microsoft
        // 365/subscription), SoftwareLicensingProduct class
        // (PartialProductKey/LicenseStatus), Get-ComputerInfo.
        // /chngpid is absent from Microsoft's current ospp.vbs
        // option table, so it was REMOVED and replaced with the
        // documented /dstatusall; catalog stays at 24 rows.
        internal static List<CommandDef> Catalog()
        {
            return new List<CommandDef>
            {
                // ---- Windows · Check (CMD, slmgr.vbs) ----
                Win("Check", "dli", "View license info", "Xem thông tin bản quyền",
                    "Edition, channel and partial key (last 5) of the installed Windows license.",
                    "Phiên bản, kênh và 5 ký tự cuối khóa Windows đang cài.",
                    "LOW", InputKind.None, false)
                    .Detail("Verified", false,
                        "First check when activation looks wrong or before changing any key.",
                        "Kiểm tra đầu tiên khi kích hoạt có vẻ sai hoặc trước khi đổi khóa.",
                        "A dialog/text with name, description (channel), partial key and license status.",
                        "Hộp thoại/văn bản gồm tên, mô tả (kênh), khóa một phần và trạng thái bản quyền.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "", ""),
                Win("Check", "dlv", "Detailed license info", "Thông tin bản quyền chi tiết",
                    "Full licensing detail: activation ID, grace period, KMS client info.",
                    "Chi tiết đầy đủ: Activation ID, thời gian gia hạn, thông tin KMS client.",
                    "LOW", InputKind.None, false)
                    .Detail("Verified", false,
                        "When /dli is not enough: KMS host, grace minutes, rearm count, error reason.",
                        "Khi /dli chưa đủ: máy chủ KMS, phút gia hạn, số lần rearm, lý do lỗi.",
                        "Detailed license text for the installed Windows edition.",
                        "Văn bản bản quyền chi tiết của phiên bản Windows đang cài.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "", ""),
                Win("Check", "xpr", "Activation expiry", "Hạn kích hoạt",
                    "Whether Windows is permanently activated or when activation expires.",
                    "Windows đã kích hoạt vĩnh viễn hay hết hạn khi nào.",
                    "LOW", InputKind.None, false)
                    .Detail("Conditional", false,
                        "On KMS/volume machines, or to confirm a retail/MAK machine is permanent.",
                        "Trên máy KMS/volume, hoặc để xác nhận máy retail/MAK là vĩnh viễn.",
                        "'Permanently activated' or the exact expiration date/time.",
                        "'Permanently activated' hoặc ngày/giờ hết hạn chính xác.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "Primarily useful for KMS clients; retail/MAK activation is perpetual, so it simply reports permanent.",
                        "Chủ yếu hữu ích cho KMS client; kích hoạt retail/MAK là vĩnh viễn nên lệnh chỉ báo vĩnh viễn."),
                Fixed("Windows", "Check", "CMD", "winver", "winver",
                    "Windows version dialog", "Hộp thoại phiên bản Windows",
                    "Opens the About Windows dialog (version and build).",
                    "Mở hộp thoại About Windows (phiên bản và build).",
                    "LOW")
                    .Detail("Verified", false,
                        "To record the exact Windows version/build before troubleshooting or reporting.",
                        "Để ghi lại đúng phiên bản/build Windows trước khi xử lý sự cố hoặc báo cáo.",
                        "About Windows dialog; close it when done. It does not prove activation.",
                        "Hộp thoại About Windows; đóng khi xong. Nó không chứng minh đã kích hoạt.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "", ""),
                Fixed("Windows", "Check", "CMD", "slui3", "slui 3",
                    "Change product key dialog", "Hộp thoại đổi khóa sản phẩm",
                    "Opens the Windows activation / change-product-key interface (slui 3).",
                    "Mở giao diện kích hoạt / đổi khóa sản phẩm của Windows (slui 3).",
                    "LOW")
                    .Detail("Conditional", false,
                        "When you prefer the Windows GUI instead of /ipk to enter a new key.",
                        "Khi bạn muốn dùng giao diện Windows thay cho /ipk để nhập khóa mới.",
                        "Activation UI opens; nothing changes until you enter a key and confirm there.",
                        "Giao diện kích hoạt mở ra; chưa thay đổi gì cho đến khi bạn nhập khóa và xác nhận tại đó.",
                        "Close the dialog to cancel; a key entered there is undone by entering the previous valid key again.",
                        "Đóng hộp thoại để hủy; khóa đã nhập tại đó được hoàn tác bằng cách nhập lại khóa hợp lệ trước đó.",
                        "Exact dialog varies by Windows version (newer Windows may open Settings > Activation instead).",
                        "Hộp thoại chính xác tùy phiên bản Windows (Windows mới có thể mở Settings > Activation)."),

                // ---- Windows · Manage (CMD, slmgr.vbs) ----
                Win("Manage", "ipk", "Install product key", "Cài khóa sản phẩm",
                    "Installs the 5x5 key from the Product key field above, replacing the current key. The field is validated before copying.",
                    "Cài khóa 5x5 từ ô Khóa sản phẩm ở trên, thay khóa hiện tại. Ô nhập được kiểm tra trước khi sao chép.",
                    "REVIEW", InputKind.ProductKey, true)
                    .Detail("Verified", true,
                        "After buying/receiving a genuine key that matches the installed edition, or to replace a wrong/blocked key.",
                        "Sau khi mua/nhận khóa chính hãng khớp phiên bản đang cài, hoặc để thay khóa sai/bị chặn.",
                        "'Installed product key successfully' or an error if the key is invalid/not applicable. Then run Activate (/ato).",
                        "'Installed product key successfully' hoặc lỗi nếu khóa không hợp lệ/không áp dụng được. Sau đó chạy Kích hoạt (/ato).",
                        "Reinstall the previous valid key with /ipk again; keep a record of it (last 5 shown by /dli) before replacing.",
                        "Cài lại khóa hợp lệ trước đó bằng /ipk; ghi lại khóa cũ (5 ký tự cuối qua /dli) trước khi thay.",
                        "Key must match the installed edition/channel; Microsoft recommends restarting Windows or the Software Protection service after /ipk.",
                        "Khóa phải khớp phiên bản/kênh đang cài; Microsoft khuyến nghị khởi động lại Windows hoặc dịch vụ Software Protection sau /ipk."),
                Win("Manage", "ato", "Activate Windows", "Kích hoạt Windows",
                    "Attempts activation now against Microsoft or your organization KMS host.",
                    "Kích hoạt ngay với Microsoft hoặc máy chủ KMS của tổ chức bạn.",
                    "REVIEW", InputKind.None, true)
                    .Detail("Conditional", true,
                        "Right after /ipk, after joining the organization network/VPN, or when activation is overdue.",
                        "Ngay sau /ipk, sau khi vào mạng/VPN của tổ chức, hoặc khi kích hoạt đã quá hạn.",
                        "'Product activated successfully' or an error code (network, blocked key, edition mismatch...). Verify with /dli or /xpr.",
                        "'Product activated successfully' hoặc mã lỗi (mạng, khóa bị chặn, sai phiên bản...). Kiểm tra lại bằng /dli hoặc /xpr.",
                        "Activation itself needs no undo; a wrong key is corrected with /ipk + /ato.",
                        "Kích hoạt tự nó không cần hoàn tác; khóa sai được sửa bằng /ipk + /ato.",
                        "Route depends on channel: retail/MAK activates online with Microsoft, GVLK activates against the organization KMS host. Online activation needs elevation.",
                        "Đường kích hoạt tùy kênh: retail/MAK kích hoạt trực tuyến với Microsoft, GVLK kích hoạt với máy chủ KMS của tổ chức. Kích hoạt trực tuyến cần nâng quyền."),
                Win("Manage", "upk", "Uninstall product key", "Gỡ khóa sản phẩm",
                    "Removes the installed Windows key.",
                    "Gỡ khóa Windows đang cài.",
                    "HIGH-ATTENTION", InputKind.None, true)
                    .Detail("Verified", true,
                        "Only to remove a wrong/blocked key before installing the correct one, or when decommissioning.",
                        "Chỉ để gỡ khóa sai/bị chặn trước khi cài khóa đúng, hoặc khi thanh lý máy.",
                        "'Uninstalled product key successfully'; after restart Windows is Unlicensed until a valid key is installed.",
                        "'Uninstalled product key successfully'; sau khi khởi động lại Windows chưa có bản quyền cho đến khi cài khóa hợp lệ.",
                        "Install a valid key again with /ipk, then /ato. A digital license entitlement on Microsoft servers is not deleted by /upk.",
                        "Cài lại khóa hợp lệ bằng /ipk, rồi /ato. Quyền giấy phép số trên máy chủ Microsoft không bị /upk xóa.",
                        "", ""),
                Win("Manage", "cpky", "Clear key from registry", "Xóa khóa khỏi registry",
                    "Clears the product key from the registry so malware cannot steal it.",
                    "Xóa khóa khỏi registry để mã độc không đánh cắp được.",
                    "HIGH-ATTENTION", InputKind.None, true)
                    .Detail("Conditional", true,
                        "After installing a retail key on a machine you hand over, per Microsoft best practice for retail deployments.",
                        "Sau khi cài khóa retail trên máy sẽ bàn giao, theo khuyến nghị của Microsoft cho triển khai retail.",
                        "'Product key cleared from registry successfully.' Activation state itself is unchanged.",
                        "'Product key cleared from registry successfully.' Trạng thái kích hoạt không đổi.",
                        "Cannot be undone here; re-enter the key with /ipk if it must be present again. Keep your own record of the key first.",
                        "Không hoàn tác được tại đây; nhập lại khóa bằng /ipk nếu cần có lại. Hãy tự lưu khóa trước.",
                        "Only needed for key types that stay in the registry; MAK/KMS host keys are already cleared by default, so it may change nothing there.",
                        "Chỉ cần cho loại khóa còn lưu trong registry; khóa MAK/KMS host mặc định đã được xóa nên có thể không thay đổi gì."),
                Win("Manage", "rearm", "Rearm activation timers", "Đặt lại bộ đếm kích hoạt (rearm)",
                    "Resets the Windows activation grace timers.",
                    "Đặt lại thời gian gia hạn kích hoạt của Windows.",
                    "HIGH-ATTENTION", InputKind.None, true)
                    .Detail("Conditional", true,
                        "Legitimate troubleshooting only (e.g. grace expired before a MAK/KMS route is ready); not a way to avoid licensing.",
                        "Chỉ khi xử lý sự cố hợp lệ (ví dụ hết gia hạn trước khi sẵn sàng MAK/KMS); không phải cách tránh bản quyền.",
                        "'Command completed successfully' and a restart is required; grace timers reset if rearms remain.",
                        "'Command completed successfully' và cần khởi động lại; bộ đếm gia hạn được đặt lại nếu còn lượt rearm.",
                        "No undo; each rearm consumes one of a limited count (see /dlv). Activate properly instead of rearming repeatedly.",
                        "Không hoàn tác được; mỗi lần rearm dùng một lượt trong giới hạn (xem /dlv). Hãy kích hoạt đúng thay vì rearm nhiều lần.",
                        "Does nothing if SkipRearm=1 in the registry, and rearms are limited; sysprep /generalize also calls rearm.",
                        "Không có tác dụng nếu SkipRearm=1 trong registry, và số lần rearm có giới hạn; sysprep /generalize cũng gọi rearm."),
                Win("Manage", "rilc", "Reinstall license files", "Cài lại file bản quyền",
                    "Reinstalls the system license files (.xrm-ms) from the SPP tokens folders.",
                    "Cài lại file bản quyền hệ thống (.xrm-ms) từ thư mục SPP tokens.",
                    "HIGH-ATTENTION", InputKind.None, true)
                    .Detail("Verified", true,
                        "Troubleshooting a corrupted licensing store / 'license files missing' errors, after /dlv evidence.",
                        "Xử lý kho bản quyền lỗi / lỗi thiếu file bản quyền, sau khi có bằng chứng từ /dlv.",
                        "Matching licenses in the Trusted Store are replaced with the known-good copies; can take a while. Then re-check /dli and /ato.",
                        "Bản quyền khớp trong Trusted Store được thay bằng bản tốt đã biết; có thể mất một lúc. Sau đó kiểm tra lại /dli và /ato.",
                        "No direct undo; it restores Microsoft's own stored copies, so a valid key may still need /ipk + /ato afterwards.",
                        "Không hoàn tác trực tiếp; lệnh khôi phục bản sao của Microsoft, nên khóa hợp lệ có thể vẫn cần /ipk + /ato sau đó.",
                        "", ""),

                // ---- Windows · KMS (CMD, slmgr.vbs) ----
                Win("KMS", "skms", "Set KMS host", "Đặt máy chủ KMS",
                    "Points Windows at your organization KMS host:port (fields above) and disables auto-discovery. Only a host you type - no public KMS.",
                    "Trỏ Windows tới máy chủ KMS của tổ chức bạn (host:port, ô nhập ở trên), tắt tự dò tìm. Chỉ máy chủ bạn tự nhập - không dùng KMS công cộng.",
                    "REVIEW", InputKind.KmsHostPort, true)
                    .Detail("Conditional", true,
                        "On organization volume machines whose KMS host is not found by DNS auto-discovery.",
                        "Trên máy volume của tổ chức khi không tìm thấy máy chủ KMS qua tự dò DNS.",
                        "'Key Management Service machine name set to ... successfully.' Then run /ato on the organization network.",
                        "'Key Management Service machine name set to ... successfully.' Sau đó chạy /ato trong mạng của tổ chức.",
                        "Clear KMS host (/ckms) restores DNS auto-discovery.",
                        "Xóa máy chủ KMS (/ckms) khôi phục tự dò DNS.",
                        "Only effective with a GVLK/volume channel and a reachable organization KMS host; never point it at a public/unknown KMS.",
                        "Chỉ hiệu quả với kênh GVLK/volume và máy chủ KMS của tổ chức truy cập được; không bao giờ trỏ tới KMS công cộng/không rõ nguồn."),
                Win("KMS", "ckms", "Clear KMS host", "Xóa máy chủ KMS",
                    "Removes the KMS host name/address/port and restores auto-discovery (DNS).",
                    "Xóa tên/địa chỉ/cổng máy chủ KMS và khôi phục tự dò tìm qua DNS.",
                    "REVIEW", InputKind.None, true)
                    .Detail("Verified", true,
                        "When a machine was pointed at a wrong/old KMS host, or leaves the organization network.",
                        "Khi máy bị trỏ tới máy chủ KMS sai/cũ, hoặc rời mạng của tổ chức.",
                        "'Key Management Service machine name cleared successfully.' Next KMS activation uses DNS discovery.",
                        "'Key Management Service machine name cleared successfully.' Lần kích hoạt KMS tiếp theo dùng dò DNS.",
                        "Set KMS host (/skms) again with the correct organization host:port.",
                        "Đặt lại máy chủ KMS (/skms) với host:port đúng của tổ chức.",
                        "", ""),

                // ---- PowerShell · Check ----
                Fixed("PowerShell", "Check", "PowerShell", "oa3",
                    "(Get-CimInstance -ClassName SoftwareLicensingService).OA3xOriginalProductKey",
                    "OA3 firmware key (CIM)", "Khóa OA3 trong firmware (CIM)",
                    "Shows the OEM OA3 firmware key when the manufacturer embedded one.",
                    "Hiện khóa OA3 OEM trong firmware nếu nhà sản xuất có nhúng.",
                    "LOW")
                    .Detail("Conditional", false,
                        "On OEM machines after reinstalling Windows, to recover the factory key for the matching edition.",
                        "Trên máy OEM sau khi cài lại Windows, để lấy khóa nhà máy cho đúng phiên bản.",
                        "A 5x5 key, or blank when no OA3 key is embedded (digital/retail/volume licensing). Treat a shown key as secret.",
                        "Khóa 5x5, hoặc trống khi không có khóa OA3 nhúng (giấy phép số/retail/volume). Coi khóa hiện ra là bí mật.",
                        "Read-only: nothing to undo. Do not post the key anywhere.",
                        "Chỉ đọc: không có gì để hoàn tác. Không đăng khóa lên bất cứ đâu.",
                        "Only present if the OEM embedded an OA3 key in firmware; blank is normal otherwise and does not mean unlicensed.",
                        "Chỉ có nếu OEM nhúng khóa OA3 trong firmware; trống là bình thường trong trường hợp khác và không có nghĩa là chưa có bản quyền."),
                Fixed("PowerShell", "Check", "PowerShell", "partial",
                    "Get-CimInstance -ClassName SoftwareLicensingProduct -Filter \"PartialProductKey IS NOT NULL\" | Select-Object Name, PartialProductKey, LicenseStatus",
                    "Installed products, partial key (CIM)", "Sản phẩm đang cài, khóa một phần (CIM)",
                    "Lists licensed products with partial key (last 5) and LicenseStatus.",
                    "Liệt kê sản phẩm có bản quyền với 5 ký tự cuối khóa và LicenseStatus.",
                    "LOW")
                    .Detail("Verified", false,
                        "Scriptable inventory of Windows/Office licensing state without opening dialogs.",
                        "Kiểm kê trạng thái bản quyền Windows/Office dạng script, không mở hộp thoại.",
                        "Rows of Name / PartialProductKey / LicenseStatus (1 = Licensed, 0 = Unlicensed, 5 = Notification...). Full installed keys are never exposed.",
                        "Các dòng Name / PartialProductKey / LicenseStatus (1 = Licensed, 0 = Unlicensed, 5 = Notification...). Khóa đầy đủ đang cài không bao giờ được công khai.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "", ""),
                Fixed("PowerShell", "Check", "PowerShell", "computerinfo",
                    "Get-ComputerInfo | Select-Object WindowsProductName, WindowsVersion, WindowsEditionId, OsArchitecture",
                    "Windows edition/build (Get-ComputerInfo)", "Phiên bản/build Windows (Get-ComputerInfo)",
                    "Edition, version and architecture from Get-ComputerInfo.",
                    "Edition, phiên bản và kiến trúc từ Get-ComputerInfo.",
                    "LOW")
                    .Detail("Conditional", false,
                        "To confirm the exact edition before choosing a product key (edition must match the key).",
                        "Để xác nhận đúng edition trước khi chọn khóa sản phẩm (edition phải khớp khóa).",
                        "WindowsProductName / WindowsVersion / WindowsEditionId / OsArchitecture values.",
                        "Giá trị WindowsProductName / WindowsVersion / WindowsEditionId / OsArchitecture.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "Needs Windows PowerShell 5.1+; WindowsProductName can still say 'Windows 10 ...' on Windows 11 - trust WindowsEditionId + build (winver).",
                        "Cần Windows PowerShell 5.1+; WindowsProductName có thể vẫn ghi 'Windows 10 ...' trên Windows 11 - hãy tin WindowsEditionId + build (winver)."),

                // ---- Office · Check (CMD, ospp.vbs) ----
                Office("Check", "dstatus", "Office license status", "Trạng thái bản quyền Office",
                    "Installed Office licenses and partial key (last 5).",
                    "Bản quyền Office đang cài và 5 ký tự cuối khóa.",
                    "LOW", InputKind.None, false)
                    .Detail("Conditional", true,
                        "First Office check: which Office licenses/keys are installed before changing anything.",
                        "Kiểm tra Office đầu tiên: bản quyền/khóa Office nào đang cài trước khi thay đổi.",
                        "License name/description, status and last 5 of each installed Office key.",
                        "Tên/mô tả bản quyền, trạng thái và 5 ký tự cuối mỗi khóa Office đang cài.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "Volume-license Office only (LTSC 2024/2021/2019/2016); ospp.vbs does not work for Microsoft 365/subscription Office.",
                        "Chỉ Office bản volume (LTSC 2024/2021/2019/2016); ospp.vbs không dùng cho Office Microsoft 365/thuê bao."),
                Office("Check", "dstatusall", "All Office licenses", "Tất cả bản quyền Office",
                    "License information for ALL installed Office licenses, not only keys.",
                    "Thông tin cho TẤT CẢ bản quyền Office đã cài, không chỉ khóa.",
                    "LOW", InputKind.None, false)
                    .Detail("Conditional", true,
                        "When /dstatus looks incomplete, or extra/old Office licenses may be causing activation banners.",
                        "Khi /dstatus có vẻ thiếu, hoặc bản quyền Office thừa/cũ có thể gây thông báo kích hoạt.",
                        "Every installed Office license block with status and partial key where present.",
                        "Mọi khối bản quyền Office đã cài với trạng thái và khóa một phần nếu có.",
                        "Read-only: nothing to undo.",
                        "Chỉ đọc: không có gì để hoàn tác.",
                        "Replaces the legacy /chngpid row (absent from Microsoft's current ospp.vbs table). Volume Office only, not Microsoft 365.",
                        "Thay dòng /chngpid cũ (không còn trong bảng ospp.vbs hiện tại của Microsoft). Chỉ Office volume, không phải Microsoft 365."),

                // ---- Office · Manage (CMD, ospp.vbs) ----
                Office("Manage", "inpkey", "Install Office key", "Cài khóa Office",
                    "Installs the 5x5 Office key from the Product key field above, replacing the existing key. The field is validated before copying.",
                    "Cài khóa Office 5x5 từ ô Khóa sản phẩm ở trên, thay khóa hiện tại. Ô nhập được kiểm tra trước khi sao chép.",
                    "REVIEW", InputKind.ProductKey, true)
                    .Detail("Conditional", true,
                        "To install a MAK/volume Office key or replace a wrong Office key (this is the documented change-key route).",
                        "Để cài khóa Office MAK/volume hoặc thay khóa Office sai (đây là cách đổi khóa theo tài liệu).",
                        "'Product key installation successful' or an error. Then run Activate Office (/act).",
                        "'Product key installation successful' hoặc lỗi. Sau đó chạy Kích hoạt Office (/act).",
                        "Reinstall the previous Office key with /inpkey again; record its last 5 (/dstatus) before replacing.",
                        "Cài lại khóa Office trước đó bằng /inpkey; ghi 5 ký tự cuối (/dstatus) trước khi thay.",
                        "Volume-license Office only; retail/Microsoft 365 Office uses account/Switch License instead of ospp.vbs.",
                        "Chỉ Office bản volume; Office retail/Microsoft 365 dùng tài khoản/Switch License thay cho ospp.vbs."),
                Office("Manage", "act", "Activate Office", "Kích hoạt Office",
                    "Activates the installed Office product keys now.",
                    "Kích hoạt ngay các khóa Office đang cài.",
                    "REVIEW", InputKind.None, true)
                    .Detail("Conditional", true,
                        "Right after /inpkey, or after joining the organization network for KMS activation.",
                        "Ngay sau /inpkey, hoặc sau khi vào mạng tổ chức để kích hoạt KMS.",
                        "'Product activation successful' or an error code. Verify with /dstatus.",
                        "'Product activation successful' hoặc mã lỗi. Kiểm tra lại bằng /dstatus.",
                        "Activation needs no undo; a wrong key is corrected with /inpkey + /act.",
                        "Kích hoạt không cần hoàn tác; khóa sai được sửa bằng /inpkey + /act.",
                        "MAK activates with Microsoft, GVLK/KMS client activates against the organization KMS host; volume Office only.",
                        "MAK kích hoạt với Microsoft, GVLK/KMS client kích hoạt với máy chủ KMS của tổ chức; chỉ Office volume."),
                Office("Manage", "unpkey", "Uninstall Office key (last 5)", "Gỡ khóa Office (5 ký tự cuối)",
                    "Uninstalls the Office key identified by the last 5 characters in the field above.",
                    "Gỡ khóa Office theo 5 ký tự cuối trong ô nhập ở trên.",
                    "HIGH-ATTENTION", InputKind.OfficeLast5, true)
                    .Detail("Conditional", true,
                        "To remove a wrong/extra Office key shown by /dstatus or /dstatusall before installing the correct one.",
                        "Để gỡ khóa Office sai/thừa hiện qua /dstatus hoặc /dstatusall trước khi cài khóa đúng.",
                        "'Product key uninstall successful'; that Office license is then unlicensed until a valid key is installed.",
                        "'Product key uninstall successful'; bản quyền Office đó chưa có khóa cho đến khi cài khóa hợp lệ.",
                        "Reinstall the full key with /inpkey (last 5 alone cannot restore it), then /act.",
                        "Cài lại khóa đầy đủ bằng /inpkey (chỉ 5 ký tự cuối không khôi phục được), rồi /act.",
                        "Value must be exactly the last five characters as displayed by /dstatus; volume Office only.",
                        "Giá trị phải đúng 5 ký tự cuối như /dstatus hiển thị; chỉ Office volume."),

                // ---- Office · KMS (CMD, ospp.vbs) ----
                Office("KMS", "sethst", "Set Office KMS host", "Đặt máy chủ KMS cho Office",
                    "Points Office at your organization KMS host (field above). Only a host you type - no public KMS.",
                    "Trỏ Office tới máy chủ KMS của tổ chức bạn (ô nhập ở trên). Chỉ máy chủ bạn tự nhập - không dùng KMS công cộng.",
                    "REVIEW", InputKind.KmsHost, true)
                    .Detail("Conditional", true,
                        "On organization volume Office machines whose KMS host is not auto-discovered.",
                        "Trên máy Office volume của tổ chức khi máy chủ KMS không được tự dò thấy.",
                        "KMS host name is set (registry KeyManagementServiceName). Then run /act on the organization network.",
                        "Tên máy chủ KMS được đặt (registry KeyManagementServiceName). Sau đó chạy /act trong mạng tổ chức.",
                        "Remove Office KMS host (/remhst) clears it and resets the port to 1688.",
                        "Xóa máy chủ KMS của Office (/remhst) sẽ xóa và đặt lại cổng 1688.",
                        "Only with a KMS client (GVLK) Office install and a reachable organization host; never a public KMS.",
                        "Chỉ với Office KMS client (GVLK) và máy chủ tổ chức truy cập được; không bao giờ dùng KMS công cộng."),
                Office("KMS", "setprt", "Set Office KMS port", "Đặt cổng KMS cho Office",
                    "Sets the Office KMS port from the Port field above (default 1688).",
                    "Đặt cổng KMS cho Office từ ô Cổng ở trên (mặc định 1688).",
                    "REVIEW", InputKind.KmsPort, true)
                    .Detail("Conditional", true,
                        "Only when the organization KMS host listens on a non-default port.",
                        "Chỉ khi máy chủ KMS của tổ chức nghe ở cổng khác mặc định.",
                        "KMS port is set (registry KeyManagementServicePort). Then run /act.",
                        "Cổng KMS được đặt (registry KeyManagementServicePort). Sau đó chạy /act.",
                        "Set it back to 1688 with /setprt, or /remhst resets host + port to default.",
                        "Đặt lại 1688 bằng /setprt, hoặc /remhst đặt lại máy chủ + cổng về mặc định.",
                        "Default is 1688; changing it without a matching host port breaks KMS activation.",
                        "Mặc định là 1688; đổi mà không khớp cổng máy chủ sẽ làm hỏng kích hoạt KMS."),
                Office("KMS", "remhst", "Remove Office KMS host", "Xóa máy chủ KMS của Office",
                    "Removes the Office KMS host name and resets the port to 1688.",
                    "Xóa tên máy chủ KMS của Office và đặt lại cổng 1688.",
                    "REVIEW", InputKind.None, true)
                    .Detail("Conditional", true,
                        "When Office was pointed at a wrong/old KMS host, to return to DNS auto-discovery.",
                        "Khi Office bị trỏ tới máy chủ KMS sai/cũ, để quay lại tự dò DNS.",
                        "KMS host name removed, port reset to 1688; next /act uses auto-discovery.",
                        "Tên máy chủ KMS đã xóa, cổng đặt lại 1688; lần /act tiếp theo dùng tự dò tìm.",
                        "Set Office KMS host (/sethst) and port (/setprt) again if a fixed host is required.",
                        "Đặt lại máy chủ KMS Office (/sethst) và cổng (/setprt) nếu cần máy chủ cố định.",
                        "Volume Office only; has no effect on Windows KMS settings (use /ckms for Windows).",
                        "Chỉ Office volume; không ảnh hưởng cài đặt KMS của Windows (dùng /ckms cho Windows)."),
            };
        }

        static CommandDef Win(string category, string option, string nameEn, string nameVn,
            string descEn, string descVn, string risk, InputKind input, bool destructive)
        {
            return new CommandDef
            {
                Id = "win-" + option, Group = "Windows", Category = category,
                Shell = "CMD", Option = option,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = input, Destructive = destructive
            };
        }

        static CommandDef Office(string category, string option, string nameEn, string nameVn,
            string descEn, string descVn, string risk, InputKind input, bool destructive)
        {
            return new CommandDef
            {
                Id = "office-" + option, Group = "Office", Category = category,
                Shell = "CMD", Option = option,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = input, Destructive = destructive
            };
        }

        static CommandDef Fixed(string group, string category, string shell,
            string id, string template, string nameEn, string nameVn,
            string descEn, string descVn, string risk)
        {
            return new CommandDef
            {
                Id = group.ToLowerInvariant() + "-" + id, Group = group,
                Category = category, Shell = shell, Option = id,
                Template = template,
                NameEn = nameEn, NameVn = nameVn, DescEn = descEn, DescVn = descVn,
                Risk = risk, Input = InputKind.None, Destructive = false
            };
        }

        // ------------------------------------------------------ command text

        /// <summary>The exact command shown on the row and copied to
        /// the clipboard (copy-only: this app never runs it). CMD form
        /// with the full detected script path in double quotes, so it
        /// pastes cleanly into an elevated Command Prompt (and also
        /// works in PowerShell). With no argument value it shows the
        /// placeholder; the caller substitutes a validated top-field
        /// value before copying and blocks the copy when the field is
        /// missing/invalid. Returns empty for Office commands when
        /// ospp.vbs was not found (caller shows the honest not-found
        /// text instead of a fake command).</summary>
        internal static string BuildCommand(CommandDef def, string argument)
        {
            if (!string.IsNullOrEmpty(def.Template)) return def.Template;
            string script = def.Group == "Office" ? FindOspp() : SlmgrPath;
            if (script.Length == 0) return string.Empty;
            string arg = ArgumentText(def, argument);
            return "cscript //nologo \"" + script + "\" /" + def.Option + arg;
        }

        static string ArgumentText(CommandDef def, string argument)
        {
            bool placeholder = string.IsNullOrEmpty(argument);
            if (def.Group == "Office")
            {
                switch (def.Input)
                {
                    case InputKind.ProductKey:
                        return ":" + (placeholder
                            ? "<XXXXX-XXXXX-XXXXX-XXXXX-XXXXX>" : argument);
                    case InputKind.OfficeLast5:
                        return ":" + (placeholder ? "<LAST5>" : argument);
                    case InputKind.KmsHost:
                        return ":" + (placeholder ? "<KMS-HOST>" : argument);
                    case InputKind.KmsPort:
                        return ":" + (placeholder ? "<PORT>" : argument);
                    default:
                        return string.Empty;
                }
            }
            switch (def.Input)
            {
                case InputKind.ProductKey:
                    return " " + (placeholder
                        ? "<XXXXX-XXXXX-XXXXX-XXXXX-XXXXX>" : argument);
                case InputKind.KmsHostPort:
                    return " " + (placeholder ? "<KMS-HOST>:<PORT>" : argument);
                default:
                    return string.Empty;
            }
        }

        // ------------------------------------------------------ hidden read-only
        // Kept only for the License tab's automatic Office partial-key
        // read (/dstatus). License Commands rows are copy-only and
        // never run through this (or any) runner.

        internal static Task<Result> RunOfficeAsync(string option, string argument)
        {
            string ospp = FindOspp();
            if (ospp.Length == 0)
            {
                return Task.FromResult(new Result
                {
                    Success = false,
                    Output = OsppNotFoundText()
                });
            }
            string arg = string.IsNullOrEmpty(argument)
                ? "/" + option
                : "/" + option + ":" + argument;
            return RunScriptAsync(ospp, arg, option);
        }

        static Task<Result> RunScriptAsync(string script, string firstArg,
            string optionForLog)
        {
            return Task.Run(() =>
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = CscriptPath,
                        Arguments = "//nologo \"" + script + "\" " + firstArg,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };
                    using (Process process = Process.Start(psi))
                    {
                        if (process == null)
                            return new Result { Success = false, Output = "Could not start cscript.exe." };
                        Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                        Task<string> stderr = process.StandardError.ReadToEndAsync();
                        if (!process.WaitForExit(120000))
                        {
                            try { process.Kill(); } catch (Exception) { }
                            AppLog.Warn("license", "admin option " + optionForLog + " timed out");
                            return new Result
                            {
                                Success = false,
                                Output = "Timed out after 120 seconds; process stopped."
                            };
                        }
                        Task.WaitAll(new Task[] { stdout, stderr }, 5000);
                        string output = Redact((stdout.Result ?? string.Empty) +
                            (stderr.Result ?? string.Empty)).Trim();
                        bool error = output.IndexOf("Error:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            process.ExitCode != 0;
                        AppLog.Info("license", "admin option " + optionForLog +
                            " exit=" + process.ExitCode);
                        return new Result
                        {
                            Success = !error,
                            Output = output.Length > 0 ? output :
                                "Completed with exit code " + process.ExitCode + " (no output)."
                        };
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Warn("license", "admin option " + optionForLog +
                        " failed " + ex.GetType().Name);
                    return new Result
                    {
                        Success = false,
                        Output = "Failed: " + ex.GetType().Name + " - " + ex.Message
                    };
                }
            });
        }
    }

    /// <summary>
    /// Optional owner-entered full-key vault. Windows/Office do not
    /// expose installed full keys (partial last-5 only) and a digital
    /// license may have no full key, so the only full keys this app
    /// can ever show are the OA3 firmware key and keys the owner
    /// types here themselves. Stored DPAPI-encrypted (CurrentUser)
    /// under %APPDATA%\AIO_Tools_ITHelpdesk\license-key-vault.dpapi -
    /// readable only by the same Windows user on the same machine.
    /// Never logged, exported, audited, or included in any report;
    /// show/copy happen only on explicit clicks in the UI.
    /// </summary>
    internal static class LicenseKeyVault {
        internal sealed class Entry {
            public string Label = string.Empty;
            public string Key = string.Empty;
            public string Last5
            {
                get
                {
                    return Key.Length >= 5
                        ? Key.Substring(Key.Length - 5).ToUpperInvariant()
                        : Key;
                }
            }
        }

        static readonly byte[] Entropy =
            Encoding.UTF8.GetBytes("AIO_Tools_ITHelpdesk.license-vault.v1");

        static string VaultPath
        {
            get
            {
                return Path.Combine(SecretProtectionHelper.AppDataFolder,
                    "license-key-vault.dpapi");
            }
        }

        internal static bool IsValidLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label)) return false;
            string trimmed = label.Trim();
            return trimmed.Length <= 60 &&
                trimmed.IndexOfAny(new[] { '\t', '\r', '\n' }) < 0;
        }

        internal static List<Entry> Load()
        {
            List<Entry> entries = new List<Entry>();
            try
            {
                if (!File.Exists(VaultPath)) return entries;
                byte[] blob = File.ReadAllBytes(VaultPath);
                if (blob.Length == 0) return entries;
                byte[] plain = ProtectedData.Unprotect(blob, Entropy,
                    DataProtectionScope.CurrentUser);
                string text = Encoding.UTF8.GetString(plain);
                foreach (string line in text.Split(
                    new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int tab = line.IndexOf('\t');
                    if (tab <= 0) continue;
                    string label = line.Substring(0, tab);
                    string key = line.Substring(tab + 1).Trim();
                    if (LicenseAdminHelper.IsValidKey(key))
                        entries.Add(new Entry { Label = label, Key = key.ToUpperInvariant() });
                }
            }
            catch (Exception ex)
            {
                // Other user/machine or corrupt vault: report empty,
                // never overwrite silently, never log contents.
                AppLog.Warn("license", "key vault unreadable: " + ex.GetType().Name);
                return new List<Entry>();
            }
            return entries;
        }

        internal static void Save(List<Entry> entries)
        {
            Directory.CreateDirectory(SecretProtectionHelper.AppDataFolder);
            if (entries == null || entries.Count == 0)
            {
                if (File.Exists(VaultPath)) File.Delete(VaultPath);
                return;
            }
            StringBuilder sb = new StringBuilder();
            foreach (Entry entry in entries)
                sb.Append(entry.Label.Trim()).Append('\t')
                  .Append(entry.Key.Trim().ToUpperInvariant()).Append("\r\n");
            byte[] blob = ProtectedData.Protect(
                Encoding.UTF8.GetBytes(sb.ToString()), Entropy,
                DataProtectionScope.CurrentUser);
            string temp = VaultPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, blob);
                if (File.Exists(VaultPath)) File.Replace(temp, VaultPath, null);
                else File.Move(temp, VaultPath);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
