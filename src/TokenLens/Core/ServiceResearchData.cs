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

/// <summary>行业公开数据或用户分享数据的一条结构化记录。</summary>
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
/// 数值均来自公开资料或用户自行采集的本地日志，报告中需保留来源与口径说明。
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
        new ResearchSource("arxiv", "Practitioners' Expectations on Code Completion (arXiv:2301.03846)",
            "Wang et al. / arXiv",
            "https://arxiv.org/abs/2301.03846",
            new ResearchText("599 名从业者调研：200ms 内返回 token 级补全可满足 85%；仅 4% 愿意等语句级补全超过 5s。",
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
        new ResearchSource("wb1", "workbuddy-usage-status", "GitHub / clancy-feng",
            "https://github.com/clancy-feng/workbuddy-usage-status",
            new ResearchText("读取 WorkBuddy 本地 traces/会话日志的第三方看板；公开发布的看板预览图为匿名/个人数据，非随机样本。",
                "Third-party dashboard reading WorkBuddy local traces/session logs; the published preview is anonymized personal data, not a random sample.")),
        new ResearchSource("wb2", "workbuddy-usage-status-enhanced", "GitHub / Angelo236",
            "https://github.com/Angelo236/workbuddy-usage-status-enhanced",
            new ResearchText("同系列增强版看板；公开预览图为其本地日志统计，含单日均 calls/请求与最大单请求。",
                "Enhanced edition of the same dashboard; its published preview shows local-log statistics including calls/request and largest single request.")),
        new ResearchSource("zhihu", "WorkBuddy 4000 积分能用多少 DeepSeek V4.1 Flash token？", "知乎",
            "https://zhuanlan.zhihu.com/p/2099233128996921779",
            new ResearchText("用户按 2026-10-17～28 使用记录折算，包含缓存读取与未缓存输入/输出两种口径。",
                "A user's conversion based on 2026-10-17–28 usage, with and without cache reads.")),
        new ResearchSource("qoderwork", "QoderWork CN 帮助文档（新任务 / 上下文）", "阿里云帮助中心",
            "https://help.aliyun.com/zh/lingma/qoderwork-cn/user-guide/new-task",
            new ResearchText("官方帮助只说明任务、上下文与产物机制；未公开 token 级平均输入数据或 Credit–token 固定换算。",
                "Official help explains tasks, context and artifacts only; it publishes no average input-token data or fixed Credit–token conversion.")),
        new ResearchSource("usagebar", "usageBar", "ChanningYuan",
            "https://usagebar.cn/",
            new ResearchText("本地读取多种 AI 工具的 token 用量；官网截图标注为演示数据；支持千问办公本地日志逐请求统计。",
                "Local token-usage reader for multiple AI tools; the homepage screenshot is labeled demo data; supports per-request Qwen Work local-log statistics.")),
    };

    /// <summary>场景体验要求的依据、置信度与引用来源；数值本身取自客户场景画像。</summary>
    public static readonly IReadOnlyList<ScenarioStandardNote> ScenarioNotes = new[]
    {
        new ScenarioStandardNote("chat",
            new ResearchText("1 秒内保持思路连续，2 秒是 MLPerf Server 基准；流式输出让 5–10 秒的总回答也可接受。",
                "1s keeps the flow of thought; 2s is the MLPerf Server baseline; streaming makes a 5–10s total answer acceptable."),
            new ResearchText("高", "High"),
            new[] { "nng", "mlperf", "redis" }),
        new ScenarioStandardNote("office",
            new ResearchText("对齐 MLPerf Server 首字 ≤2 秒基准；12 token/s 高于成人阅读速度，适合边生成边读。",
                "Aligned with the MLPerf Server ≤2s first-token baseline; 12 token/s is above adult reading speed, suitable for reading while generating."),
            new ResearchText("高", "High"),
            new[] { "mlperf", "redis" }),
        new ScenarioStandardNote("rag",
            new ResearchText("端到端包含检索与重排（常见 0.5–1.5 秒），生成首字控制在约 1.5–2 秒，端到端 3 秒内。",
                "End-to-end includes retrieval and reranking (typically 0.5–1.5s); generation first token within ~1.5–2s and end-to-end within 3s."),
            new ResearchText("中高", "Medium-High"),
            new[] { "nng", "mlperf", "redis" }),
        new ScenarioStandardNote("coding",
            new ResearchText("32K 长上下文代码问答；IDE 行内补全是另一种交互，需 200ms 级（200ms 满足 85%，仅 4% 愿意等 >5 秒）。",
                "Long-context (32K) code Q&A; inline IDE completion is a different interaction requiring ~200ms (200ms satisfies 85%; only 4% would wait >5s)."),
            new ResearchText("中高", "Medium-High"),
            new[] { "arxiv", "nng" }),
        new ScenarioStandardNote("agent",
            new ResearchText("多步工具调用，需要流式/进度反馈；首步控制在 10 秒注意力上限内；公开数据显示 agentic 生产请求平均输入约 89K、输出约 887 token（2026-11）。",
                "Multi-step tool calling needs streaming/progress feedback; first step within the 10s attention limit. Public data shows agentic requests average ~89K input and ~887 output tokens (Nov 2026)."),
            new ResearchText("中", "Medium"),
            new[] { "nng", "redis", "openrouter" }),
        new ScenarioStandardNote("longdoc",
            new ResearchText("64K 长文档审阅；等待可更长，但超过 10 秒应有进度反馈。",
                "64K long-document review; longer waits are acceptable, but progress feedback is expected beyond 10s."),
            new ResearchText("中低", "Medium-Low"),
            new[] { "nng", "redis" }),
        new ScenarioStandardNote("repo",
            new ResearchText("128K 仓库级任务；偏后台异步执行，1–5 分钟可接受，关键在进度与可中断性。",
                "128K repo-level tasks are more asynchronous/background; 1–5 minutes is acceptable, with progress and interruptibility as the key."),
            new ResearchText("低", "Low"),
            new[] { "nng", "redis" }),
    };

    /// <summary>行业与用户分享的用量数据（结构化展示，保留原始口径）。</summary>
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
            new ResearchText("WorkBuddy 用户看板 A", "WorkBuddy user dashboard A"),
            new ResearchText("1,063 次用户请求 / 129 会话；2026-08-17～10-17；重度用户、非随机样本",
                "1,063 user requests / 129 sessions; 2026-08-17–10-17; power user, non-random sample"),
            new ResearchText("总 Token 2.79B，平均约 262 万 token/用户请求；缓存命中 94.8%",
                "2.79B total tokens, ~2.62M tokens per user request; 94.8% cache hit"),
            "wb1"),
        new BenchmarkRow(
            new ResearchText("WorkBuddy 用户看板 B", "WorkBuddy user dashboard B"),
            new ResearchText("209 次用户请求 / 38 会话；2026-08-04～09-04；重度用户、非随机样本",
                "209 user requests / 38 sessions; 2026-08-04–09-04; power user, non-random sample"),
            new ResearchText("总 Token 3.14 亿，平均约 150 万 token/用户请求；日均 calls/请求 6.3–20；最大单请求 57.9M token",
                "314M total tokens, ~1.50M tokens per user request; daily calls/request 6.3–20; largest single request 57.9M tokens"),
            "wb2"),
        new BenchmarkRow(
            new ResearchText("WorkBuddy 积分与 token 换算（用户实测）", "WorkBuddy credits-to-tokens (user test)"),
            new ResearchText("2026-10-17～28 使用记录；包含缓存读取", "Usage logs 2026-10-17–28; includes cache reads"),
            new ResearchText("4000 积分约 17.3 亿 / 34.6 亿 token（忙时/闲时）；未缓存输入+输出约 8370 万",
                "4,000 credits ≈ 1.73B / 3.46B tokens (peak/off-peak); uncached input + output ≈ 83.7M"),
            "zhihu"),
        new BenchmarkRow(
            new ResearchText("QoderWork / 千问办公 token 级数据", "QoderWork / Qwen Work token-level data"),
            new ResearchText("公开搜索；官方按 Credits 计量", "Public search; official billing uses Credits"),
            new ResearchText("未找到公开的单次输入 token 统计或固定 token 换算；只有用户反馈积分消耗速度",
                "No public per-request input-token statistics or fixed token conversion found; only user reports on credit consumption"),
            "qoderwork"),
    };

    public static ScenarioStandardNote? NoteFor(string key)
        => ScenarioNotes.FirstOrDefault(n => string.Equals(n.Key, key, StringComparison.OrdinalIgnoreCase));

    public static ResearchSource? SourceFor(string id)
        => Sources.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
}
