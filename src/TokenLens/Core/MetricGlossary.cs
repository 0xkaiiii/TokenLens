namespace MultimodalTool.Core;

/// <summary>指标口径的统一文案：界面上提示、报告里解释都引用同一份，避免自相矛盾。</summary>
public static class MetricGlossary
{
    private const string ZhTtft =
        "首 Token 时间（TTFT）：从发出请求到收到第一个非空输出 token 的耗时。" +
        "与 NVIDIA AIPerf、Azure OpenAI（首个响应 chunk）、vLLM（time_to_first_token_seconds）口径一致，" +
        "包含网络往返 + 服务端排队 + prefill，不包含后续逐 token 生成的时间。" +
        "思考模型若把思考内容流式输出（DeepSeek / Kimi / GLM / Qwen），首包就是第一个思考 token，TTFT 必然含思考；" +
        "若思考被隐藏（OpenAI 推理系列），首个可见 token 出现在思考结束后，TTFT 实际等于首字。";

    private const string EnTtft =
        "Time to First Token (TTFT): the time from sending a request to receiving the first non-empty output token. " +
        "It matches the definition used by NVIDIA AIPerf, Azure OpenAI (first response chunk) and vLLM (time_to_first_token_seconds), " +
        "and includes network round-trip + server queueing + prefill, excluding subsequent per-token generation. " +
        "If a reasoning model streams its reasoning content (DeepSeek / Kimi / GLM / Qwen), the first chunk is the first reasoning token, so TTFT inevitably includes reasoning; " +
        "if reasoning is hidden (OpenAI reasoning series), the first visible token appears after reasoning ends and TTFT effectively equals TTFA.";

    private const string ZhTpot =
        "每 Token 间隔（TPOT / ITL）：第一个 token 之后，平均每生成一个输出 token 的间隔（毫秒，越小越好）。" +
        "它只反映解码（decode）速度，不受首包和输入长度影响，适合比较不同模型的“打字速度”。";

    private const string EnTpot =
        "Time Per Output Token (TPOT / ITL): after the first token, the average interval between generated output tokens (milliseconds, lower is better). " +
        "It reflects decode speed only and is unaffected by first-chunk time or input length, making it suitable for comparing how fast different models \"type\".";

    private const string ZhOutputTps =
        "解码速度（output tok/s）：有效输出 token 数 ÷ 解码耗时，即首 token 之后的生成速率。" +
        "与 TPOT 互为倒数关系（1000 ÷ TPOT ≈ tok/s），用于直观描述长文生成能力。";

    private const string EnOutputTps =
        "Decode Speed (output tok/s): effective output tokens ÷ decode time, i.e. the generation rate after the first token. " +
        "It is the reciprocal of TPOT (1000 ÷ TPOT ≈ tok/s) and intuitively describes long-form generation capability.";

    private const string ZhEndToEnd =
        "端到端耗时（E2E）：从一个请求发出到完整响应结束的总时间。" +
        "它包含 TTFT 与输出长度两部分，因此不同输出长度的模型不可直接横比，只作参考。";

    private const string EnEndToEnd =
        "End-to-End Latency (E2E): total time from sending a request to receiving the complete response. " +
        "It includes both TTFT and output length, so models with different output lengths cannot be compared directly; use it as a reference only.";

    private const string ZhErrorRate =
        "错误率：失败请求 ÷ 总请求。失败包括非 2xx、超时、流中断，以及 HTTP 200 但没有任何可见输出（空流）的情况。" +
        "出错的那一次仍会按实际耗时记录，但不参与成功率统计。";

    private const string EnErrorRate =
        "Error Rate: failed requests ÷ total requests. Failures include non-2xx, timeouts, stream interruptions, and HTTP 200 responses with no visible output (empty streams). " +
        "A failed request is still recorded with its actual elapsed time, but is excluded from success-rate statistics.";

    private const string ZhTtfa =
        "首字时间（TTFA）：从请求发出到第一个“可见正文” token 的时间，思考模型的思考内容不计入。" +
        "它是对 TTFT 的补充指标；验收标准里的“首字”按 TTFT 口径（收到的第一个输出 token，含思考）。";

