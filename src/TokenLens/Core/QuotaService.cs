using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace MultimodalTool.Core;

/// <summary>
/// 配额与限流画像的探测维度。以位标志组合，便于一次性选择要跑的维度。
/// </summary>
[Flags]
public enum QuotaDimension
{
    None = 0,
    /// <summary>每分钟请求数上限。</summary>
    Rpm = 1,
    /// <summary>每分钟总 token（输入 + 输出）上限。</summary>
    Tpm = 2,
    /// <summary>每分钟输入 token 上限（输入偏重请求近似）。</summary>
    InputTpm = 4,
    /// <summary>每分钟输出 token 上限（输出偏重请求近似）。</summary>
    OutputTpm = 8,
    /// <summary>最大并发长流数。</summary>
    Concurrency = 16,
    /// <summary>突发限流：快速爬升，观察是否在未超 TPM 时触发 429。</summary>
    Burst = 32,
    All = Rpm | Tpm | InputTpm | OutputTpm | Concurrency | Burst,
}

/// <summary>探测到 429 后服务端表现出的行为。</summary>
public enum QuotaThrottleBehavior
{
    /// <summary>未触发限流。</summary>
    NotTriggered,
    /// <summary>硬拒绝：429 快速返回，几乎没有排队等待。</summary>
    HardReject,
    /// <summary>排队：请求被挂起一段时间后才返回 429（或恢复 200）。</summary>
    Queue,
    /// <summary>表现为超时：迟迟无响应，被客户端判为超时。</summary>
    Timeout,
}

public sealed record QuotaOptions
{
    /// <summary>每个维度最多发出的请求数。</summary>
    public int MaxRequestsPerProbe { get; init; } = 60;
    /// <summary>并发探测时的最大流数（同时作为速率探测的在途上限）。</summary>
    public int MaxConcurrent { get; init; } = 16;
    /// <summary>探测请求的输入 token 规模。</summary>
    public int InputTokens { get; init; } = 800;
    /// <summary>探测请求的输出 token 预算（短输出）。</summary>
    public int OutputTokens { get; init; } = 16;
    /// <summary>速率阶梯起点（req/s）。</summary>
    public double StartRate { get; init; } = 2;
    /// <summary>速率阶梯上限（req/s）。</summary>
    public double MaxRate { get; init; } = 64;
    /// <summary>每档保持时长（秒）；受请求预算约束可自动压缩。</summary>
    public int RampHoldSeconds { get; init; } = 10;
    /// <summary>档位之间、以及 429 之后的冷却毫秒数。</summary>
    public int CooldownMs { get; init; } = 1000;
    /// <summary>遇到首个 429 时是否立即结束该维度。</summary>
    public bool StopOnFirst429 { get; init; } = true;
    /// <summary>已知的 RPM 官方值（可选，仅用于报告对照）。</summary>
    public int? KnownRpm { get; init; }
    /// <summary>已知的 TPM 官方值（可选，仅用于报告对照）。</summary>
    public int? KnownTpm { get; init; }
    /// <summary>要探测的维度组合。</summary>
    public QuotaDimension Dimensions { get; init; } = QuotaDimension.All;
}

/// <summary>探测进度：按维度 + 档位上报。</summary>
public sealed record QuotaProgress(
    QuotaDimension Dimension, int DimensionIndex, int DimensionCount, string Phase, int Done, int Total);

/// <summary>单个探测档位（一个速率或一个并发数）的结果。</summary>
public sealed record QuotaStageResult
{
    /// <summary>压力值：速率维度为 req/s，并发维度为流数。</summary>
    public double Pressure { get; init; }
    public string Label { get; init; } = "";
    public int Issued { get; init; }
    public int Success { get; init; }
    public int Throttled { get; init; }
    public int Timeouts { get; init; }
    public double AvgLatencyMs { get; init; }
    /// <summary>按发起节奏折算的请求速率（RPM）。</summary>
    public double PeakRpm { get; init; }
    /// <summary>按实际 usage（或估算）折算的总 token 速率（TPM）。</summary>
    public double PeakTpm { get; init; }
    public double PeakInputTpm { get; init; }
    public double PeakOutputTpm { get; init; }
    /// <summary>每一路请求的平均生成速度（tok/s）。</summary>
    public double AvgStreamTps { get; init; }
    /// <summary>成功响应里是否带回了 usage；false 表示 token 指标为估算。</summary>
    public bool UsageReported { get; init; }
    public string Note { get; init; } = "";

    public bool Tripped => Throttled > 0 || Timeouts > 0;
}

