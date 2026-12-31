using System.Globalization;
using System.Net;
using System.Text;

namespace MultimodalTool.Core;

/// <summary>
/// “模型服务能力对比表” HTML 生成器：以多份服务能力评估源的指标横向对比，
/// 版式对应紧凑对比表（列按综合性能由高到低排列，行内最高值绿色标注）。
/// </summary>
public static class ServiceAssessmentCompareReport
{
    private const string Kick = "MODEL SERVICE CAPABILITY · COMPARISON SHEET";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private sealed record Cell(string Value, string Sub, bool Best = false);

    public static string Html(IReadOnlyList<CompareInput> inputs, int targetUsers = 100, DateTime? compiledAt = null)
    {
        if (inputs is null || inputs.Count == 0) return "";
        var target = targetUsers > 0 ? targetUsers : ServiceAssessmentCompare.DefaultTargetUsers;
        var now = compiledAt ?? DateTime.Now;
        var metrics = ServiceAssessmentCompare.Analyze(inputs, target);
        var n = metrics.Count;
        var today = now.ToString("yyyy-MM-dd", Inv);

        var sb = new StringBuilder(64 * 1024);
        sb.Append("<!DOCTYPE html><html lang=\"").Append(Loc.IsEnglish ? "en" : "zh-CN").Append("\"><head><meta charset=\"utf-8\">\n")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
            .Append("<title>").Append(Esc(Loc.F("模型服务能力对比表（{0} 份报告）· {1}",
                "Model Service Capability Comparison ({0} reports) · {1}", n, today))).Append("</title>\n")
            .Append("<style>").Append(ServiceAssessmentCompareStyle.Css).Append("</style>\n")
            .Append("</head>\n<body><div class=\"page\">\n");

        AppendDocHead(sb, metrics, n, target, now);
        AppendMainTable(sb, metrics, target);
        AppendAppendix(sb, metrics);
        AppendNotes(sb, metrics, target);

        sb.Append("</div></body></html>\n");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ 页头

    private static void AppendDocHead(StringBuilder sb, IReadOnlyList<CompareColumnMetrics> metrics,
        int n, int target, DateTime now)
    {
        var logo = ReportBrand.LogoUri;
        var img = string.IsNullOrEmpty(logo) ? "" : $"<img src=\"{logo}\" alt=\"Token Lens\">";
        var channels = string.Join(" · ", metrics.Select(m => m.Input.Channel).Where(c => !string.IsNullOrWhiteSpace(c)));
        var version = ReportBrand.Version;
        var source = Loc.F("Token Lens v{0} 模型服务能力评估报告（{1} 份）",
            "Token Lens v{0} Service Capability Assessment reports ({1})",
            string.IsNullOrWhiteSpace(version) ? "—" : version, n);
        var dateLong = Loc.IsEnglish
            ? now.ToString("MMMM d, yyyy", Inv)
            : now.ToString("yyyy 年 M 月 d 日", Inv);
        var family = CommonModelFamily(metrics.Select(m => m.Input.Model));
        var sub = family.Length > 0
            ? Loc.F("{0} 系列 {1} 个服务端点 · 综合性能与使用建议 · 列按综合性能由高到低排列 · 场景体验要求见附表",
                "{0} series · {1} endpoints · composite performance and usage suggestions · columns ranked by composite performance · scenario requirements in appendix",
                family, n)
            : Loc.F("{0} 个服务端点 · 综合性能与使用建议 · 列按综合性能由高到低排列 · 场景体验要求见附表",
                "{0} endpoints · composite performance and usage suggestions · columns ranked by composite performance · scenario requirements in appendix",
                n);

        sb.Append("<div class=\"doc-head\">\n")
            .Append("  <div class=\"dh-top\">").Append(img)
            .Append("<b>").Append(Esc(ReportBrand.Name)).Append("</b>")
            .Append("<span>").Append(Esc(ReportBrand.Tagline)).Append("</span>")
            .Append("<span class=\"dh-kicker\">").Append(Kick).Append("</span></div>\n")
            .Append("  <h1 class=\"dh-title\">").Append(Esc(Loc.T("模型服务能力对比表", "Model Service Capability Comparison Sheet"))).Append("</h1>\n")
            .Append("  <p class=\"dh-sub\">").Append(Esc(sub)).Append("</p>\n")
            .Append("  <div class=\"dh-meta\">\n")
            .Append("    <span><b>").Append(Esc(Loc.T("评价对象", "Subjects"))).Append("</b>").Append(Esc(channels)).Append("</span>\n")
            .Append("    <span><b>").Append(Esc(Loc.T("数据来源", "Source"))).Append("</b>").Append(Esc(source)).Append("</span>\n")
            .Append("    <span><b>").Append(Esc(Loc.T("编制日期", "Compiled"))).Append("</b>").Append(Esc(dateLong)).Append("</span>\n")
            .Append("  </div>\n</div>\n");
    }

    private static string CommonModelFamily(IEnumerable<string> models)
    {
        var families = new List<string>();
        foreach (var raw in models)
        {
            var model = (raw ?? "").Trim();
            if (model.Length == 0) continue;
            var slash = model.LastIndexOf('/');
            var leaf = slash >= 0 ? model[(slash + 1)..] : model;
            var cut = leaf.IndexOfAny(new[] { '-', '_', '.' });
            var family = (cut > 0 ? leaf[..cut] : leaf).Trim();
            if (family.Length > 0) families.Add(family);
        }
        if (families.Count == 0) return "";
        var first = families[0];
        return families.All(f => string.Equals(f, first, StringComparison.OrdinalIgnoreCase)) ? first : "";
    }

    // ------------------------------------------------------------------ 主对比表

    private static void AppendMainTable(StringBuilder sb, IReadOnlyList<CompareColumnMetrics> metrics, int target)
    {
        var n = metrics.Count;
        sb.Append("<div class=\"card-body\">\n  <div class=\"table-scroll\" tabindex=\"0\"><table class=\"scene-table formal\" style=\"min-width:")
            .Append(182 + 200 * n).Append("px\">\n    <thead><tr><th class=\"th-idx\">")
            .Append(Esc(Loc.T("评价指标", "Metric"))).Append("</th>");
        foreach (var m in metrics)
        {
            var p = Math.Clamp(m.Rank, 1, 5);
            var endpoint = ServiceAssessmentCompare.StripEndpointScheme(m.Input.Endpoint);
            var at = m.Input.At.ToString("yyyy-MM-dd HH:mm:ss", Inv);
            sb.Append("<th><span class=\"th-rank\">")
                .Append(Esc(Loc.F("综合排名 {0}", "Rank {0}", m.Rank)))
                .Append("</span><span class=\"th-model\">").Append(Esc(m.Input.Model))
                .Append("</span><span class=\"th-prov p").Append(p).Append("\">").Append(Esc(m.Input.Channel))
                .Append("</span><span class=\"th-ep\">").Append(Esc(endpoint))
                .Append("</span><span class=\"th-time\">").Append(Esc(at))
                .Append("</span></th>");
        }
        sb.Append("</tr></thead>\n    <tbody>");

        // 1. 服务容量与体验
        sb.Append(CatRow(Loc.T("一、服务容量与体验", "1. Service Capacity & Experience"), n));

        var best11 = BestValues(metrics.Select(m => m.MaxUsers is double v
            ? Math.Round(v, MidpointRounding.AwayFromZero)
            : (double?)null));
        var row11 = metrics.Select((m, i) =>
        {
            if (m.Verified.Count == 0 || m.MinUsers is not double min || m.MaxUsers is not double max)
                return new Cell("—", Loc.T("无已验证场景", "No verified scenarios"));
            var minText = PeopleNum(min);
            var maxText = PeopleNum(max);
            var range = minText == maxText ? minText : $"{minText} – {maxText}";
            var tight = m.Tightest is null ? "—" : PeopleNum(m.Tightest.Users);
            return new Cell(range, Loc.F("最紧 {0} 人", "Tightest {0} users", tight), IsBest(best11, i));
        }).ToList();
        sb.Append(MetricRow("1.1", Loc.T("可服务注册用户（区间）", "Serviceable Registered Users (range)"),
            Loc.T("体验达标档 × 0.7 安全系数", "Experience-qualified tier × 0.7 safety factor"), row11));

        var row12 = metrics.Select(m =>
        {
            if (m.Tightest is not { } t)
                return new Cell("—", "");
            var name = ServiceAssessmentCompare.ScenarioDisplayName(t.Key, t.StoredName);
            var peopleText = PeopleNum(t.Users);
            var bucket = ServiceAssessmentCompare.BucketLabel(t.BucketKey, t.BucketNameStored);
            var sub = t.QualifiedConcurrency is int conc
                ? Loc.F("{0} 人 · {1} 路（{2}）", "{0} users · {1} streams ({2})", peopleText, conc, bucket)
                : Loc.F("{0} 人 · 无体验达标档", "{0} users · no experience-qualified tier", peopleText);
            return new Cell(name, sub);
        }).ToList();
        sb.Append(MetricRow("1.2", Loc.T("最紧场景", "Tightest Scenario"),
            Loc.T("可服务注册用户 · 体验达标并发", "Serviceable registered users · experience-qualified concurrency"), row12));

        // 2. 实测吞吐指标
        sb.Append(CatRow(Loc.T("二、实测吞吐指标（源报告原始快照）", "2. Measured Throughput (Raw Snapshots from Source Reports)"), n));

        var best21 = BestValues(metrics.Select(m => m.ExtremeRpm is null ? (double?)null : Math.Round(m.ExtremeRpm.SuccessRpm, MidpointRounding.AwayFromZero)));
        var row21 = metrics.Select((m, i) =>
        {
            if (m.ExtremeRpm is null) return new Cell("—", "");
            var ep = m.ExtremeRpm;
            return new Cell(RpmValue(ep.SuccessRpm), ExtremeSub(m, ep, withOutcome: true), IsBest(best21, i));
        }).ToList();
        sb.Append(MetricRow("2.1", Loc.T("实测 RPM · 极限值", "Measured RPM · Peak"),
            Loc.T("不考虑体验：全部已测档位最大值", "Experience ignored: highest across all measured tiers"), row21));

        var best22 = BestValues(metrics.Select(m => m.ExtremeTpm?.Tpm is double v
            ? Math.Round(v / 10000.0, MidpointRounding.AwayFromZero)
            : (double?)null));
        var row22 = metrics.Select((m, i) =>
        {
            if (m.ExtremeTpm is null) return new Cell("—", "");
            var ep = m.ExtremeTpm;
            return new Cell(TpmValue(ep.Tpm), ExtremeSub(m, ep, withOutcome: false), IsBest(best22, i));
        }).ToList();
        sb.Append(MetricRow("2.2", Loc.T("实测 TPM · 极限值", "Measured TPM · Peak"),
            Loc.T("不考虑体验：全部已测档位最大值", "Experience ignored: highest across all measured tiers"), row22));

        var best23 = BestValues(metrics.Select(m => m.ExperienceRpm is null ? (double?)null : Math.Round(m.ExperienceRpm.Rpm, MidpointRounding.AwayFromZero)));
        var row23 = metrics.Select((m, i) =>
        {
            if (m.ExperienceRpm is null)
                return new Cell("—", Loc.T("无体验达标档", "No experience-qualified tier"));
            return new Cell(RpmValue(m.ExperienceRpm.Rpm), ExperienceSub(m.ExperienceRpm), IsBest(best23, i));
        }).ToList();
        sb.Append(MetricRow("2.3", Loc.T("实测 RPM · 体验最佳值", "Measured RPM · Best Experience-Qualified"),
            Loc.T("体验达标档：各场景体验达标档中的最大值", "Experience-qualified tiers: highest across scenarios"), row23));

        var best24 = BestValues(metrics.Select(m => m.ExperienceTpm?.Tpm is double v
            ? Math.Round(v / 10000.0, MidpointRounding.AwayFromZero)
            : (double?)null));
        var row24 = metrics.Select((m, i) =>
        {
            if (m.ExperienceTpm is null)
                return new Cell("—", Loc.T("无体验达标档", "No experience-qualified tier"));
            return new Cell(TpmValue(m.ExperienceTpm.Tpm), ExperienceSub(m.ExperienceTpm), IsBest(best24, i));
        }).ToList();
        sb.Append(MetricRow("2.4", Loc.T("实测 TPM · 体验最佳值", "Measured TPM · Best Experience-Qualified"),
            Loc.T("体验达标档：各场景体验达标档中的最大值", "Experience-qualified tiers: highest across scenarios"), row24));

        // 3. 目标覆盖与使用建议
        sb.Append(CatRow(Loc.T("三、目标覆盖与使用建议", "3. Target Coverage & Usage Suggestions"), n));

        var totals = metrics.Select(m => m.CoverageTotal).Distinct().ToList();
        var hint31 = totals.Count == 1 && totals[0] > 0
            ? Loc.F("已验证 {0} 个场景中，无需扩容即满足 {1} 人",
                "{0} verified scenarios; meets {1} users without scaling", totals[0], target)
            : Loc.F("已验证场景中，无需扩容即满足 {0} 人",
                "Among verified scenarios; meets {0} users without scaling", target);
        var best31 = BestValues(metrics.Select(m => m.CoverageTotal > 0 ? (double?)m.CoveragePass : null));
        var row31 = metrics.Select((m, i) =>
        {
            if (m.CoverageTotal == 0) return new Cell("—", Loc.T("无已验证场景", "No verified scenarios"));
            var pass = m.CoveragePass;
            var total = m.CoverageTotal;
            return new Cell($"{pass} / {total}", CoverageSub(m, target), IsBest(best31, i));
        }).ToList();
        sb.Append(MetricRow("3.1", Loc.F("{0} 人目标达标场景数", "Scenarios Meeting {0}-User Target", target),
            hint31, row31));

        var row32 = metrics.Select(m => new Cell(m.Suggestion, "", false)).ToList();
        sb.Append(SuggestionRow("3.2", Loc.T("使用建议", "Usage Suggestion"),
            Loc.T("依据：容量、并发、延迟、吞吐与目标覆盖", "Basis: capacity, concurrency, latency, throughput and target coverage"),
            metrics));

        sb.Append("</tbody>\n  </table></div>\n</div>\n");
    }

    private static string ExtremeSub(CompareColumnMetrics m, CompareExtremePoint ep, bool withOutcome)
    {
        var scenario = ServiceAssessmentCompare.ExtremeBucketScenarioName(m, ep.BucketKey);
        var bucket = ServiceAssessmentCompare.BucketLabel(ep.BucketKey, ep.BucketNameStored);
        var conc = Math.Round((double)ep.Level.Concurrency, MidpointRounding.AwayFromZero).ToString("#,##0", Inv);
        var suffix = "";
        if (withOutcome)
        {
            if (ep.Level.Throttled > 0)
                suffix = Loc.F("（429 {0} 次）", " ({0} × 429)", ep.Level.Throttled);
            else if (ep.Level.SuccessRate < 99.95)
                suffix = Loc.F("（成功率 {0:0.0}%）", " (success {0:0.0}%)", ep.Level.SuccessRate);
        }
        var concText = Loc.F("{0} 路", "{0} streams", conc);
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(scenario)) parts.Add(scenario);
        parts.Add($"{bucket} {concText}{suffix}");
        if (ep.Level.TpsP50 is double tps)
            parts.Add(Loc.F("单流 {0} tok/s", "Stream {0} tok/s", tps.ToString("0.00", Inv)));
        return string.Join(" · ", parts);
    }

