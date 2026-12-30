using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace MultimodalTool.Core;

public static class StressService
{
    /// <summary>同类 SLO 参考值：按档位区分，flash 与 pro 不再共用同一把尺子。</summary>
    public static Dictionary<ModelTier, SloProfile> Slo => new()
    {
        [ModelTier.Turbo] = new()
        {
            Label = TierLabel(ModelTier.Turbo),
            ErrorRate = 0.5, TtftP50 = 500, TtftP99 = 1500, TpotP50 = 20, OutputTps = 50,
        },
        [ModelTier.Standard] = new()
        {
            Label = TierLabel(ModelTier.Standard),
            ErrorRate = 1.0, TtftP50 = 900, TtftP99 = 3000, TpotP50 = 40, OutputTps = 25,
        },
        [ModelTier.Pro] = new()
        {
            Label = TierLabel(ModelTier.Pro),
            ErrorRate = 1.0, TtftP50 = 1500, TtftP99 = 4500, TpotP50 = 80, OutputTps = 12.5,
        },
        [ModelTier.Reasoning] = new()
        {
            Label = TierLabel(ModelTier.Reasoning),
            ErrorRate = 1.0, TtftP50 = 6000, TtftP99 = 20000, TpotP50 = 120, OutputTps = 8.3,
        },
        [ModelTier.Acceptance] = new()
        {
            Label = TierLabel(ModelTier.Acceptance),
            ErrorRate = 0.1,
            TtftP50 = 2000, TtftP75 = 3300, TtftP90 = 5300, TtftP99 = 20000,
            TpotP50 = 6.67, TpotP99 = 16.7, OutputTps = 150,
            ItlMaxP99 = 500,
        },
    };

    public static string TierLabel(ModelTier tier) => tier switch
    {
        ModelTier.Turbo => Loc.T("极速档（flash / mini / lite）", "Turbo (flash / mini / lite)"),
        ModelTier.Standard => Loc.T("标准档（通用对话模型）", "Standard (general chat models)"),
        ModelTier.Pro => Loc.T("旗舰档（pro / plus / max）", "Flagship (pro / plus / max)"),
        ModelTier.Reasoning => Loc.T("推理模式标准（开启思考，含思考等待）", "Reasoning mode baseline (thinking on, includes thinking wait)"),
        ModelTier.Acceptance => Loc.T("客户验收标准（首字分档 + 99.9% 成功率）", "Customer acceptance criteria (tiered TTFA + 99.9% success rate)"),
        _ => Loc.T("标准档（通用对话模型）", "Standard (general chat models)"),
    };

    public static string TierShortLabel(ModelTier tier) => tier switch
    {
        ModelTier.Turbo => Loc.T("极速档", "Turbo"),
        ModelTier.Pro => Loc.T("旗舰档", "Flagship"),
        ModelTier.Reasoning => Loc.T("推理模式", "Reasoning"),
        ModelTier.Acceptance => Loc.T("验收标准", "Acceptance"),
        _ => Loc.T("标准档", "Standard"),
    };

    /// <summary>按模型名猜档位；用户可在压测页覆盖。</summary>
    public static ModelTier ClassifyTier(string model)
    {
        var tokens = Regex.Split((model ?? "").ToLowerInvariant(), "[^a-z0-9.]+")
            .Where(t => t.Length > 0).ToHashSet();
        bool Has(params string[] names) => names.Any(tokens.Contains);

        // 推理能力不再是一种“档位”：同一档位的模型都可能开启/关闭推理。
        // 档位只看模型定位（flash/lite/mini → 极速，pro/plus/max → 旗舰）。
        if (Has("flash", "lite", "mini", "turbo", "air", "haiku", "small", "nano", "instant", "spark"))
            return ModelTier.Turbo;
        if (Has("pro", "plus", "max", "ultra", "opus", "large", "flagship", "sonnet", "premier"))
            return ModelTier.Pro;
        return ModelTier.Standard;
    }

    /// <summary>模型名是否带推理/思考先验（只用于提示，不再改变档位）。</summary>
    public static bool IsReasoningName(string model) => ReasoningNameScore(model) > 0;

    /// <summary>名称先验的推理置信度（0–100）：强关键词 100，弱线索 50。</summary>
    public static double ReasoningNameScore(string model)
    {
        var tokens = Regex.Split((model ?? "").ToLowerInvariant(), "[^a-z0-9.]+")
            .Where(t => t.Length > 0).ToHashSet();
        if (tokens.Any(t => t is "reasoning" or "reasoner" or "thinking" or "think"
                            or "r1" or "o1" or "o3" or "o4" or "qwq" or "qvq"
                            or "k3" or "k3.1"))
            return 100;
        if (tokens.Any(t => t is "cot" or "thought" or "reflect" or "deliberate"))
            return 50;
        return 0;
    }

    /// <summary>加权识别结果：名称先验 60% + 实际探测 40%，达到 50 分按推理开启处理。</summary>
    public sealed record ReasoningDetection(bool Detected, double NameScore, double ProbeScore,
        double TotalScore, string Basis);

    public const double ReasoningNameWeight = 0.6;
    public const double ReasoningProbeWeight = 0.4;
    public const double ReasoningThreshold = 50;

    /// <summary>本次评分使用的标准：验收档固定用验收标准；其余按“是否开启推理”切换。</summary>
    public static ModelTier EvaluationTier(ModelTier tier, bool reasoningOn)
        => reasoningOn && tier != ModelTier.Acceptance ? ModelTier.Reasoning : tier;

    /// <summary>内置参考基线来自 DeepSeek 官方公布数据，仅对 DeepSeek 模型展示，避免与其他模型错配。</summary>
    public static string BaselineLabel => Loc.T("DeepSeek 官方公布数据（2026-10-15）", "DeepSeek official published data (2026-10-15)");
    public static bool HasBuiltInBaseline(string model)
        => (model ?? "").Contains("deepseek", StringComparison.OrdinalIgnoreCase);
    public static readonly Dictionary<string, double> Baseline = new()
    {
        ["error_rate"] = 0.0,
        ["latency_p50"] = 882.0,
        ["latency_p75"] = 1272.0,
        ["latency_p90"] = 2848.0,
        ["latency_p95"] = 3033.0,
        ["latency_p99"] = 3381.0,
        ["latency_p999"] = 5080.0,
        ["ttft_p50"] = 599.0,
        ["ttft_p99"] = 1071.0,
    };

    private sealed record TimedSample(double At, long Tokens, long Output);

    private static double PeakPerMinute(IReadOnlyList<TimedSample> samples, double windowSeconds,
        Func<TimedSample, long> value)
    {
        if (samples.Count == 0) return 0;
        var sorted = samples.OrderBy(s => s.At).ToList();
        var window = Math.Max(0.001, windowSeconds);
        long current = 0;
        double peak = 0;
        var left = 0;
        for (var right = 0; right < sorted.Count; right++)
        {
            current += value(sorted[right]);
            while (sorted[right].At - sorted[left].At > window)
            {
                current -= value(sorted[left]);
                left++;
            }
            peak = Math.Max(peak, current);
        }
        return peak * 60.0 / window;
    }

    private const string FillerUnit =
        "供应商交付数据需要按季度核对，采购、质量与合规团队会共同检查合同条款、" +
        "验收记录、异常处理结果与整改闭环情况，并把结论同步给项目经理。";

    private const string TaskGeneral = "请先通读上面的背景材料，然后总结其中的三个关键风险点，并给出可执行的处置建议。";

    private const string TaskMath =
        "一家供应商连续三个月的交付准时率分别为 92%、87% 和 95%，采购成本分别为 120 万元、" +
        "135 万元和 128 万元。请分步计算：① 三个月平均准时率；② 采购成本合计与月度均值；" +
        "③ 若要求准时率不低于 93%，还需要提升多少个百分点。请写出计算过程，最后给出结论。";