/// <summary>单个维度的探测结论。</summary>
public sealed record QuotaDimensionResult
{
    public QuotaDimension Dimension { get; init; }
    public IReadOnlyList<QuotaStageResult> Stages { get; init; } = Array.Empty<QuotaStageResult>();
    /// <summary>最后一个未触发限流的成功档，单位为该维度的自然单位。</summary>
    public double? LastSuccessValue { get; init; }
    /// <summary>首个触发 429 的档，单位为该维度的自然单位。</summary>
    public double? First429Value { get; init; }
    public int Count429 { get; init; }
    public int CountTimeout { get; init; }
    public QuotaThrottleBehavior Behavior { get; init; }
    /// <summary>从错误文本中解析到的 Retry-After 信息（若有）。</summary>
    public string? RetryAfter { get; init; }
    public string Note { get; init; } = "";
    /// <summary>建议安全值：最后成功值 × 0.7。</summary>
    public double? SuggestedSafeValue => LastSuccessValue is { } v ? v * 0.7 : null;

    public string Name => QuotaService.DimensionName(Dimension);
    public string Unit => QuotaService.DimensionUnit(Dimension);
    public string BehaviorName => QuotaService.BehaviorName(Behavior);
    /// <summary>各档按成功数加权的单流平均生成速度（tok/s）。</summary>
    public double? AvgStreamTps
    {
        get
        {
            var weighted = Stages.Where(s => s.Success > 0 && s.AvgStreamTps > 0).ToList();
            if (weighted.Count == 0) return null;
            var total = weighted.Sum(s => s.Success);
            return weighted.Sum(s => s.AvgStreamTps * s.Success) / Math.Max(1, total);
        }
    }
}

/// <summary>探测时间线的一条记录。</summary>
public sealed record QuotaTimelineEntry(
    double AtSeconds, QuotaDimension Dimension, string Stage, string Outcome, int StatusCode, double LatencyMs);

/// <summary>建议安全包线（由各维度最后成功值 × 0.7 推出）。</summary>
public sealed record QuotaSafeEnvelope
{
    public double? RecommendedRpm { get; init; }
    public double? RecommendedTpm { get; init; }
    public double? RecommendedInputTpm { get; init; }
    public double? RecommendedOutputTpm { get; init; }
    public double? RecommendedConcurrency { get; init; }
    public int? KnownRpm { get; init; }
    public int? KnownTpm { get; init; }
    public double Factor { get; init; } = 0.7;
}

/// <summary>一次配额画像探测的整体结果。</summary>
public sealed record QuotaOutcome
{
    public IReadOnlyList<QuotaDimensionResult> Results { get; init; } = Array.Empty<QuotaDimensionResult>();
    public IReadOnlyList<QuotaTimelineEntry> Timeline { get; init; } = Array.Empty<QuotaTimelineEntry>();
    public QuotaOptions Options { get; init; } = new();
    public DateTime StartedAt { get; init; }
    public DateTime FinishedAt { get; init; }
    public int TotalRequests { get; init; }
    public bool Cancelled { get; init; }
    public string? Error { get; init; }
    public QuotaSafeEnvelope SafeEnvelope { get; init; } = new();

    public QuotaDimensionResult? Find(QuotaDimension dimension)
        => Results.FirstOrDefault(r => r.Dimension == dimension);
}

/// <summary>
/// 配额与限流画像探测引擎：逐维度做阶梯加压，识别 RPM / TPM / 输入·输出 TPM /
/// 并发 / 突发 的上限与 429 行为。所有探测都受请求预算、超时与取消约束。
/// </summary>
public static class QuotaService
{
    private static readonly QuotaDimension[] ProbeOrder =
    {
        QuotaDimension.Rpm, QuotaDimension.Tpm, QuotaDimension.InputTpm,
        QuotaDimension.OutputTpm, QuotaDimension.Concurrency, QuotaDimension.Burst,
    };

