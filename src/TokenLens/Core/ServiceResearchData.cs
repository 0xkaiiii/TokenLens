namespace MultimodalTool.Core;

/// <summary>报告附录里展示的调研文本（中英双语，渲染时按当前语言取用）。</summary>
public sealed record ResearchText(string Zh, string En)
{
    public string Value => Loc.IsEnglish ? En : Zh;
}

/// <summary>单个场景体验要求的依据与置信度说明。</summary>
public sealed record ScenarioStandardNote(
    string Key,
    ResearchText Basis,
    ResearchText Confidence,
    string[] SourceIds);

/// <summary>单个场景内置缓存命中率的依据与置信度说明。</summary>
public sealed record ScenarioCacheNote(
    string Key,
    ResearchText Basis,
    ResearchText Confidence,
    string[] SourceIds);

/// <summary>行业公开数据的一条结构化记录。</summary>
public sealed record BenchmarkRow(
    ResearchText Metric,
    ResearchText Condition,
    ResearchText Value,
    string SourceId);

/// <summary>行业数据与体验要求的来源。</summary>
public sealed record ResearchSource(
    string Id,
    string Title,
    string Publisher,
    string Url,
    ResearchText Note);

/// <summary>
/// 模型服务能力评估报告“概念解释与行业参考数据”使用的结构化调研数据。
/// </summary>
public static class ServiceResearchData
{
    public static readonly IReadOnlyList<ResearchSource> Sources = new[]
    {
        new ResearchSource("nng", "Response Times: The 3 Important Limits", "Nielsen Norman Group",
            "https://www.nngroup.com/articles/response-times-3-important-limits/",
            new ResearchText("0.1s 感觉即时；1s 内保持思路连续；10s 是注意力上限，超过需进度提示。",
                "0.1s feels instantaneous; 1s keeps the flow of thought; 10s is the attention limit and needs progress feedback beyond it.")),
        new ResearchSource("mlperf", "Llama 2 70B: An MLPerf Inference Benchmark for Large Language Models",
            "MLCommons",
            "https://mlcommons.org/2024/03/mlperf-llama2-70b",
            new ResearchText("以成人阅读速度为依据，Server 场景要求 TTFT ≤ 2s、TPOT ≤ 200ms（约 5 token/s）。",
                "Based on typical adult reading speed, the Server scenario requires TTFT ≤ 2s and TPOT ≤ 200ms (~5 token/s).")),
        new ResearchSource("mlperf_rules", "MLPerf Inference Rules (inference_rules.adoc)", "MLCommons",
            "https://github.com/mlcommons/inference_policies/blob/master/inference_rules.adoc",
            new ResearchText("Interactive 档位示例：Llama2-70B 450ms/40ms（25 tok/s）、Llama3.1-8B 500ms/30ms（33.3 tok/s）、GPT-OSS-120B 2000ms/20ms（50 tok/s）、DeepSeek-R1 1500ms/15ms（66.7 tok/s）；Server/Conversational 约 5–12.5 tok/s。",
                "Interactive examples: Llama2-70B 450ms/40ms (25 tok/s), Llama3.1-8B 500ms/30ms (33.3 tok/s), GPT-OSS-120B 2000ms/20ms (50 tok/s), DeepSeek-R1 1500ms/15ms (66.7 tok/s); Server/Conversational about 5–12.5 tok/s.")),
        new ResearchSource("arxiv", "Practitioners' Expectations on Code Completion (arXiv:2301.03846)",
            "Wang et al. / arXiv",
            "https://arxiv.org/abs/2301.03846",
            new ResearchText("599 名从业者调研：200ms 内返回 token 级补全可满足 85%；仅 4% 愿意等待语句级补全超过 5s。",
                "Survey of 599 practitioners: token-level completion within 200ms satisfies 85%; only 4% would wait more than 5s for statement-level completion.")),
        new ResearchSource("redis", "Streaming LLM Responses: Make Your AI App Feel Fast", "Redis",
            "https://redis.io/blog/streaming-llm-responses/",
            new ResearchText("首个 token 在 1–2 秒内出现，即使完整回答需要 10–15 秒，用户也会边读边等。",
                "When the first token arrives within one or two seconds, users read along even if the full response takes 10–15 seconds.")),
        new ResearchSource("openrouter", "State of AI 2026", "OpenRouter",
            "https://openrouter.ai/state-of-ai/2026",
            new ResearchText("覆盖 3.13 千万亿 token、2,093 亿次请求；数据文件 state-of-ai-2026.json，图 III.4 / III.5 / V.5。",
                "Based on 3.13 quadrillion tokens and 209.3 billion requests; data file state-of-ai-2026.json, figures III.4 / III.5 / V.5.")),
        new ResearchSource("datadog", "State of AI Engineering 2026", "Datadog",
            "https://www.datadoghq.com/state-of-ai-engineering/",
            new ResearchText("全行业 LLM trace 统计；Fact 4（系统提示词占比）与 Fact 5（每请求中位 token 用量）。",
                "Cross-customer LLM trace study; Fact 4 (system-prompt share) and Fact 5 (median token usage per request).")),
        new ResearchSource("artificialanalysis", "Models Leaderboard — Output Speed", "Artificial Analysis",
            "https://artificialanalysis.ai/leaderboards/models",
            new ResearchText("2026-12-29 抓取 194 个带 outputSpeed 数据的模型：P10 66.2 / 中位 120.4 / P75 176.5 / P90 242.3 tok/s；≥60 占 91%，≥120 占 50%；主流 Flash 模型 121–333 tok/s。",
                "Fetched 2026-12-29: 194 models with outputSpeed data; P10 66.2 / median 120.4 / P75 176.5 / P90 242.3 tok/s; 91% ≥60 and 50% ≥120; mainstream Flash models 121–333 tok/s.")),
        new ResearchSource("tokenusage", "tokenusage.dev — Nerf Watch 输出速度", "tokenusage.dev",
            "https://tokenusage.dev/",
            new ResearchText("每日在 4 个固定任务上统计输出 token ÷ 完成时间；2026-12-19 数据：Claude Haiku 5.5 240、Gemini 4 Hydrogen 230、GLM-5.3 220、DeepSeek V4 Pro 93、GPT-6.1 Sol 49 tok/s。",
                "Daily output tokens ÷ completion time across 4 fixed tasks; 2026-12-19: Claude Haiku 5.5 240, Gemini 4 Hydrogen 230, GLM-5.3 220, DeepSeek V4 Pro 93, GPT-6.1 Sol 49 tok/s.")),
    };