    private const string EnTtfa =
        "Time to First Visible Token (TTFA): time from sending a request to the first \"visible body\" token; reasoning content from reasoning models is not counted. " +
        "It complements TTFT; the \"first token\" in acceptance criteria uses the TTFT definition (the first output token received, including reasoning).";

    private const string ZhItlMax =
        "包间延迟：单条请求内相邻输出包的最大间隔，再对所有请求取 P99。" +
        "它捕捉“突然卡一下”的尾部长停顿（网络抖动、服务端调度），比平均 TPOT 更敏感。";

    private const string EnItlMax =
        "Inter-Chunk Latency: the maximum interval between adjacent output chunks within a single request, then P99 across all requests. " +
        "It captures sudden stalls at the tail (network jitter, server scheduling) and is more sensitive than average TPOT.";

    private const string ZhCacheHit =
        "缓存命中率：接口返回的 cached_tokens ÷ prompt_tokens。" +
        "用于验证前缀缓存是否生效；验收时通常要求两组实验都 ≥ 理论命中率 − 2 个百分点。";

    private const string EnCacheHit =
        "Cache Hit Rate: cached_tokens ÷ prompt_tokens returned by the API. " +
        "Used to verify whether prefix caching is working; acceptance usually requires both experiment groups to be ≥ theoretical hit rate − 2 percentage points.";

    private const string ZhP50P95P99 =
        "分位数：P50 是中位数，P95 / P99 表示 95% / 99% 的请求快于该值，用来观察尾延迟与抖动。" +
        "对比平均耗时，P95 / P99 更能暴露偶发的排队、限流或网络抖动。";

    private const string EnP50P95P99 =
        "Percentiles: P50 is the median; P95 / P99 mean 95% / 99% of requests are faster than that value, showing tail latency and jitter. " +
        "Compared with average duration, P95 / P99 better expose occasional queueing, rate limiting or network jitter.";

    private const string ZhNoCompositeScore =
        "不提供综合评分：首 Token、生成速率、TPOT 等原始指标各自独立展示；跨模型比较应结合业务目标与 SLO，不使用合成总分。";

    private const string EnNoCompositeScore =
        "No composite score: raw metrics such as TTFT, generation rate and TPOT are shown independently; cross-model comparisons should combine business goals and SLOs rather than a synthetic total score.";

    private const string ZhSelfBaseline =
        "自基线：把你当前端点 + 模型一次健康压测的结果存为历史基线；后续复测与它比较，" +
        "用于发现版本、路由或限流变化导致的性能回归，避免跨模型错比。";

    private const string EnSelfBaseline =
        "Self-baseline: saves the result of a healthy stress test of your current endpoint + model as a historical baseline; later re-tests compare against it " +
        "to detect performance regressions from version, routing or rate-limit changes and avoid mis-comparing different models.";

    public static string Ttft => Loc.T(ZhTtft, EnTtft);

    public static string Tpot => Loc.T(ZhTpot, EnTpot);

    public static string OutputTps => Loc.T(ZhOutputTps, EnOutputTps);

    public static string EndToEnd => Loc.T(ZhEndToEnd, EnEndToEnd);

    public static string ErrorRate => Loc.T(ZhErrorRate, EnErrorRate);

    public static string Ttfa => Loc.T(ZhTtfa, EnTtfa);

    public static string ItlMax => Loc.T(ZhItlMax, EnItlMax);

    public static string CacheHit => Loc.T(ZhCacheHit, EnCacheHit);

    public static string P50P95P99 => Loc.T(ZhP50P95P99, EnP50P95P99);

    public static string NoCompositeScore => Loc.T(ZhNoCompositeScore, EnNoCompositeScore);

    public static string SelfBaseline => Loc.T(ZhSelfBaseline, EnSelfBaseline);

