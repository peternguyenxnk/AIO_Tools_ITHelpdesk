using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace Optimizer {
    /// <summary>
    /// Batch G: HTML rendering for the comprehensive standards-based system
    /// report. Rendering only - no collection, no scoring (see
    /// SystemReportCollectors.cs / SystemReportAssessment.cs).
    ///
    /// Self-contained offline artifact: inline CSS + a small inline script
    /// for table filtering and print expansion. No external JS/CSS/CDN,
    /// no web fonts, no images. Every dynamic value is HTML-escaped.
    /// Layout: sticky table of contents, summary cards, status badges,
    /// pure CSS/SVG charts, collapsible long tables (&lt;details&gt;),
    /// print stylesheet (light, TOC hidden, page breaks per section,
    /// details auto-expanded before printing), plain-language beginner
    /// explanation at the top of every section.
    ///
    /// Report language follows the app language (owner order
    /// 2026-12-19, superseding the earlier English-only rule):
    /// English and Vietnamese are fully localized; other app languages
    /// fall back to English and the report states the fallback.
    /// Evidence values returned by Windows/collectors (program names,
    /// service status text, CIS catalog titles, event messages) are
    /// shown verbatim in both languages.
    ///
    /// Section 11 is the Computer Health Report (structure I-X) with
    /// compact print CSS that tries to fit that section on one printed
    /// page without changing the other sections' print layout.
    /// </summary>
    internal sealed class ReportRenderContext {
        public string ReportId { get; set; }
        public DateTime GeneratedUtc { get; set; }
        public DateTime GeneratedLocal { get; set; }
        public string TimeZoneId { get; set; }
        public string Organization { get; set; }
        public string HostName { get; set; }
        public string OperatorName { get; set; }
        public bool IsElevated { get; set; }
        public string OsDetails { get; set; }
        public string Bitness { get; set; }
        public string NetFramework { get; set; }
        public string ToolVersion { get; set; }
        public string OperatorNote { get; set; }
        public string AuditorReplyEmail { get; set; }
        public string RedactionSummary { get; set; }
        public ReportRedactionOptions Redaction { get; set; }
        public string Sha256Digest { get; set; }
        public List<ReportPolicyRow> PolicyRows { get; set; }
        public List<string> BlockedExtensions { get; set; }
        public List<string> BlockedInterpreters { get; set; }
        public List<string> BlockedLolBins { get; set; }
        public string BlockExtensionAction { get; set; }
        public List<string> CustomHosts { get; set; }
        public int ActiveControlsCount { get; set; }
        public int ExceptionsCount { get; set; }
        public YaraScannerHelper.ScanResult Yara { get; set; }
        public ComputerHealthReport.ReportLanguage Language { get; set; }
        public ComputerHealthReport.HealthData Health { get; set; }
        public ComputerHealthReport.SessionSnapshot Before { get; set; }
        public ComputerHealthReport.SessionSnapshot After { get; set; }
        public SystemReportData Data { get; set; }
        public SystemReportAssessment Assessment { get; set; }

        public ReportRenderContext()
        {
            PolicyRows = new List<ReportPolicyRow>();
            BlockedExtensions = new List<string>();
            BlockedInterpreters = new List<string>();
            BlockedLolBins = new List<string>();
            CustomHosts = new List<string>();
            Language = ComputerHealthReport.ResolveLanguage(LanguageCode.EN);
            Data = new SystemReportData();
            Assessment = new SystemReportAssessment();
        }
    }

    internal static class SystemReportHtmlRenderer {
        internal static string Render(ReportRenderContext ctx)
        {
            StringBuilder sb = new StringBuilder(65536);

            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"" + ctx.Language.HtmlLang +
                "\"><head><meta charset=\"utf-8\">");
            sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
            sb.AppendFormat(T(ctx, "<title>Comprehensive System Report - {0} - {1}</title>\n", "<title>Báo cáo hệ thống toàn diện - {0} - {1}</title>\n"),
                E(ctx.HostName), E(ctx.ReportId));
            sb.AppendLine("<style>");
            sb.AppendLine(Css());
            sb.AppendLine("</style></head><body>");

            sb.AppendLine("<div class=\"shell\">");
            AppendNav(sb, ctx);
            sb.AppendLine("<main class=\"main\">");
            AppendHeader(sb, ctx);

            AppendCover(sb, ctx);
            AppendIsoSection(sb, ctx);
            AppendRiskSection(sb, ctx);
            AppendCisSection(sb, ctx);
            AppendAssetSection(sb, ctx);
            AppendProcessSection(sb, ctx);
            AppendNetworkSection(sb, ctx);
            AppendSecuritySection(sb, ctx);
            AppendReliabilitySection(sb, ctx);
            AppendRecommendations(sb, ctx);
            AppendDiffSection(sb, ctx);
            AppendHealthSection(sb, ctx);
            AppendAppendix(sb, ctx);

            sb.AppendLine("<footer class=\"foot\">" +
                T(ctx, "Prepared by ", "Chuẩn bị bởi ") +
                E(Constants.APP_NAME) + " " + E(ctx.ToolVersion) + " - " +
                E(ctx.GeneratedLocal.ToString("yyyy-MM-dd HH:mm:ss zzz",
                    CultureInfo.InvariantCulture)) +
                " - " + T(ctx, "report ", "báo cáo ") + E(ctx.ReportId) +
                " - SHA-256 <code>" + E(ctx.Sha256Digest) + "</code><br>" +
                DesignByLine() + "</footer>");
            sb.AppendLine("</main></div>");
            sb.AppendLine("<script>");
            sb.AppendLine("function filterRows(q){q=(q||'').toLowerCase();var rows=document.querySelectorAll('tbody tr');for(var i=0;i<rows.length;i++){rows[i].style.display=(!q||rows[i].textContent.toLowerCase().indexOf(q)>=0)?'':'none';}}");
            sb.AppendLine("window.onbeforeprint=function(){var d=document.querySelectorAll('details');for(var i=0;i<d.length;i++){d[i].setAttribute('data-was-open',d[i].open?'1':'0');d[i].open=true;}};");
            sb.AppendLine("window.onafterprint=function(){var d=document.querySelectorAll('details');for(var i=0;i<d.length;i++){if(d[i].getAttribute('data-was-open')==='0')d[i].open=false;}};");
            sb.AppendLine("</script>");
            sb.AppendLine("</body></html>");
            return sb.ToString();
        }

        // Report-language picker: Vietnamese only when the app language
        // is Vietnamese; English otherwise (documented fallback).
        static string T(ReportRenderContext ctx, string en, string vn)
        {
            return ctx != null && ctx.Language != null &&
                   ctx.Language.Vietnamese ? vn : en;
        }

        static string DesignByLine()
        {
            return "Design by " + E(Constants.AUTHOR) + " - " +
                E(Constants.CONTACT_EMAIL) +
                " - Whatsapp/Telegram: " + E(Constants.CONTACT_WHATSAPP);
        }

        static string Css()
        {
            StringBuilder css = new StringBuilder();
            css.AppendLine(":root{--bg:#0f172a;--panel:#1e293b;--card:#111827;--border:#334155;--text:#f1f5f9;--muted:#94a3b8;--accent:#38bdf8;--ok:#22c55e;--warn:#f59e0b;--err:#ef4444;--crit:#f43f5e;}");
            css.AppendLine("*{box-sizing:border-box}html{scroll-behavior:smooth}body{margin:0;font-family:'Segoe UI',-apple-system,Roboto,Arial,sans-serif;background:var(--bg);color:var(--text);font-size:14px;line-height:1.55}");
            css.AppendLine(".shell{display:flex;align-items:flex-start}.nav{position:sticky;top:0;height:100vh;overflow:auto;width:265px;flex-shrink:0;background:var(--card);border-right:1px solid var(--border);padding:16px 12px}");
            css.AppendLine(".brand{font-size:14px;font-weight:700;color:var(--accent);padding:0 8px 12px;border-bottom:1px solid var(--border);margin-bottom:10px}.brand small{display:block;color:var(--muted);font-weight:400;font-size:11.5px;margin-top:3px}");
            css.AppendLine(".nav a{display:block;color:var(--muted);text-decoration:none;padding:7px 10px;border-radius:6px;font-size:12.8px}.nav a:hover{background:var(--panel);color:var(--text)}");
            css.AppendLine(".main{flex:1;min-width:0;padding:22px 28px;max-width:1180px}.hdr{border-bottom:1px solid var(--border);padding-bottom:14px;margin-bottom:16px}.hdr h1{margin:0;font-size:21px}.hdr p{color:var(--muted);margin:5px 0 0}");
            css.AppendLine(".disclaimer{background:rgba(245,158,11,.12);border:1px solid rgba(245,158,11,.45);border-radius:8px;padding:10px 14px;margin:14px 0}");
            css.AppendLine(".grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(205px,1fr));gap:12px;margin:14px 0}.kpi{background:var(--panel);border:1px solid var(--border);border-radius:8px;padding:12px 14px}.kpi span{display:block;color:var(--muted);font-size:11.5px}.kpi strong{font-size:16px;display:block;margin-top:3px;word-break:break-word}");
            css.AppendLine(".sec{background:var(--panel);border:1px solid var(--border);border-radius:8px;padding:18px;margin:0 0 18px;scroll-margin-top:14px}.sec h2{margin:0 0 6px;font-size:16.5px;color:var(--accent)}.sec h3{margin:16px 0 6px;font-size:14px}.plain{background:rgba(56,189,248,.09);border-left:3px solid var(--accent);padding:8px 12px;margin:10px 0;color:var(--text)}.sub{color:var(--muted);font-size:12.8px}");
            css.AppendLine("table{width:100%;border-collapse:collapse;font-size:12.8px;margin:10px 0}th,td{text-align:left;padding:7px 9px;border-bottom:1px solid var(--border);vertical-align:top;word-break:break-word}th{color:var(--muted);background:rgba(15,23,42,.45)}");
            css.AppendLine("code{font-family:Consolas,Menlo,monospace;font-size:11.8px;background:rgba(15,23,42,.65);padding:2px 6px;border-radius:4px;word-break:break-all}");
            css.AppendLine(".badge{display:inline-block;padding:2px 9px;border-radius:999px;font-size:11px;font-weight:700;white-space:nowrap}.b-ok{background:rgba(34,197,94,.16);color:var(--ok);border:1px solid rgba(34,197,94,.45)}.b-warn{background:rgba(245,158,11,.16);color:var(--warn);border:1px solid rgba(245,158,11,.5)}.b-err{background:rgba(239,68,68,.16);color:var(--err);border:1px solid rgba(239,68,68,.5)}.b-crit{background:rgba(244,63,94,.18);color:var(--crit);border:1px solid rgba(244,63,94,.55)}.b-off{background:rgba(148,163,184,.12);color:var(--muted);border:1px solid var(--border)}");
            css.AppendLine(".chips{display:flex;flex-wrap:wrap;gap:6px;margin:8px 0}.chip{background:rgba(56,189,248,.13);border:1px solid rgba(56,189,248,.35);padding:3px 8px;border-radius:5px;font-family:Consolas,monospace;font-size:12px}");
            css.AppendLine("details{margin:10px 0}summary{cursor:pointer;color:var(--accent);font-weight:600;padding:6px 0}");
            css.AppendLine(".bar{height:12px;background:rgba(148,163,184,.18);border-radius:6px;overflow:hidden}.bar i{display:block;height:100%;background:var(--accent)}");
            css.AppendLine(".search{width:100%;max-width:420px;padding:8px 11px;border-radius:6px;border:1px solid var(--border);background:var(--card);color:var(--text);margin:8px 0}");
            css.AppendLine(".scorewrap{display:flex;gap:18px;align-items:center;flex-wrap:wrap}.foot{color:var(--muted);font-size:12px;padding:8px 2px 24px}");
            css.AppendLine(".verdict{display:flex;gap:12px;align-items:flex-start;border:1px solid var(--border);border-left:6px solid var(--muted);border-radius:8px;padding:12px 14px;margin:12px 0;background:rgba(148,163,184,.08)}.verdict .dot{font-size:20px;line-height:1.2}.verdict strong{font-size:16px}.verdict p{margin:3px 0 0}.v-ok{border-left-color:var(--ok)}.v-ok .dot{color:var(--ok)}.v-warn{border-left-color:var(--warn)}.v-warn .dot{color:var(--warn)}.v-err{border-left-color:var(--err)}.v-err .dot{color:var(--err)}");
            css.AppendLine(".ticket{white-space:pre-wrap;word-break:break-word;background:rgba(15,23,42,.65);border:1px solid var(--border);border-radius:8px;padding:12px 14px;font-family:Consolas,Menlo,monospace;font-size:12.5px;line-height:1.5;overflow:auto}.ticket:focus{outline:2px solid var(--accent);outline-offset:2px}");
            css.AppendLine(".health-grid{display:grid;grid-template-columns:1fr 1fr;gap:0 18px}.health-grid h3{margin:10px 0 4px}.health table{font-size:12.2px;margin:4px 0 8px}.health th,.health td{padding:4px 7px}.health .plain{margin:6px 0;padding:6px 10px}");
            css.AppendLine("@media(max-width:900px){.health-grid{grid-template-columns:1fr}}");
            css.AppendLine("@media(max-width:820px){.shell{display:block}.nav{position:static;width:auto;height:auto}.main{padding:16px}}");
            css.AppendLine("@media print{body{background:#fff;color:#111;font-size:11.5px}.nav,.search{display:none!important}.shell{display:block}.main{max-width:none;padding:0}.sec{background:#fff;border:1px solid #bbb;page-break-before:always;page-break-inside:auto}.sec:first-of-type{page-break-before:auto}.kpi{background:#fff;border-color:#bbb}.plain{background:#eef6ff}th{background:#eee;color:#111}code{background:#f3f4f6}.badge{color:#111}table{font-size:10.5px}tr{page-break-inside:avoid}}");
            css.AppendLine("@media print{.verdict{background:#fff;border-color:#bbb}.ticket{background:#f9fafb;border-color:#bbb;color:#111}}");
            // Computer Health Report: compact print layout that tries to
            // fit section 11 (I-X) on one printed page. Scoped to
            // .health only, so other sections print exactly as before.
            // Very long device/driver lists can still flow to a second
            // page - content is never hidden to force the fit.
            css.AppendLine("@media print{.sec.health{page-break-before:always;page-break-after:always;page-break-inside:auto;padding:8px 10px;font-size:9.2px;line-height:1.32}.sec.health h2{font-size:13px;margin:0 0 3px}.sec.health h3{font-size:10px;margin:6px 0 2px}.sec.health .plain{padding:4px 7px;margin:3px 0}.sec.health table{font-size:8.7px;margin:2px 0 4px}.sec.health th,.sec.health td{padding:2px 4px}.sec.health .health-grid{grid-template-columns:1fr 1fr;gap:0 12px}.sec.health .badge{font-size:8px;padding:0 5px}.sec.health p{margin:3px 0}.sec.health ul,.sec.health ol{margin:2px 0 4px;padding-left:16px}}");
            return css.ToString();
        }

        static void AppendNav(StringBuilder sb, ReportRenderContext ctx)
        {
            sb.AppendLine("<nav class=\"nav\" aria-label=\"" + T(ctx, "Report contents", "Nội dung báo cáo") + "\">");
            sb.AppendFormat(T(ctx, "<div class=\"brand\">{0}<small>Comprehensive system report<br>ISO sections first, then technical detail</small></div>\n", "<div class=\"brand\">{0}<small>Báo cáo hệ thống toàn diện<br>Mục ISO trước, chi tiết kỹ thuật sau</small></div>\n"),
                E(ctx.Organization));
            NavLink(sb, "s0", T(ctx, "0. Cover & executive summary", "0. Trang bìa & tóm tắt điều hành"));
            NavLink(sb, "s1", T(ctx, "1. ISO/IEC 27001 Annex A assessment", "1. Đánh giá Phụ lục A ISO/IEC 27001"));
            NavLink(sb, "s2", T(ctx, "2. Risk & vulnerability register", "2. Sổ đăng ký rủi ro & lỗ hổng"));
            NavLink(sb, "s3", T(ctx, "3. CIS Benchmark detail", "3. Chi tiết CIS Benchmark"));
            NavLink(sb, "s4", T(ctx, "4. Asset inventory", "4. Kiểm kê tài sản"));
            NavLink(sb, "s5", T(ctx, "5. Processes, services & startup", "5. Tiến trình, dịch vụ & khởi động"));
            NavLink(sb, "s6", T(ctx, "6. Network", "6. Mạng"));
            NavLink(sb, "s7", T(ctx, "7. Security posture", "7. Tư thế bảo mật"));
            NavLink(sb, "s8", T(ctx, "8. Reliability & health", "8. Độ tin cậy & sức khỏe"));
            NavLink(sb, "s9", T(ctx, "9. Recommendations roadmap", "9. Lộ trình khuyến nghị"));
            NavLink(sb, "s10", T(ctx, "10. Change diff vs previous", "10. So sánh thay đổi với lần trước"));
            NavLink(sb, "s11", T(ctx, "11. Computer Health Report (I-X)", "11. Báo cáo sức khỏe máy tính (I-X)"));
            NavLink(sb, "s-app", T(ctx, "Appendix: methodology & limits", "Phụ lục: phương pháp & giới hạn"));
            sb.AppendLine(T(ctx, "<p class=\"sub\" style=\"padding:8px 10px\">Filter all tables:<br>", "<p class=\"sub\" style=\"padding:8px 10px\">Lọc mọi bảng:<br>") +
                T(ctx, "<input class=\"search\" type=\"search\" placeholder=\"Type to filter rows...\" ", "<input class=\"search\" type=\"search\" placeholder=\"Nhập để lọc hàng...\" ") +
                T(ctx, "oninput=\"filterRows(this.value)\" aria-label=\"Filter table rows\"></p>", "oninput=\"filterRows(this.value)\" aria-label=\"Lọc hàng trong bảng\"></p>"));
            sb.AppendLine("</nav>");
        }

        static void NavLink(StringBuilder sb, string id, string text)
        {
            sb.AppendFormat("<a href=\"#{0}\">{1}</a>\n", id, E(text));
        }

        static void AppendHeader(StringBuilder sb, ReportRenderContext ctx)
        {
            sb.AppendLine("<header class=\"hdr\">");
            sb.AppendFormat(T(ctx, "<h1>Comprehensive System Report - {0}</h1>\n", "<h1>Báo cáo hệ thống toàn diện - {0}</h1>\n"), E(ctx.HostName));
            sb.AppendFormat(T(ctx, "<p>Report <code>{0}</code> - {1} UTC / {2} local ({3}) - ", "<p>Báo cáo <code>{0}</code> - {1} UTC / {2} giờ địa phương ({3}) - ") +
                T(ctx, "standards-based: ISO/IEC 27001:2022 Annex A first, then technical evidence.</p>\n", "dựa trên tiêu chuẩn: Phụ lục A ISO/IEC 27001:2022 trước, bằng chứng kỹ thuật sau.</p>\n"),
                E(ctx.ReportId),
                E(ctx.GeneratedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                E(ctx.GeneratedLocal.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)),
                E(ctx.TimeZoneId));
            sb.AppendLine(T(ctx, "<div class=\"disclaimer\"><strong>Disclaimer:</strong> ", "<div class=\"disclaimer\"><strong>Tuyên bố miễn trừ:</strong> ") +
                T(ctx, "This report is a mapping and evidence aid for one endpoint at one ", "Báo cáo này là công cụ đối chiếu và bằng chứng cho một máy trạm tại một ") +
                T(ctx, "moment. It is <strong>not</strong> an ISO/IEC 27001 certification, ", "thời điểm. Đây <strong>không phải</strong> chứng nhận ISO/IEC 27001, ") +
                T(ctx, "audit opinion, or compliance claim. Controls marked Not Assessed ", "ý kiến kiểm toán hay tuyên bố tuân thủ. Kiểm soát ghi Chưa đánh giá ") +
                T(ctx, "were not assessed. CIS Controls/Benchmarks and NIST CSF/SP 800-53 ", "chưa được đánh giá. CIS Controls/Benchmarks và NIST CSF/SP 800-53 ") +
                T(ctx, "are frameworks, not ISO standards; their references are ", "là khung tham chiếu, không phải tiêu chuẩn ISO; tham chiếu của chúng chỉ là ") +
                T(ctx, "cross-mappings only.</div>", "đối chiếu chéo.</div>"));
            sb.AppendLine("</header>");
        }

        // ------------------------------------------------------------- cover

        static void AppendCover(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportData data = ctx.Data;
            SystemReportAssessment a = ctx.Assessment;
            AssetInventory asset = data.Asset;
            sb.AppendLine("<section id=\"s0\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>0. Cover &amp; Executive Summary</h2>", "<h2>0. Trang bìa &amp; Tóm tắt điều hành</h2>"));
            AppendVerdictBanner(sb, ctx);
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "This page is the whole story in one screen - which computer this ", "Trang này là toàn bộ câu chuyện trong một màn hình - đây là máy tính nào, ") +
                T(ctx, "is, how healthy its security looks overall, the biggest risks, ", "mức bảo mật tổng thể ra sao, rủi ro lớn nhất, ") +
                T(ctx, "and what to fix first. The sections after it show the evidence.</p>", "và sửa gì trước. Các mục sau trình bày bằng chứng.</p>"));

            sb.AppendLine("<div class=\"scorewrap\">");
            sb.AppendLine(ScoreSvg(ctx, a.Score.Score));
            sb.AppendLine("<div>");
            sb.AppendFormat(T(ctx, "<p><strong>Overall posture score: {0}/100 - {1}</strong></p>\n", "<p><strong>Điểm tư thế tổng thể: {0}/100 - {1}</strong></p>\n"),
                a.Score.Score, E(a.Score.Grade));
            sb.AppendLine("<ul>");
            foreach (string component in a.Score.Components)
                sb.AppendFormat("<li>{0}</li>\n", E(component));
            sb.AppendLine("</ul>");
            sb.AppendFormat("<p class=\"sub\">{0}</p>\n", E(a.Score.Methodology));
            sb.AppendLine("</div></div>");

            sb.AppendLine("<div class=\"grid\">");
            Kpi(sb, T(ctx, "Asset ID", "Mã tài sản"), asset == null ? T(ctx, "Not collected", "Chưa thu thập") : asset.AssetIdShort);
            Kpi(sb, T(ctx, "Hostname", "Tên máy"), ctx.HostName);
            Kpi(sb, T(ctx, "Operating system", "Hệ điều hành"), ctx.OsDetails + " (" + ctx.Bitness + ")");
            Kpi(sb, T(ctx, "CIS subset", "Tập con CIS"), a.CisTotal == 0 ? T(ctx, "Not probed", "Chưa dò")
                : a.CisPass + "/" + a.CisTotal + T(ctx, " pass", " đạt"));
            Kpi(sb, T(ctx, "Risks (Critical/High)", "Rủi ro (Nghiêm trọng/Cao)"),
                a.Risks.Count(r => r.Band == "Critical") + " / " +
                a.Risks.Count(r => r.Band == "High"));
            Kpi(sb, T(ctx, "Installed programs", "Chương trình đã cài"), data.SoftwareTotal.ToString(CultureInfo.InvariantCulture));
            Kpi(sb, T(ctx, "Running services", "Dịch vụ đang chạy"), data.RunningServiceCount + T(ctx, " of ", " trên ") + data.ServiceTotal);
            Kpi(sb, T(ctx, "Listening endpoints", "Điểm cuối đang lắng nghe"), data.Listening.Count.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("</div>");
            AppendTicketSummary(sb, ctx);

            sb.AppendLine("<table><tbody>");
            Kv(sb, T(ctx, "Organization / scope", "Tổ chức / phạm vi"), E(ctx.Organization));
            Kv(sb, T(ctx, "Asset identity", "Định danh tài sản"), asset == null
                ? T(ctx, "Not collected - see collector notes in the appendix.", "Chưa thu thập - xem ghi chú bộ thu thập ở phụ lục.")
                : "<code>" + E(asset.AssetIdShort) + T(ctx, "</code> basis: ", "</code> cơ sở: ") +
                  E(asset.AssetIdBasis) + T(ctx, "; manufacturer/model: ", "; nhà sản xuất/model: ") +
                  E(asset.Manufacturer) + " " + E(asset.Model) +
                  T(ctx, "; assigned user: ", "; người dùng được gán: ") + E(MaskedAssignedUser(ctx)) +
                  T(ctx, "; department: ", "; bộ phận: ") + E(asset.Department.Length == 0
                      ? T(ctx, "(not set)", "(chưa đặt)") : asset.Department));
            Kv(sb, T(ctx, "Collector", "Bộ thu thập"), "AIO Tools IT Helpdesk " + E(ctx.ToolVersion) +
                T(ctx, " on .NET Framework ", " trên .NET Framework ") + E(ctx.NetFramework) +
                T(ctx, "; operator ", "; người vận hành ") + E(ctx.OperatorName) +
                " (" + (ctx.IsElevated ? T(ctx, "elevated administrator", "quản trị viên đã nâng quyền") : T(ctx, "standard user", "người dùng thường")) + ")");
            Kv(sb, T(ctx, "Timestamp", "Dấu thời gian"), E(ctx.GeneratedUtc.ToString(
                    "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)) +
                T(ctx, " UTC; local ", " UTC; giờ địa phương ") + E(ctx.GeneratedLocal.ToString(
                    "yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)) +
                " (" + E(ctx.TimeZoneId) + ")");
            if (!string.IsNullOrWhiteSpace(ctx.OperatorNote))
                Kv(sb, T(ctx, "Operator note", "Ghi chú người vận hành"), E(ctx.OperatorNote));
            if (!string.IsNullOrWhiteSpace(ctx.AuditorReplyEmail))
                Kv(sb, T(ctx, "Audit inquiry / reply-to", "Hỏi đáp kiểm toán / trả lời tới"), E(ctx.AuditorReplyEmail));
            Kv(sb, T(ctx, "Redaction state (applied before digest)", "Trạng thái che giấu (áp dụng trước mã băm)"), E(ctx.RedactionSummary));
            Kv(sb, T(ctx, "Report language", "Ngôn ngữ báo cáo"),
                ctx.Language.IsFallback
                    ? E(ctx.Language.AppLanguageName) + T(ctx, " app language has no full report translation yet; this report uses the documented English fallback. Evidence values from Windows/collectors stay verbatim.", " ngôn ngữ ứng dụng chưa có bản dịch báo cáo đầy đủ; báo cáo này dùng tiếng Anh dự phòng đã ghi rõ. Giá trị bằng chứng từ Windows/bộ thu thập giữ nguyên văn.")
                    : T(ctx, "English (follows app language; Vietnamese app language produces a Vietnamese report). Evidence values from Windows/collectors stay verbatim.", "Tiếng Việt (theo ngôn ngữ ứng dụng; ngôn ngữ ứng dụng tiếng Anh tạo báo cáo tiếng Anh). Giá trị bằng chứng từ Windows/bộ thu thập giữ nguyên văn."));
            Kv(sb, T(ctx, "SHA-256 integrity digest", "Mã băm toàn vẹn SHA-256"),
                "<code>" + E(ctx.Sha256Digest) + "</code><br>" +
                T(ctx, "<span class=\"sub\">Computed over the canonical report payload ", "<span class=\"sub\">Tính trên dữ liệu báo cáo chuẩn ") +
                T(ctx, "(all sections, after redaction). If the payload changes, the ", "(mọi mục, sau che giấu). Nếu dữ liệu thay đổi, ") +
                T(ctx, "digest changes. It is a plain hash over the canonical payload (not ", "mã băm thay đổi. Đây là mã băm thuần trên dữ liệu chuẩn (không phải ") +
                T(ctx, "over this HTML file bytes and not a digital signature): anyone ", "trên byte tệp HTML này và không phải chữ ký số): bất kỳ ai ") +
                T(ctx, "can recompute it, so it proves only that a payload matches this ", "cũng tính lại được, nên nó chỉ chứng minh dữ liệu khớp với ") +
                T(ctx, "digest, not who produced it or that the endpoint was secure.</span>", "mã băm này, không chứng minh ai tạo ra hay máy trạm an toàn.</span>"));
            sb.AppendLine("</tbody></table>");

            sb.AppendLine(T(ctx, "<h3>Top risks</h3>", "<h3>Rủi ro hàng đầu</h3>"));
            if (a.Risks.Count == 0)
            {
                sb.AppendLine("<p>" + Badge(ctx, "Pass") +
                    T(ctx, " No risks were derived from the collected evidence. ", " Không suy ra rủi ro nào từ bằng chứng đã thu thập. ") +
                    T(ctx, "That is not a guarantee of safety - see Not Assessed ", "Điều đó không bảo đảm an toàn - xem các kiểm soát Chưa đánh giá ") +
                    T(ctx, "controls and collector limits.</p>", "và giới hạn bộ thu thập.</p>"));
            }
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>ID</th><th>Risk</th><th>Rating</th></tr></thead><tbody>", "<table><thead><tr><th>Mã</th><th>Rủi ro</th><th>Xếp hạng</th></tr></thead><tbody>"));
                foreach (RiskItem risk in a.Risks.Take(5))
                {
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2} {3}/25</td></tr>\n",
                        E(risk.Id), E(risk.Title), BandBadge(ctx, risk.Band), risk.Rating);
                }
                sb.AppendLine("</tbody></table>");
            }

            sb.AppendLine(T(ctx, "<h3>Top recommendations</h3>", "<h3>Khuyến nghị hàng đầu</h3>"));
            if (a.Risks.Count == 0)
            {
                sb.AppendLine(T(ctx, "<p>Keep patching, keep backups tested, and re-run ", "<p>Tiếp tục vá lỗi, kiểm tra sao lưu, và chạy lại ") +
                    T(ctx, "this report after changes (Section 10 diff).</p>", "báo cáo này sau thay đổi (so sánh Mục 10).</p>"));
            }
            else
            {
                sb.AppendLine("<ol>");
                foreach (RiskItem risk in a.Risks.Take(5))
                {
                    sb.AppendFormat(T(ctx,
                        "<li><strong>{0}</strong> ({1}, effort {2}): {3}<br><span class=\"sub\">Owner: {4}; Due: {5}; Status: {6}</span></li>\n",
                        "<li><strong>{0}</strong> ({1}, công sức {2}): {3}<br><span class=\"sub\">Người phụ trách: {4}; Hạn: {5}; Trạng thái: {6}</span></li>\n"),
                        E(risk.Title), E(BandText(ctx, risk.Band)), E(risk.Effort),
                        E(risk.Recommendation), E(OwnerText(ctx)),
                        E(DueText(ctx, risk.Band)), E(StatusText(ctx)));
                }
                sb.AppendLine("</ol>");
            }
            sb.AppendLine("</section>");
        }

        // 30-second verdict: derived only from the existing score and
        // risk bands. It sits above the score so the first screen
        // answers "is this machine OK?" before the evidence tables.
        static void AppendVerdictBanner(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportAssessment a = ctx.Assessment;
            int critical = a.Risks.Count(r => r.Band == "Critical");
            int high = a.Risks.Count(r => r.Band == "High");
            int medium = a.Risks.Count(r => r.Band == "Medium");
            string cssClass;
            string headline;
            if (critical > 0 || a.Score.Score < 55)
            {
                cssClass = "v-err";
                headline = T(ctx, "Action needed now", "Cần xử lý ngay");
            }
            else if (high > 0 || a.Score.Score < 75)
            {
                cssClass = "v-warn";
                headline = T(ctx, "Needs attention", "Cần chú ý");
            }
            else
            {
                cssClass = "v-ok";
                headline = T(ctx, "Looks healthy", "Trông ổn");
            }
            sb.AppendLine("<div class=\"verdict " + cssClass + "\" role=\"status\">" +
                "<span class=\"dot\" aria-hidden=\"true\">&#9679;</span><div>");
            sb.AppendFormat("<strong>{0}</strong>\n", E(headline));
            sb.AppendFormat(T(ctx,
                "<p>Score {0}/100 ({1}) - {2} critical, {3} high, {4} medium risk(s) from the collected evidence.</p>\n",
                "<p>Điểm {0}/100 ({1}) - {2} rủi ro nghiêm trọng, {3} cao, {4} trung bình từ bằng chứng đã thu thập.</p>\n"),
                a.Score.Score, E(a.Score.Grade), critical, high, medium);
            if (a.Risks.Count > 0)
            {
                RiskItem first = a.Risks[0];
                sb.AppendLine("<p>" + T(ctx, "Start with: ", "Bắt đầu với: ") +
                    "<strong>" + E(first.Title) + "</strong> (" +
                    E(BandText(ctx, first.Band)) + ", " + first.Rating + "/25) - " +
                    T(ctx, "owner ", "người phụ trách ") + E(OwnerText(ctx)) +
                    T(ctx, ", due ", ", hạn ") + E(DueText(ctx, first.Band)) + ".</p>");
            }
            else
            {
                sb.AppendLine(T(ctx,
                    "<p>No risks were derived from the collected evidence. That is not a guarantee of safety - see Not Assessed controls and collector limits.</p>",
                    "<p>Không suy ra rủi ro nào từ bằng chứng đã thu thập. Điều đó không bảo đảm an toàn - xem các kiểm soát Chưa đánh giá và giới hạn bộ thu thập.</p>"));
            }
            sb.AppendLine("</div></div>");
        }

        // Plain-text block the helpdesk can paste into any ticket
        // system. Values reuse the same redacted/masked helpers as
        // the cover table, and the whole block is HTML-escaped.
        static void AppendTicketSummary(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportAssessment a = ctx.Assessment;
            AssetInventory asset = ctx.Data.Asset;
            sb.AppendLine(T(ctx, "<h3>Ticket-ready summary</h3>",
                "<h3>Tóm tắt sẵn sàng dán vào ticket</h3>"));
            sb.AppendLine(T(ctx,
                "<p class=\"sub\">Select the block below and copy it into your ticket system.</p>",
                "<p class=\"sub\">Chọn khối bên dưới và sao chép vào hệ thống ticket của bạn.</p>"));
            StringBuilder text = new StringBuilder();
            text.AppendLine(T(ctx, "System report summary", "Tóm tắt báo cáo hệ thống"));
            text.AppendLine(T(ctx, "Report: ", "Báo cáo: ") + ctx.ReportId +
                " - " + ctx.GeneratedLocal.ToString(
                    "yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
            text.AppendLine(T(ctx, "Machine: ", "Máy: ") + ctx.HostName +
                T(ctx, " (asset ", " (tài sản ") +
                (asset == null ? T(ctx, "not collected", "chưa thu thập")
                    : asset.AssetIdShort) + ")");
            text.AppendLine(T(ctx, "Assigned user: ", "Người dùng được gán: ") +
                MaskedAssignedUser(ctx));
            text.AppendLine(T(ctx, "OS: ", "Hệ điều hành: ") + ctx.OsDetails +
                " (" + ctx.Bitness + ")");
            text.AppendLine(T(ctx, "Posture score: ", "Điểm tư thế: ") +
                a.Score.Score + "/100 (" + a.Score.Grade + ")");
            text.AppendLine(T(ctx, "Risks: ", "Rủi ro: ") +
                a.Risks.Count(r => r.Band == "Critical") +
                T(ctx, " critical, ", " nghiêm trọng, ") +
                a.Risks.Count(r => r.Band == "High") +
                T(ctx, " high, ", " cao, ") +
                a.Risks.Count(r => r.Band == "Medium") +
                T(ctx, " medium, ", " trung bình, ") +
                a.Risks.Count(r => r.Band == "Low") +
                T(ctx, " low", " thấp"));
            text.AppendLine(T(ctx, "Top issues:", "Vấn đề hàng đầu:"));
            if (a.Risks.Count == 0)
                text.AppendLine(T(ctx,
                    "- None derived from the collected evidence.",
                    "- Không suy ra vấn đề nào từ bằng chứng đã thu thập."));
            foreach (RiskItem risk in a.Risks.Take(3))
                text.AppendLine("- [" + BandText(ctx, risk.Band) + " " +
                    risk.Rating + "/25] " + risk.Title);
            text.AppendLine(T(ctx, "Next actions:", "Hành động tiếp theo:"));
            if (a.Risks.Count == 0)
                text.AppendLine(T(ctx,
                    "- Keep patching, keep backups tested, and re-run this report after changes.",
                    "- Tiếp tục vá lỗi, kiểm tra sao lưu, và chạy lại báo cáo này sau thay đổi."));
            foreach (RiskItem risk in a.Risks.Take(3))
                text.AppendLine("- " + risk.Recommendation +
                    " (" + T(ctx, "Owner: ", "Người phụ trách: ") + OwnerText(ctx) +
                    T(ctx, "; Due: ", "; Hạn: ") + DueText(ctx, risk.Band) +
                    T(ctx, "; Status: ", "; Trạng thái: ") + StatusText(ctx) + ")");
            sb.AppendLine("<pre class=\"ticket\" tabindex=\"0\">" +
                E(text.ToString().TrimEnd()) + "</pre>");
        }

        static string OwnerText(ReportRenderContext ctx)
        {
            return T(ctx, "IT Support", "Hỗ trợ IT");
        }

        static string StatusText(ReportRenderContext ctx)
        {
            return T(ctx, "Open", "Đang mở");
        }

        // Default due window by severity, counted from the report date.
        static string DueText(ReportRenderContext ctx, string band)
        {
            int days;
            if (band == "Critical") days = 1;
            else if (band == "High") days = 7;
            else if (band == "Medium") days = 30;
            else days = 90;
            string date = ctx.GeneratedLocal.Date.AddDays(days).ToString(
                "yyyy-MM-dd", CultureInfo.InvariantCulture);
            return date + T(ctx,
                days == 1 ? " (within 1 day)" : " (within " + days + " days)",
                " (trong " + days + " ngày)");
        }

        static string ScoreSvg(ReportRenderContext ctx, int score)
        {
            // Pure SVG donut: circumference of r=52 is about 326.7.
            double filled = Math.Max(0, Math.Min(100, score)) / 100.0 * 326.7;
            string color = score >= 75 ? "#22c55e" : score >= 55 ? "#f59e0b" : "#ef4444";
            return "<svg width=\"140\" height=\"140\" viewBox=\"0 0 140 140\" role=\"img\" " +
                "aria-label=\"" + T(ctx, "Posture score ", "Điểm tư thế ") + score + T(ctx, " of 100", " trên 100") + "\">" +
                "<circle cx=\"70\" cy=\"70\" r=\"52\" fill=\"none\" stroke=\"#334155\" stroke-width=\"14\"/>" +
                "<circle cx=\"70\" cy=\"70\" r=\"52\" fill=\"none\" stroke=\"" + color +
                "\" stroke-width=\"14\" stroke-linecap=\"round\" stroke-dasharray=\"" +
                filled.ToString("0.0", CultureInfo.InvariantCulture) +
                " 326.7\" transform=\"rotate(-90 70 70)\"/>" +
                "<text x=\"70\" y=\"68\" text-anchor=\"middle\" font-size=\"30\" " +
                "font-weight=\"700\" fill=\"currentColor\">" + score + "</text>" +
                "<text x=\"70\" y=\"90\" text-anchor=\"middle\" font-size=\"11\" " +
                "fill=\"#94a3b8\">/ 100</text></svg>";
        }

        // --------------------------------------------------------------- ISO

        static void AppendIsoSection(StringBuilder sb, ReportRenderContext ctx)
        {
            sb.AppendLine("<section id=\"s1\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>1. ISO/IEC 27001:2022 Annex A Assessment</h2>", "<h2>1. Đánh giá Phụ lục A ISO/IEC 27001:2022</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "ISO/IEC 27001 Annex A is a checklist of 93 security controls. ", "Phụ lục A ISO/IEC 27001 là danh sách 93 kiểm soát bảo mật. ") +
                T(ctx, "This tool can only check the technical ones it can probe on ", "Công cụ này chỉ kiểm tra được các kiểm soát kỹ thuật dò được trên ") +
                T(ctx, "this PC, so each row says Pass, Partial, Fail, or honestly ", "máy này, nên mỗi hàng ghi Đạt, Một phần, Không đạt, hoặc trung thực là ") +
                T(ctx, "Not Assessed. ISO/IEC 27002:2022 gives implementation ", "Chưa đánh giá. ISO/IEC 27002:2022 đưa hướng dẫn triển khai ") +
                T(ctx, "guidance for the same controls.</p>", "cho cùng các kiểm soát.</p>"));
            int pass = ctx.Assessment.IsoRows.Count(r => r.Status == "Pass");
            int partial = ctx.Assessment.IsoRows.Count(r => r.Status == "Partial");
            int fail = ctx.Assessment.IsoRows.Count(r => r.Status == "Fail");
            int notAssessed = ctx.Assessment.IsoRows.Count(r =>
                r.Status == "Not Assessed" || r.Status == "N/A");
            sb.AppendFormat(T(ctx, "<p>{0} Pass &nbsp; {1} Partial &nbsp; {2} Fail ", "<p>{0} Đạt &nbsp; {1} Một phần &nbsp; {2} Không đạt ") +
                T(ctx, "&nbsp; {3} Not Assessed (of {4} rows shown; the remaining ", "&nbsp; {3} Chưa đánh giá (trên {4} hàng hiển thị; các kiểm soát Phụ lục A còn lại ") +
                T(ctx, "Annex A controls are not listed and were not assessed).</p>\n", "không được liệt kê và chưa được đánh giá).</p>\n"),
                Badge(ctx, "Pass"), Badge(ctx, "Partial"), Badge(ctx, "Fail"),
                Badge(ctx, "Not Assessed"), ctx.Assessment.IsoRows.Count);
            sb.AppendFormat(T(ctx, "<p class=\"sub\">Counts: Pass {0}, Partial {1}, ", "<p class=\"sub\">Số lượng: Đạt {0}, Một phần {1}, ") +
                T(ctx, "Fail {2}, Not Assessed/N/A {3}.</p>\n", "Không đạt {2}, Chưa đánh giá/N/A {3}.</p>\n"),
                pass, partial, fail, notAssessed);
            sb.AppendLine(T(ctx, "<table><thead><tr><th>Control</th><th>Status</th>", "<table><thead><tr><th>Kiểm soát</th><th>Trạng thái</th>") +
                T(ctx, "<th>Evidence (this endpoint)</th><th>Recommendation</th>", "<th>Bằng chứng (máy này)</th><th>Khuyến nghị</th>") +
                T(ctx, "<th>Framework cross-map</th></tr></thead><tbody>", "<th>Đối chiếu khung tham chiếu</th></tr></thead><tbody>"));
            foreach (IsoAssessmentRow row in ctx.Assessment.IsoRows)
            {
                sb.AppendFormat("<tr><td><code>{0}</code><br>{1}</td><td>{2}</td>" +
                    "<td>{3}</td><td>{4}</td><td class=\"sub\">{5}</td></tr>\n",
                    E(row.Control), E(row.Title), Badge(ctx, row.Status),
                    E(row.Evidence), E(row.Recommendation), E(row.FrameworkMap));
            }
            sb.AppendLine("</tbody></table>");
            sb.AppendLine("</section>");
        }

        static void AppendRiskSection(StringBuilder sb, ReportRenderContext ctx)
        {
            sb.AppendLine("<section id=\"s2\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>2. Risk &amp; Vulnerability Register (ISO/IEC 27005 style)</h2>", "<h2>2. Sổ đăng ký rủi ro &amp; lỗ hổng (phong cách ISO/IEC 27005)</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "Each risk says what could be harmed, what could cause it, the ", "Mỗi rủi ro nêu điều gì có thể bị hại, nguyên nhân, ") +
                T(ctx, "weakness that allows it, and how likely/serious it is. ", "điểm yếu cho phép nó, và mức khả năng/nghiêm trọng. ") +
                T(ctx, "Rating = Likelihood (1-5) x Impact (1-5): 15-25 Critical, ", "Xếp hạng = Khả năng (1-5) x Tác động (1-5): 15-25 Nghiêm trọng, ") +
                T(ctx, "10-14 High, 5-9 Medium, 1-4 Low. This follows the ", "10-14 Cao, 5-9 Trung bình, 1-4 Thấp. Điều này theo ") +
                T(ctx, "ISO/IEC 27005 risk identification/analysis approach; it is ", "cách nhận diện/phân tích rủi ro ISO/IEC 27005; đây ") +
                T(ctx, "not a CVSS score (no CVE feed is available to this tool).</p>", "không phải điểm CVSS (công cụ không có nguồn CVE).</p>"));
            if (ctx.Assessment.Risks.Count == 0)
            {
                sb.AppendLine(T(ctx, "<p>No risks derived from collected evidence. ", "<p>Không suy ra rủi ro từ bằng chứng đã thu thập. ") +
                    T(ctx, "Unassessed areas can still contain risk.</p>", "Khu vực chưa đánh giá vẫn có thể chứa rủi ro.</p>"));
            }
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>ID / Rating</th><th>Risk</th>", "<table><thead><tr><th>Mã / Xếp hạng</th><th>Rủi ro</th>") +
                    T(ctx, "<th>Asset / Threat / Vulnerability</th><th>L x I</th>", "<th>Tài sản / Mối đe dọa / Lỗ hổng</th><th>KN x TĐ</th>") +
                    T(ctx, "<th>Evidence</th><th>Controls</th></tr></thead><tbody>", "<th>Bằng chứng</th><th>Kiểm soát</th></tr></thead><tbody>"));
                foreach (RiskItem risk in ctx.Assessment.Risks)
                {
                    sb.AppendFormat("<tr><td>{0}<br>{1}<br>{2}/25</td>" +
                        "<td><strong>{3}</strong></td>" +
                        T(ctx, "<td>Asset: {4}<br>Threat: {5}<br>Vulnerability: {6}</td>", "<td>Tài sản: {4}<br>Mối đe dọa: {5}<br>Lỗ hổng: {6}</td>") +
                        "<td>{7} x {8}</td><td>{9}</td><td class=\"sub\">{10}</td></tr>\n",
                        E(risk.Id), BandBadge(ctx, risk.Band), risk.Rating,
                        E(risk.Title), E(risk.Asset), E(risk.Threat),
                        E(risk.Vulnerability), risk.Likelihood, risk.Impact,
                        E(risk.Evidence), E(risk.ControlMap));
                }
                sb.AppendLine("</tbody></table>");
            }
            sb.AppendLine("</section>");
        }

        static void AppendCisSection(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportAssessment a = ctx.Assessment;
            sb.AppendLine("<section id=\"s3\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>3. CIS Benchmark Detail (Windows 11 subset)</h2>", "<h2>3. Chi tiết CIS Benchmark (tập con Windows 11)</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "CIS Benchmarks are community hardening checklists (a ", "CIS Benchmarks là danh sách tăng cường bảo mật cộng đồng (một ") +
                T(ctx, "framework, not an ISO standard). This tool probes ", "khung tham chiếu, không phải tiêu chuẩn ISO). Công cụ này dò ") +
                a.CisTotal + T(ctx, " checks live in the registry/services. FAIL ", " kiểm tra trực tiếp trong registry/dịch vụ. KHÔNG ĐẠT ") +
                T(ctx, "means the setting differs from the benchmark - read the ", "nghĩa là cài đặt khác chuẩn - đọc ") +
                T(ctx, "impact note before changing it, because some settings can ", "ghi chú tác động trước khi thay đổi, vì một số cài đặt có thể ") +
                T(ctx, "break old printers or shares.</p>", "làm hỏng máy in cũ hoặc chia sẻ.</p>"));
            if (a.CisTotal == 0)
            {
                sb.AppendLine(T(ctx, "<p>Not collected: CIS probe did not run - see ", "<p>Chưa thu thập: dò CIS chưa chạy - xem ") +
                    T(ctx, "collector notes in the appendix.</p>", "ghi chú bộ thu thập ở phụ lục.</p>"));
            }
            else
            {
                int percent = (int)Math.Round(a.CisPass * 100.0 / a.CisTotal);
                sb.AppendFormat(T(ctx, "<p><strong>{0}/{1} pass ({2}%)</strong></p>", "<p><strong>{0}/{1} đạt ({2}%)</strong></p>") +
                    "<div class=\"bar\"><i style=\"width:{2}%\"></i></div>\n",
                    a.CisPass, a.CisTotal, percent);
                sb.AppendLine(T(ctx, "<table><thead><tr><th>CIS ID</th><th>Check</th>", "<table><thead><tr><th>Mã CIS</th><th>Kiểm tra</th>") +
                    T(ctx, "<th>Result</th><th>Expected vs actual</th><th>Risk</th>", "<th>Kết quả</th><th>Kỳ vọng so với thực tế</th><th>Rủi ro</th>") +
                    T(ctx, "<th>Impact &amp; remediation</th></tr></thead><tbody>", "<th>Tác động &amp; khắc phục</th></tr></thead><tbody>"));
                foreach (CisBenchmarkHelper.CisControl c in ctx.Data.Cis)
                {
                    string expected = CisBenchmarkHelper.ExpectedValueText(c, ctx.Language.Vietnamese) +
                        " (" + c.RegistryDisplayPath + ")";
                    sb.AppendFormat("<tr><td><code>{0}</code> {1}<br><span class=\"sub\">{2}</span></td>" +
                        T(ctx, "<td>{3}</td><td>{4}</td><td>Expected: {5}<br>Actual: {6}</td>", "<td>{3}</td><td>{4}</td><td>Kỳ vọng: {5}<br>Thực tế: {6}</td>") +
                        T(ctx, "<td>{7}</td><td>{8}<br><span class=\"sub\">Remediation: apply ", "<td>{7}</td><td>{8}<br><span class=\"sub\">Khắc phục: áp dụng ") +
                        T(ctx, "from the CIS Benchmark panel (restore point first), or set ", "từ bảng CIS Benchmark (điểm khôi phục trước), hoặc đặt ") +
                        T(ctx, "the documented value via Group Policy.</span></td></tr>\n", "giá trị được tài liệu hóa qua Group Policy.</span></td></tr>\n"),
                        E(c.CisId), E(c.Level),
                        E(CisBenchmarkHelper.CategoryText(c, ctx.Language.Vietnamese)),
                        E(CisBenchmarkHelper.TitleText(c, ctx.Language.Vietnamese)),
                        c.IsNotApplicable ? Badge(ctx, "N/A") : (c.IsCompliant ? Badge(ctx, "Pass") : Badge(ctx, "Fail")),
                        E(expected),
                        E(string.IsNullOrEmpty(c.CurrentValueText)
                            ? T(ctx, "(value absent / not compliant)", "(giá trị vắng mặt / không tuân thủ)") : c.CurrentValueText),
                        E(CisBenchmarkHelper.RiskText(c, ctx.Language.Vietnamese)),
                        E(CisBenchmarkHelper.ImpactText(c, ctx.Language.Vietnamese)));
                }
                sb.AppendLine("</tbody></table>");
            }
            sb.AppendLine("</section>");
        }

        // ------------------------------------------------------------- asset

        static void AppendAssetSection(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportData data = ctx.Data;
            AssetInventory asset = data.Asset;
            sb.AppendLine("<section id=\"s4\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>4. Asset Inventory (A.5.9 / ISO/IEC 20000-1 Clause 8.2)</h2>", "<h2>4. Kiểm kê tài sản (A.5.9 / ISO/IEC 20000-1 Điều 8.2)</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "You cannot protect or support what you do not know you have. ", "Bạn không thể bảo vệ hay hỗ trợ thứ mình không biết là có. ") +
                T(ctx, "This is the deduplicated hardware, software, update and ", "Đây là kiểm kê phần cứng, phần mềm, cập nhật và driver đã loại trùng ") +
                T(ctx, "driver inventory for this one asset.</p>", "cho tài sản này.</p>"));
            if (asset == null)
            {
                sb.AppendLine(T(ctx, "<p>Not collected: asset inventory collector ", "<p>Chưa thu thập: bộ thu thập kiểm kê tài sản ") +
                    T(ctx, "failed - see appendix collector notes.</p>", "thất bại - xem ghi chú bộ thu thập ở phụ lục.</p>"));
            }
            else
            {
                sb.AppendLine("<table><tbody>");
                Kv(sb, "Asset ID", "<code>" + E(asset.AssetIdShort) + "</code> (" +
                    E(asset.AssetIdBasis) + ")");
                Kv(sb, T(ctx, "Serial number", "Số sê-ri"), E(MaskedSerial(ctx)));
                Kv(sb, T(ctx, "Manufacturer / model", "Nhà sản xuất / model"),
                    E(asset.Manufacturer + " " + asset.Model));
                Kv(sb, T(ctx, "Assigned user / department", "Người dùng được gán / bộ phận"),
                    E(MaskedAssignedUser(ctx)) + " / " +
                    E(asset.Department.Length == 0 ? "(not set)" : asset.Department));
                Kv(sb, "CPU", E(asset.CpuSummary));
                Kv(sb, "RAM", E(asset.RamTotalGiB.ToString("0.0",
                    CultureInfo.InvariantCulture) + T(ctx, " GiB total", " GiB tổng")) +
                    ListHtml(ctx, asset.RamModules));
                Kv(sb, T(ctx, "Disks", "Ổ đĩa"), ListHtml(ctx, asset.Disks));
                Kv(sb, T(ctx, "Volumes", "Ổ logic"), ListHtml(ctx, asset.Volumes));
                Kv(sb, T(ctx, "Graphics", "Đồ họa"), ListHtml(ctx, asset.Gpus));
                Kv(sb, T(ctx, "Board / BIOS", "Bo mạch / BIOS"), ListHtml(ctx, asset.BoardAndBios));
                Kv(sb, T(ctx, "Software summary", "Tóm tắt phần mềm"), ListHtml(ctx, asset.SoftwareSummary));
                sb.AppendLine("</tbody></table>");
                foreach (string warning in asset.Warnings)
                    sb.AppendFormat(T(ctx, "<p class=\"sub\">Inventory note: {0}</p>\n", "<p class=\"sub\">Ghi chú kiểm kê: {0}</p>\n"), E(warning));
            }

            sb.AppendFormat(T(ctx, "<h3>Installed software ({0} total, showing {1})</h3>\n", "<h3>Phần mềm đã cài (tổng {0}, hiển thị {1})</h3>\n"),
                data.SoftwareTotal, data.Software.Count);
            sb.AppendLine(T(ctx, "<p class=\"sub\">Source: registry uninstall keys ", "<p class=\"sub\">Nguồn: khóa registry gỡ cài đặt ") +
                T(ctx, "(HKLM/HKCU, 64-bit and 32-bit views), de-duplicated by ", "(HKLM/HKCU, chế độ xem 64-bit và 32-bit), loại trùng theo ") +
                T(ctx, "name+version+publisher; OS system components excluded. ", "tên+phiên bản+nhà phát hành; thành phần hệ thống bị loại. ") +
                T(ctx, "Store/UWP apps and portable programs without an uninstall ", "Ứng dụng Store/UWP và chương trình di động không có mục gỡ cài đặt ") +
                T(ctx, "entry are not listed. \"Outdated\" cannot be judged offline ", "không được liệt kê. Không thể phán đoán \"lỗi thời\" ngoại tuyến ") +
                T(ctx, "without a vendor version feed, so no such claim is made.</p>", "khi không có nguồn phiên bản nhà cung cấp, nên không tuyên bố như vậy.</p>"));
            if (data.Software.Count == 0)
            {
                sb.AppendLine(T(ctx, "<p>Not collected or no registered programs found.</p>", "<p>Chưa thu thập hoặc không tìm thấy chương trình đã đăng ký.</p>"));
            }
            else
            {
                sb.AppendLine(T(ctx, "<details open><summary>Software table (", "<details open><summary>Bảng phần mềm (") +
                    data.Software.Count + T(ctx, " rows)</summary>", " dòng)</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Program</th><th>Version</th>", "<table><thead><tr><th>Chương trình</th><th>Phiên bản</th>") +
                    T(ctx, "<th>Publisher</th><th>Install date</th><th>Size</th>", "<th>Nhà phát hành</th><th>Ngày cài</th><th>Dung lượng</th>") +
                    T(ctx, "<th>Source</th></tr></thead><tbody>", "<th>Nguồn</th></tr></thead><tbody>"));
                foreach (SoftwareItem item in data.Software)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td>" +
                        "<td>{3}</td><td>{4}</td><td class=\"sub\">{5}</td></tr>\n",
                        E(item.Name),
                        E(item.Version.Length == 0 ? T(ctx, "(not recorded)", "(không ghi nhận)") : item.Version),
                        E(item.Publisher.Length == 0 ? "(not recorded)" : item.Publisher),
                        E(item.InstallDate.Length == 0 ? "(not recorded)" : item.InstallDate),
                        item.SizeKb > 0
                            ? E((item.SizeKb / 1024.0).ToString("0.0",
                                CultureInfo.InvariantCulture) + " MB")
                            : "(not recorded)",
                        E(item.Source));
                }
                sb.AppendLine("</tbody></table></details>");
                if (data.SoftwareTotal > data.Software.Count)
                    sb.AppendFormat(T(ctx, "<p class=\"sub\">Capped at {0} rows; ", "<p class=\"sub\">Giới hạn {0} hàng; ") +
                        T(ctx, "{1} more program(s) not shown.</p>\n", "{1} chương trình nữa không hiển thị.</p>\n"),
                        data.Software.Count,
                        data.SoftwareTotal - data.Software.Count);
            }

            sb.AppendFormat(T(ctx, "<h3>Windows updates / hotfixes ({0} shown)</h3>\n", "<h3>Cập nhật Windows / hotfix (hiển thị {0})</h3>\n"),
                data.Hotfixes.Count);
            sb.AppendFormat("<p class=\"sub\">{0}</p>\n", E(data.HotfixNote));
            if (data.Hotfixes.Count > 0)
            {
                sb.AppendLine(T(ctx, "<details><summary>Hotfix table (", "<details><summary>Bảng bản vá (") +
                    data.Hotfixes.Count + T(ctx, " rows)</summary>", " dòng)</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>HotFix ID</th>", "<table><thead><tr><th>Mã HotFix</th>") +
                    T(ctx, "<th>Description</th><th>Installed on</th></tr></thead><tbody>", "<th>Mô tả</th><th>Ngày cài</th></tr></thead><tbody>"));
                foreach (HotfixItem hotfix in data.Hotfixes)
                {
                    sb.AppendFormat("<tr><td><code>{0}</code></td><td>{1}</td><td>{2}</td></tr>\n",
                        E(hotfix.HotFixId), E(hotfix.Description),
                        E(hotfix.InstalledOn.Length == 0
                            ? "(not recorded)" : hotfix.InstalledOn));
                }
                sb.AppendLine("</tbody></table></details>");
            }

            sb.AppendFormat(T(ctx, "<h3>Third-party / essential drivers ({0} shown)</h3>\n", "<h3>Driver bên thứ ba / thiết yếu (hiển thị {0})</h3>\n"),
                data.Drivers.Count);
            if (data.Drivers.Count == 0)
            {
                sb.AppendLine(T(ctx, "<p>Not collected, or no OEM/essential drivers ", "<p>Chưa thu thập, hoặc không có driver OEM/thiết yếu nào ") +
                    T(ctx, "matched the DeviceDriverHelper filter.</p>", "khớp bộ lọc DeviceDriverHelper.</p>"));
            }
            else
            {
                sb.AppendLine(T(ctx, "<details><summary>Driver table (", "<details><summary>Bảng driver (") +
                    data.Drivers.Count + T(ctx, " rows)</summary>", " dòng)</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Device</th><th>Class</th>", "<table><thead><tr><th>Thiết bị</th><th>Lớp</th>") +
                    T(ctx, "<th>Provider</th><th>Version</th><th>INF</th><th>Signed</th>", "<th>Nhà cung cấp</th><th>Phiên bản</th><th>INF</th><th>Đã ký</th>") +
                    "</tr></thead><tbody>");
                foreach (DeviceDriverHelper.DriverInfo driver in data.Drivers)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td>" +
                        "<td>{3}</td><td><code>{4}</code></td><td>{5}</td></tr>\n",
                        E(driver.DeviceName), E(driver.DeviceClass),
                        E(driver.Provider), E(driver.Version), E(driver.InfName),
                        driver.IsSigned ? Badge(ctx, "Pass") : Badge(ctx, "Partial"));
                }
                sb.AppendLine("</tbody></table></details>");
            }
            sb.AppendLine("</section>");
        }

        // --------------------------------------------------------- processes

        static void AppendProcessSection(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportData data = ctx.Data;
            sb.AppendLine("<section id=\"s5\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>5. Processes, Services, Startup &amp; Scheduled Tasks</h2>", "<h2>5. Tiến trình, Dịch vụ, Khởi động &amp; Tác vụ hẹn giờ</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "What is running right now, what starts automatically, and ", "Điều gì đang chạy ngay bây giờ, điều gì tự khởi động, và ") +
                T(ctx, "what is scheduled. Flags here are observations to review, ", "điều gì được hẹn giờ. Cờ ở đây là quan sát cần rà soát, ") +
                T(ctx, "not accusations - many legitimate updaters run from ", "không phải cáo buộc - nhiều trình cập nhật hợp lệ chạy từ ") +
                T(ctx, "AppData. Publisher text comes from the file version ", "AppData. Thông tin nhà phát hành lấy từ tài nguyên phiên bản tệp; ") +
                T(ctx, "resource; the Authenticode signer chain was not verified.</p>", "chuỗi người ký Authenticode chưa được xác minh.</p>"));

            sb.AppendFormat(T(ctx, "<h3>Running processes ({0} total, top {1} by memory)</h3>\n", "<h3>Tiến trình đang chạy (tổng {0}, {1} hàng đầu theo bộ nhớ)</h3>\n"),
                data.ProcessTotal, data.Processes.Count);
            if (data.Processes.Count == 0)
                sb.AppendLine(T(ctx, "<p>Not collected.</p>", "<p>Chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<details open><summary>Process table</summary>", "<details open><summary>Bảng tiến trình</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Process</th><th>PID</th>", "<table><thead><tr><th>Tiến trình</th><th>PID</th>") +
                    T(ctx, "<th>Memory</th><th>Path</th><th>Publisher (unverified)</th>", "<th>Bộ nhớ</th><th>Đường dẫn</th><th>Nhà phát hành (chưa xác minh)</th>") +
                    T(ctx, "<th>Observation</th></tr></thead><tbody>", "<th>Quan sát</th></tr></thead><tbody>"));
                foreach (ProcessItem process in data.Processes)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2} MB</td>" +
                        "<td><code>{3}</code></td><td>{4}</td><td>{5}</td></tr>\n",
                        E(process.Name), process.Pid,
                        (process.WorkingSetBytes / 1048576.0).ToString("0",
                            CultureInfo.InvariantCulture),
                        E(process.Path.Length == 0
                            ? T(ctx, "(not exposed)", "(không lộ diện)") : process.Path),
                        E(process.PublisherText.Length == 0
                            ? T(ctx, "(none recorded)", "(không ghi nhận)") : process.PublisherText),
                        E(process.Observation));
                }
                sb.AppendLine("</tbody></table></details>");
            }

            sb.AppendFormat(T(ctx, "<h3>Windows services ({0} running of {1} total, ", "<h3>Dịch vụ Windows ({0} đang chạy trên tổng {1}, ") +
                T(ctx, "showing {2})</h3>\n", "hiển thị {2})</h3>\n"),
                data.RunningServiceCount, data.ServiceTotal, data.Services.Count);
            if (data.Services.Count == 0)
                sb.AppendLine(T(ctx, "<p>Not collected.</p>", "<p>Chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<details><summary>Service table (running first)</summary>", "<details><summary>Bảng dịch vụ (đang chạy trước)</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Service</th><th>Display name</th>", "<table><thead><tr><th>Dịch vụ</th><th>Tên hiển thị</th>") +
                    T(ctx, "<th>Status</th><th>Start type</th></tr></thead><tbody>", "<th>Trạng thái</th><th>Loại khởi động</th></tr></thead><tbody>"));
                foreach (ServiceItem service in data.Services)
                {
                    sb.AppendFormat("<tr><td><code>{0}</code></td><td>{1}</td>" +
                        "<td>{2}</td><td>{3}</td></tr>\n",
                        E(service.Name), E(service.DisplayName),
                        service.Status == "Running" ? Badge(ctx, "Pass")
                            : "<span class=\"badge b-off\">" + E(service.Status) + "</span>",
                        E(service.StartType));
                }
                sb.AppendLine("</tbody></table></details>");
            }

            sb.AppendFormat(T(ctx, "<h3>Startup items ({0} shown)</h3>\n", "<h3>Mục khởi động (hiển thị {0})</h3>\n"), data.Startup.Count);
            if (data.Startup.Count == 0)
                sb.AppendLine(T(ctx, "<p>None found in Run keys / Startup folders, or not collected.</p>", "<p>Không tìm thấy trong khóa Run / thư mục Startup, hoặc chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Name</th><th>Command</th>", "<table><thead><tr><th>Tên</th><th>Lệnh</th>") +
                    T(ctx, "<th>Source</th><th>Observation</th></tr></thead><tbody>", "<th>Nguồn</th><th>Quan sát</th></tr></thead><tbody>"));
                foreach (StartupItemInfo item in data.Startup)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td><code>{1}</code></td>" +
                        "<td>{2}</td><td>{3}</td></tr>\n",
                        E(item.Name), E(item.Command), E(item.Source),
                        E(item.Observation));
                }
                sb.AppendLine("</tbody></table>");
            }

            sb.AppendFormat(T(ctx, "<h3>Scheduled tasks ({0} total, showing {1})</h3>\n", "<h3>Tác vụ hẹn giờ (tổng {0}, hiển thị {1})</h3>\n"),
                data.TaskTotal, data.Tasks.Count);
            sb.AppendFormat("<p class=\"sub\">{0}</p>\n", E(data.TaskNote));
            if (data.Tasks.Count > 0)
            {
                sb.AppendLine(T(ctx, "<details><summary>Scheduled task table</summary>", "<details><summary>Bảng tác vụ hẹn giờ</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Task</th><th>Status</th>", "<table><thead><tr><th>Tác vụ</th><th>Trạng thái</th>") +
                    T(ctx, "<th>Next run</th></tr></thead><tbody>", "<th>Lần chạy tiếp</th></tr></thead><tbody>"));
                foreach (ScheduledTaskItem task in data.Tasks)
                {
                    sb.AppendFormat("<tr><td><code>{0}</code></td><td>{1}</td><td>{2}</td></tr>\n",
                        E(task.Name), E(task.Status), E(task.NextRun));
                }
                sb.AppendLine("</tbody></table></details>");
            }
            sb.AppendLine("</section>");
        }

        // ----------------------------------------------------------- network

        static void AppendNetworkSection(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportData data = ctx.Data;
            sb.AppendLine("<section id=\"s6\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>6. Network (A.8.20 / A.8.21)</h2>", "<h2>6. Mạng (A.8.20 / A.8.21)</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "How this PC connects, which doors (ports) it leaves open ", "Máy này kết nối thế nào, cánh cửa (cổng) nào để mở ") +
                T(ctx, "for other devices, and which Wi-Fi networks it remembers. ", "cho thiết bị khác, và mạng Wi-Fi nào được ghi nhớ. ") +
                T(ctx, "IP addresses may be masked by the redaction settings.</p>", "Địa chỉ IP có thể bị che theo cài đặt che giấu.</p>"));

            sb.AppendLine(T(ctx, "<h3>Adapters</h3>", "<h3>Bộ điều hợp</h3>"));
            if (data.Adapters.Count == 0)
                sb.AppendLine(T(ctx, "<p>No active adapters found, or not collected.</p>", "<p>Không tìm thấy bộ điều hợp đang hoạt động, hoặc chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Adapter</th><th>Type / MAC</th>", "<table><thead><tr><th>Bộ điều hợp</th><th>Loại / MAC</th>") +
                    T(ctx, "<th>IPv4</th><th>Gateway</th><th>DNS</th><th>Speed</th>", "<th>IPv4</th><th>Cổng mặc định</th><th>DNS</th><th>Tốc độ</th>") +
                    "</tr></thead><tbody>");
                foreach (AdapterItem adapter in data.Adapters)
                {
                    sb.AppendFormat("<tr><td>{0}<br><span class=\"sub\">{1}</span></td>" +
                        "<td>{2}<br><code>{3}</code></td><td>{4}</td><td>{5}</td>" +
                        "<td>{6}</td><td>{7}</td></tr>\n",
                        E(adapter.Name), E(adapter.Description), E(adapter.Type),
                        E(adapter.Mac),
                        E(adapter.Ipv4.Length == 0 ? T(ctx, "(none)", "(không có)") : adapter.Ipv4),
                        E(adapter.Gateway.Length == 0 ? T(ctx, "(none)", "(không có)") : adapter.Gateway),
                        E(adapter.Dns.Length == 0 ? T(ctx, "(auto / IPv6)", "(tự động / IPv6)") : adapter.Dns),
                        E(adapter.Speed));
                }
                sb.AppendLine("</tbody></table>");
            }

            sb.AppendFormat(T(ctx, "<h3>Listening ports ({0} shown, with owning process)</h3>\n", "<h3>Cổng đang lắng nghe (hiển thị {0}, kèm tiến trình sở hữu)</h3>\n"),
                data.Listening.Count);
            sb.AppendLine(T(ctx, "<p class=\"sub\">PID mapping from the existing ", "<p class=\"sub\">Ánh xạ PID từ bộ thu thập hiện có ") +
                T(ctx, "NetworkMonitor GetExtendedTcpTable/GetExtendedUdpTable ", "NetworkMonitor GetExtendedTcpTable/GetExtendedUdpTable ") +
                T(ctx, "collector. A listening port is normal for many services; ", ". Cổng lắng nghe là bình thường với nhiều dịch vụ; ") +
                T(ctx, "confirm each one is required and firewall-scoped.</p>", "xác nhận từng cổng là cần thiết và được giới hạn bởi tường lửa.</p>"));
            if (data.Listening.Count == 0)
                sb.AppendLine(T(ctx, "<p>No listening endpoints found, or not collected.</p>", "<p>Không tìm thấy điểm cuối lắng nghe, hoặc chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<details open><summary>Listening port table</summary>", "<details open><summary>Bảng cổng lắng nghe</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Protocol</th><th>Address</th>", "<table><thead><tr><th>Giao thức</th><th>Địa chỉ</th>") +
                    T(ctx, "<th>Port</th><th>Process</th><th>PID</th></tr></thead><tbody>", "<th>Cổng</th><th>Tiến trình</th><th>PID</th></tr></thead><tbody>"));
                foreach (NetworkMonitor.ListeningPort port in data.Listening)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td>" +
                        "<td>{3}</td><td>{4}</td></tr>\n",
                        E(port.Protocol), E(port.Address), port.Port,
                        E(port.ProcessName), port.ProcessId);
                }
                sb.AppendLine("</tbody></table></details>");
            }

            sb.AppendLine(T(ctx, "<h3>Firewall</h3><ul>", "<h3>Tường lửa</h3><ul>"));
            foreach (string profile in data.Security.FirewallProfiles)
                sb.AppendFormat("<li>{0}</li>\n", E(profile));
            sb.AppendLine("</ul>");

            sb.AppendLine(T(ctx, "<h3>Saved Wi-Fi profiles</h3>", "<h3>Hồ sơ Wi-Fi đã lưu</h3>"));
            sb.AppendFormat("<p class=\"sub\">{0}</p>\n", E(data.WifiNote));
            if (data.WifiProfiles.Count == 0)
                sb.AppendLine(T(ctx, "<p>No saved profiles listed.</p>", "<p>Không liệt kê hồ sơ đã lưu.</p>"));
            else
            {
                sb.AppendLine("<div class=\"chips\">");
                foreach (string ssid in data.WifiProfiles)
                {
                    string shown = ctx.Redaction != null && ctx.Redaction.MaskWifi
                        ? T(ctx, "[Wi-Fi redacted]", "[Wi-Fi đã che]") : ssid;
                    sb.AppendFormat("<span class=\"chip\">{0}</span>", E(shown));
                }
                sb.AppendLine("</div>");
            }

            sb.AppendFormat(T(ctx, "<h3>Custom HOSTS entries ({0})</h3>\n", "<h3>Mục HOSTS tùy chỉnh ({0})</h3>\n"),
                ctx.CustomHosts.Count);
            if (ctx.CustomHosts.Count == 0)
                sb.AppendLine(T(ctx, "<p>No non-comment custom entries in the hosts file.</p>", "<p>Không có mục tùy chỉnh không phải chú thích trong tệp hosts.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>#</th><th>Entry</th></tr></thead><tbody>", "<table><thead><tr><th>#</th><th>Mục</th></tr></thead><tbody>"));
                int limit = Math.Min(40, ctx.CustomHosts.Count);
                for (int i = 0; i < limit; i++)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td><code>{1}</code></td></tr>\n",
                        i + 1, E(ctx.CustomHosts[i]));
                }
                sb.AppendLine("</tbody></table>");
                if (ctx.CustomHosts.Count > limit)
                    sb.AppendFormat(T(ctx, "<p class=\"sub\">Showing {0} of {1} entries.</p>\n", "<p class=\"sub\">Hiển thị {0} trên {1} mục.</p>\n"),
                        limit, ctx.CustomHosts.Count);
            }
            sb.AppendLine("</section>");
        }

        // ---------------------------------------------------------- security

        static void AppendSecuritySection(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportData data = ctx.Data;
            SecurityPosture sec = data.Security;
            sb.AppendLine("<section id=\"s7\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>7. Security Posture</h2>", "<h2>7. Tư thế bảo mật</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "The built-in guards: antivirus, firewall, disk encryption, ", "Các lớp bảo vệ tích hợp: chống virus, tường lửa, mã hóa ổ đĩa, ") +
                T(ctx, "secure boot, admin prompts, accounts, script blocking, and ", "khởi động an toàn, nhắc quyền quản trị, tài khoản, chặn script, và ") +
                T(ctx, "the optional YARA malware-triage scan.</p>", "quét phân loại mã độc YARA tùy chọn.</p>"));

            sb.AppendLine("<table><tbody>");
            Kv(sb, T(ctx, "Antivirus / Defender", "Chống virus / Defender"), E(sec.DefenderText) + "<br>" +
                E(sec.AntivirusText));
            Kv(sb, T(ctx, "Firewall", "Tường lửa"), E(string.Join("; ", sec.FirewallProfiles.ToArray())));
            Kv(sb, "BitLocker", E(string.Join("; ", sec.BitLockerVolumes.ToArray())));
            Kv(sb, "Secure Boot / TPM", E(sec.SecureBootText) + "<br>" + E(sec.TpmText));
            Kv(sb, T(ctx, "User Account Control", "Kiểm soát tài khoản người dùng"), E(sec.UacText));
            Kv(sb, T(ctx, "Updates", "Cập nhật"), E(data.HotfixNote));
            Kv(sb, T(ctx, "Active controls / exceptions", "Kiểm soát đang bật / ngoại lệ"),
                ctx.ActiveControlsCount + T(ctx, " active control(s), ", " kiểm soát đang bật, ") +
                ctx.ExceptionsCount + T(ctx, " security exception(s) flagged", " ngoại lệ bảo mật được gắn cờ"));
            sb.AppendLine("</tbody></table>");

            sb.AppendLine(T(ctx, "<h3>7.1 Hardening policy toggles (A.8.9) - saved app options, not live-probed</h3>", "<h3>7.1 Công tắc chính sách tăng cường (A.8.9) - tùy chọn ứng dụng đã lưu, không thăm dò trực tiếp</h3>"));
            sb.AppendLine(T(ctx, "<p class=\"sub\">Source: this app's saved Options (toggles the operator set in this app). ", "<p class=\"sub\">Nguồn: Tùy chọn đã lưu của ứng dụng này (công tắc người vận hành đặt trong ứng dụng). ") +
                T(ctx, "These rows are NOT a live registry/service probe: a toggle changed outside this app, reverted by policy, ", "Các dòng này KHÔNG phải thăm dò registry/dịch vụ trực tiếp: công tắc bị đổi ngoài ứng dụng, bị chính sách hoàn lại, ") +
                T(ctx, "or needing a restart may differ from live Windows state. Live evidence is in the collector sections.</p>", "hoặc cần khởi động lại có thể khác trạng thái Windows thực tế. Bằng chứng trực tiếp nằm ở các mục thu thập.</p>"));
            sb.AppendLine(T(ctx, "<table><thead><tr><th>Domain</th><th>Control</th>", "<table><thead><tr><th>Miền</th><th>Kiểm soát</th>") +
                T(ctx, "<th>State</th><th>ISO</th><th>CIS ref</th></tr></thead><tbody>", "<th>Trạng thái</th><th>ISO</th><th>Tham chiếu CIS</th></tr></thead><tbody>"));
            foreach (ReportPolicyRow row in ctx.PolicyRows)
            {
                string state = !row.IsApplied
                    ? "<span class=\"badge b-off\">" + T(ctx, "Not set in app (saved)", "Chưa đặt trong ứng dụng (đã lưu)") + "</span>"
                    : row.IsSecurityExceptionWhenApplied
                        ? Badge(ctx, "Partial") + T(ctx, " Set in app (exception, saved)", " Đã đặt trong ứng dụng (ngoại lệ, đã lưu)")
                        : Badge(ctx, "Partial") + T(ctx, " Set in app (saved, not live-verified)", " Đã đặt trong ứng dụng (đã lưu, chưa xác minh trực tiếp)");
                sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td>" +
                    "<td><code>{3}</code></td><td>{4}</td></tr>\n",
                    E(row.Domain), E(row.ControlName), state,
                    E(row.IsoControl), E(row.CisRef));
            }
            sb.AppendLine("</tbody></table>");

            sb.AppendLine(T(ctx, "<h3>7.2 Execution control (A.8.7 / A.8.9)</h3>", "<h3>7.2 Kiểm soát thực thi (A.8.7 / A.8.9)</h3>"));
            sb.AppendFormat(T(ctx, "<p class=\"sub\">Script-extension block action: ", "<p class=\"sub\">Hành động chặn phần mở rộng script: ") +
                T(ctx, "<code>{0}</code>. Blocking stops accidental/unauthorized ", "<code>{0}</code>. Việc chặn ngăn thực thi script và LOLBin vô tình/không được phép; ") +
                T(ctx, "script and LOLBin execution; test recovery access before ", "hãy kiểm tra quyền truy cập khôi phục trước khi ") +
                T(ctx, "blocking cmd.exe.</p>\n", "chặn cmd.exe.</p>\n"), E(ctx.BlockExtensionAction));
            ChipList(sb, ctx, T(ctx, "Blocked script extensions (", "Phần mở rộng script bị chặn (") +
                ctx.BlockedExtensions.Count + ")", ctx.BlockedExtensions);
            ChipList(sb, ctx, T(ctx, "Blocked interpreters via IFEO (", "Trình thông dịch bị chặn qua IFEO (") +
                ctx.BlockedInterpreters.Count + ")", ctx.BlockedInterpreters);
            ChipList(sb, ctx, T(ctx, "Blocked LOLBins via IFEO (", "LOLBin bị chặn qua IFEO (") +
                ctx.BlockedLolBins.Count + ")", ctx.BlockedLolBins);

            sb.AppendFormat(T(ctx, "<h3>7.3 Local accounts ({0})</h3>\n", "<h3>7.3 Tài khoản cục bộ ({0})</h3>\n"), data.Accounts.Count);
            if (data.Accounts.Count == 0)
                sb.AppendLine(T(ctx, "<p>Not collected.</p>", "<p>Chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Account</th><th>Enabled</th>", "<table><thead><tr><th>Tài khoản</th><th>Đã bật</th>") +
                    T(ctx, "<th>Locked out</th><th>Administrator</th></tr></thead><tbody>", "<th>Bị khóa</th><th>Quản trị viên</th></tr></thead><tbody>"));
                foreach (AccountItem account in data.Accounts)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td><td>{3}</td></tr>\n",
                        E(account.Name),
                        account.Disabled ? T(ctx, "Disabled", "Đã tắt") : T(ctx, "Enabled", "Đã bật"),
                        account.Lockout ? Badge(ctx, "Fail") + T(ctx, " Yes", " Có") : T(ctx, "No", "Không"),
                        account.IsAdministrator ? T(ctx, "Yes", "Có") : T(ctx, "No", "Không"));
                }
                sb.AppendLine("</tbody></table>");
                sb.AppendLine(T(ctx, "<p class=\"sub\">Administrator membership is ", "<p class=\"sub\">Thành viên quản trị viên được ") +
                    T(ctx, "matched by the en-US group name \"Administrators\"; on ", "khớp theo tên nhóm en-US \"Administrators\"; trên ") +
                    T(ctx, "localized Windows it may under-report. Domain/Entra ", "Windows bản địa hóa có thể báo thiếu. Tài khoản Domain/Entra ") +
                    T(ctx, "accounts are not listed.</p>", "không được liệt kê.</p>"));
            }

            sb.AppendLine(T(ctx, "<h3>7.4 YARA malware &amp; IOC triage (A.8.7 / A.5.24)</h3>", "<h3>7.4 Phân loại mã độc &amp; IOC bằng YARA (A.8.7 / A.5.24)</h3>"));
            if (ctx.Yara == null)
            {
                sb.AppendLine(T(ctx, "<p>Not run: no YARA scan is attached to this ", "<p>Chưa chạy: không có lần quét YARA nào đính kèm báo cáo này. ") +
                    T(ctx, "report. Run YARA Scanner, then generate the report ", "Hãy chạy Máy quét YARA, rồi tạo lại báo cáo ") +
                    T(ctx, "again to embed findings here (covered by the digest).</p>", "để nhúng phát hiện vào đây (được bao phủ bởi bản tóm tắt).</p>"));
            }
            else
            {
                // Renumbered for Batch G: YARA is subsection 7.4 of the
                // security posture section (was standalone Section 7).
                sb.AppendLine(YaraScannerHelper.BuildHtmlSection(ctx.Yara,
                    T(ctx, "YARA scan detail", "Chi tiết quét YARA")));
            }
            sb.AppendLine("</section>");
        }

        // ------------------------------------------------------- reliability

        static void AppendReliabilitySection(StringBuilder sb, ReportRenderContext ctx)
        {
            SystemReportData data = ctx.Data;
            sb.AppendLine("<section id=\"s8\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>8. Reliability &amp; Health</h2>", "<h2>8. Độ tin cậy &amp; Sức khỏe</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "Has this PC been crashing, running out of disk, or showing ", "Máy này có bị treo, hết dung lượng ổ đĩa, hay hiển thị ") +
                T(ctx, "hardware warnings? Repeated crashes usually mean a driver, ", "cảnh báo phần cứng không? Treo lặp lại thường nghĩa là vấn đề driver, ") +
                T(ctx, "disk, memory or power problem worth fixing before data loss.</p>", "ổ đĩa, bộ nhớ hoặc nguồn cần sửa trước khi mất dữ liệu.</p>"));

            sb.AppendLine(T(ctx, "<h3>Health alerts</h3>", "<h3>Cảnh báo sức khỏe</h3>"));
            if (data.Health.Count == 0)
                sb.AppendLine(T(ctx, "<p>Not collected.</p>", "<p>Chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Area</th><th>Severity</th>", "<table><thead><tr><th>Khu vực</th><th>Mức độ</th>") +
                    T(ctx, "<th>Summary</th><th>Detail</th></tr></thead><tbody>", "<th>Tóm tắt</th><th>Chi tiết</th></tr></thead><tbody>"));
                foreach (DeviceDriverHelper.HealthAlertItem alert in data.Health)
                {
                    string badge = alert.Severity == "Error" ? Badge(ctx, "Fail")
                        : alert.Severity == "Warning" ? Badge(ctx, "Partial")
                        : Badge(ctx, "Pass");
                    sb.AppendFormat("<tr><td>{0}</td><td>{1} {2}</td><td>{3}</td><td>{4}</td></tr>\n",
                        E(alert.Area), badge, E(alert.Severity),
                        E(alert.Summary), E(alert.Details));
                }
                sb.AppendLine("</tbody></table>");
            }

            sb.AppendLine(T(ctx, "<h3>Disk SMART / battery diagnostics</h3>", "<h3>Chẩn đoán SMART ổ đĩa / pin</h3>"));
            sb.AppendLine(T(ctx, "<p class=\"sub\">Non-destructive checks only ", "<p class=\"sub\">Chỉ kiểm tra không phá hủy ") +
                T(ctx, "(no stress or speed test is run during report generation). ", "(không chạy kiểm tra tải hoặc tốc độ khi tạo báo cáo). ") +
                T(ctx, "\"Not exposed\" means the disk/bus does not report the data ", "\"Không lộ diện\" nghĩa là ổ đĩa/bus không báo dữ liệu ") +
                T(ctx, "to Windows - common in VMs and USB enclosures, not proof ", "cho Windows - thường gặp ở máy ảo và hộp USB, không phải bằng chứng ") +
                T(ctx, "of failure.</p>", "hỏng hóc.</p>"));
            if (data.Diagnostics.Count == 0)
                sb.AppendLine(T(ctx, "<p>Not collected.</p>", "<p>Chưa thu thập.</p>"));
            else
            {
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Category</th><th>Test</th>", "<table><thead><tr><th>Danh mục</th><th>Kiểm tra</th>") +
                    T(ctx, "<th>Status</th><th>Metric</th><th>Detail</th></tr></thead><tbody>", "<th>Trạng thái</th><th>Chỉ số</th><th>Chi tiết</th></tr></thead><tbody>"));
                foreach (HardwareDiagnosticsHelper.DiagnosticResult diag in data.Diagnostics)
                {
                    string badge = diag.ResultStatus ==
                            HardwareDiagnosticsHelper.Status.Pass ? Badge(ctx, "Pass")
                        : diag.ResultStatus ==
                            HardwareDiagnosticsHelper.Status.Fail ? Badge(ctx, "Fail")
                        : diag.ResultStatus ==
                            HardwareDiagnosticsHelper.Status.Warn ? Badge(ctx, "Partial")
                        : Badge(ctx, "Not Assessed");
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2} {3}</td>" +
                        "<td>{4}</td><td>{5}</td></tr>\n",
                        E(diag.Category), E(diag.TestName), badge,
                        E(diag.StatusText), E(diag.Metric), E(diag.Detail));
                }
                sb.AppendLine("</tbody></table>");
            }

            sb.AppendFormat(T(ctx, "<h3>Crash / shutdown / update history, 30 days ", "<h3>Lịch sử treo / tắt máy / cập nhật, 30 ngày ") +
                T(ctx, "({0} events shown)</h3>\n", "(hiển thị {0} sự kiện)</h3>\n"), data.History.Count);
            if (data.History.Count == 0)
            {
                sb.AppendLine(T(ctx, "<p>No reliability events collected in the ", "<p>Không thu thập được sự kiện độ tin cậy trong ") +
                    T(ctx, "last 30 days, or the history collector was unavailable ", "30 ngày qua, hoặc bộ thu thập lịch sử không khả dụng ") +
                    T(ctx, "(see appendix notes).</p>", "(xem ghi chú phụ lục).</p>"));
            }
            else
            {
                sb.AppendLine(T(ctx, "<details open><summary>History timeline</summary>", "<details open><summary>Dòng thời gian lịch sử</summary>"));
                sb.AppendLine(T(ctx, "<table><thead><tr><th>Time (local)</th>", "<table><thead><tr><th>Thời gian (cục bộ)</th>") +
                    T(ctx, "<th>Category</th><th>Source / Event</th><th>Product</th>", "<th>Danh mục</th><th>Nguồn / Sự kiện</th><th>Sản phẩm</th>") +
                    T(ctx, "<th>Message</th></tr></thead><tbody>", "<th>Thông điệp</th></tr></thead><tbody>"));
                foreach (SystemDashboardHelper.HistoryEvent ev in data.History)
                {
                    sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2} ({3})</td>" +
                        "<td>{4}</td><td>{5}</td></tr>\n",
                        E(ev.TimeLocal.ToString("yyyy-MM-dd HH:mm",
                            CultureInfo.InvariantCulture)),
                        E(ev.Category), E(ev.Source), E(ev.EventId),
                        E(ev.Product),
                        E(Truncate(ev.Message, 300)));
                }
                sb.AppendLine("</tbody></table></details>");
            }
            sb.AppendLine("</section>");
        }

        // ---------------------------------------------------- recommendations

        static void AppendRecommendations(StringBuilder sb, ReportRenderContext ctx)
        {
            sb.AppendLine("<section id=\"s9\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>9. Recommendations Roadmap</h2>", "<h2>9. Lộ trình khuyến nghị</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "Fix in this order: Critical first, then High, Medium, Low. ", "Sửa theo thứ tự: Nghiêm trọng trước, rồi Cao, Trung bình, Thấp. ") +
                T(ctx, "Every item comes from a real finding in this report - ", "Mọi mục đều đến từ phát hiện thực trong báo cáo này - ") +
                T(ctx, "nothing generic is padded in. Effort: Small = minutes, ", "không chèn nội dung chung chung. Công sức: Nhỏ = vài phút, ") +
                T(ctx, "Medium = under a day, Large = project. ", "Trung bình = dưới một ngày, Lớn = dự án. ") +
                T(ctx, "Owner, due date and status are sensible defaults to ", "Người phụ trách, hạn và trạng thái là mặc định hợp lý để ") +
                T(ctx, "start from - adjust them to your team when you assign the work.</p>", "bắt đầu - hãy điều chỉnh theo nhóm của bạn khi giao việc.</p>"));
            if (ctx.Assessment.Risks.Count == 0)
            {
                sb.AppendLine(T(ctx, "<p>No findings to remediate. Keep the weekly ", "<p>Không có phát hiện cần khắc phục. Hãy duy trì báo cáo hàng tuần ") +
                    T(ctx, "report running so regressions are caught by the diff.</p>", "để phần so sánh thay đổi phát hiện suy thoái.</p>"));
            }
            else
            {
                string[] bands = { "Critical", "High", "Medium", "Low" };
                foreach (string band in bands)
                {
                    List<RiskItem> inBand = ctx.Assessment.Risks
                        .Where(r => r.Band == band).ToList();
                    if (inBand.Count == 0) continue;
                    sb.AppendFormat(T(ctx, "<h3>{0} priority ({1})</h3>\n", "<h3>Ưu tiên {0} ({1})</h3>\n"), BandText(ctx, band), inBand.Count);
                    sb.AppendLine(T(ctx, "<table><thead><tr><th>ID</th><th>Action</th>", "<table><thead><tr><th>ID</th><th>Hành động</th>") +
                        T(ctx, "<th>Steps</th><th>Effort</th><th>Owner</th><th>Due</th><th>Status</th>", "<th>Các bước</th><th>Công sức</th><th>Người phụ trách</th><th>Hạn</th><th>Trạng thái</th>") +
                        T(ctx, "<th>Mapped control</th>", "<th>Kiểm soát ánh xạ</th>") +
                        "</tr></thead><tbody>");
                    foreach (RiskItem risk in inBand)
                    {
                        sb.AppendFormat("<tr><td>{0}</td><td><strong>{1}</strong></td>" +
                            "<td>{2}</td><td>{3}</td><td>{4}</td><td>{5}</td><td>{6}</td>" +
                            "<td class=\"sub\">{7}</td></tr>\n",
                            E(risk.Id), E(risk.Title), E(risk.Recommendation),
                            E(risk.Effort), E(OwnerText(ctx)),
                            E(DueText(ctx, risk.Band)), E(StatusText(ctx)),
                            E(risk.ControlMap));
                    }
                    sb.AppendLine("</tbody></table>");
                }
            }
            sb.AppendLine("</section>");
        }

        static void AppendDiffSection(StringBuilder sb, ReportRenderContext ctx)
        {
            AssetDiff diff = ctx.Data.Diff;
            sb.AppendLine("<section id=\"s10\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>10. Change Diff vs Previous Snapshot</h2>", "<h2>10. So sánh thay đổi với ảnh chụp trước</h2>"));
            sb.AppendLine(T(ctx, "<p class=\"plain\"><strong>In plain language:</strong> ", "<p class=\"plain\"><strong>Nói dễ hiểu:</strong> ") +
                T(ctx, "What changed on this PC since the last saved snapshot ", "Điều gì đã thay đổi trên máy này kể từ ảnh chụp đã lưu gần nhất ") +
                T(ctx, "(Batch C asset baseline). Unexpected changes after a ", "(mốc cơ sở tài sản Batch C). Thay đổi bất ngờ sau cửa sổ bảo trì là bình thường; ") +
                T(ctx, "maintenance window are normal; unexpected changes at other ", "thay đổi bất ngờ vào thời điểm khác ") +
                T(ctx, "times deserve a look.</p>", "cần được xem xét.</p>"));
            if (diff == null)
            {
                sb.AppendLine(T(ctx, "<p>Not collected: no diff could be computed ", "<p>Chưa thu thập: không tính được so sánh ") +
                    T(ctx, "(asset collector or snapshot unavailable).</p>", "(bộ thu thập tài sản hoặc ảnh chụp không khả dụng).</p>"));
            }
            else if (diff.IsBaseline)
            {
                sb.AppendLine("<p>" + Badge(ctx, "Partial") + T(ctx, " First run: this ", " Lần chạy đầu: kiểm kê của báo cáo này là mốc cơ sở. ") +
                    T(ctx, "report's inventory is the baseline. Future reports will ", "Các báo cáo sau sẽ ") +
                    T(ctx, "show added/removed/changed items here.</p>", "hiển thị mục thêm/xóa/thay đổi tại đây.</p>"));
            }
            else
            {
                sb.AppendFormat(T(ctx, "<p>{0} change(s) vs snapshot from {1}.</p>\n", "<p>{0} thay đổi so với ảnh chụp từ {1}.</p>\n"),
                    diff.ChangeCount,
                    diff.PreviousCollectedUtc.HasValue
                        ? E(diff.PreviousCollectedUtc.Value.ToString(
                            "yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture))
                        : T(ctx, "(unknown time)", "(thời gian không rõ)"));
                if (diff.Entries.Count == 0)
                    sb.AppendLine(T(ctx, "<p>No differences in the compared fields.</p>", "<p>Không có khác biệt trong các trường đã so sánh.</p>"));
                else
                {
                    sb.AppendLine(T(ctx, "<table><thead><tr><th>Section</th>", "<table><thead><tr><th>Mục</th>") +
                        T(ctx, "<th>Change</th><th>Detail</th></tr></thead><tbody>", "<th>Thay đổi</th><th>Chi tiết</th></tr></thead><tbody>"));
                    foreach (AssetDiffEntry entry in diff.Entries)
                    {
                        sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td></tr>\n",
                            E(entry.Section), E(entry.Change), E(entry.Detail));
                    }
                    sb.AppendLine("</tbody></table>");
                }
            }
            sb.AppendLine("</section>");
        }

        // -------------------------------------- computer health report
        // Section 11 (I-X): detailed computer health report from real
        // collectors only (OverviewHealthHelper, SystemDashboardHelper
        // history, System Event Log WHEA/disk scan, SoftwareLicenseHelper
        // masked key, Win32_VideoController/OperatingSystem). Unknown /
        // not-exposed values are N/A or "not counted", never guessed and
        // never counted as PASS. Serial is partial (last 4) or redacted
        // per redaction settings; license key is masked only.

        static string Na(ReportRenderContext ctx)
        {
            return T(ctx, "N/A (not exposed / not collected)",
                "N/A (không lộ diện / chưa thu thập)");
        }

        static string Gb(long bytes)
        {
            if (bytes <= 0) return string.Empty;
            return (bytes / 1073741824.0).ToString("0.0",
                CultureInfo.InvariantCulture) + " GB";
        }

        static string HealthGrade(ReportRenderContext ctx, int score)
        {
            if (score >= 90) return T(ctx, "Excellent", "Xuất sắc");
            if (score >= 75) return T(ctx, "Good", "Tốt");
            if (score >= 60) return T(ctx, "Fair", "Trung bình");
            if (score >= 40) return T(ctx, "Poor", "Kém");
            return T(ctx, "Critical", "Nghiêm trọng");
        }

        static void HRow(StringBuilder sb, string key, string valueHtml)
        {
            sb.AppendFormat("<tr><th style=\"width:42%\">{0}</th><td>{1}</td></tr>\n",
                E(key), valueHtml);
        }

        static string PartialSerial(ReportRenderContext ctx)
        {
            AssetInventory asset = ctx.Data.Asset;
            if (asset == null || !asset.SerialPresent ||
                string.IsNullOrWhiteSpace(asset.SerialNumber))
                return Na(ctx);
            if (ctx.Redaction != null && ctx.Redaction.MaskSerials)
                return T(ctx, "[serial redacted]", "[số sê-ri đã che]");
            string serial = asset.SerialNumber.Trim();
            string tail = serial.Length <= 4 ? serial
                : serial.Substring(serial.Length - 4);
            return "••••" + tail + T(ctx, " (partial, last 4)",
                " (một phần, 4 ký tự cuối)");
        }

        static void AppendHealthSection(StringBuilder sb, ReportRenderContext ctx)
        {
            ComputerHealthReport.HealthData health = ctx.Health ??
                new ComputerHealthReport.HealthData();
            OverviewHealthHelper.OverviewSnapshot ov = health.Overview;
            SecurityPosture sec = ctx.Data.Security;
            AssetInventory asset = ctx.Data.Asset;
            bool vn = ctx.Language.Vietnamese;

            int bsod = 0, sudden = 0, crash = 0, hang = 0;
            foreach (SystemDashboardHelper.HistoryEvent ev in health.History30)
            {
                if (ev.Category == "BSOD") bsod++;
                else if (ev.Category == "Unexpected Shutdown") sudden++;
                else if (ev.Category == "Crash") crash++;
                else if (ev.Category == "Hang") hang++;
            }
            bool historyOk = health.HistoryWarnings.Count == 0;
            double freePct = ov != null && ov.SystemDriveTotalBytes > 0
                ? 100.0 * ov.SystemDriveFreeBytes / ov.SystemDriveTotalBytes : -1;

            List<string> pass = new List<string>();
            List<string> attention = new List<string>();
            if (ov != null)
            {
                if (ov.DiskHealthStatus == 0 && !ov.SmartFailurePredicted)
                    pass.Add(T(ctx, "Disk health reported healthy, no SMART failure predicted",
                        "Sức khỏe ổ đĩa được báo tốt, SMART không dự báo hỏng"));
                else if (ov.DiskHealthStatus > 0 || ov.SmartFailurePredicted)
                    attention.Add(T(ctx, "Disk health warning / SMART failure predicted - back up now",
                        "Cảnh báo sức khỏe ổ đĩa / SMART dự báo hỏng - sao lưu ngay"));
                if (ov.ShutdownHistoryAvailable && ov.UnexpectedShutdowns30d == 0)
                    pass.Add(T(ctx, "No unexpected shutdowns in 30 days",
                        "Không có tắt máy bất ngờ trong 30 ngày"));
                else if (ov.ShutdownHistoryAvailable && ov.UnexpectedShutdowns30d > 0)
                    attention.Add(T(ctx, "Unexpected shutdowns in 30 days: ",
                        "Tắt máy bất ngờ trong 30 ngày: ") + ov.UnexpectedShutdowns30d);
                if (ov.DriverProbeOk && ov.DriverProblemCount == 0)
                    pass.Add(T(ctx, "No faulty devices reported by Windows",
                        "Windows không báo thiết bị lỗi"));
                else if (ov.DriverProbeOk && ov.DriverProblemCount > 0)
                    attention.Add(T(ctx, "Faulty devices: ", "Thiết bị lỗi: ") +
                        ov.DriverProblemCount);
                if (freePct >= 15)
                    pass.Add(T(ctx, "System drive free space at least 15%",
                        "Dung lượng trống ổ hệ thống ít nhất 15%"));
                else if (freePct >= 0)
                    attention.Add(T(ctx, "System drive free space below 15%",
                        "Dung lượng trống ổ hệ thống dưới 15%"));
                if (ov.BatteryPresent && ov.BatteryHealthPercent >= 80)
                    pass.Add(T(ctx, "Battery health at least 80%",
                        "Sức khỏe pin ít nhất 80%"));
                else if (ov.BatteryPresent && ov.BatteryHealthPercent >= 0 &&
                    ov.BatteryHealthPercent < 80)
                    attention.Add(T(ctx, "Battery health below 80% (wear)",
                        "Sức khỏe pin dưới 80% (chai pin)"));
                if (ov.TemperatureC.HasValue && ov.TemperatureC.Value >= 85)
                    attention.Add(T(ctx, "High reported temperature",
                        "Nhiệt độ được báo cao"));
            }
            if (sec.TpmReady == true)
                pass.Add(T(ctx, "TPM ready", "TPM sẵn sàng"));
            else if (sec.TpmReady == false)
                attention.Add(T(ctx, "TPM not ready", "TPM chưa sẵn sàng"));
            if (sec.SecureBootOn == true)
                pass.Add(T(ctx, "Secure Boot on", "Secure Boot đã bật"));
            else if (sec.SecureBootOn == false)
                attention.Add(T(ctx, "Secure Boot off / not enabled",
                    "Secure Boot tắt / chưa bật"));
            if (sec.BitLockerProtected == true)
                pass.Add(T(ctx, "BitLocker protected volume present",
                    "Có ổ được BitLocker bảo vệ"));
            else if (sec.BitLockerProtected == false)
                attention.Add(T(ctx, "BitLocker not protecting the system volume",
                    "BitLocker chưa bảo vệ ổ hệ thống"));
            if (sec.AntivirusPresent == true || sec.DefenderRealTimeOn == true)
                pass.Add(T(ctx, "Antivirus / Defender protection present",
                    "Có bảo vệ chống virus / Defender"));
            else if (sec.AntivirusPresent == false &&
                sec.DefenderRealTimeOn == false)
                attention.Add(T(ctx, "No active antivirus protection found",
                    "Không tìm thấy bảo vệ chống virus đang hoạt động"));
            if (sec.FirewallAllOn == true)
                pass.Add(T(ctx, "Firewall on for all profiles",
                    "Tường lửa bật cho mọi hồ sơ"));
            else if (sec.FirewallAllOn == false)
                attention.Add(T(ctx, "Firewall not on for all profiles",
                    "Tường lửa chưa bật cho mọi hồ sơ"));
            if (historyOk && bsod > 0)
                attention.Add(T(ctx, "BSOD (blue screen) events in 30 days: ",
                    "Sự kiện BSOD (màn hình xanh) trong 30 ngày: ") + bsod);
            if (health.WheaCount30.HasValue && health.WheaCount30.Value > 0)
                attention.Add(T(ctx, "WHEA hardware error events in 30 days: ",
                    "Sự kiện lỗi phần cứng WHEA trong 30 ngày: ") +
                    health.WheaCount30.Value);
            if (health.DiskErrorCount30.HasValue &&
                health.DiskErrorCount30.Value > 0)
                attention.Add(T(ctx, "Disk error/warning events in 30 days: ",
                    "Sự kiện lỗi/cảnh báo ổ đĩa trong 30 ngày: ") +
                    health.DiskErrorCount30.Value);

            sb.AppendLine("<section id=\"s11\" class=\"sec health\">");
            sb.AppendLine(T(ctx,
                "<h2>11. COMPUTER HEALTH REPORT</h2>",
                "<h2>11. BÁO CÁO SỨC KHỎE MÁY TÍNH</h2>"));
            sb.AppendLine(T(ctx,
                "<p class=\"plain\">Detailed health check from real collectors only. " +
                "N/A means the hardware/Windows does not expose the value (common " +
                "in VMs) - it is not counted as PASS and never estimated.</p>",
                "<p class=\"plain\">Kiểm tra sức khỏe chi tiết chỉ từ bộ thu thập thực. " +
                "N/A nghĩa là phần cứng/Windows không lộ diện giá trị (thường gặp ở " +
                "máy ảo) - không tính là ĐẠT và không bao giờ ước lượng.</p>"));
            if (health.IsVirtualMachine)
                sb.AppendFormat(T(ctx,
                    "<p class=\"sub\">Virtual machine detected ({0}): battery, " +
                    "temperature, TPM/Secure Boot and SMART may be N/A.</p>\n",
                    "<p class=\"sub\">Phát hiện máy ảo ({0}): pin, nhiệt độ, " +
                    "TPM/Secure Boot và SMART có thể là N/A.</p>\n"),
                    E(health.VirtualMachineEvidence));

            sb.AppendLine("<div class=\"health-grid\"><div>");
            // I. General information
            sb.AppendLine(T(ctx, "<h3>I. General information</h3>",
                "<h3>I. Thông tin chung</h3>"));
            sb.AppendLine("<table><tbody>");
            HRow(sb, T(ctx, "Machine", "Máy"),
                E(ov != null && ov.MachineName.Length > 0 ? ov.MachineName
                    : ctx.HostName) + " - " +
                E(ov != null && ov.MachineModel.Length > 0 ? ov.MachineModel
                    : asset != null ? (asset.Manufacturer + " " + asset.Model).Trim()
                    : Na(ctx)));
            HRow(sb, T(ctx, "Serial number", "Số sê-ri"), E(PartialSerial(ctx)));
            HRow(sb, T(ctx, "Operating system", "Hệ điều hành"),
                E(ov != null && ov.OsCaption.Length > 0
                    ? ov.OsCaption + " " + ov.OsDetail
                    : ctx.OsDetails + " (" + ctx.Bitness + ")"));
            HRow(sb, "CPU", ov == null || ov.CpuName.Length == 0 ? E(Na(ctx))
                : E(ov.CpuName) + "<br><span class=\"sub\">" +
                  ov.PhysicalCores + T(ctx, " cores / ", " nhân / ") +
                  ov.LogicalProcessors + T(ctx, " threads", " luồng") +
                  (ov.MaxClockMhz > 0
                      ? ", " + (ov.MaxClockMhz / 1000.0).ToString("0.00",
                            CultureInfo.InvariantCulture) +
                        T(ctx, " GHz reported max", " GHz tối đa được báo")
                      : string.Empty) + "</span>");
            HRow(sb, "RAM", ov == null || ov.RamTotalBytes <= 0 ? E(Na(ctx))
                : E(Gb(ov.RamTotalBytes)) + " - " + ov.RamModules +
                  T(ctx, " module(s)", " mô-đun") +
                  (ov.RamSpeedMhz > 0 ? ", " + ov.RamSpeedMhz + " MHz" : "") +
                  (ov.RamType.Length > 0 ? ", " + E(ov.RamType) : "") +
                  (health.RamUsedPercent.HasValue
                      ? "<br><span class=\"sub\">" +
                        T(ctx, "In use now: ", "Đang dùng: ") +
                        health.RamUsedPercent.Value.ToString("0",
                            CultureInfo.InvariantCulture) + "%</span>"
                      : string.Empty));
            HRow(sb, "GPU", ov == null || ov.GpuName.Length == 0 ? E(Na(ctx))
                : E(ov.GpuName) +
                  (ov.GpuMemoryBytes > 0 ? " - " + E(Gb(ov.GpuMemoryBytes)) : "") +
                  (ov.GpuDriver.Length > 0
                      ? "<br><span class=\"sub\">Driver " + E(ov.GpuDriver) + "</span>"
                      : string.Empty));
            HRow(sb, T(ctx, "Storage", "Lưu trữ"),
                ov == null || ov.DiskModel.Length == 0 ? E(Na(ctx))
                : E(ov.DiskModel) + " - " + E(ov.DiskMedia) + " " +
                  E(ov.DiskInterface) +
                  (ov.DiskCapacityBytes > 0
                      ? ", " + E(Gb(ov.DiskCapacityBytes)) : string.Empty));
            HRow(sb, T(ctx, "Display", "Màn hình"),
                health.DisplayWidth > 0
                    ? health.DisplayWidth + "x" + health.DisplayHeight +
                      (health.DisplayRefreshHz > 0
                          ? " @ " + health.DisplayRefreshHz + " Hz" : "") +
                      (health.DisplayAdapter.Length > 0
                          ? "<br><span class=\"sub\">" +
                            E(health.DisplayAdapter) + "</span>" : string.Empty)
                    : E(Na(ctx)));
            sb.AppendLine("</tbody></table>");

            // II. Executive summary
            sb.AppendLine(T(ctx, "<h3>II. Executive summary</h3>",
                "<h3>II. Tóm tắt điều hành</h3>"));
            sb.AppendLine("<table><tbody>");
            HRow(sb, T(ctx, "Overall rating", "Đánh giá tổng thể"),
                ov == null ? E(Na(ctx))
                    : "<strong>" + E(HealthGrade(ctx, ov.Score)) + " - " +
                      ov.Score + "/100</strong>");
            HRow(sb, T(ctx, "PASS items", "Mục ĐẠT"),
                pass.Count == 0 ? E(T(ctx, "None confirmed from collected evidence",
                    "Không xác nhận được từ bằng chứng đã thu thập"))
                    : ListHtml(ctx, pass));
            HRow(sb, T(ctx, "Needs attention", "Cần chú ý"),
                attention.Count == 0
                    ? E(T(ctx, "None from collected evidence",
                        "Không có từ bằng chứng đã thu thập"))
                    : ListHtml(ctx, attention));
            HRow(sb, T(ctx, "Conclusion", "Kết luận"),
                E(ov == null
                    ? T(ctx, "Health collector unavailable; see Sections 4/8 and collector notes.",
                        "Bộ thu thập sức khỏe không khả dụng; xem Mục 4/8 và ghi chú bộ thu thập.")
                    : attention.Count == 0
                        ? T(ctx, "No health problem was found in the collected evidence; keep routine maintenance and backups.",
                            "Không tìm thấy vấn đề sức khỏe trong bằng chứng đã thu thập; duy trì bảo trì định kỳ và sao lưu.")
                        : T(ctx, "Usable, but fix the attention items above (Section X order) before they become failures.",
                            "Dùng được, nhưng hãy sửa các mục cần chú ý ở trên (thứ tự Mục X) trước khi chúng thành hỏng hóc.")));
            sb.AppendLine("</tbody></table>");
            sb.AppendLine("</div><div>");

            // III. Health score table
            sb.AppendLine(T(ctx, "<h3>III. Health score</h3>",
                "<h3>III. Điểm sức khỏe</h3>"));
            sb.AppendLine(T(ctx,
                "<table><thead><tr><th>Item</th><th>Result</th></tr></thead><tbody>",
                "<table><thead><tr><th>Hạng mục</th><th>Kết quả</th></tr></thead><tbody>"));
            HRow(sb, T(ctx, "Overall score (start 100, deductions only for probed problems)",
                    "Điểm tổng (bắt đầu 100, chỉ trừ khi có bằng chứng đo được)"),
                ov == null ? E(Na(ctx)) : ov.Score + "/100 - " +
                    E(HealthGrade(ctx, ov.Score)));
            HRow(sb, T(ctx, "Sudden shutdowns, 30 days", "Tắt máy bất ngờ, 30 ngày"),
                ov == null || !ov.ShutdownHistoryAvailable
                    ? E(T(ctx, "Not counted (history unavailable)",
                        "Không tính (lịch sử không khả dụng)"))
                    : ov.UnexpectedShutdowns30d.ToString(
                        CultureInfo.InvariantCulture));
            HRow(sb, T(ctx, "Stability (BSOD + app crash/hang, 30 days)",
                    "Độ ổn định (BSOD + treo/sập ứng dụng, 30 ngày)"),
                historyOk ? (bsod + crash + hang).ToString(
                        CultureInfo.InvariantCulture) +
                    " (" + bsod + " BSOD, " + crash +
                    T(ctx, " crash, ", " sập, ") + hang +
                    T(ctx, " hang)", " treo)")
                    : E(T(ctx, "Not counted (history unavailable)",
                        "Không tính (lịch sử không khả dụng)")));
            HRow(sb, T(ctx, "Temperature", "Nhiệt độ"),
                ov == null || !ov.TemperatureC.HasValue
                    ? E(T(ctx, "Not counted (no sensor exposed)",
                        "Không tính (không có cảm biến lộ diện)"))
                    : ov.TemperatureC.Value.ToString("0",
                        CultureInfo.InvariantCulture) + " °C - " +
                      E(vn ? ov.TemperatureSourceVn : ov.TemperatureSourceEn));
            HRow(sb, "TPM", ov == null || !ov.TpmEnabled.HasValue
                    ? E(T(ctx, "Not counted (state not readable)",
                        "Không tính (không đọc được trạng thái)"))
                    : E(ov.TpmEnabled.Value
                        ? T(ctx, "Enabled", "Đã bật")
                        : T(ctx, "Disabled", "Đã tắt")) +
                      (ov.TpmActivated.HasValue
                          ? " / " + E(ov.TpmActivated.Value
                              ? T(ctx, "activated", "đã kích hoạt")
                              : T(ctx, "not activated", "chưa kích hoạt"))
                          : string.Empty));
            if (ov != null && ov.Deductions.Count > 0)
            {
                StringBuilder ded = new StringBuilder("<ul>");
                foreach (OverviewHealthHelper.Deduction d in ov.Deductions)
                    ded.AppendFormat("<li>-{0} {1}</li>", d.Points,
                        E(vn ? d.TitleVn : d.TitleEn));
                ded.Append("</ul>");
                HRow(sb, T(ctx, "Deductions", "Điểm trừ"), ded.ToString());
            }
            if (ov != null)
            {
                List<string> notCounted = vn ? ov.NotCountedVn : ov.NotCountedEn;
                if (notCounted.Count > 0)
                    HRow(sb, T(ctx, "Not counted", "Không tính"),
                        ListHtml(ctx, notCounted));
            }
            sb.AppendLine("</tbody></table>");

            // IV. Hardware assessment
            sb.AppendLine(T(ctx, "<h3>IV. Hardware assessment</h3>",
                "<h3>IV. Đánh giá phần cứng</h3>"));
            sb.AppendLine("<table><tbody>");
            HRow(sb, "CPU / RAM / GPU",
                ov == null ? E(Na(ctx)) : E(
                    (ov.CpuName.Length > 0 ? ov.CpuName : Na(ctx)) + " | " +
                    (ov.RamTotalBytes > 0 ? Gb(ov.RamTotalBytes) : Na(ctx)) +
                    " | " + (ov.GpuName.Length > 0 ? ov.GpuName : Na(ctx))));
            HRow(sb, T(ctx, "Faulty devices (driver problems)",
                    "Thiết bị lỗi (vấn đề driver)"),
                ov == null || !ov.DriverProbeOk ? E(Na(ctx))
                    : ov.DriverProblemCount.ToString(
                        CultureInfo.InvariantCulture) +
                      (ov.DriverProblemNames.Count > 0
                          ? ListHtml(ctx, ov.DriverProblemNames)
                          : string.Empty));
            HRow(sb, T(ctx, "Temperature / sensors", "Nhiệt độ / cảm biến"),
                ov == null || !ov.TemperatureC.HasValue ? E(Na(ctx))
                    : ov.TemperatureC.Value.ToString("0",
                        CultureInfo.InvariantCulture) + " °C (" +
                      E(vn ? ov.TemperatureSourceVn : ov.TemperatureSourceEn) + ")");
            sb.AppendLine("</tbody></table>");

            // V. Battery
            sb.AppendLine(T(ctx, "<h3>V. Battery</h3>", "<h3>V. Pin</h3>"));
            sb.AppendLine("<table><tbody>");
            if (ov == null || !ov.BatteryPresent)
            {
                HRow(sb, T(ctx, "Battery", "Pin"),
                    E(T(ctx, "N/A - no battery reported (desktop or VM); not counted",
                        "N/A - không báo pin (máy bàn hoặc máy ảo); không tính")));
            }
            else
            {
                HRow(sb, T(ctx, "Charge", "Mức pin"),
                    ov.BatteryPercent >= 0
                        ? ov.BatteryPercent + "%" : E(Na(ctx)));
                HRow(sb, T(ctx, "Health / wear", "Sức khỏe / chai pin"),
                    ov.BatteryHealthPercent >= 0
                        ? ov.BatteryHealthPercent.ToString("0",
                            CultureInfo.InvariantCulture) + "% / " +
                          (ov.BatteryWearPercent >= 0
                              ? ov.BatteryWearPercent.ToString("0",
                                  CultureInfo.InvariantCulture) + "%"
                              : E(Na(ctx)))
                        : E(Na(ctx)));
            }
            sb.AppendLine("</tbody></table>");
            sb.AppendLine("</div></div>");

            sb.AppendLine("<div class=\"health-grid\"><div>");
            // VI. Storage
            sb.AppendLine(T(ctx, "<h3>VI. Storage</h3>", "<h3>VI. Lưu trữ</h3>"));
            sb.AppendLine("<table><tbody>");
            HRow(sb, T(ctx, "System drive", "Ổ hệ thống"),
                ov == null || ov.SystemDriveTotalBytes <= 0 ? E(Na(ctx))
                    : E(ov.SystemDriveLetter) + " " +
                      T(ctx, "free ", "trống ") + E(Gb(ov.SystemDriveFreeBytes)) +
                      " / " + E(Gb(ov.SystemDriveTotalBytes)) + " (" +
                      freePct.ToString("0", CultureInfo.InvariantCulture) +
                      T(ctx, "% free)", "% trống)"));
            HRow(sb, T(ctx, "Disk health / SMART", "Sức khỏe ổ đĩa / SMART"),
                ov == null ? E(Na(ctx))
                    : E(ov.DiskHealthStatus == 0
                        ? T(ctx, "Healthy", "Tốt")
                        : ov.DiskHealthStatus == 1
                            ? T(ctx, "Warning", "Cảnh báo")
                            : ov.DiskHealthStatus == 2
                                ? T(ctx, "Unhealthy", "Không tốt")
                                : Na(ctx)) + " / " +
                      E(!ov.SmartExposed
                        ? T(ctx, "SMART not exposed", "SMART không lộ diện")
                        : ov.SmartFailurePredicted
                            ? T(ctx, "SMART failure predicted",
                                "SMART dự báo hỏng")
                            : T(ctx, "no SMART failure predicted",
                                "SMART không dự báo hỏng")));
            HRow(sb, T(ctx, "Disk error events, 30 days",
                    "Sự kiện lỗi ổ đĩa, 30 ngày"),
                health.DiskErrorCount30.HasValue
                    ? health.DiskErrorCount30.Value.ToString(
                        CultureInfo.InvariantCulture)
                    : E(Na(ctx)));
            sb.AppendLine("</tbody></table>");

            // VII. Error history 30 days
            sb.AppendLine(T(ctx, "<h3>VII. Error history, 30 days</h3>",
                "<h3>VII. Lịch sử lỗi, 30 ngày</h3>"));
            sb.AppendLine(T(ctx,
                "<table><thead><tr><th>Type</th><th>Count</th></tr></thead><tbody>",
                "<table><thead><tr><th>Loại</th><th>Số lượng</th></tr></thead><tbody>"));
            string histNa = E(T(ctx, "Not counted (history unavailable)",
                "Không tính (lịch sử không khả dụng)"));
            HRow(sb, "BSOD", historyOk
                ? bsod.ToString(CultureInfo.InvariantCulture) : histNa);
            HRow(sb, T(ctx, "Sudden shutdown", "Tắt máy bất ngờ"), historyOk
                ? sudden.ToString(CultureInfo.InvariantCulture) : histNa);
            HRow(sb, "WHEA", health.WheaCount30.HasValue
                ? health.WheaCount30.Value.ToString(
                    CultureInfo.InvariantCulture) : E(Na(ctx)));
            HRow(sb, T(ctx, "Disk errors", "Lỗi ổ đĩa"),
                health.DiskErrorCount30.HasValue
                    ? health.DiskErrorCount30.Value.ToString(
                        CultureInfo.InvariantCulture) : E(Na(ctx)));
            HRow(sb, T(ctx, "App crash / hang", "Ứng dụng sập / treo"),
                historyOk ? crash + " / " + hang : histNa);
            HRow(sb, T(ctx, "Faulty devices now", "Thiết bị lỗi hiện tại"),
                ov == null || !ov.DriverProbeOk ? E(Na(ctx))
                    : ov.DriverProblemCount.ToString(
                        CultureInfo.InvariantCulture));
            sb.AppendLine("</tbody></table>");
            sb.AppendLine("</div><div>");

            // VIII. Security & Windows
            sb.AppendLine(T(ctx, "<h3>VIII. Security &amp; Windows</h3>",
                "<h3>VIII. Bảo mật &amp; Windows</h3>"));
            sb.AppendLine("<table><tbody>");
            HRow(sb, "TPM", E(sec.TpmText));
            HRow(sb, "Secure Boot", E(sec.SecureBootText));
            HRow(sb, "BitLocker",
                E(sec.BitLockerVolumes.Count == 0 ? Na(ctx)
                    : string.Join("; ", sec.BitLockerVolumes.ToArray())));
            HRow(sb, T(ctx, "Antivirus / firewall", "Chống virus / tường lửa"),
                E(sec.DefenderText) + "<br>" + E(sec.AntivirusText) +
                "<br>" + E(string.Join("; ",
                    sec.FirewallProfiles.ToArray())));
            HRow(sb, T(ctx, "Windows Update (hotfixes)", "Windows Update (bản vá)"),
                E(ctx.Data.HotfixNote));
            HRow(sb, T(ctx, "Free space, system drive",
                    "Dung lượng trống, ổ hệ thống"),
                freePct >= 0
                    ? freePct.ToString("0", CultureInfo.InvariantCulture) +
                      "% (" + E(Gb(ov.SystemDriveFreeBytes)) + ")"
                    : E(Na(ctx)));
            HRow(sb, T(ctx, "Uptime / last boot", "Thời gian chạy / khởi động cuối"),
                health.LastBootLocal.HasValue
                    ? E(health.LastBootLocal.Value.ToString(
                        "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)) +
                      " (" + (DateTime.Now - health.LastBootLocal.Value)
                          .TotalHours.ToString("0",
                              CultureInfo.InvariantCulture) +
                      T(ctx, " h uptime)", " giờ đã chạy)")
                    : E(Na(ctx)));
            if (health.Licenses.Count == 0)
            {
                HRow(sb, T(ctx, "License / OEM key", "Bản quyền / khóa OEM"),
                    E(Na(ctx)));
            }
            else
            {
                foreach (ComputerHealthReport.LicenseLine lic in health.Licenses)
                {
                    string key = ctx.Redaction != null &&
                        ctx.Redaction.MaskSerials
                        ? T(ctx, "[key redacted]", "[khóa đã che]")
                        : lic.MaskedKey;
                    HRow(sb, E(lic.Product),
                        E(lic.Status) + "<br><code>" + E(key) + "</code>");
                }
            }
            sb.AppendLine("</tbody></table>");
            sb.AppendLine("</div></div>");

            // IX. Before / After
            sb.AppendLine(T(ctx,
                "<h3>IX. Before / After (this app session)</h3>",
                "<h3>IX. Trước / Sau (phiên ứng dụng này)</h3>"));
            ComputerHealthReport.SessionSnapshot before = ctx.Before;
            ComputerHealthReport.SessionSnapshot after = ctx.After;
            if (before == null || !before.Available)
            {
                sb.AppendFormat("<p class=\"sub\">{0}</p>\n", E(before == null
                    ? T(ctx, "Before snapshot unavailable.",
                        "Ảnh chụp Trước không khả dụng.")
                    : vn ? before.UnavailableVn : before.UnavailableEn));
            }
            sb.AppendLine(T(ctx,
                "<table><thead><tr><th>Metric</th><th>Before (app open)</th>" +
                "<th>After (export)</th><th>Change</th></tr></thead><tbody>",
                "<table><thead><tr><th>Chỉ số</th><th>Trước (mở ứng dụng)</th>" +
                "<th>Sau (xuất báo cáo)</th><th>Thay đổi</th></tr></thead><tbody>"));
            BeforeAfterRow(sb, ctx, T(ctx, "Health score", "Điểm sức khỏe"),
                before != null && before.Available ? before.HealthScore : null,
                after != null ? after.HealthScore : null, "");
            BeforeAfterRow(sb, ctx,
                T(ctx, "Free space, system drive (GB)",
                    "Dung lượng trống, ổ hệ thống (GB)"),
                before != null && before.Available &&
                    before.SystemDriveFreeBytes.HasValue
                    ? (double?)Math.Round(
                        before.SystemDriveFreeBytes.Value / 1073741824.0, 1)
                    : null,
                after != null && after.SystemDriveFreeBytes.HasValue
                    ? (double?)Math.Round(
                        after.SystemDriveFreeBytes.Value / 1073741824.0, 1)
                    : null, " GB");
            BeforeAfterRow(sb, ctx,
                T(ctx, "Startup items enabled", "Mục khởi động đã bật"),
                before != null && before.Available
                    ? before.StartupEnabledCount : null,
                after != null ? after.StartupEnabledCount : null, "");
            BeforeAfterRow(sb, ctx,
                T(ctx, "Optimization tweaks applied (saved app switches)",
                    "Tinh chỉnh tối ưu đã áp dụng (công tắc đã lưu của ứng dụng)"),
                before != null && before.Available
                    ? before.TweaksAppliedCount : null,
                after != null ? after.TweaksAppliedCount : null, "");
            BeforeAfterRow(sb, ctx, T(ctx, "RAM in use %", "RAM đang dùng %"),
                before != null && before.Available &&
                    before.RamUsedPercent.HasValue
                    ? (double?)Math.Round(before.RamUsedPercent.Value)
                    : null,
                after != null && after.RamUsedPercent.HasValue
                    ? (double?)Math.Round(after.RamUsedPercent.Value)
                    : null, "%");
            sb.AppendLine("</tbody></table>");
            sb.AppendLine(T(ctx,
                "<p class=\"sub\">Before is captured in memory when the app " +
                "opens; After at export. Tweaks count = saved app-option " +
                "switches currently ON, not a live Windows probe.</p>",
                "<p class=\"sub\">Trước được chụp trong bộ nhớ khi mở ứng dụng; " +
                "Sau khi xuất báo cáo. Số tinh chỉnh = công tắc tùy chọn đã lưu " +
                "của ứng dụng đang BẬT, không phải thăm dò Windows trực tiếp.</p>"));

            // X. Conclusion + recommendations
            sb.AppendLine(T(ctx, "<h3>X. Conclusion &amp; recommendations</h3>",
                "<h3>X. Kết luận &amp; khuyến nghị</h3>"));
            List<string> recs = new List<string>();
            foreach (string item in attention) recs.Add(item);
            foreach (RiskItem risk in ctx.Assessment.Risks)
            {
                if (recs.Count >= 8) break;
                recs.Add(risk.Title + " - " + risk.Recommendation);
            }
            if (recs.Count == 0)
                sb.AppendLine(T(ctx,
                    "<p>No action required from collected evidence. Keep " +
                    "Windows Update, antivirus and tested backups current; " +
                    "re-run this report monthly or after changes.</p>",
                    "<p>Không cần hành động từ bằng chứng đã thu thập. Duy trì " +
                    "Windows Update, chống virus và sao lưu đã kiểm tra; chạy " +
                    "lại báo cáo này hàng tháng hoặc sau thay đổi.</p>"));
            else
            {
                sb.AppendLine("<ol>");
                foreach (string rec in recs)
                    sb.AppendFormat("<li>{0}</li>\n", E(rec));
                sb.AppendLine("</ol>");
            }
            if (health.Notes.Count > 0)
            {
                sb.AppendLine(T(ctx, "<p class=\"sub\">Collector notes:</p><ul>",
                    "<p class=\"sub\">Ghi chú bộ thu thập:</p><ul>"));
                foreach (string note in health.Notes)
                    sb.AppendFormat("<li>{0}</li>\n", E(note));
                sb.AppendLine("</ul>");
            }
            sb.AppendFormat(T(ctx,
                "<p class=\"sub\">Prepared by {0} {1} - {2}<br>{3}</p>\n",
                "<p class=\"sub\">Chuẩn bị bởi {0} {1} - {2}<br>{3}</p>\n"),
                E(Constants.APP_NAME), E(ctx.ToolVersion),
                E(ctx.GeneratedLocal.ToString("yyyy-MM-dd",
                    CultureInfo.InvariantCulture)),
                DesignByLine());
            sb.AppendLine("</section>");
        }

        static void BeforeAfterRow(StringBuilder sb, ReportRenderContext ctx,
            string metric, double? before, double? after, string suffix)
        {
            string b = before.HasValue
                ? before.Value.ToString("0.#", CultureInfo.InvariantCulture) + suffix
                : "N/A";
            string a = after.HasValue
                ? after.Value.ToString("0.#", CultureInfo.InvariantCulture) + suffix
                : "N/A";
            string change = before.HasValue && after.HasValue
                ? (after.Value - before.Value).ToString("+0.#;-0.#;0",
                    CultureInfo.InvariantCulture) + suffix
                : "N/A";
            sb.AppendFormat("<tr><td>{0}</td><td>{1}</td><td>{2}</td><td>{3}</td></tr>\n",
                E(metric), E(b), E(a), E(change));
        }

        static void BeforeAfterRow(StringBuilder sb, ReportRenderContext ctx,
            string metric, int? before, int? after, string suffix)
        {
            BeforeAfterRow(sb, ctx, metric,
                before.HasValue ? (double?)before.Value : null,
                after.HasValue ? (double?)after.Value : null, suffix);
        }

        static void AppendAppendix(StringBuilder sb, ReportRenderContext ctx)
        {
            sb.AppendLine("<section id=\"s-app\" class=\"sec\">");
            sb.AppendLine(T(ctx, "<h2>Appendix: Methodology, Collectors &amp; Limitations</h2>", "<h2>Phụ lục: Phương pháp, Bộ thu thập &amp; Giới hạn</h2>"));
            sb.AppendLine(T(ctx, "<h3>Standards and frameworks used</h3>", "<h3>Tiêu chuẩn và khung được sử dụng</h3>"));
            sb.AppendLine(T(ctx, "<table><thead><tr><th>Reference</th><th>How used here</th></tr></thead><tbody>", "<table><thead><tr><th>Tham chiếu</th><th>Cách sử dụng tại đây</th></tr></thead><tbody>"));
            AppendixRow(sb, "ISO/IEC 27001:2022 Annex A (93 controls)",
                T(ctx, "Section 1 assessment rows; only probed controls are graded.", "Các dòng đánh giá Mục 1; chỉ kiểm soát được thăm dò mới được chấm."));
            AppendixRow(sb, "ISO/IEC 27002:2022",
                T(ctx, "Implementation guidance for the same control set (not reproduced).", "Hướng dẫn triển khai cho cùng bộ kiểm soát (không sao chép lại)."));
            AppendixRow(sb, "ISO/IEC 27005:2022 (guidance)",
                T(ctx, "Section 2 risk identification/analysis style: asset, threat, vulnerability, likelihood, impact.", "Phong cách nhận diện/phân tích rủi ro Mục 2: tài sản, mối đe dọa, lỗ hổng, khả năng, tác động."));
            AppendixRow(sb, "ISO/IEC 20000-1:2018 Clause 8.2 / 8.5",
                T(ctx, "Asset/configuration management and change context for Sections 4 and 10.", "Quản lý tài sản/cấu hình và ngữ cảnh thay đổi cho Mục 4 và 10."));
            AppendixRow(sb, "NIST Cybersecurity Framework 2.0 (GV/ID/PR/DE/RS/RC)",
                T(ctx, "Framework cross-map only - not an ISO standard, not a compliance claim.", "Chỉ ánh xạ chéo khung - không phải tiêu chuẩn ISO, không tuyên bố tuân thủ."));
            AppendixRow(sb, "NIST SP 800-53 Rev. 5 families (AC/AU/CM/CP/IR/RA/SC/SI)",
                T(ctx, "Framework cross-map only, at family level unless a control was verified.", "Chỉ ánh xạ chéo khung, ở cấp họ trừ khi kiểm soát đã được xác minh."));
            AppendixRow(sb, "CIS Controls v8 + CIS Windows 11 Benchmark subset",
                T(ctx, "Framework/benchmark cross-map; Section 3 probes 19 checks, not the full benchmark.", "Ánh xạ chéo khung/benchmark; Mục 3 thăm dò 19 kiểm tra, không phải toàn bộ benchmark."));
            AppendixRow(sb, "CVSS",
                T(ctx, "Not used: no CVE data is collected, so no CVSS base scores are claimed.", "Không sử dụng: không thu thập dữ liệu CVE nên không tuyên bố điểm cơ sở CVSS."));
            sb.AppendLine("</tbody></table>");

            sb.AppendLine(T(ctx, "<h3>Collectors and evidence sources</h3>", "<h3>Bộ thu thập và nguồn bằng chứng</h3>"));
            sb.AppendLine("<ul>");
            string[] collectors = ctx.Language.Vietnamese ? new[]
            {
                "Tài sản/phần cứng: AssetInventoryHelper Batch C (bộ thu thập Indicium đã loại trùng, số sê-ri Win32_BIOS/Win32_ComputerSystemProduct cho ID tài sản).",
                "Phần mềm đã cài: khóa gỡ cài đặt registry qua RegistryKey.OpenBaseKey Registry64/Registry32 (HKLM + HKCU).",
                "Cập nhật: Win32_QuickFixEngineering (chỉ cập nhật CBS; định dạng InstalledOn khác nhau).",
                "Tiến trình: System.Diagnostics Process (đường dẫn/nhà phát hành cố gắng tối đa; chuỗi người ký chưa xác minh).",
                "Dịch vụ: ServiceController.GetServices (System.ServiceProcess).",
                "Khởi động: khóa Run/RunOnce + thư mục Startup. Tác vụ hẹn giờ: schtasks.exe /query /fo CSV (chỉ tên/trạng thái).",
                "Mạng: NetworkInterface + cổng lắng nghe NetworkMonitor kèm PID (GetExtendedTcpTable/GetExtendedUdpTable). Wi-Fi: netsh wlan show profiles, chỉ tên, không bao giờ đọc mật khẩu.",
                "Bảo mật: MSFT_MpComputerStatus, SecurityCenter2, registry tường lửa/UAC/Secure Boot, Win32_EncryptableVolume, Win32_Tpm, Win32_UserAccount/Win32_GroupUser.",
                "Độ tin cậy: lịch sử SystemDashboardHelper (Win32_ReliabilityRecords + Nhật ký sự kiện), sức khỏe DeviceDriverHelper, DiskSmart/BatteryHealth của HardwareDiagnosticsHelper (không kiểm tra tải).",
                "CIS: thăm dò registry/dịch vụ trực tiếp CisBenchmarkHelper. YARA: lần quét YaraScannerPanel gần nhất, nếu có.",
                "Sức khỏe máy tính (Mục 11): OverviewHealthHelper, SystemDashboardHelper 30 ngày, quét Nhật ký sự kiện Hệ thống (WHEA/đĩa), SoftwareLicenseHelper (chỉ khóa đã che), Win32_VideoController/Win32_OperatingSystem.",
                "Ngôn ngữ báo cáo: theo ngôn ngữ ứng dụng; tiếng Anh/tiếng Việt đầy đủ, ngôn ngữ ứng dụng khác dùng tiếng Anh dự phòng (ghi rõ trong báo cáo). Giá trị bằng chứng từ Windows/bộ thu thập giữ nguyên văn.",
            } : new[]
            {
                "Asset/hardware: Batch C AssetInventoryHelper (deduplicated Indicium collectors, Win32_BIOS/Win32_ComputerSystemProduct serial for asset ID).",
                "Installed software: registry uninstall keys via RegistryKey.OpenBaseKey Registry64/Registry32 views (HKLM + HKCU).",
                "Updates: Win32_QuickFixEngineering (CBS updates only; InstalledOn format varies).",
                "Processes: System.Diagnostics Process (path/publisher text best-effort; signer chain not verified).",
                "Services: ServiceController.GetServices (System.ServiceProcess).",
                "Startup: Run/RunOnce registry keys + Startup folders. Scheduled tasks: schtasks.exe /query /fo CSV (names/status only).",
                "Network: NetworkInterface + NetworkMonitor listening ports with PID (GetExtendedTcpTable/GetExtendedUdpTable). Wi-Fi: netsh wlan show profiles, names only, passwords never read.",
                "Security: MSFT_MpComputerStatus, SecurityCenter2, firewall/UAC/Secure Boot registry, Win32_EncryptableVolume, Win32_Tpm, Win32_UserAccount/Win32_GroupUser.",
                "Reliability: SystemDashboardHelper history (Win32_ReliabilityRecords + Event Log), DeviceDriverHelper health, HardwareDiagnosticsHelper DiskSmart/BatteryHealth (no stress test).",
                "CIS: CisBenchmarkHelper live registry/service probes. YARA: last YaraScannerPanel scan, if any.",
                "Computer health (Section 11): OverviewHealthHelper, SystemDashboardHelper 30 days, System Event Log scan (WHEA/disk), SoftwareLicenseHelper (masked key only), Win32_VideoController/Win32_OperatingSystem.",
                "Report language follows the app language; English/Vietnamese are fully localized, other app languages use documented English fallback. Evidence values from Windows/collectors stay verbatim."
            };
            foreach (string line in collectors)
                sb.AppendFormat("<li>{0}</li>\n", E(line));
            sb.AppendLine("</ul>");

            sb.AppendLine(T(ctx, "<h3>Limitations</h3>", "<h3>Giới hạn</h3>"));
            sb.AppendLine("<ul>");
            string[] limits = ctx.Language.Vietnamese ? new[]
            {
                "Một điểm cuối, tại một thời điểm. Kiểm soát chính sách, con người, vật lý, nhà cung cấp và kiến trúc là Chưa đánh giá.",
                "Không quét lỗ hổng/CVE, không nguồn phiên bản vá, không bằng chứng sao lưu/khôi phục, không bằng chứng chuyển tiếp nhật ký.",
                "Danh sách được giới hạn để dễ đọc (phần mềm 300, tiến trình 100, dịch vụ/tác vụ 150, cổng/driver 200, bản vá 100, lịch sử 50); tổng số luôn hiển thị.",
                "Windows bản địa hóa có thể ảnh hưởng văn bản trạng thái tác vụ hẹn giờ và khớp nhóm Administrators.",
                "Che giấu (khi bật) che IP, tên người dùng, tên Wi-Fi và số sê-ri trước bản tóm tắt SHA-256; giá trị đã che không khôi phục được từ tệp này.",
                "Hết thời gian chờ từng bộ thu thập sẽ bỏ qua truy vấn WMI chậm; mọi lần bỏ/thất bại được liệt kê bên dưới thay vì bỏ qua lặng lẽ.",
                "Ảnh chụp Trước được chụp khi mở ứng dụng trong cùng tiến trình; báo cáo im lặng/lên lịch không có Trước và ghi rõ lý do. Số tinh chỉnh đã áp dụng là công tắc tùy chọn đã lưu của ứng dụng, không phải thăm dò Windows trực tiếp.",
            } : new[]
            {
                "Single endpoint, point in time. Policy, people, physical, supplier and architecture controls are Not Assessed.",
                "No vulnerability/CVE scan, no patch-version feed, no backup/restore evidence, no log-forwarding evidence.",
                "Lists are capped for readability (software 300, processes 100, services/tasks 150, ports/drivers 200, hotfixes 100, history 50); totals are always shown.",
                "Localized Windows can affect scheduled-task status text and Administrators group matching.",
                "Redaction (when on) masks IPs, usernames, Wi-Fi names and serials before the SHA-256 digest; masked values cannot be recovered from this file.",
                "Per-collector timeouts abandon slow WMI queries; every abandonment/failure is listed below instead of silently omitted.",
                "Before snapshot is captured at app open in the same process; silent/scheduled reports have no Before and say why. Tweaks-applied count is saved app-option switches, not a live Windows probe."
            };
            foreach (string line in limits)
                sb.AppendFormat("<li>{0}</li>\n", E(line));
            sb.AppendLine("</ul>");

            sb.AppendLine(T(ctx, "<h3>Collector notes (not collected / not exposed)</h3>", "<h3>Ghi chú bộ thu thập (chưa thu thập / không lộ diện)</h3>"));
            if (ctx.Data.CollectorNotes.Count == 0 &&
                (ctx.Data.Asset == null || ctx.Data.Asset.Warnings.Count == 0))
            {
                sb.AppendLine(T(ctx, "<p>All collectors returned data.</p>", "<p>Mọi bộ thu thập đều trả dữ liệu.</p>"));
            }
            else
            {
                sb.AppendLine("<ul>");
                foreach (string note in ctx.Data.CollectorNotes)
                    sb.AppendFormat("<li>{0}</li>\n", E(note));
                if (ctx.Data.Asset != null)
                {
                    foreach (string warning in ctx.Data.Asset.Warnings)
                        sb.AppendFormat("<li>{0}</li>\n", E(warning));
                }
                sb.AppendLine("</ul>");
            }
            sb.AppendLine("</section>");
        }

        static void AppendixRow(StringBuilder sb, string reference, string use)
        {
            sb.AppendFormat("<tr><td>{0}</td><td>{1}</td></tr>\n",
                E(reference), E(use));
        }

        // ------------------------------------------------------------ helpers

        static string MaskedAssignedUser(ReportRenderContext ctx)
        {
            AssetInventory asset = ctx.Data.Asset;
            if (asset == null || string.IsNullOrWhiteSpace(asset.AssignedUser))
                return T(ctx, "(not set)", "(chưa đặt)");
            if (ctx.Redaction != null && ctx.Redaction.MaskUsernames)
                return T(ctx, "[user redacted]", "[người dùng đã che]");
            return asset.AssignedUser;
        }

        static string MaskedSerial(ReportRenderContext ctx)
        {
            AssetInventory asset = ctx.Data.Asset;
            if (asset == null || !asset.SerialPresent)
                return T(ctx, "Not exposed by firmware", "Firmware không lộ diện");
            if (ctx.Redaction != null && ctx.Redaction.MaskSerials)
                return T(ctx, "[serial redacted]", "[số sê-ri đã che]");
            return asset.SerialNumber;
        }

        static void Kpi(StringBuilder sb, string label, string value)
        {
            sb.AppendFormat("<div class=\"kpi\"><span>{0}</span><strong>{1}</strong></div>\n",
                E(label), E(value));
        }

        static void Kv(StringBuilder sb, string key, string valueHtml)
        {
            sb.AppendFormat("<tr><th style=\"width:260px\">{0}</th><td>{1}</td></tr>\n",
                E(key), valueHtml);
        }

        static string ListHtml(ReportRenderContext ctx, List<string> items)
        {
            if (items == null || items.Count == 0)
                return T(ctx, "<br><span class=\"sub\">Not exposed / none collected.</span>", "<br><span class=\"sub\">Không lộ diện / chưa thu thập.</span>");
            StringBuilder sb = new StringBuilder();
            sb.Append("<ul>");
            foreach (string item in items)
                sb.AppendFormat("<li>{0}</li>", E(item));
            sb.Append("</ul>");
            return sb.ToString();
        }

        static void ChipList(StringBuilder sb, ReportRenderContext ctx, string title, List<string> items)
        {
            sb.AppendFormat("<h4>{0}</h4>\n", E(title));
            if (items == null || items.Count == 0)
            {
                sb.AppendLine(T(ctx, "<p class=\"sub\">None configured.</p>", "<p class=\"sub\">Chưa cấu hình.</p>"));
                return;
            }
            sb.AppendLine("<div class=\"chips\">");
            foreach (string item in items)
                sb.AppendFormat("<span class=\"chip\">{0}</span>", E(item));
            sb.AppendLine("</div>");
        }

        static string Badge(ReportRenderContext ctx, string status)
        {
            string cssClass;
            if (status == "Pass") cssClass = "b-ok";
            else if (status == "Partial") cssClass = "b-warn";
            else if (status == "Fail") cssClass = "b-err";
            else cssClass = "b-off";
            string shown = status;
            if (ctx != null && ctx.Language != null && ctx.Language.Vietnamese)
            {
                if (status == "Pass") shown = "ĐẠT (PASS)";
                else if (status == "Partial") shown = "Một phần";
                else if (status == "Fail") shown = "Không đạt";
                else if (status == "Not Assessed") shown = "Chưa đánh giá";
            }
            return "<span class=\"badge " + cssClass + "\">" + E(shown) + "</span>";
        }

        static string BandText(ReportRenderContext ctx, string band)
        {
            if (ctx == null || ctx.Language == null || !ctx.Language.Vietnamese)
                return band ?? string.Empty;
            if (band == "Critical") return "Nghiêm trọng";
            if (band == "High") return "Cao";
            if (band == "Medium") return "Trung bình";
            if (band == "Low") return "Thấp";
            return band ?? string.Empty;
        }

        static string BandBadge(ReportRenderContext ctx, string band)
        {
            string cssClass;
            if (band == "Critical") cssClass = "b-crit";
            else if (band == "High") cssClass = "b-err";
            else if (band == "Medium") cssClass = "b-warn";
            else cssClass = "b-off";
            string shown = band;
            if (ctx != null && ctx.Language != null && ctx.Language.Vietnamese)
            {
                if (band == "Critical") shown = "Nghiêm trọng";
                else if (band == "High") shown = "Cao";
                else if (band == "Medium") shown = "Trung bình";
                else if (band == "Low") shown = "Thấp";
            }
            return "<span class=\"badge " + cssClass + "\">" + E(shown) + "</span>";
        }

        static string Truncate(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string collapsed = value.Replace("\r", " ").Replace("\n", " ").Trim();
            if (collapsed.Length <= maxLength) return collapsed;
            return collapsed.Substring(0, maxLength) + "...";
        }

        static string E(string value)
        {
            return WebUtility.HtmlEncode(value ?? string.Empty);
        }
    }
}
