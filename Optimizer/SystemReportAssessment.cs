using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Optimizer {
    /// <summary>
    /// Batch G: assessment layer for the comprehensive system report.
    /// Turns collected evidence (SystemReportCollectors) into:
    ///  1. an ISO/IEC 27001:2022 Annex A assessment table,
    ///  2. an ISO/IEC 27005-style risk register (asset / threat /
    ///     vulnerability / likelihood / impact / rating),
    ///  3. a prioritized recommendation roadmap, and
    ///  4. a transparent posture score with stated methodology.
    ///
    /// Honesty rules: a control is Pass/Partial/Fail only when this tool
    /// actually probed evidence for it. Controls that need policy, people,
    /// physical or process evidence are "Not Assessed" - never a fake Pass.
    /// Annex A numbers/titles below were verified against the published
    /// ISO/IEC 27001:2022 Annex A control list (93 controls, themes A.5-A.8;
    /// ISO/IEC 27002:2022 carries the same control set with guidance).
    /// NIST CSF 2.0 categories (GV/ID/PR/DE/RS/RC), NIST SP 800-53 Rev. 5
    /// families, and CIS Controls v8 are frameworks, not ISO standards, and
    /// are labelled as cross-reference mappings only. No CVSS scores are
    /// assigned: this tool has no CVE feed, so severity is the qualitative
    /// likelihood x impact rating defined here, not a CVSS base score.
    /// </summary>
    internal sealed class IsoAssessmentRow {
        public string Control { get; set; }      // e.g. A.8.7
        public string Title { get; set; }
        public string Status { get; set; }       // Pass/Partial/Fail/N/A/Not Assessed
        public string Evidence { get; set; }
        public string Recommendation { get; set; }
        public string FrameworkMap { get; set; } // NIST CSF / SP 800-53 / CIS v8
    }

    internal sealed class RiskItem {
        public string Id { get; set; }
        public string Title { get; set; }
        public string Asset { get; set; }
        public string Threat { get; set; }
        public string Vulnerability { get; set; }
        public int Likelihood { get; set; }  // 1-5
        public int Impact { get; set; }      // 1-5
        public string Evidence { get; set; }
        public string ControlMap { get; set; }
        public string Recommendation { get; set; }
        public string Effort { get; set; }   // Small / Medium / Large

        public int Rating { get { return Likelihood * Impact; } }

        public string Band
        {
            get
            {
                int rating = Rating;
                if (rating >= 15) return "Critical";
                if (rating >= 10) return "High";
                if (rating >= 5) return "Medium"; // key; display localized in renderer
                return "Low";
            }
        }
    }

    internal sealed class PostureScore {
        public int Score { get; set; }           // 0-100, renormalized
        public string Grade { get; set; }
        public List<string> Components { get; set; }
        public string Methodology { get; set; }

        public PostureScore()
        {
            Components = new List<string>();
            Methodology = string.Empty;
            Grade = "Not scored";
        }
    }

    internal sealed class SystemReportAssessment {
        public List<IsoAssessmentRow> IsoRows { get; set; }
        public List<RiskItem> Risks { get; set; }
        public PostureScore Score { get; set; }
        public int CisPass { get; set; }
        public int CisTotal { get; set; }

        public SystemReportAssessment()
        {
            IsoRows = new List<IsoAssessmentRow>();
            Risks = new List<RiskItem>();
            Score = new PostureScore();
        }
    }

    internal static class SystemReportAssessor {
        // Report language for this assessment run (EN/VN full; other app
        // languages fall back to English - see ComputerHealthReport).
        static bool _vn;
        static string T(string en, string vn) { return _vn ? vn : en; }
        internal static SystemReportAssessment Assess(
            SystemReportData data,
            List<ReportPolicyRow> policyRows,
            List<string> blockedExtensions,
            List<string> blockedInterpreters,
            List<string> blockedLolBins,
            int customHostsCount,
            YaraScannerHelper.ScanResult yara, bool vietnamese)
        {
            _vn = vietnamese;
            SystemReportAssessment result = new SystemReportAssessment();
            if (data == null) data = new SystemReportData();
            if (policyRows == null) policyRows = new List<ReportPolicyRow>();

            // Batch 2: N/A items (service not installed / probe error) are
            // excluded from the denominator, never counted as PASS or FAIL.
            result.CisTotal = data.Cis.Count(c => !c.IsNotApplicable);
            result.CisPass = data.Cis.Count(c => !c.IsNotApplicable && c.IsCompliant);
            double cisPercent = result.CisTotal > 0
                ? result.CisPass * 100.0 / result.CisTotal : -1;

            BuildRisks(result, data, policyRows, customHostsCount, yara, cisPercent);
            BuildIsoRows(result, data, policyRows, blockedExtensions,
                blockedInterpreters, blockedLolBins, yara, cisPercent);
            result.Score = ComputeScore(result, data, cisPercent);
            return result;
        }

        // ------------------------------------------------------------ risks

        static void BuildRisks(SystemReportAssessment result, SystemReportData data,
            List<ReportPolicyRow> policyRows, int customHostsCount,
            YaraScannerHelper.ScanResult yara, double cisPercent)
        {
            List<RiskItem> risks = new List<RiskItem>();
            SecurityPosture sec = data.Security;

            if (yara != null && yara.Findings.Count > 0)
            {
                risks.Add(Risk(T("YARA rule match(es) need investigation", "Có kết quả khớp luật YARA cần điều tra"),
                    T("Endpoint files/process memory", "Tệp/bộ nhớ tiến trình trên máy"),
                    T("Malware or attacker tooling matching an IOC rule", "Mã độc hoặc công cụ tấn công khớp luật IOC"),
                    yara.Findings.Count + T(" YARA match(es) on ", " kết quả khớp YARA trên ") + yara.TargetsDescription,
                    4, 5,
                    T("YARA findings in Section 7 (rule, target, SHA-256). A match is an indicator, not proof of compromise.", "Kết quả YARA ở Mục 7 (luật, đối tượng, SHA-256). Khớp là dấu hiệu, không phải bằng chứng đã bị xâm nhập."),
                    "A.8.7 / A.5.24; NIST CSF DE.CM, RS.MA; CIS Control 10",
                    T("Isolate the matched file(s) from execution, scan with updated antivirus/EDR, check the SHA-256 against your threat-intel source, and follow your incident process before deleting evidence.", "Cách ly tệp khớp khỏi việc thực thi, quét bằng antivirus/EDR đã cập nhật, đối chiếu SHA-256 với nguồn threat-intel, và tuân theo quy trình sự cố trước khi xóa bằng chứng."),
                    T("Medium", "Trung bình")));
            }

            if (sec.DefenderRealTimeOn == false &&
                sec.AntivirusPresent != true)
            {
                risks.Add(Risk(T("No active real-time antimalware protection detected", "Không phát hiện bảo vệ chống mã độc thời gian thực đang hoạt động"),
                    T("Endpoint operating system and user files", "Hệ điều hành và tệp người dùng trên máy"),
                    T("Malware execution without real-time blocking", "Mã độc thực thi mà không bị chặn thời gian thực"),
                    T("Defender real-time protection is OFF and no registered antivirus was found", "Bảo vệ thời gian thực của Defender đang TẮT và không tìm thấy antivirus đã đăng ký"),
                    4, 5, sec.DefenderText + " " + sec.AntivirusText,
                    "A.8.7; NIST CSF PR.PS, DE.CM; CIS Control 10",
                    T("Enable Microsoft Defender real-time protection (or confirm the managed third-party antivirus is primary and healthy), update signatures, then run a full scan.", "Bật bảo vệ thời gian thực của Microsoft Defender (hoặc xác nhận antivirus bên thứ ba được quản lý là chính và khỏe), cập nhật chữ ký, rồi quét toàn bộ."),
                    T("Small", "Nhỏ")));
            }
            else if (sec.DefenderRealTimeOn == false)
            {
                risks.Add(Risk(T("Defender real-time protection off (third-party AV present)", "Bảo vệ thời gian thực của Defender tắt (có AV bên thứ ba)"),
                    T("Endpoint operating system", "Hệ điều hành trên máy"),
                    T("Protection gap if the third-party antivirus is unhealthy", "Khoảng trống bảo vệ nếu antivirus bên thứ ba không khỏe"),
                    T("Defender is passive/off while another antivirus is registered", "Defender ở chế độ thụ động/tắt trong khi antivirus khác đã đăng ký"),
                    2, 4, sec.DefenderText + " " + sec.AntivirusText,
                    "A.8.7; NIST CSF PR.PS; CIS Control 10",
                    T("Confirm the registered antivirus is the managed primary product, its real-time protection is on, and signatures are current.", "Xác nhận antivirus đã đăng ký là sản phẩm chính được quản lý, bảo vệ thời gian thực đang bật và chữ ký mới nhất."),
                    T("Small", "Nhỏ")));
            }

            if (sec.FirewallAllOn == false)
            {
                risks.Add(Risk(T("Windows Firewall profile disabled", "Hồ sơ Windows Firewall bị tắt"),
                    T("Network-facing services on this endpoint", "Dịch vụ hướng mạng trên máy này"),
                    T("Unsolicited inbound network connections", "Kết nối mạng đến không mong muốn"),
                    T("At least one firewall profile (Domain/Private/Public) is OFF", "Ít nhất một hồ sơ tường lửa (Domain/Private/Public) đang TẮT"),
                    4, 4, string.Join("; ", sec.FirewallProfiles.ToArray()),
                    "A.8.20; NIST CSF PR.PS; CIS Control 4",
                    T("Turn on all three Windows Defender Firewall profiles unless a managed third-party firewall replaces them; then re-check listening ports in Section 6.", "Bật cả ba hồ sơ Windows Defender Firewall trừ khi tường lửa bên thứ ba được quản lý thay thế; sau đó kiểm tra lại cổng đang lắng nghe ở Mục 6."),
                    T("Small", "Nhỏ")));
            }

            if (sec.BitLockerProtected == false)
            {
                risks.Add(Risk(T("Disk encryption protection not on", "Bảo vệ mã hóa ổ đĩa chưa bật"),
                    T("Data at rest on local volumes", "Dữ liệu lưu trên ổ đĩa cục bộ"),
                    T("Laptop theft / offline disk reading", "Mất laptop / đọc ổ đĩa ngoại tuyến"),
                    T("No BitLocker-protected volume was detected", "Không phát hiện ổ đĩa được BitLocker bảo vệ"),
                    3, 5, string.Join("; ", sec.BitLockerVolumes.ToArray()),
                    "A.8.24; NIST CSF PR.DS; CIS Control 3",
                    T("Enable BitLocker on the OS volume with TPM (+PIN where policy requires), escrow the recovery key in your approved store, and verify protection status is ON.", "Bật BitLocker cho ổ hệ điều hành với TPM (+PIN nếu chính sách yêu cầu), lưu khóa khôi phục vào kho được phê duyệt, và xác minh trạng thái bảo vệ đang BẬT."),
                    T("Medium", "Trung bình")));
            }

            if (sec.SecureBootOn == false)
            {
                risks.Add(Risk(T("UEFI Secure Boot disabled", "UEFI Secure Boot bị tắt"),
                    T("Boot chain / firmware trust", "Chuỗi khởi động / độ tin cậy firmware"),
                    T("Bootkit or unsigned boot loader persistence", "Bootkit hoặc bộ nạp khởi động không ký tồn tại dai dẳng"),
                    T("UEFISecureBootEnabled is 0", "UEFISecureBootEnabled bằng 0"),
                    2, 5, sec.SecureBootText,
                    "A.8.24 / A.8.9; NIST CSF PR.PS; CIS Control 4",
                    T("Enable Secure Boot in UEFI firmware (restore factory keys if needed) and confirm the OS still boots; record any exception for unsigned drivers/tools.", "Bật Secure Boot trong firmware UEFI (khôi phục khóa nhà máy nếu cần) và xác nhận hệ điều hành vẫn khởi động; ghi lại ngoại lệ cho driver/công cụ không ký."),
                    T("Medium", "Trung bình")));
            }

            if (sec.UacOn == false)
            {
                risks.Add(Risk(T("User Account Control disabled", "User Account Control bị tắt"),
                    T("Administrative privilege boundary", "Ranh giới đặc quyền quản trị"),
                    T("Silent privilege escalation by malware or scripts", "Mã độc hoặc script leo thang đặc quyền âm thầm"),
                    T("EnableLUA is 0", "EnableLUA bằng 0"),
                    4, 4, sec.UacText,
                    "A.8.2 / A.5.15; NIST CSF PR.AA; CIS Controls 5, 6",
                    T("Set EnableLUA=1 (CIS 2.3.17.1 in this tool), reboot, and use a standard account for daily work.", "Đặt EnableLUA=1 (CIS 2.3.17.1 trong công cụ này), khởi động lại, và dùng tài khoản thường cho công việc hằng ngày."),
                    T("Small", "Nhỏ")));
            }

            foreach (ReportPolicyRow row in policyRows)
            {
                if (!row.IsApplied || !row.IsSecurityExceptionWhenApplied) continue;
                risks.Add(Risk(T("Security exception applied: ", "Ngoại lệ bảo mật đã áp dụng: ") + row.ControlName,
                    T("Endpoint protection baseline", "Chuẩn bảo vệ máy trạm"),
                    T("Weakened default Windows protection", "Bảo vệ mặc định của Windows bị làm yếu"),
                    row.ControlName + T(" is applied in this tool's policy state", " đang được áp dụng trong trạng thái chính sách của công cụ này"),
                    row.IsoControl == "A.8.8" ? 4 : 3, 4,
                    T("Policy row in Section 7 (", "Hàng chính sách ở Mục 7 (") + row.IsoControl + ", " + row.CisRef + ").",
                    row.IsoControl + "; NIST CSF PR.PS; CIS Control 4",
                    T("Remove the exception unless a documented, approved compensating control exists; record the risk acceptance with an expiry date.", "Gỡ ngoại lệ trừ khi có biện pháp bù trừ được ghi chép và phê duyệt; ghi lại việc chấp nhận rủi ro kèm ngày hết hạn."),
                    T("Small", "Nhỏ")));
            }

            foreach (CisBenchmarkHelper.CisControl control in data.Cis)
            {
                if (control.IsCompliant || control.IsNotApplicable) continue;
                // RiskLevel is canonical English data in both languages.
                int likelihood = control.RiskLevel == "High" ? 4
                    : control.RiskLevel == "Medium" ? 3 : 2;
                int impact = control.RiskLevel == "High" ? 4
                    : control.RiskLevel == "Medium" ? 3 : 2;
                risks.Add(Risk(T("CIS Benchmark check failed: ", "Kiểm tra CIS Benchmark không đạt: ") +
                    CisBenchmarkHelper.TitleText(control, _vn),
                    T("Endpoint configuration", "Cấu hình máy trạm"),
                    T("Attack technique the CIS check is designed to block", "Kỹ thuật tấn công mà kiểm tra CIS được thiết kế để chặn"),
                    "CIS " + control.CisId + " (" + control.Level + T(") current value: ", ") giá trị hiện tại: ") +
                        (string.IsNullOrEmpty(control.CurrentValueText)
                            ? T("not compliant", "không tuân thủ") : control.CurrentValueText),
                    likelihood, impact,
                    T("Section 3, CIS ", "Mục 3, CIS ") + control.CisId + T(" at ", " tại ") + control.RegistryDisplayPath +
                        T(". Impact note: ", ". Ghi chú tác động: ") +
                        CisBenchmarkHelper.ImpactText(control, _vn),
                    "A.8.9; NIST CSF PR.PS; CIS Control 4 (Secure Configuration)",
                    T("Apply CIS ", "Áp dụng CIS ") + control.CisId + T(" from the CIS Benchmark panel after reading its impact comment, create a restore point first, and re-probe.", " từ bảng CIS Benchmark sau khi đọc ghi chú tác động, tạo điểm khôi phục trước, rồi kiểm tra lại."),
                    T("Small", "Nhỏ")));
            }

            List<NetworkMonitor.ListeningPort> exposed = data.Listening
                .Where(p => IsRiskyPort(p.Port) && !IsLoopback(p.Address))
                .ToList();
            if (exposed.Count > 0)
            {
                string detail = string.Join("; ", exposed.Take(8)
                    .Select(p => p.Protocol + " " + p.Address + ":" + p.Port +
                        " (" + p.ProcessName + " PID " + p.ProcessId + ")").ToArray());
                risks.Add(Risk(T("Sensitive service port(s) listening beyond loopback", "Cổng dịch vụ nhạy cảm đang lắng nghe ngoài loopback"),
                    T("Network services on this endpoint", "Dịch vụ mạng trên máy này"),
                    T("Remote exploitation or credential attack against exposed services (e.g. SMB/RDP/remote admin)", "Khai thác từ xa hoặc tấn công thông tin đăng nhập vào dịch vụ lộ diện (vd SMB/RDP/quản trị từ xa)"),
                    exposed.Count + T(" sensitive listening endpoint(s) not bound to loopback", " điểm cuối lắng nghe nhạy cảm không gắn với loopback"),
                    3, 4, detail + T(" - full list in Section 6.", " - danh sách đầy đủ ở Mục 6."),
                    "A.8.20 / A.8.21; NIST CSF PR.PS; CIS Controls 4, 13",
                    T("Confirm each service is required, patch it, restrict it with firewall scope rules to admin subnets, and disable legacy protocols (SMBv1/Telnet) if present.", "Xác nhận từng dịch vụ là cần thiết, vá lỗi, giới hạn bằng luật tường lửa theo phạm vi mạng quản trị, và tắt giao thức cũ (SMBv1/Telnet) nếu có."),
                    T("Medium", "Trung bình")));
            }

            int enabledAdmins = data.Accounts.Count(a => a.IsAdministrator && !a.Disabled);
            if (enabledAdmins > 2)
            {
                risks.Add(Risk(T("Many enabled local administrator accounts", "Nhiều tài khoản quản trị cục bộ đang bật"),
                    T("Local privileged accounts", "Tài khoản đặc quyền cục bộ"),
                    T("Credential theft or misuse of standing admin rights", "Đánh cắp thông tin đăng nhập hoặc lạm dụng quyền quản trị thường trực"),
                    enabledAdmins + T(" enabled account(s) in the local Administrators group", " tài khoản đang bật trong nhóm Administrators cục bộ"),
                    3, 4,
                    T("Account list in Section 7 (membership by group name; localized Windows may under-report).", "Danh sách tài khoản ở Mục 7 (thành viên theo tên nhóm; Windows bản địa hóa có thể báo thiếu)."),
                    "A.8.2 / A.5.15; NIST CSF PR.AA; CIS Controls 5, 6",
                    T("Remove standing admin membership that is not required, disable unused accounts, and use just-in-time elevation (e.g. LAPS-managed local admin) per your policy.", "Gỡ thành viên quản trị thường trực không cần thiết, tắt tài khoản không dùng, và dùng nâng quyền đúng lúc (vd quản trị cục bộ do LAPS quản lý) theo chính sách."),
                    T("Medium", "Trung bình")));
            }

            DateTime newestHotfix = DateTime.MinValue;
            foreach (HotfixItem hotfix in data.Hotfixes)
            {
                DateTime parsed = SystemReportCollectors.ParseLooseDate(hotfix.InstalledOn);
                if (parsed > newestHotfix) newestHotfix = parsed;
            }
            if (newestHotfix != DateTime.MinValue &&
                newestHotfix < DateTime.Now.AddDays(-60))
            {
                risks.Add(Risk(T("No recent Windows update recorded (possible patch lag)", "Không ghi nhận bản cập nhật Windows gần đây (có thể chậm vá lỗi)"),
                    T("Operating system vulnerabilities", "Lỗ hổng hệ điều hành"),
                    T("Exploitation of patched-elsewhere Windows flaws", "Khai thác lỗ hổng Windows đã được vá ở nơi khác"),
                    T("Newest Win32_QuickFixEngineering InstalledOn is ", "InstalledOn mới nhất của Win32_QuickFixEngineering là ") +
                        newestHotfix.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    3, 4,
                    T("Update list in Section 4. Note: this class lists CBS updates only, so confirm in Windows Update history before concluding.", "Danh sách cập nhật ở Mục 4. Lưu ý: lớp này chỉ liệt kê cập nhật CBS, hãy xác nhận trong lịch sử Windows Update trước khi kết luận."),
                    "A.8.8; NIST CSF ID.RA, PR.PS; CIS Control 7",
                    T("Run Windows Update, install pending security updates, reboot if required, and check for update-service errors if nothing installs.", "Chạy Windows Update, cài các bản cập nhật bảo mật đang chờ, khởi động lại nếu cần, và kiểm tra lỗi dịch vụ cập nhật nếu không cài được gì."),
                    T("Small", "Nhỏ")));
            }

            int noPublisher = data.Software.Count(s =>
                string.IsNullOrWhiteSpace(s.Publisher));
            if (data.SoftwareTotal > 0 && noPublisher >= 5)
            {
                risks.Add(Risk(T("Installed software with no publisher recorded", "Phần mềm đã cài không ghi nhà phát hành"),
                    T("Software inventory quality", "Chất lượng kiểm kê phần mềm"),
                    T("Unapproved or unsupported software staying invisible to patching", "Phần mềm chưa phê duyệt hoặc không còn hỗ trợ bị ẩn khỏi việc vá lỗi"),
                    noPublisher + T(" of the listed program(s) have no Publisher value in the uninstall registry", " chương trình trong danh sách không có giá trị Publisher trong registry gỡ cài đặt"),
                    2, 3,
                    T("Software table in Section 4. This is an inventory-quality observation, not proof the software is unsafe or outdated (no version feed is available offline).", "Bảng phần mềm ở Mục 4. Đây là quan sát về chất lượng kiểm kê, không phải bằng chứng phần mềm không an toàn hay lỗi thời (không có nguồn phiên bản ngoại tuyến)."),
                    "A.5.9 / A.8.19; NIST CSF ID.AM; CIS Control 2",
                    T("Review each program: keep and document it, update it from the vendor, or uninstall it. Record the approved-software decision.", "Rà soát từng chương trình: giữ và ghi chép, cập nhật từ nhà cung cấp, hoặc gỡ cài đặt. Ghi lại quyết định phần mềm được phê duyệt."),
                    T("Medium", "Trung bình")));
            }

            if (data.ProcessObservationCount > 0)
            {
                risks.Add(Risk(T("Running process observations to review", "Quan sát tiến trình đang chạy cần rà soát"),
                    T("Running code on this endpoint", "Mã đang chạy trên máy này"),
                    T("User-writable-path execution or unsigned tooling", "Thực thi từ đường dẫn người dùng ghi được hoặc công cụ không ký"),
                    data.ProcessObservationCount +
                        T(" process(es) flagged (user-writable path, no publisher text, or path not exposed)", " tiến trình bị gắn cờ (đường dẫn người dùng ghi được, không có thông tin nhà phát hành, hoặc đường dẫn không lộ diện)"),
                    2, 3,
                    T("Process table in Section 5. Legitimate updaters/per-user apps also run from AppData; signer chain was not verified.", "Bảng tiến trình ở Mục 5. Trình cập nhật/ứng dụng theo người dùng hợp lệ cũng chạy từ AppData; chuỗi người ký chưa được xác minh."),
                    "A.8.7 / A.8.16; NIST CSF DE.CM; CIS Control 10",
                    T("Spot-check flagged processes you do not recognize: verify publisher/signature in file Properties, scan the file, and remove unknown persistence (startup/tasks).", "Kiểm tra điểm các tiến trình bị gắn cờ mà bạn không nhận ra: xác minh nhà phát hành/chữ ký trong Thuộc tính tệp, quét tệp, và gỡ cơ chế tồn tại dai dẳng không rõ (khởi động/tác vụ)."),
                    T("Small", "Nhỏ")));
            }

            int startupFlagged = data.Startup.Count(s =>
                !string.IsNullOrEmpty(s.Observation));
            if (startupFlagged > 0)
            {
                risks.Add(Risk(T("Startup item(s) launching from user-writable folders", "Mục khởi động chạy từ thư mục người dùng ghi được"),
                    T("Logon persistence", "Tồn tại dai dẳng khi đăng nhập"),
                    T("Malware persistence or unwanted auto-start software", "Mã độc tồn tại dai dẳng hoặc phần mềm tự khởi động không mong muốn"),
                    startupFlagged + T(" startup item(s) flagged in Section 5", " mục khởi động bị gắn cờ ở Mục 5"),
                    2, 3,
                    T("Startup table in Section 5 (Run keys + Startup folders).", "Bảng khởi động ở Mục 5 (khóa Run + thư mục Startup)."),
                    "A.8.9 / A.8.16; NIST CSF PR.PS, DE.CM; CIS Control 4",
                    T("Verify each flagged item belongs to approved software; disable/remove unknown entries and scan the target file.", "Xác minh từng mục bị gắn cờ thuộc phần mềm được phê duyệt; tắt/gỡ mục không rõ và quét tệp đích."),
                    T("Small", "Nhỏ")));
            }

            if (customHostsCount > 0)
            {
                risks.Add(Risk(T("Custom HOSTS file overrides present", "Có ghi đè tùy chỉnh trong tệp HOSTS"),
                    T("Name resolution integrity", "Tính toàn vẹn phân giải tên"),
                    T("DNS redirection bypassing normal resolvers", "Chuyển hướng DNS bỏ qua trình phân giải thông thường"),
                    customHostsCount + T(" non-comment HOSTS entr(ies)", " mục HOSTS không phải chú thích"),
                    2, 3,
                    T("HOSTS entries in Section 6 (redaction may mask addresses).", "Mục HOSTS ở Mục 6 (che giấu có thể ẩn địa chỉ)."),
                    "A.8.20; NIST CSF PR.PS; CIS Control 4",
                    T("Confirm every override is documented and still needed; remove stale or unknown entries.", "Xác nhận mọi ghi đè đều được ghi chép và còn cần thiết; gỡ mục cũ hoặc không rõ."),
                    T("Small", "Nhỏ")));
            }

            foreach (DeviceDriverHelper.HealthAlertItem alert in data.Health)
            {
                if (alert.Severity == "Error")
                {
                    risks.Add(Risk(T("Health error: ", "Lỗi sức khỏe: ") + alert.Area,
                        T("Endpoint availability / data safety", "Tính sẵn sàng của máy / an toàn dữ liệu"),
                        T("Failure or data loss if the condition worsens", "Hỏng hóc hoặc mất dữ liệu nếu tình trạng xấu đi"),
                        alert.Summary,
                        3, 4, alert.Area + ": " + alert.Summary + " (" + alert.Details + ")",
                        "A.5.30; NIST CSF PR.IR; CIS Control 11",
                        T("Act on the health item now (free disk space / replace failing hardware / fix the device), then re-run the report.", "Xử lý mục sức khỏe ngay (giải phóng dung lượng ổ / thay phần cứng sắp hỏng / sửa thiết bị), rồi chạy lại báo cáo."),
                        T("Medium", "Trung bình")));
                }
            }

            foreach (HardwareDiagnosticsHelper.DiagnosticResult diag in data.Diagnostics)
            {
                if (diag.ResultStatus == HardwareDiagnosticsHelper.Status.Fail)
                {
                    risks.Add(Risk(T("Diagnostic failure: ", "Chẩn đoán thất bại: ") + diag.TestName,
                        T("Hardware reliability", "Độ tin cậy phần cứng"),
                        T("Disk/battery failure and data loss", "Hỏng ổ đĩa/pin và mất dữ liệu"),
                        diag.Metric,
                        3, 5, diag.Category + " / " + diag.TestName + ": " +
                            diag.Metric + " - " + diag.Detail,
                        "A.5.30; NIST CSF PR.IR; CIS Control 11",
                        T("Back up user data immediately, run the vendor diagnostic, and plan hardware replacement.", "Sao lưu dữ liệu người dùng ngay, chạy chẩn đoán của nhà sản xuất, và lên kế hoạch thay phần cứng."),
                        T("Medium", "Trung bình")));
                }
            }

            int bugchecks = data.History.Count(h =>
                h.Category != null &&
                h.Category.IndexOf("Bugcheck", StringComparison.OrdinalIgnoreCase) >= 0);
            int shutdowns = data.History.Count(h =>
                h.Category != null &&
                h.Category.IndexOf("Shutdown", StringComparison.OrdinalIgnoreCase) >= 0);
            if (bugchecks > 0 || shutdowns >= 3)
            {
                risks.Add(Risk(T("Crash / unexpected-shutdown history (30 days)", "Lịch sử treo máy / tắt bất ngờ (30 ngày)"),
                    T("Endpoint availability", "Tính sẵn sàng của máy"),
                    T("Recurring driver, hardware or power fault", "Lỗi driver, phần cứng hoặc nguồn điện lặp lại"),
                    bugchecks + T(" bugcheck(s), ", " lần bugcheck, ") + shutdowns +
                        T(" unexpected shutdown event(s) in the last 30 days", " sự kiện tắt bất ngờ trong 30 ngày qua"),
                    3, 3,
                    T("Reliability timeline in Section 8.", "Dòng thời gian độ tin cậy ở Mục 8."),
                    "A.5.30 / A.8.16; NIST CSF PR.IR, DE.CM",
                    T("Check the newest crash dump/driver updates, disk health and power supply; correlate with recent driver or Windows updates.", "Kiểm tra bản dump treo máy mới nhất/cập nhật driver, sức khỏe ổ đĩa và nguồn điện; đối chiếu với cập nhật driver hoặc Windows gần đây."),
                    T("Medium", "Trung bình")));
            }

            if (cisPercent >= 0 && cisPercent < 50 && data.Cis.Count > 0)
            {
                risks.Add(Risk(T("Overall CIS Benchmark compliance is low", "Mức tuân thủ CIS Benchmark tổng thể thấp"),
                    T("Endpoint configuration baseline", "Chuẩn cấu hình máy trạm"),
                    T("Multiple known hardening gaps at once", "Nhiều khoảng trống tăng cường bảo mật đã biết cùng lúc"),
                    T("Only ", "Chỉ ") + result.CisPass + "/" + result.CisTotal +
                        T(" probed CIS controls pass", " kiểm tra CIS đã dò đạt"),
                    4, 3,
                    T("CIS detail in Section 3. This is a subset (19 checks), not the full CIS Benchmark.", "Chi tiết CIS ở Mục 3. Đây là tập con (19 kiểm tra), không phải toàn bộ CIS Benchmark."),
                    "A.8.9; NIST CSF PR.PS; CIS Control 4",
                    T("Work through Section 3 failures in Risk order (High first), with a restore point, then re-probe.", "Xử lý các mục không đạt ở Mục 3 theo thứ tự Rủi ro (Cao trước), kèm điểm khôi phục, rồi kiểm tra lại."),
                    T("Medium", "Trung bình")));
            }

            risks = risks
                .OrderByDescending(r => r.Rating)
                .ThenByDescending(r => r.Impact)
                .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
            for (int i = 0; i < risks.Count; i++)
                risks[i].Id = "R-" + (i + 1).ToString("00", CultureInfo.InvariantCulture);
            result.Risks = risks;
        }

        static RiskItem Risk(string title, string asset, string threat,
            string vulnerability, int likelihood, int impact, string evidence,
            string controlMap, string recommendation, string effort)
        {
            return new RiskItem
            {
                Title = title,
                Asset = asset,
                Threat = threat,
                Vulnerability = vulnerability,
                Likelihood = likelihood,
                Impact = impact,
                Evidence = evidence,
                ControlMap = controlMap,
                Recommendation = recommendation,
                Effort = effort
            };
        }

        static bool IsLoopback(string address)
        {
            if (string.IsNullOrEmpty(address)) return false;
            return address == "127.0.0.1" || address == "::1" ||
                   address.StartsWith("127.", StringComparison.Ordinal);
        }

        static bool IsRiskyPort(int port)
        {
            // Well-known remote-admin / file-sharing / legacy ports. A
            // listening entry is an observation to confirm, not a finding
            // that the service is vulnerable.
            switch (port)
            {
                case 21:   // FTP
                case 23:   // Telnet
                case 135:  // RPC endpoint mapper
                case 139:  // NetBIOS session
                case 445:  // SMB
                case 1433: // SQL Server
                case 3389: // RDP
                case 5900: // VNC
                case 5985: // WinRM HTTP
                case 5986: // WinRM HTTPS
                    return true;
                default:
                    return false;
            }
        }

        // -------------------------------------------------------- ISO table

        static void BuildIsoRows(SystemReportAssessment result, SystemReportData data,
            List<ReportPolicyRow> policyRows,
            List<string> blockedExtensions, List<string> blockedInterpreters,
            List<string> blockedLolBins,
            YaraScannerHelper.ScanResult yara, double cisPercent)
        {
            SecurityPosture sec = data.Security;
            List<IsoAssessmentRow> rows = new List<IsoAssessmentRow>();
            int exceptions = policyRows.Count(r =>
                r.IsApplied && r.IsSecurityExceptionWhenApplied);
            int enabledAdmins = data.Accounts.Count(a =>
                a.IsAdministrator && !a.Disabled);
            int blockTotal = (blockedExtensions == null ? 0 : blockedExtensions.Count) +
                             (blockedInterpreters == null ? 0 : blockedInterpreters.Count) +
                             (blockedLolBins == null ? 0 : blockedLolBins.Count);

            rows.Add(Row("A.5.9", T("Inventory of information and other associated assets", "Kiểm kê thông tin và tài sản liên quan khác"),
                data.Asset == null ? "Not Assessed"
                    : data.SoftwareTotal > 0 ? "Pass" : "Partial",
                data.Asset == null
                    ? T("Asset collector failed; see collector notes.", "Bộ thu thập tài sản thất bại; xem ghi chú bộ thu thập.")
                    : T("Asset ", "Tài sản ") + data.Asset.AssetIdShort + " (" + data.Asset.AssetIdBasis +
                      T("), hardware/network inventory and ", "), kiểm kê phần cứng/mạng và ") + data.SoftwareTotal +
                      T(" installed program(s) in Section 4.", " chương trình đã cài ở Mục 4."),
                T("Keep the inventory current (weekly scheduled report), assign an owner/department, and review unknown software.", "Giữ kiểm kê cập nhật (báo cáo hẹn giờ hằng tuần), gán người/bộ phận phụ trách, và rà soát phần mềm không rõ."),
                "NIST CSF ID.AM; SP 800-53 CM-8; CIS Controls 1, 2; ISO/IEC 20000-1 Clause 8.2 asset management"));

            rows.Add(Row("A.5.15", T("Access control", "Kiểm soát truy cập"),
                sec.UacOn == false ? "Fail"
                    : sec.UacOn == true && enabledAdmins <= 2 ? "Pass"
                    : sec.UacOn == true ? "Partial" : "Not Assessed",
                sec.UacText + T(" Enabled local administrators detected: ", " Quản trị viên cục bộ đang bật phát hiện: ") + enabledAdmins +
                    T(" (group-name based; localized Windows may under-report).", " (theo tên nhóm; Windows bản địa hóa có thể báo thiếu)."),
                T("Daily work on a standard account, UAC on, minimal standing local admins.", "Công việc hằng ngày bằng tài khoản thường, bật UAC, tối thiểu quản trị viên cục bộ thường trực."),
                "NIST CSF PR.AA; SP 800-53 AC family; CIS Controls 5, 6"));

            rows.Add(Row("A.5.24",
                T("Information security incident management planning and preparation", "Lập kế hoạch và chuẩn bị quản lý sự cố an toàn thông tin"),
                "Not Assessed",
                T("This endpoint tool can triage (YARA Section 7, history Section 8) but holds no evidence of your incident plan, roles or exercises.", "Công cụ máy trạm này có thể phân loại (YARA Mục 7, lịch sử Mục 8) nhưng không có bằng chứng về kế hoạch sự cố, vai trò hay diễn tập của bạn."),
                T("Assess separately against your incident management plan; use this report as endpoint evidence during an incident.", "Đánh giá riêng theo kế hoạch quản lý sự cố; dùng báo cáo này làm bằng chứng máy trạm trong sự cố."),
                "NIST CSF RS.MA; SP 800-53 IR family; CIS Control 17"));

            bool restoreDisabled = policyRows.Any(r =>
                r.IsApplied && r.ControlName.IndexOf("System Restore",
                    StringComparison.OrdinalIgnoreCase) >= 0);
            rows.Add(Row("A.5.30", T("ICT readiness for business continuity", "Sẵn sàng ICT cho tính liên tục kinh doanh"),
                restoreDisabled ? "Fail" : "Partial",
                restoreDisabled
                    ? T("System Restore/VSS is disabled by policy exception; backup state itself is not collected.", "System Restore/VSS bị tắt do ngoại lệ chính sách; trạng thái sao lưu không được thu thập.")
                    : T("No restore exception detected, but backup jobs/restore tests are not collected by this tool, so readiness cannot be marked Pass.", "Không phát hiện ngoại lệ khôi phục, nhưng tác vụ sao lưu/kiểm tra khôi phục không được công cụ này thu thập, nên không thể đánh dấu Đạt cho mức sẵn sàng."),
                T("Prove a recent backup and a test restore; keep System Restore or an equivalent recovery path enabled.", "Chứng minh bản sao lưu gần đây và khôi phục thử; giữ System Restore hoặc đường khôi phục tương đương đang bật."),
                "NIST CSF RC.RP, PR.IR; SP 800-53 CP family; CIS Control 11"));

            rows.Add(Row("A.8.1", T("User endpoint devices", "Thiết bị đầu cuối người dùng"),
                cisPercent < 0 ? "Not Assessed"
                    : cisPercent >= 80 && sec.FirewallAllOn != false ? "Pass"
                    : cisPercent >= 50 ? "Partial" : "Fail",
                cisPercent < 0
                    ? T("CIS probe did not run.", "Dò CIS chưa chạy.")
                    : T("CIS subset ", "Tập con CIS ") + result.CisPass + "/" + result.CisTotal +
                      T(" pass; Defender/firewall/encryption detail in Section 7.", " đạt; chi tiết Defender/tường lửa/mã hóa ở Mục 7."),
                T("Close CIS failures and protection gaps in Sections 3 and 7.", "Đóng các mục CIS không đạt và khoảng trống bảo vệ ở Mục 3 và 7."),
                "NIST CSF PR.PS; SP 800-53 CM family; CIS Control 4"));

            rows.Add(Row("A.8.2", T("Privileged access rights", "Quyền truy cập đặc quyền"),
                sec.UacOn == false ? "Fail"
                    : enabledAdmins > 2 ? "Partial"
                    : sec.UacOn == true ? "Pass" : "Not Assessed",
                "UAC: " + sec.UacText + T(" Enabled local admins: ", " Quản trị viên cục bộ đang bật: ") + enabledAdmins + ".",
                T("Least privilege: remove standing admin rights, manage the local admin password (e.g. LAPS).", "Đặc quyền tối thiểu: gỡ quyền quản trị thường trực, quản lý mật khẩu quản trị cục bộ (vd LAPS)."),
                "NIST CSF PR.AA; SP 800-53 AC-6; CIS Controls 5, 6"));

            string malwareStatus;
            if (yara != null && yara.Findings.Count > 0) malwareStatus = "Partial";
            else if (sec.DefenderRealTimeOn == true || sec.AntivirusPresent == true)
                malwareStatus = "Pass";
            else if (sec.DefenderRealTimeOn == false) malwareStatus = "Fail";
            else malwareStatus = "Not Assessed";
            rows.Add(Row("A.8.7", T("Protection against malware", "Bảo vệ chống mã độc"),
                malwareStatus,
                sec.DefenderText + " " + sec.AntivirusText + T(" Execution-control blocks configured: ", " Chặn kiểm soát thực thi đã cấu hình: ") +
                    blockTotal + T(". YARA: ", ". YARA: ") + (yara == null
                        ? T("no scan attached to this report.", "không có lần quét nào đính kèm báo cáo này.")
                        : yara.Findings.Count + T(" match(es).", " kết quả khớp.")),
                T("Keep real-time protection on and signatures current; investigate any YARA match; review execution-control coverage.", "Giữ bảo vệ thời gian thực bật và chữ ký mới nhất; điều tra mọi kết quả khớp YARA; rà soát phạm vi kiểm soát thực thi."),
                "NIST CSF PR.PS, DE.CM; SP 800-53 SI family; CIS Control 10"));

            bool updatesDisabled = policyRows.Any(r =>
                r.IsApplied && r.ControlName.IndexOf("Automatic Windows Updates",
                    StringComparison.OrdinalIgnoreCase) >= 0);
            rows.Add(Row("A.8.8", T("Management of technical vulnerabilities", "Quản lý lỗ hổng kỹ thuật"),
                updatesDisabled ? "Fail"
                    : data.Hotfixes.Count > 0 ? "Partial" : "Not Assessed",
                updatesDisabled
                    ? T("Automatic Windows Updates disabled by policy exception.", "Cập nhật Windows tự động bị tắt do ngoại lệ chính sách.")
                    : data.Hotfixes.Count + T(" CBS update(s) listed (Section 4); no CVE/vulnerability scan is performed, so this cannot be marked Pass on patch evidence alone.", " bản cập nhật CBS được liệt kê (Mục 4); không quét CVE/lỗ hổng, nên không thể đánh dấu Đạt chỉ dựa trên bằng chứng vá lỗi."),
                T("Keep automatic updates on, review patch lag monthly, and run a vulnerability scanner for CVE coverage.", "Giữ cập nhật tự động bật, rà soát độ trễ vá lỗi hằng tháng, và chạy trình quét lỗ hổng để bao phủ CVE."),
                "NIST CSF ID.RA; SP 800-53 SI-2, RA family; CIS Control 7"));

            rows.Add(Row("A.8.9", T("Configuration management", "Quản lý cấu hình"),
                cisPercent < 0 ? "Not Assessed"
                    : cisPercent >= 80 ? "Pass"
                    : cisPercent >= 50 ? "Partial" : "Fail",
                cisPercent < 0 ? "CIS probe did not run."
                    : T("Probed CIS subset compliance ", "Mức tuân thủ tập con CIS đã dò ") +
                      cisPercent.ToString("0", CultureInfo.InvariantCulture) +
                      "% (" + result.CisPass + "/" + result.CisTotal +
                      T("); policy toggles and exceptions in Section 7 (", " ); công tắc chính sách và ngoại lệ ở Mục 7 (") +
                      exceptions + T(" exception(s)).", " ngoại lệ)."),
                T("Baseline the endpoint, document exceptions with expiry, re-probe after changes.", "Đặt chuẩn máy trạm, ghi chép ngoại lệ kèm hạn, dò lại sau thay đổi."),
                "NIST CSF PR.PS; SP 800-53 CM family; CIS Control 4; ISO/IEC 20000-1 Clause 8.2 configuration management"));

            rows.Add(Row("A.8.13", T("Information backup", "Sao lưu thông tin"),
                restoreDisabled ? "Fail" : "Not Assessed",
                restoreDisabled
                    ? T("System Restore/VSS disabled; no backup evidence collected.", "System Restore/VSS bị tắt; không thu thập bằng chứng sao lưu.")
                    : T("Backup jobs, retention and restore tests are not collected by this tool.", "Tác vụ sao lưu, thời gian lưu giữ và kiểm tra khôi phục không được công cụ này thu thập."),
                T("Assess with backup-tool evidence; test restores on a schedule.", "Đánh giá bằng bằng chứng công cụ sao lưu; kiểm tra khôi phục theo lịch."),
                "NIST CSF RC.RP; SP 800-53 CP family; CIS Control 11"));

            CisBenchmarkHelper.CisControl scriptLogging = data.Cis.FirstOrDefault(c =>
                c.CisId == "18.10.75.1");
            rows.Add(Row("A.8.15", T("Logging", "Ghi nhật ký"),
                data.History.Count > 0 || scriptLogging != null ? "Partial" : "Not Assessed",
                T("Reliability/event history collected: ", "Lịch sử độ tin cậy/sự kiện đã thu thập: ") + data.History.Count +
                    T(" event(s) in 30 days. PowerShell Script Block Logging CIS check: ", " sự kiện trong 30 ngày. Kiểm tra CIS ghi nhật ký khối script PowerShell: ") +
                    (scriptLogging == null ? T("not probed", "chưa dò")
                        : scriptLogging.StatusText) +
                    T(". Log retention/protection/SIEM forwarding are not assessed.", ". Lưu giữ/bảo vệ nhật ký/chuyển tiếp SIEM chưa được đánh giá."),
                T("Enable script-block logging, protect and forward logs per policy, review them.", "Bật ghi nhật ký khối script, bảo vệ và chuyển tiếp nhật ký theo chính sách, rà soát chúng."),
                "NIST CSF DE.CM; SP 800-53 AU family; CIS Control 8"));

            rows.Add(Row("A.8.16", T("Monitoring activities", "Hoạt động giám sát"),
                "Partial",
                T("Point-in-time monitoring evidence only (history, listening ports, process observations, optional YARA). Continuous monitoring/alerting is not assessed.", "Chỉ có bằng chứng giám sát tại một thời điểm (lịch sử, cổng lắng nghe, quan sát tiến trình, YARA tùy chọn). Giám sát/cảnh báo liên tục chưa được đánh giá."),
                T("Feed endpoint telemetry to your monitoring/SIEM and define alert response.", "Đưa dữ liệu đo lường máy trạm vào hệ giám sát/SIEM và định nghĩa phản ứng cảnh báo."),
                "NIST CSF DE.CM, DE.AE; SP 800-53 SI-4; CIS Control 13"));

            rows.Add(Row("A.8.17", T("Clock synchronization", "Đồng bộ đồng hồ"),
                "Not Assessed",
                T("Time source/NTP state is not probed by this tool (report timestamps show UTC + local offset for correlation).", "Nguồn thời gian/trạng thái NTP không được công cụ này dò (dấu thời gian báo cáo hiển thị UTC + độ lệch cục bộ để đối chiếu)."),
                T("Verify Windows Time/NTP sync to an approved source (w32tm query) as separate evidence.", "Xác minh đồng bộ Windows Time/NTP tới nguồn được phê duyệt (w32tm query) làm bằng chứng riêng."),
                "NIST CSF PR.PS; SP 800-53 AU family; CIS Control 8"));

            rows.Add(Row("A.8.19", T("Installation of software on operational systems", "Cài đặt phần mềm trên hệ thống vận hành"),
                data.SoftwareTotal > 0 ? "Partial" : "Not Assessed",
                data.SoftwareTotal + T(" installed program(s) inventoried; execution-control blocks: ", " chương trình đã cài được kiểm kê; chặn kiểm soát thực thi: ") +
                    blockTotal + T(". Software approval process itself is not assessed.", ". Quy trình phê duyệt phần mềm chưa được đánh giá."),
                T("Maintain an approved-software list, remove unapproved/unsupported programs, control admin install rights.", "Duy trì danh sách phần mềm được phê duyệt, gỡ chương trình chưa phê duyệt/không còn hỗ trợ, kiểm soát quyền cài đặt quản trị."),
                "NIST CSF ID.AM, PR.PS; SP 800-53 CM family; CIS Control 2"));

            rows.Add(Row("A.8.20", T("Networks security", "An toàn mạng"),
                sec.FirewallAllOn == false ? "Fail"
                    : sec.FirewallAllOn == true ? "Pass" : "Partial",
                T("Firewall: ", "Tường lửa: ") + string.Join("; ", sec.FirewallProfiles.ToArray()) +
                    T(" Listening endpoints listed: ", " Điểm cuối lắng nghe được liệt kê: ") + data.Listening.Count + ".",
                T("Keep all firewall profiles on, scope inbound rules, disable legacy protocols.", "Giữ mọi hồ sơ tường lửa bật, giới hạn phạm vi luật đến, tắt giao thức cũ."),
                "NIST CSF PR.PS; SP 800-53 SC family; CIS Controls 4, 13"));

            rows.Add(Row("A.8.21", T("Security of network services", "An toàn dịch vụ mạng"),
                data.Listening.Count > 0 || data.Services.Count > 0 ? "Partial" : "Not Assessed",
                data.Listening.Count + T(" listening endpoint(s) with owning process and ", " điểm cuối lắng nghe kèm tiến trình sở hữu và ") +
                    data.RunningServiceCount + T(" running service(s) inventoried (Sections 5-6). Service-level requirements are not assessed.", " dịch vụ đang chạy được kiểm kê (Mục 5-6). Yêu cầu cấp dịch vụ chưa được đánh giá."),
                T("Confirm every listening service is required, patched and access-scoped.", "Xác nhận mọi dịch vụ lắng nghe là cần thiết, đã vá và giới hạn truy cập."),
                "NIST CSF PR.PS; SP 800-53 SC family; CIS Control 13"));

            rows.Add(Row("A.8.22", T("Segregation of networks", "Phân tách mạng"),
                "Not Assessed",
                T("Network segmentation is an architecture property; a single-endpoint report cannot assess it.", "Phân đoạn mạng là thuộc tính kiến trúc; báo cáo một máy trạm không thể đánh giá."),
                T("Assess with network architecture/firewall evidence.", "Đánh giá bằng bằng chứng kiến trúc mạng/tường lửa."),
                "NIST CSF PR.IR; SP 800-53 SC-7; CIS Control 13"));

            rows.Add(Row("A.8.24", T("Use of cryptography", "Sử dụng mật mã"),
                sec.BitLockerProtected == true && sec.SecureBootOn != false ? "Pass"
                    : sec.BitLockerProtected == false ? "Fail" : "Partial",
                T("BitLocker: ", "BitLocker: ") + string.Join("; ", sec.BitLockerVolumes.ToArray()) +
                    " " + sec.SecureBootText + " " + sec.TpmText,
                T("Encrypt the OS volume, escrow recovery keys, enable Secure Boot/TPM.", "Mã hóa ổ hệ điều hành, lưu khóa khôi phục, bật Secure Boot/TPM."),
                "NIST CSF PR.DS; SP 800-53 SC family; CIS Control 3"));

            rows.Add(Row("A.8.32", T("Change management", "Quản lý thay đổi"),
                data.Diff == null ? "Not Assessed" : "Partial",
                data.Diff == null
                    ? T("No asset snapshot diff available.", "Không có diff ảnh chụp tài sản.")
                    : data.Diff.IsBaseline
                        ? T("First snapshot baseline created; future reports will diff against it (Section 10). Change approval process is not assessed.", "Ảnh chụp chuẩn đầu tiên đã tạo; báo cáo sau sẽ so diff với nó (Mục 10). Quy trình phê duyệt thay đổi chưa được đánh giá.")
                        : data.Diff.ChangeCount +
                          T(" change(s) vs previous snapshot (Section 10). Change approval process is not assessed.", " thay đổi so với ảnh chụp trước (Mục 10). Quy trình phê duyệt thay đổi chưa được đánh giá."),
                T("Review diffs after maintenance windows; link changes to tickets.", "Rà soát diff sau khung bảo trì; liên kết thay đổi với phiếu việc."),
                "NIST CSF ID.IM; SP 800-53 CM-3; CIS Control 4; ISO/IEC 20000-1 change management (Clause 8.5)"));

            rows.Add(Row("A.5.1 / A.6 / A.7",
                T("Policies, people and physical controls (themes)", "Chính sách, con người và kiểm soát vật lý (chủ đề)"),
                "Not Assessed",
                T("Organizational, people and physical Annex A themes need document/interview/site evidence this endpoint tool does not collect.", "Chủ đề tổ chức, con người và vật lý của Phụ lục A cần bằng chứng tài liệu/phỏng vấn/hiện trường mà công cụ máy trạm này không thu thập."),
                T("Assess in your ISMS audit programme; do not infer them from this report.", "Đánh giá trong chương trình kiểm toán ISMS; không suy diễn từ báo cáo này."),
                "NIST CSF GV family (governance cross-reference only)"));

            result.IsoRows = rows;
        }

        static IsoAssessmentRow Row(string control, string title, string status,
            string evidence, string recommendation, string frameworkMap)
        {
            return new IsoAssessmentRow
            {
                Control = control,
                Title = title,
                Status = status,
                Evidence = evidence,
                Recommendation = recommendation,
                FrameworkMap = frameworkMap
            };
        }

        // ------------------------------------------------------------ score

        static PostureScore ComputeScore(SystemReportAssessment result,
            SystemReportData data, double cisPercent)
        {
            PostureScore score = new PostureScore();
            score.Methodology =
                T("Internal posture score (not an ISO grade): CIS subset pass rate ", "Điểm tư thế nội bộ (không phải hạng ISO): tỷ lệ đạt tập con CIS ") +
                T("40 points + ISO assessed rows (Pass=1, Partial=0.5, Fail=0; ", "40 điểm + hàng ISO đã đánh giá (Đạt=1, Một phần=0.5, Không đạt=0; ") +
                T("Not Assessed/N/A excluded) 30 points + key protections ", "Chưa đánh giá/N/A bị loại) 30 điểm + bảo vệ chính ") +
                T("(Defender real-time, antivirus present, firewall all profiles, ", "(Defender thời gian thực, có antivirus, tường lửa mọi hồ sơ, ") +
                T("BitLocker, Secure Boot, UAC; unknown excluded) 20 points + ", "BitLocker, Secure Boot, UAC; không rõ bị loại) 20 điểm + ") +
                T("health/reliability (10 minus 2 per health Error and 1 per ", "sức khỏe/độ tin cậy (10 trừ 2 cho mỗi Lỗi sức khỏe và 1 cho mỗi ") +
                T("Warning, floor 0) 10 points. Missing components are ", "Cảnh báo, sàn 0) 10 điểm. Thành phần thiếu được ") +
                T("renormalized to 100 so uncollected data neither rewards nor ", "chuẩn hóa lại về 100 để dữ liệu chưa thu thập không thưởng cũng không ") +
                T("punishes. Compare scores only between reports from this tool ", "phạt. Chỉ so sánh điểm giữa các báo cáo từ công cụ này ") +
                T("with the same collector set.", "với cùng bộ thu thập.");

            double earned = 0;
            double possible = 0;

            if (cisPercent >= 0)
            {
                double points = cisPercent / 100.0 * 40.0;
                earned += points;
                possible += 40;
                score.Components.Add(T("CIS Benchmark subset: ", "Tập con CIS Benchmark: ") +
                    Points(points) + " / 40 (" + result.CisPass + "/" +
                    result.CisTotal + T(" checks pass)", " kiểm tra đạt)"));
            }
            else score.Components.Add(T("CIS Benchmark subset: not scored (probe did not run)", "Tập con CIS Benchmark: không chấm (dò chưa chạy)"));

            List<IsoAssessmentRow> assessed = result.IsoRows
                .Where(r => r.Status == "Pass" || r.Status == "Partial" ||
                            r.Status == "Fail")
                .ToList();
            if (assessed.Count > 0)
            {
                double value = assessed.Sum(r =>
                    r.Status == "Pass" ? 1.0 : r.Status == "Partial" ? 0.5 : 0.0);
                double points = value / assessed.Count * 30.0;
                earned += points;
                possible += 30;
                score.Components.Add(T("ISO/IEC 27001 Annex A assessed rows: ", "Hàng Phụ lục A ISO/IEC 27001 đã đánh giá: ") +
                    Points(points) + " / 30 (" + assessed.Count +
                    T(" controls assessed, Not Assessed excluded)", " kiểm soát đã đánh giá, Chưa đánh giá bị loại)"));
            }

            SecurityPosture sec = data.Security;
            bool?[] protections =
            {
                sec.DefenderRealTimeOn, sec.AntivirusPresent, sec.FirewallAllOn,
                sec.BitLockerProtected, sec.SecureBootOn, sec.UacOn
            };
            int known = protections.Count(p => p != null);
            if (known > 0)
            {
                int on = protections.Count(p => p == true);
                double points = on * 20.0 / known;
                earned += points;
                possible += 20;
                score.Components.Add(T("Key protections: ", "Bảo vệ chính: ") + Points(points) +
                    " / 20 (" + on + "/" + known + T(" known protections on)", " bảo vệ đã biết đang bật)"));
            }
            else score.Components.Add(T("Key protections: not scored (none exposed)", "Bảo vệ chính: không chấm (không có gì lộ diện)"));

            if (data.Health.Count > 0)
            {
                int errors = data.Health.Count(h => h.Severity == "Error");
                int warnings = data.Health.Count(h => h.Severity == "Warning");
                double points = Math.Max(0, 10 - errors * 2 - warnings);
                earned += points;
                possible += 10;
                score.Components.Add(T("Health/reliability: ", "Sức khỏe/độ tin cậy: ") + Points(points) +
                    " / 10 (" + errors + T(" error(s), ", " lỗi, ") + warnings + T(" warning(s))", " cảnh báo)"));
            }
            else score.Components.Add(T("Health/reliability: not scored (no health data)", "Sức khỏe/độ tin cậy: không chấm (không có dữ liệu sức khỏe)"));

            if (possible <= 0)
            {
                score.Score = 0;
                score.Grade = T("Not scored", "Không chấm");
                return score;
            }
            score.Score = (int)Math.Round(earned / possible * 100.0);
            if (score.Score >= 90) score.Grade = T("Strong (internal scale)", "Mạnh (thang nội bộ)");
            else if (score.Score >= 75) score.Grade = T("Good (internal scale)", "Tốt (thang nội bộ)");
            else if (score.Score >= 55) score.Grade = T("Fair - improvements needed", "Trung bình - cần cải thiện");
            else if (score.Score >= 35) score.Grade = T("Weak - act on High risks", "Yếu - xử lý rủi ro Cao");
            else score.Grade = T("Poor - act on Critical/High risks first", "Kém - xử lý rủi ro Nghiêm trọng/Cao trước");
            return score;
        }

        static string Points(double points)
        {
            return points.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