    private const string ZhBenchmarkHelp =
        "【首 Token（TTFT）】\n" + ZhTtft + "\n\n" +
        "【生成速率（tok/s）】\n输出 token ÷ 端到端耗时，包含首包等待，适合评价整体体验。\n\n" +
        "【TPOT（ms）】\n" + ZhTpot + "\n\n" +
        "【评价口径】\n" + ZhNoCompositeScore + "\n\n" +
        "【测试负载】\n本页用固定输入规模 + 固定输出上限 + 结构化任务的负载模板，各模型看到相同体量的输入，" +
        "减少“话多话少”造成的速率失真。实际发送时会在任务前拼接中性背景材料填充到目标 token 数。\n\n" +
        "【推理模式】\n默认关闭推理，测模型直接作答的真实返回。DeepSeek / Kimi / Qwen 会显式发送关闭参数；" +
        "GLM 与 OpenAI 推理系列无法真正关闭，会改用最低推理强度并在结果里备注。开启推理或模型关不掉推理时，" +
        "输出上限自动抬到 ≥1024；若实测只返回思考、没有正文，会自动加倍预算重跑一次。";

    private const string EnBenchmarkHelp =
        "【Time to First Token (TTFT)】\n" + EnTtft + "\n\n" +
        "【Generation Rate (tok/s)】\nOutput tokens ÷ end-to-end latency, including first-chunk wait; suitable for overall experience.\n\n" +
        "【TPOT (ms)】\n" + EnTpot + "\n\n" +
        "【Evaluation Basis】\n" + EnNoCompositeScore + "\n\n" +
        "【Test Load】\nThis page uses load templates with fixed input size + fixed output cap + structured tasks, so each model sees an input of the same size, " +
        "reducing rate distortion caused by how chatty a model is. When actually sending, neutral background material is prepended before the task to fill up to the target token count.\n\n" +
        "【Reasoning Mode】\nReasoning is off by default, measuring the model's true response when answering directly. DeepSeek / Kimi / Qwen send explicit disable parameters; " +
        "GLM and OpenAI reasoning series cannot truly turn it off, so they use the lowest reasoning effort with a note in the results. When reasoning is enabled or cannot be turned off, " +
        "the output cap is automatically raised to ≥1024; if the measured response contains only reasoning and no body, the budget is automatically doubled and re-run once.";

    public static string BenchmarkHelp => Loc.T(ZhBenchmarkHelp, EnBenchmarkHelp);

    private const string ZhStressHelp =
        "【首 Token P50 / P75 / P90 / P99】\n" + ZhTtft + "\n\n" +
        "【首字（TTFA）】\n" + ZhTtfa + "\n\n" +
        "【每 Token 间隔 / 解码速度】\n" + ZhTpot + "\n" + ZhOutputTps + "\n\n" +
        "【包间延迟】\n" + ZhItlMax + "\n\n" +
        "【缓存命中率】\n" + ZhCacheHit + "\n\n" +
        "【端到端 P50 / P95 / P99】\n" + ZhEndToEnd + "\n\n" +
        "【错误率】\n" + ZhErrorRate + "\n\n" +
        "【不做 SLO 判定】\n报告只呈现实测指标与自基线变化，不设通过/不通过、红黄绿灯或综合评分；" +
        "是否达标请由业务方结合合同或内部标准自行判断。接口成功率按 HTTP 2xx 计，空 200 另记为有效输出失败。\n\n" +
        "【多轮分位】\nP50/P75/P90/P99 只跑一轮时尾部样本不足、抖动大。默认 3 轮独立执行（每轮重新建连），" +
        "最终分位用多轮合并样本计算，同时保留每轮 P50/P99 对照，用于识别单轮异常。\n\n" +
        "【对标官方】\n推理选「对标官方」时，按该模型厂商官方基准的推理口径执行：官方开推理就开、官方没开就关，" +
        "官方未公布则按关闭处理并在报告注明。报告同时列出官方基准名称、发布页与官方吞吐（如有）。\n\n" +
        "【自基线】\n" + ZhSelfBaseline + "\n\n" +
        "【文本与多模态分开统计】\n所有性能分位数（TTFT、首字、TPOT、包间隔、端到端）只取文本对话请求；" +
        "图片/视频识别单独成表、单独算成功率与分位数，两者样本绝不合并。报告里的「文本性能」一栏不含任何多模态请求。\n\n" +
        "【推理模式】\n默认关闭推理，才能测到模型直接作答的真实时延。DeepSeek / Kimi / Qwen 发送 thinking.type 或 enable_thinking 关闭；" +
        "GLM、Kimi K3 系列与 OpenAI 推理系列关不掉，改用 reasoning_effort=low/minimal 并备注。推理不是档位，而是运行状态：" +
        "选「自动判断」时按加权体系识别（名称先验 60% + 实际探测 40%，≥50 分按开启处理）。" +
        "开启或关不掉推理时输出上限自动抬高（GLM/OpenAI 推理系列 ≥4096，Kimi K3 按官方建议 ≥16000），避免思考吃光预算导致空正文；" +
        "关不掉思考的模型会在报告中标注，避免把思考等待误读成模型慢；自基线按推理状态分开保存。";

