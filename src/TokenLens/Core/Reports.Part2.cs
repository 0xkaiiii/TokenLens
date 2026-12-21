using System.IO;
using System.Net;
using System.Text;

namespace MultimodalTool.Core;

public static partial class Reports
{
    public static string StressHtml(string model, string baseUrl, string protocol, int repeat,
        IReadOnlyList<StressScenarioResult> results, StressSummary summary, List<PerfRow> rows,
        string overall, ModelTier tier, PerfBaseline? selfBaseline, DateTime time,
        bool reasoningModel = false, int effectiveMaxTokens = 0, string modelTierLabel = "",
        string reasoningBasis = "", int rounds = 1, string officialNote = "", string effortLabel = "",
        ModelCapability? capability = null)
    {
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var host = Uri.TryCreate(ApiClient.NormalizeBase(baseUrl), UriKind.Absolute, out var uri) ? uri.Host : baseUrl;
        var slo = StressService.Slo[tier];
        var sloText = SloText(slo);
        var tierLabel = StressService.TierLabel(tier);
        var forcedThinking = capability?.ForcedThinking ?? !ReasoningControl.Resolve(model).CanDisable;
        var reasoningText = forcedThinking
            ? Loc.T("强制思考（无法关闭）", "Forced reasoning (cannot be disabled)")
            : reasoningModel ? Loc.T("开启", "On") : Loc.T("关闭", "Off");
        var effortText = effortLabel.Length > 0 ? effortLabel : Loc.T("按模型默认", "Model default");
        var all = results.SelectMany(r => r.Results).ToList();
        var textResults = results.Where(r => r.Scenario.Kind == ScenarioKind.Chat && r.Scenario.DurationSeconds == 0).ToList();
        var inputText = InputSizeText(textResults);
        var mmResults = results.Where(r => r.Scenario.Kind is ScenarioKind.MultimodalImage or ScenarioKind.MultimodalVideo).ToList();
        var cacheResults = results.Where(r => r.Scenario.Kind == ScenarioKind.Cache).ToList();
        var capacityResults = results.Where(r => r.Scenario.DurationSeconds > 0).ToList();
        var l2 = textResults.Where(r => r.Scenario.Group.Contains("并发")).ToList();
        var cases = textResults.Where(r => !r.Scenario.Group.Contains("并发")).ToList();
        var textScenarioCount = textResults.Select(r => r.Scenario.Key).Distinct().Count();
        var caseCount = cases.Select(r => r.Scenario.Key).Distinct().Count();
        var scenarioCount = results.Select(r => r.Scenario.Key).Distinct().Count();
        var verdictColor = overall == "通过" ? "var(--ok)" : overall == "预警" ? "var(--warn)" : "var(--bad)";
        var verdictText = overall switch
        {
            "通过" => Loc.T("全部已判定指标达到同类 SLO，未发现明显容量或稳定性风险。", "All graded metrics meet the tier SLO; no obvious capacity or stability risk found."),
            "预警" => Loc.T("存在未达同类 SLO 的指标，服务可用但仍有优化空间。", "Some graded metrics miss the tier SLO; the service is usable but room for optimization remains."),
            "未通过" => Loc.T("存在明显低于同类 SLO 的指标，当前配置不建议直接上线。", "Some graded metrics are clearly below the tier SLO; current configuration is not recommended for direct launch."),
            _ => Loc.T("没有足够的有效样本形成判定。", "Not enough valid samples to form a verdict."),
        };
        var suggestion = overall switch
        {
            "通过" => Loc.T("指标全部达标，可按计划灰度或小流量上线，上线后持续观察 P99 与错误率。", "All metrics pass; roll out gradually or at low traffic as planned, and keep monitoring P99 and error rate."),
            "预警" => Loc.T("建议针对未达 SLO 的指标做参数或链路优化，在业务高峰前复测。", "Tune parameters or the request path for metrics missing SLO, and retest before peak traffic."),
            "未通过" => Loc.T("建议先定位明显低于 SLO 的指标（时延、错误率或限流）原因并修复，复测通过后再上线。", "First identify and fix the causes of metrics clearly below SLO (latency, error rate, or throttling), then retest before launch."),
            _ => Loc.T("建议先补齐缺失数据或增加样本量后复测。", "Collect the missing data or add more samples, then retest."),
        };

        static string HttpDist(IReadOnlyDictionary<string, int> counts) => counts.Count == 0
            ? "—"
            : string.Join(Loc.T("、", ", "), counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key)
                .Select(kv => $"{Esc(HttpKeyText(kv.Key))} × {kv.Value}"));