    private const string TaskChat = "请用 5 句话说明流式 SSE 返回与一次性返回的差异，以及在网关侧可能出现的攒包问题。";

    public static string BuildInputPrompt(int targetTokens, string? task = null)
    {
        targetTokens = Math.Max(16, targetTokens);
        task ??= TaskGeneral;
        var targetChars = (int)(targetTokens * 1.5);
        var need = Math.Max(0, targetChars - task.Length);
        var repeats = Math.Max(1, (int)Math.Ceiling(need / (double)Math.Max(1, FillerUnit.Length)));
        var filler = string.Concat(Enumerable.Repeat(FillerUnit, repeats));
        if (filler.Length > need) filler = filler[..need];
        return $"【背景材料】\n{filler}\n\n【任务】\n{task}";
    }

    /// <summary>
    /// 按场景内置命中率构造热缓存负载：稳定前缀约占输入 token 的 hitRate（计入 system 提示词），
    /// 其余部分是每次请求可变化的尾部（放置随机 nonce 与任务）。总长度与冷缓存负载保持同一量级。
    /// </summary>
    public static (string Prefix, string Tail) BuildCachedInputPrompt(
        int targetTokens, string? task, string? system, double hitRate)
    {
        targetTokens = Math.Max(64, targetTokens);
        task ??= TaskGeneral;
        var h = double.IsFinite(hitRate) ? Math.Clamp(hitRate, 0, 0.95) : 0;
        var targetChars = (int)(targetTokens * 1.5);
        var promptCharsNeed = Math.Max(0, targetChars - task.Length);
        var systemChars = system?.Length ?? 0;
        var totalChars = targetChars + systemChars;
        const string prefixHeader = "【共享背景材料（固定前缀）】\n";
        const string tailHeader = "【本轮追问】\n";

        // 稳定前缀目标字符数 = 总输入 × 命中率 − 已固定的 system 提示词；
        // 至少给任务、随机标识与少量变化尾部留出空间。
        var prefixCharsTarget = (int)Math.Round(totalChars * h) - systemChars;
        var maxPrefixChars = Math.Max(0, targetChars - task.Length - 128);
        prefixCharsTarget = Math.Clamp(prefixCharsTarget, 0, maxPrefixChars);
        if (prefixCharsTarget < 32)
            return ("", $"【背景材料】\n{FillerOf(promptCharsNeed)}\n\n【任务】\n{task}");

        var prefixFillerChars = Math.Max(0, prefixCharsTarget - prefixHeader.Length - 2);
        var prefix = prefixHeader + FillerOf(prefixFillerChars) + "\n\n";
        var tailFillerChars = Math.Max(0, promptCharsNeed - prefixFillerChars);
        var tail = tailHeader + FillerOf(tailFillerChars) + $"\n\n【任务】\n{task}";
        return (prefix, tail);
    }

    private static string FillerOf(int chars)
    {
        if (chars <= 0) return "";
        var repeats = Math.Max(1, (int)Math.Ceiling(chars / (double)Math.Max(1, FillerUnit.Length)));
        var text = string.Concat(Enumerable.Repeat(FillerUnit, repeats));
        return text.Length > chars ? text[..chars] : text;
    }

    /// <summary>
    /// 开跑前的能力探测：发一条极小请求，看是否产生思考 token。
    /// 模型名里没有 thinking / r1 等线索时，靠这一步识别混合推理模型（例如 v4-flash 默认开启思考）。
    /// </summary>
    public static async Task<ReasoningDetection> DetectReasoningAsync(string baseUrl, string apiKey,
        string model, string proto, CancellationToken ct)
    {
        var nameScore = ReasoningNameScore(model);
        var messages = new List<ChatMessage>
        {
            new() { Role = "user", Content = "请用一个词回答：2 的 10 次方是多少？" },
        };
        var result = await ApiClient.StreamOnceAsync(baseUrl, apiKey, model, proto,
            prompt: null, system: "", maxTokens: 64, timeout: 60, messages: messages, ct: ct);

        var probeScore =
            result.ReasoningTokens is >= 16 ? 100
            : result.ReasoningChars > 0 || result.ReasoningTokens is > 0 ? 80
            // 预算被截断且没有正文，也说明思考占用了预算
            : result.FinishReason is "length" or "max_tokens"
              && string.IsNullOrWhiteSpace(result.Output) && (result.CompletionTokens ?? 0) > 0 ? 70
            : 0;
        var total = nameScore * ReasoningNameWeight + probeScore * ReasoningProbeWeight;
        var detected = total >= ReasoningThreshold;
        // 报告里只说人话，加权分数只用于内部判定，不对外展示。
        var basis = detected
            ? Loc.T("自动检测：探测到思考输出，按推理开启对比", "Auto-detected: thinking output observed; compared with reasoning enabled")
            : probeScore >= 70
                ? Loc.T("自动检测：未读到正文、输出疑似被思考占用，按推理关闭对比", "Auto-detected: no visible output; output likely consumed by thinking; compared with reasoning disabled")
                : Loc.T("自动检测：未观察到思考输出，按推理关闭对比", "Auto-detected: no thinking output observed; compared with reasoning disabled");
        return new ReasoningDetection(detected, nameScore, probeScore, total, basis);
    }

    public static List<ChatMessage> MultiTurnMessages() => new()
    {
        new() { Role = "system", Content = "你是企业内部的供应商风险助手，回答保持简洁、结论先行。" },
        new() { Role = "user", Content = "我们正在做供应商接口稳定性检查，请先记住检查项编号 CHK-001。" },
        new() { Role = "assistant", Content = "已记录检查项 CHK-001。" },
        new() { Role = "user", Content = "第二个检查项编号是 CHK-002，请一并记住。" },
        new() { Role = "assistant", Content = "已记录检查项 CHK-002。" },
        new() { Role = "user", Content = "请按顺序复述刚才两个检查项编号，并用一句话说明本次检查的目的。" },
    };

