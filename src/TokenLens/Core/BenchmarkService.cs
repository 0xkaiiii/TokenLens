namespace MultimodalTool.Core;

public static class BenchmarkService
{
    /// <summary>测评负载：固定输入规模与输出上限，减少模型“话多/话少”对速率的干扰。</summary>
    public sealed record BenchProfile(
        string Key, string Name, string Description,
        int InputTokens, int MaxTokens, string? System, string Task,
        int TimeoutSeconds = 180);

    // 内置基准题：兼顾“指令遵循 + 结构化输出 + 精确格式”，避免寒暄或自由发挥
    // 影响解码速率测量。题面长度按各档位的输出预算收敛，防止正常回答也被截断。
    private const string ChatTask =
        "用简体中文作答，不要寒暄：\n" +
        "1) 一句话说明流式响应与非流式响应的本质差别；\n" +
        "2) 列出 4 个影响首 Token 时延的因素，每条不超过 12 字；\n" +
        "3) 给出 3 步排查顺序，从最可能的原因开始；\n" +
        "4) 末尾单独一行输出 JSON：{\"factors\":4,\"first_check\":\"<第一步名称>\"}。\n" +
        "总字数不超过 180 字。";

    private const string StandardTask =
        "你是大模型网关方案的评审人。先读背景材料，再严格按要求作答，不要寒暄，不要复述原文。\n" +
        "背景：某公司将 12 个业务系统接入统一大模型网关，日均调用 80 万次，覆盖客服问答、" +
        "合同抽取、代码补全与舆情摘要；当前痛点是多供应商切换成本高、限流不可控、缺少统一计量。\n" +
        "要求：\n" +
        "1) 提炼 3 个关键风险，每条一行，格式「风险 → 证据（引用材料中的关键词）→ 影响（可量化表述）」；\n" +
        "2) 给出 3 条改进建议，每条注明负责角色、首个落地动作与验收口径，并标出优先级 P0/P1/P2 及理由；\n" +
        "3) 用 3 行比较「自建网关」与「托管网关」在延迟、限流、计费上的取舍，每行不超过 40 字；\n" +
        "4) 结尾单独输出一行 JSON，字段固定且顺序不变：" +
        "{\"risks\":3,\"top_risk\":\"<风险名>\",\"priority\":\"P0\",\"weeks\":<整数>}，JSON 之外不得再输出文字。\n" +
        "约束：全文 300–450 字；使用简体中文；不使用 Markdown 表格；不编造材料中没有的数字。";

    private const string LongTask =
        "只依据背景材料作答，不要复述全文：\n" +
        "① 归纳 3 个反复出现的主题，每个主题后用「」引用一句原文作为证据；\n" +
        "② 指出材料中的 2 处矛盾或信息缺口，并说明依据；\n" +
        "③ 给出 2 条针对性的改进建议，注明预期的可观测指标。\n" +
        "总字数不超过 200 字，用简体中文分点作答。";

