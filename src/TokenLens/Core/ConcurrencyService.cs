using System.Diagnostics;

namespace MultimodalTool.Core;

public enum LoadMode
{
    /// <summary>固定并发（闭环）：N 路同时起跑，固定请求数。</summary>
    Fixed,
    /// <summary>固定请求速率（开环）：按泊松到达发请求，可限制最大在途。</summary>
    Rate,
    /// <summary>自动阶梯：1、2、4…逐级加压，遇到饱和/限流自动停止。</summary>
    Ladder,
    /// <summary>突发/爬升：从 0 线性爬升到目标速率后保持，适合观察冷启动与持续满压。</summary>
    Burst,
    /// <summary>混合负载：按权重在多个请求类别（不同提示词/系统提示/输出上限）间随机投放。</summary>
    Mixed,
    /// <summary>定时持续：固定并发持续指定时长（吸收持续容量压测，不看固定请求数）。</summary>
    Duration,
}

/// <summary>混合负载中的一个请求类别：权重越大被选中的概率越高。</summary>
/// <summary>分桶爬坡的停止策略。</summary>
public enum StopPolicy
{
    /// <summary>关闭自动停止，跑满阶梯。</summary>
    Off,
    /// <summary>出现第一个 429/错误即停止。</summary>
    FirstError,
    /// <summary>记录首错，但错误率达到 1% 或成功率跌破 99% 才停止。</summary>
    Sustained,
}

public sealed record LoadClass(string Name, double Weight, string Prompt, string System, int MaxTokens);

public sealed record LoadOptions
{
    public LoadMode Mode { get; init; } = LoadMode.Fixed;
    /// <summary>固定并发 / 阶梯的并发数；开环模式下为最大在途上限。</summary>
    public int Concurrency { get; init; } = 16;
    public int Rounds { get; init; } = 1;
    public double Rate { get; init; } = 5;
    public int TotalRequests { get; init; } = 64;
    /// <summary>每条请求加随机 nonce，避免前缀缓存把时延测低；有 SharedPrefix 时 nonce 放在尾部而非前缀。</summary>
    public bool RandomizePrompt { get; init; } = true;
    /// <summary>单请求超时秒数；长上下文档位可放宽。</summary>
    public int TimeoutSeconds { get; init; } = 180;
    /// <summary>有效吞吐的 SLO：TTFT 不超过该值且请求成功。</summary>
    public int TtftSloMs { get; init; } = 2000;
    /// <summary>突发模式的线性爬升时长（秒），默认 10。</summary>
    public double BurstRampSeconds { get; init; } = 10;
    /// <summary>突发模式达到目标速率后的保持时长（秒），默认 60。</summary>
    public double BurstHoldSeconds { get; init; } = 60;
    /// <summary>突发模式目标速率（req/s）；≤0 时沿用 <see cref="Rate"/>。</summary>
    public double BurstTargetRate { get; init; }
    /// <summary>混合负载的请求类别；为 null 或空时使用内置 50% 短对话 / 50% 标准负载。</summary>
    public IReadOnlyList<LoadClass>? MixClasses { get; init; }
    /// <summary>开跑前用固定前缀预热几次，主要用于热缓存模式。</summary>
    public int WarmupRequests { get; init; }
    /// <summary>Anthropic 协议下是否在最后一个消息块上加 cache_control（热缓存模式）。</summary>
    public bool CacheControl { get; init; }
    /// <summary>
    /// 热缓存模式的稳定共享前缀：所有请求以它开头（可命中前缀缓存），
    /// 每条请求的 prompt 参数作为变化尾部接在后面，随机 nonce 也放在尾部。
    /// 为 null/空时保持原有的整条 prompt 行为。
    /// </summary>
    public string? SharedPrefix { get; init; }
    /// <summary>阶梯模式是否在成功率/限流/TTFT 恶化时自动停止；关闭后强制跑满所选阶梯。</summary>
    public bool AutoStop { get; init; } = true;
    /// <summary>分桶爬坡的停止策略。</summary>
    public StopPolicy StopPolicy { get; init; } = StopPolicy.Sustained;
    /// <summary>爬坡倍率；>1 时按倍率递增，而不是 1→2→4。</summary>
    public double RampFactor { get; init; } = 1.5;
    /// <summary>爬坡起始并发。</summary>
    public int StartConcurrency { get; init; } = 1;
    /// <summary>定时持续模式的总时长（秒）。</summary>
    public double DurationSeconds { get; init; } = 600;
    /// <summary>阶梯模式遇到小样本偶发 429 时，短暂等待后复测同一档一次再决定是否停止。</summary>
    public bool ConfirmSporadicThrottle { get; init; }
    /// <summary>偶发限流确认复测前的冷却毫秒数。</summary>
    public int ConfirmRetryDelayMs { get; init; } = 3000;
}

