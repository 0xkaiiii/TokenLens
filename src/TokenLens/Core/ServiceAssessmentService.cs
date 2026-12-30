using System.Globalization;

namespace MultimodalTool.Core;

/// <summary>
/// “模型服务能力评估”的纯计算核心：把并发/速率压测的分档结果，
/// 折算成“安全档容量 + 可服务人数 + 指标解释”。
/// 只做本地计算，不发起网络请求、不引用 UI / Report；所有输入均做 null 安全与除零保护。
/// </summary>
public static class ServiceAssessmentService
{
    private static IReadOnlyList<CustomerScenario> BuildDefaults() => new CustomerScenario[]
    {
        // 输入/输出 token、请求时长、活跃人均 RPM、忙时活跃比例、峰值系数、目标单路速度、缓存命中率、首字等待 P95 容忍上限(ms)
        // 首字等待容忍取值依据：NN/g 0.1s 即时 / 1s 保持心流 / 10s 注意力上限；MLPerf Inference Server 首字等待≤2s、Interactive≤450ms；
        // 代码补全调研（599 名从业者）：85% 要求 token 级≤200ms，仅 15% 接受>400ms，仅 4% 接受语句级>5s；
        // AWS Agentic AI Lens：对话/客服数百 ms～1s，Agent 需流式/进度反馈，多秒可接受。
        new("chat", Loc.T("轻量客服", "Lightweight Support"), 1000, 500, 10, 2.0, 0.9, 1.5, 60, 0.20, 1500),
        new("office", Loc.T("办公助手", "Office Assistant"), 8000, 1000, 30, 0.5, 0.4, 1.5, 60, 0.40, 2000),
        new("rag", Loc.T("知识库问答", "Knowledge Base Q&A"), 16000, 800, 20, 0.5, 0.4, 1.5, 60, 0.25, 3000),
        new("coding", Loc.T("编码助手", "Coding Assistant"), 32000, 2000, 60, 1.0 / 3.0, 0.6, 1.5, 60, 0.75, 5000),
        new("agent", Loc.T("通用 Agent", "General Agent"), 32000, 2000, 120, 0.2, 0.5, 1.5, 60, 0.85, 8000),
        new("longdoc", Loc.T("长文档审阅", "Long-Document Review"), 64000, 2000, 120, 0.1, 0.3, 1.5, 60, 0.35, 15000),
        new("repo", Loc.T("仓库级编码", "Repo-Level Coding"), 128000, 4000, 300, 0.1, 0.2, 1.5, 60, 0.80, 20000),
    };

    /// <summary>内置七套人员场景画像。</summary>
    public static IReadOnlyList<CustomerScenario> DefaultScenarios => BuildDefaults();