    /// <summary>场景体验要求的依据、置信度与引用来源；出字速度统一按 60 tok/s 基本门槛。</summary>
    public static readonly IReadOnlyList<ScenarioStandardNote> ScenarioNotes = new[]
    {
        new ScenarioStandardNote("chat",
            new ResearchText("1 秒内保持思路连续，2 秒是 MLPerf Server 基准；流式输出让 5–10 秒的总回答也可接受；出字速度按当前模型 P10 附近取 60 token/s 作为基本流畅门槛。",
                "1s keeps the flow of thought; 2s is the MLPerf Server baseline; streaming makes a 5–10s total answer acceptable; 60 token/s is used as the basic fluid-reading threshold near the current model P10."),
            new ResearchText("高", "High"),
            new[] { "nng", "mlperf", "mlperf_rules", "redis", "artificialanalysis" }),
        new ScenarioStandardNote("office",
            new ResearchText("首字对齐 MLPerf Server ≤2 秒基准；出字速度按当前模型 P10（约 66 token/s）取 60 token/s 基本门槛，适合边生成边读。",
                "First token aligned with the MLPerf Server ≤2s baseline; output speed uses 60 token/s as the basic threshold near the current model P10 (~66 token/s), suitable for reading while generating."),
            new ResearchText("高", "High"),
            new[] { "mlperf", "redis", "artificialanalysis" }),
        new ScenarioStandardNote("rag",
            new ResearchText("端到端包含检索与重排（常见 0.5–1.5 秒），生成首字控制在约 1.5–2 秒、端到端 3 秒内；出字速度按 60 token/s 基本门槛。",
                "End-to-end includes retrieval and reranking (typically 0.5–1.5s); generation first token within ~1.5–2s and end-to-end within 3s; output speed uses the 60 token/s basic threshold."),
            new ResearchText("中高", "Medium-High"),
            new[] { "nng", "mlperf", "redis", "artificialanalysis" }),
        new ScenarioStandardNote("coding",
            new ResearchText("32K 长上下文代码问答；IDE 行内补全是另一种交互，需 200ms 级（200ms 满足 85%，仅 4% 愿意等 >5 秒）；出字速度非 Flash 模型也按 60 token/s 基本门槛。",
                "Long-context (32K) code Q&A; inline IDE completion is a different interaction requiring ~200ms (200ms satisfies 85%; only 4% would wait >5s); output speed uses the 60 token/s basic threshold so non-Flash coding models can also qualify."),
            new ResearchText("中高", "Medium-High"),
            new[] { "arxiv", "nng", "artificialanalysis" }),
        new ScenarioStandardNote("agent",
            new ResearchText("多步工具调用，需要流式/进度反馈；首步控制在 10 秒注意力上限内；公开数据显示 agentic 生产请求平均输入约 89K、输出约 887 token（2026-11）；出字速度按 60 token/s 基本门槛。",
                "Multi-step tool calling needs streaming/progress feedback; first step within the 10s attention limit. Public data shows agentic requests average ~89K input and ~887 output tokens (Nov 2026); output speed uses the 60 token/s basic threshold."),
            new ResearchText("中", "Medium"),
            new[] { "nng", "redis", "openrouter", "artificialanalysis" }),
        new ScenarioStandardNote("longdoc",
            new ResearchText("64K 长文档审阅；等待可更长，但超过 10 秒应有进度反馈；长输出按 60 token/s 基本门槛。",
                "64K long-document review; longer waits are acceptable, but progress feedback is expected beyond 10s; long output uses the 60 token/s basic threshold."),
            new ResearchText("中低", "Medium-Low"),
            new[] { "nng", "redis", "artificialanalysis" }),
        new ScenarioStandardNote("repo",
            new ResearchText("128K 仓库级任务；偏后台异步执行，1–5 分钟可接受，关键在进度与可中断性；出字速度按 60 token/s 基本门槛。",
                "128K repo-level tasks are more asynchronous/background; 1–5 minutes is acceptable, with progress and interruptibility as the key; output speed uses the 60 token/s basic threshold."),
            new ResearchText("低", "Low"),
            new[] { "nng", "redis", "artificialanalysis" }),
    };

