using System.Globalization;
using System.Net;
using System.Text;

namespace MultimodalTool.Core;

/// <summary>
/// 报告首屏结论区的纯函数 HTML 生成（基础性能与深度性能），不依赖 WPF。
/// 数值与判定均复用原报告汇总口径：基础性能沿用 KPI 的每模型汇总结果，深度性能沿用 Evaluate 的等级与 SLO。
/// </summary>
internal static class ConclusionHtml
{
    private static string Esc(string? text) => WebUtility.HtmlEncode(text ?? "");

    private static bool Finite(double? value) => value.HasValue && double.IsFinite(value.Value);

    private static string Fmt(double value, string format)
        => double.IsFinite(value) ? value.ToString(format, CultureInfo.InvariantCulture) : "—";

    private static string IntMs(double? value) => Finite(value) ? Fmt(Math.Round(value!.Value), "F0") + " ms" : "—";

    private static string IntNum(double? value) => Finite(value) ? Fmt(Math.Round(value!.Value), "F0") : "—";

    private static string TpotMs(double? value) => Finite(value) ? Fmt(value!.Value, "F1") + " ms" : "—";

    private static string TpsValue(double? value) => Finite(value) ? Fmt(value!.Value, "F1") : "—";

    private static string TpsText(double? value) => Finite(value) ? TpsValue(value) + " tok/s" : "—";

    private static string SloNum(double value) => Fmt(value, "0.##");

    private static string CardHtml(string label, string? badgeText, string badgeClass,
        string big, string sub, string extraClass = "", string? badgeColor = null)
    {
        var cls = string.IsNullOrEmpty(extraClass) ? "conc-card" : $"conc-card {extraClass}";
        var badge = badgeText is null
            ? ""
            : $"<span class=\"conc-badge {badgeClass}\"" +
              (badgeColor is null ? "" : $" style=\"color:{Esc(badgeColor)}\"") +
              $">{Esc(badgeText)}</span>";
        // 数字与单位之间用不换行空格，避免卡片副行把 “17.2 ms” 拆成两行（表格单元格本身不换行，保持普通空格）
        static string KeepUnit(string text) => Esc(text)
            .Replace(" ms", "&nbsp;ms")
            .Replace(" tok/s", "&nbsp;tok/s");

        return $"<div class=\"{cls}\">" +
               $"<div class=\"conc-k\"><span>{Esc(label)}</span>{badge}</div>" +
               $"<div class=\"conc-big\">{KeepUnit(big)}</div>" +
               $"<div class=\"conc-sub\">{KeepUnit(sub)}</div>" +
               "</div>";
    }

    private static void AppendFoldLine(StringBuilder sb, string label, string who, string escapedBody)
        => sb.Append("<p class=\"conc-fold-p\"><b>").Append(Esc(label)).Append(" · ").Append(Esc(who))
            .Append("</b><br>").Append(escapedBody).Append("</p>");

    // ------------------------------------------------------------------ 基础性能报告（01）