    /// <summary>输入档与场景的内置对应关系（与场景能力折算的匹配口径一致），用于热缓存压测选择每档的测试命中率。</summary>
    private static readonly IReadOnlyDictionary<string, string[]> BucketScenarioKeys =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["1k"] = new[] { "chat" },
            ["8k"] = new[] { "office" },
            ["16k"] = new[] { "rag" },
            ["32k"] = new[] { "coding", "agent" },
            ["128k"] = new[] { "repo" },
        };

    /// <summary>场景内置缓存命中率（0..1，输入 token 中缓存读取的占比）。</summary>
    public static double DefaultCacheHitRate(string scenarioKey)
    {
        var scenario = DefaultScenarios.FirstOrDefault(s =>
            string.Equals(s.Key, scenarioKey, StringComparison.OrdinalIgnoreCase));
        return scenario?.CacheHitRate ?? 0;
    }

    /// <summary>
    /// 热缓存压测时单个输入档使用的测试命中率：取该档对应场景内置命中率的平均。
    /// 32K 档同时对应编码助手（75%）与通用 Agent（85%），测试按 80% 构造前缀，
    /// 场景折算时再按各自内置命中率调整。
    /// </summary>
    public static double WarmCacheHitRateForBucket(string bucketKey)
    {
        if (!BucketScenarioKeys.TryGetValue(bucketKey ?? "", out var keys) || keys.Length == 0) return 0;
        return keys.Average(k => DefaultCacheHitRate(k));
    }

    public static ServiceAssessment Build(
        string endpoint, string model, string protocol, DateTime at,
        IReadOnlyList<LevelResult> levels,
        AssessmentQuotaSnapshot? quota = null,
        IReadOnlyList<CustomerScenario>? scenarios = null,
        double safetyFactor = 0.7,
        double contractRpm = 0,
        double? contractTpm = null,
        double? contractConcurrency = null,
        int targetUsers = 1000,
        double intensity = 1.0,
        string intensityLabel = "日常",
        string primaryKey = "coding",
        string cacheMode = "冷缓存（随机 nonce）",
        double cacheHitRate = 0,
        double cacheReadCost = 0.1,
        int expectedInputTokens = 0,
        string testLoadName = "",
        int testInputTokens = 0,
        int testMaxTokens = 0,
        IReadOnlyList<AssessmentBucket>? buckets = null,
        bool useBuiltInCache = true,
        double claimedRpm = 0,
        double? claimedTpm = null,
        bool warmCache = false)
    {
        if (cacheMode == "冷缓存（随机 nonce）")
            cacheMode = Loc.T("冷缓存（随机 nonce）", "Cold cache (random nonce)");
        var list = (levels ?? Array.Empty<LevelResult>())
            .Where(l => l is not null)
            .ToList();
        buckets = (buckets ?? Array.Empty<AssessmentBucket>())
            .Where(b => b is not null)
            .Select(b => b with { Snapshots = BuildSnapshots(b.Levels, b.LastHealthy) })
            .ToList();
        var factor = double.IsFinite(safetyFactor) && safetyFactor > 0
            ? Math.Min(safetyFactor, 1.0)
            : 0.7;
        var intensityFactor = double.IsFinite(intensity) && intensity > 0
            ? intensity
            : 1.0;
        var target = Math.Max(0, targetUsers);
        var contractRpmValue = double.IsFinite(contractRpm) && contractRpm > 0 ? contractRpm : 0;
        double? contractTpmValue = contractTpm is double ct && double.IsFinite(ct) && ct > 0 ? ct : null;
        double? contractConcurrencyValue = contractConcurrency is double cc && double.IsFinite(cc) && cc > 0 ? cc : null;

        // 宣称 RPM / TPM：手工填写优先；留空时从 429 响应里查找；都找不到就留空。
        // 只用于报告里与实测值客观对照，不参与容量折算，也不覆盖实测容量。
        var (hintRpm, hintTpm, hintSource, hintEvidence) = ExtractDeclaredLimits(list, buckets);
        var manualClaimedRpm = double.IsFinite(claimedRpm) && claimedRpm > 0 ? claimedRpm : (double?)null;
        var manualClaimedTpm = claimedTpm is double ctm && double.IsFinite(ctm) && ctm > 0 ? ctm : (double?)null;
        var claimedRpmValue = manualClaimedRpm ?? hintRpm;
        var claimedTpmValue = manualClaimedTpm ?? hintTpm;
        var manualClaimSource = Loc.T("手工填写", "Manual entry");
        var claimedRpmSource = manualClaimedRpm is not null
            ? manualClaimSource
            : hintRpm is not null ? hintSource : "";
        var claimedTpmSource = manualClaimedTpm is not null
            ? manualClaimSource
            : hintTpm is not null ? hintSource : "";

        var selected = SelectSafeLevel(list);
        var snapshots = BuildSnapshots(list, selected);
        var healthyConcurrency = selected is null ? 0 : EffectiveConcurrency(selected);

        // —— 安全档折算（安全值 = 原始值 × factor）——
        double safeConcurrency = 0;
        double safeRpm = 0;
        double? safeTpm = null;
        double measuredRpm = 0;
        double? measuredTpm = null;
        double? measuredOutputTpm = null;
        double? measuredInputTps = null;
        double? measuredOutputTps = null;
        double? ttftP50 = null, ttftP90 = null, ttftP95 = null, tpotP50 = null;
        double? tpsP50 = null, tpsP95 = null;
        double? avgInflight = null, durationP90 = null;
        double errorRate = 0;
        int throttled = 0;
        var inputTokensEstimated = false;

        if (selected is not null)
        {
            var conc = EffectiveConcurrency(selected);
            safeConcurrency = Sanitize(conc) * factor;
            safeRpm = Sanitize(selected.SuccessRpm) * factor;
            safeTpm = selected.Tpm is double tpm ? Sanitize(tpm) * factor : null;

            measuredRpm = Sanitize(selected.SuccessRpm);
            measuredTpm = selected.Tpm;
            measuredOutputTpm = selected.OutputTpm;

            // 有些网关在流式响应里把 input_tokens 报成 0/1；如果和本次负载的预期输入差太多，
            // 用负载本身的输入规模估算，避免 prefill / TPM 被错误压成 0。
            var reportedAvgInput = selected.Success > 0
                ? selected.InputTokens / (double)selected.Success
                : 0;
            inputTokensEstimated = expectedInputTokens > 0 &&
                                   reportedAvgInput < Math.Max(32, expectedInputTokens * 0.5);
            var effectiveInputTokens = inputTokensEstimated
                ? (long)selected.Success * expectedInputTokens
                : selected.InputTokens;
            measuredInputTps = BuildTps(selected, effectiveInputTokens, true);
            measuredOutputTps = BuildTps(selected, selected.OutputTokens, selected.OutputTokens > 0);
            if (inputTokensEstimated && selected.WallMs > 0)
            {
                measuredTpm = (effectiveInputTokens + selected.OutputTokens) * 60000.0 / selected.WallMs;
                safeTpm = measuredTpm * factor;
            }

            // 配额探测只作为报告参考：探测负载和容量阶梯不同，不能直接拿来压实测容量。
            ttftP50 = selected.TtftP50;
            ttftP90 = selected.TtftP90;
            ttftP95 = selected.TtftP95;
            tpotP50 = selected.TpotP50;
            tpsP50 = selected.TpsP50;
            tpsP95 = selected.TpsP95;
            avgInflight = double.IsFinite(selected.AvgInflight) ? selected.AvgInflight : null;
            durationP90 = selected.DurationP90;
            throttled = selected.Throttled;
            errorRate = selected.Planned > 0
                ? 100.0 * Math.Max(0, selected.Planned - selected.Success) / selected.Planned
                : 0;
        }

        var safeBasis = BuildSafeConcurrencyBasis(selected, snapshots, factor, safeConcurrency);

        // —— 有效上限：合同配额优先；没有合同时才用本次实测值 ——
        // RPM/TPM 的“实测安全值”只是本次测试负载下达成的水平，不是服务硬上限；
        // 合同 RPM 1000 时，不应再被本次只跑到 32 路得到的 118 RPM 压住。
        var rpmLimit = contractRpmValue > 0 ? contractRpmValue : safeRpm;
        var tpmLimit = contractTpmValue ?? safeTpm;
        var concurrencyLimit = contractConcurrencyValue is double ccl
            ? (safeConcurrency > 0 ? Math.Min(ccl, safeConcurrency) : ccl)
            : safeConcurrency;
        var rpmSource = contractRpmValue > 0 ? Loc.T("合同 RPM", "Contract RPM") : Loc.T("实测 RPM", "Measured RPM");
        var tpmSource = contractTpmValue is not null ? Loc.T("合同 TPM", "Contract TPM") : Loc.T("实测 TPM", "Measured TPM");
        var concSource = contractConcurrencyValue is not null
            ? Loc.T("合同/实测并发", "Contract/Measured Concurrency")
            : Loc.T("实测安全并发", "Measured safe concurrency");

        // 分相能力按“安全并发 × 单请求 token ÷ 分相时长”估算；不再用配额探测的 Input/Output TPM 压。
        // 输入 token 太少说明本次压测没有真正跑到 prefill，不能拿它当 32K/64K 场景的 prefill 上限。
        var measuredAvgInput = inputTokensEstimated
            ? expectedInputTokens
            : selected is { Success: > 0 } ? selected.InputTokens / (double)selected.Success : 0;
        var measuredAvgOutput = selected is { Success: > 0 }
            ? selected.OutputTokens / (double)selected.Success
            : 0;
        var ttftSeconds = selected?.TtftP50 is double ttft && ttft > 0 ? ttft / 1000.0 : 0;
        var durationSeconds = selected?.DurationP50 is double dur && dur > 0
            ? dur / 1000.0
            : selected is { WallMs: > 0 } ? selected.WallMs / 1000.0 : 0;
        double? prefillCapacity = measuredAvgInput >= 32 && ttftSeconds > 0
            ? safeConcurrency * measuredAvgInput / ttftSeconds
            : null;
        double? decodeCapacity = measuredAvgOutput > 0 && durationSeconds > ttftSeconds
            ? safeConcurrency * measuredAvgOutput / (durationSeconds - ttftSeconds)
            : measuredOutputTps;

        var resolvedScenarios = (scenarios is { Count: > 0 } ? scenarios : DefaultScenarios)
            .Where(s => s is not null)
            .ToList();
        var measuredConcurrency = selected is null ? 0 : EffectiveConcurrency(selected);
        var readCost = double.IsFinite(cacheReadCost) ? Math.Clamp(cacheReadCost, 0, 1) : 0.1;
        var hitRate = double.IsFinite(cacheHitRate) ? Math.Clamp(cacheHitRate, 0, 1) : 0;

        // 分输入档模式下，每个场景只使用“同量级输入档”的实测上限；找不到对应输入档就标为未验证。
        AssessmentBucket? BucketFor(CustomerScenario s)
        {
            if (buckets is not { Count: > 0 }) return null;
            var candidates = buckets
                .Select(b => new
                {
                    Bucket = b,
                    Distance = Math.Abs(Math.Log(Math.Max(1, s.InputTokens) / (double)Math.Max(1, b.InputTokens))),
                })
                .OrderBy(x => x.Distance)
                .ToList();
            if (candidates.Count == 0) return null;
            // 精确落在两个档位几何中点（例如 16K 介于 8K/32K 之间）时不能靠列表顺序任取一个，标为未验证，等待对应输入档实测。
            if (candidates.Count > 1 && Math.Abs(candidates[1].Distance - candidates[0].Distance) < 1e-9)
                return null;
            var bucket = candidates[0].Bucket;
            var ratio = s.InputTokens / (double)Math.Max(1, bucket.InputTokens);
            return ratio is >= 0.5 and <= 2.0 ? bucket : null;
        }

        ScenarioCapacity CapFor(CustomerScenario s, double intensity)
        {
            var bucket = BucketFor(s);
            var hasBuckets = buckets is { Count: > 0 };

            // 有分输入档数据但场景没有同量级输入档：保持“未验证”，不拿别的档硬套。
            if (bucket is null && hasBuckets)
            {
                var unmatchedSource = Loc.T("未验证", "Unverified");
                var unmatched = FoldScenario(s, 0, null, 0, null, null, intensity, target, null, 0,
                    unmatchedSource, unmatchedSource, unmatchedSource);
                return unmatched with
                {
                    BucketMatched = false,
                    TtftSloMet = false,
                    TtftSloMs = s.TtftSloMs,
                };
            }

            // 兼容未提供分输入档的旧调用：沿用主档的吞吐口径。
            if (bucket is null)
            {
                var fallback = FoldScenario(s, rpmLimit, tpmLimit, concurrencyLimit, prefillCapacity, decodeCapacity,
                    intensity, target, measuredOutputTps, measuredAvgInput,
                    rpmSource, tpmSource, concSource);
                return fallback with
                {
                    BucketMatched = true,
                    TtftSloMet = true,
                    TtftSloMs = s.TtftSloMs,
                    SloLevelConcurrency = selected?.Concurrency,
                    SloSafeConcurrency = safeConcurrency,
                    BucketName = testLoadName,
                    BucketInputTokens = testInputTokens,
                    MeasuredInputTps = measuredInputTps,
                    MeasuredOutputTps = measuredOutputTps,
                    MeasuredAvgInputTokens = measuredAvgInput,
                    MeasuredAvgOutputTokens = measuredAvgOutput,
                };
            }

            // 关键：每个场景按自己的首字等待 P95 容忍上限，选该输入档里最后一个满足体验要求的健康档。
            // 只选“无 429/错误且成功率≥99% 的最高档”会把限流前就已经卡顿的档位误当容量上限。
            var sloLevel = SelectSloLevel(bucket.Levels, s);
            var concSourceForScenario = bucket.Name;
            if (sloLevel is null)
            {
                var failed = FoldScenario(s, 0, null, 0, null, null, intensity, target, null, 0,
                    bucket.Name, bucket.Name, concSourceForScenario, "首字等待要求");
                var healthyP95 = bucket.Levels
                    .Where(l => l.Success > 0 && l.Throttled == 0 && l.Failed == 0 && l.SuccessRate >= 99
                                && l.TtftP95 is > 0)
                    .Select(l => l.TtftP95!.Value)
                    .ToList();
                return failed with
                {
                    BucketMatched = true,
                    TtftSloMet = false,
                    TtftSloMs = s.TtftSloMs,
                    BucketName = bucket.Name,
                    BucketInputTokens = bucket.InputTokens,
                    LowestTtftP95Ms = healthyP95.Count > 0 ? healthyP95.Min() : null,
                    LowConfidence = bucket.LowConfidence,
                    ConfidenceNote = bucket.ConfidenceNote ?? "",
                    CacheHitRatePreset = warmCache ? Math.Clamp(s.CacheHitRate, 0, 1) : null,
                };
            }

            var safeConc = Sanitize(sloLevel.Concurrency) * factor;
            var scenarioSafeRpm = Sanitize(sloLevel.SuccessRpm) * factor;
            double? scenarioSafeTpm = sloLevel.Tpm is double scenarioTpm ? Sanitize(scenarioTpm) * factor : null;
            var avgIn = sloLevel.Success > 0
                ? sloLevel.InputTokens / (double)sloLevel.Success
                : bucket.InputTokens;
            var avgOut = sloLevel.Success > 0 ? sloLevel.OutputTokens / (double)sloLevel.Success : 0;
            var sloFilter = sloLevel.TtftP50 is double sloP50 && sloP50 > 0 ? sloP50 : sloLevel.TtftP95;
            var ttftSec = sloFilter is double sloTtft && sloTtft > 0 ? sloTtft / 1000.0 : 0;
            var durSeconds = sloLevel.DurationP50 is double dur && dur > 0
                ? dur / 1000.0
                : sloLevel.WallMs > 0 ? sloLevel.WallMs / 1000.0 : 0;
            double? scenarioPrefill = safeConc > 0 && avgIn >= 32 && ttftSec > 0
                ? safeConc * avgIn / ttftSec
                : null;

            // 场景内置命中率与本次实测缓存读取占比：热缓存模式下两者都记录，供报告对照。
            var cachePreset = warmCache ? Math.Clamp(s.CacheHitRate, 0, 1) : 0;
            double? measuredCacheHit = null;
            if (sloLevel.CacheUsageSamples > 0)
            {
                var cacheDenominator = Math.Max(sloLevel.InputTokens, sloLevel.CachedTokens);
                if (cacheDenominator > 0)
                    measuredCacheHit = Math.Clamp(sloLevel.CachedTokens / (double)cacheDenominator, 0, 1);
            }

            if (scenarioPrefill is double prefillRaw)
            {
                if (warmCache)
                {
                    // 热缓存实测值已经包含本次实际命中的收益：先还原到同一原始 prefill 能力，
                    // 再按该场景内置命中率折算。渠道未返回缓存字段或实测命中为 0 时保守处理、不额外放大。
                    if (measuredCacheHit is > 0)
                    {
                        var measuredMultiplier = (1 - measuredCacheHit.Value) + measuredCacheHit.Value * readCost;
                        var scenarioMultiplier = (1 - cachePreset) + cachePreset * readCost;
                        scenarioPrefill = prefillRaw * measuredMultiplier / Math.Max(1e-6, scenarioMultiplier);
                    }
                }
                else if (useBuiltInCache)
                {
                    var h = Math.Clamp(s.CacheHitRate, 0, 1);
                    scenarioPrefill = prefillRaw / ((1 - h) + h * readCost);
                }
            }
            double? scenarioDecode = safeConc > 0 && avgOut > 0 && durSeconds > ttftSec
                ? safeConc * avgOut / (durSeconds - ttftSec)
                : null;
            var scenarioInputTps = BuildTps(sloLevel, sloLevel.InputTokens, true);
            var scenarioOutputTps = BuildTps(sloLevel, sloLevel.OutputTokens, sloLevel.OutputTokens > 0);
            var capacity = FoldScenario(s, scenarioSafeRpm, scenarioSafeTpm, safeConc, scenarioPrefill, scenarioDecode,
                intensity, target, scenarioOutputTps, avgIn,
                bucket.Name, bucket.Name, concSourceForScenario);
            return capacity with
            {
                BucketMatched = true,
                TtftSloMet = true,
                TtftSloMs = s.TtftSloMs,
                SloLevelConcurrency = sloLevel.Concurrency,
                SloLevelSamples = sloLevel.Success,
                SloSafeConcurrency = safeConc,
                BucketName = bucket.Name,
                BucketInputTokens = bucket.InputTokens,
                MeasuredInputTps = scenarioInputTps,
                MeasuredOutputTps = scenarioOutputTps,
                MeasuredAvgInputTokens = avgIn,
                MeasuredAvgOutputTokens = avgOut,
                MeasuredAvgInflight = sloLevel.AvgInflight,
                LowestTtftP95Ms = sloLevel.TtftP95,
                LowConfidence = bucket.LowConfidence,
                ConfidenceNote = bucket.ConfidenceNote ?? "",
                CacheHitRatePreset = warmCache ? cachePreset : null,
                CacheHitRateMeasured = warmCache ? measuredCacheHit : null,
            };
        }

        var capacities = resolvedScenarios.Select(s => CapFor(s, intensityFactor)).ToList();

        // 自动推演三档使用强度，报告不再让用户单独选一个全局强度。
        var bands = new (string Label, double Factor)[]
        {
            (Loc.T("轻量 0.6×", "Light 0.6×"), 0.6),
            (Loc.T("日常 1.0×", "Daily 1.0×"), 1.0),
            (Loc.T("重度 2.0×", "Heavy 2.0×"), 2.0),
        };
        var scenarioBands = bands.Select(b => new ScenarioBand(
            b.Label, b.Factor,
            resolvedScenarios.Select(s => CapFor(s, b.Factor)).ToList())).ToList();
        var targetBands = target > 0
            ? new[] { target }
            : new[] { 100, 500, 1000, 2000 };

        List<ScenarioCapacity>? cacheScenarios = null;

        // 不再由用户选“报告主场景”：自动取日常强度下“已验证且可服务人数最少”的场景作为最紧场景。
        // 匹配输入档因小样本偶发 429 提前终止（低置信）的场景不参与最紧场景判定，仅在表内标注参考。
        var verified = capacities.Where(c => c.BucketMatched).ToList();
        var trusted = verified.Where(c => !c.LowConfidence).ToList();
        var primaryPool = trusted.Count > 0 ? trusted : verified;
        var primary = primaryPool.Count > 0
            ? primaryPool.OrderBy(c => c.MaxRegisteredUsers).ThenBy(c => c.Scenario.Key).First()
            : capacities.FirstOrDefault();
        var (primaryBottleneck, shortBottleneck) =
            ResolvePrimaryBottleneck(primary, measuredInputTps, measuredOutputTps);

        var headline = BuildHeadline(capacities, shortBottleneck, target);
        var bottleneckDetail = BuildBottleneckDetail(primary);
        var avgInputTokens = inputTokensEstimated
            ? expectedInputTokens
            : selected is { Success: > 0 } ? selected.AvgInputTokens : 0;
        var avgOutputTokens = selected is { Success: > 0 } ? selected.AvgOutputTokens : 0;
        var demandRatio = measuredInputTps is double dit && measuredOutputTps is double dot && dot > 0
            ? dit / dot : (double?)null;
        var capacityRatio = prefillCapacity is double pcap && decodeCapacity is double dcap && dcap > 0
            ? pcap / dcap : (double?)null;
        var metrics = BuildMetrics(
            safeConcurrency, safeRpm, safeTpm, measuredRpm, measuredTpm,
            ttftP50, ttftP90, ttftP95, tpsP50, tpsP95, tpotP50, durationP90,
            avgInflight, errorRate, throttled, measuredInputTps, measuredOutputTps,
            measuredConcurrency, prefillCapacity, decodeCapacity,
            avgInputTokens, avgOutputTokens, cacheMode, demandRatio, capacityRatio);

        var intensityText = string.IsNullOrWhiteSpace(intensityLabel) || intensityLabel == "日常"
            ? Loc.T("日常", "Daily")
            : intensityLabel;
        var testConditions = BuildTestConditions(list, quota, target, intensityText);
        var warning = BuildWarning(list, selected, measuredAvgInput);
        var lowSloSamples = capacities
            .Where(c => c.BucketMatched && c.TtftSloMet && c.SloLevelSamples is > 0 and < 10)
            .Select(c => $"{c.Scenario.Name}（{c.SloLevelSamples}）")
            .ToList();
        if (lowSloSamples.Count > 0)
        {
            var note = Loc.F(
                "体验达标档样本偏少：{0}（<10 个），对应场景人数仅供参考",
                "experience-qualified tiers have few samples: {0} (<10); user counts for those scenarios are for reference only",
                string.Join(Loc.T("、", ", "), lowSloSamples));
            warning = string.IsNullOrWhiteSpace(warning) ? note : warning + Loc.T("；", "; ") + note;
        }
        var lowConfidenceScenarios = capacities
            .Where(c => c.BucketMatched && c.LowConfidence)
            .Select(c => $"{c.Scenario.Name}（{c.BucketName}）")
            .ToList();
        if (lowConfidenceScenarios.Count > 0)
        {
            var note = Loc.F(
                "以下场景匹配的输入档因小样本偶发 429 提前终止（低置信，建议复测）：{0}；对应人数仅作参考，未参与最紧场景与首要瓶颈判定",
                "The matched input tiers for these scenarios stopped early after small-sample sporadic 429s (low confidence; re-test recommended): {0}; their user counts are for reference only and were excluded from the tightest-scenario and primary-bottleneck selection",
                string.Join(Loc.T("、", ", "), lowConfidenceScenarios));
            warning = string.IsNullOrWhiteSpace(warning) ? note : warning + Loc.T("；", "; ") + note;
        }
        if (measuredAvgInput > 0 && resolvedScenarios.Any(s => s.InputTokens > measuredAvgInput * 2))
        {
            var maxScenarioInput = resolvedScenarios.Max(s => s.InputTokens);
            var note = Loc.F(
                "本次压测平均输入约 {0:0} token，小于部分场景（最高 {1:0}），" +
                "这些场景的 prefill 未匹配、未用于折算；建议用对应输入负载复测",
                "Average input in this load test is about {0:0} tokens, smaller than some scenarios (max {1:0}); " +
                "prefill for those scenarios is unmatched and excluded from the conversion; re-test with the matching input load",
                measuredAvgInput, maxScenarioInput);
            warning = string.IsNullOrWhiteSpace(warning) ? note : warning + Loc.T("；", "; ") + note;
        }
        if (inputTokensEstimated)
        {
            var reported = selected?.AvgInputTokens ?? 0;
            var note = Loc.F(
                "供应商返回平均输入仅 {0:0.#} token，已按本次负载约 {1} token 估算 prefill/TPM",
                "The provider returned an average input of only {0:0.#} tokens; prefill/TPM was estimated using the load's ~{1} tokens",
                reported, expectedInputTokens);
            warning = string.IsNullOrWhiteSpace(warning) ? note : warning + Loc.T("；", "; ") + note;
        }

        if (warmCache)
        {
            var allMeasuredLevels = (buckets ?? Array.Empty<AssessmentBucket>())
                .SelectMany(b => b.Levels)
                .Concat(list)
                .Where(l => l.Success > 0)
                .ToList();
            if (allMeasuredLevels.Count > 0)
            {
                string? cacheWarn = null;
                if (!allMeasuredLevels.Any(l => l.CacheUsageSamples > 0))
                {
                    cacheWarn = Loc.T(
                        "供应商未返回缓存读取用量，无法确认热缓存是否生效；本次热缓存结果按未命中保守折算",
                        "The provider did not report cache-read usage, so hot-cache effectiveness could not be confirmed; this warm-cache run is converted conservatively as cache misses");
                }
                else if (!allMeasuredLevels.Any(l => l.CachedTokens > 0))
                {
                    cacheWarn = Loc.T(
                        "热缓存测试实测缓存读取为 0：该渠道可能未透传或未开启前缀缓存，结果按未命中保守折算",
                        "Measured cache reads were 0 in the warm-cache test: this channel may not pass through or enable prefix caching; results are converted conservatively as cache misses");
                }
                if (cacheWarn is not null)
                    warning = string.IsNullOrWhiteSpace(warning) ? cacheWarn : warning + Loc.T("；", "; ") + cacheWarn;
            }
        }

        return new ServiceAssessment(
            Endpoint: endpoint ?? "",
            Model: model ?? "",
            Protocol: protocol ?? "",
            At: at,
            LevelCount: list.Count,
            HealthyConcurrency: healthyConcurrency,
            SafeConcurrencyBasis: safeBasis,
            LevelSnapshots: snapshots,
            TargetUsers: target,
            PrimaryScenario: primary?.Scenario.Key ?? primaryKey ?? "",
            UsageIntensity: intensityText,
            UsageIntensityFactor: intensityFactor,
            TestLoadName: testLoadName ?? "",
            TestInputTokens: testInputTokens > 0 ? testInputTokens : expectedInputTokens,
            TestMaxTokens: testMaxTokens,
            ContractRpm: contractRpmValue,
            ContractTpm: contractTpmValue,
            ContractConcurrency: contractConcurrencyValue,
            RpmLimit: rpmLimit,
            TpmLimit: tpmLimit,
            ConcurrencyLimit: concurrencyLimit,
            PrefillLimit: prefillCapacity,
            DecodeLimit: decodeCapacity,
            MeasuredRpm: measuredRpm,
            MeasuredTpm: measuredTpm,
            MeasuredOutputTpm: measuredOutputTpm,
            MeasuredInputTps: measuredInputTps,
            MeasuredOutputTps: measuredOutputTps,
            SafeConcurrency: safeConcurrency,
            SafeRpm: safeRpm,
            SafeTpm: safeTpm,
            MeasuredConcurrency: measuredConcurrency,
            PrefillCapacityTps: prefillCapacity,
            DecodeCapacityTps: decodeCapacity,
            CoincidenceFactor: 1.0,
            AvgInputTokens: avgInputTokens,
            AvgOutputTokens: avgOutputTokens,
            OutputLenP50: selected?.OutputLenP50,
            OutputLenP90: selected?.OutputLenP90,
            OutputLenP99: selected?.OutputLenP99,
            OutputLenMax: selected?.OutputLenMax,
            Strict: selected?.Strict,
            CacheMode: cacheMode ?? "",
            CacheHitRate: hitRate,
            CacheReadCost: readCost,
            CachePrefillMultiplier: null,
            CacheScenarios: cacheScenarios,
            MeasuredCacheHitRate: selected is null
                ? null
                : selected.CacheUsageSamples > 0
                    ? selected.CachedTokens * 100.0 / Math.Max(1, Math.Max(selected.InputTokens, selected.CachedTokens))
                    : null,
            InputTokensEstimated: inputTokensEstimated,
            ExpectedInputTokens: expectedInputTokens,
            PrefillDecodeDemandRatio: demandRatio,
            PrefillDecodeCapacityRatio: capacityRatio,
            TtftP50: ttftP50,
            TtftP90: ttftP90,
            TtftP95: ttftP95,
            TpotP50: tpotP50,
            SingleStreamTpsP50: tpsP50,
            SingleStreamTpsP95: tpsP95,
            AvgInflight: avgInflight,
            DurationP90: durationP90,
            ErrorRate: errorRate,
            Throttled: throttled,
            QuotaRpm: quota?.Rpm,
            QuotaTpm: quota?.Tpm,
            QuotaConcurrency: quota?.Concurrency,
            BottleneckDetail: bottleneckDetail,
            Scenarios: capacities,
            Buckets: buckets ?? Array.Empty<AssessmentBucket>(),
            ScenarioBands: scenarioBands,
            TargetBands: targetBands,
            Metrics: metrics,
            Headline: headline,
            PrimaryBottleneck: primaryBottleneck,
            TestConditions: testConditions,
            Warning: warning)
        {
            ClaimedRpm = claimedRpmValue,
            ClaimedTpm = claimedTpmValue,
            ClaimedRpmSource = claimedRpmSource,
            ClaimedTpmSource = claimedTpmSource,
            ClaimedLimitEvidence = hintEvidence,
            WarmCache = warmCache,
        };
    }

    /// <summary>
    /// 从所有已测档位的 429 细节里提取提示的 RPM/TPM 数值（例如“每分钟请求数上限 1000”）。
    /// 注意：该数值可能是分组共享或上游总额度，归属不确定，只用于报告提示与对照。
    /// </summary>
    private static (double? Rpm, double? Tpm, string Source, string Evidence) ExtractDeclaredLimits(
        IReadOnlyList<LevelResult> primary, IReadOnlyList<AssessmentBucket> buckets)
    {
        var candidates = new List<(string Label, string Detail)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string label, string? detail)
        {
            if (string.IsNullOrWhiteSpace(detail)) return;
            var trimmed = detail.Trim();
            if (!seen.Add(trimmed)) return;
            candidates.Add((label, trimmed));
        }
        foreach (var b in buckets)
        {
            if (b.Levels is null) continue;
            var name = string.IsNullOrWhiteSpace(b.Name) ? b.Key : b.Name;
            foreach (var level in b.Levels)
            {
                if (level is null) continue;
                Add(Loc.F("{0} · {1} 路", "{0} · {1} streams", name, level.Concurrency), level.ThrottleDetail);
            }
        }
        foreach (var level in primary)
        {
            if (level is null) continue;
            Add(Loc.F("{0} 路档", "{0}-stream tier", level.Concurrency), level.ThrottleDetail);
        }

        double? rpm = null, tpm = null;
        string rpmWhere = "", tpmWhere = "", rpmDetail = "", tpmDetail = "";
        foreach (var (label, detail) in candidates)
        {
            var (r, t) = ThrottleLimitParser.Parse(detail);
            if (r is double rv && (rpm is null || rv < rpm.Value))
            {
                rpm = rv;
                rpmWhere = label;
                rpmDetail = detail;
            }
            if (t is double tv && (tpm is null || tv < tpm.Value))
            {
                tpm = tv;
                tpmWhere = label;
                tpmDetail = detail;
            }
        }

        var labels = new List<string>();
        var details = new List<string>();
        if (rpm is not null) { labels.Add(rpmWhere); details.Add(rpmDetail); }
        if (tpm is not null) { labels.Add(tpmWhere); details.Add(tpmDetail); }
        var source = labels.Count == 0
            ? ""
            : Loc.F("{0} 429 提示", "{0} 429 response", string.Join(Loc.T("、", ", "), labels.Distinct()));
        var evidence = string.Join(Loc.T("；", "; "), details.Distinct());
        if (evidence.Length > 240) evidence = evidence[..240] + "…";
        return (rpm, tpm, source, evidence);
    }

    /// <summary>
    /// 选安全档：优先“未限流且成功率 ≥99%”的档位中并发最高者；没有则取并发最低档。
    /// 速率/混合/突发模式 Concurrency 可能为 0，用 AvgInflight / Rate 作为排序键。
    /// </summary>
    private static LevelResult? SelectSafeLevel(IReadOnlyList<LevelResult> levels)
    {
        if (levels.Count == 0) return null;
        var healthy = levels.Where(l => l.Throttled == 0 && l.SuccessRate >= 99).ToList();
        return healthy.Count > 0
            ? healthy.OrderByDescending(ConcurrencyKey).First()
            : levels.OrderBy(ConcurrencyKey).First();
    }

    /// <summary>
    /// 选“体验达标档”：无 429/错误、成功率≥99%、首字等待 P95 不超过该场景容忍上限，
    /// 且单流 TPS P50 不低于该场景目标阅读速度。取并发最高的一个。
    /// </summary>
    private static LevelResult? SelectSloLevel(IReadOnlyList<LevelResult> levels, CustomerScenario scenario)
    {
        if (levels.Count == 0) return null;
        var slo = scenario.TtftSloMs;
        var targetStreamTps = Sanitize(scenario.TargetStreamTps);
        return levels
            .Where(l => l.Success > 0 && l.Throttled == 0 && l.Failed == 0 && l.SuccessRate >= 99)
            .Where(l => l.TtftP95 is double p95 && p95 > 0 && p95 <= slo)
            .Where(l => targetStreamTps <= 0 || (l.TpsP50 is double tps && tps >= targetStreamTps))
            .OrderByDescending(ConcurrencyKey)
            .FirstOrDefault();
    }

    /// <summary>把每一档整理成报告可读的快照：成功/限流/时延/单流速度变化，以及“为什么没被选为健康档”。</summary>
    private static IReadOnlyList<AssessmentLevelSnapshot> BuildSnapshots(
        IReadOnlyList<LevelResult> levels, LevelResult? selected)
    {
        var ordered = levels.OrderBy(ConcurrencyKey).ToList();
        // 至少 10 个成功样本才当基准，避免 1~2 个样本造成的速度波动被当成“衰减”。
        var baselineTps = ordered
            .Where(l => l.Success >= 10 && l.TpsP50 is > 0)
            .Select(l => l.TpsP50)
            .FirstOrDefault()
            ?? ordered.Where(l => l.Success >= 1 && l.TpsP50 is > 0)
                .Select(l => l.TpsP50)
                .FirstOrDefault();

        var list = new List<AssessmentLevelSnapshot>(ordered.Count);
        foreach (var level in ordered)
        {
            double? change = null;
            if (baselineTps is double baseline && baseline > 0 &&
                level.TpsP50 is double current && current > 0)
                change = (current / baseline - 1) * 100;

            list.Add(new AssessmentLevelSnapshot(
                Concurrency: ConcurrencyKey(level),
                Planned: level.Planned,
                Success: level.Success,
                SuccessRate: level.SuccessRate,
                Throttled: level.Throttled,
                TtftP95: level.TtftP95,
                TpsP50: level.TpsP50,
                OutputLenP50: level.OutputLenP50,
                OutputLenP90: level.OutputLenP90,
                OutputLenP99: level.OutputLenP99,
                AvgInflight: level.AvgInflight,
                TpsChangePct: change,
                Verdict: level.Verdict ?? "",
                Health: HealthLabel(HealthKey(level)),
                ErrorSummary: level.ErrorSummary ?? "",
                Strict: level.Strict,
                TtftSloMs: level.TtftSloMs,
                GoodRate: level.GoodRate,
                IsSelected: ReferenceEquals(level, selected))
            {
                TtftP50 = level.TtftP50,
                TtftP90 = level.TtftP90,
                TpotP50 = level.TpotP50,
                TpsP95 = level.TpsP95,
                DurationP50 = level.DurationP50,
                DurationP90 = level.DurationP90,
                OutputLenMax = level.OutputLenMax,
                ThrottleDetail = level.ThrottleDetail ?? "",
                RetryNote = level.RetryNote ?? "",
            });
        }
        return list;
    }

    private static string HealthKey(LevelResult level)
    {
        if (level.Planned <= 0) return "无样本";
        if (level.Success <= 0) return "全部失败";
        if (level.Throttled > 0) return "触发限流";
        if (level.SuccessRate < 99) return "成功率不足";
        return "健康";
    }

    private static string HealthLabel(string key) => key switch
    {
        "无样本" => Loc.T("无样本", "No samples"),
        "全部失败" => Loc.T("全部失败", "All failed"),
        "触发限流" => Loc.T("触发限流", "Rate-limited"),
        "成功率不足" => Loc.T("成功率不足", "Success rate too low"),
        "健康" => Loc.T("健康", "Healthy"),
        _ => key,
    };

    /// <summary>瓶颈展示名；内部用中文键参与判定，展示时再按当前语言映射。</summary>
    private static string BottleneckLabel(string key) => key switch
    {
        "并发" => Loc.T("并发", "Concurrency"),
        "prefill 输入" => Loc.T("prefill 输入", "Prefill Input"),
        "解码 输出" => Loc.T("解码 输出", "Decode Output"),
        "首字等待要求" => Loc.T("首字等待要求", "First-Token Wait Requirement"),
        "数据不足" => Loc.T("数据不足", "Insufficient data"),
        _ => key,
    };

    private static string BottleneckKey(string display)
    {
        if (display == BottleneckLabel("并发")) return "并发";
        if (display == BottleneckLabel("prefill 输入")) return "prefill 输入";
        if (display == BottleneckLabel("解码 输出")) return "解码 输出";
        if (display == BottleneckLabel("首字等待要求")) return "首字等待要求";
        if (display == BottleneckLabel("数据不足")) return "数据不足";
        return display;
    }

    /// <summary>解释安全并发由哪一项约束决定，避免把“规划余量”误读成“实测上限”。</summary>
    private static string BuildSafeConcurrencyBasis(
        LevelResult? selected, IReadOnlyList<AssessmentLevelSnapshot> snapshots,
        double factor, double safeConcurrency)
    {
        if (selected is null)
            return Loc.T("本次没有可用档位，无法给出安全并发。", "No usable levels in this run; safe concurrency cannot be determined.");

        var healthyLabel = HealthLabel("健康");
        var healthy = snapshots
            .Where(s => s.Health == healthyLabel)
            .OrderByDescending(s => s.Concurrency)
            .FirstOrDefault();
        var highestTested = snapshots.Count > 0
            ? snapshots.OrderByDescending(s => s.Concurrency).First().Concurrency
            : 0;
        var perfSafe = (healthy?.Concurrency ?? 0) * factor;
        var parts = new List<string>
        {
            Loc.F(
                "实测健康档 {0:0.#} 路 × 安全系数 {1:0.0} = {2:0.#} 路",
                "Measured healthy level {0:0.#} streams × safety factor {1:0.0} = {2:0.#} streams",
                healthy?.Concurrency ?? 0, factor, perfSafe),
        };

        var unhealthy = snapshots.Where(s => s.Health != healthyLabel).ToList();
        if (unhealthy.Count > 0)
            parts.Add(Loc.T("未计入健康档：", "Excluded from healthy levels: ") + string.Join(Loc.T("、", "; "), unhealthy.Select(s =>
                Loc.F("{0:0.#} 路（{1}{2}）", "{0:0.#} streams ({1}{2})",
                    s.Concurrency, s.Health,
                    string.IsNullOrWhiteSpace(s.ErrorSummary) ? "" : Loc.T("，", ", ") + s.ErrorSummary))));

        if (healthy is not null && highestTested > healthy.Concurrency)
            parts.Add(Loc.F(
                "更高于 {0:0.#} 路的档位未通过健康判定，所以安全并发停在这里",
                "Levels above {0:0.#} streams did not pass the health check, so safe concurrency stops here",
                healthy.Concurrency));
        else
            parts.Add(Loc.T(
                "本次已测到最高档仍未出现限流或成功率跌破 99%，安全并发是再打折扣的规划值，不是限流阈值",
                "Even the highest tested level had no throttling and kept success rate at or above 99%; safe concurrency is a discounted planning value, not the rate-limit threshold"));

        parts.Add(Loc.T(
            "分输入档模式下，场景容量按各场景自己的体验要求（首字等待与出字速度）达标档折算，不再用合同 RPM/TPM 限制容量；上面的吞吐安全并发只是参考口径",
            "In per-input-tier mode, scenario capacity uses the last tier meeting each scenario's own experience requirements (first-token wait and streaming speed); contract RPM/TPM is not used to cap capacity, and the throughput safe concurrency above is reference only"));
        return string.Join(Loc.T("；", "; "), parts) + Loc.T("。", ".");
    }

    private static double ConcurrencyKey(LevelResult level)
    {
        if (level.Concurrency > 0) return level.Concurrency;
        if (level.AvgInflight > 0) return level.AvgInflight;
        if (level.Rate is double r && r > 0) return r;
        return 1;
    }

    private static double EffectiveConcurrency(LevelResult level)
    {
        if (level.Concurrency > 0) return level.Concurrency;
        if (level.AvgInflight > 0) return level.AvgInflight;
        if (level.Rate is double r && r > 0) return r;
        return 0;
    }

    /// <summary>用该档 token 总量 ÷ 墙钟时间折算“每秒 token”；数据不可用时返回 null。</summary>
    private static double? BuildTps(LevelResult level, long tokens, bool available)
    {
        if (!available || tokens < 0 || level.WallMs <= 0 || !double.IsFinite(level.WallMs))
            return null;
        return tokens / level.WallMs * 1000.0;
    }

    /// <summary>
    /// 单场景按“注册用户”折算：注册人均需求 = 活跃人均需求 × 忙时活跃比例 × 峰值系数。
    /// 五项上限（RPM / TPM / 并发 / prefill / decode）取最小得到可服务注册人数。
    /// </summary>
    private static ScenarioCapacity FoldScenario(
        CustomerScenario s, double rpmLimit, double? tpmLimit, double concurrencyLimit,
        double? prefillLimit, double? decodeLimit, double intensity,
        int targetUsers, double? measuredOutputTps, double measuredAvgInput,
        string rpmSource, string tpmSource, string concSource,
        string forcedBottleneck = "")
    {
        var activeRpm = Math.Max(0, Sanitize(s.ActiveUserRpm) * intensity);
        var alpha = Math.Clamp(Sanitize(s.ActiveRatio), 0.01, 1.0);
        var beta = Math.Max(1.0, Sanitize(s.PeakFactor));
        var reqIn = Math.Max(0, Sanitize(s.InputTokens));
        var reqOut = Math.Max(0, Sanitize(s.OutputTokens));
        var durationMin = Math.Max(0.001, Sanitize(s.AvgRequestSeconds) / 60.0);

        // 注册用户人均需求
        var reqRpm = activeRpm * alpha * beta;
        var reqTpm = reqRpm * (reqIn + reqOut);
        var reqConcurrency = reqRpm * durationMin;
        var reqInputTps = reqRpm * reqIn / 60.0;
        var reqOutputTps = reqRpm * reqOut / 60.0;

        // 并发还受 RPM 反推约束：RPM × 请求时长就是可持续在途上限
        var effectiveConcurrency = rpmLimit > 0
            ? Math.Min(concurrencyLimit, rpmLimit * durationMin)
            : concurrencyLimit;

        var caps = new List<(string Name, double Value, string Source)>();
        static double Cap(double limit, double need)
            => need > 0 && double.IsFinite(limit) && limit > 0 ? limit / need : double.PositiveInfinity;
        // 测试输入比场景输入小太多时，prefill 没有真正跑到该场景，不能拿它当硬上限。
        var prefillMatched = prefillLimit is not null &&
                             (reqIn <= 0 || measuredAvgInput <= 0 || reqIn <= Math.Max(64, measuredAvgInput * 2));
        caps.Add(("RPM", Cap(rpmLimit, reqRpm), rpmSource));
        caps.Add(("TPM", tpmLimit is double tpm ? Cap(tpm, reqTpm) : double.PositiveInfinity, tpmSource));
        caps.Add(("并发", Cap(effectiveConcurrency, reqConcurrency), concSource));
        caps.Add(("prefill 输入", prefillMatched && prefillLimit is double pc ? Cap(pc, reqInputTps) : double.PositiveInfinity,
            prefillMatched ? Loc.T("实测 prefill", "Measured prefill") : ""));
        caps.Add(("解码 输出", decodeLimit is double dc ? Cap(dc, reqOutputTps) : double.PositiveInfinity,
            Loc.T("实测 decode", "Measured decode")));

        string bottleneck = string.IsNullOrWhiteSpace(forcedBottleneck) ? "数据不足" : forcedBottleneck;
        string bottleneckSource = string.IsNullOrWhiteSpace(forcedBottleneck) ? "" : rpmSource;
        var min = double.PositiveInfinity;
        if (string.IsNullOrWhiteSpace(forcedBottleneck))
        {
            foreach (var cap in caps)
                if (cap.Value < min) { min = cap.Value; bottleneck = cap.Name; bottleneckSource = cap.Source; }
            // 数值接近时按 prefill → decode → 并发 → RPM → TPM 的优先级给出更可解释的结论
            foreach (var cap in caps)
                if (NearlyEqual(min, cap.Value)) { bottleneck = cap.Name; bottleneckSource = cap.Source; break; }
        }

        var maxRegistered = double.IsFinite(min) && min > 0 ? min : 0;
        var maxActive = maxRegistered * alpha;
        var target = Math.Max(0, targetUsers);
        var targetRpm = target * reqRpm;
        var targetTpm = target * reqTpm;
        var targetConcurrency = target * reqConcurrency;
        var targetInputTps = target * reqInputTps;
        var targetOutputTps = target * reqOutputTps;

        // 按“目标单路速度”分配实测输出产能得到的理论注册人数，不含安全系数
        var targetTps = Sanitize(s.TargetStreamTps);
        var throughputUsers = 0.0;
        if (measuredOutputTps is double throughput && throughput > 0 && targetTps > 0 && alpha > 0)
            throughputUsers = throughput / targetTps / alpha;

        return new ScenarioCapacity(
            s, maxRegistered, maxActive, BottleneckLabel(bottleneck), bottleneckSource, prefillMatched,
            reqRpm, reqTpm, reqConcurrency,
            target, targetRpm, targetTpm, targetConcurrency, targetInputTps, targetOutputTps,
            throughputUsers)
        {
            RpmLimit = rpmLimit,
            TpmLimit = tpmLimit,
            ConcurrencyLimit = effectiveConcurrency,
            PrefillLimit = prefillMatched ? prefillLimit : null,
            DecodeLimit = decodeLimit,
        };
    }

    private static (string Phrase, string Short) ResolvePrimaryBottleneck(
        ScenarioCapacity? primary, double? fallbackInputTps, double? fallbackOutputTps)
    {
        var kind = primary is null ? "数据不足" : BottleneckKey(primary.Bottleneck);
        if (primary is null || !primary.BucketMatched || kind == "数据不足")
            return (Loc.T("数据不足", "Insufficient data"), Loc.T("数据不足", "Insufficient data"));
        if (!primary.TtftSloMet || kind == "首字等待要求")
            return (Loc.T("首字等待未达标", "First-token wait over target"), Loc.T("首字等待要求", "First-Token Wait Requirement"));

        switch (kind)
        {
            case "并发":
                return (Loc.T("并发偏紧", "Concurrency is tight"), Loc.T("并发", "Concurrency"));
            case "RPM":
                return (Loc.T("配额偏紧", "Quota is tight"), Loc.T("配额", "Quota"));
            case "prefill 输入":
                return (Loc.T("prefill 偏紧", "Prefill is tight"), "prefill");
            case "解码 输出":
                return (Loc.T("解码偏紧", "Decode is tight"), Loc.T("解码", "Decode"));
            case "TPM":
            {
                // 用“该场景实际匹配输入档”的实测输入/输出吞吐判断 TPM 先卡哪一侧；
                // 不能拿全局 32K 主档的吞吐套到 1K/8K 场景上。
                var inputTps = primary.MeasuredInputTps ?? fallbackInputTps;
                var outputTps = primary.MeasuredOutputTps ?? fallbackOutputTps;
                bool prefill;
                if (inputTps is double it && it > 0 && outputTps is double ot && ot > 0)
                {
                    var inputLoad = Sanitize(primary.Scenario.InputTokens) / it;
                    var outputLoad = Sanitize(primary.Scenario.OutputTokens) / ot;
                    prefill = inputLoad >= outputLoad;
                }
                else
                {
                    prefill = Sanitize(primary.Scenario.InputTokens) >= Sanitize(primary.Scenario.OutputTokens);
                }
                return prefill
                    ? (Loc.T("prefill 偏紧", "Prefill is tight"), "prefill")
                    : (Loc.T("解码偏紧", "Decode is tight"), Loc.T("解码", "Decode"));
            }
            default:
                return (Loc.T("数据不足", "Insufficient data"), Loc.T("数据不足", "Insufficient data"));
        }
    }

    private static string BuildHeadline(IReadOnlyList<ScenarioCapacity> capacities, string shortBottleneck, int target)
    {
        var matched = capacities.Where(c => c.BucketMatched).ToList();
        if (matched.Count == 0)
            return Loc.T("当前压测数据不足，暂无法给出可服务人数估算。",
                "The current load-test data is insufficient to estimate serviceable users.");
        // 低置信场景（输入档因小样本偶发 429 提前终止）不参与最紧场景与范围下界，只在文末提示。
        var trusted = matched.Where(c => !c.LowConfidence).ToList();
        var lowConfidenceCount = matched.Count - trusted.Count;
        var pool = trusted.Count > 0 ? trusted : matched;
        var positive = pool.Where(c => c.MaxRegisteredUsers > 0).ToList();
        if (positive.Count == 0)
            return Loc.T("日常强度下，已验证场景均无法同时满足首字等待要求与基础成功率，暂无法给出可服务人数。",
                "At daily intensity, no verified scenario meets both the First-Token Wait Requirement and baseline success rate; serviceable users cannot be estimated.");
        static string People(double value) => value > 0 && value < 1 ? "<1" : value.ToString("N0", CultureInfo.InvariantCulture);
        var ordered = pool.OrderBy(c => c.MaxRegisteredUsers).ToList();
        var worst = ordered[0];
        var min = worst.MaxRegisteredUsers;
        var max = positive[^1].MaxRegisteredUsers;
        var range = Math.Abs(max - min) < 0.5 ? People(max) : $"{People(min)}–{People(max)}";
        var unverified = capacities.Count - matched.Count;
        var text = Loc.F(
            "日常强度下，已验证的 {0} 个场景在首字等待要求约束下可服务约 {1} 名注册用户；最紧的是 {2}（{3}）。",
            "At daily intensity, under the First-Token Wait Requirement the {0} verified scenarios can serve about {1} registered users; the tightest is {2} ({3}).",
            pool.Count, range, worst.Scenario.Name, shortBottleneck);
        var sloFailed = pool.Count(c => !c.TtftSloMet);
        if (sloFailed > 0)
            text += Loc.F(" 其中 {0} 个场景没有任何档位满足首字等待要求。",
                " {0} scenario(s) have no tier meeting the First-Token Wait Requirement.", sloFailed);
        if (lowConfidenceCount > 0)
        {
            text += Loc.F(" 另有 {0} 个场景因输入档小样本限流提前终止（低置信），仅作参考、未参与最紧场景与首要瓶颈判定。",
                " {0} scenario(s) are low-confidence because their input tier stopped early on a small-sample throttle; they are for reference only and were excluded from the tightest-scenario and primary-bottleneck selection.",
                lowConfidenceCount);
        }
        if (unverified > 0)
            text += unverified == 1
                ? Loc.T(" 另有 1 个场景未验证，需对应输入档补测。",
                    " 1 additional scenario is unverified and requires re-testing with the matching input tier.")
                : Loc.F(" 另有 {0} 个场景未验证，需对应输入档补测。",
                    " {0} additional scenarios are unverified and require re-testing with the matching input tier.",
                    unverified);
        if (target > 0)
        {
            var enough = capacities.Count(c => c.MaxRegisteredUsers >= target * 0.95);
            text += Loc.F(" 目标 {0} 人：{1}/{2} 个场景满足。",
                " Target {0} users: {1}/{2} scenarios meet it.",
                target.ToString("N0", CultureInfo.InvariantCulture), enough, capacities.Count);
        }
        else
        {
            text += Loc.T(" 报告另给 100 / 500 / 1000 / 2000 人的达标表。",
                " The report also provides target tables for 100 / 500 / 1000 / 2000 users.");
        }
        return text;
    }

    private static BottleneckDetail? BuildBottleneckDetail(ScenarioCapacity? primary)
    {
        if (primary is null || !primary.BucketMatched) return null;
        var kind = BottleneckKey(primary.Bottleneck);
        var source = string.IsNullOrWhiteSpace(primary.BottleneckSource)
            ? Loc.T("实测能力", "Measured capacity")
            : primary.BottleneckSource;
        var target = primary.TargetUsers > 0 ? primary.TargetUsers : 1000;
        var targetActive = target * Math.Clamp(primary.Scenario.ActiveRatio, 0.01, 1.0);
        var targetRpm = primary.RequiredRpmPerRegistered * target;
        var targetTpm = primary.RequiredTpmPerRegistered * target;
        var targetConcurrency = primary.RequiredConcurrencyPerRegistered * target;
        var targetInput = targetRpm * primary.Scenario.InputTokens / 60.0;
        var targetOutput = targetRpm * primary.Scenario.OutputTokens / 60.0;
        var effect = Loc.F(
            "以 {0} 名注册用户为参考（忙时活跃约 {1} 名）需要 {2:0} RPM、{3:0.#} 路并发、" +
            "{4:0} 输入 tok/s、{5:0} 输出 tok/s；当前可服务约 {6:0.#} 名注册 / {7:0.#} 名活跃。",
            "With {0} registered users as reference (about {1} active at peak), the requirement is " +
            "{2:0} RPM, {3:0.#} concurrent streams, {4:0} input tok/s, {5:0} output tok/s; " +
            "currently can serve about {6:0.#} registered / {7:0.#} active users.",
            target.ToString("N0", CultureInfo.InvariantCulture),
            targetActive.ToString("N0", CultureInfo.InvariantCulture),
            targetRpm, targetConcurrency, targetInput, targetOutput,
            primary.MaxRegisteredUsers, primary.MaxActiveUsers);
        var isContract = source.StartsWith(Loc.T("合同", "Contract"), StringComparison.Ordinal);
        var rpmLimit = primary.RpmLimit ?? 0;
        var tpmLimit = primary.TpmLimit;
        var concurrencyLimit = primary.ConcurrencyLimit ?? 0;
        var prefillLimit = primary.PrefillLimit;
        var decodeLimit = primary.DecodeLimit;

        switch (kind)
        {
            case "首字等待要求":
            {
                var lowest = primary.LowestTtftP95Ms is double low ? $"{low:0} ms" : "—";
                var current = Loc.F("{0} ms（最低健康档 P95 {1}）",
                    "{0} ms (lowest healthy P95 {1})", primary.TtftSloMs, lowest);
                return new BottleneckDetail(
                    Loc.T("首字等待要求", "First-Token Wait Requirement"), source,
                    current, "ms", $"{primary.TtftSloMs:0} ms", effect,
                    Loc.T("当前没有任何健康档满足该场景首字等待 P95 要求：提高 prefill 算力、缩短输入上下文、开启前缀缓存，或与该场景明确协商更宽的首字等待容忍时长。",
                        "No healthy tier meets this scenario's first-token wait P95 requirement: improve prefill capacity, shorten input context, enable prefix caching, or agree a wider first-token wait tolerance with the scenario owner."));
            }
            case "RPM":
                return new BottleneckDetail(Loc.T("RPM", "RPM"), source,
                    $"{rpmLimit:0.#}", "req/min", $"{targetRpm:0.#} req/min", effect,
                    isContract
                        ? Loc.T("RPM 是合同配额：向上游申请提高每分钟请求数，或按团队拆分多个 key。",
                            "RPM is a contract quota: request a higher requests-per-minute limit from the provider, or split keys across teams.")
                        : Loc.T("RPM 受实测服务能力限制：增加实例、缩短请求时长，或提高并发以摊薄单请求等待。",
                            "RPM is limited by measured service capacity: add instances, shorten request duration, or raise concurrency to amortize per-request wait time."));
            case "TPM":
                return new BottleneckDetail(Loc.T("TPM", "TPM"), source,
                    $"{tpmLimit ?? 0:0}", "token/min", $"{targetTpm:0} token/min", effect,
                    isContract
                        ? Loc.T("TPM 是合同配额：提高上游 TPM，或缩短输入/输出、提高缓存命中率来降低每请求 token。",
                            "TPM is a contract quota: increase the upstream TPM, or shorten input/output and improve cache hit rate to reduce tokens per request.")
                        : Loc.T("TPM 受实测服务能力限制：增加实例或缩短上下文；单纯加 RPM 不会提高 TPM。",
                            "TPM is limited by measured service capacity: add instances or shorten context; raising RPM alone will not increase TPM."));
            case "并发":
                return new BottleneckDetail(Loc.T("并发", "Concurrency"), source,
                    $"{concurrencyLimit:0.#}", Loc.T("路", "streams"),
                    Loc.F("{0:0.#} 路", "{0:0.#} streams", targetConcurrency), effect,
                    isContract
                        ? Loc.T("并发是合同/服务上限：向上游申请提高并发路数，或让长请求错峰、缩短占用时长。",
                            "Concurrency is a contract/service ceiling: request a higher concurrency limit from the provider, stagger long requests, or shorten occupancy time.")
                        : Loc.T("并发受实测服务能力与首字等待要求共同限制：先看体验达标档的并发余量；如需更高并发，增加实例、缩短输入上下文或降低排队（首字等待），再用长请求重测确认合同上限还是服务上限。",
                            "Concurrency is limited by measured service capacity together with the First-Token Wait Requirement: review the qualified tier's headroom first; to raise concurrency, add instances, shorten input context or reduce queuing (first-token wait), then re-test with long requests to separate contractual from service-side limits."));
            case "prefill 输入":
                return new BottleneckDetail(Loc.T("prefill 输入", "Prefill Input"),
                    Loc.T("实测 prefill 吞吐", "Measured prefill throughput"),
                    $"{prefillLimit ?? 0:0}", "tok/s", $"{targetInput:0} tok/s", effect,
                    Loc.T("prefill 受算力/输入长度限制：增加 prefill 实例、缩短检索上下文、开启前缀缓存，或做 P/D 分离。",
                        "Prefill is limited by compute and input length: add prefill instances, shorten retrieved context, enable prefix caching, or separate P/D."));
            case "解码 输出":
                return new BottleneckDetail(Loc.T("解码 输出", "Decode Output"),
                    Loc.T("实测 decode 吞吐", "Measured decode throughput"),
                    $"{decodeLimit ?? 0:0}", "tok/s", $"{targetOutput:0} tok/s", effect,
                    Loc.T("decode 受显存带宽与批处理限制：增加 decode 实例、降低单路输出速度目标，或优化批处理。",
                        "Decode is limited by memory bandwidth and batching: add decode instances, lower the per-stream output speed target, or optimize batching."));
            default:
                return null;
        }
    }

    private static IReadOnlyList<AssessmentMetric> BuildMetrics(
        double safeConcurrency, double safeRpm, double? safeTpm,
        double measuredRpm, double? measuredTpm,
        double? ttftP50, double? ttftP90, double? ttftP95, double? tpsP50, double? tpsP95,
        double? tpotP50, double? durationP90, double? avgInflight,
        double errorRate, int throttled, double? measuredInputTps, double? measuredOutputTps,
        double measuredConcurrency, double? prefillCapacity, double? decodeCapacity,
        double avgInputTokens, double avgOutputTokens, string cacheMode,
        double? demandRatio, double? capacityRatio)
    {
        return new List<AssessmentMetric>
        {
            new(Loc.T("容量", "Capacity"), Loc.T("实测安全并发", "Measured safe concurrency"), Num(safeConcurrency, "N1"),
                Loc.T("并发", "concurrent streams"),
                Loc.T("可同时承接更多长连接，适合多用户并发的流式请求。",
                    "Can hold more long-lived connections simultaneously, suitable for multi-user concurrent streaming requests."),
                Loc.T("同时承接能力有限，多用户并发时更容易排队等待。",
                    "Limited simultaneous capacity; multi-user concurrency is more likely to queue.")),
            new(Loc.T("容量", "Capacity"), Loc.T("实测安全 RPM", "Measured safe RPM"), Num(safeRpm, "N0"), "req/min",
                Loc.T("每分钟能消化的请求多，适合高频短请求业务。",
                    "Handles more requests per minute, suitable for high-frequency short-request workloads."),
                Loc.T("每分钟请求速率上限低，高频业务会较早被限流。",
                    "Lower request-rate ceiling per minute; high-frequency workloads will hit rate limits earlier.")),
            new(Loc.T("容量", "Capacity"), Loc.T("实测安全 TPM", "Measured safe TPM"), Num(safeTpm, "N0"), "token/min",
                Loc.T("每分钟可处理的 token 多，适合长文本与大上下文业务。",
                    "Can process more tokens per minute, suitable for long-text and large-context workloads."),
                Loc.T("token 吞吐上限低，长上下文场景会较早撞墙。",
                    "Lower token throughput ceiling; long-context scenarios will hit the limit earlier.")),
            new(Loc.T("容量", "Capacity"), Loc.T("实测 RPM", "Measured RPM"), Num(measuredRpm, "N0"), "req/min",
                Loc.T("压测时实际达成的请求速率高，说明速率承载不错。",
                    "High request rate actually achieved in the load test indicates solid rate capacity."),
                Loc.T("压测实际达成的请求速率偏低，速率侧仍有裕量或受抽稀影响。",
                    "Low request rate actually achieved in the load test; there may be headroom on the rate side or the result was affected by sparse sampling.")),
            new(Loc.T("容量", "Capacity"), Loc.T("实测 TPM", "Measured TPM"), Num(measuredTpm, "N0"), "token/min",
                Loc.T("实测 token 吞吐高，单位时间可承载更多内容。",
                    "High measured token throughput; can carry more content per unit time."),
                Loc.T("实测 token 吞吐偏低，长文与大批量场景需留意。",
                    "Low measured token throughput; pay attention to long-text and high-volume scenarios.")),

            new(Loc.T("体验", "Experience"), Loc.T("首字等待 P50", "First-Token Wait P50"), Num(ttftP50, "N0"), "ms",
                Loc.T("一半请求首字等待超过该值，用户会感到明显迟滞。",
                    "Half of requests wait longer than this for their first token; users will perceive noticeable lag."),
                Loc.T("一半请求首字很快返回，交互起步更顺畅。",
                    "Half of requests get their first token quickly; interaction starts more smoothly.")),
            new(Loc.T("体验", "Experience"), Loc.T("首字等待 P90", "First-Token Wait P90"), Num(ttftP90, "N0"), "ms",
                Loc.T("九成请求首字等待不超过该值；生产常用的尾延迟口径。",
                    "90% of requests get their first token within this value; a common production tail-latency metric."),
                Loc.T("九成请求首字都很快，交互体验稳定。",
                    "90% of requests get their first token quickly; stable interactive experience.")),
            new(Loc.T("体验", "Experience"), Loc.T("首字等待 P95", "First-Token Wait P95"), Num(ttftP95, "N0"), "ms",
                Loc.T("峰值时首字明显变慢，尾部用户体验欠佳。",
                    "At peak, first-token latency slows noticeably; tail user experience is poor."),
                Loc.T("峰值时首字依然稳定，体验波动小。",
                    "First-token latency remains stable at peak; little experience variance.")),
            new(Loc.T("体验", "Experience"),
                Loc.F("单流吞吐 P50（{0} 路并发）", "Single-Stream Throughput P50 ({0} concurrent)",
                    Num(measuredConcurrency, "N1")),
                Num(tpsP50, "N1"), "tok/s",
                Loc.T("单条流式输出快，长回答阅读更连贯。",
                    "Fast single-stream output; long responses read more smoothly."),
                Loc.T("单条输出偏慢，长回答整体耗时更久。",
                    "Slower single-stream output; long responses take longer overall.")),
            new(Loc.T("体验", "Experience"),
                Loc.F("单流吞吐 P95（{0} 路并发）", "Single-Stream Throughput P95 ({0} concurrent)",
                    Num(measuredConcurrency, "N1")),
                Num(tpsP95, "N1"), "tok/s",
                Loc.T("大多数请求单流输出都较快。",
                    "Most requests have fast single-stream output."),
                Loc.T("部分请求单流输出明显偏慢，尾部体验有落差。",
                    "Some requests have noticeably slower single-stream output; tail experience drops off.")),
            new(Loc.T("体验", "Experience"), Loc.T("输出出字间隔 P50", "Output Time per Token P50"), Num(tpotP50, "N0"), "ms/token",
                Loc.T("每个 token 间隔长，吐字偏慢，长回答更耗时。",
                    "Long interval between tokens; slower output and longer time for long responses."),
                Loc.T("每个 token 间隔短，吐字快，阅读更流畅。",
                    "Short interval between tokens; faster output and smoother reading.")),
            new(Loc.T("体验", "Experience"), Loc.T("请求耗时 P90", "Request Duration P90"), Num(durationP90, "N0"), "ms",
                Loc.T("九成请求都能在此时间内完成，慢请求仍偏多。",
                    "90% of requests complete within this time; slow requests are still fairly common."),
                Loc.T("绝大多数请求很快完成，尾部耗时可控。",
                    "The vast majority of requests complete quickly; tail latency is under control.")),

            new(Loc.T("资源", "Resources"), Loc.T("平均在途", "Avg In-Flight"), Num(avgInflight, "N1"),
                Loc.T("请求", "requests"),
                Loc.T("同一时刻在途请求多，说明并发被较充分占用。",
                    "Many in-flight requests at once indicates concurrency is well utilized."),
                Loc.T("在途请求少，可能并发尚未被用满或到达速率偏低。",
                    "Few in-flight requests; concurrency may not be fully used or arrival rate is low.")),
            new(Loc.T("资源", "Resources"), Loc.T("错误率", "Error Rate"), Num(errorRate, "N1"), "%",
                Loc.T("失败比例高，服务稳定性需重点关注。",
                    "High failure ratio; service stability needs close attention."),
                Loc.T("失败比例低，调用整体稳定。",
                    "Low failure ratio; calls are generally stable.")),
            new(Loc.T("资源", "Resources"), Loc.T("限流次数", "Throttled Count"), Num(throttled, "N0"),
                Loc.T("次", "count"),
                Loc.T("触发限流多，说明已打到速率或配额上限。",
                    "Many throttles indicate the rate or quota ceiling has been reached."),
                Loc.T("基本未触发限流，速率侧尚有余量。",
                    "Almost no throttling; headroom remains on the rate side.")),
            new(Loc.T("资源", "Resources"), Loc.T("实测输入吞吐", "Measured Input Throughput"), Num(measuredInputTps, "N1"), "tok/s",
                Loc.T("输入（prefill）吞吐高，长提示处理能力强。",
                    "High input (prefill) throughput; strong long-prompt handling."),
                Loc.T("输入吞吐偏低，长提示或大上下文处理会偏慢。",
                    "Low input throughput; long prompts or large contexts will be slower.")),
            new(Loc.T("资源", "Resources"), Loc.T("实测输出吞吐", "Measured Output Throughput"), Num(measuredOutputTps, "N1"), "tok/s",
                Loc.T("输出（解码）吞吐高，长回答生成能力强。",
                    "High output (decode) throughput; strong long-response generation."),
                Loc.T("输出吞吐偏低，长回答批量生成会更慢。",
                    "Low output throughput; batch generation of long responses will be slower.")),
            new(Loc.T("资源", "Resources"), Loc.T("平均输入 token", "Avg Input Tokens"), Num(avgInputTokens, "N0"),
                Loc.T("token/请求", "token/request"),
                Loc.T("输入偏长，prefill 消耗高，长上下文场景需关注首字。",
                    "Longer input consumes more prefill; watch first-token wait in long-context scenarios."),
                Loc.T("输入较短，prefill 压力小，更适合高频短问答。",
                    "Shorter input puts less pressure on prefill; better suited to high-frequency short Q&A.")),
            new(Loc.T("资源", "Resources"), Loc.T("平均输出 token", "Avg Output Tokens"), Num(avgOutputTokens, "N0"),
                Loc.T("token/请求", "token/request"),
                Loc.T("输出偏长，decode 占用高，长回答场景更吃解码能力。",
                    "Longer output consumes more decode; long-response scenarios demand more decode capability."),
                Loc.T("输出较短，decode 压力小，更适合短回答。",
                    "Shorter output puts less pressure on decode; better suited to short responses.")),
            new(Loc.T("资源", "Resources"), Loc.T("缓存口径", "Cache Mode"), cacheMode, "",
                Loc.T("热缓存会显著提高 prefill 有效容量；冷缓存结果更保守。",
                    "Warm cache significantly increases effective prefill capacity; cold-cache results are more conservative."),
                Loc.T("冷缓存结果反映首次请求表现，不代表生产缓存命中后的能力。",
                    "Cold-cache results reflect first-request behavior and do not represent capability after production cache hits.")),
            new(Loc.T("资源", "Resources"), Loc.T("prefill:decode 需求比", "prefill:decode Demand Ratio"),
                Num(demandRatio, "N1") + ":1", "",
                Loc.T("输入 token 远多于输出，prefill 更容易先成为瓶颈。",
                    "Input tokens far exceed output tokens; prefill is more likely to become the bottleneck first."),
                Loc.T("输出 token 相对更多，decode 更容易先成为瓶颈。",
                    "Output tokens are relatively larger; decode is more likely to become the bottleneck first.")),
        };
    }

    private static string BuildTestConditions(
        IReadOnlyList<LevelResult> levels, AssessmentQuotaSnapshot? quota, int targetUsers, string intensityLabel)
    {
        if (levels.Count == 0)
            return Loc.T("未提供压测档位（无可用数据）；", "No load-test levels provided (no usable data); ") +
                   (quota is null
                       ? Loc.T("未做配额探测。", "quota probe not performed.")
                       : Loc.T("已结合配额探测。", "quota probe included."));

        var minSuccess = levels.Min(l => l.Success);
        var sampleText = minSuccess >= 20
            ? Loc.F("各档成功样本均 ≥20，样本充足（最小 {0} 个）",
                "All levels have ≥20 successful samples, sufficient sample size (minimum {0})", minSuccess)
            : Loc.F("最小档成功样本仅 {0} 个，样本偏少",
                "The smallest level has only {0} successful samples, sample size is low", minSuccess);
        var quotaText = quota is null
            ? Loc.T("未做配额探测", "Quota probe not performed")
            : Loc.T("已结合配额探测数据（仅作参考，不直接压容量）",
                "Quota probe data included (for reference only, not used directly to cap capacity)");
        var targetText = targetUsers > 0
            ? Loc.F("目标 {0} 名注册用户", "target {0} registered users", targetUsers)
            : Loc.T("目标人数自动档位（100/500/1000/2000）", "automatic target tiers (100/500/1000/2000)");
        return Loc.F(
            "共 {0} 个压测档位；{1}；{2}；人数口径：{3}，使用强度「{4}」，按场景活跃比例与峰值系数折算；" +
            "容量按各场景的首字等待与出字速度要求对应的达标档折算（同时要求无 429/错误、成功率 ≥99%），不使用合同 RPM/TPM。",
            "Total {0} load-test levels; {1}; {2}; user basis: {3}, usage intensity \"{4}\", " +
            "converted by scenario active ratio and peak factor; capacity is derived from the last tier meeting each scenario's " +
            "first-token wait and streaming-speed requirements (together with no 429/errors and success rate ≥99%), without using contract RPM/TPM.",
            levels.Count, sampleText, quotaText, targetText, intensityLabel);
    }

    private static string? BuildWarning(
        IReadOnlyList<LevelResult> levels, LevelResult? selected, double measuredAvgInput)
    {
        var warnings = new List<string>();
        if (selected is null)
        {
            warnings.Add(Loc.T("没有压测档位数据，无法评估服务能力",
                "No load-test level data; unable to assess service capability"));
        }
        else
        {
            if (selected.Success < 20)
                warnings.Add(Loc.F("所选安全档成功样本仅 {0} 个（<20），结论仅供参考",
                    "The selected safe level has only {0} successful samples (<20); conclusions are for reference only",
                    selected.Success));
            if (selected.Tpm is null)
                warnings.Add(Loc.T("该档未返回 usage / token 统计，TPM 与按量场景折算不可用",
                    "This level returned no usage / token statistics; TPM and token-based scenario conversion are unavailable"));
            if (measuredAvgInput < 32)
                warnings.Add(Loc.F(
                    "本次压测平均输入仅 {0:0.#} token，prefill 能力未纳入折算；" +
                    "请用与目标场景匹配的输入负载（如 8K / 32K）复测",
                    "Average input in this load test is only {0:0.#} tokens; prefill capacity is not included in the conversion; " +
                    "re-test with an input load matching the target scenario (e.g. 8K / 32K)",
                    measuredAvgInput));
        }
        return warnings.Count > 0 ? string.Join(Loc.T("；", "; "), warnings) : null;
    }

    private static string Num(double? value, string format)
        => value is double d && double.IsFinite(d)
            ? d.ToString(format, CultureInfo.InvariantCulture)
            : "—";

    private static double Sanitize(double value)
        => double.IsFinite(value) && value > 0 ? value : 0;

    private static bool NearlyEqual(double a, double b)
        => double.IsFinite(a) && double.IsFinite(b) &&
           Math.Abs(a - b) <= 1e-9 * Math.Max(1, Math.Max(Math.Abs(a), Math.Abs(b)));
}