public sealed record LevelResult
{
    public string Model { get; init; } = "";
    public string Mode { get; init; } = "";
    public int Concurrency { get; init; }
    public int Rounds { get; init; }
    public double? Rate { get; init; }
    public int Planned { get; init; }
    public int Success { get; init; }
    public int Failed { get; init; }
    public int Throttled { get; init; }
    public double WallMs { get; init; }
    public double Qps { get; init; }
    public double OutputTps { get; init; }
    public long OutputTokens { get; init; }
    public long InputTokens { get; init; }
    /// <summary>命中提示缓存的输入 token 数（供应商返回时）。</summary>
    public long CachedTokens { get; init; }
    /// <summary>成功请求的输出长度分位数（token）；样本不足时对应项为 null。</summary>
    public double? OutputLenP50 { get; init; }
    public double? OutputLenP90 { get; init; }
    public double? OutputLenP99 { get; init; }
    public double? OutputLenMax { get; init; }
    /// <summary>NVIDIA GenAI-Perf 风格的严格分位数指标。</summary>
    public StrictMetrics? Strict { get; init; }
    /// <summary>返回了缓存读取用量的成功请求数；用于区分“供应商报 0 命中”与“未返回缓存字段”。</summary>
    public int CacheUsageSamples { get; init; }
    /// <summary>缓存命中率近似值：cached ÷ max(input, cached)；供应商返回 0 命中时记 0，未返回字段为 null。</summary>
    public double? CacheHitRate => CachedTokens > 0 || CacheUsageSamples > 0
        ? 100.0 * CachedTokens / Math.Max(InputTokens, Math.Max(CachedTokens, 1))
        : null;
    /// <summary>返回了 prompt_tokens 的成功请求数；为 0 时 TPM 不可用。</summary>
    public int UsageSamples { get; init; }
    /// <summary>60 秒滑动窗口峰值（不足 60 秒按实际窗口折算为每分钟）。</summary>
    public double PeakRpm { get; init; }
    public double PeakTpm { get; init; }
    public double PeakOutputTpm { get; init; }
    public double? TtftP50 { get; init; }
    public double? TtftP90 { get; init; }
    public double? TtftP95 { get; init; }
    public double? TtftP99 { get; init; }
    public double AvgInputTokens => Success > 0 ? InputTokens / (double)Success : 0;
    public double AvgOutputTokens => Success > 0 ? OutputTokens / (double)Success : 0;
    public double? TpotP50 { get; init; }
    public double? TpsP50 { get; init; }
    /// <summary>单流 TPS 的 P95；成功 TPS 样本不足 20 时置 null。</summary>
    public double? TpsP95 { get; init; }
    /// <summary>单流 TPS 的 P99；成功 TPS 样本不足 100 时置 null。</summary>
    public double? TpsP99 { get; init; }
    /// <summary>平均同时在线的请求数 = Σ 单请求耗时 ÷ 墙钟时间。</summary>
    public double AvgInflight { get; init; }
    /// <summary>Σ 单请求耗时（秒），即并发占用的累计面积。</summary>
    public double StreamSeconds { get; init; }
    /// <summary>单请求耗时（毫秒）P50；始终可算（无样本时 null）。</summary>
    public double? DurationP50 { get; init; }
    /// <summary>单请求耗时（毫秒）P90；样本不足 20 时置 null。</summary>
    public double? DurationP90 { get; init; }
    /// <summary>单请求耗时（毫秒）P99；样本不足 100 时置 null。</summary>
    public double? DurationP99 { get; init; }
    public int TtftSloMs { get; init; }
    public int GoodCount { get; init; }
    public double GoodQps { get; init; }
    /// <summary>参与 TTFT 分位数计算的成功样本数；样本不足时不展示 P95/P99。</summary>
    public int Samples { get; init; }
    /// <summary>限流/拒绝响应的状态码、Retry-After、限流响应头与响应体片段摘要。</summary>
    public string ThrottleDetail { get; init; } = "";
    /// <summary>偶发限流经冷却复测后的说明（如首测偶发 429、复测通过）。</summary>
    public string RetryNote { get; init; } = "";
    public string ErrorSummary { get; init; } = "";
    public string Verdict { get; init; } = "";

    public double SuccessRate => Planned == 0 ? 0 : 100.0 * Success / Planned;
    public double GoodRate => Success == 0 ? 0 : 100.0 * GoodCount / Success;
    /// <summary>成功样本不足 20：P95 与自动停止判定可信度低。</summary>
    public bool LowSample => Samples < 20 || Planned < 5;

    public double Rpm => WallMs > 0 ? Planned * 60000.0 / WallMs : 0;
    public double SuccessRpm => WallMs > 0 ? Success * 60000.0 / WallMs : 0;
    /// <summary>计费口径 TPM：输入 + 输出 token；没有 usage 时返回 null。</summary>
    public double? Tpm => UsageSamples > 0 && WallMs > 0
        ? (InputTokens + OutputTokens) * 60000.0 / WallMs : null;
    public double? OutputTpm => UsageSamples > 0 && WallMs > 0
        ? OutputTokens * 60000.0 / WallMs : null;
}

internal sealed record RequestSample(
    double At, long InputTokens, long OutputTokens, bool HasUsage, double? DurationSeconds);

public sealed record LoadOutcome(List<LevelResult> Levels, string StopReason);

/// <summary>
/// 并发/速率压测：默认固定并发；支持开环固定速率与自动阶梯。
/// 与深度测试的定时长容量压测分开，用于快速得到并发曲线。
/// </summary>
public static class ConcurrencyService
{
    private sealed class Counter
    {
        private int _value;
        public Counter(int initial = 0) { _value = initial; }
        public int Increment() => Interlocked.Increment(ref _value);
    }