    public static BenchProfile[] Profiles => new[]
    {
        new BenchProfile("chat_512",
            Loc.T("轻量对话 · 512", "Light Chat · 512"),
            Loc.T("约 512 输入 / 256 输出，测交互响应速度", "~512 input / 256 output; measures interactive response speed"),
            WorkloadSpecs.ChatInput, WorkloadSpecs.ChatOutput, null, ChatTask),
        new BenchProfile("standard_1k",
            Loc.T("标准负载 · 1K", "Standard Load · 1K"),
            Loc.T("默认：约 1K 输入 + 512 输出，结构化回答", "Default: ~1K input + 512 output, structured answer"),
            WorkloadSpecs.StandardInput, WorkloadSpecs.StandardOutput, null, StandardTask),
        new BenchProfile("long_8k",
            Loc.T("长上下文 · 8K", "Long Context · 8K"),
            Loc.T("约 8K 输入，测 prefill 与长文理解", "~8K input; measures prefill and long-context comprehension"),
            WorkloadSpecs.LongInput, WorkloadSpecs.LongOutput, null, LongTask),
        new BenchProfile("long_16k",
            Loc.T("长上下文 · 16K", "Long Context · 16K"),
            Loc.T("约 16K 输入，覆盖知识库问答等中长上下文场景", "~16K input; covers knowledge-base Q&A and other mid/long-context scenarios"),
            WorkloadSpecs.MidInput, WorkloadSpecs.MidOutput, null, LongTask),
        new BenchProfile("agent_4k",
            Loc.T("Agent 约束 · 4K", "Agent Constraints · 4K"),
            Loc.T("系统提示 + 工具定义 + 4K 上下文 + JSON 输出", "System prompt + tool definitions + 4K context + JSON output"),
            WorkloadSpecs.AgentInput, WorkloadSpecs.AgentOutput, AgentSystemPrompt, AgentPrompt),
        new BenchProfile("coding_4k",
            Loc.T("Coding 编码 · 4K", "Coding · 4K"),
            Loc.T("4K 上下文 + 代码与测试生成（约 2K 输出）", "4K context + code and test generation (~2K output)"),
            WorkloadSpecs.CodingInput, WorkloadSpecs.CodingOutput, CodingSystemPrompt, CodingTask),
        new BenchProfile("agent_32k",
            Loc.T("Agent · 32K", "Agent · 32K"),
            Loc.T("工具定义 + 32K 长材料 + 分阶段计划 + JSON 摘要", "Tool definitions + 32K long material + phased plan + JSON summary"),
            WorkloadSpecs.AgentLongInput32K, WorkloadSpecs.AgentLongOutput32K, AgentSystemPrompt, AgentLongTask),
        new BenchProfile("agent_32k_natural",
            Loc.T("Agent · 32K · 自然输出", "Agent · 32K · Natural Output"),
            Loc.T("32K 长材料 + 不限定输出长度，观察真实输出长尾", "32K long material + unbounded output length; observes real output tail"),
            WorkloadSpecs.AgentLongInput32K, WorkloadSpecs.AgentNaturalOutput32K, AgentSystemPrompt, AgentNaturalTask),
        new BenchProfile("agent_128k",
            Loc.T("Agent · 128K", "Agent · 128K"),
            Loc.T("工具定义 + 128K 长材料 + 分阶段计划 + JSON 摘要", "Tool definitions + 128K long material + phased plan + JSON summary"),
            WorkloadSpecs.AgentLongInput128K, WorkloadSpecs.AgentLongOutput128K, AgentSystemPrompt, AgentLongTask),
        new BenchProfile("agent_200k",
            Loc.T("Agent · 200K", "Agent · 200K"),
            Loc.T("工具定义 + 200K 长材料 + 分阶段计划 + JSON 摘要", "Tool definitions + 200K long material + phased plan + JSON summary"),
            WorkloadSpecs.AgentLongInput200K, WorkloadSpecs.AgentLongOutput200K, AgentSystemPrompt, AgentLongTask),
    };

    public static BenchProfile DefaultProfile => Profiles[1];

    /// <summary>按负载把任务指令填充到目标输入规模，保证各模型看到同样体量的输入。</summary>
    public static string BuildRunPrompt(BenchProfile profile, string? taskOverride = null)
        => StressService.BuildInputPrompt(profile.InputTokens,
            string.IsNullOrWhiteSpace(taskOverride) ? profile.Task : taskOverride);

    public const string ProbePrompt =
        "请用简体中文回答，并分点说明：一家企业选择大模型 API 网关时，最应该关注哪 5 个指标？" +
        "每个指标给出定义、测量方法和一个合理阈值。最后用一句话总结。";

    public const string AgentSystemPrompt =
        "你是一名严谨的企业级 AI 应用架构师，运行在真实 Agent 环境中。你可以使用以下工具：\n" +
        "- search_docs(query: string, top_k?: number)：检索企业知识库；\n" +
        "- run_query(sql: string, timeout_ms?: number)：在只读副本上执行查询；\n" +
        "- create_ticket(title: string, priority: \"P0\"|\"P1\"|\"P2\", detail: string)：创建工单；\n" +
        "- send_email(to: string[], subject: string, body: string)：发送邮件。\n" +
        "调用约束：1) 只能使用已定义的工具与参数；2) 需要事实时先检索，不要编造；" +
        "3) 一次只输出一个工具调用或一个最终答案；4) 最终答案必须包含 JSON 摘要。" +
        "除非用户要求，否则不要省略关键步骤。";