    private static string ExperienceSub(CompareExperiencePoint ep)
    {
        var scenario = ServiceAssessmentCompare.ScenarioDisplayName(ep.Scenario.Key, ep.Scenario.StoredName);
        var bucket = ServiceAssessmentCompare.BucketLabel(ep.Scenario.BucketKey, ep.Scenario.BucketNameStored);
        var conc = ep.Concurrency;
        var parts = new List<string>
        {
            scenario,
            $"{bucket} {Loc.F("{0} 路", "{0} streams", conc)}",
        };
        if (ep.Level.TpsP50 is double tps)
            parts.Add(Loc.F("单流 {0} tok/s", "Stream {0} tok/s", tps.ToString("0.00", Inv)));
        return string.Join(" · ", parts);
    }

    private static string CoverageSub(CompareColumnMetrics m, int target)
    {
        if (m.CoverageTotal == 0) return Loc.T("无已验证场景", "No verified scenarios");
        if (m.CoveragePass == m.CoverageTotal) return Loc.T("全部场景达标", "All scenarios met");
        if (m.CoveragePass == 0) return Loc.T("均未达标", "None met");
        if (m.CoveragePass == 1)
        {
            var only = m.Verified
                .Where(p => p.Users >= target)
                .Select(p => ServiceAssessmentCompare.ScenarioDisplayName(p.Key, p.StoredName))
                .FirstOrDefault() ?? "—";
            return Loc.F("仅 {0} 达标", "Only {0} met", only);
        }
        var missing = m.Verified
            .Where(p => p.Users < target)
            .Select(p => ServiceAssessmentCompare.ScenarioDisplayName(p.Key, p.StoredName))
            .ToList();
        return Loc.F("缺 {0}", "Missing {0}", string.Join(Loc.T("、", ", "), missing));
    }