        var risks = new List<(bool Red, string Text)>();
        foreach (var row in rows.Where(r => r.Grade is "红" or "黄").OrderBy(r => r.Score).Take(4))
            risks.Add((row.Grade == "红",
                $"{row.Item}{Loc.F("实测 {0}，同类 SLO {1}，", " measured {0}, tier SLO {1}, ", row.Value is null ? "—" : Math.Round(row.Value.Value, 2).ToString(), Math.Round(row.Standard, 2))}" +
                (row.Grade == "红" ? Loc.T("明显低于 SLO", "clearly below SLO") : Loc.T("低于 SLO", "below SLO"))));
        foreach (var r in results.Where(r => r.Total > 0 && r.Failed > 0).OrderByDescending(r => r.ErrorRate).Take(3))
            risks.Add((r.ErrorRate > 50,
                Loc.F("{0} {1}/{2} 次失败（{3:F1}%），错误类型：{4}",
                    "{0}: {1}/{2} requests failed ({3:F1}%), error types: {4}",
                    r.Scenario.Name, r.Failed, r.Total, r.ErrorRate,
                    r.ErrorKinds.Count == 0 ? "—" : string.Join(Loc.T("、", ", "), r.ErrorKinds.Keys.Select(ErrorKindText)))));

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>{Loc.T("大模型 API 深度性能测试报告", "LLM API Deep Stress Test Report")}</h1>
        <div class="sub"><b>{Loc.T("Base URL：", "Base URL: ")}{Esc(baseUrl)}</b> · {Esc(host)} · {Esc(model)} · {Loc.T("并发/容量矩阵 + 代表性用例 · 文本/缓存/多模态分别统计", "Concurrency/capacity matrix + representative cases · text/cache/multimodal reported separately")}</div>
        <div class="meta"><span>{Loc.F("生成时间 {0}", "Generated {0}", stamp)}</span><span>{Loc.F("协议 {0}", "Protocol {0}", Esc(protocol))}</span>
        <span>{Loc.F("每场景 {0} 次", "{0} runs per scenario", repeat)}</span><span>{Loc.F("{0} 个场景", "{0} scenarios", scenarioCount)}</span></div></div>
        """;

        var textErrorRate = summary.ChatTotal > 0 ? (summary.ChatTotal - summary.ChatSuccess) * 100.0 / summary.ChatTotal : 0;
        var textQpsCards = string.Concat(
            Card(Loc.T("文本场景数", "Text Scenarios"), textScenarioCount.ToString(), Loc.T("个", ""),
                Loc.F("{0} 轮 × 每场景 {1} 次；文本共 {2} 次请求", "{0} rounds × {1} runs/scenario; {2} text requests total", rounds, repeat, summary.ChatTotal), "primary"),
            Card(Loc.T("文本成功率", "Text Success Rate"), $"{100 - textErrorRate:F1}", "%",
                Loc.F("成功 {0}/{1}", "Success {0}/{1}", summary.ChatSuccess, summary.ChatTotal), "primary"),
            Card(Loc.T("文本首 Token P50", "Text TTFT P50"), Num(summary.TtftP50), "ms",
                summary.ChatSuccess >= 100
                    ? Loc.F("P99 {0} ms", "P99 {0} ms", Num(summary.TtftP99))
                    : Loc.F("P99 样本不足（{0} 次）", "Insufficient P99 samples ({0})", summary.ChatSuccess), "primary"),
            Card(Loc.T("文本解码 P50", "Text Decode P50"), summary.OutputTps is null ? "—" : summary.OutputTps.Value.ToString("F1"), "tok/s",
                Loc.F("TPOT P50 {0} ms", "TPOT P50 {0} ms", Num(summary.TpotP50)), "primary"));
        var textSecondaryCards = string.Concat(
            Card(Loc.T("文本端到端 P95", "Text E2E P95"), Num(summary.LatencyP95), "ms",
                Loc.F("P50 {0} ms", "P50 {0} ms", Num(summary.LatencyP50)), "compact"),
            Card(Loc.T("文本聚合吞吐", "Text Aggregate Throughput"),
                summary.TextDuration > 0 ? (summary.DecodeTokens / summary.TextDuration).ToString("F1") : "—", "tok/s",
                Loc.F("{0} tokens ÷ {1:F0} s（仅文本场景墙钟）", "{0} tokens ÷ {1:F0} s (text scenarios only)", summary.DecodeTokens, summary.TextDuration), "compact"),
            Card(Loc.T("文本端到端 P99.9", "Text E2E P99.9"), Num(GateSamples(summary.LatencyP999, summary.ChatSuccess, 1000)), "ms",
                summary.ChatSuccess >= 1000
                    ? Loc.T("长尾时延", "Tail latency")
                    : Loc.F("样本 {0}，不足 1000", "{0} samples, below 1000", summary.ChatSuccess), "compact"));
        var topCards = $"<div class=\"cards cards-primary\">{textQpsCards}</div>" +
                       $"<div class=\"cards cards-secondary cards-3\">{textSecondaryCards}</div>";
        var readingNote = "<p class=\"note-line\">" + Loc.T(
            "以下顶部卡片只描述<strong>文本按次数场景</strong>；缓存、定时长容量与多模态识别的请求量/成功率在第 2 节单列，不混入文本分位。TTFT 是第一个非空输出 token（流式思考时含思考）；跨场景比较需对齐输入长度、推理开关与思考强度。",
            "The top cards describe <strong>fixed-count text scenarios only</strong>; cache, timed-capacity, and multimodal request counts/success rates are listed separately in Section 2 and never mixed into text percentiles. TTFT is the first non-empty output token (including streamed reasoning); comparisons must align input length, reasoning mode, and reasoning effort.") + "</p>";

        // ---------- 1. Conclusion & risks ----------
        var riskInner = new StringBuilder();
        riskInner.Append($"<div class=\"verdict\"><span class=\"big\" style=\"color:{verdictColor}\">{Esc(StressService.OverallLabel(overall))}</span>" +
                         $"<span class=\"desc\">{Esc(verdictText)}</span></div>");
        riskInner.Append("<p class=\"note-line\">" + Loc.F("本次参考同类 SLO（{0}）：{1}。该分级为横向参考，不是合同验收结论。",
            "Tier SLO reference ({0}): {1}. This grading is a peer reference, not a contractual acceptance result.", Esc(tierLabel), Esc(sloText)) + "</p>");
        riskInner.Append("<p class=\"note-line\"><b>" + Loc.T("建议：", "Recommendation: ") + "</b>" + Esc(suggestion) + "</p>");
        if (risks.Count > 0)
        {
            riskInner.Append("<h3>" + Loc.T("需要关注的指标", "Items to Watch") + "</h3><ul class=\"risks\">");
            foreach (var (isRed, text) in risks.Take(4))
                riskInner.Append($"<li{(isRed ? " class=\"red\"" : "")}>{Esc(text)}</li>");
            riskInner.Append("</ul>");
        }
        var ungradedCount = rows.Count(r => r.Grade == "—");
        if (ungradedCount > 0)
            riskInner.Append("<p class=\"note-line\">" + Loc.F("另有 {0} 项未判定（无有效数据或样本不足，标为 —），不计入风险与总体结论。",
                "{0} item(s) are ungraded (no valid data or insufficient samples, shown as —) and do not count toward risks or the overall verdict.", ungradedCount) + "</p>");
        if (reasoningBasis.Length > 0)
            riskInner.Append("<p class=\"note-line\"><b>" + Loc.T("推理判定：", "Reasoning determination: ") + "</b>" + Esc(reasoningBasis) + "</p>");

        // ---------- 2. Scope summary ----------
        static string[] ScopeRow(string label, int total, int success, string note)
        {
            var err = total > 0 ? (total - success) * 100.0 / total : 0;
            return new[]
            {
                $"<td><b>{Esc(label)}</b></td>",
                $"<td class=\"num\">{total}</td>",
                $"<td class=\"num\">{success}</td>",
                $"<td class=\"num\">{(total > 0 ? $"{err:F2}%" : "—")}</td>",
                $"<td class=\"muted\">{Esc(note)}</td>",
            };
        }
        var cacheTotal = cacheResults.Sum(r => r.Total);
        var cacheSuccess = cacheResults.Sum(r => r.Success);
        var capTotal = capacityResults.Sum(r => r.Total);
        var capSuccess = capacityResults.Sum(r => r.Success);
        var scopeRows = new[]
        {
            ScopeRow(Loc.T("全部请求（汇总计数）", "All requests (counts)"), summary.Total, summary.Success,
                Loc.T("只作总览；分位数与吞吐不跨范围合并", "Overview only; percentiles and throughput are never merged across scopes")),
            ScopeRow(Loc.T("文本场景（按次数）", "Text scenarios (fixed-count)"), summary.ChatTotal, summary.ChatSuccess,
                Loc.T("TTFT、TPOT、解码、端到端分位只取此范围", "TTFT, TPOT, decode, and E2E percentiles use this scope only")),
            ScopeRow(Loc.T("多模态识别", "Multimodal recognition"), summary.MmTotal, summary.MmSuccess,
                Loc.T("独立统计；TTFT 含上传与视觉编码", "Separate statistics; TTFT includes upload and vision encoding")),
            ScopeRow(Loc.T("缓存专项", "Cache scenarios"), cacheTotal, cacheSuccess,
                Loc.T("只验证缓存命中，不计入文本分位", "Cache validation only; not included in text percentiles")),
            ScopeRow(Loc.T("并发 / 容量（定时长）", "Concurrency / capacity (timed)"), capTotal, capSuccess,
                Loc.T("按设定时长持续加压，单独列表", "Sustained timed load; reported separately")),
        };
        var scopeInner = new StringBuilder();
        scopeInner.Append(Table(new[]
        {
            Loc.T("范围", "Scope"), Loc.T("请求数", "Requests"), Loc.T("有效成功", "Valid success"),
            Loc.T("失败率", "Failure rate"), Loc.T("口径说明", "Scope note"),
        }, scopeRows, sortButtons: false));
        scopeInner.Append("<p class=\"note-line\">" + Loc.T("“有效成功”以 HTTP 2xx 且返回有效输出为准；适用时接口成功率另见附录。",
            "“Valid success” requires HTTP 2xx with valid output; API success rate is shown in the appendix where applicable.") + "</p>");

        // ---------- 3. Text scenario results (aggregated by scenario) ----------
        var scenarioGroups = textResults
            .GroupBy(r => r.Scenario.Key)
            .Select(g => new
            {
                First = g.First(),
                Rounds = g.Select(x => x.Round).Distinct().Count(),
                Agg = StressService.SummarizeScenario(g.First().Scenario,
                    g.SelectMany(x => x.Results).ToList(), g.Sum(x => x.Duration), 0),
            })
            .ToList();
        var scenarioMainRows = scenarioGroups.Select(x => new[]
        {
            $"<td><code>{Esc(x.First.Scenario.Name)}</code></td>",
            $"<td><span class=\"pill\">{Esc(StressService.GroupLabel(x.First.Scenario))}</span></td>",
            $"<td class=\"num\">{StressService.ConcurrencyOf(x.First.Scenario)}</td>",
            $"<td class=\"num\">{x.Rounds}</td>",
            $"<td class=\"num\">{x.Agg.Success}/{x.Agg.Total}</td>",
            $"<td class=\"num\">{(x.Agg.ErrorRate > 0 ? $"<span class=\"tag err\">{x.Agg.ErrorRate:F1}%</span>" : "<span class=\"tag ok\">0%</span>")}</td>",
            $"<td class=\"num\">{Num(x.Agg.TtftP50, " ms")}</td>",
            $"<td class=\"num\">{Num(GateSamples(x.Agg.TtftP99, x.Agg.Success, 100), " ms")}</td>",
            $"<td class=\"num\">{Num(x.Agg.AvgLatency, " ms")}</td>",
            $"<td class=\"num\">{(x.Agg.DecodeTps is null ? "—" : x.Agg.DecodeTps.Value.ToString("F1"))}</td>",
        });
        var scenarioRoundRows = textResults.Select(r => new[]
        {
            $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
            $"<td class=\"num\">R{r.Round}</td>",
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{r.ErrorRate:F1}%</td>",
            $"<td class=\"num\">{Num(r.AvgLatency)}</td>",
            $"<td class=\"num\">{Num(GateSamples(r.P95, r.Success, 20))}</td>",
            $"<td class=\"num\">{Num(r.TtftP50)}</td>",
            $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.Success, 100))}</td>",
            $"<td class=\"num\">{(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))}</td>",
        }).ToList();
        var scenarioInner = new StringBuilder();
        scenarioInner.Append("<p class=\"note-line\">" + Loc.T("主表按场景合并各轮样本，一行一个场景；如需核对单轮波动，再展开“分轮次明细”。P95 需 ≥20、P99 需 ≥100 个成功样本，不足显示为 —。",
            "The main table pools samples across rounds, one row per scenario; expand the per-round details to inspect round variance. P95 requires ≥20 and P99 requires ≥100 successful samples; otherwise shown as —.") + "</p>");
        scenarioInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
            .Append(Table(new[]
            {
                Loc.T("场景", "Scenario"), Loc.T("分组", "Group"), Loc.T("并发", "Concurrency"), Loc.T("轮次", "Rounds"),
                Loc.T("成功/总", "Success/Total"), Loc.T("错误率", "Error rate"), "TTFT P50", "TTFT P99",
                Loc.T("平均耗时", "Avg latency"), Loc.T("解码 tok/s（场景聚合）", "Decode tok/s (scenario)"),
            }, scenarioMainRows, extraClass: "load-table", sortButtons: false))
            .Append("</div>");
        if (scenarioRoundRows.Count > 0)
        {
            scenarioInner.Append("<details class=\"fold\"><summary>" + Loc.F("分轮次明细（{0} 行）", "Per-round details ({0} rows)", scenarioRoundRows.Count) + "</summary>");
            scenarioInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
                .Append(Table(new[]
                {
                    Loc.T("场景", "Scenario"), Loc.T("轮次", "Round"), Loc.T("并发", "Concurrency"), Loc.T("成功/总", "Success/Total"),
                    Loc.T("错误率", "Error rate"), Loc.T("平均 (ms)", "Avg (ms)"), "P95 (ms)", "TTFT P50", "TTFT P99",
                    Loc.T("解码 tok/s（场景聚合）", "Decode tok/s (scenario)"),
                }, scenarioRoundRows, extraClass: "load-table", sortButtons: false))
                .Append("</div></details>");
        }

        // ---------- 4. Concurrency / capacity & cache ----------
        var concurrencyInner = new StringBuilder();
        if (capacityResults.Count > 0)
        {
            concurrencyInner.Append("<h3>" + Loc.T("定时长容量（B 组）", "Timed Capacity (Group B)") + "</h3>");
            concurrencyInner.Append("<p class=\"note-line\">" + Loc.T(
                "按设定时长持续加压。TPM = 成功请求的（prompt + completion）tokens ÷ 实际时长 × 60；" +
                "RPM = 成功请求数 ÷ 实际时长 × 60；峰值取 60 秒滑动窗口（不足 60 秒按实际窗口折算）。失败请求不贡献 token，但占用时长。多轮时主表合并总时长与成功 tokens 后折算，轮次明细见下方折叠。",
                "Sustained load for the configured duration. TPM = tokens (prompt + completion) of successful requests ÷ actual duration × 60; " +
                "RPM = successful requests ÷ actual duration × 60; peaks use a 60-second sliding window (scaled to the actual window if shorter than 60 seconds). Failed requests contribute no tokens but occupy time. Across rounds, the main table pools total duration and successful tokens before scaling; per-round details are folded below.") + "</p>");
            var capGroups = capacityResults.GroupBy(r => r.Scenario.Key).ToList();
            var capRows = capGroups.Select(g =>
            {
                var first = g.First();
                var total = g.Sum(x => x.Total);
                var success = g.Sum(x => x.Success);
                var duration = g.Sum(x => x.Duration);
                var usage = g.Sum(x => x.UsageSamples);
                var tokens = g.Sum(x => x.InputTokens + x.OutputTokens);
                var outTokens = g.Sum(x => x.OutputTokens);
                double? successRpm = duration > 0 ? success * 60.0 / duration : null;
                double? tpm = duration > 0 && usage > 0 ? tokens * 60.0 / duration : null;
                double? outputTpm = duration > 0 && usage > 0 ? outTokens * 60.0 / duration : null;
                var peakRpm = g.Max(x => x.PeakRpm);
                double? peakTpm = usage > 0 ? g.Max(x => x.PeakTpm) : null;
                double? avgLatency = success > 0
                    ? g.Where(x => x.AvgLatency is not null).Sum(x => x.AvgLatency!.Value * x.Success) / Math.Max(1, g.Where(x => x.AvgLatency is not null).Sum(x => x.Success))
                    : null;
                return new[]
                {
                    $"<td><code>{Esc(first.Scenario.Name)}</code></td>",
                    $"<td class=\"num\">{StressService.ConcurrencyOf(first.Scenario)}</td>",
                    $"<td class=\"num\">{g.Count()}</td>",
                    $"<td class=\"num\">{total}</td>",
                    $"<td class=\"num\">{success}</td>",
                    $"<td class=\"num\">{duration:F1} s</td>",
                    $"<td class=\"num\">{Num(tpm)}</td>",
                    $"<td class=\"num\">{Num(outputTpm)}</td>",
                    $"<td class=\"num\">{(successRpm is null ? "—" : successRpm.Value.ToString("F1"))}</td>",
                    $"<td class=\"num\">{Num(peakRpm)}</td>",
                    $"<td class=\"num\">{Num(peakTpm)}</td>",
                    $"<td class=\"num\">{Num(avgLatency, " ms")}</td>",
                };
            }).ToList();
            concurrencyInner.Append("<div class=\"table-scroll\" tabindex=\"0\">");
            concurrencyInner.Append(Table(new[]
            {
                Loc.T("场景", "Scenario"), Loc.T("并发", "Concurrency"), Loc.T("轮次", "Rounds"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"),
                Loc.T("总时长", "Total duration"), Loc.T("TPM（计费）", "TPM (billed)"), Loc.T("输出 TPM", "Output TPM"),
                Loc.T("RPM（成功）", "RPM (success)"), Loc.T("峰值 RPM", "Peak RPM"), Loc.T("峰值 TPM", "Peak TPM"),
                Loc.T("平均耗时", "Avg latency"),
            }, capRows, extraClass: "load-table", sortButtons: false));
            concurrencyInner.Append("</div>");
            if (capacityResults.Count > capGroups.Count)
            {
                var capRoundRows = capacityResults.Select(r => new[]
                {
                    $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                    $"<td class=\"num\">R{r.Round}</td>",
                    $"<td class=\"num\">{r.Total}</td>",
                    $"<td class=\"num\">{r.Success}</td>",
                    $"<td class=\"num\">{r.Duration:F1} s</td>",
                    $"<td class=\"num\">{Num(r.Tpm)}</td>",
                    $"<td class=\"num\">{Num(r.OutputTpm)}</td>",
                    $"<td class=\"num\">{r.SuccessRpm:F1}</td>",
                    $"<td class=\"num\">{Num(r.PeakRpm)}</td>",
                    $"<td class=\"num\">{Num(r.PeakTpm)}</td>",
                    $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
                    $"<td class=\"num\">{Num(r.P95, " ms")}</td>",
                });
                concurrencyInner.Append("<details class=\"fold\"><summary>" + Loc.F("定时长容量分轮次明细（{0} 行）", "Timed capacity per-round details ({0} rows)", capacityResults.Count) + "</summary>");
                concurrencyInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
                    .Append(Table(new[]
                    {
                        Loc.T("场景", "Scenario"), Loc.T("轮次", "Round"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"),
                        Loc.T("时长", "Duration"), Loc.T("TPM（计费）", "TPM (billed)"), Loc.T("输出 TPM", "Output TPM"),
                        Loc.T("RPM（成功）", "RPM (success)"), Loc.T("峰值 RPM", "Peak RPM"), Loc.T("峰值 TPM", "Peak TPM"),
                        Loc.T("平均耗时", "Avg latency"), "P95",
                    }, capRoundRows, extraClass: "load-table", sortButtons: false))
                    .Append("</div></details>");
            }
        }
        if (l2.Count > 0)
        {
            var l2Rows = l2.Select(r => new[]
            {
                $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                $"<td class=\"num\">R{r.Round}</td>",
                $"<td class=\"num\">{r.Duration:F2} s</td>",
                $"<td class=\"num\">{r.Results.Sum(x => x.PromptTokens ?? 0)}</td>",
                $"<td class=\"num\">{r.Results.Sum(x => x.CompletionTokens ?? x.Tokens ?? 0)}</td>",
                $"<td>{HttpDist(r.HttpCounts)}</td>",
            });
            concurrencyInner.Append("<h3>" + Loc.T("并发场景流量分布（L2，按次数）", "Concurrency Flow Distribution (L2, fixed-count)") + "</h3>");
            concurrencyInner.Append(Table(new[]
            {
                Loc.T("场景", "Scenario"), Loc.T("轮次", "Round"), Loc.T("总耗时", "Total time"),
                Loc.T("prefill 量", "Prefill volume"), Loc.T("decode 量", "Decode volume"), Loc.T("HTTP 分布", "HTTP distribution"),
            }, l2Rows, sortButtons: false));
        }
        if (cacheResults.Count > 0)
        {
            concurrencyInner.Append("<h3>" + Loc.T("缓存命中（D 组，串行 &gt;1s 间隔）", "Cache Hits (Group D, serial, &gt;1s interval)") + "</h3>");
            concurrencyInner.Append("<p class=\"note-line\">" + Loc.T("实测命中率 = cached_tokens ÷ prompt_tokens；理论命中率 = 共享前缀 token ÷ 平均 prompt token。判据：D1/D2 ≥ 理论值 − 2 个百分点，D3 应接近 0。",
                "Measured hit rate = cached_tokens ÷ prompt_tokens; theoretical hit rate = shared prefix tokens ÷ average prompt tokens. Criteria: D1/D2 ≥ theoretical value − 2 percentage points; D3 should be near 0.") + "</p>");
            concurrencyInner.Append(Table(new[]
            {
                Loc.T("场景", "Scenario"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"), Loc.T("实测命中率", "Measured hit rate"),
                Loc.T("理论命中率", "Theoretical hit rate"), Loc.T("差值(百分点)", "Delta (pp)"), Loc.T("判定", "Verdict"),
            }, cacheResults.Select(r =>
            {
                var actual = r.CacheHitRate;
                var theory = r.CacheTheoretical;
                var delta = actual is not null && theory is not null ? actual - theory : null;
                var verdict = StressService.CacheVerdict(r);
                return new[]
                {
                    $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                    $"<td class=\"num\">{r.Total}</td>",
                    $"<td class=\"num\">{r.Success}</td>",
                    $"<td class=\"num\">{Num(actual)}%</td>",
                    $"<td class=\"num\">{Num(theory)}%</td>",
                    $"<td class=\"num\">{Num(delta)}</td>",
                    $"<td>{Esc(CacheVerdictText(verdict))}</td>",
                };
            }), sortButtons: false));
        }

        // ---------- 5. Multimodal ----------
        var mmInner = new StringBuilder();
        if (mmResults.Count > 0)
        {
            mmInner.Append("<p class=\"note-line\">" + Loc.T("素材来自 exe 同目录 samples 文件夹（随程序自动释放）。有效成功判据：HTTP 2xx 且返回可见正文；" +
                "TTFT 包含文件上传与视觉编码耗时，用于衡量模型对图片/视频内容的识别效率。" +
                "本节数据与文本性能完全分开，不与文本分位数混算。",
                "Assets come from the samples folder next to the exe (extracted automatically with the app). Valid success criteria: HTTP 2xx with visible answer text; " +
                "TTFT includes file upload and vision encoding time and measures how efficiently the model recognizes image/video content. " +
                "Data in this section is completely separate from text performance and is not mixed with text percentiles.") + "</p>");
            mmInner.Append(Table(new[]
            {
                Loc.T("总体", "Overall"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"), Loc.T("失败率", "Failure rate"),
                "TTFT P50", "TTFT P90", "TTFT P99", "TPOT P50", Loc.T("解码 P50", "Decode P50"), Loc.T("端到端 P50", "E2E P50"),
            }, new[]
            {
                new[]
                {
                    $"<td><b>{Loc.T("全部多模态", "All multimodal")}</b></td>",
                    $"<td class=\"num\">{summary.MmTotal}</td>",
                    $"<td class=\"num\">{summary.MmSuccess}</td>",
                    $"<td class=\"num\">{summary.MmErrorRate:F2}%</td>",
                    $"<td class=\"num\">{Num(summary.MmTtftP50, " ms")}</td>",
                    $"<td class=\"num\">{Num(GateSamples(summary.MmTtftP90, summary.MmSuccess, 20), " ms")}</td>",
                    $"<td class=\"num\">{Num(GateSamples(summary.MmTtftP99, summary.MmSuccess, 100), " ms")}</td>",
                    $"<td class=\"num\">{Num(summary.MmTpotP50, " ms")}</td>",
                    $"<td class=\"num\">{Num(summary.MmOutputTps, " tok/s")}</td>",
                    $"<td class=\"num\">{Num(summary.MmLatencyP50, " ms")}</td>",
                },
            }, sortButtons: false));
            mmInner.Append("<h3>" + Loc.T("按场景", "By Scenario") + "</h3>");
            mmInner.Append(Table(new[]
            {
                Loc.T("场景", "Scenario"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"), Loc.T("失败率", "Failure rate"),
                Loc.T("平均耗时", "Avg latency"), "TTFT P50", "TTFT P99", Loc.T("解码 tok/s", "Decode tok/s"), Loc.T("说明", "Description"),
            }, mmResults.Select(r => new[]
            {
                $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                $"<td class=\"num\">{r.Total}</td>",
                $"<td class=\"num\"><span class=\"tag {(r.ErrorRate == 0 ? "ok" : "err")}\">{r.Success}</span></td>",
                $"<td class=\"num\">{r.ErrorRate:F2}%</td>",
                $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
                $"<td class=\"num\">{Num(r.TtftP50, " ms")}</td>",
                $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.Success, 100), " ms")}</td>",
                $"<td class=\"num\">{Num(r.DecodeTps, "")}</td>",
                $"<td class=\"muted\">{Esc(r.Scenario.Description)}</td>",
            }), sortButtons: false));
        }

        // ---------- 6. Latency distribution & round stability ----------
        static string Chart((string Label, double? Cur, double? Base)[] items)
        {
            var max = items.SelectMany(i => new[] { i.Cur ?? 0, i.Base ?? 0 }).DefaultIfEmpty(1).Max();
            var sb = new StringBuilder("<div class=\"lat-chart\">");
            foreach (var item in items)
            {
                var curHeight = item.Cur is null ? 2 : Math.Max(2, item.Cur.Value / Math.Max(1, max) * 120);
                var curText = item.Cur is null ? "—" : Math.Round(item.Cur.Value).ToString();
                sb.Append("<div class=\"lat-col\"><div class=\"lat-bars\">")
                    .Append($"<div class=\"b cur\" style=\"height:{curHeight:F0}px\" title=\"{Loc.F("实测 {0} ms", "Measured {0} ms", curText)}\"></div>");
                if (item.Base is double b)
                    sb.Append($"<div class=\"b base\" style=\"height:{Math.Max(2, b / Math.Max(1, max) * 120):F0}px\" title=\"{Loc.F("基线 {0} ms", "Baseline {0} ms", Math.Round(b))}\"></div>");
                sb.Append($"</div><div class=\"v\">{curText}</div><div class=\"l\">{Esc(item.Label)}</div></div>");
            }
            return sb.Append("</div>").ToString();
        }

        var evidenceInner = new StringBuilder();
        if (summary.ChatTotal > 0)
        {
            evidenceInner.Append("<h3>" + Loc.T("端到端时延", "End-to-End Latency") + "</h3>");
            evidenceInner.Append(Chart(new (string, double?, double?)[]
            {
                ("P50", summary.LatencyP50, null),
                ("P75", summary.LatencyP75, null),
                ("P90", summary.LatencyP90, null),
                ("P95", summary.LatencyP95, null),
                ("P99", GateSamples(summary.LatencyP99, summary.ChatSuccess, 100), null),
                ("P99.9", GateSamples(summary.LatencyP999, summary.ChatSuccess, 1000), null),
            }));
            evidenceInner.Append("<h3>" + Loc.T("首 Token 时延", "Time to First Token Latency") + "</h3>");
            evidenceInner.Append(Chart(new (string, double?, double?)[]
            {
                ("TTFT P50", summary.TtftP50, null),
                ("TTFT P99", GateSamples(summary.TtftP99, summary.ChatSuccess, 100), null),
            }));
            evidenceInner.Append("<p class=\"note-line\">" + Loc.T("端到端时延随输出长度变化，仅作纵向观察，不参与上方同类 SLO 判定。每组直方按组内最大值归一，柱子悬停可查看精确数值。P99 需 ≥100、P99.9 需 ≥1000 个成功样本，不足时不展示。",
                "End-to-end latency varies with output length and is for longitudinal observation only; it is not used for tier SLO grading above. Each chart's bars are normalized to the group maximum; hover over a bar for the exact value. P99 requires ≥100 and P99.9 requires ≥1000 successful samples; otherwise omitted.") + "</p>");
        }
        if (summary.Rounds.Count > 1)
        {
            evidenceInner.Append("<h3>" + Loc.T("轮间稳定性（每轮独立执行）", "Round-to-Round Stability (each round run independently)") + "</h3>");
            evidenceInner.Append("<p class=\"note-line\">" + Loc.T("每轮重新建连、按同一参数复测；总分位取多轮合并样本，本表用于判断是否存在单轮异常。",
                "Each round reconnects and retests with the same parameters; overall percentiles pool samples across rounds, and this table helps detect anomalous rounds.") + "</p>");
            evidenceInner.Append(Table(new[]
            {
                Loc.T("轮次", "Round"), Loc.T("文本样本", "Text samples"), "TTFT P50", "TTFT P99", "TPOT P50",
                Loc.T("解码 tok/s", "Decode tok/s"), Loc.T("包间隔 P99", "Inter-chunk latency P99"),
            }, summary.Rounds.Select(r => new[]
            {
                $"<td class=\"num\">R{r.Round}</td>",
                $"<td class=\"num\">{r.TextSuccess}/{r.TextTotal}</td>",
                $"<td class=\"num\">{Num(r.TtftP50, " ms")}</td>",
                $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.TextSuccess, 100), " ms")}</td>",
                $"<td class=\"num\">{Num(r.TpotP50, " ms")}</td>",
                $"<td class=\"num\">{Num(r.OutputTps, " tok/s")}</td>",
                $"<td class=\"num\">{Num(GateSamples(r.ItlMaxP99, r.TextSuccess, 100), " ms")}</td>",
            }), sortButtons: false));
            evidenceInner.Append("<p class=\"note-line\">" + Loc.T("每轮样本通常不足 100，P99 显示为 —；判断轮间异常优先看 P50 与成功率。",
                "Per-round samples are usually below 100, so P99 shows as —; use P50 and success rate first when judging round anomalies.") + "</p>");
        }

        // ---------- 7. Self-baseline ----------
        var baselineInner = new StringBuilder();
        baselineInner.Append("<p class=\"note-line\">" + Loc.T("仅与同一端点、同一模型、同一推理状态下上次采集的结果对比，不涉及同类 SLO 分级或通过/不通过判定。",
            "Compared only with the previously captured result for the same endpoint, model, and reasoning state; does not involve tier SLO grading or pass/fail judgments.") + "</p>");
        if (selfBaseline is null)
        {
            baselineInner.Append("<p class=\"note-line\">" + Loc.T("尚未采集自基线。完成一次压测后点击「采集基线」，后续复测会显示相对变化。",
                "No self-baseline captured yet. After completing a load test, click “Capture baseline”; subsequent retests will show relative changes.") + "</p>");
        }
        else
        {
            static string DeltaTag(double? before, double? now, bool higherBetter)
            {
                if (before is null || now is null) return "<span class=\"muted\">—</span>";
                if (before == 0)
                    return now == 0
                        ? "<span class=\"tag ok\">" + Loc.T("持平", "Flat") + "</span>"
                        : "<span class=\"tag err\">" + Loc.T("出现失败", "Failures appeared") + "</span>";
                var pct = (now.Value - before.Value) / before.Value * 100;
                var flat = Math.Abs(pct) < 5;
                var improved = higherBetter ? pct >= 0 : pct <= 0;
                var word = flat ? Loc.T("持平", "Flat") : improved ? Loc.T("改善", "Improved") : Loc.T("回退", "Regressed");
                var cls = flat || improved ? "ok" : "err";
                return $"<span class=\"tag {cls}\">{word} {pct:+0.#;-0.#;0}%</span>";
            }
            baselineInner.Append(Loc.F("<p class=\"note-line\">基线采集于 {0:yyyy-MM-dd HH:mm}，变化幅度小于 5% 视为持平。</p>",
                "<p class=\"note-line\">Baseline captured at {0:yyyy-MM-dd HH:mm}; changes under 5% are treated as flat.</p>", selfBaseline.At));
            baselineInner.Append(Table(new[] { Loc.T("指标", "Metric"), Loc.T("历史基线", "Historical baseline"), Loc.T("本次", "Current"), Loc.T("变化", "Change") }, new[]
            {
                new[] { Loc.T("首 Token P50 (ms)", "TTFT P50 (ms)"), ShowNum(selfBaseline.TtftP50), ShowNum(summary.TtftP50), DeltaTag(selfBaseline.TtftP50, summary.TtftP50, false) },
                new[] { Loc.T("首 Token P99 (ms)", "TTFT P99 (ms)"), ShowNum(selfBaseline.TtftP99), ShowNum(summary.TtftP99), DeltaTag(selfBaseline.TtftP99, summary.TtftP99, false) },
                new[] { Loc.T("每 Token 间隔 P50 (ms)", "TPOT P50 (ms)"), ShowNum(selfBaseline.TpotP50), ShowNum(summary.TpotP50), DeltaTag(selfBaseline.TpotP50, summary.TpotP50, false) },
                new[] { Loc.T("解码速度 (tok/s)", "Decode speed (tok/s)"), ShowNum(selfBaseline.OutputTps), ShowNum(summary.OutputTps), DeltaTag(selfBaseline.OutputTps, summary.OutputTps, true) },
                new[] { Loc.T("错误率 (%)", "Error Rate (%)"), selfBaseline.ErrorRate.ToString("F2"), summary.ErrorRate.ToString("F2"), DeltaTag(selfBaseline.ErrorRate, summary.ErrorRate, false) },
            }, sortButtons: false));
        }

        // ---------- 8. Status & errors ----------
        var statusInner = new StringBuilder();
        statusInner.Append("<div class=\"stat-grid\">")
            .Append(Stat("HTTP 2xx", summary.HttpCounts.Where(kv => kv.Key.StartsWith("HTTP 2")).Sum(kv => kv.Value).ToString(), Loc.T("次", "requests")))
            .Append(Stat(Loc.T("非 2xx 响应", "Non-2xx responses"), summary.HttpCounts.Where(kv => !kv.Key.StartsWith("HTTP 2")).Sum(kv => kv.Value).ToString(), Loc.T("次", "requests")))
            .Append(Stat(Loc.T("错误类型", "Error types"), summary.ErrorKinds.Count.ToString(), Loc.T("类", "types")))
            .Append(Stat(Loc.T("请求总数", "Total requests"), summary.Total.ToString(), Loc.T("次", "requests")))
            .Append("</div>");
        statusInner.Append("<h3>" + Loc.T("HTTP 状态分布", "HTTP Status Distribution") + "</h3>")
            .Append(Table(new[] { Loc.T("状态", "Status"), Loc.T("次数", "Count") }, summary.HttpCounts.OrderByDescending(kv => kv.Value)
                .Select(kv => new[] { Esc(HttpKeyText(kv.Key)), $"<td class=\"num\">{kv.Value}</td>" }), sortButtons: false));
        statusInner.Append("<h3>" + Loc.T("错误类型", "Error Types") + "</h3>")
            .Append(Table(new[] { Loc.T("类型", "Type"), Loc.T("次数", "Count") }, summary.ErrorKinds.OrderByDescending(kv => kv.Value)
                .Select(kv => new[] { Esc(ErrorKindText(kv.Key)), $"<td class=\"num\">{kv.Value}</td>" }), sortButtons: false));
        var errGroups = all.Where(x => !x.Ok).GroupBy(x => x.Error ?? Loc.T("未知错误", "Unknown error")).OrderByDescending(g => g.Count()).Take(10).ToList();
        if (errGroups.Count > 0)
        {
            statusInner.Append("<h3>" + Loc.T("错误信息明细", "Error Message Details") + "</h3>")
                .Append(Table(new[] { Loc.T("错误信息", "Error message"), Loc.T("次数", "Count") }, errGroups.Select(g => new[]
                {
                    $"<td><code>{Esc(ApiClient.Truncate(g.Key, 180))}</code></td>",
                    $"<td class=\"num\">{g.Count()}</td>",
                }), sortButtons: false));
        }

        // ---------- 9. Representative cases ----------
        var casesInner = new StringBuilder();
        if (cases.Count > 0)
        {
            var caseGroups = cases.GroupBy(r => r.Scenario.Key).ToList();
            var caseRows = caseGroups.Select(g =>
            {
                var first = g.First();
                var sample = g.SelectMany(x => x.Results).FirstOrDefault(x => x.Ok && x.Output.Length > 0);
                var excerpt = sample is null
                    ? Loc.T("—（无成功正文）", "— (no successful answer text)")
                    : (sample.Output.Length > 220 ? sample.Output[..220] + "…" : sample.Output);
                return new[]
                {
                    $"<td><code>{Esc(first.Scenario.Name)}</code></td>",
                    $"<td>{Esc(first.Scenario.Description)}</td>",
                    $"<td class=\"num\">{first.Scenario.Concurrency}</td>",
                    $"<td class=\"num\">{g.Select(x => x.Round).Distinct().Count()}</td>",
                    $"<td class=\"muted\" style=\"max-width:480px;white-space:pre-wrap\">{Esc(excerpt)}</td>",
                };
            });
            casesInner.Append("<p class=\"note-line\">" + Loc.T("每个用例只出现一次，不按轮次重复；指标见“文本场景结果”，下方折叠保留请求级明细。",
                "Each case appears once, not repeated per round; metrics are in “Text Scenario Results”, while request-level details remain folded below.") + "</p>");
            casesInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
                .Append(Table(new[]
                {
                    Loc.T("用例", "Case"), Loc.T("设计目的", "Purpose"), Loc.T("并发", "Concurrency"),
                    Loc.T("轮次", "Rounds"), Loc.T("输出摘要", "Output excerpt"),
                }, caseRows, sortButtons: false))
                .Append("</div>");
        }
        if (all.Count > 0)
        {
            static List<string[]> BuildReqRows(IEnumerable<StressScenarioResult> src)
            {
                var rows = new List<string[]>();
                foreach (var r in src)
                {
                    for (var i = 0; i < r.Results.Count; i++)
                    {
                        var x = r.Results[i];
                        var elapsed = x.Elapsed is null ? "—" : Math.Round(x.Elapsed.Value).ToString();
                        var ttft = x.Ttft is null ? "—" : Math.Round(x.Ttft.Value).ToString();
                        var tokens = (x.CompletionTokens ?? x.Tokens)?.ToString() ?? "—";
                        var state = x.Ok
                            ? "<span class=\"tag ok\">" + Loc.T("成功", "Success") + "</span>"
                            : "<span class=\"tag err\">" + Loc.T("失败", "Failed") + "</span>";
                        var note = x.Ok
                            ? (x.ContentChars == 0 && x.ReasoningChars > 0
                                ? Loc.T("OK（仅返回思考，无正文；思考 token 已计入吞吐）", "OK (reasoning only, no answer text; reasoning tokens included in throughput)")
                                : x.Truncated ? Loc.T("OK（finish_reason=length，输出被截断）", "OK (finish_reason=length, output truncated)") : "OK")
                            : Esc(ApiClient.Truncate(x.Error ?? "", 120));
                        rows.Add(new[]
                        {
                            $"<td>{Esc(r.Scenario.Name)}</td>",
                            $"<td class=\"num\">R{r.Round}</td>",
                            $"<td class=\"num\">#{i + 1}</td>",
                            $"<td class=\"num\">{x.StatusCode?.ToString() ?? (x.Error is null ? "200" : Loc.T("网络", "network"))}</td>",
                            $"<td class=\"num\">{elapsed}</td>",
                            $"<td class=\"num\">{ttft}</td>",
                            $"<td class=\"num\">{tokens}</td>",
                            $"<td>{state}</td>",
                            $"<td class=\"muted\">{note}</td>",
                        });
                    }
                }
                return rows;
            }

            var textReqRows = BuildReqRows(textResults);
            if (textReqRows.Count > 0)
                casesInner.Append("<details class=\"fold\"><summary>" + Loc.F("展开全部 {0} 条文本请求明细", "Show all {0} text request details", textReqRows.Count) + "</summary>")
                    .Append(Table(new[] { Loc.T("用例", "Case"), Loc.T("轮次", "Round"), "#", Loc.T("状态", "Status"), Loc.T("耗时 (ms)", "Elapsed (ms)"), "TTFT (ms)", Loc.T("输出 tokens", "Output tokens"), Loc.T("结果", "Result"), Loc.T("说明", "Note") }, textReqRows, sortButtons: false))
                    .Append("</details>");
            var mmReqRows = BuildReqRows(mmResults);
            if (mmReqRows.Count > 0)
                casesInner.Append("<details class=\"fold\"><summary>" + Loc.F("展开全部 {0} 条多模态识别明细（独立统计）", "Show all {0} multimodal recognition details (separate statistics)", mmReqRows.Count) + "</summary>")
                    .Append(Table(new[] { Loc.T("场景", "Scenario"), Loc.T("轮次", "Round"), "#", Loc.T("状态", "Status"), Loc.T("耗时 (ms)", "Elapsed (ms)"), "TTFT (ms)", Loc.T("输出 tokens", "Output tokens"), Loc.T("结果", "Result"), Loc.T("说明", "Note") }, mmReqRows, sortButtons: false))
                    .Append("</details>");
        }

        // ---------- Appendix: config & method ----------
        var configRows = new List<string[]>
        {
            new[] { Loc.T("被测对象", "Target"), $"<code>{Esc(model)}</code> @ <code>{Esc(baseUrl)}</code>" },
            new[] { Loc.T("模型档位（用于同类 SLO 参考）", "Model tier (for peer SLO reference)"),
                Esc(tierLabel) + (string.IsNullOrWhiteSpace(modelTierLabel) || modelTierLabel == tierLabel ? "" : $" · {Esc(modelTierLabel)}") },
            new[] { Loc.T("协议 / 客户端", "Protocol / Client"), $"{Esc(protocol)} · Token Lens · WPF / .NET 8" },
            new[] { Loc.T("负载", "Load"), Loc.F("并发/容量矩阵 + 代表性用例；{0} 轮 × 每场景 {1} 次，{2} 个场景（文本场景 {3} + 用例 {4}）",
                "Concurrency/capacity matrix + representative cases; {0} rounds × {1} runs per scenario, {2} scenarios (text scenarios {3} + cases {4})",
                rounds, repeat, scenarioCount, textScenarioCount, caseCount) },
            new[] { Loc.T("成功判据", "Success criteria"), Loc.T("有效成功按 HTTP 2xx 且返回有效输出计；HTTP 200 但无任何输出记为有效输出失败",
                "Valid success requires HTTP 2xx with valid output; HTTP 200 with no output is counted as a valid-output failure") },
            new[] { Loc.T("推理模式", "Reasoning mode"), Esc(reasoningText) + Loc.T("；思考强度：", "; effort: ") + Esc(effortText) },
            new[] { Loc.T("最大输出 / 输入规模", "Max output / input scale"), $"{effectiveMaxTokens} tokens · {Esc(inputText)} tokens" },
            new[] { Loc.T("自基线", "Self-baseline"), selfBaseline is null
                ? Loc.T("未采集（可在压测页点「采集基线」）", "Not captured (click “Capture baseline” on the load test page)")
                : Loc.F("{0:yyyy-MM-dd HH:mm}（TTFT P50 {1} ms · 解码 {2} tok/s）",
                    "{0:yyyy-MM-dd HH:mm} (TTFT P50 {1} ms · decode {2} tok/s)",
                    selfBaseline.At, Num(selfBaseline.TtftP50), Num(selfBaseline.OutputTps)) },
            new[] { Loc.T("时间 / 证据等级", "Time / Evidence grade"), $"{stamp} · " + Loc.T("B 本机实测 / C 推算（不含服务端直读）", "B local measurement / C estimated (no direct server-side readings)") },
        };
        var appendix = new StringBuilder("<div class=\"section\" style=\"border:0;box-shadow:none;padding:0;margin:0\">");
        appendix.Append("<h3>" + Loc.T("测试配置", "Test Configuration") + "</h3><table class=\"kv\">");
        foreach (var row in configRows)
            appendix.Append("<tr><td>").Append(row[0]).Append("</td><td>").Append(row[1]).Append("</td></tr>");
        appendix.Append("</table>");
        appendix.Append(Loc.T("""
        <h3>测试方法与口径</h3><ul class="findings">
        <li><b>测试项来源</b>：覆盖并发/容量矩阵与代表性用例，对应客户报告中的 L2 与 L7 层；勾选「测试多模态识别」时追加 L8 图片/视频识别场景。</li>
        <li><b>多模态识别</b>：使用 exe 同目录 samples 文件夹中的固定图片/视频作为输入，每个素材发一条请求，要求模型描述内容、识别文字与图表；TTFT 包含上传与视觉编码耗时，仅用于衡量识别效率。<b>多模态与文本的成功率、TTFT、TPOT、端到端分位数全部独立计算，不合并样本、不互相插值</b>；报告中的“文本场景”只使用文本对话请求。</li>
        <li><b>请求构造</b>：按目标输入 token 数拼接背景材料与任务指令（中文约 1.5 字/token），每条请求独立，避免前缀缓存抬高吞吐。</li>
        <li><b>执行方式</b>：每个场景按设定并发同时发起请求，每路重复 N 次；并发与串行分开统计；同一场景多轮合并出总分布，同时保留轮间对照。</li>
        <li><b>成功判据</b>：接口成功率按 HTTP 2xx 判定（5xx、超时、连接断开为失败）；有效输出成功率另计，HTTP 200 但流为空视为失败，并在错误明细中记录事件数与 finish_reason。</li>
        <li><b>时延口径</b>：TTFT = 首个非空输出 token 时间（含流式思考）；首字（TTFA）= 首个非思考正文 token 时间；TPOT = 首 token 之后的平均每 token 间隔；解码速度 ≈ 1000 ÷ TPOT；包间延迟 = 单条请求内最大相邻包间隔，再取 P99；端到端耗时 = 请求发出到最后一次输出，随输出长度变化，仅作参考。</li>
        <li><b>缓存口径</b>：命中率 = cached_tokens ÷ prompt_tokens，取接口 usage 返回值；用于验证前缀缓存是否生效，不参与文本分位数合并。</li>
        <li><b>思考内容</b>：同时识别 reasoning_content、reasoning、thinking 三种思考流字段。推理模型在小 max_tokens 下可能把预算全部用于思考、没有正文，这类请求仍计入吞吐与 TTFT，但会在请求明细中标注「仅思考，无正文」。</li>
        <li><b>同类 SLO 参考分级</b>：按模型档位对 TTFT、TPOT、解码速度、错误率等指标分别对照同类 SLO，给出绿/黄/红及“通过/预警/未通过”参考结论；这是横向参考，不是合同验收结论。无有效数据或样本不足（P95 &lt; 20、P99 &lt; 100、P99.9 &lt; 1000 个成功样本）的项标为 —，不计入判定。合同另有约定时以合同标准为准。</li>
        <li><b>自基线</b>：同一模型 + 端点的历史结果用于回归对比，变化幅度小于 5% 视为持平；不用于 SLO 分级或通过/不通过判定。</li>
        <li><b>推理模式</b>：测试默认关闭推理，以观察模型直接作答的真实返回；DeepSeek / Kimi / Qwen 通过 thinking.type 或 enable_thinking 关闭。GLM-5.3 系列、Kimi K3 系列与 OpenAI 推理系列无法真正关闭思考，会按官方最低强度发送，并在报告中标注为「强制思考（无法关闭）」。开启或关不掉思考时，输出上限自动抬高（GLM / OpenAI 推理系列 ≥4096，Kimi K3 ≥16000）；自基线按推理状态分开保存。</li>
        <li><b>端到端时延</b>：随输出长度变化，报告保留 P50–P99.9 供纵向观察，但不作为跨模型 SLO 判级依据。</li>
        <li><b>证据等级</b>：本报告为 B 本机实测与 C 推算结果，未包含服务端直读指标；token 统计以接口 usage 为准，缺失时标注。</li>
        </ul>
        """, """
        <h3>Test Methodology &amp; Definitions</h3><ul class="findings">
        <li><b>Test item source</b>: covers the concurrency/capacity matrix and representative cases, corresponding to L2 and L7 layers in customer reports; when “Test multimodal recognition” is checked, L8 image/video recognition scenarios are added.</li>
        <li><b>Multimodal recognition</b>: uses the fixed images/videos in the samples folder next to the exe as inputs, sending one request per asset and asking the model to describe the content and recognize text and charts; TTFT includes upload and vision encoding time and only measures recognition efficiency. <b>Success rate, TTFT, TPOT, and end-to-end percentiles for multimodal and text are computed completely independently—samples are never merged or interpolated</b>; the “Text Scenarios” section only uses text chat requests.</li>
        <li><b>Request construction</b>: concatenates background material and task instructions to the target input token count (about 1.5 Chinese characters per token); each request is independent to avoid prefix caching inflating throughput.</li>
        <li><b>Execution</b>: each scenario fires requests concurrently at the configured concurrency, each worker repeats N times; concurrent and serial results are reported separately; rounds of the same scenario are pooled for the overall distribution while keeping round-to-round comparison.</li>
        <li><b>Success criteria</b>: API success is judged by HTTP 2xx (5xx, timeout, or connection reset are failures); valid-output success is counted separately—HTTP 200 with an empty stream counts as failure, and event count and finish_reason are recorded in error details.</li>
        <li><b>Latency definitions</b>: TTFT = time to first non-empty output token (including streamed reasoning); TTFA = time to first non-reasoning answer token; TPOT = average inter-token interval after the first token; decode speed ≈ 1000 ÷ TPOT; inter-chunk latency = maximum adjacent chunk gap within a single request, then P99; end-to-end time = from request sent to last output, varies with output length and is for reference only.</li>
        <li><b>Cache definitions</b>: hit rate = cached_tokens ÷ prompt_tokens, taken from API usage; used to verify whether prefix caching works and never merged into text percentiles.</li>
        <li><b>Reasoning content</b>: recognizes all three stream fields reasoning_content, reasoning, and thinking. Reasoning models with a small max_tokens may spend the whole budget on reasoning with no answer text; such requests still count toward throughput and TTFT but are marked “reasoning only, no answer text” in request details.</li>
        <li><b>Peer SLO reference grading</b>: metrics such as TTFT, TPOT, decode speed, and error rate are compared against the peer SLO for the model tier, producing green/yellow/red grades and a reference verdict (pass / warning / fail). This is a horizontal reference, not a contractual acceptance result. Items with no valid data or insufficient samples (P95 &lt; 20, P99 &lt; 100, P99.9 &lt; 1000 successful samples) are marked — and excluded from grading. When a contract defines other targets, the contract prevails.</li>
        <li><b>Self-baseline</b>: historical results for the same model + endpoint are used for regression comparison; changes under 5% are treated as flat and are not used for SLO grading or pass/fail judgments.</li>
        <li><b>Reasoning mode</b>: reasoning is off by default to observe the model's direct answers; DeepSeek / Kimi / Qwen are disabled via thinking.type or enable_thinking. GLM-5.3 series, Kimi K3 series, and OpenAI reasoning series cannot truly disable reasoning; they are sent at the vendor's minimum effort and marked “Forced reasoning (cannot be disabled)” in the report. When reasoning is on or cannot be disabled, the output limit is raised automatically (GLM / OpenAI reasoning series ≥4096, Kimi K3 ≥16000); self-baselines are saved separately by reasoning state.</li>
        <li><b>End-to-end latency</b>: varies with output length; the report keeps P50–P99.9 for longitudinal observation but does not use it for cross-model SLO grading.</li>
        <li><b>Evidence grade</b>: this report contains B local measurements and C estimates, with no direct server-side readings; token counts follow API usage and are marked when missing.</li>
        </ul>
        """));
        appendix.Append("</div>");

        // ---------- Assemble in final, coherent order ----------
        static string ZhNo(int n) => n switch
        {
            1 => "一", 2 => "二", 3 => "三", 4 => "四", 5 => "五",
            6 => "六", 7 => "七", 8 => "八", 9 => "九", 10 => "十",
            _ => n.ToString(),
        };
        var secNo = 0;
        string NextTitle(string zh, string en)
        {
            secNo++;
            return Loc.IsEnglish ? $"{secNo}. {en}" : $"{ZhNo(secNo)}、{zh}";
        }
        static string Section(string title, string inner)
            => $"<div class=\"section\"><h2>{Esc(title)}</h2>{inner}</div>";

        var body = new StringBuilder();
        body.Append(hero).Append(topCards).Append(readingNote);
        body.Append(Section(NextTitle("结论与关键风险", "Conclusion & Key Risks"), riskInner.ToString()));
        body.Append(Section(NextTitle("测试范围与口径摘要", "Scope & Summary"), scopeInner.ToString()));
        body.Append(Section(NextTitle("文本场景结果", "Text Scenario Results"), scenarioInner.ToString()));
        if (concurrencyInner.Length > 0)
            body.Append(Section(NextTitle("并发 / 容量与缓存", "Concurrency / Capacity & Cache"), concurrencyInner.ToString()));
        if (mmInner.Length > 0)
            body.Append(Section(NextTitle("多模态识别（独立统计）", "Multimodal Recognition (separate statistics)"), mmInner.ToString()));
        if (evidenceInner.Length > 0)
            body.Append(Section(NextTitle("时延分布与轮间稳定性", "Latency Distribution & Round Stability"), evidenceInner.ToString()));
        body.Append(Section(NextTitle("历史自基线对照", "Historical Self-Baseline Comparison"), baselineInner.ToString()));
        body.Append(Section(NextTitle("错误与状态分布", "Status & Error Distribution"), statusInner.ToString()));
        if (casesInner.Length > 0)
            body.Append(Section(NextTitle("代表性用例", "Representative Cases"), casesInner.ToString()));
        body.Append("<details class=\"fold\"><summary>" + Loc.T("附录：测试配置、方法与口径", "Appendix: Test Configuration, Methodology & Definitions") + "</summary>" + appendix + "</details>");
        return Page(Loc.T("大模型 API 深度性能测试报告", "LLM API Deep Stress Test Report") + $" · {baseUrl} · {model} · {stamp}", body.ToString(), stamp);
    }


    private static string ModeText(string mode) => mode switch
    {
        "自动阶梯" => Loc.T("自动阶梯", "Auto ladder"),
        "固定并发" => Loc.T("固定并发", "Fixed concurrency"),
        "固定速率" => Loc.T("固定速率", "Fixed rate"),
        "突发/爬升" => Loc.T("突发/爬升", "Burst ramp"),
        "混合负载" => Loc.T("混合负载", "Mixed load"),
        _ => mode,
    };

    // ------------------------------------------------------------------ 文生图 / 文生视频对比报告
    // ------------------------------------------------------------------ 并发测试
    private static string LoadModeLabel(LoadMode mode) => mode switch
    {
        LoadMode.Rate => Loc.T("固定速率（开环）", "Fixed rate (open loop)"),
        LoadMode.Ladder => Loc.T("自动阶梯", "Auto ladder"),
        LoadMode.Burst => Loc.T("突发/爬升", "Burst ramp"),
        LoadMode.Mixed => Loc.T("混合负载", "Mixed load"),
        _ => Loc.T("固定并发（闭环）", "Fixed concurrency (closed loop)"),
    };

    private static List<(string Key, string Value)> LoadConfigPairs(LoadOptions options,
        int maxTokens, string profileName, string reasoningLabel)
    {
        var pairs = new List<(string, string)> { (Loc.T("压测模式", "Load mode"), LoadModeLabel(options.Mode)) };
        if (options.Mode == LoadMode.Fixed)
        {
            pairs.Add((Loc.T("压测并发", "Load concurrency"), Loc.F("{0} 路（同时对同一个模型发起）", "{0} workers (fired simultaneously at the same model)", options.Concurrency)));
            pairs.Add((Loc.T("轮次", "Rounds"), Loc.F("每路 {0} 次，每模型共 {1} 个请求", "{0} times per worker, {1} requests per model", options.Rounds, options.Concurrency * options.Rounds)));
        }
        else if (options.Mode == LoadMode.Ladder)
        {
            pairs.Add((Loc.T("阶梯", "Ladder"), Loc.F("1→2→4…→{0}；每档 {1} 轮", "1→2→4…→{0}; {1} rounds per level", options.Concurrency, options.Rounds)));
            pairs.Add((Loc.T("自动停止", "Auto stop"), options.AutoStop
                ? Loc.T("成功率 <95%、限流 ≥5% 或 TTFT P95 超稳定基线 5 倍", "Success rate <95%, throttling ≥5%, or TTFT P95 over 5× the stable baseline")
                : Loc.T("已关闭（强制跑满所选阶梯）", "Off (runs the full selected ladder)")));
        }
        else if (options.Mode == LoadMode.Burst)
        {
            var target = options.BurstTargetRate > 0 ? options.BurstTargetRate : options.Rate;
            pairs.Add((Loc.T("目标速率", "Target rate"), Loc.F("{0:0.##} req/s", "{0:0.##} req/s", target)));
            pairs.Add((Loc.T("爬升 / 保持", "Ramp / Hold"), Loc.F("{0:0.#} s / {1:0.#} s", "{0:0.#} s / {1:0.#} s", options.BurstRampSeconds, options.BurstHoldSeconds)));
            pairs.Add((Loc.T("最大在途", "Max in-flight"), options.Concurrency.ToString()));
        }
        else if (options.Mode == LoadMode.Mixed)
        {
            pairs.Add((Loc.T("请求速率", "Request rate"), Loc.F("{0:0.##} req/s（泊松到达）", "{0:0.##} req/s (Poisson arrivals)", options.Rate)));
            pairs.Add((Loc.T("最大在途", "Max in-flight"), options.Concurrency.ToString()));
            pairs.Add((Loc.T("总请求数", "Total requests"), options.TotalRequests.ToString()));
            var mix = options.MixClasses is { Count: > 0 }
                ? string.Join(" / ", options.MixClasses.Select(c => $"{c.Name} {c.Weight * 100:F0}%"))
                : Loc.T("内置 50% 短对话 / 50% 标准负载", "Built-in 50% short chat / 50% standard load");
            pairs.Add((Loc.T("负载构成", "Load mix"), mix));
        }
        else
        {
            pairs.Add((Loc.T("请求速率", "Request rate"), Loc.F("{0:0.##} req/s（泊松到达）", "{0:0.##} req/s (Poisson arrivals)", options.Rate)));
            pairs.Add((Loc.T("最大在途", "Max in-flight"), options.Concurrency.ToString()));
            pairs.Add((Loc.T("总请求数", "Total requests"), options.TotalRequests.ToString()));
        }
        pairs.Add((Loc.T("随机 nonce", "Random nonce"), options.RandomizePrompt
            ? Loc.T("是（每条请求加随机前缀，避开前缀缓存）", "Yes (random prefix per request to bypass prefix cache)")
            : Loc.T("否", "No")));
        pairs.Add((Loc.T("测试负载", "Test workload"), profileName));
        pairs.Add((Loc.T("推理口径", "Reasoning basis"), reasoningLabel.Length > 0 ? reasoningLabel : Loc.T("按模型默认", "Model default")));
        pairs.Add((Loc.T("最大输出", "Max output"), $"{maxTokens} tokens"));
        return pairs;
    }

    private static string LoadConfigMarkdown(LoadOptions options, int maxTokens,
        string profileName, string reasoningLabel)
        => string.Concat(LoadConfigPairs(options, maxTokens, profileName, reasoningLabel)
            .Select(p => $"| {p.Key} | {p.Value} |{Environment.NewLine}"));

    private static string LoadConfigHtml(LoadOptions options, int maxTokens,
        string profileName, string reasoningLabel)
        => string.Concat(LoadConfigPairs(options, maxTokens, profileName, reasoningLabel)
            .Select(p => $"<tr><th>{Esc(p.Key)}</th><td>{Esc(p.Value)}</td></tr>"));

    private sealed record LoadInsight(
        string Model, LevelResult First, LevelResult Peak, LevelResult? Saturation,
        LevelResult? GoodPeak, LevelResult? Recommended,
        double? TpotDeltaPct, double? TpsDeltaPct, double OutputGrowth, string StopText);

    /// <summary>按模型串联各档数据：找饱和点、有效吞吐拐点，并判断瓶颈在排队还是解码。</summary>
    private static List<LoadInsight> AnalyzeLoad(IReadOnlyList<LevelResult> results, string stopReason, int sloMs)
    {
        var insights = new List<LoadInsight>();
        foreach (var group in results.GroupBy(r => r.Model))
        {
            var rows = group.OrderBy(r => r.Concurrency).ThenBy(r => r.Rate ?? 0).ToList();
            if (rows.Count == 0) continue;
            var first = rows[0];
            var peak = rows[^1];
            var sat = rows.FirstOrDefault(r => r.Success > 0 &&
                (r.GoodRate < 95 || (r.TtftP50 is double p50 && p50 > sloMs)));
            var goodPeak = rows.OrderByDescending(r => r.GoodQps).First();
            var recommended = rows.Where(r => r.SuccessRate >= 99 && r.GoodRate >= 95)
                .OrderByDescending(r => r.Concurrency).FirstOrDefault();
            double? tpotPct = first.TpotP50 is double a && a > 0 && peak.TpotP50 is double b
                ? (b - a) * 100.0 / a : null;
            double? tpsPct = first.TpsP50 is double ta && ta > 0 && peak.TpsP50 is double tb
                ? (tb - ta) * 100.0 / ta : null;
            var growth = first.OutputTps > 0 ? peak.OutputTps / first.OutputTps : 0;
            var stop = stopReason.Split('；', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(s => s.Contains(group.Key, StringComparison.OrdinalIgnoreCase)) ?? "";
            insights.Add(new LoadInsight(group.Key, first, peak, sat, goodPeak, recommended,
                tpotPct, tpsPct, growth, stop));
        }
        return insights;
    }

    private static string LevelLabel(LevelResult r)
        => r.Rate is double rate ? Loc.F("{0:0.##} req/s", "{0:0.##} req/s", rate) : Loc.F("{0} 并发", "{0} concurrency", r.Concurrency);

    private static double LoadSuccessQps(LevelResult r)
        => r.WallMs > 0 ? r.Success * 1000.0 / r.WallMs : 0;

    private static string LoadVerdictSummary(LoadInsight insight, int sloMs)
    {
        if (insight.Saturation is not { } sat)
            return Loc.F("{0}：在最高 {1} 内未出现明显饱和。", "{0}: No obvious saturation within the highest {1}.",
                insight.Model, LevelLabel(insight.Peak));
        var peakMetric = ConcurrencyService.DisplayP95(insight.Peak) is double p95
            ? Loc.F("P95 首 Token {0}", "TTFT P95 {0}", Num(p95))
            : Loc.F("首 Token P50 {0}（样本不足，未出 P95）", "TTFT P50 {0} (insufficient samples, no P95)", Num(insight.Peak.TtftP50));
        return Loc.F("{0}：{1} 起有效吞吐跌破 95%，首 Token 已超 SLO（{2} ms）；最高档 {3}，首档 P50 为 {4}。",
            "{0}: Goodput falls below 95% starting at {1}, and TTFT exceeds SLO ({2} ms); at the highest level, {3}; first level P50 is {4}.",
            insight.Model, LevelLabel(sat), sloMs, peakMetric, Num(insight.First.TtftP50));
    }

    private static string LoadAttribution(LoadInsight insight)
    {
        var tpot = insight.TpotDeltaPct;
        var tps = insight.TpsDeltaPct;
        var decode = tpot is <= 20 && tps is < 0
            ? Loc.F("解码侧稳定：TPOT {0}→{1} ms，聚合输出增长 {2:F1} 倍，但单请求速率下降 {3:F0}% —— 瓶颈是排队导致首 Token 变慢，不是解码算力退化。",
                "Decode side is stable: TPOT {0}→{1} ms and aggregate output grew {2:F1}×, but per-request speed fell {3:F0}% — the bottleneck is queuing that slows TTFT, not decode compute degradation.",
                ShowNum(insight.First.TpotP50), ShowNum(insight.Peak.TpotP50), insight.OutputGrowth, Math.Abs(tps!.Value))
            : tpot is > 50
                ? Loc.F("TPOT 上升 {0:F0}%，解码侧明显退化；继续加压会同时恶化首字与出字。",
                    "TPOT rose {0:F0}%, indicating clear decode-side degradation; more pressure will worsen both TTFA and token output.", tpot)
                : tpot is double p
                    ? Loc.F("TPOT 上升 {0:F0}%（批处理变大的常见副作用），但聚合输出仍增长 {1:F1} 倍，主要瓶颈仍是排队。",
                        "TPOT rose {0:F0}% (a common side effect of larger batches), but aggregate output still grew {1:F1}×; the main bottleneck remains queuing.", p, insight.OutputGrowth)
                    : Loc.T("样本不足以判断解码侧是否退化。", "Insufficient samples to judge whether decode-side degradation occurred.");
        var plateau = insight.GoodPeak is { } gp && insight.Peak.Concurrency > 0 && gp.Concurrency < insight.Peak.Concurrency
            ? Loc.F("有效 QPS 在 {0} 附近见顶（{1:F2} req/s），之后加并发只推高延迟。",
                "Goodput QPS peaks around {0} ({1:F2} req/s); adding concurrency beyond that only raises latency.", LevelLabel(gp), gp.GoodQps)
            : "";
        var stop = insight.StopText.Length > 0 ? Loc.F("阶梯在 {0}。", "Ladder stopped at {0}.", insight.StopText) : "";
        return decode + (plateau.Length > 0 ? " " + plateau : "") + (stop.Length > 0 ? " " + stop : "");
    }

    public static string ConcurrencyMarkdown(string baseUrl, string protocol,
        LoadOptions options, int maxTokens, string profileName, string reasoningLabel,
        DateTime time, IReadOnlyList<LevelResult> results, string stopReason = "")
    {
        var sb = new StringBuilder();
        var modelCount = results.Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var insights = AnalyzeLoad(results, stopReason, options.TtftSloMs);
        sb.AppendLine("# " + Loc.T("大模型 API 并发测试报告", "LLM API Concurrency Test Report")).AppendLine();
        sb.AppendLine(Loc.F("**Base URL**：`{0}`　|　**协议**：{1}　|　**时间**：{2:yyyy-MM-dd HH:mm:ss}",
            "**Base URL**: `{0}` | **Protocol**: {1} | **Time**: {2:yyyy-MM-dd HH:mm:ss}", baseUrl, protocol, time));
        sb.AppendLine();
        sb.AppendLine(Loc.F("**模型**：{0} 个　|　**档位**：{1} 个　|　**有效吞吐 SLO**：TTFT ≤ {2} ms",
            "**Models**: {0} | **Levels**: {1} | **Goodput SLO**: TTFT ≤ {2} ms", modelCount, results.Count, options.TtftSloMs));
        sb.AppendLine();

        sb.AppendLine("## " + Loc.T("一、结论与可用档位", "1. Conclusion & Usable Levels")).AppendLine();
        sb.AppendLine(Loc.T(
            "按模型分别判断，不跨模型、不跨档位合并。建议可用档 = 成功率 ≥99% 且有效吞吐率 ≥95% 的最高档；峰值有效吞吐档 = 有效 QPS 最高的档位；首个饱和/超 SLO 档 = 首次出现有效吞吐率 <95% 或 TTFT P50 超过 SLO 的档位。",
            "Evaluated per model; never combined across models or levels. Recommended usable level = highest level with success rate ≥99% and goodput rate ≥95%; peak goodput level = level with the highest good QPS; first saturation/over-SLO level = first level where goodput rate <95% or TTFT P50 exceeds the SLO.")).AppendLine();
        sb.AppendLine();
        sb.AppendLine(Loc.T("| 模型 | 建议可用档 | 峰值有效吞吐档 | 首个饱和/超 SLO 档 | 最高压测档 |",
            "| Model | Recommended Usable Level | Peak Goodput Level | First Saturation / Over-SLO Level | Highest Tested Level |"));
        sb.AppendLine("| --- | --- | --- | --- | --- |");
        foreach (var x in insights)
        {
            var recommended = x.Recommended is { } rec
                ? $"{LevelLabel(rec)}（{Loc.T("有效", "good")} {rec.GoodQps:F2} QPS）"
                : Loc.T("无（成功率或有效吞吐未达标）", "None (success rate or goodput below threshold)");
            var peakGood = x.GoodPeak is { } goodPeak
                ? $"{LevelLabel(goodPeak)}（{Loc.T("有效", "good")} {goodPeak.GoodQps:F2} QPS）"
                : "—";
            var sat = x.Saturation is { } s ? LevelLabel(s) : Loc.T("未出现", "Not observed");
            sb.AppendLine($"| {x.Model} | {recommended} | {peakGood} | {sat} | {LevelLabel(x.Peak)} |");
        }
        sb.AppendLine();
        foreach (var x in insights)
            sb.AppendLine($"- **{x.Model}**：{LoadVerdictSummary(x, options.TtftSloMs)} {LoadAttribution(x)}");
        sb.AppendLine();
        if (stopReason.Length > 0)
            sb.AppendLine(Loc.F("> 阶梯提前停止：{0}", "> Ladder stopped early: {0}", stopReason)).AppendLine();

        sb.AppendLine("## " + Loc.T("二、分模型 / 分档位结果", "2. Results by Model & Level")).AppendLine();
        sb.AppendLine(Loc.T("> 成功率 = 成功 ÷ 发送；成功 QPS = 成功请求 ÷ 该档墙钟；RPM / TPM 与有效 QPS 均按成功请求或有效样本统计。TTFT P95 需 ≥20、P99 需 ≥100 个成功样本，不足显示为 —。",
            "> Success rate = success ÷ sent; success QPS = successful requests ÷ wall clock of that level; RPM / TPM and good QPS use successful requests or valid samples only. TTFT P95 requires ≥20 and P99 requires ≥100 successful samples; otherwise shown as —.")).AppendLine();
        sb.AppendLine();
        sb.AppendLine(Loc.T(
            "| 模型 | 模式 | 档位 | 请求/成功 | 成功率 | 成功 QPS | 成功 RPM | TPM(计费) | 输出 tok/s | TTFT P50 | TTFT P95 | 有效 QPS | 429 |",
            "| Model | Mode | Level | Requests/Success | Success Rate | Success QPS | Success RPM | TPM (billed) | Output tok/s | TTFT P50 | TTFT P95 | Good QPS | 429 |"));
        sb.AppendLine("| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var r in results)
        {
            sb.AppendLine($"| {r.Model} | {ModeText(r.Mode)} | {LevelLabel(r)} | {r.Planned}/{r.Success} | {r.SuccessRate:F1}% | " +
                          $"{LoadSuccessQps(r):F2} | {r.SuccessRpm:F0} | {Num(r.Tpm)} | {r.OutputTps:F1} | " +
                          $"{Num(r.TtftP50)} | {Num(ConcurrencyService.DisplayP95(r))} | {r.GoodQps:F2} | {r.Throttled} |");
        }
        sb.AppendLine();
        sb.AppendLine("### " + Loc.T("完整指标（补充）", "Full Metrics (Additional)")).AppendLine();
        sb.AppendLine(Loc.T(
            "| 模型 | 档位 | TTFT P50 | TTFT P90 | TTFT P99 | TPOT P50 | 输出 TPM | 单请求 tok/s P50 | TPS P95 | TPS P99 | 平均在途 | 时长 P50 | 时长 P90 | 时长 P99 |",
            "| Model | Level | TTFT P50 | TTFT P90 | TTFT P99 | TPOT P50 | Output TPM | Per-request tok/s P50 | TPS P95 | TPS P99 | Avg in-flight | Duration P50 | Duration P90 | Duration P99 |"));
        sb.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var r in results)
        {
            sb.AppendLine($"| {r.Model} | {LevelLabel(r)} | {Num(r.TtftP50)} | {Num(r.TtftP90)} | {Num(ConcurrencyService.DisplayP99(r))} | " +
                          $"{Num(r.TpotP50)} | {Num(r.OutputTpm)} | {ShowNum(r.TpsP50)} | {Num(r.TpsP95)} | {Num(r.TpsP99)} | " +
                          $"{r.AvgInflight:F2} | {Num(r.DurationP50)} | {Num(r.DurationP90)} | {Num(r.DurationP99)} |");
        }
        sb.AppendLine();

        if (results.Any(r => r.ErrorSummary.Length > 0))
        {
            sb.AppendLine("## " + Loc.T("三、失败分布", "3. Failure Distribution")).AppendLine();
            foreach (var r in results.Where(r => r.ErrorSummary.Length > 0))
                sb.AppendLine($"- **{r.Model}**（{ModeText(r.Mode)} {LevelLabel(r)}）：{r.ErrorSummary}");
            sb.AppendLine();
        }

        sb.AppendLine("## " + Loc.T("附录：测试配置与口径", "Appendix: Test Configuration & Definitions")).AppendLine();
        sb.AppendLine($"| {Loc.T("配置", "Setting")} | {Loc.T("说明", "Description")} |");
        sb.AppendLine("| --- | --- |");
        sb.AppendLine(LoadConfigMarkdown(options, maxTokens, profileName, reasoningLabel));
        sb.AppendLine();
        sb.AppendLine(Loc.T("> 口径：各档串行执行；每档的 QPS / RPM / TPM 只基于该档自身的成功请求与墙钟计算，不把不同档位或不同模型相加成“综合容量”。",
            "> Definitions: levels run serially; each level's QPS / RPM / TPM use only that level's successful requests and wall clock; values are never summed across levels or models into an “overall capacity”."));
        sb.AppendLine(Loc.T("> 峰值为 60 秒滑动窗口（不足 60 秒按实际窗口折算）；有效吞吐仅用于容量参考，不输出总评分或通过/不通过。",
            "> Peaks use a 60-second sliding window (scaled to the actual window if shorter than 60 seconds); goodput is a capacity reference only, with no composite score or pass/fail verdict."));
        sb.AppendLine(Loc.T("> TTFT 是第一个非空输出 token（思考流式返回时含思考），不是第一条可见正文。",
            "> TTFT is the first non-empty output token (including streamed reasoning), not the first visible answer text."));
        return sb.ToString();
    }

    public static string ConcurrencyHtml(string baseUrl, string protocol,
        LoadOptions options, int maxTokens, string profileName, string reasoningLabel,
        DateTime time, IReadOnlyList<LevelResult> results, string stopReason = "")
    {
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var modelCount = results.Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var wall = results.Sum(r => r.WallMs) / 1000.0;
        var insights = AnalyzeLoad(results, stopReason, options.TtftSloMs);
        var windowNote = wall > 0 && wall < 60
            ? Loc.T("本次各档合计不足 60 秒，Peak 为按实际窗口折算的值", "All levels total under 60 seconds; peak values are prorated to the actual window")
            : Loc.T("Peak 为 60 秒滑动窗口最大值", "Peak is the maximum 60-second sliding window");

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>{Loc.T("大模型 API 并发测试报告", "LLM API Concurrency Test Report")}</h1>
        <div class="sub"><b>{Loc.T("Base URL：", "Base URL: ")}{Esc(baseUrl)}</b> · {Esc(LoadModeLabel(options.Mode))} · {Loc.T("按模型 / 档位分别统计 · 成功量与发送量分开 · 不跨档位汇总", "Reported per model / level · success vs sent separated · no cross-level aggregation")}</div>
        <div class="meta"><span>{Loc.F("生成时间 {0}", "Generated {0}", stamp)}</span><span>{Loc.F("协议 {0}", "Protocol {0}", Esc(protocol))}</span>
        <span>{Loc.F("{0} 个模型", "{0} models", modelCount)}</span><span>{Loc.F("{0} 个档位", "{0} levels", results.Count)}</span><span>{Loc.F("有效吞吐 SLO：TTFT ≤ {0} ms", "Goodput SLO: TTFT ≤ {0} ms", options.TtftSloMs)}</span></div></div>
        """;