    public static async Task<LoadOutcome> RunAsync(
        string baseUrl, string apiKey, IReadOnlyList<string> models, string proto,
        LoadOptions options, bool agentMode, string prompt, string systemPrompt, int maxTokens,
        IProgress<(string Model, int Done, int Total, int ModelIndex, int ModelCount)>? progress,
        CancellationToken ct, bool? reasoningOn = null, bool officialReasoning = false,
        string? reasoningEffort = null, IReadOnlyDictionary<string, ModelCapability>? capabilities = null,
        IReadOnlyList<int>? ladderOverride = null, int skipLevels = 0,
        IReadOnlyList<LevelResult>? priorLevels = null,
        Action<string, LevelResult>? levelCompleted = null)
    {
        var fullLevels = options.Mode == LoadMode.Ladder
            ? (ladderOverride is { Count: > 0 }
                ? ladderOverride.ToArray()
                : options.RampFactor > 1.01
                    ? BuildRamp(options.StartConcurrency, options.Concurrency, options.RampFactor)
                    : BuildLadder(options.Concurrency))
            : new[] { Math.Max(1, options.Concurrency) };
        var levels = skipLevels > 0
            ? fullLevels.Skip(Math.Min(skipLevels, fullLevels.Length)).ToArray()
            : fullLevels;
        var rounds = Math.Max(1, options.Rounds);
        var totalPerModel = options.Mode switch
        {
            LoadMode.Rate or LoadMode.Mixed => Math.Clamp(options.TotalRequests, 1, 5000),
            LoadMode.Burst => EstimateBurstTotal(options),
            LoadMode.Duration => 0,
            _ => fullLevels.Sum(level => level * rounds),
        };
        var initialDone = priorLevels?.Sum(l => l.Planned) ?? 0;
        var collected = new List<LevelResult>();
        var stopReasons = new List<string>();

        for (var index = 0; index < models.Count; index++)
        {
            ct.ThrowIfCancellationRequested();
            var model = models[index];
            var capability = capabilities?.GetValueOrDefault(model);
            var (reasoning, effort, budget, _) = BenchmarkService.ResolveRunPlan(
                model, maxTokens, reasoningOn, officialReasoning, reasoningEffort, capability);
            var counter = new Counter(initialDone);
            var mapModel = model;
            var mapIndex = index;
            void OnDone()
            {
                var done = counter.Increment();
                progress?.Report((mapModel, done, totalPerModel, mapIndex + 1, models.Count));
            }

            // 热缓存模式：先用固定前缀预热，避免第一档把冷启动算进稳态。
            if (options.WarmupRequests > 0)
            {
                for (var w = 0; w < options.WarmupRequests; w++)
                {
                    try
                    {
                        await SendOneAsync(baseUrl, apiKey, model, proto, budget, prompt, systemPrompt,
                            randomizePrompt: false, reasoning, effort, capability,
                            options.TimeoutSeconds, ct, options.CacheControl, options.SharedPrefix).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                    catch { /* 预热失败不影响正式测试 */ }
                }
            }

            LevelResult? baseline = null;
            if (priorLevels is { Count: > 0 })
            {
                var trusted = priorLevels.Where(l => l.Samples >= 20).ToList();
                baseline = trusted.Count > 0 ? trusted[^1] : priorLevels[^1];
            }
            foreach (var level in levels)
            {
                ct.ThrowIfCancellationRequested();
                var result = options.Mode switch
                {
                    LoadMode.Rate => await RunRateLevelAsync(baseUrl, apiKey, model, proto, budget, prompt,
                        systemPrompt, options, reasoning, effort, capability, OnDone, ct),
                    LoadMode.Burst => await RunBurstLevelAsync(baseUrl, apiKey, model, proto, budget, prompt,
                        systemPrompt, options, reasoning, effort, capability, OnDone, ct),
                    LoadMode.Mixed => await RunMixedLevelAsync(baseUrl, apiKey, model, proto, budget,
                        options, reasoning, effort, capability, OnDone, ct),
                    LoadMode.Duration => await RunDurationLevelAsync(baseUrl, apiKey, model, proto, budget, prompt,
                        systemPrompt, options, reasoning, effort, capability, OnDone, ct),
                    _ => await RunClosedLevelAsync(baseUrl, apiKey, model, proto, budget, prompt,
                        systemPrompt, level, rounds, options, reasoning, effort,
                        capability, OnDone, ct),
                };

                collected.Add(result);
                string stopReason = "";
                var isLastLevel = level == levels[^1];
                if (options.Mode == LoadMode.Ladder && !isLastLevel && options.AutoStop)
                {
                    // 基线只用样本 ≥20 的健康档，避免 1~2 个样本的 P95 抖动导致提前停止。
                    if (baseline is null || (baseline.Samples < 20 && result.Samples >= 20))
                        baseline = result;
                    stopReason = ShouldStop(result, baseline, options.StopPolicy);

                    // 小样本偶发 429（例如 9 路里 3 个被拒）可能只是上一档超限后的短暂余波：
                    // 短暂冷却后复测同一档一次；复测通过则按复测结果继续爬坡，避免一档偶发失败终结整档。
                    if (stopReason.Length > 0
                        && options.ConfirmSporadicThrottle
                        && options.StopPolicy == StopPolicy.Sustained
                        && ShouldConfirmSporadicThrottle(result))
                    {
                        var delayMs = Math.Max(0, options.ConfirmRetryDelayMs);
                        if (delayMs > 0)
                            await Task.Delay(delayMs, ct).ConfigureAwait(false);
                        ct.ThrowIfCancellationRequested();
                        var retry = await RunClosedLevelAsync(baseUrl, apiKey, model, proto, budget, prompt,
                            systemPrompt, level, rounds, options, reasoning, effort,
                            capability, OnDone, ct).ConfigureAwait(false);
                        var retryReason = ShouldStop(retry, baseline, options.StopPolicy);
                        retry = retry with
                        {
                            RetryNote = retryReason.Length == 0
                                ? Loc.F("首测并发 {0} 路偶发 429×{1}（{2}），等待 {3:0.#} 秒后复测通过，结果按复测计",
                                    "First run at concurrency {0} had sporadic 429×{1} ({2}); passed on confirmation retry after {3:0.#}s; retry result used",
                                    level, result.Throttled, result.ErrorSummary, delayMs / 1000.0)
                                : Loc.F("首测并发 {0} 路偶发 429×{1}（{2}），等待 {3:0.#} 秒后复测仍限流（429×{4}）",
                                    "First run at concurrency {0} had sporadic 429×{1} ({2}); confirmation retry after {3:0.#}s was still throttled (429×{4})",
                                    level, result.Throttled, result.ErrorSummary, delayMs / 1000.0, retry.Throttled),
                        };
                        collected[^1] = retry;
                        result = retry;
                        stopReason = retryReason;
                    }
                }

                levelCompleted?.Invoke(model, result);
                if (stopReason.Length > 0)
                {
                    stopReasons.Add(Loc.F("{0} 在并发 {1} 停止：{2}", "{0} stopped at concurrency {1}: {2}", model, level, stopReason));
                    break;
                }
            }
            // 阶梯中途停止只结束当前模型的加压，其余选中模型继续各自测
        }
        return new LoadOutcome(collected, string.Join(Loc.T("；", "; "), stopReasons));
    }

    /// <summary>
    /// 是否属于“小样本、少数请求被 429 拒绝”的弱证据限流：只在这种情况做一次确认复测；
    /// 整档全失败、高并发大样本或混合其他错误时直接按原策略停止。
    /// </summary>
    private static bool ShouldConfirmSporadicThrottle(LevelResult result)
        => result.Throttled > 0
           && result.Failed == result.Throttled
           && result.Success > 0
           && result.Throttled < result.Success
           && result.Planned is > 0 and <= 32;

    /// <summary>把首个 429 样本的状态码、Retry-After、限流响应头与响应体片段拼成可读细节。</summary>
    private static string FormatThrottleDetail(StreamResult? sample)
    {
        if (sample is null) return "";
        var parts = new List<string>();
        if (sample.StatusCode is int status && status > 0) parts.Add($"HTTP {status}");
        if (sample.RetryAfterSeconds is double retry && retry > 0) parts.Add($"Retry-After {retry:0.#}s");
        if (!string.IsNullOrWhiteSpace(sample.RateLimitHeaders)) parts.Add(sample.RateLimitHeaders);
        if (!string.IsNullOrWhiteSpace(sample.Error))
        {
            var body = sample.Error.Trim();
            if (body.StartsWith("HTTP ", StringComparison.Ordinal))
            {
                var colon = body.IndexOf(':');
                if (colon >= 0) body = body[(colon + 1)..].Trim();
            }
            if (body.Length > 0)
                parts.Add(body.Length > 180 ? body[..180] + "…" : body);
        }
        return string.Join(" · ", parts);
    }

    /// <summary>阶梯从 1 开始按 2 倍递增，直到用户选择的上限。</summary>
    public static int[] BuildLadder(int maxConcurrency)
    {
        var max = Math.Clamp(maxConcurrency, 1, 1024);
        var levels = new List<int>();
        for (var level = 1; level < max; level *= 2) levels.Add(level);
        levels.Add(max);
        return levels.Distinct().ToArray();
    }

    private static string ShouldStop(LevelResult current, LevelResult? baseline, StopPolicy policy)
    {
        if (policy == StopPolicy.Off) return "";
        if (policy == StopPolicy.FirstError &&
            (current.Throttled > 0 || current.Failed > 0))
            return current.Throttled > 0
                ? Loc.F("首个 429（{0} 次）", "First 429 ({0} occurrences)", current.Throttled)
                : Loc.F("首个错误（失败 {0} 个）", "First error ({0} failed)", current.Failed);

        var failed = Math.Max(0, current.Planned - current.Success);
        var errorRate = current.Planned > 0 ? 100.0 * failed / current.Planned : 0;
        var allFailed = current.Planned > 0 && current.Success == 0;
        // 持续失败：至少 2 个失败且失败率 ≥1% 或成功率 <99%，避免小样本偶发单错直接终止；
        // 全部失败（包括 1 路档 1/1 失败）仍立即停止。
        var sustained = failed >= 2 && (errorRate >= 1.0 || current.SuccessRate < 99);
        if (allFailed || sustained)
        {
            if (current.Throttled > 0)
                return Loc.F("持续限流（429 {0} 次，错误率 {1:F1}%）",
                    "Sustained rate limiting (429 ×{0}, error rate {1:F1}%)", current.Throttled, errorRate);
            if (current.Failed > 0)
                return Loc.F("持续失败（失败 {0} 个，错误率 {1:F1}%）",
                    "Sustained failures ({0} failed, error rate {1:F1}%)", failed, errorRate);
        }
        // 样本足够时才用 P95 判定，避免 1~2 个样本的抖动误停。
        if (current.Samples >= 20)
        {
            if (current.TtftP95 is double p95 && p95 > current.TtftSloMs)
                return Loc.F("P95 首 Token {0:0} ms 超过体验阈值 {1:0} ms",
                    "P95 Time to First Token {0:0} ms exceeds the {1:0} ms experience threshold", p95, current.TtftSloMs);
            if (baseline is { Samples: >= 20, TtftP95: double b } && b > 0
                && current.TtftP95 is double p && p > b * 5)
                return Loc.F("P95 首 Token 达基线的 {0:F1} 倍",
                    "P95 Time to First Token reached {0:F1}× baseline", p / b);
        }
        return "";
    }

    /// <summary>按倍率生成爬坡阶梯，例如 1→2→3→5→8…直到上限。</summary>
    public static int[] BuildRamp(int start, int max, double factor)
    {
        max = Math.Clamp(max, 1, 1024);
        var level = Math.Clamp(start, 1, max);
        var levels = new List<int>();
        while (level < max)
        {
            levels.Add(level);
            var next = (int)Math.Round(level * Math.Max(1.01, factor));
            if (next <= level) next = level + 1;
            level = next;
        }
        levels.Add(max);
        return levels.Distinct().ToArray();
    }

    private static async Task<LevelResult> RunClosedLevelAsync(
        string baseUrl, string apiKey, string model, string proto, int budget,
        string prompt, string system, int concurrency, int rounds, LoadOptions options,
        bool? reasoning, string? effort, ModelCapability? capability, Action onDone, CancellationToken ct)
    {
        var total = concurrency * rounds;
        var results = new StreamResult[total];
        var samples = new List<RequestSample>(total);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sw = new Stopwatch();

        var workers = Enumerable.Range(0, concurrency).Select(async worker =>
        {
            await gate.Task.ConfigureAwait(false);
            for (var round = 0; round < rounds; round++)
            {
                var result = await SendOneAsync(baseUrl, apiKey, model, proto,
                    budget, prompt, system, options.RandomizePrompt, reasoning, effort, capability,
                    options.TimeoutSeconds, ct, options.CacheControl, options.SharedPrefix).ConfigureAwait(false);
                results[worker * rounds + round] = result;
                lock (samples) samples.Add(SampleOf(sw.Elapsed.TotalSeconds, result));
                onDone();
            }
        }).ToList();

        sw.Start();
        gate.SetResult();
        await Task.WhenAll(workers).ConfigureAwait(false);
        sw.Stop();

        var modeLabel = options.Mode == LoadMode.Ladder
            ? Loc.T("自动阶梯", "Auto Ladder")
            : Loc.T("固定并发", "Fixed Concurrency");
        return Summarize(model, modeLabel, concurrency, rounds, null, total, results, samples,
            sw.Elapsed.TotalMilliseconds, options.TtftSloMs);
    }

    private static async Task<LevelResult> RunRateLevelAsync(
        string baseUrl, string apiKey, string model, string proto, int budget,
        string prompt, string system, LoadOptions options,
        bool? reasoning, string? effort, ModelCapability? capability, Action onDone, CancellationToken ct)
    {
        var total = Math.Clamp(options.TotalRequests, 1, 5000);
        var rate = Math.Max(0.01, options.Rate);
        var maxInflight = Math.Max(1, options.Concurrency);
        var results = new StreamResult[total];
        var samples = new List<RequestSample>(total);
        var schedule = new double[total];
        var cursor = 0.0;
        for (var i = 0; i < total; i++)
        {
            // 泊松到达：指数分布的间隔
            cursor += -Math.Log(Math.Max(1e-9, 1 - Random.Shared.NextDouble())) / rate;
            schedule[i] = cursor;
        }

        var sw = Stopwatch.StartNew();
        using var gate = new SemaphoreSlim(maxInflight, maxInflight);
        var tasks = Enumerable.Range(0, total).Select(async i =>
        {
            var waitMs = schedule[i] * 1000 - sw.Elapsed.TotalMilliseconds;
            if (waitMs > 0) await Task.Delay(TimeSpan.FromMilliseconds(waitMs), ct).ConfigureAwait(false);
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                results[i] = await SendOneAsync(baseUrl, apiKey, model, proto, budget, prompt, system,
                    options.RandomizePrompt, reasoning, effort, capability, options.TimeoutSeconds, ct, options.CacheControl, options.SharedPrefix).ConfigureAwait(false);
                lock (samples) samples.Add(SampleOf(sw.Elapsed.TotalSeconds, results[i]));
            }
            finally
            {
                gate.Release();
            }
            onDone();
        }).ToList();

        await Task.WhenAll(tasks).ConfigureAwait(false);
        sw.Stop();
        return Summarize(model, Loc.T("固定速率", "Fixed Rate"), 0, 0, rate, total, results, samples,
            sw.Elapsed.TotalMilliseconds, options.TtftSloMs);
    }