    private const string EnStressHelp =
        "【Time to First Token P50 / P75 / P90 / P99】\n" + EnTtft + "\n\n" +
        "【First Visible Token (TTFA)】\n" + EnTtfa + "\n\n" +
        "【Time Per Output Token / Decode Speed】\n" + EnTpot + "\n" + EnOutputTps + "\n\n" +
        "【Inter-Chunk Latency】\n" + EnItlMax + "\n\n" +
        "【Cache Hit Rate】\n" + EnCacheHit + "\n\n" +
        "【End-to-End P50 / P95 / P99】\n" + EnEndToEnd + "\n\n" +
        "【Error Rate】\n" + EnErrorRate + "\n\n" +
        "【No SLO Verdict】\nThe report only presents measured metrics and self-baseline deltas, with no pass/fail, red/yellow/green lights or composite score; " +
        "determine compliance yourself against contracts or internal standards. API success rate counts HTTP 2xx; empty 200 responses are recorded separately as effective-output failures.\n\n" +
        "【Multi-round Percentiles】\nP50/P75/P90/P99 from a single round have too few tail samples and high jitter. Default is 3 independent rounds (reconnecting each round); " +
        "final percentiles use merged samples across rounds, while per-round P50/P99 comparisons are kept to identify single-round anomalies.\n\n" +
        "【Match Official Benchmarks】\nWhen \"Match Official\" is selected for reasoning, run according to the model vendor's official benchmark reasoning setting: enable if official enables it, disable if official does not, " +
        "and if official does not publish it, treat it as disabled and note this in the report. The report also lists the official benchmark name, release page and official throughput (if any).\n\n" +
        "【Self-Baseline】\n" + EnSelfBaseline + "\n\n" +
        "【Text and Multimodal Counted Separately】\nAll performance percentiles (TTFT, TTFA, TPOT, inter-chunk latency, end-to-end) use text chat requests only; " +
        "image/video recognition is reported in separate tables with separate success rates and percentiles, and the samples are never merged. The \"Text Performance\" section in the report contains no multimodal requests.\n\n" +
        "【Reasoning Mode】\nReasoning is off by default so the model's true direct-answer latency is measured. DeepSeek / Kimi / Qwen send thinking.type or enable_thinking to disable it; " +
        "GLM, Kimi K3 series and OpenAI reasoning series cannot disable it and instead use reasoning_effort=low/minimal with a note. Reasoning is not a tier but a runtime state: " +
        "when \"Auto-detect\" is selected, it is identified by a weighted system (name prior 60% + actual probing 40%, ≥50 points counts as enabled). " +
        "When reasoning is enabled or cannot be disabled, the output cap is raised automatically (GLM/OpenAI reasoning series ≥4096, Kimi K3 ≥16000 per official recommendation) to avoid reasoning consuming the entire budget and leaving no body; " +
        "models whose reasoning cannot be disabled are marked in the report so reasoning wait is not misread as model slowness; self-baselines are stored separately by reasoning state.";

    public static string StressHelp => Loc.T(ZhStressHelp, EnStressHelp);

    private sealed record Tip(string ZhLabel, string EnLabel, string ZhTip, string EnTip, string[]? Aliases = null);