    public const string AgentPrompt =
        "【任务】请以技术负责人的视角，评估将现有单体应用接入大模型网关的改造方案。\n" +
        "【约束】1) 给出 3 个阶段；2) 每阶段列出目标、风险、验收标准；3) 总字数不超过 600 字；" +
        "4) 结尾输出一个 JSON 摘要，字段为 phase_count、top_risk、estimated_weeks。\n" +
        "【上下文】公司现有 12 个业务系统，日均调用外部模型接口 80 万次，主要场景为客服问答、" +
        "合同抽取、代码补全和舆情摘要；当前痛点是多供应商切换成本高、限流不可控、缺少统一计量。";

    /// <summary>长上下文 Agent 任务：长材料通读 → 分阶段计划 → 工具步骤 → JSON 摘要，考察长上下文理解与结构完整性。</summary>
    public const string AgentLongTask =
        "【任务】你已在 Agent 环境中读取了附带的全部背景材料，请基于材料完成以下工作，不要寒暄、不要复述原文。\n" +
        "1) 通读材料，提炼 4 个反复出现的关键主题，每个主题后用「」引用一句原文作为证据；\n" +
        "2) 给出一份分阶段执行计划：共 3 个阶段，每阶段列出目标、需要调用的工具（从系统定义的工具中选择）、" +
        "关键风险与验收标准，并标明阶段依赖关系；\n" +
        "3) 指出材料中的 2 处矛盾或信息缺口，说明判断依据，以及需要补充检索的内容；\n" +
        "4) 结尾单独输出一行 JSON 摘要，字段固定且顺序不变：" +
        "{\"themes\":4,\"phases\":3,\"top_risk\":\"<风险名>\",\"gaps\":2,\"next_action\":\"<一个工具调用>\"}，" +
        "JSON 之外不得再输出文字。\n" +
        "约束：使用简体中文；正文不超过 900 字；不编造材料中没有的事实与数字；工具调用必须符合参数约束。";

    /// <summary>32K 自然输出任务：不限定篇幅，让输出长度由内容和 EOS 决定，用于观察输出长尾。</summary>
    public const string AgentNaturalTask =
        "【任务】你已在 Agent 环境中读取了附带的全部背景材料，请基于材料完成一份尽量完整、可执行的分析，不要寒暄、不要复述原文。\n" +
        "1) 提炼材料中的关键主题，每个主题后用「」引用一句原文作为证据；\n" +
        "2) 给出分阶段执行计划：每阶段列出目标、需要调用的工具、关键风险与验收标准，并标明依赖关系；\n" +
        "3) 指出材料中的矛盾或信息缺口，说明判断依据与需要补充检索的内容；\n" +
        "4) 结尾单独输出一行 JSON 摘要，字段固定：" +
        "{\"themes\":<数量>,\"phases\":<数量>,\"top_risk\":\"<风险名>\",\"gaps\":<数量>,\"next_action\":\"<一个工具调用>\"}。\n" +
        "约束：使用简体中文；篇幅由内容需要决定，不要为了凑长度重复；信息不足时明确说明；不编造材料中没有的事实与数字。";

    public const string CodingSystemPrompt =
        "你是一名资深软件工程师，负责把需求落成可运行的代码。遵守：只输出代码与必要的结构说明；" +
        "使用类型标注与 docstring；处理边界条件；测试可独立运行；不编造不存在的标准库 API。";

    /// <summary>编码场景任务：同时考察长上下文理解、长代码输出与结构完整性。</summary>
    public const string CodingTask =
        "【任务】用 Python 3.11 实现生产可用的异步 HTTP 客户端 `GatewayClient`，要求：\n" +
        "1) 指数退避重试：最多 4 次，覆盖 429/5xx，尊重 Retry-After；\n" +
        "2) 令牌桶限流：可配置 QPS 与突发；\n" +
        "3) 支持超时、取消与连接复用；\n" +
        "4) `request()` 返回 status、headers、body、attempts、elapsed_ms；\n" +
        "5) 附 6 个 pytest 用例，覆盖成功、重试、429、超时、取消与限流。\n" +
        "先给出模块结构（不超过 10 行），再给出完整代码与测试；代码含类型标注与 docstring，" +
        "总行数控制在 350 行内，不要输出无关解释。";