    /// <summary>行业公开用量与输出速度数据（结构化展示，保留原始口径）。</summary>
    public static readonly IReadOnlyList<BenchmarkRow> Benchmarks = new[]
    {
        new BenchmarkRow(
            new ResearchText("Agentic 请求平均 prompt tokens", "Agentic average prompt tokens per request"),
            new ResearchText("按 API Key 行为分类；每月均值", "By API-key behavior classification; monthly average"),
            new ResearchText("2025-12：33,198 → 2026-02：45,912 → 2026-06：55,316 → 2026-11：89,360",
                "2025-12: 33,198 → 2026-02: 45,912 → 2026-06: 55,316 → 2026-11: 89,360"),
            "openrouter"),
        new BenchmarkRow(
            new ResearchText("Human 请求平均 prompt tokens", "Human average prompt tokens per request"),
            new ResearchText("按 API Key 行为分类；每月均值", "By API-key behavior classification; monthly average"),
            new ResearchText("2025-12：2,637 → 2026-02：2,868 → 2026-06：3,171 → 2026-11：3,336",
                "2025-12: 2,637 → 2026-02: 2,868 → 2026-06: 3,171 → 2026-11: 3,336"),
            "openrouter"),
        new BenchmarkRow(
            new ResearchText("Agentic 请求平均 completion tokens", "Agentic average completion tokens per request"),
            new ResearchText("按 API Key 行为分类；每月均值", "By API-key behavior classification; monthly average"),
            new ResearchText("2025-12：438 → 2026-02：461 → 2026-06：591 → 2026-11：887",
                "2025-12: 438 → 2026-02: 461 → 2026-06: 591 → 2026-11: 887"),
            "openrouter"),
        new BenchmarkRow(
            new ResearchText("Agentic 输入 token 的缓存读取占比", "Share of agentic input tokens read from cache"),
            new ResearchText("按周统计", "Weekly"),
            new ResearchText("2025-12 约 55% → 2026-11-09 周约 91%", "~55% in Dec 2025 → ~91% in week of 2026-11-09"),
            "openrouter"),
        new BenchmarkRow(
            new ResearchText("Agentic 输入:输出 token 比", "Agentic input-to-output token ratio"),
            new ResearchText("按周统计", "Weekly"),
            new ResearchText("2026-01 约 61:1 → 2026-11 约 94:1", "~61:1 in Jan 2026 → ~94:1 in Nov 2026"),
            "openrouter"),
        new BenchmarkRow(
            new ResearchText("全行业 LLM 请求中位 token 用量", "Median LLM token usage per request (all organizations)"),
            new ResearchText("Datadog 客户 LLM trace；包含所有应用", "Datadog customers' LLM traces; all applications"),
            new ResearchText("2025-03：2,058 → 2026-03：5,251", "2025-03: 2,058 → 2026-03: 5,251"),
            "datadog"),
        new BenchmarkRow(
            new ResearchText("系统提示词占输入 token 比例", "System-prompt share of input tokens"),
            new ResearchText("Datadog 客户 trace；2026 年 3 月", "Datadog customer traces; Mar 2026"),
            new ResearchText("69%；且多数团队远未用满上下文窗口", "69%; most teams are far from filling the context window"),
            "datadog"),
        new BenchmarkRow(
            new ResearchText("模型输出速度分布（194 个模型）", "Model output speed distribution (194 models)"),
            new ResearchText("Artificial Analysis 模型榜单；2026-12-29 抓取", "Artificial Analysis models leaderboard; fetched 2026-12-29"),
            new ResearchText("P10 66.2 / P25 78.8 / 中位 120.4 / P75 176.5 / P90 242.3 tok/s；≥60 占 91%，≥120 占 50%",
                "P10 66.2 / P25 78.8 / median 120.4 / P75 176.5 / P90 242.3 tok/s; 91% ≥60, 50% ≥120"),
            "artificialanalysis"),
        new BenchmarkRow(
            new ResearchText("主流 Flash 模型输出速度", "Mainstream Flash model output speed"),
            new ResearchText("Artificial Analysis 各 Flash 系模型条目", "Artificial Analysis Flash model entries"),
            new ResearchText("11 个中 9 个 ≥120 tok/s，中位约 160：Gemini 3.5 Flash-Lite 333、DeepSeek V4.1 Flash 216–228、ERNIE 5.5 Flash 196、Kimi K3.2 Flash 139–160、Tencent Hy4 Flash 122",
                "9 of 11 ≥120 tok/s, median ~160: Gemini 3.5 Flash-Lite 333, DeepSeek V4.1 Flash 216–228, ERNIE 5.5 Flash 196, Kimi K3.2 Flash 139–160, Tencent Hy4 Flash 122"),
            "artificialanalysis"),
        new BenchmarkRow(
            new ResearchText("每日输出速度（4 固定任务）", "Daily output speed (4 fixed tasks)"),
            new ResearchText("tokenusage.dev；2026-12-19；低推理强度", "tokenusage.dev; 2026-12-19; low reasoning effort"),
            new ResearchText("Claude Haiku 5.5 240、Gemini 4 Hydrogen 230、GLM-5.3 220、Gemini 4 Neon 150、Claude Sonnet 5.5 140、Claude Opus 5.5 120；GPT-6.1 Sol 49",
                "Claude Haiku 5.5 240, Gemini 4 Hydrogen 230, GLM-5.3 220, Gemini 4 Neon 150, Claude Sonnet 5.5 140, Claude Opus 5.5 120; GPT-6.1 Sol 49"),
            "tokenusage"),
    };