    public static async Task<QuotaOutcome> RunAsync(
        string baseUrl, string apiKey, string model, string proto,
        QuotaOptions options, IProgress<QuotaProgress>? progress = null,
        CancellationToken ct = default)
    {
        options ??= new QuotaOptions();
        var started = DateTime.Now;
        var session = new Session(baseUrl, apiKey, model, proto ?? "openai", options, progress);
        var dimensions = ProbeOrder.Where(d => (options.Dimensions & d) != 0).ToList();
        session.DimensionCount = dimensions.Count;

        var results = new List<QuotaDimensionResult>();
        var cancelled = false;
        string? error = null;

        try
        {
            // 预检：用 1 条短请求确认鉴权 / 模型可用，避免无效凭据下空耗数百请求
            var pre = await session.SendAsync(session.ShortPrompt(), Math.Max(1, options.OutputTokens), 60, ct)
                .ConfigureAwait(false);
            session.TotalRequests++;
            if (pre.Error is not null)
            {
                var kind = ApiClient.ClassifyError(pre.Error, pre.StatusCode);
                if (kind is "鉴权失败" or "模型不存在")
                {
                    return new QuotaOutcome
                    {
                        Options = options,
                        StartedAt = started,
                        FinishedAt = DateTime.Now,
                        TotalRequests = session.TotalRequests,
                        Error = Loc.F("预检失败（{0}）：{1}", "Precheck failed ({0}): {1}", kind, ApiClient.Truncate(pre.Error, 200)),
                        SafeEnvelope = new QuotaSafeEnvelope { KnownRpm = options.KnownRpm, KnownTpm = options.KnownTpm },
                    };
                }
            }

            foreach (var dimension in dimensions)
            {
                ct.ThrowIfCancellationRequested();
                session.DimensionIndex++;
                var result = await session.RunDimensionAsync(dimension, ct).ConfigureAwait(false);
                results.Add(result);
                if (dimension == QuotaDimension.Tpm) session.ObservedTpm = result.LastSuccessValue;
                if (dimension == QuotaDimension.Rpm) session.ObservedRpm = result.LastSuccessValue;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            cancelled = true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        var envelope = new QuotaSafeEnvelope
        {
            RecommendedRpm = results.FirstOrDefault(r => r.Dimension == QuotaDimension.Rpm)?.SuggestedSafeValue,
            RecommendedTpm = results.FirstOrDefault(r => r.Dimension == QuotaDimension.Tpm)?.SuggestedSafeValue,
            RecommendedInputTpm = results.FirstOrDefault(r => r.Dimension == QuotaDimension.InputTpm)?.SuggestedSafeValue,
            RecommendedOutputTpm = results.FirstOrDefault(r => r.Dimension == QuotaDimension.OutputTpm)?.SuggestedSafeValue,
            RecommendedConcurrency = results.FirstOrDefault(r => r.Dimension == QuotaDimension.Concurrency)?.SuggestedSafeValue,
            KnownRpm = options.KnownRpm,
            KnownTpm = options.KnownTpm,
            Factor = 0.7,
        };

        return new QuotaOutcome
        {
            Results = results,
            Timeline = session.Timeline.ToList(),
            Options = options,
            StartedAt = started,
            FinishedAt = DateTime.Now,
            TotalRequests = session.TotalRequests,
            Cancelled = cancelled,
            Error = error,
            SafeEnvelope = envelope,
        };
    }

    // ------------------------------------------------------------------ 文案 / 单位

    public static string DimensionName(QuotaDimension dimension) => dimension switch
    {
        QuotaDimension.Rpm => Loc.T("RPM（请求/分钟）", "RPM (requests/min)"),
        QuotaDimension.Tpm => Loc.T("TPM（总 token/分钟）", "TPM (total tokens/min)"),
        QuotaDimension.InputTpm => Loc.T("输入 TPM", "Input TPM"),
        QuotaDimension.OutputTpm => Loc.T("输出 TPM", "Output TPM"),
        QuotaDimension.Concurrency => Loc.T("最大并发流", "Max Concurrent Streams"),
        QuotaDimension.Burst => Loc.T("突发限流", "Burst Limit"),
        _ => dimension.ToString(),
    };

    public static string DimensionUnit(QuotaDimension dimension) => dimension switch
    {
        QuotaDimension.Concurrency => Loc.T("路", "streams"),
        QuotaDimension.Rpm => "RPM",
        _ => "TPM",
    };

    public static string BehaviorName(QuotaThrottleBehavior behavior) => behavior switch
    {
        QuotaThrottleBehavior.HardReject => Loc.T("硬拒绝（快速 429）", "Hard reject (fast 429)"),
        QuotaThrottleBehavior.Queue => Loc.T("排队（延迟后 429）", "Queueing (delayed 429)"),
        QuotaThrottleBehavior.Timeout => Loc.T("超时", "Timeout"),
        _ => Loc.T("未触发限流", "No rate limit triggered"),
    };

    // ------------------------------------------------------------------ 探测会话

    private sealed class Session
    {
        private readonly string _baseUrl;
        private readonly string _apiKey;
        private readonly string _model;
        private readonly string _proto;
        private readonly QuotaOptions _options;
        private readonly IProgress<QuotaProgress>? _progress;

        public Session(string baseUrl, string apiKey, string model, string proto,
            QuotaOptions options, IProgress<QuotaProgress>? progress)
        {
            _baseUrl = baseUrl;
            _apiKey = apiKey;
            _model = model;
            _proto = proto;
            _options = options;
            _progress = progress;
        }

        public readonly Stopwatch Clock = Stopwatch.StartNew();
        public readonly List<QuotaTimelineEntry> Timeline = new();
        public int TotalRequests;
        public int DimensionIndex;
        public int DimensionCount;
        public double? ObservedRpm;
        public double? ObservedTpm;

        private int Budget => Math.Max(1, _options.MaxRequestsPerProbe);

        public async Task<QuotaDimensionResult> RunDimensionAsync(QuotaDimension dimension, CancellationToken ct)
        {
            return dimension switch
            {
                QuotaDimension.Rpm => await RunRateDimensionAsync(dimension, ShortPrompt(),
                    Math.Max(1, _options.OutputTokens), _options.InputTokens, _options.OutputTokens,
                    90, _options.RampHoldSeconds, ct).ConfigureAwait(false),
                QuotaDimension.Tpm => await RunRateDimensionAsync(dimension, FillerPrompt(_options.InputTokens),
                    Math.Max(1, _options.OutputTokens), _options.InputTokens, _options.OutputTokens,
                    120, _options.RampHoldSeconds, ct).ConfigureAwait(false),
                QuotaDimension.InputTpm => await RunRateDimensionAsync(dimension, FillerPrompt(_options.InputTokens),
                    Math.Max(1, _options.OutputTokens), _options.InputTokens, _options.OutputTokens,
                    120, _options.RampHoldSeconds, ct).ConfigureAwait(false),
                QuotaDimension.OutputTpm => await RunRateDimensionAsync(dimension, LongOutputPrompt(),
                    OutputHeavyTokens(), 16, OutputHeavyTokens(), 180, _options.RampHoldSeconds, ct)
                    .ConfigureAwait(false),
                QuotaDimension.Concurrency => await RunConcurrencyDimensionAsync(
                    LongOutputPrompt(), OutputHeavyTokens(), 16, OutputHeavyTokens(), 180, ct).ConfigureAwait(false),
                QuotaDimension.Burst => await RunBurstAsync(ct).ConfigureAwait(false),
                _ => throw new ArgumentOutOfRangeException(nameof(dimension)),
            };
        }

        private async Task<QuotaDimensionResult> RunBurstAsync(CancellationToken ct)
        {
            var result = await RunRateDimensionAsync(QuotaDimension.Burst, ShortPrompt(),
                Math.Max(1, _options.OutputTokens), _options.InputTokens, _options.OutputTokens,
                90, _options.RampHoldSeconds, ct).ConfigureAwait(false);
            var peakTpm = result.Stages.Where(s => !s.Tripped).Select(s => s.PeakTpm).DefaultIfEmpty(0).Max();
            var note = result.First429Value is null
                ? Loc.T("快速爬升期间未触发 429。", "No 429 triggered during the fast ramp.")
                : ObservedTpm is > 0 && peakTpm < ObservedTpm * 0.8
                    ? Loc.F("在约 {0:N0} TPM（低于稳态 TPM 上限 {1:N0}）即触发 429，疑似突发桶（burst）限流。",
                        "429 triggered at about {0:N0} TPM (below the steady-state TPM cap of {1:N0}), suggesting a burst bucket limit.",
                        peakTpm, ObservedTpm)
                    : Loc.T("触发 429 时的 token 速率接近稳态 TPM 上限，更可能是持续速率限流而非突发桶。",
                        "The token rate at 429 is close to the steady-state TPM cap, more likely sustained rate limiting than a burst bucket.");
            return result with { Note = string.IsNullOrWhiteSpace(result.Note) ? note : result.Note + " " + note };
        }

        private async Task<QuotaDimensionResult> RunRateDimensionAsync(
            QuotaDimension dimension, string prompt, int maxTokens, int expectedIn, int expectedOut,
            int timeoutSec, int holdSeconds, CancellationToken ct)
        {
            var levels = BuildRateLadder(_options.StartRate, _options.MaxRate);
            var stages = new List<StageRun>();
            var used = 0;
            var perLevel = Math.Max(2, Budget / Math.Max(1, levels.Count));

            for (var li = 0; li < levels.Count; li++)
            {
                ct.ThrowIfCancellationRequested();
                var rate = levels[li];
                var remaining = Budget - used;
                if (remaining < 1) break;

                var byHold = (int)Math.Ceiling(rate * Math.Max(1, holdSeconds));
                var count = Math.Clamp(Math.Min(perLevel, Math.Max(2, byHold)), 1, remaining);

                _progress?.Report(new QuotaProgress(dimension, DimensionIndex, DimensionCount,
                    Loc.F("{0} · {1:0.#} req/s", "{0} · {1:0.#} req/s", DimensionName(dimension), rate), li + 1, levels.Count));

                var stage = await RunRateStageAsync(rate, count, prompt, maxTokens,
                    expectedIn, expectedOut, timeoutSec, ct).ConfigureAwait(false);
                used += count;
                TotalRequests += count;
                stages.Add(stage);
                AddTimeline(dimension, SummarizeStage(stage));

                if (IsTripped(stage) && _options.StopOnFirst429) break;
                await CoolDownAsync(ct).ConfigureAwait(false);
            }

            return BuildResult(dimension, stages);
        }

        private async Task<QuotaDimensionResult> RunConcurrencyDimensionAsync(
            string prompt, int maxTokens, int expectedIn, int expectedOut, int timeoutSec, CancellationToken ct)
        {
            var levels = BuildConcurrencyLadder(_options.MaxConcurrent);
            var stages = new List<StageRun>();
            var used = 0;

            for (var i = 0; i < levels.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var n = levels[i];
                if (Budget - used < n) break;

                _progress?.Report(new QuotaProgress(QuotaDimension.Concurrency, DimensionIndex, DimensionCount,
                    Loc.F("并发 {0} 路", "{0} concurrent streams", n), i + 1, levels.Count));

                var stage = await RunConcurrencyStageAsync(n, prompt, maxTokens,
                    expectedIn, expectedOut, timeoutSec, ct).ConfigureAwait(false);
                used += n;
                TotalRequests += n;
                stages.Add(stage);
                AddTimeline(QuotaDimension.Concurrency, SummarizeStage(stage));

                if (IsTripped(stage) && _options.StopOnFirst429) break;
                await CoolDownAsync(ct).ConfigureAwait(false);
            }

            return BuildResult(QuotaDimension.Concurrency, stages);
        }

        private async Task<StageRun> RunRateStageAsync(double rate, int count, string prompt,
            int maxTokens, int expectedIn, int expectedOut, int timeoutSec, CancellationToken ct)
        {
            var stage = new StageRun
            {
                Pressure = rate,
                Label = $"{rate:0.#} req/s",
                ExpectedIn = expectedIn,
                ExpectedOut = expectedOut,
                StartedAt = Clock.Elapsed.TotalSeconds,
            };

            var interval = 1000.0 / Math.Max(0.1, rate);
            var sw = Stopwatch.StartNew();
            using var gate = new SemaphoreSlim(Math.Max(1, _options.MaxConcurrent));
            var tasks = new List<Task>(count);

            for (var i = 0; i < count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var wait = interval * i - sw.Elapsed.TotalMilliseconds;
                if (wait > 0) await Task.Delay(TimeSpan.FromMilliseconds(wait), ct).ConfigureAwait(false);

                stage.Issued++;
                var text = PromptWithNonce(prompt);
                tasks.Add(Task.Run(async () =>
                {
                    await gate.WaitAsync(ct).ConfigureAwait(false);
                    try
                    {
                        var result = await SendAsync(text, maxTokens, timeoutSec, ct).ConfigureAwait(false);
                        lock (stage.Results) stage.Results.Add(result);
                    }
                    finally
                    {
                        gate.Release();
                    }
                }, ct));
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
            // interval 是毫秒，折算成秒后再算每分钟速率
            stage.IssueSeconds = Math.Max(0.2, interval * Math.Max(1, count - 1) / 1000.0);
            stage.DurationSeconds = Math.Max(0.2, sw.Elapsed.TotalSeconds);
            return stage;
        }

        private async Task<StageRun> RunConcurrencyStageAsync(int n, string prompt, int maxTokens,
            int expectedIn, int expectedOut, int timeoutSec, CancellationToken ct)
        {
            var stage = new StageRun
            {
                Pressure = n,
                Label = Loc.F("并发 {0} 路", "{0} concurrent streams", n),
                ExpectedIn = expectedIn,
                ExpectedOut = expectedOut,
                Issued = n,
                StartedAt = Clock.Elapsed.TotalSeconds,
            };

            var sw = Stopwatch.StartNew();
            var tasks = Enumerable.Range(0, n).Select(async _ =>
            {
                var result = await SendAsync(PromptWithNonce(prompt), maxTokens, timeoutSec, ct).ConfigureAwait(false);
                lock (stage.Results) stage.Results.Add(result);
            }).ToList();

            await Task.WhenAll(tasks).ConfigureAwait(false);
            stage.IssueSeconds = Math.Max(0.2, sw.Elapsed.TotalSeconds);
            stage.DurationSeconds = stage.IssueSeconds;
            return stage;
        }

        public async Task<StreamResult> SendAsync(string prompt, int maxTokens, int timeoutSec, CancellationToken ct)
        {
            try
            {
                return await ApiClient.StreamOnceAsync(_baseUrl, _apiKey, _model, _proto,
                    prompt, "", maxTokens, timeoutSec, null, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                return new StreamResult { Model = _model, Error = ex.Message };
            }
        }

        private async Task CoolDownAsync(CancellationToken ct)
        {
            if (_options.CooldownMs > 0)
                await Task.Delay(_options.CooldownMs, ct).ConfigureAwait(false);
        }

        private void AddTimeline(QuotaDimension dimension, QuotaStageResult stage)
        {
            var outcome = stage.Throttled > 0
                ? $"429×{stage.Throttled}"
                : stage.Timeouts > 0
                    ? Loc.F("超时×{0}", "Timeout×{0}", stage.Timeouts)
                    : Loc.F("{0}/{1} 成功", "{0}/{1} ok", stage.Success, stage.Issued);
            var status = stage.Throttled > 0 ? 429 : stage.Timeouts > 0 ? 0 : 200;
            Timeline.Add(new QuotaTimelineEntry(Clock.Elapsed.TotalSeconds, dimension,
                stage.Label, outcome, status, stage.AvgLatencyMs));
        }

        public string ShortPrompt()
            => "请只回复 OK。";

        private string LongOutputPrompt()
            => "请连续输出一段不少于 300 字的说明，直接输出正文，不要标题、不要换行。";

        private int OutputHeavyTokens() => Math.Max(_options.OutputTokens, 512);

        private static string FillerPrompt(int tokens)
        {
            const string unit = "这是用于配额探测的填充文本，用于构造稳定的输入 token 规模。";
            var target = Math.Max(32, tokens * 3 / 2);
            var sb = new StringBuilder(target + unit.Length);
            while (sb.Length < target) sb.Append(unit);
            return "请阅读以下材料并只回复 OK：\n" + sb.ToString(0, target);
        }

        private static string PromptWithNonce(string prompt)
            => $"【请求标识 {Guid.NewGuid():N}】\n" + prompt;
    }

    private sealed class StageRun
    {
        public double Pressure { get; init; }
        public string Label { get; init; } = "";
        public int ExpectedIn { get; init; }
        public int ExpectedOut { get; init; }
        public int Issued { get; set; }
        public double IssueSeconds { get; set; }
        public double DurationSeconds { get; set; }
        public double StartedAt { get; init; }
        public List<StreamResult> Results { get; } = new();
    }

    // ------------------------------------------------------------------ 结果归并

    private static QuotaDimensionResult BuildResult(QuotaDimension dimension, List<StageRun> stages)
    {
        var summaries = stages.Select(SummarizeStage).ToList();
        var trippedRuns = stages.Where(IsTripped).ToList();
        var tripIndex = stages.FindIndex(IsTripped);

        double? lastSuccess = null;
        for (var i = 0; i < stages.Count; i++)
        {
            if (IsTripped(stages[i])) continue;
            if (summaries[i].Success <= 0) continue;
            if (dimension == QuotaDimension.Concurrency && summaries[i].Success < stages[i].Issued) continue;
            var metric = MetricOf(dimension, stages[i], summaries[i]);
            if (metric > 0 && (lastSuccess is null || metric > lastSuccess)) lastSuccess = metric;
        }

        double? first429 = null;
        if (tripIndex >= 0)
            first429 = dimension == QuotaDimension.Concurrency
                ? stages[tripIndex].Pressure
                : TargetMetric(dimension, stages[tripIndex]);

        var count429 = stages.Sum(s => s.Results.Count(IsThrottle));
        var countTimeout = stages.Sum(s => s.Results.Count(IsTimeout));

        var behavior = QuotaThrottleBehavior.NotTriggered;
        string? retryAfter = null;
        if (trippedRuns.Count > 0)
        {
            var okLatency = stages.SelectMany(s => s.Results)
                .Where(r => r.Ok && (r.HeadersAt ?? r.Elapsed) is > 0)
                .Select(r => r.HeadersAt ?? r.Elapsed ?? 0)
                .DefaultIfEmpty(0)
                .Average();
            behavior = ClassifyBehavior(trippedRuns[0].Results, okLatency);
            retryAfter = trippedRuns.SelectMany(s => s.Results)
                .Where(IsThrottle)
                .Select(r => ParseRetryAfter(r.Error))
                .FirstOrDefault(x => !string.IsNullOrEmpty(x));
        }

        var note = BuildNote(dimension, stages, summaries, lastSuccess, tripIndex, count429, countTimeout);

        return new QuotaDimensionResult
        {
            Dimension = dimension,
            Stages = summaries,
            LastSuccessValue = lastSuccess,
            First429Value = first429,
            Count429 = count429,
            CountTimeout = countTimeout,
            Behavior = behavior,
            RetryAfter = retryAfter,
            Note = note,
        };
    }

    private static QuotaStageResult SummarizeStage(StageRun stage)
    {
        var results = stage.Results;
        var ok = results.Where(r => r.Ok).ToList();
        var throttled = results.Count(IsThrottle);
        var timeouts = results.Count(IsTimeout);
        var usageReported = ok.Any(r => r.PromptTokens.HasValue);

        long inTokens = usageReported
            ? ok.Sum(r => (long)(r.PromptTokens ?? 0))
            : (long)stage.ExpectedIn * ok.Count;
        long outTokens = usageReported
            ? ok.Sum(r => (long)(r.CompletionTokens ?? r.Tokens ?? 0))
            : (long)stage.ExpectedOut * ok.Count;

        var duration = Math.Max(0.2, stage.DurationSeconds);
        var latency = results
            .Where(r => (r.HeadersAt ?? r.Elapsed) is > 0)
            .Select(r => r.HeadersAt ?? r.Elapsed ?? 0)
            .DefaultIfEmpty(0)
            .Average();

        return new QuotaStageResult
        {
            Pressure = stage.Pressure,
            Label = stage.Label,
            Issued = stage.Issued,
            Success = ok.Count,
            Throttled = throttled,
            Timeouts = timeouts,
            AvgLatencyMs = latency,
            // 与 TPM 使用同一个墙钟窗口，代表实际完成速率，而不是发起窗口
            PeakRpm = ok.Count * 60.0 / duration,
            PeakTpm = (inTokens + outTokens) * 60.0 / duration,
            PeakInputTpm = inTokens * 60.0 / duration,
            PeakOutputTpm = outTokens * 60.0 / duration,
            AvgStreamTps = ok
                .Select(r => r.Tps ?? ((r.CompletionTokens ?? r.Tokens ?? 0) /
                                       Math.Max(0.001, (r.Elapsed ?? 0) / 1000.0)))
                .Where(v => v > 0)
                .DefaultIfEmpty(0)
                .Average(),
            UsageReported = usageReported,
        };
    }

    private static double MetricOf(QuotaDimension dimension, StageRun stage, QuotaStageResult summary) => dimension switch
    {
        QuotaDimension.Rpm or QuotaDimension.Burst => summary.PeakRpm,
        QuotaDimension.Tpm => summary.PeakTpm,
        QuotaDimension.InputTpm => summary.PeakInputTpm,
        QuotaDimension.OutputTpm => summary.PeakOutputTpm,
        QuotaDimension.Concurrency => stage.Pressure,
        _ => summary.PeakRpm,
    };

    private static double TargetMetric(QuotaDimension dimension, StageRun stage) => dimension switch
    {
        QuotaDimension.Rpm or QuotaDimension.Burst => stage.Pressure * 60.0,
        QuotaDimension.Tpm => stage.Pressure * (stage.ExpectedIn + stage.ExpectedOut) * 60.0,
        QuotaDimension.InputTpm => stage.Pressure * stage.ExpectedIn * 60.0,
        QuotaDimension.OutputTpm => stage.Pressure * stage.ExpectedOut * 60.0,
        QuotaDimension.Concurrency => stage.Pressure,
        _ => stage.Pressure * 60.0,
    };

    private static string BuildNote(QuotaDimension dimension, List<StageRun> stages,
        List<QuotaStageResult> summaries, double? lastSuccess, int tripIndex, int count429, int countTimeout)
    {
        if (stages.Count == 0)
            return Loc.T("未执行（请求预算不足或被取消）。", "Not run (insufficient request budget or cancelled).");

        var sb = new StringBuilder();
        if (Loc.IsEnglish)
        {
            sb.Append(Loc.F("{0} levels in total, {1} total 429", "{0} levels in total, {1} total 429", stages.Count, count429));
            if (countTimeout > 0) sb.Append(Loc.F(", {0} timeout(s)", ", {0} timeout(s)", countTimeout));
            sb.Append('.');
            if (lastSuccess is null)
                sb.Append(Loc.T("所有档位均未成功，无法给出安全值。", "No level succeeded; no safe value can be given."));
            var enTokenDimension = dimension is QuotaDimension.Tpm or QuotaDimension.InputTpm or QuotaDimension.OutputTpm;
            if (tripIndex >= 0 && enTokenDimension && !summaries[tripIndex].UsageReported)
                sb.Append(Loc.T("服务端未返回 usage，token 指标按请求规模估算。", "The server did not return usage; token metrics are estimated from request size."));
            var enErrors = stages.SelectMany(s => s.Results)
                .Where(r => r.Error is not null)
                .Select(r => ApiClient.ErrorKindDisplay(ApiClient.ClassifyError(r.Error, r.StatusCode)))
                .Distinct()
                .ToList();
            if (enErrors.Count > 0)
                sb.Append("Error types: ").Append(string.Join(", ", enErrors)).Append('.');
        }
        else
        {
            sb.Append($"共 {stages.Count} 档，累计 429 {count429} 次");
            if (countTimeout > 0) sb.Append($"，超时 {countTimeout} 次");
            sb.Append('。');

            if (lastSuccess is null)
                sb.Append("所有档位均未成功，无法给出安全值。");

            var tokenDimension = dimension is QuotaDimension.Tpm or QuotaDimension.InputTpm or QuotaDimension.OutputTpm;
            if (tripIndex >= 0 && tokenDimension && !summaries[tripIndex].UsageReported)
                sb.Append("服务端未返回 usage，token 指标按请求规模估算。");

            var errors = stages.SelectMany(s => s.Results)
                .Where(r => r.Error is not null)
                .Select(r => ApiClient.ErrorKindDisplay(ApiClient.ClassifyError(r.Error, r.StatusCode)))
                .Distinct()
                .ToList();
            if (errors.Count > 0)
                sb.Append("错误类型：").Append(string.Join("、", errors)).Append('。');
        }

        return sb.ToString();
    }

    private static QuotaThrottleBehavior ClassifyBehavior(List<StreamResult> results, double baselineMs)
    {
        if (results.Any(IsTimeout)) return QuotaThrottleBehavior.Timeout;
        var throttled = results.Where(IsThrottle).ToList();
        if (throttled.Count == 0) return QuotaThrottleBehavior.NotTriggered;

        var latency = throttled
            .Where(r => r.HeadersAt.HasValue)
            .Select(r => r.HeadersAt!.Value)
            .DefaultIfEmpty(0)
            .Average();
        var queueThreshold = Math.Max(2000, baselineMs * 3);
        if (latency > 0 && latency > queueThreshold) return QuotaThrottleBehavior.Queue;
        return QuotaThrottleBehavior.HardReject;
    }

    private static readonly Regex RetryAfterRegex = new(
        @"retry[-\s_]*after[^0-9]{0,12}(\d+(?:\.\d+)?)\s*(ms|s|secs?|seconds?|秒|毫秒)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RetryInRegex = new(
        @"retry\s+in\s+(\d+(?:\.\d+)?)\s*(ms|s|secs?|seconds?|秒|毫秒)?",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SecondsLaterRegex = new(
        @"(\d+(?:\.\d+)?)\s*(?:seconds?|秒)\s*(?:后|later)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static string? ParseRetryAfter(string? error)
    {
        if (string.IsNullOrEmpty(error)) return null;
        var match = RetryAfterRegex.Match(error);
        if (!match.Success) match = RetryInRegex.Match(error);
        if (!match.Success) match = SecondsLaterRegex.Match(error);
        if (!match.Success) return null;

        var number = match.Groups[1].Value;
        var unit = match.Groups[2].Success ? match.Groups[2].Value.ToLowerInvariant() : "s";
        var isMs = unit is "ms" or "毫秒";
        return isMs ? $"{number}ms" : $"{number}s";
    }

    private static bool IsThrottle(StreamResult result)
    {
        if (result.StatusCode == 429) return true;
        var error = result.Error;
        if (string.IsNullOrEmpty(error)) return false;
        return error.Contains("429", StringComparison.Ordinal)
               || error.Contains("rate limit", StringComparison.OrdinalIgnoreCase)
               || error.Contains("too many requests", StringComparison.OrdinalIgnoreCase)
               || error.Contains("限流", StringComparison.Ordinal)
               || error.Contains("额度", StringComparison.Ordinal)
               || error.Contains("quota", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTimeout(StreamResult result)
    {
        var error = result.Error;
        if (string.IsNullOrEmpty(error)) return false;
        return error.Contains("超时", StringComparison.Ordinal)
               || error.Contains("timeout", StringComparison.OrdinalIgnoreCase)
               || error.Contains("timed out", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsTripped(StageRun stage)
        => stage.Results.Any(IsThrottle) || stage.Results.Any(IsTimeout);

    // ------------------------------------------------------------------ 阶梯构造

    private static List<double> BuildRateLadder(double start, double max)
    {
        start = Math.Max(0.5, start);
        max = Math.Max(start, max);
        var levels = new List<double>();
        for (var rate = start; rate < max * 0.999; rate *= 2)
            levels.Add(Math.Min(rate, max));
        levels.Add(max);
        return levels.Distinct().ToList();
    }

    private static List<int> BuildConcurrencyLadder(int maxConcurrent)
    {
        var max = Math.Clamp(maxConcurrent, 1, 1024);
        if (max <= 2) return new List<int> { max };
        var levels = new List<int>();
        for (var n = 2; n < max; n *= 2) levels.Add(n);
        levels.Add(max);
        return levels.Distinct().ToList();
    }
}