    /// <summary>定时持续：固定并发持续指定时长，直到时间到为止；计划请求数按实际完成数统计。</summary>
    private static async Task<LevelResult> RunDurationLevelAsync(
        string baseUrl, string apiKey, string model, string proto, int budget,
        string prompt, string system, LoadOptions options,
        bool? reasoning, string? effort, ModelCapability? capability, Action onDone, CancellationToken ct)
    {
        var duration = Math.Clamp(options.DurationSeconds, 0.1, 86400);
        var concurrency = Math.Max(1, options.Concurrency);
        var results = new List<StreamResult>();
        var samples = new List<RequestSample>();
        var sw = Stopwatch.StartNew();
        var deadline = sw.Elapsed + TimeSpan.FromSeconds(duration);
        async Task Worker()
        {
            while (!ct.IsCancellationRequested && sw.Elapsed < deadline)
            {
                var result = await SendOneAsync(baseUrl, apiKey, model, proto, budget, prompt, system,
                    options.RandomizePrompt, reasoning, effort, capability, options.TimeoutSeconds, ct,
                    options.CacheControl, options.SharedPrefix).ConfigureAwait(false);
                var completedAt = sw.Elapsed.TotalSeconds;
                result.CompletedAt = completedAt;
                lock (results)
                {
                    results.Add(result);
                    samples.Add(SampleOf(completedAt, result));
                }
                onDone();
            }
        }
        var workers = Enumerable.Range(0, concurrency).Select(_ => Task.Run(Worker, ct)).ToArray();
        await Task.WhenAll(workers).ConfigureAwait(false);
        sw.Stop();
        return Summarize(model, Loc.T("定时持续", "Timed Duration"), concurrency, 0, null,
            results.Count, results, samples, sw.Elapsed.TotalMilliseconds, options.TtftSloMs);
    }