    public static List<StressScenario> DefaultScenarios() => new()
    {
        new() { Key = "l2_c1_256", Name = Loc.T("L2 并发1 · 输入256", "L2 Concurrency 1 · Input 256"), Group = "并发与容量", Concurrency = 1, InputTokens = 256, MaxTokens = WorkloadSpecs.ChatOutput, Description = Loc.T("单并发、约 256 输入 token 的短上下文请求。", "Single concurrency, short-context request with ~256 input tokens.") },
        new() { Key = "l2_c4_256", Name = Loc.T("L2 并发4 · 输入256", "L2 Concurrency 4 · Input 256"), Group = "并发与容量", Concurrency = 4, InputTokens = 256, MaxTokens = WorkloadSpecs.ChatOutput, Description = Loc.T("4 路并发、约 256 输入 token，观察并发下的时延与限流。", "4-way concurrency, ~256 input tokens; observes latency and rate limiting under concurrency.") },
        new() { Key = "l2_c1_1024", Name = Loc.T("L2 并发1 · 输入1024", "L2 Concurrency 1 · Input 1024"), Group = "并发与容量", Concurrency = 1, InputTokens = WorkloadSpecs.StandardInput, MaxTokens = WorkloadSpecs.ChatOutput, Description = Loc.T("单并发、约 1024 输入 token 的标准上下文请求。", "Single concurrency, standard-context request with ~1024 input tokens.") },
        new() { Key = "l2_c4_1024", Name = Loc.T("L2 并发4 · 输入1024", "L2 Concurrency 4 · Input 1024"), Group = "并发与容量", Concurrency = 4, InputTokens = WorkloadSpecs.StandardInput, MaxTokens = WorkloadSpecs.ChatOutput, Description = Loc.T("4 路并发、约 1024 输入 token，容量与时延的关键组合。", "4-way concurrency, ~1024 input tokens; key combination for capacity and latency.") },
        new() { Key = "case_sse", Name = Loc.T("L7 SSE 流式输出", "L7 SSE Streaming Output"), Group = "代表性用例", Concurrency = 1, MaxTokens = WorkloadSpecs.ChatOutput, Prompt = TaskChat, Description = Loc.T("验证流式增量返回、首包与 TTFT 是否正常。", "Verifies incremental streaming, first chunk, and TTFT.") },
        new() { Key = "case_multi_turn", Name = Loc.T("L7 多轮对话", "L7 Multi-Turn Chat"), Group = "代表性用例", Concurrency = 1, MaxTokens = WorkloadSpecs.ChatOutput, Messages = MultiTurnMessages(), Description = Loc.T("3 轮对话（含 system 与历史消息），验证上下文拼接。", "3-turn conversation (with system and history messages); verifies context assembly.") },
        new() { Key = "case_long_8k", Name = Loc.T("L7 长上下文 8K", "L7 Long Context 8K"), Group = "代表性用例", Concurrency = 1, InputTokens = WorkloadSpecs.LongInput, MaxTokens = WorkloadSpecs.LongOutput, Prompt = "请从上面的背景材料中提炼出交付、质量、合规三个维度的要点，各一句话。", Description = Loc.T("约 8K 输入 token，验证 prefill 能力与长文理解。", "~8K input tokens; verifies prefill capability and long-document comprehension.") },
        new() { Key = "case_long_32k", Name = Loc.T("L7 长上下文 32K", "L7 Long Context 32K"), Group = "代表性用例", Concurrency = 1, InputTokens = WorkloadSpecs.ExtraLongInput, MaxTokens = WorkloadSpecs.ExtraLongOutput, Prompt = "请从上面的背景材料中找出重复出现的主题，并给出三点改进建议。", Description = Loc.T("约 32K 输入 token，验证上下文上限与长文时延。", "~32K input tokens; verifies context limit and long-context latency.") },
        new() { Key = "case_math", Name = Loc.T("L7 数学与推理", "L7 Math & Reasoning"), Group = "代表性用例", Concurrency = 1, MaxTokens = WorkloadSpecs.MathOutput, Prompt = TaskMath, Description = Loc.T("多步计算题，验证推理链输出与思考 token 统计。", "Multi-step calculation task; verifies reasoning-chain output and thinking token accounting.") },
        new() { Key = "case_code", Name = Loc.T("L7 编码任务 · 4K", "L7 Coding Task · 4K"), Group = "代表性用例", Concurrency = 1, InputTokens = WorkloadSpecs.CodingInput, MaxTokens = WorkloadSpecs.CodingOutput, Prompt = BenchmarkService.CodingTask, Description = Loc.T("约 4K 上下文 + 代码与测试生成，验证长输出吞吐与结构完整性。", "~4K context + code and test generation; verifies long-output throughput and structural integrity.") },

        // B 组：定时长容量压测（按时间持续打，不再按固定次数）
        new()
        {
            Key = "b1_sustained", Name = Loc.T("B1 持续压测 · 32 并发 · 10 分钟", "B1 Sustained Stress · 32 Concurrency · 10 min"), Group = "容量与 TPM",
            Concurrency = 32, InputTokens = WorkloadSpecs.CapacityInput, MaxTokens = WorkloadSpecs.CapacityOutput, DurationSeconds = 600, EnabledByDefault = false,
            Prompt = TaskGeneral,
            Description = Loc.T("32 路并发持续 10 分钟，记录 tokens/min、成功率、P95 与 429；用于计算单实例/单网关的持续容量。", "32-way concurrency for 10 minutes; records tokens/min, success rate, P95, and 429s; used to calculate sustained capacity per instance/gateway."),
        },
        new()
        {
            Key = "b2_peak", Name = Loc.T("B2 峰值压测 · 64 并发 · 10 分钟", "B2 Peak Stress · 64 Concurrency · 10 min"), Group = "容量与 TPM",
            Concurrency = 64, InputTokens = WorkloadSpecs.CapacityInput, MaxTokens = WorkloadSpecs.CapacityOutput, DurationSeconds = 600, EnabledByDefault = false,
            Prompt = TaskGeneral,
            Description = Loc.T("64 路并发持续 10 分钟，观察吞吐是否随并发线性增长；不增长即为扩容瓶颈点。", "64-way concurrency for 10 minutes; observes whether throughput scales linearly with concurrency; lack of growth indicates a scaling bottleneck."),
        },

        // D 组：缓存命中专项（串行 + 间隔 >1s）
        new()
        {
            Key = "d1_cache_same", Name = Loc.T("D1 缓存 · 同前缀同问句", "D1 Cache · Same Prefix & Question"), Group = "缓存命中",
            Kind = ScenarioKind.Cache, CacheMode = CacheMode.Identical, CachePrefixTokens = WorkloadSpecs.CachePrefixInput,
            Concurrency = 1, MaxTokens = WorkloadSpecs.CacheOutput, EnabledByDefault = false,
            Description = Loc.T("相同 system 前缀 + 相同问句，串行发送；第 2 条起应接近理论命中率（可复用前缀 ÷ prompt）。", "Same system prefix + same question, sent serially; from the 2nd request onward, should approach theoretical hit rate (reusable prefix ÷ prompt)."),
        },
        new()
        {
            Key = "d2_cache_history", Name = Loc.T("D2 缓存 · 同历史换尾问", "D2 Cache · Same History, Varying Tail"), Group = "缓存命中",
            Kind = ScenarioKind.Cache, CacheMode = CacheMode.SameHistory, CachePrefixTokens = WorkloadSpecs.CachePrefixInput,
            Concurrency = 1, MaxTokens = WorkloadSpecs.CacheOutput, EnabledByDefault = false,
            Description = Loc.T("相同多轮历史 + 变化的尾问，命中可复用的历史部分；用于验证多轮场景的前缀缓存。", "Same multi-turn history + varying tail question; hits the reusable history portion; verifies prefix caching in multi-turn scenarios."),
        },
        new()
        {
            Key = "d3_cache_cold", Name = Loc.T("D3 缓存 · 冷启动对照", "D3 Cache · Cold-Start Control"), Group = "缓存命中",
            Kind = ScenarioKind.Cache, CacheMode = CacheMode.ColdPrefix, CachePrefixTokens = WorkloadSpecs.CachePrefixInput,
            Concurrency = 1, MaxTokens = WorkloadSpecs.CacheOutput, EnabledByDefault = false,
            Description = Loc.T("每条请求换独立前缀，命中率应接近 0，用于证明缓存确实生效而非接口恒定返回。", "Each request uses a unique prefix; hit rate should be near 0, proving caching is actually working rather than the API returning constant responses."),
        },
        new()
        {
            Key = "d4_cache_long16k", Name = Loc.T("D4 缓存 · 长前缀 16K", "D4 Cache · Long Prefix 16K"), Group = "缓存命中",
            Kind = ScenarioKind.Cache, CacheMode = CacheMode.Identical,
            CachePrefixTokens = WorkloadSpecs.CacheLongPrefixInput,
            Concurrency = 1, MaxTokens = WorkloadSpecs.CacheOutput, EnabledByDefault = false,
            CacheSpacingMs = 5000,
            Description = Loc.T("约 16K 共享前缀 + 相同问句，间隔 5 秒串行发送；观察大前缀下的缓存命中与更长 TTL。默认不勾选。", "~16K shared prefix + same question, sent serially at 5-second intervals; observes cache hits and longer TTL with large prefixes. Unchecked by default."),
        },
        new()
        {
            Key = "d5_cache_long64k", Name = Loc.T("D5 缓存 · 长前缀 64K", "D5 Cache · Long Prefix 64K"), Group = "缓存命中",
            Kind = ScenarioKind.Cache, CacheMode = CacheMode.Identical,
            CachePrefixTokens = WorkloadSpecs.CacheExtraLongPrefixInput,
            Concurrency = 1, MaxTokens = WorkloadSpecs.CacheOutput, EnabledByDefault = false,
            CacheSpacingMs = 5000,
            Description = Loc.T("约 64K 共享前缀 + 相同问句，间隔 5 秒串行发送；验证大前缀缓存的可复用性与跨 TTL 表现。默认不勾选。", "~64K shared prefix + same question, sent serially at 5-second intervals; verifies reusability and cross-TTL behavior of large-prefix caches. Unchecked by default."),
        },
    };