    /// <summary>面向普通读者的指标解释：UI 表头 i 角标与报告表头共用。中文表头与英文表头都能查到，返回当前语言的解释；找不到时回退原始提示。</summary>
    private static readonly Tip[] PlainTipEntries =
    {
        new("QPS", "QPS",
            "每秒完成了多少个请求。只统计结束后的结果，包含最后一个慢请求的等待。",
            "How many requests are completed per second. Only finished requests are counted, including the wait for the last slow request."),
        new("RPM", "RPM",
            "每分钟完成了多少个请求。RPM ÷ 60 = QPS；测试不足 60 秒时是折算值。",
            "How many requests are completed per minute. RPM ÷ 60 = QPS; for tests shorter than 60 seconds this is an extrapolated value."),
        new("RPM（成功）", "RPM (success)",
            "每分钟成功完成了多少个请求，失败和 429 不计入。",
            "How many requests succeed per minute; failures and 429s are not counted.",
            new[] { "RPM(成功)", "RPM(success)", "RPM（success）" }),
        new("TPM", "TPM",
            "每分钟处理了多少 token，按输入 + 输出计算，接近厂商限流/计费口径。",
            "How many tokens are processed per minute, counting input + output, close to the vendor's rate-limit/billing basis."),
        new("TPM（计费）", "TPM (billed)",
            "每分钟的输入 + 输出 token 总量，通常就是厂商扣配额的口径。",
            "Total input + output tokens per minute, typically the basis the vendor uses for quota deduction.",
            new[] { "TPM(计费)", "TPM(billed)", "Billed TPM", "TPM（billed）" }),
        new("输出 TPM", "Output TPM",
            "每分钟只算输出（生成）的 token，不含输入。",
            "Output (generated) tokens per minute only; input is not counted.",
            new[] { "Output TPM", "Output Tokens per Minute" }),
        new("输入 TPM", "Input TPM",
            "每分钟只算输入（提示词）的 token，不含生成。",
            "Input (prompt) tokens per minute only; output is not counted.",
            new[] { "Input Tokens per Minute" }),
        new("TTFT", "TTFT",
            "从发请求到看见第一个字的时间，包含网络、排队和模型读题；越小越不卡。",
            "Time from sending a request to seeing the first token; includes network, queueing and the model reading the prompt. Lower is snappier."),
        new("TTFT P50", "TTFT P50",
            "一半请求的首字时间不超过这个值，代表典型体验。",
            "Half of requests get their first token within this time — the typical experience."),
        new("TTFT P95", "TTFT P95",
            "95% 的请求首字时间不超过这个值；看高峰时会不会明显变慢。",
            "95% of requests get their first token within this time; watch whether peak hours slow down noticeably."),
        new("TTFT P99", "TTFT P99",
            "99% 的请求首字时间不超过这个值；看少数很慢的请求有多慢。",
            "99% of requests get their first token within this time; shows how slow the slowest few requests are."),
        new("TTFT P50/P95/P99", "TTFT P50/P95/P99",
            "首字时间的典型值、95 分位和 99 分位；分位数样本不足时显示 —。",
            "Typical, 95th percentile and 99th percentile first-token time; shows — when there are too few samples.",
            new[] { "TTFT P50 / P95 / P99" }),
        new("TPOT P50", "TPOT P50",
            "生成每个 token 的平均间隔；越小说明模型“打字”越快。",
            "Average time between generated tokens; lower means the model \"types\" faster."),
        new("单请求 tok/s", "Per-request tok/s",
            "单个请求的生成速度（token/秒）；并发升高后它通常会下降。",
            "Generation speed of a single request (tokens/sec); it usually drops as concurrency rises.",
            new[] { "Per-Request tok/s", "Single-request tok/s", "Per request tok/s" }),
        new("单流 tok/s", "Per-stream tok/s",
            "每一路请求平均每秒生成多少 token；对应合同里的“单流速度”。",
            "Average tokens per second generated by each request stream; matches the \"per-stream speed\" in contracts.",
            new[] { "Stream tok/s", "Per-Stream tok/s", "Per stream tok/s" }),
        new("输出 tok/s", "Output tok/s",
            "所有请求加起来每秒生成多少 token，是整体产能。",
            "Aggregate tokens per second generated by all requests — overall throughput.",
            new[] { "Output Tokens/s", "Output tps" }),
        new("TPS P95", "TPS P95",
            "95% 的单条请求生成速度不低于这个值；用于合同里的“单流速度”承诺。",
            "95% of individual requests generate at least this speed; used for per-stream speed commitments in contracts."),
        new("TPS P99", "TPS P99",
            "99% 的单条请求生成速度不低于这个值；样本不足 100 时显示 —。",
            "99% of individual requests generate at least this speed; shows — when fewer than 100 samples."),
        new("平均在途", "Avg in flight",
            "平均同一时刻有多少条请求正在处理；长连接越多，这个数越大。",
            "Average number of requests being processed at the same time; more long-lived streams means a higher number.",
            new[] { "Avg In-Flight", "Average in flight", "Average In-Flight" }),
        new("时长 P90", "Duration P90",
            "90% 的请求能在多长时间内完成；看长尾请求有多慢。",
            "90% of requests finish within this time; shows how slow the tail requests are."),
        new("成功率", "Success rate",
            "成功请求数 ÷ 总请求数。HTTP 200 但没有任何输出也算失败。",
            "Successful requests ÷ total requests. HTTP 200 with no output also counts as a failure.",
            new[] { "Success Rate", "Success / Total" }),
        new("请求/成功", "Requests / success",
            "左边是发出的请求数，右边是成功数。",
            "Left is requests sent, right is requests succeeded.",
            new[] { "Requests/Success", "Requests / Success", "Request/Success" }),
        new("错误率", "Error rate",
            "失败请求占总请求的比例，包含接口错误和 200 但无输出。",
            "Share of failed requests, including API errors and 200 responses with no output.",
            new[] { "Error Rate" }),
        new("429", "429",
            "被平台限流拒绝的次数。出现 429 说明已经超过某一层 RPM/TPM/并发上限。",
            "Number of times rejected by rate limiting. Seeing 429 means some RPM/TPM/concurrency limit was exceeded."),
        new("限流", "Rate limited",
            "HTTP 429 或明确的限流错误次数。",
            "Count of HTTP 429 or explicit rate-limit errors.",
            new[] { "Rate Limited", "Throttled" }),
        new("并发", "Concurrency",
            "同一时刻同时处理多少条请求；长流场景下它比 QPS 更吃资源。",
            "How many requests are handled at the same time; for long streams it consumes more resources than QPS."),
        new("最后成功", "Last success",
            "没有触发限流的最高档，代表这次探测到的安全上限。",
            "Highest level that did not trigger rate limiting; represents the safe limit observed in this probe.",
            new[] { "Last Success" }),
        new("首个 429", "First 429",
            "第一次触发限流的档位；再往上加压力大概率继续被拒。",
            "Level where rate limiting first triggered; pushing higher will likely keep getting rejected."),
        new("建议安全值", "Suggested safe value",
            "最后成功档 × 0.7，给流量波动留出的安全余量。",
            "Last successful level × 0.7, leaving headroom for traffic fluctuations.",
            new[] { "Suggested Safe Value", "Recommended Safe Value", "Recommended safe value" }),
        new("行为", "Behavior",
            "超限后的表现：快速拒绝、排队等待，还是客户端超时。",
            "What happens after exceeding the limit: fast rejection, queueing, or client timeout."),
        new("超时", "Timeout",
            "等待太久被客户端主动放弃的请求数。",
            "Requests abandoned by the client after waiting too long.",
            new[] { "Timeouts" }),
        new("维度", "Dimension",
            "这次探测的是哪一层限制：RPM、TPM、输入/输出 TPM 或并发（突发桶可从 RPM 阶梯的 429 行为推断）。",
            "Which limit layer is probed: RPM, TPM, input/output TPM or concurrency (a burst bucket can be inferred from the RPM ladder's 429 pattern)."),
        new("峰值 RPM", "Peak RPM",
            "60 秒滑动窗口里最高的每分钟请求数；短测试为折算值。",
            "Highest requests per minute in a 60-second sliding window; extrapolated for short tests."),
        new("峰值 TPM", "Peak TPM",
            "60 秒滑动窗口里最高的每分钟 token 数；短测试为折算值。",
            "Highest tokens per minute in a 60-second sliding window; extrapolated for short tests."),
        new("峰值输出 TPM", "Peak Output TPM",
            "该模型在 60 秒窗口内的最高输出 token 速度。",
            "The model's highest output token speed within a 60-second window.",
            new[] { "Peak output TPM" }),
        new("usage 覆盖", "Usage coverage",
            "返回了 prompt_tokens 的成功请求占比；太低时 TPM 只能参考。",
            "Share of successful requests returning prompt_tokens; if too low, TPM is only a reference.",
            new[] { "Usage Coverage", "usage coverage" }),
        new("模式", "Mode",
            "压测方式：固定并发、固定速率、自动阶梯、突发爬升、混合负载或定时持续。",
            "Load test method: fixed concurrency, fixed rate, auto ladder, burst ramp, mixed load or timed duration."),
        new("平均 RPM（成功）", "Avg RPM (success)",
            "该模型所有档位合计，每分钟成功完成多少请求。",
            "Across all levels for this model, successful requests per minute.",
            new[] { "平均 RPM(成功)", "Avg RPM(success)" }),
        new("平均 TPM（计费）", "Avg TPM (billed)",
            "该模型所有档位合计，每分钟处理多少输入+输出 token。",
            "Across all levels for this model, input + output tokens per minute.",
            new[] { "平均 TPM(计费)", "Avg TPM(billed)" }),
        new("平均输出 TPM", "Avg Output TPM",
            "该模型所有档位合计，每分钟只算输出 token。",
            "Across all levels for this model, output tokens per minute only.",
            new[] { "Avg output TPM" }),
        new("最后成功档", "Last success level",
            "没有触发限流的最高档，代表这次探测到的安全上限。",
            "Highest level that did not trigger rate limiting; represents the safe limit observed in this probe.",
            new[] { "Last Success Level" }),
        new("首个 429 档", "First 429 level",
            "第一次触发限流的档位；再往上加压力大概率继续被拒。",
            "Level where rate limiting first triggered; pushing higher will likely keep getting rejected.",
            new[] { "First 429 Level" }),
        new("429 次数", "429 count",
            "本次探测收到的 429 总数。",
            "Total 429 responses received in this probe.",
            new[] { "429 Count" }),
        new("限流行为", "Throttle behavior",
            "超限后的表现：快速拒绝、排队等待，还是客户端超时。",
            "What happens after exceeding the limit: fast rejection, queueing, or client timeout.",
            new[] { "Throttle Behavior" }),
        new("Retry-After", "Retry-After",
            "服务端建议等待多久再重试；没有该头时显示 —。",
            "How long the server suggests waiting before retrying; shows — when the header is absent."),
        new("档位", "Level",
            "这一档的目标压力：速率维度是 req/s，并发维度是同时在线流数。",
            "Target pressure for this level: req/s for rate dimensions, concurrent active streams for concurrency."),
        new("发出", "Issued",
            "该档实际发出的请求数。",
            "Requests actually sent at this level.",
            new[] { "Sent" }),
        new("成功", "Success",
            "该档成功完成的请求数。",
            "Requests completed successfully at this level.",
            new[] { "Succeeded" }),
        new("平均延迟(ms)", "Avg latency (ms)",
            "该档请求的平均耗时，包含排队和生成时间。",
            "Average request duration at this level, including queueing and generation time.",
            new[] { "Avg Latency (ms)", "Average latency (ms)", "Avg latency(ms)" }),
        new("状态", "Status",
            "该档是否触发限流或超时；正常只代表没被拒，不代表容量足够。",
            "Whether this level hit rate limiting or timeouts; normal only means not rejected, not that capacity is sufficient."),
    };