    internal static string Benchmark(IReadOnlyList<StreamResult>? results, int repeat,
        string basisTip, string evalTip)
    {
        var list = results?.Where(r => r is not null).ToList() ?? new List<StreamResult>();
        var ok = list.Where(r => r.Ok).ToList();
        var total = list.Count;
        var badCount = total - ok.Count;
        var effectiveRepeat = Math.Max(1, repeat);

        // 与 BenchmarkHtml 顶部 KPI 完全一致的选取口径（仅排除非有限数值防止 NaN/Infinity）
        var fastest = ok.Where(r => Finite(r.Ttft)).OrderBy(r => r.Ttft).FirstOrDefault();
        var highestTps = ok.Where(r => Finite(r.Tps)).OrderByDescending(r => r.Tps).FirstOrDefault();
        var ttftModels = ok.Where(r => Finite(r.Ttft)).ToList();
        var slowest = ttftModels.Count > 0
            ? ttftModels.OrderByDescending(r => r.Ttft).First()
            : null;
        var secondTps = highestTps is null
            ? null
            : ok.Where(r => !ReferenceEquals(r, highestTps) && Finite(r.Tps))
                .OrderByDescending(r => r.Tps).FirstOrDefault();

        double? spreadRatio = null;
        if (ttftModels.Count >= 2 && fastest is not null && slowest is not null &&
            fastest.Ttft is double minT && minT > 0 && slowest.Ttft is double maxT)
        {
            var ratio = maxT / minT;
            if (double.IsFinite(ratio) && ratio > 0) spreadRatio = ratio;
        }
        // 比值不可计算（如最快为 0 或缺首 Token）时保持中性，不做“不建议主力”强判断
        var isClose = spreadRatio is not double sr || sr < 1.15;
        var spreadPctText = spreadRatio is double ratioVal
            ? Fmt(Math.Round((ratioVal - 1) * 100.0), "F0")
            : "0";

        string lead;
        if (ok.Count == 0 || (fastest is null && highestTps is null))
        {
            lead = Loc.T("本次未获得有效的模型响应，请检查接口与模型可用性后重测。",
                "No valid model responses were obtained in this run. Check the API endpoint and model availability, then retest.");
        }
        else if (ok.Count == 1)
        {
            var single = ok[0];
            var rounds = single.N > 0 ? single.N : effectiveRepeat;
            var okRounds = Math.Max(0, rounds - Math.Max(0, single.FailRuns));
            var avail = rounds > 0 ? okRounds * 100.0 / rounds : 0;
            lead = Loc.F("{0} 本次成功响应：首 Token {1}、生成 {2}，可用性 {3}%（{4}/{5} 轮成功）。",
                "{0} responded successfully: TTFT {1} and generation {2}, with {3}% availability ({4}/{5} runs succeeded).",
                single.Model, IntMs(single.Ttft), TpsText(single.Tps), Fmt(avail, "F0"), okRounds, rounds);
        }
        else if (isClose)
        {
            lead = spreadRatio is not null && fastest is not null
                ? Loc.F("各模型首 Token 差距不大（相差 {0}%）：最快 {1} 首 Token {2}、生成 {3}，选型可更关注生成速率、TPOT 与成本。",
                    "TTFT differs little across models ({0}% spread): the fastest, {1}, has TTFT {2} and {3} generation; weigh throughput, TPOT, and cost instead.",
                    spreadPctText, fastest.Model, IntMs(fastest.Ttft), TpsText(fastest.Tps))
                : Loc.F("本次 {0} 个模型成功响应，但首 Token 可比数据不足；建议结合生成速率、TPOT 与业务 SLO 选择，暂不做主力模型强判断。",
                    "{0} models responded successfully, but comparable TTFT data is limited; choose by throughput, TPOT, and business SLO rather than a strong primary-model claim.",
                    ok.Count);
        }
        else if (fastest is not null && slowest is not null && spreadRatio is double ratio)
        {
            var ratioText = Fmt(ratio, "0.0");
            var slowHasHigherTps = Finite(slowest.Tps) && Finite(fastest.Tps) && slowest.Tps > fastest.Tps;
            lead = slowHasHigherTps
                ? Loc.F("{0} 首 Token 最快（{1}、生成 {2}）；{3} 首 Token 是它的 {4} 倍（{5}），但生成速率更高，实时对话优先前者、长输出可权衡后者。",
                    "{0} has the fastest TTFT ({1}, {2} generation); {3}'s TTFT is {4}× ({5}) but it generates faster—prefer {0} for real-time chat and weigh the trade-off for long outputs.",
                    fastest.Model, IntMs(fastest.Ttft), TpsText(fastest.Tps), slowest.Model, ratioText, IntMs(slowest.Ttft))
                : Loc.F("{0} 综合体验最好：首 Token {1}、生成 {2}；{3} 首 Token 是它的 {4} 倍（{5}），不建议放在实时对话主力。",
                    "{0} delivers the best overall experience: TTFT {1} and {2} generation; {3}'s TTFT is {4}× that ({5}), so it is not recommended as the primary model for real-time chat.",
                    fastest.Model, IntMs(fastest.Ttft), TpsText(fastest.Tps), slowest.Model, ratioText, IntMs(slowest.Ttft));
        }
        else
        {
            lead = Loc.T("本次成功样本的首 Token 数据不足，请结合下方结果表与业务 SLO 判断。",
                "TTFT data is insufficient for the successful samples; refer to the table below and business SLOs.");
        }

        var sb = new StringBuilder();
        sb.Append("<div class=\"conc-lead\">").Append(Esc(lead)).Append("</div>");

        if (ok.Count == 0 || (fastest is null && highestTps is null))
        {
            sb.Append("<div class=\"conc-cards conc-cards-single\">");
            sb.Append(CardHtml(
                Loc.T("需要注意", "Watch Out"),
                Loc.T("风险提示", "Risk Notice"),
                "conc-badge-o",
                Loc.F("成功 {0} / 共 {1} 个模型", "{0} of {1} models succeeded", ok.Count, total),
                Loc.F("失败 {0} 个；请检查 Base URL、密钥权限、模型名称、配额与网络连通性后重测，本次不做模型排名。",
                    "{0} failed; check Base URL, credentials, model name, quota, and network connectivity before retesting. No model ranking is made.",
                    badCount),
                "conc-risk-single"));
            sb.Append("</div>");
            sb.Append(BenchmarkFold(basisTip, evalTip));
            return sb.ToString();
        }

        sb.Append("<div class=\"conc-cards\">");

        // 卡 1：首 Token 最快
        string card1Sub;
        if (ok.Count == 1)
        {
            var single = ok[0];
            var rounds = single.N > 0 ? single.N : effectiveRepeat;
            var okRounds = Math.Max(0, rounds - Math.Max(0, single.FailRuns));
            var medianNote = rounds > 1
                ? Loc.T("，首 Token 取中位数", "; TTFT is the median")
                : Loc.T("，单次采样结果", "; single-run snapshot");
            card1Sub = Loc.F("成功 {0}/{1} 轮{2}", "{0}/{1} runs succeeded{2}", okRounds, rounds, medianNote);
        }
        else if (fastest is not null && slowest is not null && slowest.Ttft > fastest.Ttft && slowest.Ttft > 0)
        {
            var savedPct = (1.0 - fastest.Ttft!.Value / slowest.Ttft.Value) * 100.0;
            var savedMs = slowest.Ttft.Value - fastest.Ttft.Value;
            card1Sub = Loc.F("比最慢的 {0} 快 {1}%（节省 {2} ms）",
                "{1}% faster TTFT than slowest {0} (saves {2} ms)",
                slowest.Model, Fmt(savedPct, "F0"), Fmt(Math.Round(savedMs), "F0"));
        }
        else
        {
            card1Sub = Loc.T("组内首 Token 持平或可比数据不足", "Group TTFT is tied or comparable data is limited");
        }
        sb.Append(CardHtml(
            Loc.T("首 Token 最快", "Fastest TTFT"),
            Loc.T("推荐实时", "Best for Real-time"),
            "conc-badge-g",
            fastest is not null ? $"{fastest.Model} · {IntMs(fastest.Ttft)}" : "—",
            card1Sub));

        // 卡 2：长输出吞吐最高
        string card2Sub;
        var topTpotPart = "TPOT " + (highestTps is null ? "—" : TpotMs(highestTps.Tpot));
        if (ok.Count == 1)
        {
            card2Sub = Loc.F("{0}；仅 1 个成功模型，未做组内横向对比", "{0}; only 1 successful model, no group comparison", topTpotPart);
        }
        else if (highestTps is not null && secondTps is not null)
        {
            card2Sub = Loc.F("{0}；次优 {1} {2}（TPOT {3}）",
                "{0}; runner-up {1} {2} (TPOT {3})",
                topTpotPart, secondTps.Model, TpsText(secondTps.Tps), TpotMs(secondTps.Tpot));
        }
        else
        {
            card2Sub = Loc.F("{0}；暂无其他模型的有效吞吐数据", "{0}; no other valid throughput data available", topTpotPart);
        }
        sb.Append(CardHtml(
            Loc.T("长输出吞吐最高", "Highest Generation Speed"),
            Loc.T("流式顺滑", "Smooth Streaming"),
            "conc-badge-b",
            highestTps is not null ? $"{highestTps.Model} · {TpsText(highestTps.Tps)}" : "—",
            card2Sub));

        // 卡 3：需要注意
        var watch = slowest ?? ok.Where(r => Finite(r.Tpot)).OrderByDescending(r => r.Tpot).FirstOrDefault() ?? ok[0];
        string watchBadge, watchBadgeCls, watchSub;
        if (ok.Count == 1)
        {
            watchBadge = Loc.T("单模型", "Single Model");
            watchBadgeCls = "conc-badge-b";
            watchSub = Loc.F("TTFT {0}、TPOT {1}；仅 1 个模型成功，结合业务 SLO 与质量评估",
                "TTFT {0}, TPOT {1}; only 1 model succeeded—assess against business SLO and quality",
                IntMs(watch.Ttft), TpotMs(watch.Tpot));
        }
        else if (isClose)
        {
            watchBadge = Loc.T("接近", "Close");
            watchBadgeCls = "conc-badge-b";
            watchSub = spreadRatio is not null
                ? Loc.F("各模型首 Token 相差仅 {0}%；TTFT {1}、TPOT {2}，组内接近",
                    "Only {0}% TTFT spread across the group; TTFT {1}, TPOT {2}—models are close",
                    spreadPctText, IntMs(watch.Ttft), TpotMs(watch.Tpot))
                : Loc.T("组内首 Token 可比数据有限；结合 TPOT 与业务需求选择",
                    "Limited comparable TTFT data in group; choose by TPOT and business needs");
        }
        else
        {
            watchBadge = Loc.T("偏慢", "Slower");
            watchBadgeCls = "conc-badge-o";
            watchSub = Loc.F("TTFT {0}、TPOT {1}；更适合非实时批量任务",
                "TTFT {0}, TPOT {1}; better suited to non-real-time batch tasks",
                IntMs(watch.Ttft), TpotMs(watch.Tpot));
        }
        sb.Append(CardHtml(Loc.T("需要注意", "Watch Out"), watchBadge, watchBadgeCls, watch.Model, watchSub));
        sb.Append("</div>");

        // 模型 → 建议用途小表（全部按组内相对排名，不设绝对时延阈值）
        var ordered = ok.OrderBy(r => Finite(r.Ttft) ? r.Ttft!.Value : double.MaxValue)
            .ThenByDescending(r => Finite(r.Tps) ? r.Tps!.Value : double.MinValue)
            .ToList();
        var minTtft = ttftModels.Count > 0 ? ttftModels.Min(r => r.Ttft!.Value) : (double?)null;
        var maxTtft = ttftModels.Count > 0 ? ttftModels.Max(r => r.Ttft!.Value) : (double?)null;

        sb.Append("<div class=\"table-scroll\"><table class=\"conc-table\"><thead><tr>")
            .Append("<th>").Append(Esc(Loc.T("模型", "Model"))).Append("</th>")
            .Append("<th class=\"num\">").Append(Esc(Loc.T("首 Token (↓)", "TTFT (↓)"))).Append("</th>")
            .Append("<th class=\"num\">").Append(Esc(Loc.T("生成速率 (↑)", "Throughput (↑)"))).Append("</th>")
            .Append("<th class=\"num\">").Append(Esc(Loc.T("TPOT (↓)", "TPOT (↓)"))).Append("</th>")
            .Append("<th>").Append(Esc(Loc.T("建议用途", "Suggested Use"))).Append("</th>")
            .Append("</tr></thead><tbody>");

        foreach (var r in ordered)
        {
            var bestTtft = Finite(r.Ttft) && minTtft.HasValue && r.Ttft!.Value <= minTtft.Value + 1e-6;
            var bestTps = Finite(r.Tps) && highestTps is not null && r.Tps!.Value >= highestTps.Tps!.Value - 1e-6;
            var slowestTtft = Finite(r.Ttft) && maxTtft.HasValue && r.Ttft!.Value >= maxTtft.Value - 1e-6;
            var notablySlow = Finite(r.Ttft) && minTtft is double minPositive && minPositive > 0 &&
                              r.Ttft!.Value / minPositive >= 1.15;

            string usage;
            if (ordered.Count == 1)
                usage = Loc.T("通用定位：日常问答与实时交互；结合业务 SLO 与成本评估",
                    "General purpose: daily Q&A and interactive use; assess against business SLO and cost");
            else if (bestTtft && bestTps)
                usage = Loc.T("实时对话 / 高频交互首选", "Top choice for real-time chat / high-frequency interaction");
            else if (slowestTtft && notablySlow)
                usage = bestTps
                    ? Loc.T("长输出吞吐较好；首 Token 偏慢，按任务时效取舍",
                        "Good long-output throughput; slower first token—trade off by latency needs")
                    : Loc.T("非实时批处理；注意长文生成耗时",
                        "Non-real-time batch processing; watch long-output latency");
            else if (isClose)
                usage = Loc.T("组内首 Token 接近；均衡备选，按质量与成本选择",
                    "Similar group TTFT; balanced alternative—choose by quality and cost");
            else
                usage = Loc.T("均衡备选；对延迟不敏感的日常问答",
                    "Balanced alternative; everyday Q&A tolerant of latency");

            sb.Append("<tr>")
                .Append("<td>").Append(Esc(r.Model)).Append("</td>")
                .Append("<td class=\"num\">").Append(Esc(IntMs(r.Ttft))).Append("</td>")
                .Append("<td class=\"num\">").Append(Esc(TpsValue(r.Tps))).Append("</td>")
                .Append("<td class=\"num\">").Append(Esc(Finite(r.Tpot) ? TpotMs(r.Tpot) : "—")).Append("</td>")
                .Append("<td class=\"conc-use\">").Append(Esc(usage)).Append("</td>")
                .Append("</tr>");
        }

        sb.Append("</tbody></table></div>");
        sb.Append("<p class=\"conc-note\">").Append(Esc(Loc.T(
            "用途规则（组内相对判断）：首 Token 与生成速率均居首 → 实时首选；首 Token 组内最慢且比最快慢 ≥15% → 非实时批处理（若吞吐最高则长输出可权衡）；其余 → 均衡备选；仅 1 个成功模型时给通用定位。",
            "Usage rule (relative within group): best in both TTFT and throughput → real-time first choice; slowest TTFT and ≥15% slower than fastest → non-real-time batch (if top throughput, trade off for long output); others → balanced alternative; single model → general guidance."
        ))).Append("</p>");

        sb.Append(BenchmarkFold(basisTip, evalTip));
        return sb.ToString();
    }

