using System;
using System.Collections.Generic;

namespace Optimizer {
    /// <summary>Official reference links appended to any About content
    /// that discusses CIS hardening, whichever workspace or panel built
    /// the sections (applied by AboutPanel, the shared renderer).
    /// Only links and original guidance are included here: CIS
    /// Benchmark recommendation text is licensed material and is not
    /// reproduced; users read the exact wording at the official
    /// source, under the terms that apply to them.</summary>
    internal static class AboutReferences {
        internal static AboutSection[] WithCisReferences(AboutSection[] sections)
        {
            if (sections == null || sections.Length == 0) return sections;
            bool mentionsCis = false;
            foreach (AboutSection section in sections)
            {
                string text = (section.TitleEn ?? string.Empty) + "\n" +
                    (section.BodyEn ?? string.Empty);
                if (text.IndexOf("cisecurity.org", StringComparison.OrdinalIgnoreCase) >= 0)
                    return sections; // references already present
                if (text.IndexOf("CIS Benchmark", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.IndexOf("CIS Controls", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    text.IndexOf("Center for Internet Security", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    HasWord(text, "CIS"))
                    mentionsCis = true;
            }
            if (!mentionsCis) return sections;

            var list = new List<AboutSection>(sections);
            list.Add(CisSection());
            return list.ToArray();
        }

        static bool HasWord(string text, string word)
        {
            int at = 0;
            while ((at = text.IndexOf(word, at, StringComparison.Ordinal)) >= 0)
            {
                bool leftOk = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
                int end = at + word.Length;
                bool rightOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
                if (leftOk && rightOk) return true;
                at = end;
            }
            return false;
        }

        static AboutSection CisSection()
        {
            // Full URLs on their own lines: AboutPanel renders them as
            // clickable links and the address stays visible/copyable.
            string links =
                "CIS Benchmarks (official list, Center for Internet Security):\n" +
                "https://www.cisecurity.org/cis-benchmarks\n\n" +
                "CIS Microsoft Windows Desktop Benchmarks (Windows 10/11 editions and versions):\n" +
                "https://www.cisecurity.org/benchmark/microsoft_windows_desktop\n\n" +
                "Microsoft Learn - Windows security baselines guide:\n" +
                "https://learn.microsoft.com/en-us/windows/security/operating-system-security/device-management/windows-security-configuration-framework/windows-security-baselines\n\n" +
                "Microsoft Learn - Security baselines assessment (CIS and STIG benchmarks in Defender Vulnerability Management):\n" +
                "https://learn.microsoft.com/en-us/defender-vulnerability-management/tvm-security-baselines\n\n" +
                "NIST SP 800-53 Rev. 5 - Security and Privacy Controls for Information Systems and Organizations:\n" +
                "https://csrc.nist.gov/pubs/sp/800/53/r5/upd1/final\n";

            string bodyEn =
                "Use the official sources below for the exact, current wording of any CIS recommendation. " +
                "This app summarizes and checks settings in its own words; it does not reproduce CIS Benchmark text. " +
                "Before applying a profile, confirm the benchmark version and level (for example Level 1 or Level 2) " +
                "that matches your Windows edition and management model, test on a pilot machine, and record every " +
                "exception you accept. Microsoft's own security baselines are the vendor counterpart to compare " +
                "against, and NIST SP 800-53 Rev. 5 is the control catalog many CIS safeguards map back to.\n\n" +
                links;
            string bodyVi =
                "Dùng các nguồn chính thức dưới đây để xem nguyên văn, bản mới nhất của từng khuyến nghị CIS. " +
                "Ứng dụng này chỉ tóm tắt và kiểm tra cài đặt bằng lời của mình; không sao chép nội dung CIS Benchmark. " +
                "Trước khi áp dụng một profile, hãy xác nhận phiên bản benchmark và cấp độ (ví dụ Level 1 hoặc Level 2) " +
                "phù hợp với phiên bản Windows và cách quản lý của bạn, thử trên một máy pilot, và ghi lại mọi ngoại lệ " +
                "bạn chấp nhận. Security baseline của Microsoft là bộ tương ứng của hãng để đối chiếu, còn NIST SP 800-53 " +
                "Rev. 5 là danh mục kiểm soát mà nhiều safeguard của CIS ánh xạ về.\n\n" +
                links;
            string bodyZh =
                "请使用以下官方来源查看每条 CIS 建议的准确、最新原文。" +
                "本应用只用自己的语言总结和检查设置，不复制 CIS Benchmark 的内容。" +
                "应用某个配置文件之前，请确认与您的 Windows 版本和管理方式相匹配的基准版本和级别（例如 Level 1 或 Level 2），" +
                "先在一台试点机器上测试，并记录您接受的每一个例外。" +
                "Microsoft 自己的安全基线是可对照的厂商对应方案，NIST SP 800-53 Rev. 5 则是许多 CIS 防护措施所映射到的控制目录。\n\n" +
                links;

            return new AboutSection(
                "Official references (CIS, Microsoft, NIST)",
                "Tài liệu tham khảo chính thức (CIS, Microsoft, NIST)",
                "官方参考资料（CIS、Microsoft、NIST）",
                bodyEn, bodyVi, bodyZh);
        }
    }
}