    private const string ImageRecognitionPrompt =
        "请观察这张图片并用简体中文回答：1) 画面主体是什么；2) 列出 3–5 个可见对象或文字；" +
        "3) 描述场景、颜色与构图；4) 如果图中有图表或表格，读出关键数值或趋势。控制在 150 字以内。";

    private const string VideoRecognitionPrompt =
        "请观察这段视频并用简体中文回答：1) 视频主体与场景；2) 主体的动作或镜头运动；" +
        "3) 画面中是否出现文字；4) 用一句话概括视频内容。控制在 150 字以内。";

    /// <summary>
    /// 多模态识别场景：把 exe 同目录 samples 中的图片/视频作为输入，测模型的首字延迟、
    /// 解码速度与识别成功率（不是文生图/文生视频）。默认不勾选。
    /// </summary>
    public static List<StressScenario> BuildMultimodalScenarios(string sampleDir)
    {
        var list = new List<StressScenario>();
        if (!Directory.Exists(sampleDir)) return list;

        var images = Directory.EnumerateFiles(sampleDir)
            .Where(f => MultimodalPayload.KindOf(f) == "image")
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        var videos = Directory.EnumerateFiles(sampleDir)
            .Where(f => MultimodalPayload.KindOf(f) == "video")
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();

        if (images.Count > 0)
            list.Add(new StressScenario
            {
                Key = "mm_image", Name = Loc.F("L8 图片识别 · {0} 张", "L8 Image Recognition · {0} image(s)", images.Count), Group = "多模态识别",
                Kind = ScenarioKind.MultimodalImage, Concurrency = 1, MaxTokens = WorkloadSpecs.MultimodalOutput,
                Prompt = ImageRecognitionPrompt, MediaFiles = images,
                Description = Loc.T("逐张发送内置图片，要求模型描述内容、识别文字与图表，测视觉编码后的首字延迟与输出速度；默认不勾选。", "Sends built-in images one by one, asking the model to describe content and recognize text and charts; measures TTFA latency after visual encoding and output speed. Unchecked by default."),
            });
        if (videos.Count > 0)
            list.Add(new StressScenario
            {
                Key = "mm_video", Name = Loc.F("L8 视频识别 · {0} 段", "L8 Video Recognition · {0} clip(s)", videos.Count), Group = "多模态识别",
                Kind = ScenarioKind.MultimodalVideo, Concurrency = 1, MaxTokens = WorkloadSpecs.MultimodalOutput,
                Prompt = VideoRecognitionPrompt, MediaFiles = videos,
                Description = Loc.T("逐段发送内置短视频，要求模型描述主体、动作与镜头变化；视频上传与视觉编码较慢，首字延迟会明显高于纯文本；默认不勾选。", "Sends built-in short videos one by one, asking the model to describe subjects, actions, and camera movement; video upload and visual encoding are slower, so TTFA is noticeably higher than for plain text. Unchecked by default."),
            });
        return list;
    }

    /// <summary>场景分组的展示文案；Group 本身保留为稳定键，供逻辑判断（如“并发”）使用。</summary>
    public static string GroupLabel(string group) => group switch
    {
        "并发与容量" => Loc.T("并发与容量", "Concurrency & Capacity"),
        "代表性用例" => Loc.T("代表性用例", "Representative Cases"),
        "容量与 TPM" => Loc.T("容量与 TPM", "Capacity & TPM"),
        "缓存命中" => Loc.T("缓存命中", "Cache Hit"),
        "多模态识别" => Loc.T("多模态识别", "Multimodal Recognition"),
        _ => group,
    };

    public static string GroupLabel(StressScenario scenario) => GroupLabel(scenario.Group);

    /// <summary>场景实际请求数：文本场景 = 并发 × 重复，多模态场景 = 素材数 × 重复。</summary>
    public static int JobCount(StressScenario scenario, int repeat)
    {
        if (scenario.DurationSeconds > 0) return 0; // 定时长场景按时间执行，不按次数
        var times = Math.Max(1, scenario.RepeatOverride > 0 ? scenario.RepeatOverride : repeat);
        if (scenario.Kind is ScenarioKind.Chat or ScenarioKind.Cache)
            return Math.Max(1, scenario.Kind == ScenarioKind.Cache ? 1 : ConcurrencyOf(scenario)) * times;
        return Math.Max(1, scenario.MediaFiles?.Count ?? 0) * times;
    }

    public static int ConcurrencyOf(StressScenario scenario)
        => scenario.ConcurrencyOverride > 0 ? scenario.ConcurrencyOverride : Math.Max(1, scenario.Concurrency);

    public static int MaxTokensOf(StressScenario scenario, int? globalMaxTokens)
        => scenario.MaxTokensOverride > 0 ? scenario.MaxTokensOverride
           : globalMaxTokens is > 0 ? globalMaxTokens.Value
           : scenario.MaxTokens;

    public static List<ChatMessage> BuildMessages(StressScenario scenario)
    {
        if (scenario.Messages is { Count: > 0 })
            return scenario.Messages.Select(m => new ChatMessage { Role = m.Role, Content = m.Content }).ToList();
        var text = scenario.InputTokens > 0
            ? BuildInputPrompt(scenario.InputTokens, scenario.Prompt)
            : (scenario.Prompt ?? TaskGeneral);
        return new List<ChatMessage> { new() { Role = "user", Content = text } };
    }

    /// <summary>缓存专项的请求构造：共享前缀尽量长（默认 2048 token），尾问按模式变化。</summary>
    public static List<ChatMessage> BuildCacheMessages(StressScenario scenario, int index)
    {
        var prefixTokens = scenario.CachePrefixTokens > 0 ? scenario.CachePrefixTokens : WorkloadSpecs.CachePrefixInput;
        var prefix = BuildInputPrompt(prefixTokens, "请把以上材料作为后续问答的固定背景，不要复述。");
        var tail = "请用三句话总结背景材料的核心内容。";
        return scenario.CacheMode switch
        {
            CacheMode.ColdPrefix => new List<ChatMessage>
            {
                new() { Role = "system", Content = prefix + $"\n\n【本次独立编号 {index}-{Guid.NewGuid():N}】" },
                new() { Role = "user", Content = tail },
            },
            CacheMode.SameHistory => new List<ChatMessage>
            {
                new() { Role = "system", Content = prefix },
                new() { Role = "user", Content = "请提炼材料的三个核心要点，每条不超过 20 字。" },
                new() { Role = "assistant", Content = "要点一：材料主题；要点二：关键数据；要点三：结论建议。" },
                new() { Role = "user", Content = $"只展开第 {index % 3 + 1} 个要点，并说明依据（第 {index + 1} 次提问）。" },
            },
            _ => new List<ChatMessage>
            {
                new() { Role = "system", Content = prefix },
                new() { Role = "user", Content = tail },
            },
        };
    }

