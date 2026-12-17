namespace MultimodalTool.Core;

/// <summary>
/// 人员场景画像：按“活跃用户”的需求折算可服务人数。
/// ActiveUserRpm 是活跃用户人均请求/分；忙时并不会所有人都同时活跃，用 ActiveRatio 表示；
/// PeakFactor 表示活跃用户里同时发起请求的峰值倍数。
/// </summary>
public sealed record CustomerScenario(
    string Key,
    string Name,
    double InputTokens,
    double OutputTokens,
    double AvgRequestSeconds,
    double ActiveUserRpm,
    double ActiveRatio,
    double PeakFactor,
    double TargetStreamTps = 12,
    double CacheHitRate = 0.4)
{
    /// <summary>按 8 小时工作制折算的活跃用户人均请求/日，用于报告展示。</summary>
    public double RequestsPerActiveUserPerDay => ActiveUserRpm * 8 * 60;

    /// <summary>按 8 小时工作制折算的注册用户人均请求/日（含忙时活跃比例）。</summary>
    public double RequestsPerRegisteredUserPerDay => ActiveUserRpm * ActiveRatio * 8 * 60;
}

/// <summary>分输入档爬坡的结果：一个输入档的最后健康档、首错档和持续失败点。</summary>
public sealed record AssessmentBucket(
    string Key,
    string Name,
    int InputTokens,
    int MaxTokens,
    IReadOnlyList<LevelResult> Levels,
    LevelResult? LastHealthy,
    LevelResult? FirstFailure,
    LevelResult? SustainedFailure,
    string StopReason,
    double SafeConcurrency,
    double SafeRpm,
    double? SafeTpm,
    double? PrefillTps,
    double? DecodeTps)
{
    /// <summary>该输入档每一档的逐档快照，报告第三节按输入档折叠展示。</summary>
    public IReadOnlyList<AssessmentLevelSnapshot> Snapshots { get; init; } =
        Array.Empty<AssessmentLevelSnapshot>();
}

/// <summary>一组使用强度下的全场景容量，用于报告矩阵。</summary>
public sealed record ScenarioBand(
    string Label,
    double Factor,
    IReadOnlyList<ScenarioCapacity> Capacities);

/// <summary>某个人员场景的可服务人数、目标反算需求与瓶颈。</summary>
public sealed record ScenarioCapacity(
    CustomerScenario Scenario,
    double MaxRegisteredUsers,
    double MaxActiveUsers,
    string Bottleneck,
    string BottleneckSource,
    bool PrefillMatched,
    double RequiredRpmPerRegistered,
    double RequiredTpmPerRegistered,
    double RequiredConcurrencyPerRegistered,
    double TargetUsers,
    double TargetRpm,
    double TargetTpm,
    double TargetConcurrency,
    double TargetInputTps,
    double TargetOutputTps,
    double ThroughputUsers = 0);

/// <summary>主要瓶颈的具体说明：是什么、当前多少、提升后大概改善多少。</summary>
public sealed record BottleneckDetail(
    string Kind,
    string Source,
    string CurrentValue,
    string Unit,
    string SuggestedTarget,
    string ExpectedEffect,
    string Action);

/// <summary>报告里展示的一条指标解释：高了意味着什么、低了意味着什么。</summary>
public sealed record AssessmentMetric(
    string Layer,
    string Name,
    string Value,
    string Unit,
    string HighMeans,
    string LowMeans);

/// <summary>可选的配额探测快照（来自配额与限流画像）。</summary>
public sealed record AssessmentQuotaSnapshot(
    double? Rpm,
    double? Tpm,
    double? InputTpm,
    double? OutputTpm,
    double? Concurrency);