    private static string CatRow(string title, int columnCount)
        => $"<tr class=\"cat\"><td colspan=\"{columnCount + 1}\">{Esc(title)}</td></tr>";

    private static string MetricRow(string code, string title, string hint, IReadOnlyList<Cell> cells)
    {
        var sb = new StringBuilder("<tr><td class=\"metric\"><span class=\"code\">").Append(Esc(code)).Append("</span>")
            .Append(Esc(title)).Append("<small>").Append(Esc(hint)).Append("</small></td>");
        foreach (var cell in cells)
        {
            sb.Append("<td class=\"c").Append(cell.Best ? " best" : "").Append("\"><span class=\"v\">")
                .Append(Esc(cell.Value)).Append("</span>");
            if (!string.IsNullOrEmpty(cell.Sub))
                sb.Append("<span class=\"s\">").Append(Esc(cell.Sub)).Append("</span>");
            sb.Append("</td>");
        }
        sb.Append("</tr>");
        return sb.ToString();
    }

    private static string SuggestionRow(string code, string title, string hint, IReadOnlyList<CompareColumnMetrics> metrics)
    {
        var sb = new StringBuilder("<tr><td class=\"metric\"><span class=\"code\">").Append(Esc(code)).Append("</span>")
            .Append(Esc(title)).Append("<small>").Append(Esc(hint)).Append("</small></td>");
        foreach (var m in metrics)
            sb.Append("<td class=\"c\"><span class=\"mini-pill ").Append(m.SuggestionClass).Append("\">")
                .Append(Esc(m.Suggestion)).Append("</span></td>");
        sb.Append("</tr>");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ 附表：场景与体验要求

    private static void AppendAppendix(StringBuilder sb, IReadOnlyList<CompareColumnMetrics> metrics)
    {
        sb.Append("<div class=\"card-body\">\n  <div class=\"sub-head\">")
            .Append(Esc(Loc.T("附表　场景与体验要求", "Appendix · Scenario Experience Requirements")))
            .Append("<span class=\"sh-note\">")
            .Append(Esc(Loc.F("不同业务场景的输入 / 输出规模与体验标准（源自 {0} 份源报告附录的同一套口径）",
                "Input / output scale and experience standards by business scenario (same basis in the {0} source report appendices)",
                metrics.Count)))
            .Append("</span></div>\n")
            .Append("  <div class=\"table-scroll\" tabindex=\"0\"><table class=\"req-table\">\n")
            .Append("    <thead><tr>")
            .Append("<th>").Append(Esc(Loc.T("场景", "Scenario"))).Append("</th>")
            .Append("<th>").Append(Esc(Loc.T("对应输入档", "Matched Input Tier"))).Append("</th>")
            .Append("<th class=\"num\">").Append(Esc(Loc.T("典型输入 / 输出（token）", "Typical Input / Output (tokens)"))).Append("</th>")
            .Append("<th class=\"num\">").Append(Esc(Loc.T("首字等待 P95 上限", "First-Token Wait P95 Limit"))).Append("</th>")
            .Append("<th class=\"num\">").Append(Esc(Loc.T("出字速度要求", "Output Speed Requirement"))).Append("</th>")
            .Append("<th>").Append(Esc(Loc.T("置信度 / 备注", "Confidence / Notes"))).Append("</th>")
            .Append("</tr></thead>\n    <tbody>\n");

        foreach (var sc in ServiceAssessmentService.DefaultScenarios)
        {
            var tierKey = ServiceAssessmentCompare.TierKeyForInputTokens(sc.InputTokens);
            var tierLabel = ServiceAssessmentCompare.BucketLabel(tierKey, null);
            var points = metrics
                .Select(m => m.All.FirstOrDefault(p => string.Equals(p.Key, sc.Key, StringComparison.OrdinalIgnoreCase)))
                .Where(p => p is not null)
                .Cast<CompareScenarioPoint>()
                .ToList();
            var confidence = ServiceResearchData.NoteFor(sc.Key)?.Confidence.Value ?? "—";
            var tags = new StringBuilder();
            tags.Append("<span class=\"req-tag\">")
                .Append(Esc(Loc.F("置信度 {0}", "Confidence {0}", confidence)))
                .Append("</span>");
            if (points.Count > 0 && points.All(p => !p.BucketMatched))
            {
                tags.Append("<span class=\"req-tag warn\">")
                    .Append(Esc(Loc.F("未验证（缺 {0} 输入档）", "Unverified (missing {0} tier)", tierKey.ToUpperInvariant())))
                    .Append("</span>");
            }
            else if (points.Count > 0 && sc.InputTokens > TierTokens(tierKey)
                     && points.Where(p => p.BucketMatched).All(p => !p.PrefillMatched))
            {
                tags.Append("<span class=\"req-tag warn\">")
                    .Append(Esc(Loc.T("长输入未测", "Long input untested")))
                    .Append("</span>");
            }

            sb.Append("      <tr><td class=\"scene\">").Append(Esc(sc.Name)).Append("</td><td>")
                .Append(Esc(tierLabel)).Append("</td><td class=\"num\">")
                .Append(Esc(Loc.F("{0} / {1}", "{0} / {1}", Num0(sc.InputTokens), Num0(sc.OutputTokens))))
                .Append("</td><td class=\"num\">")
                .Append(Esc(Loc.F("≤ {0:0.#} 秒", "≤ {0:0.#} s", sc.TtftSloMs / 1000.0)))
                .Append("</td><td class=\"num\">")
                .Append(Esc(Loc.F("≥ {0} token/s", "≥ {0} token/s", sc.TargetStreamTps.ToString("0.#", Inv))))
                .Append("</td><td>").Append(tags).Append("</td></tr>\n");
        }

        sb.Append("    </tbody>\n  </table></div>\n  <p class=\"note-line\">")
            .Append(Esc(AppendixNote(metrics)))
            .Append("</p>\n</div>\n");
    }

    private static string AppendixNote(IReadOnlyList<CompareColumnMetrics> metrics)
    {
        var head = Loc.T(
            "注：体验达标档 = 在场景匹配输入档内，同时满足「无 429 / 错误、成功率 ≥ 99%、首字等待 P95 ≤ 上表上限、单流 TPS P50 ≥ 60 token/s」的最高并发档。首字等待要求为 P95 口径（95% 的请求需满足）",
            "Note: an experience-qualified tier is the highest concurrency tier in the scenario's matched input tier that simultaneously satisfies no 429 / errors, success rate ≥ 99%, first-token wait P95 ≤ the limit above, and stream TPS P50 ≥ 60 token/s. First-token wait is measured at P95 (95% of requests must meet it)");
        var repoVerified = metrics.Any(m => m.Verified.Any(p => string.Equals(p.Key, "repo", StringComparison.OrdinalIgnoreCase)));
        if (repoVerified)
            return head + Loc.T("。", ".");
        return head + Loc.F("；仓库级编码在 {0} 份报告中均未验证（缺 128K 输入档），不参与对比。",
            "; repo-level coding is unverified in all {0} reports (missing 128K input tier) and is excluded from comparison.", metrics.Count);
    }

    private static double TierTokens(string key) => key switch
    {
        "1k" => 1024, "8k" => 8192, "16k" => 16384, "32k" => 32768, "128k" => 131072, _ => 0,
    };

    // ------------------------------------------------------------------ 渠道备注与口径说明

    private static void AppendNotes(StringBuilder sb, IReadOnlyList<CompareColumnMetrics> metrics, int target)
    {
        sb.Append("<div class=\"card-body\">\n  <div class=\"notes-grid\">\n");
        sb.Append("    <div class=\"notes-card\">\n      <div class=\"nc-title\">")
            .Append(Esc(Loc.T("一、渠道备注（按综合排名）", "1. Channel Notes (by Composite Rank)")))
            .Append("</div>\n      <ul>\n");
        foreach (var m in metrics)
        {
            var sep = Loc.IsEnglish ? " " : "\u3000";
            var at = m.Input.At.ToString("yyyy-MM-dd HH:mm:ss", Inv);
            sb.Append("        <li><span class=\"k\">").Append(m.Rank).Append(sep).Append(Esc(m.Input.Channel))
                .Append("</span>").Append(Esc(Loc.T("：", ": ")))
                .Append(Esc(ServiceAssessmentCompare.StripEndpointScheme(m.Input.Endpoint)))
                .Append("<br><span style=\"color:#94a3b8\">")
                .Append(Esc(Loc.F("评估时间 {0}", "Assessed at {0}", at)))
                .Append("</span></li>\n");
        }
        sb.Append("      </ul>\n    </div>\n");
        sb.Append("    <div class=\"notes-card\">\n      <div class=\"nc-title\">")
            .Append(Esc(Loc.T("二、口径说明", "2. Notes on Definitions")))
            .Append("</div>\n      <ol>\n");

        AppendNoteItem(sb, "<b>" + Esc(Loc.T("极限值", "Peak values")) + "</b>" + Esc(Loc.T(
            "：源报告全部已测快照中的最大实测 RPM（成功请求速率）/ TPM；不考虑首字等待、单流速度等体验要求，不剔除限流或失败档位。",
            ": the highest measured RPM (successful request rate) / TPM across all measured snapshots in the source reports. Experience requirements such as first-token wait and stream speed are ignored, and throttled or failed tiers are not excluded.")));
        AppendNoteItem(sb, "<b>" + Esc(Loc.T("体验最佳值", "Best experience-qualified values")) + "</b>" + Esc(Loc.T(
            "：各场景「体验达标档」中的最大实测 RPM / TPM。体验达标档需同时满足无 429 / 错误、成功率 ≥ 99%、首字等待 P95 ≤ 场景上限、单流 TPS P50 ≥ 60 tok/s。",
            ": the highest measured RPM / TPM among each scenario's experience-qualified tier. A qualified tier must satisfy no 429 / errors, success rate ≥ 99%, first-token wait P95 ≤ the scenario limit, and stream TPS P50 ≥ 60 tok/s.")));
        AppendNoteItem(sb, "<b>" + Esc(Loc.T("场景对应", "Scenario mapping")) + "</b>" + Esc(Loc.T(
            "：按输入档对应——1K = 轻量客服、8K = 办公助手、16K = 知识库问答；32K 档注明具体场景；各场景体验要求见附表。",
            ": matched by input tier — 1K = Lightweight Support, 8K = Office Assistant, 16K = Knowledge Base Q&A; 32K tiers state the specific scenario. See the appendix for scenario experience requirements.")));
        AppendNoteItem(sb, "<b>" + Esc(Loc.T("单位", "Units")) + "</b>" + Esc(Loc.T(
            "：RPM 为次/分；TPM 为万 tokens/分；单流为 tok/s（单流 TPS P50，该档位单请求生成速率中位数）。",
            ": RPM is requests/min; TPM is tokens/min; stream speed is tok/s (stream TPS P50, the median per-request generation rate at that tier).")));
        AppendNoteItem(sb, "<b>" + Esc(Loc.T("可服务注册用户", "Serviceable registered users")) + "</b>" + Esc(Loc.T(
            "：源报告体验达标档 × 0.7 安全系数的折算区间（日常强度）。",
            ": the converted range from each source report's experience-qualified tier × 0.7 safety factor (daily intensity).")));
        AppendNoteItem(sb, "<b>" + Esc(Loc.T("使用建议", "Usage suggestion")) + "</b>" + Esc(Loc.T(
            "：综合容量、并发、延迟、吞吐与目标覆盖自动给出，仅供选型参考（非正式准入结论）。达标场景数等于全部已验证场景时，综合排名第 1 为「主力」、其余为「主力 · 备选」；达标过半为「小规模使用」；有达标但未过半为「小规模使用（观察）」；均未达标为「内部测试」。",
            ": calculated automatically from capacity, concurrency, latency, throughput and target coverage, for selection reference only (not a formal admission decision). When all verified scenarios meet the target, rank 1 is “Primary” and the rest are “Primary · Backup”; at least half passing is “Small-scale”; some but less than half is “Small-scale (Watch)”; none is “Internal Testing”.")));
        AppendNoteItem(sb, "<b>" + Esc(Loc.T("排序与标注", "Ranking and highlighting")) + "</b>" + Esc(Loc.F(
            "：列按综合性能由高到低排列（依次比较目标人数达标场景数、最紧场景可服务人数、体验最佳 RPM、体验最佳 TPM）；绿色数值为该行 {0} 份报告中的最高值，并列时同时标注。",
            ": columns are ranked by composite performance (in order: scenarios meeting the target, tightest serviceable users, best experience-qualified RPM, best experience-qualified TPM); green values mark the highest value among the {0} reports in that row, including ties.",
            metrics.Count)));
        sb.Append("      </ol>\n    </div>\n  </div>\n</div>\n");
    }

    private static void AppendNoteItem(StringBuilder sb, string html)
        => sb.Append("        <li>").Append(html).Append("</li>\n");

    // ------------------------------------------------------------------ 格式与比较

    private static IReadOnlyList<double?> BestValues(IEnumerable<double?> values)
        => values.ToList();

    private static bool IsBest(IReadOnlyList<double?> values, int index)
    {
        if (index < 0 || index >= values.Count) return false;
        if (values[index] is not double v) return false;
        var max = values.Where(x => x.HasValue).Select(x => x!.Value).DefaultIfEmpty(double.NegativeInfinity).Max();
        return !double.IsNegativeInfinity(max) && Math.Abs(v - max) < 1e-9;
    }

    private static string RpmValue(double rpm)
    {
        var num = rpm >= 100
            ? Math.Round(rpm, MidpointRounding.AwayFromZero).ToString("#,##0", Inv)
            : rpm.ToString("0.#", Inv);
        return $"{num} {Loc.T("次/分", "req/min")}";
    }

    private static string TpmValue(double? tpm)
    {
        if (tpm is null) return "—";
        return Loc.IsEnglish
            ? $"{tpm.Value / 1_000_000.0:#,##0.00} M tokens/min"
            : $"{tpm.Value / 10_000.0:#,##0} 万/分";
    }

    private static string PeopleNum(double value)
        => value > 0 && value < 1
            ? "<1"
            : Math.Round(value, MidpointRounding.AwayFromZero).ToString("#,##0", Inv);

    private static string Num0(double value) => value.ToString("#,##0", Inv);

    private static string Esc(string? text) => WebUtility.HtmlEncode(text ?? "");
}