    public static int ApproxInputTokens(StressScenario scenario)
    {
        if (scenario.Messages is { Count: > 0 })
            return ApiClient.ApproxTokens(scenario.Messages.Sum(m => m.Content.Length));
        if (scenario.InputTokens > 0) return scenario.InputTokens;
        return ApiClient.ApproxTokens((scenario.Prompt ?? TaskGeneral).Length);
    }

    public static async Task<List<StressScenarioResult>> RunSuiteAsync(
        string baseUrl, string apiKey, string model, string proto,
        IReadOnlyList<StressScenario> scenarios, int repeat, int? maxTokens,
        IProgress<StressScenarioResult>? progress, IProgress<StressProgress>? liveProgress,
        CancellationToken ct, bool? reasoningOn = null, ModelCapability? capability = null)
    {
        var output = new List<StressScenarioResult>();
        var timedCount = scenarios.Count(s => s.DurationSeconds > 0);
        var totalJobs = Math.Max(1, scenarios.Sum(s => JobCount(s, repeat)) + timedCount);
        var doneJobs = 0;
        for (var index = 0; index < scenarios.Count; index++)
        {
            var scenario = scenarios[index];
            ct.ThrowIfCancellationRequested();
            var timed = scenario.DurationSeconds > 0;
            if (timed)
                liveProgress?.Report(new StressProgress(-1, -1, scenario.Name, index + 1, scenarios.Count));
            void ReportOne()
            {
                if (timed) return; // 定时长场景在完成时整体推进一格
                var done = Interlocked.Increment(ref doneJobs);
                liveProgress?.Report(new StressProgress(done, totalJobs,
                    scenario.Name, index + 1, scenarios.Count));
            }
            var result = await RunScenarioAsync(baseUrl, apiKey, model, proto, scenario, repeat,
                maxTokens, ct, ReportOne, reasoningOn, capability);
            output.Add(result);
            progress?.Report(result);
            if (timed)
            {
                var done = Interlocked.Increment(ref doneJobs);
                liveProgress?.Report(new StressProgress(done, totalJobs,
                    scenario.Name, index + 1, scenarios.Count));
            }
        }
        return output;
    }