    private static string BenchmarkFold(string basisTip, string evalTip)
    {
        var sb = new StringBuilder();
        sb.Append("<details class=\"fold\"><summary>")
            .Append(Esc(Loc.T("怎么读这些指标（对比前提与评价口径）",
                "How to Read These Metrics (Comparison Basis & Evaluation Basis)")))
            .Append("</summary>");
        AppendFoldLine(sb,
            Loc.T("交互体验", "Interactive Experience"),
            Loc.T("实时对话与流式展示", "Real-time chat & streaming"),
            Esc(Loc.T("优先关注首 Token（TTFT）与首字体验，不被单一吞吐数字替代。",
                "Prioritize TTFT and time to first visible token rather than a single throughput figure.")));
        AppendFoldLine(sb,
            Loc.T("长输出任务", "Long-Output Tasks"),
            Loc.T("生成速率与 TPOT", "Generation speed & TPOT"),
            Esc(Loc.T("关注生成速率与 TPOT，避免只看首 Token 做选型。",
                "Watch generation speed and TPOT; do not choose a model based on TTFT alone.")));
        AppendFoldLine(sb,
            Loc.T("对比前提", "Comparison Basis"),
            Loc.T("对齐输入、输出与推理模式", "Align input, output & reasoning"),
            Esc(basisTip));
        AppendFoldLine(sb,
            Loc.T("评价口径", "Evaluation Basis"),
            Loc.T("原始指标独立展示", "Raw metrics shown independently"),
            Esc(evalTip));
        sb.Append("</details>");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ 深度性能报告（04）

    internal static string Stress(string overall, string verdictText, string suggestion,
        string verdictColor, string tierLabel, string sloText, SloProfile slo, StressSummary summary,
        IReadOnlyList<PerfRow>? rows, IReadOnlyList<(bool Red, string Text)>? risks,
        string reasoningBasis, double textErrorRate)
    {
        var rowList = rows?.Where(r => r is not null).ToList() ?? new List<PerfRow>();
        var riskList = risks ?? Array.Empty<(bool Red, string Text)>();
        var ungradedCount = rowList.Count(r => r.Grade == "—");
        var riskRowsCount = rowList.Count(r => r.Grade is "红" or "黄");
        var hasRisk = overall is "预警" or "未通过" || riskRowsCount > 0;
        var safeVerdictColor = verdictColor is "var(--ok)" or "var(--warn)" or "var(--bad)"
            ? verdictColor
            : "var(--muted)";

        var hasTtft = summary.ChatSuccess > 0 && summary.ChatTotal > 0 && Finite(summary.TtftP50);
        var ttftP50Text = hasTtft ? IntMs(summary.TtftP50) : "—";
        var successRateText = summary.ChatTotal > 0 && double.IsFinite(textErrorRate)
            ? Fmt(100.0 - textErrorRate, "F1") + "%"
            : "—";

        // 沿用原报告的通过/预警/未通过/无数据结论与原 verdictText，不另造评分标准
        var lead = Loc.F("{0}：{1}文本首 Token P50 {2}、文本成功率 {3}。",
            "{0}: {1} Text TTFT P50 {2}, text success rate {3}.",
            StressService.OverallLabel(overall), verdictText, ttftP50Text, successRateText);

        var sb = new StringBuilder();
        sb.Append("<div class=\"conc-lead\">").Append(Esc(lead)).Append("</div>");
        sb.Append("<div class=\"conc-cards\">");

        // 卡 1：体验达标（SLO 直接取当前档位 slo 配置）
        string expSub;
        if (hasTtft)
        {
            var p99Available = summary.ChatSuccess >= 100 && Finite(summary.TtftP99);
            expSub = p99Available
                ? Loc.F("SLO ≤ {0} ms；P99 {1}（SLO ≤ {2} ms）", "SLO ≤ {0} ms; P99 {1} (SLO ≤ {2} ms)",
                    SloNum(slo.TtftP50), IntMs(summary.TtftP99), SloNum(slo.TtftP99))
                : Loc.F("SLO ≤ {0} ms；P99 —（样本 {1}，不足 100）", "SLO ≤ {0} ms; P99 — ({1} samples, below 100)",
                    SloNum(slo.TtftP50), summary.ChatSuccess);
        }
        else
        {
            expSub = Loc.F("样本不足（文本成功 {0}/{1}），暂不判断；SLO ≤ {2} ms",
                "Insufficient samples ({0}/{1} text succeeded), not assessed; SLO ≤ {2} ms",
                summary.ChatSuccess, summary.ChatTotal, SloNum(slo.TtftP50));
        }
        sb.Append(CardHtml(
            Loc.T("体验达标", "Experience SLO"),
            StressService.OverallLabel(overall),
            "conc-badge-n",
            hasTtft ? "TTFT P50 " + IntMs(summary.TtftP50) : "TTFT P50 —",
            expSub,
            badgeColor: safeVerdictColor));

        // 卡 2：稳定性（沿用 Evaluate 的错误率行口径与 SLO 上限）
        var apiErrName = Loc.T("接口错误率（文本）", "API error rate (text)");
        var errName = Loc.T("错误率", "Error rate");
        var errRow = rowList.FirstOrDefault(r => r.Item == apiErrName || r.Item == errName);
        var errSlo = SloNum(errRow is not null && double.IsFinite(errRow.Standard) ? errRow.Standard : slo.ErrorRate) + "%";
        var hasErrorRate = summary.ChatTotal > 0 || summary.Total > 0;
        var errValue = errRow is not null && Finite(errRow.Value)
            ? errRow.Value
            : (summary.ChatTotal > 0 ? textErrorRate : summary.ErrorRate);
        var bigErr = hasErrorRate && Finite(errValue)
            ? Loc.F("错误率 {0}%", "Error rate {0}%", Fmt(errValue!.Value, "F2"))
            : Loc.T("错误率 —", "Error rate —");
        var errScope = summary.ChatTotal > 0
            ? Loc.F("文本 {0}/{1} 成功", "{0}/{1} text succeeded", summary.ChatSuccess, summary.ChatTotal)
            : Loc.F("文本暂无样本；全部 {0}/{1} 成功", "No text samples; {0}/{1} total succeeded", summary.Success, summary.Total);
        sb.Append(CardHtml(
            Loc.T("稳定性", "Stability"),
            null,
            "conc-badge-g",
            bigErr,
            Loc.F("{0}（SLO ≤ {1}）", "{0} (SLO ≤ {1})", errScope, errSlo)));

        // 卡 3：关注项（有风险优先体现原风险描述；无风险时展示未判定数量）
        string watchBadge, watchBadgeCls, watchBig, watchSub;
        if (hasRisk)
        {
            var riskBadgeCount = Math.Max(riskRowsCount, 1);
            watchBadge = Loc.F("{0} 项", riskBadgeCount == 1 ? "{0} item" : "{0} items", riskBadgeCount);
            watchBadgeCls = overall == "未通过" ? "conc-badge-r" : "conc-badge-o";
            watchBig = riskRowsCount > 0
                ? Loc.F("{0} 项未达 SLO", riskRowsCount == 1 ? "{0} metric below SLO" : "{0} metrics below SLO", riskRowsCount)
                : Loc.T("存在风险项", "Risk items present");
            var firstRisk = riskList.Count > 0 && !string.IsNullOrWhiteSpace(riskList[0].Text)
                ? riskList[0].Text
                : verdictText;
            var extraUngraded = ungradedCount > 0
                ? Loc.F("；另有 {0} 项未判定（不计入风险与总体结论）",
                    "; {0} more ungraded (excluded from risks and overall verdict)", ungradedCount)
                : "";
            watchSub = firstRisk + extraUngraded;
        }
        else if (ungradedCount > 0)
        {
            var firstUngraded = rowList.FirstOrDefault(r => r.Grade == "—");
            watchBadge = Loc.F("{0} 项", ungradedCount == 1 ? "{0} item" : "{0} items", ungradedCount);
            watchBadgeCls = "conc-badge-o";
            watchBig = Loc.F("{0} 项未判定", ungradedCount == 1 ? "{0} metric ungraded" : "{0} metrics ungraded", ungradedCount);
            watchSub = firstUngraded is not null
                ? Loc.F("{0} 显示 —（无有效数据或样本不足），不计入风险与总体结论",
                    "{0} shown as — (no valid data or insufficient samples); excluded from risks and overall verdict",
                    firstUngraded.Item)
                : Loc.T("无有效数据或样本不足，不计入风险与总体结论",
                    "No valid data or insufficient samples; excluded from risks and overall verdict");
        }
        else
        {
            watchBadge = Loc.T("无", "None");
            watchBadgeCls = "conc-badge-g";
            watchBig = Loc.T("0 项", "0 items");
            watchSub = overall == "无数据"
                ? Loc.T("暂无足够样本形成判定，请先补齐样本", "Not enough samples for a verdict yet; collect more samples first")
                : Loc.T("全部指标已判定", "All metrics graded");
        }
        sb.Append(CardHtml(Loc.T("关注项", "Items to Watch"), watchBadge, watchBadgeCls, watchBig, watchSub));
        sb.Append("</div>");

        // 建议行：保留原文案
        sb.Append("<p class=\"conc-suggestion\"><b>")
            .Append(Esc(Loc.T("建议：", "Recommendation: ")))
            .Append(Esc(suggestion)).Append("</p>");

        // 折叠块：SLO 阈值、未判定说明、文本分位口径与风险明细
        sb.Append("<details class=\"fold\"><summary>")
            .Append(Esc(Loc.T("SLO 参考阈值与统计口径（横向参考，非合同验收结论）",
                "SLO Reference Thresholds & Statistical Basis (Peer Reference, Not Contract Acceptance)")))
            .Append("</summary>");

        sb.Append("<p class=\"conc-fold-p\">").Append(Esc(Loc.F(
            "本次参考同类 SLO（{0}）：{1}。该分级为横向参考，不是合同验收结论。",
            "Tier SLO reference ({0}): {1}. This grading is a peer reference, not a contractual acceptance result.",
            tierLabel, sloText))).Append("</p>");

        if (ungradedCount > 0)
        {
            sb.Append("<p class=\"conc-fold-p\">").Append(Esc(Loc.F(
                "另有 {0} 项未判定（无有效数据或样本不足，标为 —），不计入风险与总体结论。",
                "{0} item(s) are ungraded (no valid data or insufficient samples, shown as —) and do not count toward risks or the overall verdict.",
                ungradedCount))).Append("</p>");
        }

        sb.Append("<p class=\"conc-fold-p\">").Append(Esc(Loc.F(
            "文本分位只取「文本场景（按次数）」范围（共 {0} 次请求，成功 {1} 次），不与缓存专项、定时长容量、多模态识别合并；P95 需 ≥20、P99 需 ≥100、P99.9 需 ≥1000 个成功样本，不足显示为 —。",
            "Text percentiles use only fixed-count text scenarios ({0} requests, {1} successful) and are never merged with cache, timed-capacity, or multimodal requests. P95 requires ≥20, P99 ≥100, and P99.9 ≥1000 successful samples; otherwise shown as —.",
            summary.ChatTotal, summary.ChatSuccess))).Append("</p>");

        if (!string.IsNullOrWhiteSpace(reasoningBasis))
        {
            sb.Append("<p class=\"conc-fold-p\"><b>").Append(Esc(Loc.T("推理判定：", "Reasoning determination: ")))
                .Append("</b>").Append(Esc(reasoningBasis)).Append("</p>");
        }

        if (riskList.Count > 0)
        {
            sb.Append("<p class=\"conc-fold-p\"><b>").Append(Esc(Loc.T("需要关注的指标", "Items to Watch")))
                .Append("</b></p><ul class=\"risks\">");
            foreach (var (isRed, text) in riskList.Take(4))
                sb.Append(isRed ? "<li class=\"red\">" : "<li>").Append(Esc(text)).Append("</li>");
            sb.Append("</ul>");
        }

        sb.Append("</details>");
        return sb.ToString();
    }
}