        var conclusionRows = insights.Select(x =>
        {
            var recommended = x.Recommended is { } rec
                ? $"{Esc(LevelLabel(rec))}<div class=\"muted\">{Loc.F("有效 {0:F2} QPS", "good {0:F2} QPS", rec.GoodQps)}</div>"
                : "<span class=\"tag warn\">" + Loc.T("无", "None") + "</span><div class=\"muted\">" + Loc.T("成功率 ≥99%、有效吞吐 ≥95% 无达标档", "No level meets success ≥99% and goodput ≥95%") + "</div>";
            var peakGood = x.GoodPeak is { } goodPeak
                ? $"{Esc(LevelLabel(goodPeak))}<div class=\"muted\">{goodPeak.GoodQps:F2} QPS</div>"
                : "—";
            var sat = x.Saturation is { } s
                ? $"<span class=\"tag err\">{Esc(LevelLabel(s))}</span>"
                : $"<span class=\"tag ok\">{Loc.T("未出现", "Not observed")}</span>";
            return new[]
            {
                $"<td title=\"{Esc(x.Model)}\"><span class=\"model-cell\">{Esc(ShortModel(x.Model))}</span></td>",
                $"<td>{recommended}</td>",
                $"<td>{peakGood}</td>",
                $"<td>{sat}</td>",
                $"<td>{Esc(LevelLabel(x.Peak))}</td>",
            };
        }).ToList();
        var conclusionInner = new StringBuilder();
        conclusionInner.Append("<p class=\"note-line\">" + Loc.T(
            "按模型分别判断，不跨模型、不跨档位合并：建议可用档 = 成功率 ≥99% 且有效吞吐率 ≥95% 的最高档；峰值有效吞吐档 = 有效 QPS 最高的档位；首个饱和/超 SLO 档 = 首次有效吞吐率 &lt;95% 或 TTFT P50 超过 SLO 的档位。",
            "Evaluated per model, never combined across models or levels: recommended usable level = highest level with success rate ≥99% and goodput rate ≥95%; peak goodput level = highest good QPS; first saturation/over-SLO level = first level with goodput rate &lt;95% or TTFT P50 over SLO.") + "</p>");
        conclusionInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
            .Append(Table(new[]
            {
                Loc.T("模型", "Model"), Loc.T("建议可用档", "Recommended usable level"),
                Loc.T("峰值有效吞吐档", "Peak goodput level"), Loc.T("首个饱和/超 SLO 档", "First saturation / over-SLO level"),
                Loc.T("最高压测档", "Highest tested level"),
            }, conclusionRows, extraClass: "load-table", sortButtons: false))
            .Append("</div>");
        if (insights.Count > 0)
        {
            conclusionInner.Append("<ul class=\"notes\">");
            foreach (var x in insights)
                conclusionInner.Append($"<li><b>{Esc(ShortModel(x.Model))}</b>：{Esc(LoadVerdictSummary(x, options.TtftSloMs))} {Esc(LoadAttribution(x))}</li>");
            conclusionInner.Append("</ul>");
        }
        if (stopReason.Length > 0)
            conclusionInner.Append("<p class=\"note-line\"><b>" + Loc.T("阶梯提前停止：", "Ladder stopped early: ") + "</b>" + Esc(stopReason) + "</p>");