    public static async Task<List<StreamResult>> RunBatchAsync(
        string baseUrl, string apiKey, IReadOnlyList<string> models, string proto,
        int concurrency, int repeat, bool agentMode, string prompt, string systemPrompt,
        int maxTokens, IProgress<(string Model, StreamResult? Result, int Done, int Total)>? progress,
        CancellationToken ct, bool? reasoningOn = null, bool officialReasoning = false,
        string? reasoningEffort = null, IReadOnlyDictionary<string, ModelCapability>? capabilities = null,
        int timeoutSeconds = 180)
    {
        var results = new List<StreamResult>();
        var gate = new SemaphoreSlim(Math.Max(1, concurrency));
        var done = 0;
        var total = models.Count;
        var tasks = models.Select(async model =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var result = await RunModelAsync(baseUrl, apiKey, model, proto, repeat,
                    agentMode, prompt, systemPrompt, maxTokens, ct, reasoningOn, officialReasoning,
                    reasoningEffort, capabilities?.GetValueOrDefault(model), timeoutSeconds);
                lock (results)
                {
                    results.Add(result);
                    done++;
                }
                progress?.Report((model, result, done, total));
            }
            finally
            {
                gate.Release();
            }
        });
        await Task.WhenAll(tasks);
        return results.OrderByDescending(r => r.Ok)
            .ThenBy(r => r.Ttft ?? double.MaxValue)
            .ThenByDescending(r => r.Tps ?? 0).ToList();
    }

    /// <summary>统一的运行口径：推理开关、思考强度与最小输出预算（基础测评与并发测试共用）。</summary>
    public static (bool? ReasoningOn, string? Effort, int Budget, int MinOutput) ResolveRunPlan(
        string model, int maxTokens, bool? reasoningOn, bool officialReasoning,
        string? reasoningEffort, ModelCapability? capability)
    {
        // 对标官方：按该模型官方基准的推理口径执行；官方未公布则按关闭处理。
        var official = OfficialProfiles.Match(model);
        var effectiveReasoning = officialReasoning
            ? (official?.ReasoningOn ?? false)
            : reasoningOn;
        // 对标官方 / 按模型默认时不额外干预强度；显式强度只在真正开启推理时下发。
        var effort = effectiveReasoning == true && !officialReasoning ? reasoningEffort : null;
        // 默认关闭推理；开启推理、或该模型关不掉推理时，把预算抬到该模型的最小推理预算。
        var plan = capability is null
            ? ReasoningControl.Resolve(model)
            : ReasoningControl.Resolve(model, capability);
        var minOutput = capability is null
            ? ModelPolicy.MinOutputFor(model)
            : ModelPolicy.MinOutputFor(capability);
        var forced = capability?.ForcedThinking ?? !plan.CanDisable;
        var defaultsToThinking = capability?.DefaultOn == true;
        var needBudget = effectiveReasoning == true
                         || (effectiveReasoning is null && (forced || defaultsToThinking
                                                           || ModelPolicy.LooksLikeReasoning(model)))
                         || ReasoningControl.NeedsReasoningBudget(plan, effectiveReasoning);
        var budget = needBudget ? Math.Max(maxTokens, minOutput) : maxTokens;
        return (effectiveReasoning, effort, budget, minOutput);
    }

    public static async Task<StreamResult> RunModelAsync(
        string baseUrl, string apiKey, string model, string proto, int repeat,
        bool agentMode, string prompt, string systemPrompt, int maxTokens, CancellationToken ct,
        bool? reasoningOn = null, bool officialReasoning = false, string? reasoningEffort = null,
        ModelCapability? capability = null, int timeoutSeconds = 180)
    {
        var (effectiveReasoning, effort, budget, minOutput) = ResolveRunPlan(
            model, maxTokens, reasoningOn, officialReasoning, reasoningEffort, capability);
        var runs = new List<StreamResult>();

        async Task RunAllAsync()
        {
            runs.Clear();
            for (var i = 0; i < Math.Max(1, repeat); i++)
            {
                ct.ThrowIfCancellationRequested();
                var run = await ApiClient.StreamOnceAsync(baseUrl, apiKey, model, proto, prompt,
                    systemPrompt, budget, timeoutSeconds > 0 ? timeoutSeconds : 180, null, ct,
                    effectiveReasoning, effort, capability);
                run.Model = model;
                runs.Add(run);
            }
        }

        await RunAllAsync();
        var ok = runs.Where(r => r.Ok).ToList();

        // 名字看不出来、但实际只吐思考不吐正文：自动提高预算重跑一次
        if (ok.Count > 0 && budget < minOutput
            && ok.All(r => string.IsNullOrWhiteSpace(r.Output) && r.ReasoningChars > 0))
        {
            budget = Math.Max(minOutput, budget * 2);
            await RunAllAsync();
            ok = runs.Where(r => r.Ok).ToList();
        }
        if (ok.Count == 0)
        {
            return new StreamResult
            {
                Model = model,
                Proto = proto,
                Error = runs.LastOrDefault()?.Error ?? Loc.T("请求失败", "Request failed"),
                StatusCode = runs.LastOrDefault()?.StatusCode,
                N = runs.Count,
                FailRuns = runs.Count,
            };
        }

        var ttfts = ok.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value).ToList();
        var tpss = ok.Where(r => r.Tps.HasValue).Select(r => r.Tps!.Value).ToList();
        var tokens = ok.Where(r => r.Tokens.HasValue).Select(r => r.Tokens!.Value).ToList();
        var ttft = ttfts.Count > 0 ? ApiClient.Percentile(ttfts, 0.5) : (double?)null;
        var tps = tpss.Count > 0 ? ApiClient.Percentile(tpss, 0.5) : (double?)null;
        var summary = new StreamResult
        {
            Model = model,
            Proto = ok[0].Proto,
            Ttft = ttft,
            Tps = tps,
            Tokens = tokens.Count > 0 ? (int)Math.Round(ApiClient.Percentile(tokens.Select(t => (double)t), 0.5)) : null,
            Elapsed = ok[0].Elapsed,
            Preview = ok[0].Preview,
            Output = ok[0].Output,
            StatusCode = ok[0].StatusCode,
            Truncated = ok.Any(r => r.Truncated),
            Exact = ok.All(r => r.Exact),
            TpsDecode = ok[0].TpsDecode,
            Tpot = ok[0].Tpot,
            ItlMedian = ok[0].ItlMedian,
            ItlP90 = ok[0].ItlP90,
            DeltaCount = ok[0].DeltaCount,
            ChunkCount = ok[0].ChunkCount,
            Buffered = ok[0].Buffered,
            StreamCredible = ok[0].StreamCredible,
            ReasoningChars = ok[0].ReasoningChars,
            ContentChars = ok[0].ContentChars,
            Chars = ok[0].Chars,
            PromptTokens = ok[0].PromptTokens,
            CompletionTokens = ok[0].CompletionTokens,
            MaxTokens = ok[0].MaxTokens,
            N = runs.Count,
            FailRuns = runs.Count - ok.Count,
            TtftMin = ttfts.Count > 0 ? ttfts.Min() : null,
            TtftMax = ttfts.Count > 0 ? ttfts.Max() : null,
            TpsMin = tpss.Count > 0 ? tpss.Min() : null,
            TpsMax = tpss.Count > 0 ? tpss.Max() : null,
        };
        if (ttfts.Count > 1)
            summary.TtftJitter = Math.Sqrt(ttfts.Sum(v => (v - ttft!.Value) * (v - ttft.Value)) / ttfts.Count);
        if (tpss.Count > 1 && tps.HasValue)
            summary.TpsJitter = Math.Sqrt(tpss.Sum(v => (v - tps.Value) * (v - tps.Value)) / tpss.Count);
        return summary;
    }


}