    /// <summary>
    /// 突发/爬升：在 <see cref="LoadOptions.BurstRampSeconds"/> 内从 0 线性爬升到
    /// <see cref="LoadOptions.BurstTargetRate"/>，随后保持 <see cref="LoadOptions.BurstHoldSeconds"/> 秒。
    /// 到达时刻按速率曲线的逆累积分布做<b>均匀</b>投放（确定性投放，非泊松）；
    /// 请求总数按 ∫rate(t)dt = target·(ramp/2 + hold) 估算，上限 5000。
    /// 积分超过上限时按同一曲线把总量截断到 5000，且投放仍覆盖整个爬升 + 保持窗口
    /// （等效于实际平均速率下降，但保留曲线形状）。
    /// 最大在途数沿用 <see cref="LoadOptions.Concurrency"/>。
    /// </summary>
    private static async Task<LevelResult> RunBurstLevelAsync(
        string baseUrl, string apiKey, string model, string proto, int budget,
        string prompt, string system, LoadOptions options,
        bool? reasoning, string? effort, ModelCapability? capability, Action onDone, CancellationToken ct)
    {
        var ramp = Math.Max(0.001, options.BurstRampSeconds);
        var hold = Math.Max(0.0, options.BurstHoldSeconds);
        var targetRate = ResolveBurstRate(options);
        var rampArea = targetRate * ramp * 0.5;
        var profileTotal = rampArea + targetRate * hold;
        var total = EstimateBurstTotal(options);
        var maxInflight = Math.Max(1, options.Concurrency);
        var schedule = new double[total];
        for (var i = 0; i < total; i++)
        {
            // 以累计到达强度为分位点做逆变换：爬升段 C(t)=target·t²/(2·ramp)，保持段线性。
            var intensity = (i + 0.5) / total * profileTotal;
            schedule[i] = intensity <= rampArea
                ? Math.Sqrt(2.0 * ramp * intensity / targetRate)
                : ramp + (intensity - rampArea) / targetRate;
        }

        var results = new StreamResult[total];
        var samples = new List<RequestSample>(total);
        var sw = Stopwatch.StartNew();
        using var gate = new SemaphoreSlim(maxInflight, maxInflight);
        var tasks = Enumerable.Range(0, total).Select(async i =>
        {
            var waitMs = schedule[i] * 1000 - sw.Elapsed.TotalMilliseconds;
            if (waitMs > 0) await Task.Delay(TimeSpan.FromMilliseconds(waitMs), ct).ConfigureAwait(false);
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var result = await SendOneAsync(baseUrl, apiKey, model, proto, budget, prompt, system,
                    options.RandomizePrompt, reasoning, effort, capability, options.TimeoutSeconds, ct, options.CacheControl, options.SharedPrefix).ConfigureAwait(false);
                results[i] = result;
                lock (samples)
                {
                    var completedAt = sw.Elapsed.TotalSeconds;
                    result.CompletedAt = completedAt;   // 记录完成时间戳
                    samples.Add(SampleOf(completedAt, result));
                }
            }
            finally
            {
                gate.Release();
            }
            onDone();
        }).ToList();