    /// <summary>
    /// 各场景内置缓存命中率（输入 token 中缓存读取的占比）的设定依据。
    /// 命中率数值本身在 ServiceAssessmentService.DefaultScenarios 中维护。
    /// </summary>
    public static readonly IReadOnlyList<ScenarioCacheNote> CacheNotes = new[]
    {
        new ScenarioCacheNote("chat",
            new ResearchText("输入约 1K token，固定话术/系统只占少部分，且多数供应商要求可缓存前缀约 1K token 起；短输入下缓存难生效，收益也小。",
                "Input is ~1K tokens; fixed scripts/system make up only a small share, and most providers require a cacheable prefix of ~1K tokens or more, so caching rarely applies to short inputs and matters little."),
            new ResearchText("中", "Medium"),
            new[] { "datadog" }),
        new ScenarioCacheNote("office",
            new ResearchText("模板/系统固定，同一文档多轮复用则命中高、一次性处理则低；40% 取混合值。",
                "Templates/system are fixed; hit rate is high for repeated multi-turn use of the same document and low for one-shot processing; 40% is a blended value."),
            new ResearchText("中低", "Medium-Low"),
            new[] { "datadog" }),
        new ScenarioCacheNote("rag",
            new ResearchText("检索片段占输入大头且每题变化，只有 system/指令前缀稳定；16K 输入中可复用部分有限。",
                "Retrieved chunks dominate the input and change per question; only the system/instruction prefix is stable, so the reusable share of a 16K input is limited."),
            new ResearchText("中", "Medium"),
            new[] { "datadog" }),
        new ScenarioCacheNote("coding",
            new ResearchText("系统提示 + 工具定义 + 代码上下文 + 多轮历史每轮重复；OpenRouter 统计 agentic 请求输入 token 的缓存读取占比 2026-11 约 91%，编码助手保守取 75%。",
                "System prompt + tool definitions + code context + multi-turn history repeat every turn; OpenRouter reports ~91% of agentic input tokens read from cache in Nov 2026; coding assistants use a conservative 75%."),
            new ResearchText("中高", "Medium-High"),
            new[] { "openrouter" }),
        new ScenarioCacheNote("agent",
            new ResearchText("多步工具循环逐轮累积历史；OpenRouter 统计 agentic 输入缓存读取占比 2026-11 约 91%，保守取 85%。",
                "Multi-step tool loops accumulate history each turn; OpenRouter reports ~91% of agentic input tokens read from cache in Nov 2026; a conservative 85% is used."),
            new ResearchText("高", "High"),
            new[] { "openrouter" }),
        new ScenarioCacheNote("longdoc",
            new ResearchText("同一文档多轮追问可达 70% 以上，一次性审阅接近 0；35% 作为混合值，强依赖实际用法。",
                "Repeated questions on the same document can exceed 70%, while one-shot review is near 0; 35% is a blended value that strongly depends on usage."),
            new ResearchText("低", "Low"),
            new[] { "datadog" }),
        new ScenarioCacheNote("repo",
            new ResearchText("仓库级多轮任务与 Agent 类似，但文件修改会使前缀失效，取 80%。",
                "Repo-level multi-turn tasks resemble Agent workloads, but file edits invalidate the prefix; 80% is used."),
            new ResearchText("中高", "Medium-High"),
            new[] { "openrouter" }),
    };

    public static ScenarioStandardNote? NoteFor(string key)
        => ScenarioNotes.FirstOrDefault(n => string.Equals(n.Key, key, StringComparison.OrdinalIgnoreCase));

    public static ScenarioCacheNote? CacheNoteFor(string key)
        => CacheNotes.FirstOrDefault(n => string.Equals(n.Key, key, StringComparison.OrdinalIgnoreCase));

    public static ResearchSource? SourceFor(string id)
        => Sources.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
}