        var mainRows = results.Select(r => new[]
        {
            $"<td title=\"{Esc(r.Model)}\"><span class=\"model-cell\">{Esc(ShortModel(r.Model))}</span></td>",
            $"<td>{Esc(ModeText(r.Mode))}</td>",
            $"<td class=\"num\">{Esc(LevelLabel(r))}</td>",
            $"<td class=\"num\">{r.Planned}/{r.Success}</td>",
            $"<td class=\"num\">{r.SuccessRate:F1}%</td>",
            $"<td class=\"num\">{LoadSuccessQps(r):F2}</td>",
            $"<td class=\"num\">{r.SuccessRpm:F0}</td>",
            $"<td class=\"num\">{Num(r.Tpm)}</td>",
            $"<td class=\"num\">{r.OutputTps:F1}</td>",
            $"<td class=\"num\">{Num(r.TtftP50)}</td>",
            $"<td class=\"num\">{Num(ConcurrencyService.DisplayP95(r))}</td>",
            $"<td class=\"num\">{r.GoodQps:F2}</td>",
            $"<td class=\"num\">{(r.Throttled > 0 ? $"<span class=\"tag err\">{r.Throttled}</span>" : "0")}</td>",
        });
        var detailRows = results.Select(r => new[]
        {
            $"<td title=\"{Esc(r.Model)}\"><span class=\"model-cell\">{Esc(ShortModel(r.Model))}</span></td>",
            $"<td class=\"num\">{Esc(LevelLabel(r))}</td>",
            $"<td class=\"num\">{Num(r.TtftP50)}</td>",
            $"<td class=\"num\">{Num(r.TtftP90)}</td>",
            $"<td class=\"num\">{Num(ConcurrencyService.DisplayP99(r))}</td>",
            $"<td class=\"num\">{Num(r.TpotP50)}</td>",
            $"<td class=\"num\">{Num(r.OutputTpm)}</td>",
            $"<td class=\"num\">{ShowNum(r.TpsP50)}</td>",
            $"<td class=\"num\">{Num(r.TpsP95)}</td>",
            $"<td class=\"num\">{Num(r.TpsP99)}</td>",
            $"<td class=\"num\">{r.AvgInflight:F2}</td>",
            $"<td class=\"num\">{Num(r.DurationP50)}</td>",
            $"<td class=\"num\">{Num(r.DurationP90)}</td>",
            $"<td class=\"num\">{Num(r.DurationP99)}</td>",
        });
        var resultsInner = new StringBuilder();
        resultsInner.Append("<p class=\"note-line\">" + Loc.T(
            "成功率 = 成功 ÷ 发送；成功 QPS = 成功请求 ÷ 该档墙钟；成功 RPM / TPM 与有效 QPS 均按成功请求或有效样本统计。所有指标都不跨档位、不跨模型相加成“综合容量”。TTFT P95 需 ≥20、P99 需 ≥100 个成功样本，不足显示为 —。",
            "Success rate = success ÷ sent; success QPS = successful requests ÷ wall clock of that level; success RPM / TPM and good QPS use successful requests or valid samples only. Values are never summed across levels or models into an “overall capacity”. TTFT P95 requires ≥20 and P99 requires ≥100 successful samples; otherwise shown as —.") + "</p>");
        resultsInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
            .Append(Table(new[]
            {
                Loc.T("模型", "Model"), Loc.T("模式", "Mode"), Loc.T("档位", "Level"), Loc.T("请求/成功", "Requests/Success"),
                Loc.T("成功率", "Success rate"), Loc.T("成功 QPS", "Success QPS"), Loc.T("成功 RPM", "Success RPM"),
                Loc.T("TPM（计费）", "TPM (billed)"), Loc.T("输出 tok/s", "Output tok/s"), Loc.T("TTFT P50", "TTFT P50"),
                Loc.T("TTFT P95", "TTFT P95"), Loc.T("有效 QPS", "Good QPS"), "429",
            }, mainRows, extraClass: "load-table", sortButtons: false))
            .Append("</div>");
        resultsInner.Append("<details class=\"fold\"><summary>" + Loc.T("查看完整指标（补充列）", "View full metrics (additional columns)") + "</summary>");
        resultsInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
            .Append(Table(new[]
            {
                Loc.T("模型", "Model"), Loc.T("档位", "Level"), "TTFT P50", "TTFT P90", "TTFT P99", "TPOT P50",
                Loc.T("输出 TPM", "Output TPM"), Loc.T("单请求 tok/s P50", "Per-request tok/s P50"), "TPS P95", "TPS P99",
                Loc.T("平均在途", "Avg in-flight"), Loc.T("时长 P50", "Duration P50"), Loc.T("时长 P90", "Duration P90"), Loc.T("时长 P99", "Duration P99"),
            }, detailRows, extraClass: "load-table", sortButtons: false))
            .Append("</div>");
        resultsInner.Append("<p class=\"note-line\">" + Esc(windowNote) + "</p></details>");

        var errors = results.Where(r => r.ErrorSummary.Length > 0).ToList();
        var failureInner = new StringBuilder();
        if (errors.Count > 0)
        {
            failureInner.Append("<ul class=\"risks\">");
            foreach (var r in errors)
                failureInner.Append($"<li class=\"red\"><b>{Esc(ShortModel(r.Model))}</b>（{Esc(ModeText(r.Mode))} · {Esc(LevelLabel(r))}）：{Esc(r.ErrorSummary)}</li>");
            failureInner.Append("</ul>");
        }

        var configInner = new StringBuilder();
        configInner.Append("<div class=\"section\" style=\"border:0;box-shadow:none;padding:0;margin:0\">");
        configInner.Append("<h3>" + Loc.T("测试配置", "Test Configuration") + "</h3><table class=\"kv\">")
            .Append(LoadConfigHtml(options, maxTokens, profileName, reasoningLabel)).Append("</table>");
        configInner.Append("<h3>" + Loc.T("指标口径", "Metric Definitions") + "</h3><ul class=\"findings\">");
        configInner.Append("<li>" + Loc.T("各档串行执行，全部结束后汇总；每档的 QPS / RPM / TPM 只基于该档自身的成功请求与墙钟，不把不同档位相加。",
            "Levels run serially and are summarized after all finish; each level's QPS / RPM / TPM use only that level's successful requests and wall clock; levels are never summed.") + "</li>");
        configInner.Append("<li>" + Loc.T("TPM（计费）=（输入 + 输出 token）÷ 该档墙钟 × 60；峰值取 60 秒滑动窗口，不足 60 秒按实际窗口折算；usage 覆盖为返回 prompt_tokens 的成功请求占比。",
            "TPM (billed) = (input + output tokens) ÷ that level's wall clock × 60; peaks use a 60-second sliding window scaled to the actual window if shorter than 60 seconds; usage coverage is the share of successful requests returning prompt_tokens.") + "</li>");
        configInner.Append("<li>" + Loc.T("有效吞吐（有效 QPS / 有效吞吐率）：仅计入成功且 TTFT ≤ 设定 SLO 的请求。P95 需 ≥20、P99 需 ≥100 个成功样本。",
            "Goodput (good QPS / goodput rate): counts only successful requests with TTFT ≤ configured SLO. P95 requires ≥20 and P99 requires ≥100 successful samples.") + "</li>");
        configInner.Append("<li>" + Loc.T("TTFT 是第一个非空输出 token（思考流式返回时含思考），不是第一条可见正文。",
            "TTFT is the first non-empty output token (including streamed reasoning), not the first visible answer text.") + "</li>");
        configInner.Append("</ul></div>");

        var body = new StringBuilder();
        body.Append(hero);
        body.Append("<div class=\"section\"><h2>" + Loc.T("一、结论与可用档位", "1. Conclusion & Usable Levels") + "</h2>").Append(conclusionInner).Append("</div>");
        body.Append("<div class=\"section\"><h2>" + Loc.T("二、分模型 / 分档位结果", "2. Results by Model & Level") + "</h2>").Append(resultsInner).Append("</div>");
        if (errors.Count > 0)
            body.Append("<div class=\"section\"><h2>" + Loc.T("三、失败分布", "3. Failure Distribution") + "</h2>").Append(failureInner).Append("</div>");
        body.Append("<details class=\"fold\"><summary>" + Loc.T("附录：测试配置与口径", "Appendix: Test Configuration & Definitions") + "</summary>").Append(configInner).Append("</details>");
        return Page(Loc.T("大模型 API 并发测试报告", "LLM API Concurrency Test Report"), body.ToString(), stamp);
    }

    public static string AuthenticityHtml(AuthenticityReport report)
    {
        var stamp = report.At.ToString("yyyy-MM-dd HH:mm:ss");
        var rows = report.Checks.Select(c => new[]
        {
            $"<b>{Esc(c.Name)}</b>",
            $"<span class=\"tag {(c.Status == AuthCheckStatus.Pass ? "ok" : c.Status == AuthCheckStatus.Fail ? "err" : "")}\">" +
            $"{Esc(c.StatusText)}</span>",
            Esc(c.Summary),
            $"<span class=\"muted\">{Esc(c.Detail).Replace("\n", "<br>")}</span>",
        });
        var body = new StringBuilder();
        body.Append($"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>{Loc.T("模型掺水检测报告", "Model Authenticity Check Report")}</h1>
        <div class="sub"><b>{Loc.T("被测：", "Target: ")}{Esc(report.Model)}</b> @ {Esc(report.BaseUrl)} · {Loc.F("协议 {0}", "Protocol {0}", Esc(report.Protocol))} · {Loc.F("用时 {0:F1}s", "Elapsed {0:F1}s", report.ElapsedMs / 1000.0)}</div>
        <div class="meta"><span>{Loc.F("生成时间 {0}", "Generated {0}", stamp)}</span><span>{Loc.F("返回模型 {0}", "Returned model {0}", Esc(report.ReturnedModel.Length > 0 ? report.ReturnedModel : Loc.T("未返回", "not returned")))}</span></div></div>
        """);
        var passCount = report.Checks.Count(c => c.Status == AuthCheckStatus.Pass);
        var failCount = report.Checks.Count(c => c.Status == AuthCheckStatus.Fail);
        var warnCount = report.Checks.Count - passCount - failCount;
        body.Append($"<div class=\"cards cards-3\">{Card(Loc.T("通过项", "Passed"), passCount.ToString(), Loc.T("项", "checks"), Loc.T("官方行为匹配", "Matches official behavior"))}{Card(Loc.T("失败项", "Failed"), failCount.ToString(), Loc.T("项", "checks"), Loc.T("疑似转换/不兼容", "Likely proxied/incompatible"))}{Card(Loc.T("警告项", "Warnings"), warnCount.ToString(), Loc.T("项", "checks"), Loc.T("需人工判断", "Needs manual review"))}</div>");
        body.Append("<div class=\"section\"><h2>" + Loc.T("一、检测结果", "1. Check Results") + "</h2>")
            .Append(Table(new[] { Loc.T("检查项", "Check"), Loc.T("结论", "Verdict"), Loc.T("说明", "Summary"), Loc.T("证据", "Evidence") }, rows))
            .Append("</div>");

        body.Append(Loc.T("""
        <details class="fold"><summary>附录：方法与边界</summary><div class="section">
        <ul>
        <li><b>响应格式</b>：官方 Messages 接口应返回 type=message、id 以 msg_ 开头，usage 含 input_tokens / output_tokens；这一项只能筛掉最粗糙的转换。</li>
        <li><b>提示缓存</b>：约 2 万 token 的系统提示带 cache_control，连发两次；第一次应产生 cache_creation_input_tokens，第二次应读回相近的 cache_read_input_tokens。</li>
        <li><b>思考签名</b>：把带签名的思考块与工具调用原样回传应通过；修改签名一个字符应被 400 拒绝。篡改仍通过说明上游没有校验 Anthropic 签名。</li>
        </ul>
        <p class="muted">这三项能证明上游是否按 Anthropic 官方行为工作，<b>不能证明答你的是你选的具体档位</b>。档位需结合返回的 model 字段、账单与复杂任务表现判断。检测只是一次抽样，建议隔一段时间复测。</p>
        </div></details>
        """, """
        <details class="fold"><summary>Appendix: Method &amp; Limitations</summary><div class="section">
        <ul>
        <li><b>Response format</b>: the official Messages API should return type=message, an id starting with msg_, and usage containing input_tokens / output_tokens; this check only filters out the crudest proxies.</li>
        <li><b>Prompt caching</b>: send a ~20K-token system prompt with cache_control twice in a row; the first call should produce cache_creation_input_tokens and the second should read back similar cache_read_input_tokens.</li>
        <li><b>Thinking signature</b>: passing back a signed thinking block and tool call verbatim should succeed; changing one character of the signature should be rejected with 400. If tampering still passes, the upstream is not validating Anthropic signatures.</li>
        </ul>
        <p class="muted">These three checks show whether the upstream behaves like the official Anthropic API; <b>they cannot prove which specific tier answered you</b>. Determine the tier from the returned model field, billing, and performance on complex tasks. This check is a single sample; retest periodically.</p>
        </div></details>
        """));

        var raw = report.Checks.Where(c => c.Raw.Length > 0)
            .Select(c => $"<h3>{Esc(c.Name)}</h3><pre>{Esc(TruncateForReport(c.Raw, 6000))}</pre>");
        body.Append("<details class=\"fold\"><summary>" + Loc.T("附录：原始响应", "Appendix: Raw Responses") + "</summary><div class=\"section\">").Append(string.Concat(raw)).Append("</div></details>");
        return Page(Loc.T("模型掺水检测报告", "Model Authenticity Check Report") + $" · {report.Model} · {stamp}", body.ToString(), stamp);
    }

    private static string TruncateForReport(string text, int max)
        => text.Length <= max ? text : text[..max] + "…";

    public static string GenCompareHtml(string baseUrl, IReadOnlyList<GenResult> results, DateTime time)
    {
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var host = Uri.TryCreate(ApiClient.NormalizeBase(baseUrl), UriKind.Absolute, out var uri) ? uri.Host : baseUrl;
        var ok = results.Where(r => r.Ok).ToList();
        var bad = results.Where(r => !r.Ok).ToList();
        var models = results.Select(r => r.Model).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var prompts = results.Select(r => r.Prompt ?? "").Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToList();
        var promptIndex = prompts.Select((p, i) => (p, label: $"P{i + 1}")).ToDictionary(x => x.p, x => x.label);
        string PromptLabel(string? prompt)
            => string.IsNullOrWhiteSpace(prompt) ? Loc.T("未记录提示词", "No prompt recorded")
                : promptIndex.TryGetValue(prompt, out var label) ? label : prompt;
        string PromptShort(string? prompt)
            => string.IsNullOrWhiteSpace(prompt) ? "" : ApiClient.Truncate(prompt.Replace("\r", " ").Replace("\n", " "), 60);
        static string KindLabel(GenResult r) => r.Kind == "video" ? Loc.T("文生视频", "Text-to-Video") : Loc.T("文生图", "Text-to-Image");
        static string ParamText(GenResult r) => r.Kind == "video"
            ? $"{r.Size} · {r.Seconds?.ToString() ?? "?"} s"
            : $"{r.Size}";
        static string FmtSec(double? seconds) => seconds is null ? "—" : $"{seconds.Value:F1} s";
        static double? Median(IEnumerable<double> values)
        {
            var list = values.ToList();
            return list.Count == 0 ? null : ApiClient.Percentile(list, 0.5);
        }
        static double? P90(IEnumerable<double> values)
        {
            var list = values.ToList();
            return list.Count < 3 ? null : ApiClient.Percentile(list, 0.9);
        }

        long embeddedBytes = 0;
        var embeddedCount = 0;

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>{Loc.T("多模态生成对比报告", "Multimodal Generation Comparison Report")}</h1>
        <div class="sub">{Esc(host)} · {Loc.T("文生图 / 文生视频 · 按提示词与模型分组对比 · 图片与视频内嵌", "Text-to-Image / Text-to-Video · grouped by prompt and model · images and videos embedded")}</div>
        <div class="meta"><span>{Loc.F("生成时间 {0}", "Generated {0}", stamp)}</span><span>{Loc.F("Base URL {0}", "Base URL {0}", Esc(baseUrl))}</span>
        <span>{Loc.F("{0} 条生成记录", "{0} generation records", results.Count)}</span><span>{Loc.F("{0} 个模型", "{0} models", models.Count)}</span></div></div>
        """;

        // ---------- 1. Modality-level summary (image and video never averaged together) ----------
        var kindOrder = new List<string> { "image", "video" };
        kindOrder.AddRange(results.Select(r => r.Kind).Where(k => k != "image" && k != "video").Distinct());
        var summaryRows = new List<string[]>();
        foreach (var kind in kindOrder)
        {
            var items = results.Where(r => r.Kind == kind).ToList();
            if (items.Count == 0) continue;
            var kindOk = items.Where(r => r.Ok).ToList();
            var durations = kindOk.Where(r => r.ElapsedMs > 0).Select(r => r.ElapsedMs / 1000.0).ToList();
            var modelCount = items.Select(r => r.Model).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var successModels = kindOk.Select(r => r.Model).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            var kindName = kind == "video" ? Loc.T("文生视频", "Text-to-Video") : kind == "image" ? Loc.T("文生图", "Text-to-Image") : kind;
            summaryRows.Add(new[]
            {
                $"<td><span class=\"pill\">{Esc(kindName)}</span></td>",
                $"<td class=\"num\">{items.Count}</td>",
                $"<td class=\"num\">{kindOk.Count}</td>",
                $"<td class=\"num\">{(items.Count > 0 ? kindOk.Count * 100.0 / items.Count : 0):F1}%</td>",
                $"<td class=\"num\">{modelCount}</td>",
                $"<td class=\"num\">{successModels}</td>",
                $"<td class=\"num\">{FmtSec(Median(durations))}</td>",
                $"<td class=\"num\">{FmtSec(P90(durations))}</td>",
            });
        }
        var summaryInner = new StringBuilder();
        summaryInner.Append("<p class=\"note-line\">" + Loc.T(
            "图片与视频分开统计，<b>不计算跨模态平均耗时</b>。耗时只统计成功记录，从提交请求到文件保存完成；视频包含排队与轮询时间，图片包含下载耗时，两者不可直接比较。P90 在成功耗时样本不足 3 条时显示为 —。",
            "Image and video are summarized separately with <b>no cross-modality average elapsed time</b>. Elapsed time uses successful records only, from request submission to file saved; video includes queuing and polling, image includes download time, and the two are not directly comparable. P90 shows — when fewer than 3 successful elapsed samples exist.") + "</p>");
        summaryInner.Append(Table(new[]
        {
            Loc.T("模态", "Modality"), Loc.T("记录", "Records"), Loc.T("成功", "Success"), Loc.T("成功率", "Success rate"),
            Loc.T("覆盖模型", "Models covered"), Loc.T("成功模型", "Successful models"),
            Loc.T("成功耗时中位数", "Median elapsed (success)"), Loc.T("成功耗时 P90", "P90 elapsed (success)"),
        }, summaryRows, sortButtons: false));
        if (bad.Count > 0)
            summaryInner.Append("<p class=\"note-line\">" + Loc.F("本次有 {0} 条失败记录；失败明细见附录。", "{0} failed record(s) in this run; failure details are in the appendix.", bad.Count) + "</p>");

        // ---------- 2. Grouped results: prompt × modality × model × parameters ----------
        var groups = results
            .GroupBy(r => new { Prompt = r.Prompt ?? "", Kind = r.Kind, Model = r.Model, Size = r.Size ?? "", Seconds = r.Seconds })
            .ToList();
        var groupRows = groups.Select(g =>
        {
            var first = g.First();
            var okItems = g.Where(r => r.Ok).ToList();
            var durations = okItems.Where(r => r.ElapsedMs > 0).Select(r => r.ElapsedMs / 1000.0).ToList();
            var range = durations.Count == 0
                ? "—"
                : durations.Count == 1
                    ? FmtSec(durations[0])
                    : $"{durations.Min():F1}–{durations.Max():F1} s";
            var promptText = PromptLabel(first.Prompt);
            var promptTitle = string.IsNullOrWhiteSpace(first.Prompt) ? promptText : first.Prompt;
            return new[]
            {
                $"<td title=\"{Esc(promptTitle)}\"><span class=\"pill\">{Esc(promptText)}</span> <span class=\"muted\">{Esc(PromptShort(first.Prompt))}</span></td>",
                $"<td><span class=\"pill\">{Esc(KindLabel(first))}</span></td>",
                $"<td><code>{Esc(first.Model)}</code></td>",
                $"<td class=\"num\">{Esc(ParamText(first))}</td>",
                $"<td class=\"num\">{g.Count()}/{okItems.Count}</td>",
                $"<td class=\"num\">{(g.Count() > 0 ? okItems.Count * 100.0 / g.Count() : 0):F1}%</td>",
                $"<td class=\"num\">{FmtSec(Median(durations))}</td>",
                $"<td class=\"num\">{range}</td>",
            };
        }).ToList();
        var groupedInner = new StringBuilder();
        groupedInner.Append("<p class=\"note-line\">" + Loc.T(
            "按“提示词 × 模态 × 模型 × 参数”聚合，一行一个组合；同一组合的多次记录只在这里计一次，避免逐条记录平铺造成重复模型行。参数：图片为尺寸，视频为尺寸 · 时长。",
            "Grouped by prompt × modality × model × parameters, one row per combination; repeated records of the same combination are counted once here instead of being flattened as repeated model rows. Parameters: size for images; size · duration for videos.") + "</p>");
        groupedInner.Append("<div class=\"table-scroll\" tabindex=\"0\">")
            .Append(Table(new[]
            {
                Loc.T("提示词", "Prompt"), Loc.T("模态", "Modality"), Loc.T("模型", "Model"), Loc.T("参数", "Parameters"),
                Loc.T("记录/成功", "Records/Success"), Loc.T("成功率", "Success rate"),
                Loc.T("成功耗时中位数", "Median elapsed (success)"), Loc.T("成功耗时范围", "Elapsed range (success)"),
            }, groupRows, extraClass: "load-table", sortButtons: false))
            .Append("</div>");

        // ---------- Gallery grouped by the same combination ----------
        var gallery = new StringBuilder();
        foreach (var g in groups)
        {
            var first = g.First();
            var okItems = g.Where(r => r.Ok).ToList();
            var promptTitle = string.IsNullOrWhiteSpace(first.Prompt) ? PromptLabel(first.Prompt) : PromptShort(first.Prompt);
            gallery.Append("<div class=\"gen-group\"><div class=\"gen-group-head\">")
                .Append($"<b>{Esc(PromptLabel(first.Prompt))}</b>")
                .Append($"<span class=\"pill\">{Esc(KindLabel(first))}</span>")
                .Append($"<span class=\"pill\">{Esc(ParamText(first))}</span>")
                .Append($"<span class=\"muted\">{Esc(promptTitle)}</span>")
                .Append($"<span class=\"muted\" style=\"margin-left:auto\">{Loc.F("成功 {0}/{1}", "Success {0}/{1}", okItems.Count, g.Count())}</span>")
                .Append("</div><div class=\"media-grid\">");
            foreach (var r in g)
            {
                var media = new StringBuilder();
                var shotBytes = 0L;
                foreach (var file in r.Files)
                {
                    var (tag, size) = EmbedMedia(file);
                    if (tag is null) continue;
                    media.Append(tag);
                    shotBytes += size;
                    embeddedCount++;
                }
                foreach (var url in r.Urls)
                {
                    if (media.Length == 0)
                        media.Append("<div class=\"none\">" + Loc.T("未能下载产出，原始链接：", "Could not download output; original link:") + $"<br><a href=\"{Esc(url)}\" target=\"_blank\" rel=\"noreferrer\">{Esc(url)}</a></div>");
                }
                if (media.Length == 0)
                    media.Append("<div class=\"none\">" + (r.Ok ? Loc.T("无产出文件", "No output files") : Loc.T("失败：", "Failed: ") + Esc(r.Error)) + "</div>");
                embeddedBytes += shotBytes;

                gallery.Append($"""
                <div class="shot">
                  <div class="shot-head"><div class="shot-model">{Esc(r.Model)}</div>
                    {(r.Ok ? "<span class=\"tag ok\">" + Loc.T("成功", "Success") + "</span>" : "<span class=\"tag err\">" + Loc.T("失败", "Failed") + "</span>")}</div>
                  <div class="shot-media">{media}</div>
                  <div class="shot-meta"><span>{Esc(KindLabel(r))}</span><span>{Esc(ParamText(r))}</span><span>{Loc.F("耗时 {0:F1} s", "Elapsed {0:F1} s", r.ElapsedMs / 1000.0)}</span><span>{r.At:yyyy-MM-dd HH:mm:ss}</span></div>
                </div>
                """);
            }
            gallery.Append("</div></div>");
        }

        // ---------- Appendix: notes, evidence stats, failures, prompts, definitions ----------
        var configRows = new List<string[]>
        {
            new[] { "<b>Base URL</b>", $"<code>{Esc(baseUrl)}</code>" },
            new[] { "<b>" + Loc.T("记录范围", "Record scope") + "</b>", Loc.T("本次会话内「多模态模型测试」页的全部生成结果", "All generation results from the “Multimodal Model Test” page in this session") },
            new[] { "<b>" + Loc.T("对比方式", "Comparison method") + "</b>", Loc.T("按提示词 × 模态 × 模型 × 参数分组，查看画面与镜头感受", "Grouped by prompt × modality × model × parameters; inspect visuals and camera feel") },
            new[] { "<b>" + Loc.T("媒体内嵌", "Media embedding") + "</b>", Loc.T("图片与视频以 base64 内嵌，报告为单文件，可离线转发", "Images and videos are embedded as base64; the report is a single file that can be forwarded offline") },
            new[] { "<b>" + Loc.T("证据统计", "Evidence counts") + "</b>", Loc.F("{0} 条记录（成功 {1} / 失败 {2}）· {3} 个模型 · {4} 条提示词 · {5} 个内嵌媒体文件 · {6:F1} MB",
                "{0} records (success {1} / failed {2}) · {3} models · {4} prompts · {5} embedded media files · {6:F1} MB",
                results.Count, ok.Count, bad.Count, models.Count, prompts.Count, embeddedCount, embeddedBytes / 1024.0 / 1024.0) },
        };
        var configInner = new StringBuilder("<table class=\"kv\">");
        foreach (var row in configRows)
            configInner.Append("<tr><td>").Append(row[0]).Append("</td><td>").Append(row[1]).Append("</td></tr>");
        configInner.Append("</table>");

        var failureInner = new StringBuilder();
        if (bad.Count > 0)
        {
            failureInner.Append("<h3>" + Loc.T("失败记录明细", "Failure Details") + "</h3>")
                .Append(Table(new[]
                {
                    Loc.T("模型", "Model"), Loc.T("模态", "Modality"), Loc.T("参数", "Parameters"),
                    Loc.T("状态码", "Status code"), Loc.T("错误", "Error"), Loc.T("时间", "Time"),
                }, bad.Select(r => new[]
                {
                    $"<td><code>{Esc(r.Model)}</code></td>",
                    $"<td>{Esc(KindLabel(r))}</td>",
                    $"<td class=\"num\">{Esc(ParamText(r))}</td>",
                    $"<td class=\"num\">{r.StatusCode?.ToString() ?? "—"}</td>",
                    $"<td class=\"muted\">{Esc(ApiClient.Truncate(r.Error ?? Loc.T("失败", "Failed"), 220))}</td>",
                    $"<td class=\"num\">{r.At:HH:mm:ss}</td>",
                }), sortButtons: false));
        }

        var promptInner = new StringBuilder();
        if (prompts.Count == 0)
            promptInner.Append("<p>" + Loc.T("未记录提示词。", "No prompts recorded.") + "</p>");
        else
        {
            foreach (var p in prompts)
                promptInner.Append($"<h3>{Esc(promptIndex[p])} <span class=\"muted\" style=\"font-weight:400\">{Esc(PromptShort(p))}</span></h3><pre class=\"prompt\">{Esc(p)}</pre>");
        }

        var method = Loc.T("""
        <div class="section" style="border:0;box-shadow:none;padding:0;margin:0"><h3>口径说明</h3><ul class="findings">
        <li><b>产出比较</b>：画面构图、主体一致性、光影与风格、视频运镜与时长感知，建议逐条打开对比。</li>
        <li><b>耗时</b>：从提交请求到文件保存完成；视频包含排队与轮询时间，图片包含下载时间；不同模态不可直接比较平均耗时。</li>
        <li><b>媒体格式</b>：按文件头识别 png/jpg/webp/gif 与 mp4/webm，统一 base64 内嵌。</li>
        <li><b>失败记录</b>：失败仅记录网关返回的错误，不参与画面评价；失败不计入成功耗时分位数。</li>
        </ul></div>
        """, """
        <div class="section" style="border:0;box-shadow:none;padding:0;margin:0"><h3>Definitions</h3><ul class="findings">
        <li><b>Output comparison</b>: composition, subject consistency, lighting and style, camera movement and perceived duration for videos; open each item for comparison.</li>
        <li><b>Elapsed</b>: from request submission to file saved; videos include queuing and polling, images include download time; average elapsed times are not comparable across modalities.</li>
        <li><b>Media format</b>: png/jpg/webp/gif and mp4/webm are detected by file header and embedded uniformly as base64.</li>
        <li><b>Failed records</b>: failures only record errors returned by the gateway and are not part of visual evaluation; they are excluded from successful elapsed percentiles.</li>
        </ul></div>
        """);

        var body = new StringBuilder();
        body.Append(hero);
        body.Append("<div class=\"section\"><h2>" + Loc.T("一、结果概览（按模态独立统计）", "1. Overview (by Modality)") + "</h2>").Append(summaryInner).Append("</div>");
        body.Append("<div class=\"section\"><h2>" + Loc.T("二、分组结果（提示词 × 模态 × 模型 × 参数）", "2. Grouped Results (Prompt × Modality × Model × Parameters)") + "</h2>").Append(groupedInner).Append("</div>");
        if (groups.Count > 0)
            body.Append("<details class=\"fold\"><summary>" + Loc.T("展开产出画廊（按分组）", "Show Output Gallery (Grouped)") + "</summary><div class=\"section\"><h2>")
                .Append(Loc.T("产出画廊（按分组）", "Output Gallery (Grouped)"))
                .Append("</h2>").Append(gallery).Append("</div></details>");
        body.Append("<details class=\"fold\"><summary>" + Loc.T("附录：报告说明、证据统计、提示词与口径", "Appendix: Notes, Evidence Counts, Prompts & Definitions") + "</summary>");
        body.Append("<div class=\"section\"><h2>" + Loc.T("附录：报告说明与证据统计", "Appendix: Notes & Evidence Counts") + "</h2>").Append(configInner).Append("</div>");
        if (failureInner.Length > 0)
            body.Append("<div class=\"section\"><h2>" + Loc.T("附录：失败记录", "Appendix: Failed Records") + "</h2>").Append(failureInner).Append("</div>");
        body.Append("<div class=\"section\"><h2>" + Loc.T("附录：提示词全文", "Appendix: Full Prompts") + "</h2>").Append(promptInner).Append("</div>");
        body.Append(method);
        body.Append("</details>");
        return Page(Loc.T("多模态生成对比报告", "Multimodal Generation Comparison Report") + $" · {host} · {stamp}", body.ToString(), stamp);
    }

    /// <summary>把产出文件转成内嵌 base64 的 HTML 标签，返回标签与原始字节数。</summary>
    private static (string? Tag, long Bytes) EmbedMedia(string path)
    {
        try
        {
            if (!File.Exists(path)) return (null, 0);
            var bytes = File.ReadAllBytes(path);
            var mime = MediaMime(path, bytes);
            var data = Convert.ToBase64String(bytes);
            var tag = mime.StartsWith("video/", StringComparison.Ordinal)
                ? $"<video controls preload=\"metadata\" src=\"data:{mime};base64,{data}\"></video>"
                : $"<img alt=\"{Loc.T("生成结果", "Generated output")}\" src=\"data:{mime};base64,{data}\">";
            return (tag, bytes.LongLength);
        }
        catch
        {
            return (null, 0);
        }
    }

    private static string MediaMime(string path, byte[] bytes)
    {
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50) return "image/png";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) return "image/jpeg";
        if (bytes.Length >= 4 && bytes[0] == (byte)'G' && bytes[1] == (byte)'I') return "image/gif";
        if (bytes.Length >= 12 && bytes[8] == (byte)'W' && bytes[9] == (byte)'E') return "image/webp";
        if (bytes.Length >= 12 && Encoding.ASCII.GetString(bytes, 4, 4) == "ftyp") return "video/mp4";
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".mov" => "video/quicktime",
            _ => "application/octet-stream",
        };
    }
}
