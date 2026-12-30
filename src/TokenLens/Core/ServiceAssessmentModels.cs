namespace MultimodalTool.Core;

/// <summary>
/// 人员场景画像：按“活跃用户”的需求折算可服务人数。
/// ActiveUserRpm 是活跃用户人均请求/分；忙时并不会所有人都同时活跃，用 ActiveRatio 表示；
/// PeakFactor 表示活跃用户里同时发起请求的峰值倍数。
/// TtftSloMs 是该场景业务侧可接受的首 Token P95 上限（毫秒），用于把体验纳入容量折算。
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
    double CacheHitRate = 0.4,
    double TtftSloMs = 2000)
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
    /// <summary>因小样本偶发 429 提前终止、结果低置信；仅作参考，不参与最紧场景与首要瓶颈判定。</summary>
    public bool LowConfidence { get; init; }
    /// <summary>低置信判定说明（建议复测）。</summary>
    public string ConfidenceNote { get; init; } = "";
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
    double ThroughputUsers = 0)
{
    /// <summary>是否有与场景输入量级匹配的测试输入档；false 表示“未验证”。</summary>
    public bool BucketMatched { get; init; } = true;
    /// <summary>是否存在满足该场景 TTFT SLO 的健康测试档；false 时人数按 0 计。</summary>
    public bool TtftSloMet { get; init; } = true;
    /// <summary>该场景的 TTFT P95 容忍上限（毫秒）。</summary>
    public double TtftSloMs { get; init; }
    /// <summary>该场景实际采用的 SLO 合格档并发（未乘安全系数）。</summary>
    public int? SloLevelConcurrency { get; init; }
    /// <summary>该场景 SLO 合格档的成功样本数。</summary>
    public int? SloLevelSamples { get; init; }
    /// <summary>该场景 SLO 合格档乘以安全系数后的可用并发。</summary>
    public double? SloSafeConcurrency { get; init; }
    /// <summary>匹配到的测试输入档名称和标称输入规模。</summary>
    public string BucketName { get; init; } = "";
    public int BucketInputTokens { get; init; }
    /// <summary>该场景折算实际使用的各项上限（均为已乘安全系数/折算后的值）。</summary>
    public double? RpmLimit { get; init; }
    public double? TpmLimit { get; init; }
    public double? ConcurrencyLimit { get; init; }
    public double? PrefillLimit { get; init; }
    public double? DecodeLimit { get; init; }
    /// <summary>该场景 SLO 合格档的实测输入/输出吞吐，用于判断 TPM 瓶颈先卡哪一侧。</summary>
    public double? MeasuredInputTps { get; init; }
    public double? MeasuredOutputTps { get; init; }
    public double? MeasuredAvgInputTokens { get; init; }
    public double? MeasuredAvgOutputTokens { get; init; }
    public double? MeasuredAvgInflight { get; init; }
    /// <summary>SLO 未达标时，健康档里观察到的最低 TTFT P95（毫秒）。</summary>
    public double? LowestTtftP95Ms { get; init; }
    /// <summary>匹配输入档低置信（小样本限流提前终止）；人数仅作参考，不参与最紧场景判定。</summary>
    public bool LowConfidence { get; init; }
    /// <summary>低置信判定说明（建议复测）。</summary>
    public string ConfidenceNote { get; init; } = "";
    /// <summary>热缓存模式下该场景的内置缓存命中率（输入 token 中缓存读取的占比，0..1）；冷缓存为 null。</summary>
    public double? CacheHitRatePreset { get; init; }
    /// <summary>热缓存模式下匹配档实测缓存读取占比（0..1）；供应商未返回缓存字段时为 null。</summary>
    public double? CacheHitRateMeasured { get; init; }
}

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
    bool IsSelected)
{
    /// <summary>按场景/并发查看体验指标时需要的分位与吞吐明细。</summary>
    public double? TtftP50 { get; init; }
    public double? TtftP90 { get; init; }
    public double? TpotP50 { get; init; }
    public double? TpsP95 { get; init; }
    public double? DurationP50 { get; init; }
    public double? DurationP90 { get; init; }
    public double? OutputLenMax { get; init; }
    /// <summary>该档限流/拒绝响应的状态码、Retry-After、限流响应头与响应体片段。</summary>
    public string ThrottleDetail { get; init; } = "";
    /// <summary>该档偶发限流经冷却复测后的说明。</summary>
    public string RetryNote { get; init; } = "";
}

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
    string? Warning)
{
    /// <summary>宣称的 RPM：优先手工填写；留空时为 429 报错中提示的数值（归属可能为分组共享/上游，仅作对照）；都没有为 null。</summary>
    public double? ClaimedRpm { get; init; }
    /// <summary>宣称的 TPM：优先手工填写；留空时为 429 报错中提示的数值；都没有为 null。</summary>
    public double? ClaimedTpm { get; init; }
    /// <summary>宣称 RPM 的来源（手工填写 / 429 提示）。</summary>
    public string ClaimedRpmSource { get; init; } = "";
    /// <summary>宣称 TPM 的来源（手工填写 / 429 提示）。</summary>
    public string ClaimedTpmSource { get; init; } = "";
    /// <summary>429 响应中提示数值的原文摘要（如有）。</summary>
    public string ClaimedLimitEvidence { get; init; } = "";
    /// <summary>本次是否用热缓存口径实测（构造稳定前缀并预热）；false 为冷缓存基线。</summary>
    public bool WarmCache { get; init; }
}