    public static async Task<StressScenarioResult> RunScenarioAsync(
        string baseUrl, string apiKey, string model, string proto, StressScenario scenario,
        int repeat, int? maxTokens, CancellationToken ct, Action? requestDone = null,
        bool? reasoningOn = null, ModelCapability? capability = null)
    {
        var jobs = JobCount(scenario, repeat);
        var concurrency = scenario.Kind == ScenarioKind.Cache ? 1 : ConcurrencyOf(scenario);
        var budget = MaxTokensOf(scenario, maxTokens);
        var results = new List<StreamResult>();
        var gate = new SemaphoreSlim(Math.Max(1, concurrency));
        var sw = Stopwatch.StartNew();

        // 缓存专项：串行 + 间隔 >1s，确保服务端缓存能生效且不被批处理掩盖
        if (scenario.Kind == ScenarioKind.Cache)
        {
            for (var i = 0; i < Math.Max(1, jobs); i++)
            {
                ct.ThrowIfCancellationRequested();
                var messages = BuildCacheMessages(scenario, i);
                StreamResult result;
                try
                {
                    result = await ApiClient.StreamOnceAsync(baseUrl, apiKey, model, proto,
                        prompt: null, system: "", maxTokens: budget, timeout: 180,
                        messages: messages, ct: ct, reasoningOn: reasoningOn, capability: capability);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    result = new StreamResult { Model = model, Error = ex.Message };
                }
                results.Add(result);
                requestDone?.Invoke();
                if (i < jobs - 1)
                    await Task.Delay(scenario.CacheSpacingMs > 0 ? scenario.CacheSpacingMs : 1100, ct);
            }
            sw.Stop();
            return SummarizeScenario(scenario, results, sw.Elapsed.TotalSeconds, budget);
        }

        // 定时长容量压测：并发工人一直打到时间到为止
        if (scenario.DurationSeconds > 0)
        {
            var deadline = sw.Elapsed + TimeSpan.FromSeconds(scenario.DurationSeconds);
            async Task Worker()
            {
                while (!ct.IsCancellationRequested && sw.Elapsed < deadline)
                {
                    try
                    {
                        var result = await ApiClient.StreamOnceAsync(baseUrl, apiKey, model, proto,
                            prompt: null, system: "", maxTokens: budget, timeout: 180,
                            messages: BuildMessages(scenario), ct: ct, reasoningOn: reasoningOn,
                            capability: capability);
                        result.CompletedAt = sw.Elapsed.TotalSeconds;
                        lock (results) results.Add(result);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        lock (results) results.Add(new StreamResult { Model = model, Error = ex.Message });
                    }
                    requestDone?.Invoke();
                }
            }
            var workers = Enumerable.Range(0, concurrency).Select(_ => Task.Run(Worker, ct)).ToArray();
            try { await Task.WhenAll(workers); }
            catch (OperationCanceledException) { }
            sw.Stop();
            return SummarizeScenario(scenario, results, sw.Elapsed.TotalSeconds, budget);
        }

        if (scenario.Kind != ScenarioKind.Chat)
        {
            var files = scenario.MediaFiles ?? new List<string>();
            var tasks = Enumerable.Range(0, jobs).Select(async i =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    var path = files[i % Math.Max(1, files.Count)];
                    var messages = MultimodalPayload.BuildMessages(
                        scenario.Prompt ?? ImageRecognitionPrompt, path, proto);
                    var result = await ApiClient.StreamChatAsync(baseUrl, apiKey, model, proto,
                        messages.Messages, messages.System, budget, 300, ct,
                        reasoningOn);
                    result.Model = model;
                    result.Preview = string.IsNullOrWhiteSpace(result.Preview)
                        ? Path.GetFileName(path)
                        : $"{Path.GetFileName(path)} · {result.Preview}";
                    lock (results) results.Add(result);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    lock (results) results.Add(new StreamResult { Model = model, Error = ex.Message });
                }
                finally
                {
                    gate.Release();
                    requestDone?.Invoke();
                }
            });
            try { await Task.WhenAll(tasks); }
            catch (OperationCanceledException) { }
            sw.Stop();
            return SummarizeScenario(scenario, results, sw.Elapsed.TotalSeconds, budget);
        }

        var chatMessages = BuildMessages(scenario);
        var chatTasks = Enumerable.Range(0, jobs).Select(async _ =>
        {
            await gate.WaitAsync(ct);
            try
            {
                var result = await ApiClient.StreamOnceAsync(baseUrl, apiKey, model, proto,
                    prompt: null, system: "", maxTokens: budget,
                    timeout: 180, messages: chatMessages, ct: ct, reasoningOn: reasoningOn,
                    capability: capability);
                lock (results) results.Add(result);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lock (results) results.Add(new StreamResult { Model = model, Error = ex.Message });
            }
            finally
            {
                gate.Release();
                requestDone?.Invoke();
            }
        });
        try { await Task.WhenAll(chatTasks); }
        catch (OperationCanceledException) { }
        sw.Stop();
        return SummarizeScenario(scenario, results, sw.Elapsed.TotalSeconds, budget);
    }

    public static StressScenarioResult SummarizeScenario(StressScenario scenario,
        List<StreamResult> results, double wallTime, int maxTokens)
    {
        var ok = results.Where(r => r.Ok).ToList();
        var failed = results.Where(r => !r.Ok).ToList();
        var output = new StressScenarioResult
        {
            Scenario = scenario,
            Results = results,
            Total = results.Count,
            Success = ok.Count,
            Failed = failed.Count,
            ErrorRate = results.Count > 0 ? failed.Count * 100.0 / results.Count : 0,
            Duration = wallTime,
            AvgLatency = ok.Count > 0 ? ok.Average(r => r.Elapsed ?? 0) : null,
            P95 = ok.Count > 0 ? ApiClient.Percentile(ok.Select(r => r.Elapsed ?? 0), 0.95) : null,
            TtftP50 = ok.Count > 0 ? ApiClient.Percentile(ok.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value), 0.5) : null,
            TtftP99 = ok.Count > 0 ? ApiClient.Percentile(ok.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value), 0.99) : null,
            DecodeTps = ok.Count > 0
                ? ok.Sum(r => r.Tokens ?? 0) / Math.Max(wallTime, 0.001)
                : null,
        };
        if (double.IsNaN(output.TtftP50 ?? 0)) output.TtftP50 = null;
        if (double.IsNaN(output.TtftP99 ?? 0)) output.TtftP99 = null;

        output.InputTokens = ok.Sum(r => (long)(r.PromptTokens ?? 0));
        output.OutputTokens = ok.Sum(r => (long)(r.CompletionTokens ?? r.Tokens ?? 0));
        output.UsageSamples = ok.Count(r => r.PromptTokens.HasValue);
        if (scenario.DurationSeconds > 0 && wallTime > 0)
        {
            var timed = results.Where(r => r.CompletedAt.HasValue).Select(r => new TimedSample(
                r.CompletedAt!.Value,
                (long)(r.PromptTokens ?? 0) + (long)(r.CompletionTokens ?? r.Tokens ?? 0),
                (long)(r.CompletionTokens ?? r.Tokens ?? 0))).ToList();
            var window = Math.Min(60.0, wallTime);
            output.PeakRpm = PeakPerMinute(timed, window, _ => 1);
            output.PeakTpm = output.UsageSamples > 0 ? PeakPerMinute(timed, window, s => s.Tokens) : null;
            output.PeakOutputTpm = output.UsageSamples > 0 ? PeakPerMinute(timed, window, s => s.Output) : null;
        }

        var promptSum = ok.Sum(r => r.PromptTokens ?? 0);
        output.CacheUsageReported = scenario.Kind == ScenarioKind.Cache && ok.Any(r => r.CachedTokens.HasValue);
        if (scenario.Kind == ScenarioKind.Cache && promptSum > 0)
        {
            if (output.CacheUsageReported)
                output.CacheHitRate = ok.Sum(r => r.CachedTokens ?? 0) * 100.0 / promptSum;
            var prefix = scenario.CachePrefixTokens > 0 ? scenario.CachePrefixTokens : WorkloadSpecs.CachePrefixInput;
            var avgPrompt = promptSum / (double)Math.Max(1, ok.Count(r => r.PromptTokens is > 0));
            if (avgPrompt > 0)
                output.CacheTheoretical = Math.Min(100, prefix * 100.0 / avgPrompt);
        }
        if (scenario.DurationSeconds > 0 && wallTime > 0)
            output.TokensPerMinute = (promptSum + ok.Sum(r => r.CompletionTokens ?? r.Tokens ?? 0)) * 60.0 / wallTime;

        foreach (var r in results)
        {
            var key = r.StatusCode is not null ? $"HTTP {r.StatusCode}" : r.Error is not null ? Loc.T("网络/协议错误", "Network/protocol error") : "HTTP 200";
            output.HttpCounts[key] = output.HttpCounts.GetValueOrDefault(key) + 1;
        }
        foreach (var r in failed)
        {
            var kind = ApiClient.ClassifyError(r.Error);
            output.ErrorKinds[kind] = output.ErrorKinds.GetValueOrDefault(kind) + 1;
        }
        return output;
    }

    /// <summary>缓存场景判定：D1/D2 应达到理论值−2 个百分点，D3 冷前缀应≈0。</summary>
    public static string CacheVerdict(StressScenarioResult r)
    {
        if (r.CacheHitRate is not double actual) return Loc.T("无数据（未返回 usage）", "No data (usage not returned)");
        if (!r.CacheUsageReported) return Loc.T("无数据（未返回 cached_tokens）", "No data (cached_tokens not returned)");
        if (r.Scenario.CacheMode == CacheMode.ColdPrefix)
            return actual < 5 ? Loc.T("对照组正常（≈0）", "Control group OK (≈0)") : Loc.T("异常：冷前缀也命中", "Anomaly: cold prefix also hit");
        if (r.CacheTheoretical is not double theory) return Loc.T("无理论值", "No theoretical value");
        return actual - theory <= -2 ? Loc.T("未达标（低于理论 2 个百分点）", "Below target (2 percentage points under theoretical)") : Loc.T("达标", "Meets target");
    }

    public static StressSummary Summarize(IEnumerable<StressScenarioResult> results)
    {
        var list = results.ToList();
        var all = list.SelectMany(r => r.Results).ToList();
        // 只有“按次数”的文本场景进入分位；B 组容量场景和缓存场景单独统计，避免污染 P50-P99
        var chatScenarios = list.Where(r => r.Scenario.Kind == ScenarioKind.Chat && r.Scenario.DurationSeconds == 0).ToList();
        var chat = chatScenarios.SelectMany(r => r.Results).ToList();
        var mm = list.Where(r => r.Scenario.Kind is ScenarioKind.MultimodalImage or ScenarioKind.MultimodalVideo)
            .SelectMany(r => r.Results).ToList();
        // 性能分位数只取“按次数”的文本请求；多模态、缓存、容量场景一律不混入（各自单列）。
        var perf = chat;
        var ok = perf.Where(r => r.Ok).ToList();
        var failed = all.Where(r => !r.Ok).ToList();
        var summary = new StressSummary
        {
            Total = all.Count,
            Success = all.Count(r => r.Ok),
            Failed = all.Count(r => !r.Ok),
            ErrorRate = all.Count > 0 ? all.Count(r => !r.Ok) * 100.0 / all.Count : 0,
            LatencyP50 = QuantileNullable(ok.Select(r => r.Elapsed), 0.5),
            LatencyP75 = QuantileNullable(ok.Select(r => r.Elapsed), 0.75),
            LatencyP90 = QuantileNullable(ok.Select(r => r.Elapsed), 0.90),
            LatencyP95 = QuantileNullable(ok.Select(r => r.Elapsed), 0.95),
            LatencyP99 = QuantileNullable(ok.Select(r => r.Elapsed), 0.99),
            LatencyP999 = QuantileNullable(ok.Select(r => r.Elapsed), 0.999),
            TtftP50 = QuantileNullable(ok.Select(r => r.Ttft), 0.5),
            TtftP75 = QuantileNullable(ok.Select(r => r.Ttft), 0.75),
            TtftP90 = QuantileNullable(ok.Select(r => r.Ttft), 0.90),
            TtftP99 = QuantileNullable(ok.Select(r => r.Ttft), 0.99),
            TtfaP50 = QuantileNullable(ok.Select(r => r.Ttfa), 0.5),
            TtfaP75 = QuantileNullable(ok.Select(r => r.Ttfa), 0.75),
            TtfaP90 = QuantileNullable(ok.Select(r => r.Ttfa), 0.90),
            TtfaP99 = QuantileNullable(ok.Select(r => r.Ttfa), 0.99),
            TpotP50 = QuantileNullable(ok.Select(r => r.Tpot), 0.5),
            TpotP95 = QuantileNullable(ok.Select(r => r.Tpot), 0.95),
            TpotP99 = QuantileNullable(ok.Select(r => r.Tpot), 0.99),
            ItlMaxP99 = QuantileNullable(ok.Select(r => r.ItlMax), 0.99),
            OutputTps = QuantileNullable(ok.Select(r => r.TpsDecode), 0.5),
            PrefillTokens = ok.Sum(r => r.PromptTokens ?? 0),
            DecodeTokens = ok.Sum(r => r.CompletionTokens ?? r.Tokens ?? 0),
            ReasoningTokens = ok.Sum(r => r.ReasoningTokens ?? 0),
            CachedTokens = ok.Sum(r => r.CachedTokens ?? 0),
            ReasoningOnly = ok.Count(r => string.IsNullOrWhiteSpace(r.Output) && r.ReasoningChars > 0),
            Truncated = ok.Count(r => r.Truncated),
            Duration = list.Sum(r => r.Duration),
            TextDuration = chatScenarios.Sum(r => r.Duration),
        };
        // 缓存命中率只从缓存专项统计；普通场景的 cached=0 不能当成“缓存命中率 0%”。
        // 上游完全不返回 cached_tokens 时保持 null，报告显示「未采集」而不是误判未达标。
        var cacheOk = list.Where(r => r.Scenario.Kind == ScenarioKind.Cache)
            .SelectMany(r => r.Results).Where(r => r.Ok).ToList();
        summary.PrefillTokens = cacheOk.Sum(r => r.PromptTokens ?? 0);
        summary.CachedTokens = cacheOk.Sum(r => r.CachedTokens ?? 0);
        summary.CacheHitRate = cacheOk.Count > 0 && cacheOk.Any(r => r.CachedTokens.HasValue)
                               && summary.PrefillTokens > 0
            ? summary.CachedTokens * 100.0 / summary.PrefillTokens
            : null;
        // 接口成功率按 HTTP 口径：2xx 成功，5xx / 超时 / 连接失败算失败（空 200 仍算接口成功）
        summary.HttpSuccess = all.Count(r => r.StatusCode is >= 200 and < 300);
        summary.HttpFailed = all.Count - summary.HttpSuccess;
        summary.ApiErrorRate = all.Count > 0 ? summary.HttpFailed * 100.0 / all.Count : 0;

        // 文本与多模态识别分开统计，便于分别对照成功率要求
        static double ApiError(List<StreamResult> items) => items.Count == 0 ? 0
            : items.Count(r => r.StatusCode is not (>= 200 and < 300)) * 100.0 / items.Count;
        summary.ChatTotal = chat.Count;
        summary.ChatSuccess = chat.Count(r => r.Ok);
        summary.ChatErrorRate = chat.Count > 0 ? (chat.Count - summary.ChatSuccess) * 100.0 / chat.Count : 0;
        summary.ChatApiErrorRate = ApiError(chat);
        summary.MmTotal = mm.Count;
        summary.MmSuccess = mm.Count(r => r.Ok);
        summary.MmApiErrorRate = ApiError(mm);
        summary.MmErrorRate = mm.Count > 0 ? (mm.Count - summary.MmSuccess) * 100.0 / mm.Count : 0;

        var mmOk = mm.Where(r => r.Ok).ToList();
        summary.MmTtftP50 = QuantileNullable(mmOk.Select(r => r.Ttft), 0.5);
        summary.MmTtftP75 = QuantileNullable(mmOk.Select(r => r.Ttft), 0.75);
        summary.MmTtftP90 = QuantileNullable(mmOk.Select(r => r.Ttft), 0.90);
        summary.MmTtftP99 = QuantileNullable(mmOk.Select(r => r.Ttft), 0.99);
        summary.MmTtfaP50 = QuantileNullable(mmOk.Select(r => r.Ttfa), 0.5);
        summary.MmTtfaP99 = QuantileNullable(mmOk.Select(r => r.Ttfa), 0.99);
        summary.MmTpotP50 = QuantileNullable(mmOk.Select(r => r.Tpot), 0.5);
        summary.MmTpotP99 = QuantileNullable(mmOk.Select(r => r.Tpot), 0.99);
        summary.MmItlMaxP99 = QuantileNullable(mmOk.Select(r => r.ItlMax), 0.99);
        summary.MmOutputTps = QuantileNullable(mmOk.Select(r => r.TpsDecode), 0.5);
        summary.MmLatencyP50 = QuantileNullable(mmOk.Select(r => r.Elapsed), 0.5);
        summary.MmLatencyP95 = QuantileNullable(mmOk.Select(r => r.Elapsed), 0.95);
        summary.MmLatencyP99 = QuantileNullable(mmOk.Select(r => r.Elapsed), 0.99);
        summary.MmPrefillTokens = mmOk.Sum(r => r.PromptTokens ?? 0);
        summary.MmDecodeTokens = mmOk.Sum(r => r.CompletionTokens ?? r.Tokens ?? 0);
        summary.MmReasoningTokens = mmOk.Sum(r => r.ReasoningTokens ?? 0);
        summary.MmTruncated = mmOk.Count(r => r.Truncated);
        if (summary.MmPrefillTokens > 0)
            summary.MmCacheHitRate = mmOk.Sum(r => r.CachedTokens ?? 0) * 100.0 / summary.MmPrefillTokens;
        summary.HttpCounts = all
            .GroupBy(r => r.StatusCode is not null ? $"HTTP {r.StatusCode}" : r.Error is not null ? Loc.T("网络/协议错误", "Network/protocol error") : "HTTP 200")
            .ToDictionary(g => g.Key, g => g.Count());
        summary.ErrorKinds = failed
            .GroupBy(r => ApiClient.ClassifyError(r.Error))
            .ToDictionary(g => g.Key, g => g.Count());

        // 按轮次拆文本指标：多轮样本合并后出总分位，同时保留轮间对照，避免单轮抖动被平均掉
        summary.Rounds = list
            .Where(r => r.Scenario.Kind == ScenarioKind.Chat && r.Scenario.DurationSeconds == 0)
            .GroupBy(r => Math.Max(1, r.Round))
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var items = g.SelectMany(r => r.Results).ToList();
                var okRound = items.Where(r => r.Ok).ToList();
                return new RoundSummary
                {
                    Round = g.Key,
                    TextTotal = items.Count,
                    TextSuccess = okRound.Count,
                    TtftP50 = QuantileNullable(okRound.Select(r => r.Ttft), 0.5),
                    TtftP75 = QuantileNullable(okRound.Select(r => r.Ttft), 0.75),
                    TtftP90 = QuantileNullable(okRound.Select(r => r.Ttft), 0.90),
                    TtftP99 = QuantileNullable(okRound.Select(r => r.Ttft), 0.99),
                    TpotP50 = QuantileNullable(okRound.Select(r => r.Tpot), 0.5),
                    TpotP99 = QuantileNullable(okRound.Select(r => r.Tpot), 0.99),
                    ItlMaxP99 = QuantileNullable(okRound.Select(r => r.ItlMax), 0.99),
                    OutputTps = QuantileNullable(okRound.Select(r => r.TpsDecode), 0.5),
                };
            })
            .ToList();
        return summary;
    }

    private static double? QuantileNullable(IEnumerable<double?> values, double q)
    {
        var list = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return list.Count == 0 ? null : ApiClient.Percentile(list, q);
    }

    /// <summary>
    /// 按模型档位的同类 SLO 评分（越低越好的指标用 150×SLO/实测，越高越好的用 150×实测/SLO）。
    /// 不再把所有模型与单一绝对基线比较。
    /// </summary>
    public static (List<PerfRow> Rows, string Overall) Evaluate(StressSummary summary, ModelTier tier,
        OfficialProfile? official = null)
    {
        var slo = Slo[tier];
        var rows = new List<PerfRow>();

        void AddLower(string item, double? value, double target, string unit)
        {
            if (value is null)
            {
                rows.Add(new PerfRow { Item = item, Value = null, Standard = target, Score = 0, Grade = "—", Note = Loc.T("无有效数据（不计入评级）", "No valid data (not graded)") });
                return;
            }
            var score = target <= 0
                ? (value <= 0 ? 150 : 0)
                : (int)Math.Round(150 * target / Math.Max(0.0001, value.Value));
            score = Math.Clamp(score, 0, 150);
            var grade = score >= 120 ? "绿" : score >= 80 ? "黄" : "红";
            var delta = target > 0 ? (value.Value - target) / target * 100 : 0;
            var note = value.Value <= target
                ? Loc.F("达到同类 SLO（≤ {0:0.##}{1}）", "Meets peer SLO (≤ {0:0.##}{1})", target, unit)
                : Loc.F("高于同类 SLO {0:0.#}%（≤ {1:0.##}{2}）", "{0:0.#}% above peer SLO (≤ {1:0.##}{2})", delta, target, unit);
            rows.Add(new PerfRow { Item = item, Value = value, Standard = target, Score = score, Grade = grade, Note = note });
        }

        void AddLowerGated(string item, double? value, double target, string unit, int minSamples)
        {
            var samples = summary.ChatTotal > 0 ? summary.ChatSuccess : summary.Success;
            if (value is not null && samples < minSamples)
            {
                rows.Add(new PerfRow
                {
                    Item = item, Value = null, Standard = target, Score = 0, Grade = "—",
                    Note = Loc.F("样本 {0} < {1}，分位数不稳定，不判级", "Samples {0} < {1}; percentile unstable, not graded", samples, minSamples),
                });
                return;
            }
            AddLower(item, value, target, unit);
        }

        void AddHigher(string item, double? value, double target, string unit)
        {
            if (value is null)
            {
                rows.Add(new PerfRow { Item = item, Value = null, Standard = target, Score = 0, Grade = "—", Note = Loc.T("无有效数据（不计入评级）", "No valid data (not graded)") });
                return;
            }
            var score = target <= 0 ? 150 : (int)Math.Round(150 * value.Value / Math.Max(0.0001, target));
            score = Math.Clamp(score, 0, 150);
            var grade = score >= 120 ? "绿" : score >= 80 ? "黄" : "红";
            var delta = target > 0 ? (value.Value - target) / target * 100 : 0;
            var note = value.Value >= target
                ? Loc.F("达到同类 SLO（≥ {0:0.##}{1}）", "Meets peer SLO (≥ {0:0.##}{1})", target, unit)
                : Loc.F("低于同类 SLO {0:0.#}%（≥ {1:0.##}{2}）", "{0:0.#}% below peer SLO (≥ {1:0.##}{2})", Math.Abs(delta), target, unit);
            rows.Add(new PerfRow { Item = item, Value = value, Standard = target, Score = score, Grade = grade, Note = note });
        }

        // 验收口径：首字 = TTFT（含思考 token），与甲方定义一致
        var acceptance = tier == ModelTier.Acceptance;
        AddLower(acceptance
                ? Loc.T("接口错误率（文本）", "API error rate (text)")
                : Loc.T("错误率", "Error rate"),
            acceptance ? (summary.ChatTotal > 0 ? summary.ChatApiErrorRate : summary.ApiErrorRate)
                       : (summary.ChatTotal > 0 ? summary.ChatErrorRate : summary.ErrorRate),
            slo.ErrorRate, "%");
        if (acceptance && summary.MmTotal > 0)
            AddLower(Loc.T("多模态识别错误率", "Multimodal recognition error rate"), summary.MmErrorRate, slo.ErrorRate, "%");
        AddLower(acceptance ? Loc.T("首字 P50", "TTFA P50") : Loc.T("首 Token P50", "TTFT P50"), summary.TtftP50, slo.TtftP50, " ms");
        if (slo.TtftP75 is double p75) AddLowerGated(acceptance ? Loc.T("首字 P75", "TTFA P75") : Loc.T("首 Token P75", "TTFT P75"), summary.TtftP75, p75, " ms", 10);
        if (slo.TtftP90 is double p90) AddLowerGated(acceptance ? Loc.T("首字 P90", "TTFA P90") : Loc.T("首 Token P90", "TTFT P90"), summary.TtftP90, p90, " ms", 20);
        AddLowerGated(acceptance ? Loc.T("首字 P99", "TTFA P99") : Loc.T("首 Token P99", "TTFT P99"), summary.TtftP99, slo.TtftP99, " ms", 100);
        AddLower(Loc.T("每 Token 间隔 P50", "TPOT P50"), summary.TpotP50, slo.TpotP50, " ms");
        if (slo.TpotP99 is double tpot99) AddLowerGated(Loc.T("每 Token 间隔 P99", "TPOT P99"), summary.TpotP99, tpot99, " ms", 100);
        if (slo.ItlMaxP99 is double itl99) AddLowerGated(Loc.T("包间延迟 P99", "Inter-Chunk Latency P99"), summary.ItlMaxP99, itl99, " ms", 100);
        AddHigher(Loc.T("解码速度", "Decoding speed"), summary.OutputTps, slo.OutputTps, " tok/s");
        if (slo.CacheHitMin is double cacheMin) AddHigher(Loc.T("缓存命中率", "Cache Hit Rate"), summary.CacheHitRate, cacheMin, "%");

        // 官方公布过解码速度的模型，额外给一行“对标官方”的实测/官方比值
        if (official?.DecodeTps is double officialTps && officialTps > 0)
            AddHigher(Loc.F("官方解码速度对标（{0}）", "Official decoding speed benchmark ({0})", official.DisplayName), summary.OutputTps, officialTps, " tok/s");

        var red = rows.Count(r => r.Grade == "红");
        var yellow = rows.Count(r => r.Grade == "黄");
        var judged = rows.Count(r => r.Grade is "红" or "黄" or "绿");
        var overall = judged == 0 ? "无数据" : red > 0 ? "未通过" : yellow > 0 ? "预警" : "通过";
        return (rows, overall);
    }

    /// <summary>评级逻辑键（绿 / 黄 / 红）的展示文案；键本身保留给逻辑比较。</summary>
    public static string GradeLabel(string grade) => grade switch
    {
        "绿" => Loc.T("绿", "Green"),
        "黄" => Loc.T("黄", "Yellow"),
        "红" => Loc.T("红", "Red"),
        _ => grade,
    };

    /// <summary>总体结论逻辑键（通过 / 预警 / 未通过 / 无数据）的展示文案；键本身保留给逻辑比较。</summary>
    public static string OverallLabel(string overall) => overall switch
    {
        "通过" => Loc.T("通过", "Pass"),
        "预警" => Loc.T("预警", "Warning"),
        "未通过" => Loc.T("未通过", "Fail"),
        "无数据" => Loc.T("无数据", "No data"),
        _ => overall,
    };

    /// <summary>把一次压测结果存为历史基线。</summary>
    public static PerfBaseline Capture(StressSummary summary) => new()
    {
        TtftP50 = summary.TtftP50,
        TtftP99 = summary.TtftP99,
        TpotP50 = summary.TpotP50,
        OutputTps = summary.OutputTps,
        ErrorRate = summary.ErrorRate,
        At = DateTime.Now,
    };

    /// <summary>自基线的键：端点（主机 + 路径）+ 模型，区分不同网关的同名模型。</summary>
    public static string BaselineKey(string baseUrl, string model, bool? reasoningOn = null)
    {
        var normalized = ApiClient.NormalizeBase(baseUrl);
        var endpoint = Uri.TryCreate(normalized, UriKind.Absolute, out var uri)
            ? $"{uri.Host}{uri.AbsolutePath.TrimEnd('/')}"
            : normalized;
        var key = $"{endpoint.ToLowerInvariant()}|{(model ?? "").Trim().ToLowerInvariant()}";
        key = reasoningOn is null ? key : $"{key}|reasoning={(reasoningOn.Value ? "on" : "off")}";
        // 负载规格变化后，旧基线（无版本后缀）不再参与回归判断
        return $"{key}|spec={WorkloadSpecs.SpecVersion}";
    }
}
