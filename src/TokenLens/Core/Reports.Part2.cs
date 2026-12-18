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
        var l2 = results.Where(r => r.Scenario.Group.Contains("并发")).ToList();
        var cases = textResults.Where(r => !r.Scenario.Group.Contains("并发")).ToList();
        var scenarioCount = results.Select(r => r.Scenario.Key).Distinct().Count();
        var l2Count = l2.Select(r => r.Scenario.Key).Distinct().Count();
        var caseCount = cases.Select(r => r.Scenario.Key).Distinct().Count();
        var red = rows.Count(r => r.Grade == "红");
        var yellow = rows.Count(r => r.Grade == "黄");
        var verdictColor = overall == "通过" ? "var(--ok)" : overall == "预警" ? "var(--warn)" : "var(--bad)";
        var verdictText = overall switch
        {
            "通过" => Loc.T("全部指标达到同类 SLO，未发现容量或稳定性风险。", "All metrics meet the tier SLO; no capacity or stability risk found."),
            "预警" => Loc.T("存在未达同类 SLO 的指标，服务可用但仍有优化空间。", "Some metrics miss the tier SLO; the service is usable but room for optimization remains."),
            _ => Loc.T("存在明显低于同类 SLO 的指标，当前配置不建议直接上线。", "Some metrics are clearly below the tier SLO; current configuration is not recommended for direct launch."),
        };
        var suggestion = overall switch
        {
            "通过" => Loc.T("指标全部达标，可按计划灰度或小流量上线，上线后持续观察 P99 与错误率。", "All metrics pass; roll out gradually or at low traffic as planned, and keep monitoring P99 and error rate."),
            "预警" => Loc.T("建议针对未达 SLO 的指标做参数或链路优化，在业务高峰前复测。", "Tune parameters or the request path for metrics missing SLO, and retest before peak traffic."),
            _ => Loc.T("建议先定位明显低于 SLO 的指标（时延、错误率或限流）原因并修复，复测通过后再上线。", "First identify and fix the causes of metrics clearly below SLO (latency, error rate, or throttling), then retest before launch."),
        };

        static string HttpDist(IReadOnlyDictionary<string, int> counts) => counts.Count == 0
            ? "—"
            : string.Join(Loc.T("、", ", "), counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key)
                .Select(kv => $"{Esc(HttpKeyText(kv.Key))} × {kv.Value}"));

        var risks = new List<(bool Red, string Text)>();
        foreach (var row in rows.Where(r => r.Grade != "绿").OrderBy(r => r.Score).Take(4))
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
        <div class="sub"><b>{Loc.T("Base URL：", "Base URL: ")}{Esc(baseUrl)}</b> · {Esc(host)} · {Esc(model)} · {Loc.T("并发/容量矩阵 + 代表性用例 · 客观指标与自基线对照", "Concurrency/capacity matrix + representative cases · objective metrics vs self-baseline")}</div>
        <div class="meta"><span>{Loc.F("生成时间 {0}", "Generated {0}", stamp)}</span><span>{Loc.F("协议 {0}", "Protocol {0}", Esc(protocol))}</span>
        <span>{Loc.F("每场景 {0} 次", "{0} runs per scenario", repeat)}</span><span>{Loc.F("{0} 个场景", "{0} scenarios", scenarioCount)}</span></div></div>
        """;

        var banner = new StringBuilder("<div class=\"banner\">");
        banner.Append(Loc.F(
            "<p><b>本次推理：</b>{0}；<b>思考强度</b> {1}；输出上限 {2} tokens；{3} 轮 × 每场景 {4} 次；输入约 {5} tokens。</p>",
            "<p><b>Reasoning this run:</b> {0}; <b>reasoning effort</b> {1}; max output {2} tokens; {3} rounds × {4} runs per scenario; input about {5} tokens.</p>",
            Esc(reasoningText), Esc(effortText), effectiveMaxTokens, rounds, repeat, Esc(inputText)));
        banner.Append(Loc.T(
            "<p><b>看数字前先对齐三件事：</b>① <b>是否推理</b>——思考开着，首 Token 就含思考时间，关不掉思考的模型不能和关闭思考的模型直接比；" +
            "② <b>思考强度</b>——各家 low / high / max 含义不同，思考 token 可能差几倍，直接改变 TTFT、首字和输出量；" +
            "③ <b>上下文长度</b>——输入越长首 Token 越慢，跨场景、跨报告比较必须对齐输入长度。</p>",
            "<p><b>Align three things before reading the numbers:</b> ① <b>Reasoning on/off</b> — when reasoning is on, TTFT includes thinking time; models that cannot disable reasoning are not directly comparable with reasoning-off models; " +
            "② <b>reasoning effort</b> — low / high / max mean different things across vendors, and reasoning tokens can differ several-fold, directly changing TTFT, TTFA, and output volume; " +
            "③ <b>context length</b> — longer inputs slow the first token; comparisons across scenarios or reports must align input length.</p>"));
        banner.Append(Loc.T(
            "<p><b>TTFT 和“首字”不是一回事：</b>TTFT 是第一个非空输出 token（思考流式返回时含思考，与 NVIDIA / Azure / vLLM 口径一致）；" +
            "首字 / TTFA 是第一条可见正文，才是用户看到答案的时间。</p>",
            "<p><b>TTFT and “first visible token” are not the same:</b> TTFT is the first non-empty output token (including streamed reasoning, consistent with NVIDIA / Azure / vLLM definitions); " +
            "TTFA is the first visible answer text — the time until users see the answer.</p>"));
        if (reasoningBasis.Length > 0)
            banner.Append(Loc.F("<p><b>推理判定：</b>{0}</p>", "<p><b>Reasoning determination:</b> {0}</p>", Esc(reasoningBasis)));
        banner.Append(Loc.F(
                "<p><b>请求与成功：</b>接口成功 {0}/{1}（接口错误率 {2:F2}%）；有效输出成功 {3}/{1}",
                "<p><b>Requests &amp; success:</b> API success {0}/{1} (API error rate {2:F2}%); valid output success {3}/{1}",
                summary.HttpSuccess, summary.Total, summary.ApiErrorRate, summary.Success)
            + (summary.MmTotal > 0
                ? Loc.F("；多模态识别 {0}/{1}", "; multimodal recognition {0}/{1}", summary.MmSuccess, summary.MmTotal)
                : "")
            + Loc.T("。</p>", ".</p>"));
        if (summary.ChatTotal > 0)
        {
            banner.Append(Loc.T("<p><b>文本时延：</b>", "<p><b>Text latency:</b> ") +
                $"TTFT P50/P75/P90/P99 = {Num(summary.TtftP50)} / {Num(GateSamples(summary.TtftP75, summary.ChatSuccess, 10))} / " +
                $"{Num(GateSamples(summary.TtftP90, summary.ChatSuccess, 20))} / {Num(GateSamples(summary.TtftP99, summary.ChatSuccess, 100))} ms" +
                Loc.T("；TTFA（可见正文）P50/P99 = ", "; TTFA (visible text) P50/P99 = ") +
                $"{Num(summary.TtfaP50)} / {Num(GateSamples(summary.TtfaP99, summary.ChatSuccess, 100))} ms" +
                Loc.T("。</p>", ".</p>"));
            banner.Append(Loc.T("<p><b>文本吞吐：</b>", "<p><b>Text throughput:</b> ") +
                $"TPOT P50/P99 = {Num(summary.TpotP50)} / {Num(GateSamples(summary.TpotP99, summary.ChatSuccess, 100))} ms" +
                Loc.T("；解码 P50 ", "; decode P50 ") + $"{Num(summary.OutputTps, " tok/s")}" +
                Loc.T("；单请求最大包间隔 P99 ", "; max per-request inter-chunk latency P99 ") +
                $"{Num(GateSamples(summary.ItlMaxP99, summary.ChatSuccess, 100), " ms")}" +
                Loc.T("。</p>", ".</p>"));
        }
        else
        {
            banner.Append(Loc.T("<p><b>文本：</b>本次没有按次数的文本场景，未计算文本分位；缓存与容量结果单列。</p>",
                "<p><b>Text:</b> No fixed-count text scenarios in this run, so text percentiles were not computed; cache and capacity results are listed separately.</p>"));
        }
        if (summary.MmTotal > 0)
        {
            banner.Append(Loc.F("<p><b>多模态识别（独立统计）：</b>{0}/{1}（失败率 {2:F2}%）；",
                    "<p><b>Multimodal recognition (separate statistics):</b> {0}/{1} (failure rate {2:F2}%); ",
                    summary.MmSuccess, summary.MmTotal, summary.MmErrorRate) +
                $"TTFT P50/P90/P99 = {Num(summary.MmTtftP50)} / {Num(GateSamples(summary.MmTtftP90, summary.MmSuccess, 20))} / " +
                $"{Num(GateSamples(summary.MmTtftP99, summary.MmSuccess, 100))} ms" +
                Loc.T("；解码 P50 ", "; decode P50 ") + $"{Num(summary.MmOutputTps, " tok/s")}" +
                Loc.T("。图片/视频输入的时延含视觉编码与上传，不与纯文本混算。</p>",
                    ". Latency for image/video inputs includes vision encoding and upload, and is not mixed with text-only results.</p>"));
        }
        if (summary.CacheHitRate is not null)
            banner.Append(Loc.F("<p><b>文本缓存：</b>命中率 {0:F1}%（cached {1} / prompt {2} tokens）。</p>",
                "<p><b>Text cache:</b> hit rate {0:F1}% (cached {1} / prompt {2} tokens).</p>",
                summary.CacheHitRate, summary.CachedTokens, summary.PrefillTokens));
        if (summary.ReasoningTokens > 0)
            banner.Append(Loc.F("<p><b>思考输出：</b>{0} 个思考 token；{1} 次只有思考没有正文；{2} 次因输出上限截断。</p>",
                "<p><b>Reasoning output:</b> {0} reasoning tokens; {1} responses had reasoning only and no answer text; {2} were truncated by the output limit.</p>",
                summary.ReasoningTokens, summary.ReasoningOnly, summary.Truncated));
        if (tier == ModelTier.Acceptance && summary.Total < 1000)
            banner.Append(Loc.F("<p><b>采样提示：</b>本次 {0} 次请求；验证 99.9% 成功率建议至少 1000 次采样。</p>",
                "<p><b>Sampling note:</b> {0} requests in this run; to verify a 99.9% success rate, at least 1000 samples are recommended.</p>",
                summary.Total));
        banner.Append(Loc.F("<p><b>分位样本：</b>文本成功 {0} 个；P95 需 ≥20、P99 需 ≥100、P99.9 需 ≥1000，样本不足的项显示为 —。</p>",
            "<p><b>Percentile samples:</b> {0} successful text samples; P95 needs ≥20, P99 needs ≥100, P99.9 needs ≥1000; items with insufficient samples are shown as —.</p>",
            summary.ChatSuccess));
        banner.Append("</div>");

        var primaryCards = string.Concat(
            Card(Loc.T("场景数", "Scenarios"), scenarioCount.ToString(), Loc.T("个", ""),
                Loc.F("{0} 轮 × 每场景 {1} 次，共 {2} 次请求", "{0} rounds × {1} runs per scenario, {2} requests total", rounds, repeat, summary.Total), "primary"),
            Card(Loc.T("成功率", "Success Rate"), $"{(summary.Total > 0 ? summary.Success * 100.0 / summary.Total : 0):F1}", "%",
                Loc.F("失败 {0} 次", "{0} failed", summary.Failed), "primary"),
            Card(Loc.T("端到端 P95", "E2E P95"), Num(summary.LatencyP95), "ms",
                Loc.F("P50 {0} ms", "P50 {0} ms", Num(summary.LatencyP50)), "primary"),
            Card(Loc.T("文本首 Token P50", "Text TTFT P50"), Num(summary.TtftP50), "ms",
                summary.ChatSuccess >= 100
                    ? Loc.F("P99 {0} ms", "P99 {0} ms", Num(summary.TtftP99))
                    : Loc.F("P99 样本不足（{0} 次）", "Insufficient P99 samples ({0})", summary.ChatSuccess), "primary"));
        var secondaryCards = string.Concat(
            Card(Loc.T("聚合吞吐（含并发）", "Aggregate Throughput (incl. concurrency)"),
                summary.TextDuration > 0 ? (summary.DecodeTokens / summary.TextDuration).ToString("F1") : "—", "tok/s",
                Loc.F("{0} tokens ÷ {1:F0} s；单请求解码中位数 {2}", "{0} tokens ÷ {1:F0} s; median per-request decode {2}",
                    summary.DecodeTokens, summary.TextDuration, Num(summary.OutputTps, " tok/s")), "compact"),
            Card(Loc.T("错误率", "Error Rate"), summary.ErrorRate.ToString("F2"), "%", Loc.T("全部请求口径", "All requests"), "compact"),
            Card("P99.9", Num(GateSamples(summary.LatencyP999, summary.ChatSuccess, 1000)), "ms",
                summary.ChatSuccess >= 1000
                    ? Loc.T("长尾时延", "Tail latency")
                    : Loc.F("样本 {0}，不足 1000", "{0} samples, below 1000", summary.ChatSuccess), "compact"));
        var cards = $"<div class=\"cards cards-primary\">{primaryCards}</div>" +
                    $"<div class=\"cards cards-secondary cards-3\">{secondaryCards}</div>";

        var configRows = new List<string[]>
        {
            new[] { Loc.T("被测对象", "Target"), $"<code>{Esc(model)}</code> @ <code>{Esc(baseUrl)}</code>" },
            new[] { Loc.T("模型定位", "Model positioning"), (string.IsNullOrWhiteSpace(modelTierLabel) ? Esc(tierLabel) : Esc(modelTierLabel)) + Loc.T("（仅分类展示，不参与判定）", " (display only; not used in verdict)") },
            new[] { Loc.T("协议 / 客户端", "Protocol / Client"), $"{Esc(protocol)} · Token Lens · WPF / .NET 8" },
            new[] { Loc.T("负载", "Load"), Loc.F("并发/容量矩阵 + 代表性用例；{0} 轮 × 每场景 {1} 次，{2} 个场景（并发/容量 {3} + 用例 {4}）",
                "Concurrency/capacity matrix + representative cases; {0} rounds × {1} runs per scenario, {2} scenarios (concurrency/capacity {3} + cases {4})",
                rounds, repeat, scenarioCount, l2Count, caseCount) },
            new[] { Loc.T("成功判据", "Success criteria"), Loc.T("接口成功率按 HTTP 2xx 计；HTTP 200 但无任何输出记为有效输出失败",
                "API success rate counts HTTP 2xx; HTTP 200 with no output is counted as a valid-output failure") },
            new[] { Loc.T("自基线", "Self-baseline"), selfBaseline is null
                ? Loc.T("未采集（可在压测页点「采集基线」）", "Not captured (click “Capture baseline” on the load test page)")
                : Loc.F("{0:yyyy-MM-dd HH:mm}（TTFT P50 {1} ms · 解码 {2} tok/s）",
                    "{0:yyyy-MM-dd HH:mm} (TTFT P50 {1} ms · decode {2} tok/s)",
                    selfBaseline.At, Num(selfBaseline.TtftP50), Num(selfBaseline.OutputTps)) },
            new[] { Loc.T("时间 / 证据等级", "Time / Evidence grade"), $"{stamp} · " + Loc.T("B 本机实测 / C 推算（不含服务端直读）", "B local measurement / C estimated (no direct server-side readings)") },
        };
        var configSection = new StringBuilder("<div class=\"section\"><h2>" + Loc.T("附录：测试配置", "Appendix: Test Configuration") + "</h2><table class=\"kv\">");
        foreach (var row in configRows)
            configSection.Append("<tr><td>").Append(row[0]).Append("</td><td>").Append(row[1]).Append("</td></tr>");
        configSection.Append("</table></div>");

        var scenarioRows = textResults.Select(r => new[]
        {
            $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
            $"<td class=\"num\">R{r.Round}</td>",
            $"<td><span class=\"pill\">{Esc(StressService.GroupLabel(r.Scenario))}</span></td>",
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{r.ErrorRate:F1}%</td>",
            $"<td class=\"num\">{Num(r.AvgLatency)}</td>",
            $"<td class=\"num\">{Num(GateSamples(r.P95, r.Success, 20))}</td>",
            $"<td class=\"num\">{Num(r.TtftP50)}</td>",
            $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.Success, 100))}</td>",
            $"<td class=\"num\">{(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))}</td>",
        });
        var summaryRows = textResults.Select(r => new[]
        {
            $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{Num(r.TtftP50)}</td>",
            $"<td class=\"num\">{(r.ErrorRate > 0 ? $"<span class=\"tag err\">{r.ErrorRate:F1}%</span>" : "<span class=\"tag ok\">0%</span>")}</td>",
        });
        var scenarioSection = $"<div class=\"section\"><h2>{Loc.T("二、场景结果总览（文本对话）", "II. Scenario Results Overview (Text Chat)")}</h2>" +
            Table(new[] { Loc.T("场景", "Scenario"), Loc.T("~并发", "~Concurrency"), Loc.T("~成功/总", "~Success/Total"), "~TTFT P50", Loc.T("~错误率", "~Error Rate") }, summaryRows) +
            "<details class=\"fold\"><summary>" + Loc.T("查看完整场景指标", "View full scenario metrics") + "</summary>" +
            Table(new[] { Loc.T("场景", "Scenario"), Loc.T("轮次", "Round"), Loc.T("分组", "Group"), Loc.T("并发", "Concurrency"), Loc.T("成功/总", "Success/Total"), Loc.T("错误率", "Error Rate"), Loc.T("平均 (ms)", "Avg (ms)"), "P95 (ms)", "TTFT P50", "TTFT P99", Loc.T("解码 tok/s（场景聚合）", "Decode tok/s (scenario aggregate)") }, scenarioRows) +
            "</details>" +
            "<p class=\"note-line\">" + Loc.T("按轮次分行，避免同名场景在不同轮被当成矛盾数据；P95 需 ≥20、P99 需 ≥100 个成功样本，不足显示为 —。",
                "Rows are split by round so same-name scenarios across rounds are not treated as conflicting data; P95 requires ≥20 and P99 requires ≥100 successful samples, otherwise shown as —.") + "</p></div>";

        var l2Rows = l2.Select(r => new[]
        {
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Scenario.InputTokens}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
            $"<td class=\"num\">{r.Duration:F2} s</td>",
            $"<td class=\"num\">{r.Results.Sum(x => x.PromptTokens ?? 0)}</td>",
            $"<td class=\"num\">{r.Results.Sum(x => x.CompletionTokens ?? x.Tokens ?? 0)}</td>",
            $"<td>{HttpDist(r.HttpCounts)}</td>",
        });
        var l2Section = new StringBuilder("<div class=\"section\"><h2>" + Loc.T("三、并发 / 容量", "III. Concurrency / Capacity") + "</h2>");
        l2Section.Append("<p class=\"note-line\">" + Loc.T("同一输入规模下不同并发路数的成功情况与流量分布，prefill / decode 为接口 usage 累计值。",
            "Success and traffic distribution across concurrency levels at the same input size; prefill / decode are cumulative values from API usage.") + "</p>");
        l2Section.Append(Table(new[] { Loc.T("并发", "Concurrency"), Loc.T("输入 token", "Input tokens"), Loc.T("成功/总", "Success/Total"), Loc.T("平均耗时", "Avg latency"), Loc.T("总耗时", "Total time"), Loc.T("prefill 量", "Prefill volume"), Loc.T("decode 量", "Decode volume"), Loc.T("HTTP 分布", "HTTP distribution") }, l2Rows));
        l2Section.Append("</div>");

        var caseRows = cases.Select(r => new[]
        {
            $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{r.Duration:F2} s</td>",
            $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
            $"<td class=\"num\">{Num(r.TtftP50, " ms")}</td>",
            $"<td class=\"num\">{(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))}</td>",
            $"<td>{HttpDist(r.HttpCounts)}</td>",
        });
        var casesSection = new StringBuilder("<div class=\"section\"><h2>" + Loc.T("四、代表性用例", "IV. Representative Cases") + "</h2>");
        casesSection.Append(Table(new[] { Loc.T("用例", "Case"), Loc.T("并发", "Concurrency"), Loc.T("成功/总", "Success/Total"), Loc.T("总耗时", "Total time"), Loc.T("平均耗时", "Avg latency"), "TTFT P50", Loc.T("解码 tok/s", "Decode tok/s"), Loc.T("HTTP 分布", "HTTP distribution") }, caseRows));
        if (cases.Count > 0)
        {
            casesSection.Append("<h3>" + Loc.T("用例说明", "Case Descriptions") + "</h3>");
            casesSection.Append(Table(new[] { Loc.T("用例", "Case"), Loc.T("设计目的", "Purpose") }, cases.Select(r => new[]
            {
                $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                $"<td>{Esc(r.Scenario.Description)}</td>",
            })));
        }
        casesSection.Append("</div>");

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
                casesSection.Append("<details class=\"fold\"><summary>" + Loc.F("展开全部 {0} 条文本请求明细", "Show all {0} text request details", textReqRows.Count) + "</summary>")
                    .Append(Table(new[] { Loc.T("用例", "Case"), Loc.T("轮次", "Round"), "#", Loc.T("状态", "Status"), Loc.T("耗时 (ms)", "Elapsed (ms)"), "TTFT (ms)", Loc.T("输出 tokens", "Output tokens"), Loc.T("结果", "Result"), Loc.T("说明", "Note") }, textReqRows))
                    .Append("</details>");
            var mmReqRows = BuildReqRows(mmResults);
            if (mmReqRows.Count > 0)
                casesSection.Append("<details class=\"fold\"><summary>" + Loc.F("展开全部 {0} 条多模态识别明细（独立统计）", "Show all {0} multimodal recognition details (separate statistics)", mmReqRows.Count) + "</summary>")
                    .Append(Table(new[] { Loc.T("场景", "Scenario"), Loc.T("轮次", "Round"), "#", Loc.T("状态", "Status"), Loc.T("耗时 (ms)", "Elapsed (ms)"), "TTFT (ms)", Loc.T("输出 tokens", "Output tokens"), Loc.T("结果", "Result"), Loc.T("说明", "Note") }, mmReqRows))
                    .Append("</details>");
        }

        var excerpts = new StringBuilder();
        foreach (var r in results)
        {
            var sample = r.Results.FirstOrDefault(x => x.Ok && x.Output.Length > 0);
            if (sample is null) continue;
            var text = sample.Output.Length > 360 ? sample.Output[..360] + "…" : sample.Output;
            excerpts.Append($"<h3>{Esc(r.Scenario.Name)}</h3><pre class=\"prompt\">{Esc(text)}</pre>");
        }
        if (excerpts.Length > 0)
            casesSection.Append("<details class=\"fold\"><summary>" + Loc.T("查看各用例的输出摘要", "View output excerpts for each case") + "</summary>").Append(excerpts).Append("</details>");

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

        // 报告只展示本次实测与自基线，不再内置厂商参考基线
        var hasRefBaseline = false;
        double? Ref(string key) => null;
        var latencySection = new StringBuilder(hasRefBaseline
            ? "<div class=\"section\"><h2>" + Loc.T("五、时延分布（实测 vs 基线）", "V. Latency Distribution (Measured vs Baseline)") + "</h2>"
            : "<div class=\"section\"><h2>" + Loc.T("五、时延分布（实测）", "V. Latency Distribution (Measured)") + "</h2>");
        latencySection.Append("<div class=\"legend\"><span><i class=\"cur\"></i>" + Loc.T("实测", "Measured") + "</span>"
            + (hasRefBaseline ? "<span><i class=\"base\"></i>" + Loc.T("参考基线（仅对照）", "Reference baseline (for comparison only)") + "</span>" : "")
            + "</div>");
        latencySection.Append("<h3>" + Loc.T("端到端时延", "End-to-End Latency") + "</h3>")
            .Append(Chart(new (string, double?, double?)[]
            {
                ("P50", summary.LatencyP50, Ref("latency_p50")),
                ("P75", summary.LatencyP75, Ref("latency_p75")),
                ("P90", summary.LatencyP90, Ref("latency_p90")),
                ("P95", summary.LatencyP95, Ref("latency_p95")),
                ("P99", GateSamples(summary.LatencyP99, summary.ChatSuccess, 100), Ref("latency_p99")),
                ("P99.9", GateSamples(summary.LatencyP999, summary.ChatSuccess, 1000), Ref("latency_p999")),
            }));
        latencySection.Append("<h3>" + Loc.T("首 Token 时延", "Time to First Token Latency") + "</h3>")
            .Append(Chart(new (string, double?, double?)[]
            {
                ("TTFT P50", summary.TtftP50, Ref("ttft_p50")),
                ("TTFT P99", GateSamples(summary.TtftP99, summary.ChatSuccess, 100), Ref("ttft_p99")),
            }));
        latencySection.Append("<p class=\"note-line\" style=\"margin-top:12px\">" + Loc.T("端到端时延随输出长度变化，仅作纵向观察；报告不做 SLO 判定，是否达标由使用方自行判断。每组直方按组内最大值归一，柱子悬停可查看精确数值。P99 需 ≥100、P99.9 需 ≥1000 个成功样本，不足时不展示。",
            "End-to-end latency varies with output length and is for longitudinal observation only; the report makes no SLO judgment—whether targets are met is up to the user. Each chart's bars are normalized to the group maximum; hover over a bar for the exact value. P99 requires ≥100 and P99.9 requires ≥1000 successful samples; otherwise they are not shown.") + "</p>");
        latencySection.Append("</div>");

        var roundsSection = new StringBuilder();
        if (summary.Rounds.Count > 1)
        {
            roundsSection.Append("<div class=\"section\"><h2>" + Loc.T("轮间稳定性（每轮独立执行）", "Round-to-Round Stability (each round run independently)") + "</h2>");
            roundsSection.Append("<p class=\"note-line\">" + Loc.T("每轮重新建连、按同一参数复测；总分位取多轮合并样本，本表用于判断是否存在单轮异常。",
                "Each round reconnects and retests with the same parameters; overall percentiles use samples pooled across rounds, and this table helps detect anomalous rounds.") + "</p>");
            roundsSection.Append(Table(new[] { Loc.T("轮次", "Round"), Loc.T("文本样本", "Text samples"), "TTFT P50", "TTFT P99", "TPOT P50", Loc.T("解码 tok/s", "Decode tok/s"), Loc.T("包间隔 P99", "Inter-chunk latency P99") },
                summary.Rounds.Select(r => new[]
                {
                    $"<td class=\"num\">R{r.Round}</td>",
                    $"<td class=\"num\">{r.TextSuccess}/{r.TextTotal}</td>",
                    $"<td class=\"num\">{Num(r.TtftP50, " ms")}</td>",
                    $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.TextSuccess, 100), " ms")}</td>",
                    $"<td class=\"num\">{Num(r.TpotP50, " ms")}</td>",
                    $"<td class=\"num\">{Num(r.OutputTps, " tok/s")}</td>",
                    $"<td class=\"num\">{Num(GateSamples(r.ItlMaxP99, r.TextSuccess, 100), " ms")}</td>",
                })));
            roundsSection.Append("<p class=\"note-line\">" + Loc.T("每轮样本通常不足 100，P99 显示为 —；判断轮间异常优先看 P50 与成功率。",
                "Per-round samples are usually below 100, so P99 shows as —; use P50 and success rate first when judging round anomalies.") + "</p>");
            roundsSection.Append("</div>");
        }

        var baselineSection = new StringBuilder("<div class=\"section\"><h2>" + Loc.T("六、历史自基线对照", "VI. Historical Self-Baseline Comparison") + "</h2>");
        baselineSection.Append("<p class=\"note-line\">" + Loc.T("仅与同一端点、同一模型、同一推理状态下上次采集的结果对比，不涉及 SLO 或通过/不通过判定。",
            "Compared only with the previously captured result for the same endpoint, model, and reasoning state; does not involve SLO or pass/fail judgments.") + "</p>");
        if (selfBaseline is null)
        {
            baselineSection.Append("<p class=\"note-line\">" + Loc.T("尚未采集自基线。完成一次压测后点击「采集基线」，后续复测会显示相对变化。",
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
            baselineSection.Append(Loc.F("<p class=\"note-line\">基线采集于 {0:yyyy-MM-dd HH:mm}，变化幅度小于 5% 视为持平。</p>",
                "<p class=\"note-line\">Baseline captured at {0:yyyy-MM-dd HH:mm}; changes under 5% are treated as flat.</p>", selfBaseline.At));
            baselineSection.Append(Table(new[] { Loc.T("指标", "Metric"), Loc.T("历史基线", "Historical baseline"), Loc.T("本次", "Current"), Loc.T("变化", "Change") }, new[]
            {
                new[] { Loc.T("首 Token P50 (ms)", "TTFT P50 (ms)"), ShowNum(selfBaseline.TtftP50), ShowNum(summary.TtftP50), DeltaTag(selfBaseline.TtftP50, summary.TtftP50, false) },
                new[] { Loc.T("首 Token P99 (ms)", "TTFT P99 (ms)"), ShowNum(selfBaseline.TtftP99), ShowNum(summary.TtftP99), DeltaTag(selfBaseline.TtftP99, summary.TtftP99, false) },
                new[] { Loc.T("每 Token 间隔 P50 (ms)", "TPOT P50 (ms)"), ShowNum(selfBaseline.TpotP50), ShowNum(summary.TpotP50), DeltaTag(selfBaseline.TpotP50, summary.TpotP50, false) },
                new[] { Loc.T("解码速度 (tok/s)", "Decode speed (tok/s)"), ShowNum(selfBaseline.OutputTps), ShowNum(summary.OutputTps), DeltaTag(selfBaseline.OutputTps, summary.OutputTps, true) },
                new[] { Loc.T("错误率 (%)", "Error Rate (%)"), selfBaseline.ErrorRate.ToString("F2"), summary.ErrorRate.ToString("F2"), DeltaTag(selfBaseline.ErrorRate, summary.ErrorRate, false) },
            }));
        }
        baselineSection.Append("</div>");

        var statusSection = new StringBuilder("<div class=\"section\"><h2>" + Loc.T("七、状态分布与错误类型", "VII. Status Distribution &amp; Error Types") + "</h2>");
        statusSection.Append("<div class=\"stat-grid\">")
            .Append(Stat("HTTP 2xx", summary.HttpCounts.Where(kv => kv.Key.StartsWith("HTTP 2")).Sum(kv => kv.Value).ToString(), Loc.T("次", "requests")))
            .Append(Stat(Loc.T("非 2xx 响应", "Non-2xx responses"), summary.HttpCounts.Where(kv => !kv.Key.StartsWith("HTTP 2")).Sum(kv => kv.Value).ToString(), Loc.T("次", "requests")))
            .Append(Stat(Loc.T("错误类型", "Error types"), summary.ErrorKinds.Count.ToString(), Loc.T("类", "types")))
            .Append(Stat(Loc.T("请求总数", "Total requests"), summary.Total.ToString(), Loc.T("次", "requests")))
            .Append("</div>");
        statusSection.Append("<h3>" + Loc.T("HTTP 状态分布", "HTTP Status Distribution") + "</h3>")
            .Append(Table(new[] { Loc.T("状态", "Status"), Loc.T("次数", "Count") }, summary.HttpCounts.OrderByDescending(kv => kv.Value)
                .Select(kv => new[] { Esc(HttpKeyText(kv.Key)), $"<td class=\"num\">{kv.Value}</td>" })));
        statusSection.Append("<h3>" + Loc.T("错误类型", "Error Types") + "</h3>")
            .Append(Table(new[] { Loc.T("类型", "Type"), Loc.T("次数", "Count") }, summary.ErrorKinds.OrderByDescending(kv => kv.Value)
                .Select(kv => new[] { Esc(ErrorKindText(kv.Key)), $"<td class=\"num\">{kv.Value}</td>" })));
        var errGroups = all.Where(x => !x.Ok).GroupBy(x => x.Error ?? Loc.T("未知错误", "Unknown error")).OrderByDescending(g => g.Count()).Take(10).ToList();
        if (errGroups.Count > 0)
        {
            statusSection.Append("<h3>" + Loc.T("错误信息明细", "Error Message Details") + "</h3>")
                .Append(Table(new[] { Loc.T("错误信息", "Error message"), Loc.T("次数", "Count") }, errGroups.Select(g => new[]
                {
                    $"<td><code>{Esc(ApiClient.Truncate(g.Key, 180))}</code></td>",
                    $"<td class=\"num\">{g.Count()}</td>",
                })));
        }
        statusSection.Append("</div>");

        var methodology = Loc.T("""
        <div class="section"><h2>附录：测试方法与口径</h2><ul class="findings">
        <li><b>测试项来源</b>：覆盖并发/容量矩阵与代表性用例，对应客户报告中的 L2 与 L7 层；勾选「测试多模态识别」时追加 L8 图片/视频识别场景。</li>
        <li><b>多模态识别</b>：使用 exe 同目录 samples 文件夹中的固定图片/视频作为输入，每个素材发一条请求，要求模型描述内容、识别文字与图表；TTFT 包含上传与视觉编码耗时，仅用于衡量识别效率。<b>多模态与文本的成功率、TTFT、TPOT、端到端分位数全部独立计算，不合并样本、不互相插值</b>；报告中的“文本性能”一栏只使用文本对话请求。</li>
        <li><b>请求构造</b>：按目标输入 token 数拼接背景材料与任务指令（中文约 1.5 字/token），每条请求独立，避免前缀缓存抬高吞吐。</li>
        <li><b>执行方式</b>：每个场景按设定并发同时发起请求，每路重复 N 次；并发与串行分开统计。</li>
        <li><b>成功判据</b>：接口成功率按 HTTP 2xx 判定（5xx、超时、连接断开为失败）；有效输出成功率另计，HTTP 200 但流为空视为失败，并在错误明细中记录事件数与 finish_reason。</li>
        <li><b>时延口径</b>：TTFT = 首个可见 token 时间；首字（TTFA）= 首个非思考正文 token 时间；TPOT = 首 token 之后的平均每 token 间隔；解码速度 ≈ 1000 ÷ TPOT；包间延迟 = 单条请求内最大相邻包间隔，再取 P99；端到端耗时 = 请求发出到最后一次输出，随输出长度变化，仅作参考。</li>
        <li><b>缓存口径</b>：命中率 = cached_tokens ÷ prompt_tokens，取接口 usage 返回值；用于验证前缀缓存是否生效。</li>
        <li><b>思考内容</b>：同时识别 reasoning_content、reasoning、thinking 三种思考流字段。推理模型在小 max_tokens 下可能把预算全部用于思考、没有正文，这类请求仍计入吞吐与 TTFT，但会在请求明细中标注「仅思考，无正文」。</li>
        <li><b>不做 SLO 判定</b>：报告只呈现实测指标与自基线变化，不设通过/不通过、红黄绿灯或综合评分；业务侧可自行拿数据与合同或内部标准比对。</li>
        <li><b>自基线</b>：同一模型 + 端点的历史结果用于回归对比，变化幅度小于 5% 视为持平；不用于通过/不通过判定。</li>
        <li><b>推理模式</b>：测试默认关闭推理，以观察模型直接作答的真实返回；DeepSeek / Kimi / Qwen 通过 thinking.type 或 enable_thinking 关闭。GLM-5.3 系列、Kimi K3 系列与 OpenAI 推理系列无法真正关闭思考，会按官方最低强度发送，并在报告中标注为「强制思考（无法关闭）」。开启或关不掉思考时，输出上限自动抬高（GLM / OpenAI 推理系列 ≥4096，Kimi K3 ≥16000）；自基线按推理状态分开保存。</li>
        <li><b>端到端时延</b>：随输出长度变化，报告保留 P50–P99.9 供纵向观察，但不作为跨模型判级依据。</li>
        <li><b>证据等级</b>：本报告为 B 本机实测与 C 推算结果，未包含服务端直读指标；token 统计以接口 usage 为准，缺失时标注。</li>
        </ul></div>
        """, """
        <div class="section"><h2>Appendix: Test Methodology &amp; Definitions</h2><ul class="findings">
        <li><b>Test item source</b>: covers the concurrency/capacity matrix and representative cases, corresponding to L2 and L7 layers in customer reports; when “Test multimodal recognition” is checked, L8 image/video recognition scenarios are added.</li>
        <li><b>Multimodal recognition</b>: uses the fixed images/videos in the samples folder next to the exe as inputs, sending one request per asset and asking the model to describe the content and recognize text and charts; TTFT includes upload and vision encoding time and only measures recognition efficiency. <b>Success rate, TTFT, TPOT, and end-to-end percentiles for multimodal and text are computed completely independently—samples are never merged or interpolated</b>; the “Text performance” section only uses text chat requests.</li>
        <li><b>Request construction</b>: concatenates background material and task instructions to the target input token count (about 1.5 Chinese characters per token); each request is independent to avoid prefix caching inflating throughput.</li>
        <li><b>Execution</b>: each scenario fires requests concurrently at the configured concurrency, each worker repeats N times; concurrent and serial results are reported separately.</li>
        <li><b>Success criteria</b>: API success is judged by HTTP 2xx (5xx, timeout, or connection reset are failures); valid-output success is counted separately—HTTP 200 with an empty stream counts as failure, and event count and finish_reason are recorded in error details.</li>
        <li><b>Latency definitions</b>: TTFT = time to first visible token; TTFA = time to first non-reasoning answer token; TPOT = average inter-token interval after the first token; decode speed ≈ 1000 ÷ TPOT; inter-chunk latency = maximum adjacent chunk gap within a single request, then P99; end-to-end time = from request sent to last output, varies with output length and is for reference only.</li>
        <li><b>Cache definitions</b>: hit rate = cached_tokens ÷ prompt_tokens, taken from API usage; used to verify whether prefix caching works.</li>
        <li><b>Reasoning content</b>: recognizes all three stream fields reasoning_content, reasoning, and thinking. Reasoning models with a small max_tokens may spend the whole budget on reasoning with no answer text; such requests still count toward throughput and TTFT but are marked “reasoning only, no answer text” in request details.</li>
        <li><b>No SLO judgment</b>: the report only presents measured metrics and self-baseline changes—no pass/fail, red/yellow/green lights, or overall score; users can compare the data with contracts or internal standards themselves.</li>
        <li><b>Self-baseline</b>: historical results for the same model + endpoint are used for regression comparison; changes under 5% are treated as flat and are not used for pass/fail judgments.</li>
        <li><b>Reasoning mode</b>: reasoning is off by default to observe the model's direct answers; DeepSeek / Kimi / Qwen are disabled via thinking.type or enable_thinking. GLM-5.3 series, Kimi K3 series, and OpenAI reasoning series cannot truly disable reasoning; they are sent at the vendor's minimum effort and marked “Forced reasoning (cannot be disabled)” in the report. When reasoning is on or cannot be disabled, the output limit is raised automatically (GLM / OpenAI reasoning series ≥4096, Kimi K3 ≥16000); self-baselines are saved separately by reasoning state.</li>
        <li><b>End-to-end latency</b>: varies with output length; the report keeps P50–P99.9 for longitudinal observation but not for cross-model grading.</li>
        <li><b>Evidence grade</b>: this report contains B local measurements and C estimates, with no direct server-side readings; token counts follow API usage and are marked when missing.</li>
        </ul></div>
        """);

        var capacitySection = new StringBuilder();
        if (capacityResults.Count > 0)
        {
            capacitySection.Append("<div class=\"section\"><h2>" + Loc.T("容量与 TPM（定时长）", "Capacity &amp; TPM (Timed Duration)") + "</h2>");
            capacitySection.Append("<p class=\"note-line\">" + Loc.T("按设定时长持续加压。TPM = 成功请求的（prompt + completion）tokens ÷ 实际时长 × 60；" +
                                   "RPM = 请求数 ÷ 实际时长 × 60；峰值取 60 秒滑动窗口（不足 60 秒按实际窗口折算）。失败请求不贡献 token，但占用时长。",
                "Applies sustained load for the configured duration. TPM = tokens (prompt + completion) of successful requests ÷ actual duration × 60; " +
                "RPM = requests ÷ actual duration × 60; peaks use a 60-second sliding window (scaled to the actual window if shorter than 60 seconds). Failed requests contribute no tokens but occupy time.") + "</p>");
            capacitySection.Append("<div class=\"table-scroll\" tabindex=\"0\">");
            capacitySection.Append(Table(new[]
            {
                Loc.T("场景", "Scenario"), Loc.T("并发", "Concurrency"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"), Loc.T("时长", "Duration"), Loc.T("TPM（计费）", "TPM (billed)"), Loc.T("输出 TPM", "Output TPM"),
                Loc.T("RPM（成功）", "RPM (success)"), Loc.T("峰值 RPM", "Peak RPM"), Loc.T("峰值 TPM", "Peak TPM"), Loc.T("平均耗时", "Avg latency"), "P95",
            }, capacityResults.Select(r => new[]
            {
                $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                $"<td class=\"num\">{StressService.ConcurrencyOf(r.Scenario)}</td>",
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
            }), extraClass: "load-table", sortButtons: false));
            capacitySection.Append("</div>");
            capacitySection.Append("</div>");
        }

        var cacheSection = new StringBuilder();
        if (cacheResults.Count > 0)
        {
            cacheSection.Append("<div class=\"section\"><h2>" + Loc.T("缓存命中（D 组，串行 &gt;1s 间隔）", "Cache Hits (Group D, serial, &gt;1s interval)") + "</h2>");
            cacheSection.Append("<p class=\"note-line\">" + Loc.T("实测命中率 = cached_tokens ÷ prompt_tokens；理论命中率 = 共享前缀 token ÷ 平均 prompt token。判据：D1/D2 ≥ 理论值 − 2 个百分点，D3 应接近 0。",
                "Measured hit rate = cached_tokens ÷ prompt_tokens; theoretical hit rate = shared prefix tokens ÷ average prompt tokens. Criteria: D1/D2 ≥ theoretical value − 2 percentage points; D3 should be near 0.") + "</p>");
            cacheSection.Append(Table(new[] { Loc.T("场景", "Scenario"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"), Loc.T("实测命中率", "Measured hit rate"), Loc.T("理论命中率", "Theoretical hit rate"), Loc.T("差值(百分点)", "Delta (pp)"), Loc.T("判定", "Verdict") },
                cacheResults.Select(r =>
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
                })));
            cacheSection.Append("</div>");
        }

        var mmList = mmResults;
        var mmSection = new StringBuilder();
        if (mmList.Count > 0)
        {
            mmSection.Append("<div class=\"section\"><h2>" + Loc.T("多模态识别（可选，独立统计）", "Multimodal Recognition (optional, separate statistics)") + "</h2>");
            mmSection.Append("<p class=\"note-line\">" + Loc.T("素材来自 exe 同目录 samples 文件夹（随程序自动释放）。成功判据：HTTP 2xx 且返回可见正文；" +
                             "TTFT 包含文件上传与视觉编码耗时，用于衡量模型对图片/视频内容的识别效率。" +
                             "本节数据与文本性能完全分开，不与文本分位数混算。",
                "Assets come from the samples folder next to the exe (extracted automatically with the app). Success criteria: HTTP 2xx with visible answer text; " +
                "TTFT includes file upload and vision encoding time and measures how efficiently the model recognizes image/video content. " +
                "Data in this section is completely separate from text performance and is not mixed with text percentiles.") + "</p>");
            mmSection.Append(Table(new[] { Loc.T("总体", "Overall"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"), Loc.T("失败率", "Failure rate"), "TTFT P50", "TTFT P90", "TTFT P99", "TPOT P50", Loc.T("解码 P50", "Decode P50"), Loc.T("端到端 P50", "E2E P50") },
                new[]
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
                }));
            mmSection.Append("<h3>" + Loc.T("按场景", "By Scenario") + "</h3>");
            mmSection.Append(Table(new[] { Loc.T("场景", "Scenario"), Loc.T("请求数", "Requests"), Loc.T("成功", "Success"), Loc.T("失败率", "Failure rate"), Loc.T("平均耗时", "Avg latency"), "TTFT P50", "TTFT P99", Loc.T("解码 tok/s", "Decode tok/s"), Loc.T("说明", "Description") },
                mmList.Select(r => new[]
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
                })));
            mmSection.Append("</div>");
        }

        var riskSection = new StringBuilder();
        if (risks.Count > 0)
        {
            riskSection.Append("<div class=\"section\"><h2>" + Loc.T("一、关键风险", "I. Key Risks") + "</h2><ul class=\"risks\">");
            foreach (var (isRed, text) in risks.Take(4))
                riskSection.Append($"<li{(isRed ? " class=\"red\"" : "")}>{Esc(text)}</li>");
            riskSection.Append("</ul></div>");
        }
        var detailSections =
            "<details class=\"fold\"><summary>" + Loc.T("测试配置与口径", "Test Configuration &amp; Definitions") + "</summary>" + configSection + methodology + "</details>" +
            "<details class=\"fold\"><summary>" + Loc.T("并发 / 容量、缓存与多模态", "Concurrency / Capacity, Cache &amp; Multimodal") + "</summary>" +
            l2Section + capacitySection + cacheSection + mmSection + "</details>" +
            "<details class=\"fold\"><summary>" + Loc.T("时延、轮间稳定性、自基线与错误", "Latency, Round Stability, Self-Baseline &amp; Errors") + "</summary>" +
            latencySection + roundsSection + baselineSection + statusSection + "</details>" +
            "<details class=\"fold\"><summary>" + Loc.T("代表性用例", "Representative Cases") + "</summary>" + casesSection + "</details>";
        var body = hero + cards + riskSection + banner + scenarioSection + detailSections;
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
        sb.AppendLine("# " + Loc.T("大模型 API 并发测试报告", "LLM API Concurrency Test Report")).AppendLine();
        sb.AppendLine(Loc.F("**Base URL**：`{0}`　|　**协议**：{1}　|　**时间**：{2:yyyy-MM-dd HH:mm:ss}",
            "**Base URL**: `{0}` | **Protocol**: {1} | **Time**: {2:yyyy-MM-dd HH:mm:ss}", baseUrl, protocol, time));
        sb.AppendLine();
        sb.AppendLine(Loc.F("**模型**：{0} 个　|　**档位**：{1} 个",
            "**Models**: {0} | **Levels**: {1}", modelCount, results.Count));
        sb.AppendLine();
        sb.AppendLine("| " + Loc.T("配置", "Setting") + " | " + Loc.T("说明", "Description") + " |");
        sb.AppendLine("| --- | --- |");
        sb.Append(LoadConfigMarkdown(options, maxTokens, profileName, reasoningLabel));
        sb.AppendLine();
        sb.AppendLine(Loc.T("> 口径：各档串行执行，全部结束后统计。QPS = 总请求数 ÷ 总墙钟（各档墙钟之和）；",
            "> Definitions: levels run serially and are summarized after all finish. QPS = total requests ÷ total wall clock (sum of per-level wall clocks);"));
        sb.AppendLine(Loc.T("> P95 需 ≥20 个成功样本、P99 需 ≥100 个，样本不足显示为 —；",
            "> P95 requires ≥20 and P99 requires ≥100 successful samples; insufficient samples show as —;"));
        sb.AppendLine(Loc.T("> TTFT 是第一个非空输出 token（思考流式返回时含思考），不是第一条可见正文。",
            "> TTFT is the first non-empty output token (including streamed reasoning), not the first visible answer text."));
        if (stopReason.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine(Loc.F("> 阶梯提前停止：{0}", "> Ladder stopped early: {0}", stopReason));
        }
        sb.AppendLine();
        sb.AppendLine(Loc.T(
            "| 模型 | 模式 | 并发 | 请求/成功 | 成功率 | QPS | RPM(成功) | TPM(计费) | 输出 TPM | 输出 tok/s | TTFT P50 | TTFT P90 | TTFT P95 | TTFT P99 | TPOT P50 | 单请求 tok/s | TPS P95 | TPS P99 | 平均在途 | 时长 P90 | 429 |",
            "| Model | Mode | Concurrency | Requests/Success | Success Rate | QPS | RPM (success) | TPM (billed) | Output TPM | Output tok/s | TTFT P50 | TTFT P90 | TTFT P95 | TTFT P99 | TPOT P50 | Per-request tok/s | TPS P95 | TPS P99 | Avg in-flight | Duration P90 | 429 |"));
        sb.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var r in results)
        {
            sb.AppendLine($"| {r.Model} | {ModeText(r.Mode)} | {r.Concurrency} | {r.Planned}/{r.Success} | {r.SuccessRate:F1}% | " +
                          $"{r.Qps:F2} | {r.SuccessRpm:F0} | {Num(r.Tpm)} | {Num(r.OutputTpm)} | {r.OutputTps:F1} | {Num(r.TtftP50)} | {Num(r.TtftP90)} | " +
                          $"{Num(ConcurrencyService.DisplayP95(r))} | {Num(ConcurrencyService.DisplayP99(r))} | " +
                          $"{Num(r.TpotP50)} | {ShowNum(r.TpsP50)} | {Num(r.TpsP95)} | {Num(r.TpsP99)} | " +
                          $"{r.AvgInflight:F2} | {Num(r.DurationP90)} | {r.Throttled} |");
        }
        sb.AppendLine();
        sb.AppendLine(Loc.T("### RPM / TPM 汇总", "### RPM / TPM Summary"));
        sb.AppendLine(Loc.T("| 模型 | 平均 RPM(成功) | 平均 TPM(计费) | 平均输出 TPM | 峰值 RPM | 峰值 TPM | 峰值输出 TPM | usage 覆盖 |",
            "| Model | Avg RPM (success) | Avg TPM (billed) | Avg Output TPM | Peak RPM | Peak TPM | Peak Output TPM | usage coverage |"));
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var group in results.GroupBy(r => r.Model))
        {
            var rows = group.ToList();
            var seconds = rows.Sum(x => x.WallMs) / 1000.0;
            var ok = rows.Sum(x => x.Success);
            var usage = rows.Sum(x => x.UsageSamples);
            var input = rows.Sum(x => x.InputTokens);
            var output = rows.Sum(x => x.OutputTokens);
            double? avgTpm = seconds > 0 && usage > 0 ? (input + output) * 60.0 / seconds : null;
            double? avgOutTpm = seconds > 0 && usage > 0 ? output * 60.0 / seconds : null;
            double? peakTpm = usage > 0 ? rows.Max(x => x.PeakTpm) : null;
            double? peakOutTpm = usage > 0 ? rows.Max(x => x.PeakOutputTpm) : null;
            sb.AppendLine($"| {group.Key} | {(seconds > 0 ? (ok * 60.0 / seconds).ToString("F0") : "—")} | {Num(avgTpm)} | " +
                          $"{Num(avgOutTpm)} | {Num(rows.Max(x => x.PeakRpm))} | {Num(peakTpm)} | {Num(peakOutTpm)} | " +
                          $"{(ok > 0 ? usage * 100.0 / ok : 0):F0}% |");
        }
        sb.AppendLine(Loc.T("> RPM = 成功请求 ÷ 总墙钟 × 60；TPM =（输入 + 输出 token）÷ 总墙钟 × 60；峰值取 60 秒滑动窗口，不足 60 秒按实际窗口折算。",
            "> RPM = successful requests ÷ total wall clock × 60; TPM = (input + output tokens) ÷ total wall clock × 60; peaks use a 60-second sliding window, scaled to the actual window if shorter than 60 seconds."));
        if (results.Any(r => r.ErrorSummary.Length > 0))
        {
            sb.AppendLine();
            sb.AppendLine(Loc.T("## 失败分布", "## Failure Distribution"));
            foreach (var r in results.Where(r => r.ErrorSummary.Length > 0))
                sb.AppendLine(Loc.F("- **{0}**（{1} {2}）：{3}", "- **{0}** ({1} {2}): {3}",
                    r.Model, ModeText(r.Mode), r.Concurrency, r.ErrorSummary));
        }

        if (stopReason.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine(Loc.F("> 阶梯提前停止：{0}", "> Ladder stopped early: {0}", stopReason));
        }
        sb.AppendLine();
        sb.AppendLine(Loc.T("> 说明：报告只呈现实测数据，不设 SLO 或通过/不通过判定；P95 需 ≥20、P99 需 ≥100 个成功样本。",
            "> Note: the report only presents measured data and makes no SLO or pass/fail judgment; P95 requires ≥20 and P99 requires ≥100 successful samples."));
        return sb.ToString();
    }

    public static string ConcurrencyHtml(string baseUrl, string protocol,
        LoadOptions options, int maxTokens, string profileName, string reasoningLabel,
        DateTime time, IReadOnlyList<LevelResult> results, string stopReason = "")
    {
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var modelCount = results.Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var totalRequests = results.Sum(r => r.Planned);
        var success = results.Sum(r => r.Success);
        var totalInput = results.Sum(r => r.InputTokens);
        var totalTokens = results.Sum(r => r.OutputTokens);
        var usageSamples = results.Sum(r => r.UsageSamples);
        var wall = results.Sum(r => r.WallMs) / 1000.0;
        var avgQps = wall > 0 ? totalRequests / wall : 0;
        var avgRpm = wall > 0 ? totalRequests * 60.0 / wall : 0;
        var avgSuccessRpm = wall > 0 ? success * 60.0 / wall : 0;
        double? avgTpm = wall > 0 && usageSamples > 0 ? (totalInput + totalTokens) * 60.0 / wall : null;
        double? avgOutputTpm = wall > 0 && usageSamples > 0 ? totalTokens * 60.0 / wall : null;
        var windowNote = wall > 0 && wall < 60
            ? Loc.T("本次不足 60 秒，速率为折算值", "Under 60 seconds; rates are prorated")
            : Loc.T("60 秒窗口", "60-second window");

        var primaryCards = string.Concat(
            Card(Loc.T("成功请求", "Successful Requests"), success.ToString(), $"/ {totalRequests}",
                Loc.F("{0} 个模型 · {1} 个档位", "{0} models · {1} levels", modelCount, results.Count), "primary"),
            Card(Loc.T("综合 QPS", "Overall QPS"), avgQps.ToString("F2"), "req/s", Loc.T("总请求 ÷ 总墙钟（各档合计）", "Total requests ÷ total wall clock (all levels)"), "primary"),
            Card(Loc.T("综合 RPM", "Overall RPM"), avgRpm.ToString("F0"), "req/min",
                Loc.F("成功 {0:F0}；{1}", "Success {0:F0}; {1}", avgSuccessRpm, windowNote), "primary"),
            Card(Loc.T("综合 TPM", "Overall TPM"), avgTpm?.ToString("F0") ?? "—", "tok/min",
                usageSamples > 0 ? Loc.F("输入+输出；输出 {0:F0}", "Input+output; output {0:F0}", avgOutputTpm) : Loc.T("usage 缺失，不可用", "usage missing, unavailable"), "primary"));
        var cards = $"<div class=\"cards cards-primary\">{primaryCards}</div>";

        var tableRows = new List<string[]>();
        foreach (var r in results)
        {
            tableRows.Add(new[]
            {
                $"<td title=\"{Esc(r.Model)}\"><span class=\"model-cell\">{Esc(ShortModel(r.Model))}</span></td>",
                $"<td>{Esc(ModeText(r.Mode))}</td>",
                $"<td class=\"num\">{r.Concurrency}</td>",
                $"<td class=\"num\">{r.Planned}/{r.Success}</td>",
                $"<td class=\"num\">{r.SuccessRate:F1}%</td>",
                $"<td class=\"num\">{r.Qps:F2}</td>",
                $"<td class=\"num\">{r.SuccessRpm:F0}</td>",
                $"<td class=\"num\">{Num(r.Tpm)}</td>",
                $"<td class=\"num\">{Num(r.OutputTpm)}</td>",
                $"<td class=\"num\">{r.OutputTps:F1}</td>",
                $"<td class=\"num\">{Num(r.TtftP50)}</td>",
                $"<td class=\"num\">{Num(r.TtftP90)}</td>",
                $"<td class=\"num\">{Num(ConcurrencyService.DisplayP95(r))}</td>",
                $"<td class=\"num\">{Num(ConcurrencyService.DisplayP99(r))}</td>",
                $"<td class=\"num\">{Num(r.TpotP50)}</td>",
                $"<td class=\"num\">{ShowNum(r.TpsP50)}</td>",
                $"<td class=\"num\">{Num(r.TpsP95)}</td>",
                $"<td class=\"num\">{Num(r.TpsP99)}</td>",
                $"<td class=\"num\">{r.AvgInflight:F2}</td>",
                $"<td class=\"num\">{Num(r.DurationP90)}</td>",
                $"<td class=\"num\">{r.Throttled}</td>",
            });
        }
        var summaryRows = results.Select(r => new[]
        {
            $"<td title=\"{Esc(r.Model)}\"><span class=\"model-cell\">{Esc(ShortModel(r.Model))}</span></td>",
            $"<td class=\"num\">{r.Concurrency}</td>",
            $"<td class=\"num\">{r.Planned}/{r.Success}</td>",
            $"<td class=\"num\">{Num(ConcurrencyService.DisplayP95(r), " ms")}</td>",
            $"<td>{(r.Throttled > 0 ? $"<span class=\"tag err\">429×{r.Throttled}</span>" : r.SuccessRate < 100 ? $"<span class=\"tag err\">{Loc.F("失败 {0}", "Failed {0}", r.Failed)}</span>" : "<span class=\"tag ok\">" + Loc.T("正常", "Normal") + "</span>")}</td>",
        });
        var summaryTable = Table(new[] { Loc.T("模型", "Model"), Loc.T("~并发", "~Concurrency"), Loc.T("~请求/成功", "~Requests/Success"), "~TTFT P95", Loc.T("结果", "Result") },
            summaryRows, extraClass: "load-table", sortButtons: false);
        var fullTable = Table(new[]
        {
            Loc.T("模型", "Model"), Loc.T("模式", "Mode"), Loc.T("并发", "Concurrency"), Loc.T("请求/成功", "Requests/Success"), Loc.T("成功率", "Success Rate"), "QPS", Loc.T("RPM（成功）", "RPM (success)"), Loc.T("TPM（计费）", "TPM (billed)"), Loc.T("输出 TPM", "Output TPM"),
            Loc.T("输出 tok/s", "Output tok/s"), "TTFT P50", "TTFT P90", "TTFT P95", "TTFT P99", "TPOT P50", Loc.T("单请求 tok/s", "Per-request tok/s"),
            "TPS P95", "TPS P99", Loc.T("平均在途", "Avg in-flight"), Loc.T("时长 P90", "Duration P90"), "429",
        }, tableRows, extraClass: "load-table load-full", sortButtons: false);
        var resultTable = summaryTable +
            "<details class=\"fold\"><summary>" + Loc.T("查看完整指标", "View full metrics") + "</summary>" + fullTable + "</details>";

        var errors = results.Where(r => r.ErrorSummary.Length > 0).ToList();
        var errorSection = errors.Count == 0 ? "" : $"""
        <div class="section"><h2>{Loc.T("失败分布", "Failure Distribution")}</h2><ul class="risks">
        {string.Concat(errors.Select(r => $"<li class=\"red\"><b>{Esc(r.Model)}</b>" + Loc.F("（{0} {1}）：{2}", " ({0} {1}): {2}", Esc(ModeText(r.Mode)), r.Concurrency, Esc(r.ErrorSummary)) + "</li>"))}
        </ul></div>
        """;
        var stopNote = stopReason.Length == 0 ? ""
            : "<p class=\"note-line\"><b>" + Loc.T("阶梯提前停止：", "Ladder stopped early: ") + "</b>" + Esc(stopReason) + "</p>";

        var rateRows = results.GroupBy(r => r.Model).Select(group =>
        {
            var rows = group.ToList();
            var seconds = rows.Sum(x => x.WallMs) / 1000.0;
            var ok = rows.Sum(x => x.Success);
            var usage = rows.Sum(x => x.UsageSamples);
            var input = rows.Sum(x => x.InputTokens);
            var output = rows.Sum(x => x.OutputTokens);
            double? avgTpm = seconds > 0 && usage > 0 ? (input + output) * 60.0 / seconds : null;
            double? avgOutTpm = seconds > 0 && usage > 0 ? output * 60.0 / seconds : null;
            double? peakTpm = usage > 0 ? rows.Max(x => x.PeakTpm) : null;
            double? peakOutTpm = usage > 0 ? rows.Max(x => x.PeakOutputTpm) : null;
            var coverage = ok > 0 ? usage * 100.0 / ok : 0;
            return new[]
            {
                $"<td title=\"{Esc(group.Key)}\"><span class=\"model-cell\">{Esc(ShortModel(group.Key))}</span></td>",
                $"<td class=\"num\">{(seconds > 0 ? (ok * 60.0 / seconds).ToString("F0") : "—")}</td>",
                $"<td class=\"num\">{Num(avgTpm)}</td>",
                $"<td class=\"num\">{Num(avgOutTpm)}</td>",
                $"<td class=\"num\">{Num(rows.Max(x => x.PeakRpm))}</td>",
                $"<td class=\"num\">{Num(peakTpm)}</td>",
                $"<td class=\"num\">{Num(peakOutTpm)}</td>",
                $"<td class=\"num\">{coverage:F0}%</td>",
            };
        }).ToList();
        var rateSection = $"""
        <div class="section"><h2>RPM / TPM</h2>
        <div class="table-scroll" tabindex="0">{Table(new[]
        {
            Loc.T("模型", "Model"), Loc.T("平均 RPM（成功）", "Avg RPM (success)"), Loc.T("平均 TPM（计费）", "Avg TPM (billed)"), Loc.T("平均输出 TPM", "Avg Output TPM"),
            Loc.T("峰值 RPM", "Peak RPM"), Loc.T("峰值 TPM", "Peak TPM"), Loc.T("峰值输出 TPM", "Peak Output TPM"), Loc.T("usage 覆盖", "usage coverage"),
        }, rateRows, extraClass: "load-table", sortButtons: false)}</div>
        <p class="note-line">{Loc.T("RPM = 成功请求数 ÷ 总墙钟 × 60；TPM（计费）=（输入 + 输出 token）÷ 总墙钟 × 60；峰值取 60 秒滑动窗口，本次不足 60 秒时按实际窗口折算。阶梯各档连续执行，峰值取各档最大值；usage 覆盖为返回 prompt_tokens 的成功请求占比，过低时 TPM 仅供参考。",
            "RPM = successful requests ÷ total wall clock × 60; TPM (billed) = (input + output tokens) ÷ total wall clock × 60; peaks use a 60-second sliding window, scaled to the actual window if this run is under 60 seconds. Ladder levels run back-to-back and peaks take the maximum across levels; usage coverage is the share of successful requests returning prompt_tokens—when low, TPM is for reference only.")}</p></div>
        """;

        var body = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>{Loc.T("大模型 API 并发测试报告", "LLM API Concurrency Test Report")}</h1>
        <div class="sub"><b>{Loc.T("Base URL：", "Base URL: ")}{Esc(baseUrl)}</b> · {Esc(LoadModeLabel(options.Mode))} · {Loc.T("成功率 / 聚合吞吐 / 时延分布", "Success rate / aggregate throughput / latency distribution")}</div>
        <div class="meta"><span>{Loc.F("生成时间 {0}", "Generated {0}", stamp)}</span><span>{Loc.F("协议 {0}", "Protocol {0}", Esc(protocol))}</span>
        <span>{Loc.F("并发 {0}", "Concurrency {0}", options.Concurrency)}</span><span>{Loc.F("{0} 个模型", "{0} models", modelCount)}</span><span>{Loc.F("{0} 个档位", "{0} levels", results.Count)}</span></div></div>
        {cards}
        {errorSection}
        <div class="section"><h2>{Loc.T("结果", "Results")}</h2>
        <div class="table-scroll" tabindex="0">{resultTable}</div>
        <p class="note-line">{Loc.T("表格较宽时可在表格内左右滚动，模型列会固定在最左侧；P95 需 ≥20、P99 需 ≥100 个成功样本。",
            "When the table is wide, scroll horizontally inside it; the model column stays pinned to the left. P95 requires ≥20 and P99 requires ≥100 successful samples.")}</p></div>
        <details class="fold"><summary>{Loc.T("测试配置与口径", "Test Configuration &amp; Definitions")}</summary>
        <div class="section"><h2>{Loc.T("测试配置", "Test Configuration")}</h2><table>
        {LoadConfigHtml(options, maxTokens, profileName, reasoningLabel)}
        </table>
        {stopNote}
        <p class="note-line">{Loc.T("各档串行执行，全部结束后统计。QPS = 总请求数 ÷ 总墙钟（各档墙钟之和），含最后一个慢请求的尾流；TTFT 为第一个非空输出 token（思考流式返回时含思考），不是第一条可见正文。",
            "Levels run serially and are summarized after all finish. QPS = total requests ÷ total wall clock (sum of per-level wall clocks), including the tail of the last slow request; TTFT is the first non-empty output token (including streamed reasoning), not the first visible answer text.")}</p></div>
        {rateSection}
        </details>
        """;
        return Page(Loc.T("大模型 API 并发测试报告", "LLM API Concurrency Test Report"), body, stamp);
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
        body.Append("<div class=\"section\"><h2>" + Loc.T("检测结果", "Check Results") + "</h2>")
            .Append(Table(new[] { Loc.T("检查项", "Check"), Loc.T("结论", "Verdict"), Loc.T("说明", "Summary"), Loc.T("证据", "Evidence") }, rows))
            .Append("</div>");

        body.Append(Loc.T("""
        <details class="fold"><summary>方法与边界</summary><div class="section"><h2>方法与边界</h2>
        <ul>
        <li><b>响应格式</b>：官方 Messages 接口应返回 type=message、id 以 msg_ 开头，usage 含 input_tokens / output_tokens；这一项只能筛掉最粗糙的转换。</li>
        <li><b>提示缓存</b>：约 2 万 token 的系统提示带 cache_control，连发两次；第一次应产生 cache_creation_input_tokens，第二次应读回相近的 cache_read_input_tokens。</li>
        <li><b>思考签名</b>：把带签名的思考块与工具调用原样回传应通过；修改签名一个字符应被 400 拒绝。篡改仍通过说明上游没有校验 Anthropic 签名。</li>
        </ul>
        <p class="muted">这三项能证明上游是否按 Anthropic 官方行为工作，<b>不能证明答你的是你选的具体档位</b>。档位需结合返回的 model 字段、账单与复杂任务表现判断。检测只是一次抽样，建议隔一段时间复测。</p>
        </div></details>
        """, """
        <details class="fold"><summary>Method &amp; Limitations</summary><div class="section"><h2>Method &amp; Limitations</h2>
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
        body.Append("<details class=\"fold\"><summary>" + Loc.T("原始响应", "Raw Responses") + "</summary><div class=\"section\">").Append(string.Concat(raw)).Append("</div></details>");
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
        var models = results.Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var prompts = results.Select(r => r.Prompt).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToList();
        var avgSeconds = ok.Where(r => r.ElapsedMs > 0).Select(r => r.ElapsedMs / 1000).DefaultIfEmpty(0).Average();
        long embeddedBytes = 0;
        var embeddedCount = 0;

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>{Loc.T("多模态生成对比报告", "Multimodal Generation Comparison Report")}</h1>
        <div class="sub">{Esc(host)} · {Loc.T("文生图 / 文生视频 · 同一提示词下的模型产出横向对比 · 图片与视频已内嵌", "Text-to-Image / Text-to-Video · side-by-side model outputs for the same prompts · images and videos embedded")}</div>
        <div class="meta"><span>{Loc.F("生成时间 {0}", "Generated {0}", stamp)}</span><span>{Loc.F("Base URL {0}", "Base URL {0}", Esc(baseUrl))}</span>
        <span>{Loc.F("{0} 个模型", "{0} models", models.Count)}</span><span>{Loc.F("{0} 次成功 / {1} 次失败", "{0} succeeded / {1} failed", ok.Count, bad.Count)}</span></div></div>
        """;

        var overviewRows = new List<string[]>();
        var gallery = new StringBuilder();

        foreach (var r in results)
        {
            var kind = r.Kind == "video" ? Loc.T("文生视频", "Text-to-Video") : Loc.T("文生图", "Text-to-Image");
            var param = r.Kind == "video"
                ? $"{r.Size} · {r.Seconds?.ToString() ?? "?"} s"
                : $"{r.Size} · " + Loc.F("{0} 张", "{0} images", r.Files.Count);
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

            overviewRows.Add(new[]
            {
                $"<td><code>{Esc(r.Model)}</code></td>",
                $"<td><span class=\"pill\">{kind}</span></td>",
                $"<td class=\"num\">{Esc(param)}</td>",
                $"<td class=\"num\">{r.ElapsedMs / 1000:F1} s</td>",
                $"<td>{r.At:HH:mm:ss}</td>",
                $"<td>{(r.Ok ? "<span class=\"tag ok\">" + Loc.T("成功", "Success") + "</span>" : "<span class=\"tag err\">" + Loc.T("失败", "Failed") + "</span>")}</td>",
            });

            gallery.Append($"""
            <div class="shot">
              <div class="shot-head"><div class="shot-model">{Esc(r.Model)}</div>
                {(r.Ok ? "<span class=\"tag ok\">" + Loc.T("成功", "Success") + "</span>" : "<span class=\"tag err\">" + Loc.T("失败", "Failed") + "</span>")}</div>
              <div class="shot-media">{media}</div>
              <div class="shot-meta"><span>{kind}</span><span>{Esc(param)}</span><span>{Loc.F("耗时 {0:F1} s", "Elapsed {0:F1} s", r.ElapsedMs / 1000.0)}</span><span>{r.At:yyyy-MM-dd HH:mm:ss}</span></div>
              <details><summary>{Loc.T("查看提示词", "View prompt")}</summary><pre class="prompt">{Esc(r.Prompt)}</pre></details>
            </div>
            """);
        }

        var cards = string.Concat(
            Card(Loc.T("生成记录", "Generations"), results.Count.ToString(), Loc.T("次", "runs"),
                Loc.F("成功 {0} · 失败 {1}", "{0} succeeded · {1} failed", ok.Count, bad.Count)),
            Card(Loc.T("覆盖模型", "Models Covered"), models.Count.ToString(), Loc.T("个", ""),
                models.Count > 0 ? string.Join(Loc.T("、", ", "), models.Take(2)) : "—"),
            Card(Loc.T("提示词", "Prompts"), prompts.Count.ToString(), Loc.T("条", ""), Loc.T("用于横向对比", "Used for side-by-side comparison")),
            Card(Loc.T("平均耗时", "Avg Elapsed"), avgSeconds.ToString("F1"), "s", Loc.T("含排队与下载", "Includes queuing and download")),
            Card(Loc.T("内嵌媒体", "Embedded Media"), (embeddedBytes / 1024.0 / 1024.0).ToString("F1"), "MB",
                Loc.F("{0} 个文件 · base64", "{0} files · base64", embeddedCount)),
            Card(Loc.T("文生图 / 视频", "Text-to-Image / Video"), $"{ok.Count(r => r.Kind != "video")} / {ok.Count(r => r.Kind == "video")}",
                Loc.T("条", ""), Loc.T("按成功记录统计", "Counted from successful records")));

        var configRows = new List<string[]>
        {
            new[] { "<b>Base URL</b>", $"<code>{Esc(baseUrl)}</code>" },
            new[] { "<b>" + Loc.T("记录范围", "Record scope") + "</b>", Loc.T("本次会话内「多模态模型测试」页的全部生成结果", "All generation results from the “Multimodal Model Test” page in this session") },
            new[] { "<b>" + Loc.T("对比方式", "Comparison method") + "</b>", Loc.T("同一提示词下不同模型 / 不同参数的实际产出，直接查看画面与镜头感受", "Actual outputs from different models / parameters under the same prompts; inspect visuals and camera feel directly") },
            new[] { "<b>" + Loc.T("媒体内嵌", "Media embedding") + "</b>", Loc.T("图片与视频以 base64 内嵌，报告为单文件，可离线转发", "Images and videos are embedded as base64; the report is a single file that can be forwarded offline") },
        };
        var configSection = $"<div class=\"section\"><h2>{Loc.T("附录：报告说明", "Appendix: Report Notes")}</h2>{Table(Array.Empty<string>(), configRows, false)}</div>";

        var overviewSection = new StringBuilder("<div class=\"section\"><h2>" + Loc.T("一、生成记录总览", "I. Generation Records Overview") + "</h2>");
        overviewSection.Append(Table(new[] { Loc.T("模型", "Model"), Loc.T("类型", "Type"), Loc.T("参数", "Parameters"), Loc.T("耗时", "Elapsed"), Loc.T("时间", "Time"), Loc.T("结果", "Result") }, overviewRows));
        if (bad.Count > 0)
        {
            overviewSection.Append("<h3>" + Loc.T("失败详情", "Failure Details") + "</h3>")
                .Append(Table(new[] { Loc.T("模型", "Model"), Loc.T("类型", "Type"), Loc.T("状态码", "Status Code"), Loc.T("错误", "Error") }, bad.Select(r => new[]
                {
                    $"<code>{Esc(r.Model)}</code>", r.Kind == "video" ? Loc.T("文生视频", "Text-to-Video") : Loc.T("文生图", "Text-to-Image"),
                    r.StatusCode?.ToString() ?? "—", Esc(ApiClient.Truncate(r.Error ?? Loc.T("失败", "Failed"), 220)),
                })));
        }
        overviewSection.Append("</div>");

        var gallerySection = $"<div class=\"section\"><h2>{Loc.T("二、产出对比", "II. Output Comparison")}</h2><div class=\"media-grid\">{gallery}</div></div>";

        var promptSection = new StringBuilder("<div class=\"section\"><h2>" + Loc.T("附录：提示词", "Appendix: Prompts") + "</h2>");
        if (prompts.Count == 0)
            promptSection.Append("<p>" + Loc.T("未记录提示词。", "No prompts recorded.") + "</p>");
        foreach (var p in prompts)
            promptSection.Append($"<pre class=\"prompt\">{Esc(p)}</pre>");
        promptSection.Append("</div>");

        var method = Loc.T("""
        <div class="section"><h2>附录：口径说明</h2><ul class="findings">
        <li><b>产出比较</b>：画面构图、主体一致性、光影与风格、视频运镜与时长感知，建议逐条打开对比。</li>
        <li><b>耗时</b>：从提交请求到文件保存完成，视频包含排队与轮询时间。</li>
        <li><b>媒体格式</b>：按文件头识别 png/jpg/webp/gif 与 mp4/webm，统一 base64 内嵌。</li>
        <li><b>失败记录</b>：失败仅记录网关返回的错误，不参与画面评价。</li>
        </ul></div>
        """, """
        <div class="section"><h2>Appendix: Definitions</h2><ul class="findings">
        <li><b>Output comparison</b>: composition, subject consistency, lighting and style, camera movement and perceived duration for videos; open each item for comparison.</li>
        <li><b>Elapsed</b>: from request submission to file saved; for videos it includes queuing and polling time.</li>
        <li><b>Media format</b>: png/jpg/webp/gif and mp4/webm are detected by file header and embedded uniformly as base64.</li>
        <li><b>Failed records</b>: failures only record errors returned by the gateway and are not part of visual evaluation.</li>
        </ul></div>
        """);

        var body = hero + $"<div class=\"cards cards-3\">{cards}</div>" + overviewSection +
                   "<details class=\"fold\"><summary>" + Loc.T("产出对比（图片 / 视频）", "Output Comparison (Image / Video)") + "</summary>" + gallerySection + "</details>" +
                   "<details class=\"fold\"><summary>" + Loc.T("报告说明、提示词与口径", "Report Notes, Prompts &amp; Definitions") + "</summary>" + configSection + promptSection + method + "</details>";
        return Page(Loc.T("多模态生成对比报告", "Multimodal Generation Comparison Report") + $" · {host} · {stamp}", body, stamp);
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