        await Task.WhenAll(tasks).ConfigureAwait(false);
        sw.Stop();
        return Summarize(model, Loc.T("突发/爬升", "Burst / Ramp"), 0, 0, targetRate, total, results, samples,
            sw.Elapsed.TotalMilliseconds, options.TtftSloMs);
    }

    /// <summary>突发目标速率；未单独指定（≤0）时沿用 <see cref="LoadOptions.Rate"/>。</summary>
    private static double ResolveBurstRate(LoadOptions options)
    {
        var rate = options.BurstTargetRate > 0 ? options.BurstTargetRate : options.Rate;
        return double.IsFinite(rate) && rate > 0 ? rate : 0.01;
    }

    /// <summary>按速率积分估算突发请求总数，与 <see cref="RunBurstLevelAsync"/> 的调度保持一致，上限 5000。</summary>
    private static int EstimateBurstTotal(LoadOptions options)
    {
        var ramp = Math.Max(0.001, options.BurstRampSeconds);
        var hold = Math.Max(0.0, options.BurstHoldSeconds);
        var integral = ResolveBurstRate(options) * (ramp * 0.5 + hold);
        if (double.IsNaN(integral) || integral < 1) return 1;
        if (integral >= 5000) return 5000;
        return (int)Math.Round(integral);
    }

    /// <summary>
    /// 混合负载：固定请求速率（泊松到达，与固定速率模式一致）+ 最大在途限制，
    /// 每个请求按 <see cref="LoadClass.Weight"/> 加权随机选择一个类别，
    /// 并分别使用该类的 Prompt / System / MaxTokens 调用接口。
    /// <see cref="LoadOptions.MixClasses"/> 为空时使用内置 50% 短对话 / 50% 标准负载。
    /// 总数取 <see cref="LoadOptions.TotalRequests"/>（1~5000）。
    /// </summary>
    private static async Task<LevelResult> RunMixedLevelAsync(
        string baseUrl, string apiKey, string model, string proto, int budget, LoadOptions options,
        bool? reasoning, string? effort, ModelCapability? capability, Action onDone, CancellationToken ct)
    {
        var total = Math.Clamp(options.TotalRequests, 1, 5000);
        var rate = double.IsFinite(options.Rate) && options.Rate > 0 ? options.Rate : 0.01;
        var maxInflight = Math.Max(1, options.Concurrency);
        var classes = ResolveMixClasses(options, budget);
        var totalWeight = classes.Sum(c => c.Weight);

        // 按权重抽取类别：Random.Shared 线程安全，可在并发任务中直接调用。
        LoadClass PickClass()
        {
            var pick = Random.Shared.NextDouble() * totalWeight;
            foreach (var item in classes)
            {
                pick -= item.Weight;
                if (pick <= 0) return item;
            }
            return classes[^1];
        }

        var schedule = new double[total];
        var cursor = 0.0;
        for (var i = 0; i < total; i++)
        {
            // 泊松到达：指数分布的间隔（与固定速率模式一致）
            cursor += -Math.Log(Math.Max(1e-9, 1 - Random.Shared.NextDouble())) / rate;
            schedule[i] = cursor;
        }

        var results = new StreamResult[total];
        var samples = new List<RequestSample>(total);
        var sw = Stopwatch.StartNew();
        using var gate = new SemaphoreSlim(maxInflight, maxInflight);
        var tasks = Enumerable.Range(0, total).Select(async i =>
        {
            var waitMs = schedule[i] * 1000 - sw.Elapsed.TotalMilliseconds;
            if (waitMs > 0) await Task.Delay(TimeSpan.FromMilliseconds(waitMs), ct).ConfigureAwait(false);
            await gate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var loadClass = PickClass();
                var classBudget = loadClass.MaxTokens > 0 ? loadClass.MaxTokens : budget;
                var result = await SendOneAsync(baseUrl, apiKey, model, proto, classBudget,
                    loadClass.Prompt, loadClass.System, options.RandomizePrompt,
                    reasoning, effort, capability, options.TimeoutSeconds, ct, options.CacheControl, options.SharedPrefix).ConfigureAwait(false);
                results[i] = result;
                lock (samples)
                {
                    var completedAt = sw.Elapsed.TotalSeconds;
                    result.CompletedAt = completedAt;   // 记录完成时间戳
                    samples.Add(SampleOf(completedAt, result));
                }
            }
            finally
            {
                gate.Release();
            }
            onDone();
        }).ToList();

        await Task.WhenAll(tasks).ConfigureAwait(false);
        sw.Stop();
        return Summarize(model, Loc.T("混合负载", "Mixed Load"), 0, 0, rate, total, results, samples,
            sw.Elapsed.TotalMilliseconds, options.TtftSloMs);
    }

    /// <summary>解析混合负载类别：优先用户配置；权重全为 0/负时退化为均分；为空时使用内置兜底。</summary>
    private static List<LoadClass> ResolveMixClasses(LoadOptions options, int budget)
    {
        var provided = options.MixClasses;
        if (provided is { Count: > 0 })
        {
            var positive = provided.Where(c => c.Weight > 0).ToList();
            if (positive.Count > 0) return positive;
            return provided.Select(c => c with { Weight = 1 }).ToList();
        }
        return BuildFallbackMixClasses(budget);
    }

    /// <summary>内置兜底：50% 短对话 + 50% 标准负载。</summary>
    private static List<LoadClass> BuildFallbackMixClasses(int budget)
    {
        var cap = Math.Max(1, budget);
        var shortTokens = Math.Max(1, Math.Min(128, cap));
        return
        [
            new LoadClass(Loc.T("短对话", "Short Chat"), 0.5,
                Loc.T("用一句话介绍你自己。", "Introduce yourself in one sentence."), "", shortTokens),
            new LoadClass(Loc.T("标准负载", "Standard Load"), 0.5,
                Loc.T("请说明如何评估一个大模型 API 的并发吞吐能力，并给出三点可执行的建议。",
                    "Explain how to evaluate the concurrency throughput of a large language model API and give three actionable recommendations."),
                "", cap),
        ];
    }

    private static async Task<StreamResult> SendOneAsync(
        string baseUrl, string apiKey, string model, string proto, int budget,
        string prompt, string system, bool randomizePrompt,
        bool? reasoning, string? effort, ModelCapability? capability,
        int timeoutSeconds, CancellationToken ct, bool cacheControl = false,
        string? sharedPrefix = null)
    {
        // 有共享前缀时，nonce 加在尾部（prompt）而不是前缀，保证稳定前缀逐字节一致、可命中缓存。
        var text = randomizePrompt ? PromptWithNonce(prompt) : prompt;
        StreamResult result;
        try
        {
            result = await ApiClient.StreamOnceAsync(baseUrl, apiKey, model, proto, text, system,
                budget, Math.Max(1, timeoutSeconds), null, ct, reasoning, effort, capability,
                cacheControl, sharedPrefix).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result = new StreamResult { Model = model, Error = ex.Message };
        }
        result.Model = model;
        return result;
    }

    /// <summary>放在提示词最前面（冷缓存为开头，热缓存为变化尾部开头），保证变化部分无法命中前缀缓存。</summary>
    private static string PromptWithNonce(string prompt)
        => $"【请求标识 {Guid.NewGuid():N}】\n" + prompt;

    private static RequestSample SampleOf(double at, StreamResult result)
        => new(at, (long)(result.PromptTokens ?? 0),
            (long)(result.CompletionTokens ?? result.Tokens ?? 0),
            result.PromptTokens.HasValue,
            result.Elapsed is double elapsedMs && elapsedMs >= 0 ? elapsedMs / 1000.0 : null);

    /// <summary>滑动窗口峰值（按完成时刻计），折算为每分钟。窗口不足 60 秒时按实际窗口归一。</summary>
    private static double PeakPerMinute(IReadOnlyList<RequestSample> samples, double windowSeconds,
        Func<RequestSample, long> value)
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

    private static LevelResult Summarize(string model, string mode, int concurrency, int rounds,
        double? rate, int planned, IReadOnlyList<StreamResult> results,
        IReadOnlyList<RequestSample> samples, double wallMs, int sloMs)
    {
        var ok = results.Where(r => r.Ok).ToList();
        var ttfts = ok.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value).ToList();
        var tpots = ok.Where(r => r.Tpot.HasValue).Select(r => r.Tpot!.Value).ToList();
        var tpss = ok.Where(r => r.Tps.HasValue).Select(r => r.Tps!.Value).ToList();
        var tokens = ok.Sum(r => (long)(r.CompletionTokens ?? r.Tokens ?? 0));
        var outputLens = ok.Select(r => (double)(r.CompletionTokens ?? r.Tokens ?? 0))
            .Where(v => v > 0).ToList();
        var ttsts = ok.Where(r => r.Ttst.HasValue).Select(r => r.Ttst!.Value).ToList();
        var ttfas = ok.Where(r => r.Ttfa.HasValue).Select(r => r.Ttfa!.Value).ToList();
        var itlP50s = ok.Where(r => r.ItlMedian.HasValue).Select(r => r.ItlMedian!.Value).ToList();
        var itlP90s = ok.Where(r => r.ItlP90.HasValue).Select(r => r.ItlP90!.Value).ToList();
        var itlP99s = ok.Where(r => r.ItlP99.HasValue).Select(r => r.ItlP99!.Value).ToList();
        var successLatencies = ok.Where(r => r.Elapsed is > 0)
            .Select(r => r.Elapsed!.Value).ToList();
        var decodeDurations = ok.Where(r => r.Elapsed is > 0 && r.Ttft is > 0)
            .Select(r => Math.Max(0, r.Elapsed!.Value - r.Ttft!.Value)).ToList();
        var fullDecodeDurations = ok.Where(r => r.Elapsed is > 0 && r.Ttfa is > 0)
            .Select(r => Math.Max(0, r.Elapsed!.Value - r.Ttfa!.Value)).ToList();
        var e2eTpss = ok.Where(r => r.TpsE2e is > 0).Select(r => r.TpsE2e!.Value).ToList();
        var fullResponseTpss = ok.Where(r => r.TpsFullResponse is > 0)
            .Select(r => r.TpsFullResponse!.Value).ToList();
        var inputTokens = ok.Sum(r => (long)(r.PromptTokens ?? 0));
        var cachedTokens = ok.Sum(r => (long)(r.CachedTokens ?? 0));
        var usageSamples = ok.Count(r => r.PromptTokens.HasValue);
        var cacheUsageSamples = ok.Count(r => r.CachedTokens.HasValue);
        var wallSeconds = Math.Max(wallMs / 1000.0, 0.001);
        // 单请求耗时样本（有 Elapsed 的请求，成功与失败都计入并发占用；异常无耗时的忽略）
        var durationsMs = samples.Where(s => s.DurationSeconds.HasValue)
            .Select(s => s.DurationSeconds!.Value * 1000.0).ToList();
        var streamSeconds = durationsMs.Sum() / 1000.0;
        var avgInflight = streamSeconds / wallSeconds;
        var window = Math.Min(60.0, wallSeconds);
        var peakRpm = PeakPerMinute(samples, window, _ => 1);
        var peakTpm = PeakPerMinute(samples, window, s => s.InputTokens + s.OutputTokens);
        var peakOutputTpm = PeakPerMinute(samples, window, s => s.OutputTokens);
        var throttled = results.Count(r => r.StatusCode == 429 ||
                                           (r.Error?.Contains("429") ?? false) ||
                                           (r.Error?.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ?? false));
        var throttleSample = results.FirstOrDefault(r => r.StatusCode == 429 ||
                                           (r.Error?.Contains("429") ?? false) ||
                                           (r.Error?.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ?? false));
        var throttleDetail = FormatThrottleDetail(throttleSample);
        var good = ok.Count(r => r.Ttft is { } ttft && ttft <= sloMs);
        var successRate = planned == 0 ? 0 : 100.0 * ok.Count / planned;
        var goodRate = ok.Count == 0 ? 0 : 100.0 * good / ok.Count;
        // 成功率高不等于健康：首 Token 超过 SLO 时也要如实标注，避免「正常」与数据打架
        var verdict = successRate < 95
            ? (successRate >= 50 ? Loc.T("偶发失败", "Intermittent failures") : Loc.T("大量失败", "Heavy failures"))
            : throttled > 0 ? Loc.T("触发限流", "Rate limited")
            : goodRate < 50 ? Loc.T("首字等待严重超限", "Severely over first-token wait target")
            : goodRate < 95 ? Loc.T("首字等待超限", "Over first-token wait target")
            : successRate < 99.5 ? Loc.T("偶发失败", "Intermittent failures")
            : Loc.T("正常", "Normal");
        var errors = results.Where(r => !r.Ok)
            .GroupBy(r => ApiClient.ClassifyError(r.Error, r.StatusCode))
            .OrderByDescending(g => g.Count())
            .Select(g => $"{ApiClient.ErrorKindDisplay(g.Key)}×{g.Count()}");

        return new LevelResult
        {
            ThrottleDetail = throttleDetail,
            Model = model,
            Mode = mode,
            Concurrency = concurrency,
            Rounds = rounds,
            Rate = rate,
            Planned = planned,
            Success = ok.Count,
            Failed = planned - ok.Count,
            Throttled = throttled,
            WallMs = wallMs,
            Qps = planned / wallSeconds,
            OutputTps = tokens / wallSeconds,
            OutputTokens = tokens,
            InputTokens = inputTokens,
            CachedTokens = cachedTokens,
            CacheUsageSamples = cacheUsageSamples,
            OutputLenP50 = Percentile(outputLens, 0.50),
            OutputLenP90 = outputLens.Count >= 10 ? Percentile(outputLens, 0.90) : null,
            OutputLenP99 = outputLens.Count >= 100 ? Percentile(outputLens, 0.99) : null,
            OutputLenMax = outputLens.Count > 0 ? outputLens.Max() : null,
            Strict = new StrictMetrics(
                Percentile(ttsts, 0.50),
                ttsts.Count >= 10 ? Percentile(ttsts, 0.90) : null,
                ttsts.Count >= 100 ? Percentile(ttsts, 0.99) : null,
                Percentile(ttfas, 0.50),
                ttfas.Count >= 10 ? Percentile(ttfas, 0.90) : null,
                ttfas.Count >= 100 ? Percentile(ttfas, 0.99) : null,
                Percentile(itlP50s, 0.50),
                itlP90s.Count >= 10 ? Percentile(itlP90s, 0.90) : null,
                itlP99s.Count >= 100 ? Percentile(itlP99s, 0.99) : null,
                Percentile(durationsMs, 0.50),
                durationsMs.Count >= 10 ? Percentile(durationsMs, 0.90) : null,
                durationsMs.Count >= 100 ? Percentile(durationsMs, 0.99) : null,
                durationsMs.Count > 0 ? durationsMs.Min() : null,
                durationsMs.Count > 0 ? durationsMs.Max() : null,
                Std(durationsMs),
                Percentile(successLatencies, 0.50),
                successLatencies.Count >= 10 ? Percentile(successLatencies, 0.90) : null,
                successLatencies.Count >= 100 ? Percentile(successLatencies, 0.99) : null,
                Percentile(decodeDurations, 0.50),
                decodeDurations.Count >= 10 ? Percentile(decodeDurations, 0.90) : null,
                decodeDurations.Count >= 100 ? Percentile(decodeDurations, 0.99) : null,
                Percentile(fullDecodeDurations, 0.50),
                fullDecodeDurations.Count >= 10 ? Percentile(fullDecodeDurations, 0.90) : null,
                fullDecodeDurations.Count >= 100 ? Percentile(fullDecodeDurations, 0.99) : null,
                ttfts.Count > 0 ? ttfts.Min() : null,
                ttfts.Count > 0 ? ttfts.Max() : null,
                Std(ttfts),
                Percentile(e2eTpss, 0.50),
                e2eTpss.Count >= 10 ? Percentile(e2eTpss, 0.90) : null,
                e2eTpss.Count >= 100 ? Percentile(e2eTpss, 0.99) : null,
                Percentile(fullResponseTpss, 0.50),
                fullResponseTpss.Count >= 10 ? Percentile(fullResponseTpss, 0.90) : null,
                fullResponseTpss.Count >= 100 ? Percentile(fullResponseTpss, 0.99) : null,
                Std(outputLens)),
            UsageSamples = usageSamples,
            PeakRpm = peakRpm,
            PeakTpm = peakTpm,
            PeakOutputTpm = peakOutputTpm,
            TtftP50 = Percentile(ttfts, 0.50),
            TtftP90 = ttfts.Count >= 10 ? Percentile(ttfts, 0.90) : null,
            TtftP95 = Percentile(ttfts, 0.95),
            TtftP99 = Percentile(ttfts, 0.99),
            TpotP50 = Percentile(tpots, 0.50),
            TpsP50 = Percentile(tpss, 0.50),
            TpsP95 = tpss.Count >= 20 ? Percentile(tpss, 0.95) : null,
            TpsP99 = tpss.Count >= 100 ? Percentile(tpss, 0.99) : null,
            AvgInflight = avgInflight,
            StreamSeconds = streamSeconds,
            DurationP50 = Percentile(durationsMs, 0.50),
            DurationP90 = durationsMs.Count >= 20 ? Percentile(durationsMs, 0.90) : null,
            DurationP99 = durationsMs.Count >= 100 ? Percentile(durationsMs, 0.99) : null,
            TtftSloMs = sloMs,
            GoodCount = good,
            GoodQps = good / wallSeconds,
            Samples = ttfts.Count,
            ErrorSummary = string.Join(Loc.T("，", ", "), errors),
            Verdict = verdict,
        };
    }

    /// <summary>样本 ≥20 才展示 P95，避免 1~2 个样本得出的「稳定」假象。</summary>
    public static double? DisplayP95(LevelResult result)
        => result.Samples >= 20 ? result.TtftP95 : null;

    /// <summary>样本 ≥100 才展示 P99。</summary>
    public static double? DisplayP99(LevelResult result)
        => result.Samples >= 100 ? result.TtftP99 : null;

    private static double? Percentile(List<double> values, double q)
        => values.Count == 0 ? null : ApiClient.Percentile(values, q);

    private static double? Std(List<double> values)
    {
        if (values.Count < 2) return null;
        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);
        return Math.Sqrt(variance);
    }
}
