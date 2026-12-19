using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Optimizer {
    /// <summary>
    /// Quick Report: a small, light, single-page HTML summary for a fast
    /// first read. It reuses the same collectors, assessment and redaction
    /// as the full ISO/IEC 27001 report, which is unchanged and remains
    /// the detailed/audit version. Nothing here modifies the full report
    /// renderer, dispatch, or digest scheme.
    /// Verdict thresholds (stated in the report): Critical when the
    /// posture score is below 50 or any Critical risk exists; Healthy
    /// when the score is at least 80 with no Critical/High risk;
    /// otherwise Needs attention.
    /// </summary>
    internal static class QuickReportHelper {
        internal sealed class QuickReportResult {
            public string FilePath { get; set; }
            public string Sha256Digest { get; set; }
            public string Verdict { get; set; }
            public int Score { get; set; }
        }

        internal static Task<QuickReportResult> BuildAndSaveAsync(
            ReportAppConfig appConfig, string outputPath,
            Action<string> progress, CancellationToken token)
        {
            return Task.Run(() => BuildAndSave(appConfig, outputPath, progress, token), token);
        }

        static QuickReportResult BuildAndSave(ReportAppConfig appConfig,
            string outputPath, Action<string> progress, CancellationToken token)
        {
            if (appConfig == null) appConfig = new ReportAppConfig();
            appConfig.EnsureDefaults();
            token.ThrowIfCancellationRequested();

            Options opts = OptionsHelper.CurrentOptions ?? new Options();
            ComputerHealthReport.ReportLanguage language =
                ComputerHealthReport.ResolveLanguage(opts.LanguageCode);
            bool vn = language.Vietnamese;
            ReportRedactionOptions redaction = ReportRedactionHelper.Load();

            Report(progress, vn ? "Thu thập dữ liệu máy..." : "Collecting machine data...");
            OverviewHealthHelper.OverviewSnapshot overview = null;
            try { overview = OverviewHealthHelper.Collect(); }
            catch (Exception ex) { AppLog.Error("QuickReport.Overview", ex); }
            token.ThrowIfCancellationRequested();

            SystemReportData data = SystemReportCollectors.Collect(progress);
            token.ThrowIfCancellationRequested();

            Report(progress, vn ? "Đánh giá rủi ro..." : "Assessing risks...");
            SystemReportAssessment assessment = SystemReportAssessor.Assess(
                data, AuditReportGenerator.BuildPolicyRows(opts),
                opts.BlockedExtensions ?? new List<string>(),
                opts.BlockedInterpreters ?? new List<string>(),
                opts.BlockedLOLBins ?? new List<string>(),
                0, YaraScannerHelper.ReportStore.Last, vn);
            token.ThrowIfCancellationRequested();

            DateTime utcNow = DateTime.UtcNow;
            string host = overview != null && !string.IsNullOrWhiteSpace(overview.MachineName)
                ? overview.MachineName : Environment.MachineName;
            string toolVer;
            try { toolVer = Program.GetCurrentVersionTostring(); }
            catch { toolVer = "unknown"; }

            int score = assessment.Score.Score;
            int critical = assessment.Risks.Count(r => r.Band == "Critical");
            int high = assessment.Risks.Count(r => r.Band == "High");
            string verdict = (score < 50 || critical > 0) ? "Critical"
                : (score >= 80 && high == 0) ? "Healthy" : "Attention";

            string plain = BuildPlainSummary(vn, verdict, score, host,
                appConfig.Organization, utcNow, assessment, overview, data);
            plain = ReportRedactionHelper.Redact(plain, redaction);
            string digest = Sha256Hex(plain);

            Report(progress, vn ? "Tạo báo cáo nhanh..." : "Rendering quick report...");
            string html = Render(vn, verdict, score, critical, high, host,
                appConfig.Organization, toolVer, utcNow, overview, data,
                assessment, plain, digest, redaction.Describe(vn));
            html = ReportRedactionHelper.Redact(html, redaction);
            token.ThrowIfCancellationRequested();

            string dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = outputPath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tmp, html, new UTF8Encoding(false));
                if (File.Exists(outputPath)) File.Delete(outputPath);
                File.Move(tmp, outputPath);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }

            return new QuickReportResult {
                FilePath = outputPath, Sha256Digest = digest,
                Verdict = verdict, Score = score
            };
        }

        static string BuildPlainSummary(bool vn, string verdict, int score,
            string host, string org, DateTime utcNow,
            SystemReportAssessment assessment,
            OverviewHealthHelper.OverviewSnapshot overview,
            SystemReportData data)
        {
            StringBuilder s = new StringBuilder();
            s.AppendLine(vn ? "[Báo cáo nhanh] " + host : "[Quick Report] " + host);
            s.AppendLine((vn ? "Tổ chức: " : "Organization: ") + Safe(org) +
                " | UTC: " + utcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
            s.AppendLine((vn ? "Kết luận: " : "Verdict: ") + VerdictText(vn, verdict) +
                " | " + (vn ? "Điểm: " : "Score: ") + score + "/100" +
                " | CIS: " + assessment.CisPass + "/" + assessment.CisTotal +
                " | " + (vn ? "Rủi ro: " : "Risks: ") + assessment.Risks.Count);
            if (overview != null)
                s.AppendLine((vn ? "Ổ hệ thống trống: " : "System drive free: ") +
                    Gb(overview.SystemDriveFreeBytes) + " / " + Gb(overview.SystemDriveTotalBytes) +
                    " | RAM: " + Gb(overview.RamTotalBytes) +
                    " | " + (vn ? "Driver lỗi: " : "Driver problems: ") +
                    (overview.DriverProbeOk ? overview.DriverProblemCount.ToString(CultureInfo.InvariantCulture) : "N/A"));
            foreach (RiskItem r in assessment.Risks.Take(3))
                s.AppendLine("- [" + r.Band + "] " + r.Title + " -> " + r.Recommendation);
            s.AppendLine(vn
                ? "Chi tiết đầy đủ: xuất báo cáo ISO/IEC 27001 trong cùng mục Reports."
                : "Full detail: export the ISO/IEC 27001 report in the same Reports area.");
            return s.ToString();
        }

        static string Render(bool vn, string verdict, int score, int critical,
            int high, string host, string org, string toolVer, DateTime utcNow,
            OverviewHealthHelper.OverviewSnapshot overview,
            SystemReportData data, SystemReportAssessment assessment,
            string plain, string digest, string redactionSummary)
        {
            string color = verdict == "Critical" ? "#b42318"
                : verdict == "Healthy" ? "#027a48" : "#b54708";
            string bg = verdict == "Critical" ? "#fef3f2"
                : verdict == "Healthy" ? "#ecfdf3" : "#fffaeb";
            StringBuilder h = new StringBuilder();
            h.Append("<!DOCTYPE html><html lang=\"").Append(vn ? "vi" : "en")
             .Append("\"><head><meta charset=\"utf-8\">")
             .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">")
             .Append("<title>").Append(E(T(vn, "Quick Report", "Báo cáo nhanh")))
             .Append(" - ").Append(E(host)).Append("</title><style>")
             .Append("body{font-family:Segoe UI,Arial,sans-serif;margin:0;background:#f6f7f9;color:#101828}")
             .Append(".wrap{max-width:920px;margin:0 auto;padding:24px 16px 40px}")
             .Append(".card{background:#fff;border:1px solid #e4e7ec;border-radius:12px;padding:18px;margin:14px 0}")
             .Append(".verdict{border-left:6px solid ").Append(color).Append(";background:").Append(bg).Append("}")
             .Append(".verdict h1{margin:0 0 6px;font-size:26px;color:").Append(color).Append("}")
             .Append(".grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(150px,1fr));gap:12px}")
             .Append(".kpi{background:#fff;border:1px solid #e4e7ec;border-radius:12px;padding:14px}")
             .Append(".kpi b{display:block;font-size:22px;margin-top:4px;word-break:break-word}")
             .Append(".kpi span{color:#475467;font-size:13px}")
             .Append("h2{font-size:18px;margin:0 0 10px}li{margin:6px 0;word-break:break-word}")
             .Append("pre{white-space:pre-wrap;word-break:break-word;background:#101828;color:#f2f4f7;border-radius:10px;padding:14px;font-size:13px}")
             .Append("button{background:#175cd3;color:#fff;border:0;border-radius:8px;padding:8px 14px;cursor:pointer}")
             .Append(".muted{color:#475467;font-size:13px}table{border-collapse:collapse;width:100%}")
             .Append("td{border-top:1px solid #eaecf0;padding:8px;vertical-align:top;word-break:break-word}")
             .Append("@media print{body{background:#fff}button{display:none}.card,.kpi{break-inside:avoid}}")
             .Append("</style></head><body><div class=\"wrap\">");

            h.Append("<div class=\"card verdict\"><h1>")
             .Append(E(VerdictText(vn, verdict))).Append("</h1><div>")
             .Append(E(T(vn,
                "Posture score " + score + "/100. Critical risks: " + critical + ", high risks: " + high + ".",
                "Điểm posture " + score + "/100. Rủi ro nghiêm trọng: " + critical + ", rủi ro cao: " + high + ".")))
             .Append("</div><div class=\"muted\">")
             .Append(E(T(vn,
                "Thresholds: Critical = score below 50 or any critical risk; Healthy = score at least 80 with no critical/high risk; otherwise Needs attention.",
                "Ngưỡng: Nghiêm trọng = điểm dưới 50 hoặc có rủi ro nghiêm trọng; Ổn = điểm từ 80 và không có rủi ro nghiêm trọng/cao; còn lại là Cần chú ý.")))
             .Append("</div></div>");

            h.Append("<div class=\"card\"><table>");
            Row(h, T(vn, "Machine", "Máy"), host);
            Row(h, T(vn, "Organization", "Tổ chức"), Safe(org));
            Row(h, T(vn, "Model / OS", "Model / Hệ điều hành"),
                overview == null ? "N/A" : Safe(overview.MachineModel) + " | " + Safe(overview.OsCaption));
            Row(h, T(vn, "Generated (UTC)", "Tạo lúc (UTC)"),
                utcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            Row(h, T(vn, "Tool version", "Phiên bản công cụ"), toolVer);
            Row(h, "SHA-256", digest);
            Row(h, T(vn, "Redaction", "Che thông tin"), redactionSummary);
            h.Append("</table></div>");

            h.Append("<div class=\"grid\">");
            Kpi(h, T(vn, "Posture score", "Điểm posture"), score + "/100");
            Kpi(h, "CIS", assessment.CisTotal > 0
                ? assessment.CisPass + "/" + assessment.CisTotal : "N/A");
            Kpi(h, T(vn, "System drive free", "Ổ hệ thống trống"),
                overview == null ? "N/A" : Gb(overview.SystemDriveFreeBytes));
            Kpi(h, "RAM", overview == null ? "N/A" : Gb(overview.RamTotalBytes));
            Kpi(h, T(vn, "Driver problems", "Driver lỗi"),
                overview == null || !overview.DriverProbeOk ? "N/A"
                    : overview.DriverProblemCount.ToString(CultureInfo.InvariantCulture));
            Kpi(h, T(vn, "Latest hotfix", "Bản vá gần nhất"), LatestHotfix(data));
            Kpi(h, "BitLocker", data.Security == null || !data.Security.BitLockerProtected.HasValue
                ? "N/A" : data.Security.BitLockerProtected.Value
                    ? T(vn, "Protected", "Đã bảo vệ") : T(vn, "Not protected", "Chưa bảo vệ"));
            Kpi(h, T(vn, "Antivirus", "Diệt virus"),
                data.Security == null || !data.Security.AntivirusPresent.HasValue
                    ? "N/A" : data.Security.AntivirusPresent.Value
                        ? T(vn, "Present", "Có") : T(vn, "Not detected", "Không thấy"));
            h.Append("</div>");

            h.Append("<div class=\"card\"><h2>")
             .Append(E(T(vn, "Top risks", "Rủi ro chính"))).Append("</h2>");
            if (assessment.Risks.Count == 0)
                h.Append("<p>").Append(E(T(vn, "No risks derived from collected evidence.",
                    "Không suy ra rủi ro nào từ dữ liệu thu thập."))).Append("</p>");
            else
            {
                h.Append("<ul>");
                foreach (RiskItem r in assessment.Risks.Take(5))
                    h.Append("<li><b>[").Append(E(r.Band)).Append("] ")
                     .Append(E(r.Title)).Append("</b><br>").Append(E(r.Evidence)).Append("</li>");
                h.Append("</ul>");
            }
            h.Append("</div>");

            h.Append("<div class=\"card\"><h2>")
             .Append(E(T(vn, "Recommended actions", "Hành động khuyến nghị"))).Append("</h2><ul>");
            List<string> actions = assessment.Risks
                .Select(r => r.Recommendation)
                .Where(a => !string.IsNullOrWhiteSpace(a))
                .Distinct().Take(5).ToList();
            if (actions.Count == 0)
                h.Append("<li>").Append(E(T(vn, "Keep Windows and drivers updated; re-check after changes.",
                    "Giữ Windows và driver cập nhật; kiểm tra lại sau khi thay đổi."))).Append("</li>");
            foreach (string a in actions)
                h.Append("<li>").Append(E(a)).Append("</li>");
            h.Append("</ul></div>");

            h.Append("<div class=\"card\"><h2>")
             .Append(E(T(vn, "Copy-paste summary", "Tóm tắt sao chép"))).Append("</h2>")
             .Append("<pre id=\"summary\">").Append(E(plain)).Append("</pre>")
             .Append("<button onclick=\"navigator.clipboard&&navigator.clipboard.writeText(document.getElementById('summary').innerText)\">")
             .Append(E(T(vn, "Copy summary", "Sao chép tóm tắt"))).Append("</button></div>");

            h.Append("<p class=\"muted\">").Append(E(T(vn,
                "This quick report is a one-page summary. The full ISO/IEC 27001 HTML report in the same Reports area is the detailed audit version. Values marked N/A were not collected or not exposed by Windows; nothing is invented.",
                "Báo cáo nhanh này là bản tóm tắt một trang. Báo cáo HTML ISO/IEC 27001 đầy đủ trong cùng mục Reports là bản kiểm toán chi tiết. Giá trị N/A nghĩa là không thu thập được hoặc Windows không cung cấp; không có số liệu bịa.")))
             .Append("</p></div></body></html>");
            return h.ToString();
        }

        static string LatestHotfix(SystemReportData data)
        {
            if (data == null || data.Hotfixes == null || data.Hotfixes.Count == 0)
                return "N/A";
            HotfixItem latest = data.Hotfixes
                .OrderByDescending(x => x.InstalledOn ?? string.Empty).First();
            return Safe(latest.HotFixId) +
                (string.IsNullOrWhiteSpace(latest.InstalledOn)
                    ? string.Empty : " (" + latest.InstalledOn + ")");
        }

        static void Row(StringBuilder h, string label, string value)
        {
            h.Append("<tr><td style=\"width:220px;color:#475467\">")
             .Append(E(label)).Append("</td><td>").Append(E(Safe(value)))
             .Append("</td></tr>");
        }

        static void Kpi(StringBuilder h, string label, string value)
        {
            h.Append("<div class=\"kpi\"><span>").Append(E(label))
             .Append("</span><b>").Append(E(Safe(value))).Append("</b></div>");
        }

        static string VerdictText(bool vn, string verdict)
        {
            if (verdict == "Critical") return T(vn, "Critical - act now", "Nghiêm trọng - xử lý ngay");
            if (verdict == "Healthy") return T(vn, "Healthy", "Máy ổn");
            return T(vn, "Needs attention", "Cần chú ý");
        }

        static string T(bool vn, string en, string vnText) { return vn ? vnText : en; }
        static string Safe(string s) { return string.IsNullOrWhiteSpace(s) ? "N/A" : s.Trim(); }
        static string E(string s) { return WebUtility.HtmlEncode(s ?? string.Empty); }

        static string Gb(long bytes)
        {
            if (bytes <= 0) return "N/A";
            return (bytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
        }

        static string Sha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static void Report(Action<string> progress, string message)
        {
            if (progress != null) progress(message);
        }
    }
}