/// <summary>NVIDIA GenAI-Perf / AIPerf 风格的严格分位数指标。</summary>
public sealed record StrictMetrics(
    double? TtstP50, double? TtstP90, double? TtstP99,
    double? TtfaP50, double? TtfaP90, double? TtfaP99,
    double? ItlP50, double? ItlP90, double? ItlP99,
    double? LatencyP50, double? LatencyP90, double? LatencyP99,
    double? LatencyMin, double? LatencyMax, double? LatencyStd,
    double? SuccessLatencyP50, double? SuccessLatencyP90, double? SuccessLatencyP99,
    double? DecodeDurationP50, double? DecodeDurationP90, double? DecodeDurationP99,
    double? FullDecodeDurationP50, double? FullDecodeDurationP90, double? FullDecodeDurationP99,
    double? TtftMin, double? TtftMax, double? TtftStd,
    double? E2eTpsP50, double? E2eTpsP90, double? E2eTpsP99,
    double? FullResponseTpsP50, double? FullResponseTpsP90, double? FullResponseTpsP99,
    double? OutputLenStd);

/// <summary>评估阶梯中某一档的实测快照，用于解释“安全并发”是怎么选出来的。</summary>
public sealed record AssessmentLevelSnapshot(
    double Concurrency,
    int Planned,
    int Success,
    double SuccessRate,
    int Throttled,
    double? TtftP95,
    double? TpsP50,
    double? OutputLenP50,
    double? OutputLenP90,
    double? OutputLenP99,
    double? AvgInflight,
    double? TpsChangePct,
    string Verdict,
    string Health,
    string ErrorSummary,
    StrictMetrics? Strict,
    int TtftSloMs,
    double GoodRate,
    bool IsSelected);

/// <summary>一次“模型服务能力评估”的结果。</summary>
public sealed record ServiceAssessment(
    string Endpoint,
    string Model,
    string Protocol,
    DateTime At,
    int LevelCount,
    double HealthyConcurrency,
    string SafeConcurrencyBasis,
    IReadOnlyList<AssessmentLevelSnapshot> LevelSnapshots,
    int TargetUsers,
    string PrimaryScenario,
    string UsageIntensity,
    double UsageIntensityFactor,
    string TestLoadName,
    int TestInputTokens,
    int TestMaxTokens,
    double ContractRpm,
    double? ContractTpm,
    double? ContractConcurrency,
    double RpmLimit,
    double? TpmLimit,
    double ConcurrencyLimit,
    double? PrefillLimit,
    double? DecodeLimit,
    double MeasuredRpm,
    double? MeasuredTpm,
    double? MeasuredOutputTpm,
    double? MeasuredInputTps,
    double? MeasuredOutputTps,
    double SafeConcurrency,
    double SafeRpm,
    double? SafeTpm,
    double MeasuredConcurrency,
    double? PrefillCapacityTps,
    double? DecodeCapacityTps,
    double CoincidenceFactor,
    double AvgInputTokens,
    double AvgOutputTokens,
    double? OutputLenP50,
    double? OutputLenP90,
    double? OutputLenP99,
    double? OutputLenMax,
    StrictMetrics? Strict,
    string CacheMode,
    double CacheHitRate,
    double CacheReadCost,
    double? CachePrefillMultiplier,
    IReadOnlyList<ScenarioCapacity>? CacheScenarios,
    double? MeasuredCacheHitRate,
    bool InputTokensEstimated,
    int ExpectedInputTokens,
    double? PrefillDecodeDemandRatio,
    double? PrefillDecodeCapacityRatio,
    double? TtftP50,
    double? TtftP90,
    double? TtftP95,
    double? TpotP50,
    double? SingleStreamTpsP50,
    double? SingleStreamTpsP95,
    double? AvgInflight,
    double? DurationP90,
    double ErrorRate,
    int Throttled,
    double? QuotaRpm,
    double? QuotaTpm,
    double? QuotaConcurrency,
    BottleneckDetail? BottleneckDetail,
    IReadOnlyList<ScenarioCapacity> Scenarios,
    IReadOnlyList<AssessmentBucket> Buckets,
    IReadOnlyList<ScenarioBand> ScenarioBands,
    IReadOnlyList<int> TargetBands,
    IReadOnlyList<AssessmentMetric> Metrics,
    string Headline,
    string PrimaryBottleneck,
    string TestConditions,
    string? Warning);