    private static readonly Dictionary<string, Tip> PlainTips = BuildPlainTips();

    private static Dictionary<string, Tip> BuildPlainTips()
    {
        var map = new Dictionary<string, Tip>(StringComparer.Ordinal);
        foreach (var tip in PlainTipEntries)
        {
            map[tip.ZhLabel] = tip;
            map[tip.EnLabel] = tip;
            if (tip.Aliases is null) continue;
            foreach (var alias in tip.Aliases) map[alias] = tip;
        }
        return map;
    }

    public static string PlainFor(string? header, string? fallback = null)
    {
        var key = (header ?? "").Trim();
        if (PlainTips.TryGetValue(key, out var tip)) return Loc.T(tip.ZhTip, tip.EnTip);
        return string.IsNullOrWhiteSpace(fallback) ? "" : fallback!;
    }

    /// <summary>配额探测维度说明：Tooltip / 帮助弹窗的统一口径。</summary>
    public static IReadOnlyDictionary<string, string> QuotaDimensionHelp => new Dictionary<string, string>
    {
        ["RPM"] = Loc.T(
            "每分钟请求数上限：统计 60 秒内发出的请求总数，超限通常直接返回 HTTP 429，与请求长短无关。",
            "Requests per minute limit: counts total requests sent in a 60-second window; exceeding it usually returns HTTP 429 immediately, regardless of request length."),
        ["TPM（合计）"] = Loc.T(
            "每分钟总 token 上限：输入与输出 token 合在一起计入配额，接近厂商计费和限流的统一口径。",
            "Total tokens per minute limit: input and output tokens are counted together against the quota, close to the vendor's unified billing and rate-limiting basis."),
        ["输入 TPM（ITPM）"] = Loc.T(
            "每分钟输入 token 上限：只统计提示词与上下文的 prefill token，输出不计入，适合判断长上下文请求的容量天花板。",
            "Input tokens per minute limit: counts only prefill tokens from prompts and context, excluding output; useful for estimating the capacity ceiling of long-context requests."),
        ["输出 TPM（OTPM）"] = Loc.T(
            "每分钟输出 token 上限：只统计模型生成的 decode token，输入不计入，适合判断生成型业务能承载多少产出。",
            "Output tokens per minute limit: counts only decode tokens generated by the model, excluding input; useful for estimating how much output a generation workload can sustain."),
        ["并发流数"] = Loc.T(
            "同一时刻允许在途的请求（流）数量上限：长流场景下它常比 RPM 更早触顶，超限时表现为排队、拒绝或超时。",
            "Maximum number of in-flight requests (streams) allowed at the same time: in long-stream scenarios it often hits the ceiling before RPM, showing up as queueing, rejection or timeouts when exceeded."),
        ["突发增速"] = Loc.T(
            "短窗口/突发桶限制（本工具不再单独探测该维度）：观察 RPM 阶梯是否在 token 速率明显低于稳态 TPM 时触发 429，以及 Retry-After 是否很短，可推断可能存在突发限流。",
            "Short-window/burst bucket limit (not probed as a separate dimension): if the RPM ladder trips 429 well below the steady TPM and Retry-After is short, burst limiting may be present."),
    };

    /// <summary>配额探测场景说明：Tooltip / 帮助弹窗的统一口径。</summary>
    public static IReadOnlyDictionary<string, string> QuotaScenarioHelp => new Dictionary<string, string>
    {
        ["轻量客服"] = Loc.T(
            "短输入短输出的高频对话，模拟客服机器人：主要压 RPM 与并发，token 消耗较低。",
            "High-frequency short-input, short-output chat simulating a customer-service bot: mainly stresses RPM and concurrency, with relatively low token consumption."),
        ["知识库问答"] = Loc.T(
            "较长上下文、中等输出的 RAG 问答：输入 token 占大头，主要探测输入 TPM 与 prefill 容量。",
            "RAG Q&A with longer context and medium output: input tokens dominate; mainly probes input TPM and prefill capacity."),
        ["长文写作"] = Loc.T(
            "较短输入、较长输出的内容生成：输出 token 占大头，主要探测输出 TPM 与长流并发上限。",
            "Content generation with short input and long output: output tokens dominate; mainly probes output TPM and long-stream concurrency limits."),
        ["编码/Agent"] = Loc.T(
            "长上下文加长输出的多轮工具调用：输入输出都高，贴近真实编码 Agent 的 token 构成。",
            "Multi-turn tool calls with long context and long output: both input and output are high, closely matching the token mix of a real coding agent."),
        ["全量边界"] = Loc.T(
            "按典型混合负载逐层加压，尽量摸清各维度（RPM、TPM、ITPM、OTPM、并发）的实际上限与先后顺序。",
            "Progressively ramps up a typical mixed workload to map the actual limits and ordering of each dimension (RPM, TPM, ITPM, OTPM, concurrency)."),
        ["自定义"] = Loc.T(
            "使用自定义的输入/输出 token 规模与请求参数探测，适合复现业务真实调用形态或验证特定配额假设。",
            "Probes with custom input/output token sizes and request parameters, useful for reproducing real production call patterns or validating specific quota assumptions."),
    };

}
