using System.Globalization;

namespace MultimodalTool.Core;

/// <summary>
/// “模型服务能力评估”的纯计算核心：把并发/速率压测的分档结果，
/// 折算成“安全档容量 + 可服务人数 + 指标解释”。
/// 只做本地计算，不发起网络请求、不引用 UI / Report；所有输入均做 null 安全与除零保护。
/// </summary>
public static class ServiceAssessmentService
{
    private static readonly IReadOnlyList<CustomerScenario> Defaults = new CustomerScenario[]
    {
        // 输入/输出 token、请求时长、活跃人均 RPM、忙时活跃比例、峰值系数、目标单路速度
        new("chat", "轻量客服", 1000, 500, 10, 2.0, 0.9, 1.5, 12, 0.30),
        new("office", "办公助手", 8000, 1000, 30, 0.5, 0.4, 1.5, 12, 0.50),
        new("rag", "知识库问答", 16000, 800, 20, 0.5, 0.4, 1.5, 12, 0.60),
        new("coding", "编码助手", 32000, 2000, 60, 1.0 / 3.0, 0.6, 1.5, 30, 0.60),
        new("agent", "通用 Agent", 32000, 2000, 120, 0.2, 0.5, 1.5, 15, 0.50),
        new("longdoc", "长文档审阅", 64000, 2000, 120, 0.1, 0.3, 1.5, 10, 0.30),
        new("repo", "仓库级编码", 128000, 4000, 300, 0.1, 0.2, 1.5, 10, 0.40),
    };

    /// <summary>内置七套人员场景画像。</summary>
    public static IReadOnlyList<CustomerScenario> DefaultScenarios => Defaults;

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
        bool useBuiltInCache = true)
    {
        var list = (levels ?? Array.Empty<LevelResult>())
            .Where(l => l is not null)
            .ToList();
        buckets = (buckets ?? Array.Empty<AssessmentBucket>())
            .Where(b => b is not null)
            .Select(b => b.Snapshots.Count > 0
                ? b
                : b with { Snapshots = BuildSnapshots(b.Levels, b.LastHealthy) })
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
        var rpmSource = contractRpmValue > 0 ? "合同 RPM" : "实测 RPM";
        var tpmSource = contractTpmValue is not null ? "合同 TPM" : "实测 TPM";
        var concSource = contractConcurrencyValue is not null ? "合同/实测并发" : "实测安全并发";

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
            var bucket = buckets
                .OrderBy(b => Math.Abs(Math.Log(Math.Max(1, s.InputTokens) / (double)Math.Max(1, b.InputTokens))))
                .FirstOrDefault();
            if (bucket is null) return null;
            var ratio = s.InputTokens / (double)Math.Max(1, bucket.InputTokens);
            return ratio is >= 0.5 and <= 2.0 ? bucket : null;
        }

        ScenarioCapacity CapFor(CustomerScenario s, double factor)
        {
            var bucket = BucketFor(s);
            var hasBuckets = buckets is { Count: > 0 };
            var br = bucket?.SafeRpm ?? (hasBuckets ? 0 : rpmLimit);
            var bt = bucket?.SafeTpm ?? (hasBuckets ? null : tpmLimit);
            var bc = bucket?.SafeConcurrency ?? (hasBuckets ? 0 : concurrencyLimit);
            var bp = bucket?.PrefillTps ?? (hasBuckets ? null : prefillCapacity);
            var bd = bucket?.DecodeTps ?? (hasBuckets ? null : decodeCapacity);
            if (useBuiltInCache && bp is double prefill)
            {
                var h = Math.Clamp(s.CacheHitRate, 0, 1);
                bp = prefill / ((1 - h) + h * readCost);
            }
            var source = bucket is not null ? bucket.Name : (hasBuckets ? "未验证" : rpmSource);
            return FoldScenario(s, br, bt, bc, bp, bd, factor, target, measuredOutputTps, measuredAvgInput,
                source, source, bucket is not null ? $"{bucket.Name} 并发" : (hasBuckets ? "未验证" : concSource));
        }

        var capacities = resolvedScenarios.Select(s => CapFor(s, intensityFactor)).ToList();

        // 自动推演三档使用强度，报告不再让用户单独选一个全局强度。
        var bands = new (string Label, double Factor)[]
        {
            ("轻量 0.6×", 0.6),
            ("日常 1.0×", 1.0),
            ("重度 2.0×", 2.0),
        };
        var scenarioBands = bands.Select(b => new ScenarioBand(
            b.Label, b.Factor,
            resolvedScenarios.Select(s => CapFor(s, b.Factor)).ToList())).ToList();
        var targetBands = target > 0
            ? new[] { target }
            : new[] { 100, 500, 1000, 2000 };

        List<ScenarioCapacity>? cacheScenarios = null;

        // 不再由用户选“报告主场景”：自动取日常强度下“已验证且可服务人数最少”的场景作为最紧场景。
        var verified = capacities.Where(c => c.MaxRegisteredUsers > 0).ToList();
        var primary = verified.Count > 0
            ? verified.OrderBy(c => c.MaxRegisteredUsers).ThenBy(c => c.Scenario.Key).First()
            : capacities.FirstOrDefault();
        var (primaryBottleneck, shortBottleneck) =
            ResolvePrimaryBottleneck(primary, selected, measuredInputTps, measuredOutputTps);

        var headline = BuildHeadline(capacities, shortBottleneck, target);
        var bottleneckDetail = BuildBottleneckDetail(primary, rpmLimit, tpmLimit, concurrencyLimit,
            prefillCapacity, decodeCapacity);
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

        var testConditions = BuildTestConditions(list, quota, target, intensityLabel);
        var warning = BuildWarning(list, selected, measuredAvgInput);
        if (measuredAvgInput > 0 && resolvedScenarios.Any(s => s.InputTokens > measuredAvgInput * 2))
        {
            var maxScenarioInput = resolvedScenarios.Max(s => s.InputTokens);
            var note = $"本次压测平均输入约 {measuredAvgInput:0} token，小于部分场景（最高 {maxScenarioInput:0}），" +
                       "这些场景的 prefill 未匹配、未用于折算；建议用对应输入负载复测";
            warning = string.IsNullOrWhiteSpace(warning) ? note : warning + "；" + note;
        }
        if (inputTokensEstimated)
        {
            var reported = selected?.AvgInputTokens ?? 0;
            var note = $"供应商返回平均输入仅 {reported:0.#} token，已按本次负载约 {expectedInputTokens} token 估算 prefill/TPM";
            warning = string.IsNullOrWhiteSpace(warning) ? note : warning + "；" + note;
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
            PrimaryScenario: primaryKey ?? "",
            UsageIntensity: intensityLabel ?? "日常",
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
            MeasuredCacheHitRate: selected?.CacheHitRate,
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
            Warning: warning);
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
                Health: HealthOf(level),
                ErrorSummary: level.ErrorSummary ?? "",
                Strict: level.Strict,
                TtftSloMs: level.TtftSloMs,
                GoodRate: level.GoodRate,
                IsSelected: ReferenceEquals(level, selected)));
        }
        return list;
    }

    private static string HealthOf(LevelResult level)
    {
        if (level.Planned <= 0) return "无样本";
        if (level.Success <= 0) return "全部失败";
        if (level.Throttled > 0) return "触发限流";
        if (level.SuccessRate < 99) return "成功率不足";
        return "健康";
    }

    /// <summary>解释安全并发由哪一项约束决定，避免把“规划余量”误读成“实测上限”。</summary>
    private static string BuildSafeConcurrencyBasis(
        LevelResult? selected, IReadOnlyList<AssessmentLevelSnapshot> snapshots,
        double factor, double safeConcurrency)
    {
        if (selected is null)
            return "本次没有可用档位，无法给出安全并发。";

        var healthy = snapshots
            .Where(s => s.Health == "健康")
            .OrderByDescending(s => s.Concurrency)
            .FirstOrDefault();
        var highestTested = snapshots.Count > 0
            ? snapshots.OrderByDescending(s => s.Concurrency).First().Concurrency
            : 0;
        var perfSafe = (healthy?.Concurrency ?? 0) * factor;
        var parts = new List<string>
        {
            $"实测健康档 {healthy?.Concurrency ?? 0:0.#} 路 × 安全系数 {factor:0.0} = {perfSafe:0.#} 路",
        };

        var unhealthy = snapshots.Where(s => s.Health != "健康").ToList();
        if (unhealthy.Count > 0)
            parts.Add("未计入健康档：" + string.Join("、", unhealthy.Select(s =>
                $"{s.Concurrency:0.#} 路（{s.Health}{(string.IsNullOrWhiteSpace(s.ErrorSummary) ? "" : "，" + s.ErrorSummary)}）")));

        if (healthy is not null && highestTested > healthy.Concurrency)
            parts.Add($"更高于 {healthy.Concurrency:0.#} 路的档位未通过健康判定，所以安全并发停在这里");
        else
            parts.Add("本次已测到最高档仍未出现限流或成功率跌破 99%，安全并发是再打折扣的规划值，不是限流阈值");

        parts.Add("分输入档模式下按对应输入档的最后健康档折算，不再用合同 RPM/TPM 限制容量");
        return string.Join("；", parts) + "。";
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
        string rpmSource, string tpmSource, string concSource)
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
            prefillMatched ? "实测 prefill" : ""));
        caps.Add(("解码 输出", decodeLimit is double dc ? Cap(dc, reqOutputTps) : double.PositiveInfinity, "实测 decode"));

        string bottleneck = "数据不足";
        string bottleneckSource = "";
        var min = double.PositiveInfinity;
        foreach (var cap in caps)
            if (cap.Value < min) { min = cap.Value; bottleneck = cap.Name; bottleneckSource = cap.Source; }
        // 数值接近时按 prefill → decode → 并发 → RPM → TPM 的优先级给出更可解释的结论
        foreach (var cap in caps)
            if (NearlyEqual(min, cap.Value)) { bottleneck = cap.Name; bottleneckSource = cap.Source; break; }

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
            s, maxRegistered, maxActive, bottleneck, bottleneckSource, prefillMatched,
            reqRpm, reqTpm, reqConcurrency,
            target, targetRpm, targetTpm, targetConcurrency, targetInputTps, targetOutputTps,
            throughputUsers);
    }

    private static (string Phrase, string Short) ResolvePrimaryBottleneck(
        ScenarioCapacity? primary, LevelResult? selected,
        double? measuredInputTps, double? measuredOutputTps)
    {
        if (primary is null || selected is null || primary.Bottleneck == "数据不足")
            return ("数据不足", "数据不足");

        switch (primary.Bottleneck)
        {
            case "并发":
                return ("并发偏紧", "并发");
            case "RPM":
                return ("配额偏紧", "配额");
            case "prefill 输入":
                return ("prefill 偏紧", "prefill");
            case "解码 输出":
                return ("解码偏紧", "解码");
            case "TPM":
            {
                bool prefill;
                if (measuredInputTps is double it && it > 0 &&
                    measuredOutputTps is double ot && ot > 0)
                {
                    // 用每场景输入/输出 token 在各自吞吐下的“占用时间”比较，谁更慢谁更紧。
                    var inputLoad = Sanitize(primary.Scenario.InputTokens) / it;
                    var outputLoad = Sanitize(primary.Scenario.OutputTokens) / ot;
                    prefill = inputLoad >= outputLoad;
                }
                else
                {
                    prefill = Sanitize(primary.Scenario.InputTokens) >= Sanitize(primary.Scenario.OutputTokens);
                }
                return prefill ? ("prefill 偏紧", "prefill") : ("解码偏紧", "解码");
            }
            default:
                return ("数据不足", "数据不足");
        }
    }

    private static string BuildHeadline(IReadOnlyList<ScenarioCapacity> capacities, string shortBottleneck, int target)
    {
        var verified = capacities.Where(c => c.MaxRegisteredUsers > 0).ToList();
        if (verified.Count == 0)
            return "当前压测数据不足，暂无法给出可服务人数估算。";
        static string People(double value) => value > 0 && value < 1 ? "<1" : value.ToString("N0", CultureInfo.InvariantCulture);
        var ordered = verified.OrderBy(c => c.MaxRegisteredUsers).ToList();
        var worst = ordered[0];
        var min = worst.MaxRegisteredUsers;
        var max = ordered[^1].MaxRegisteredUsers;
        var range = Math.Abs(max - min) < 0.5 ? People(max) : $"{People(min)}–{People(max)}";
        var unverified = capacities.Count - verified.Count;
        var text = $"日常强度下，已验证的 {verified.Count} 个场景可服务约 {range} 名注册用户；" +
                   $"最紧的是 {worst.Scenario.Name}（{shortBottleneck}）。" +
                   (unverified > 0 ? $" 另有 {unverified} 个场景未验证，需对应输入档补测。" : "");
        if (target > 0)
        {
            var enough = capacities.Count(c => c.MaxRegisteredUsers >= target * 0.95);
            text += $" 目标 {target.ToString("N0", CultureInfo.InvariantCulture)} 人：{enough}/{capacities.Count} 个场景满足。";
        }
        else
        {
            text += " 报告另给 100 / 500 / 1000 / 2000 人的达标表。";
        }
        return text;
    }

    private static BottleneckDetail? BuildBottleneckDetail(
        ScenarioCapacity? primary, double rpmLimit, double? tpmLimit, double concurrencyLimit,
        double? prefillLimit, double? decodeLimit)
    {
        if (primary is null) return null;
        var kind = primary.Bottleneck;
        var source = string.IsNullOrWhiteSpace(primary.BottleneckSource) ? "实测能力" : primary.BottleneckSource;
        var target = primary.TargetUsers > 0 ? primary.TargetUsers : 1000;
        var targetActive = target * Math.Clamp(primary.Scenario.ActiveRatio, 0.01, 1.0);
        var targetRpm = primary.RequiredRpmPerRegistered * target;
        var targetTpm = primary.RequiredTpmPerRegistered * target;
        var targetConcurrency = primary.RequiredConcurrencyPerRegistered * target;
        var targetInput = targetRpm * primary.Scenario.InputTokens / 60.0;
        var targetOutput = targetRpm * primary.Scenario.OutputTokens / 60.0;
        var effect = $"以 {target.ToString("N0", CultureInfo.InvariantCulture)} 名注册用户为参考" +
                     $"（忙时活跃约 {targetActive.ToString("N0", CultureInfo.InvariantCulture)} 名）需要 " +
                     $"{targetRpm:0} RPM、{targetConcurrency:0.#} 路并发、" +
                     $"{targetInput:0} 输入 tok/s、{targetOutput:0} 输出 tok/s；" +
                     $"当前可服务约 {primary.MaxRegisteredUsers:0.#} 名注册 / {primary.MaxActiveUsers:0.#} 名活跃。";

        switch (kind)
        {
            case "RPM":
                return new BottleneckDetail("RPM", source,
                    $"{rpmLimit:0.#}", "req/min", $"{targetRpm:0.#} req/min", effect,
                    source.StartsWith("合同", StringComparison.Ordinal)
                        ? "RPM 是合同配额：向上游申请提高每分钟请求数，或按团队拆分多个 key。"
                        : "RPM 受实测服务能力限制：增加实例、缩短请求时长，或提高并发以摊薄单请求等待。");
            case "TPM":
                return new BottleneckDetail("TPM", source,
                    $"{tpmLimit ?? 0:0}", "token/min", $"{targetTpm:0} token/min", effect,
                    source.StartsWith("合同", StringComparison.Ordinal)
                        ? "TPM 是合同配额：提高上游 TPM，或缩短输入/输出、提高缓存命中率来降低每请求 token。"
                        : "TPM 受实测服务能力限制：增加实例或缩短上下文；单纯加 RPM 不会提高 TPM。");
            case "并发":
                return new BottleneckDetail("并发", source,
                    $"{concurrencyLimit:0.#}", "路", $"{targetConcurrency:0.#} 路", effect,
                    source.StartsWith("合同", StringComparison.Ordinal)
                        ? "并发是合同/服务上限：向上游申请提高并发路数，或让长请求错峰、缩短占用时长。"
                        : "并发受实测服务能力限制：先用长请求重测 128/256/512 路，确认是合同上限还是服务上限。");
            case "prefill 输入":
                return new BottleneckDetail("prefill 输入", "实测 prefill 吞吐",
                    $"{prefillLimit ?? 0:0}", "tok/s", $"{targetInput:0} tok/s", effect,
                    "prefill 受算力/输入长度限制：增加 prefill 实例、缩短检索上下文、开启前缀缓存，或做 P/D 分离。");
            case "解码 输出":
                return new BottleneckDetail("解码 输出", "实测 decode 吞吐",
                    $"{decodeLimit ?? 0:0}", "tok/s", $"{targetOutput:0} tok/s", effect,
                    "decode 受显存带宽与批处理限制：增加 decode 实例、降低单路输出速度目标，或优化批处理。");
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
            new("容量", "实测安全并发", Num(safeConcurrency, "N1"), "并发",
                "可同时承接更多长连接，适合多用户并发的流式请求。",
                "同时承接能力有限，多用户并发时更容易排队等待。"),
            new("容量", "实测安全 RPM", Num(safeRpm, "N0"), "req/min",
                "每分钟能消化的请求多，适合高频短请求业务。",
                "每分钟请求速率上限低，高频业务会较早被限流。"),
            new("容量", "实测安全 TPM", Num(safeTpm, "N0"), "token/min",
                "每分钟可处理的 token 多，适合长文本与大上下文业务。",
                "token 吞吐上限低，长上下文场景会较早撞墙。"),
            new("容量", "实测 RPM", Num(measuredRpm, "N0"), "req/min",
                "压测时实际达成的请求速率高，说明速率承载不错。",
                "压测实际达成的请求速率偏低，速率侧仍有裕量或受抽稀影响。"),
            new("容量", "实测 TPM", Num(measuredTpm, "N0"), "token/min",
                "实测 token 吞吐高，单位时间可承载更多内容。",
                "实测 token 吞吐偏低，长文与大批量场景需留意。"),

            new("体验", "首 Token P50", Num(ttftP50, "N0"), "ms",
                "一半请求首字等待超过该值，用户会感到明显迟滞。",
                "一半请求首字很快返回，交互起步更顺畅。"),
            new("体验", "首 Token P90", Num(ttftP90, "N0"), "ms",
                "九成请求首字等待不超过该值；生产常用的尾延迟口径。",
                "九成请求首字都很快，交互体验稳定。"),
            new("体验", "首 Token P95", Num(ttftP95, "N0"), "ms",
                "峰值时首字明显变慢，尾部用户体验欠佳。",
                "峰值时首字依然稳定，体验波动小。"),
            new("体验", $"单流吞吐 P50（{Num(measuredConcurrency, "N1")} 路并发）", Num(tpsP50, "N1"), "tok/s",
                "单条流式输出快，长回答阅读更连贯。",
                "单条输出偏慢，长回答整体耗时更久。"),
            new("体验", $"单流吞吐 P95（{Num(measuredConcurrency, "N1")} 路并发）", Num(tpsP95, "N1"), "tok/s",
                "大多数请求单流输出都较快。",
                "部分请求单流输出明显偏慢，尾部体验有落差。"),
            new("体验", "输出 TPOT P50", Num(tpotP50, "N0"), "ms/token",
                "每个 token 间隔长，吐字偏慢，长回答更耗时。",
                "每个 token 间隔短，吐字快，阅读更流畅。"),
            new("体验", "请求耗时 P90", Num(durationP90, "N0"), "ms",
                "九成请求都能在此时间内完成，慢请求仍偏多。",
                "绝大多数请求很快完成，尾部耗时可控。"),

            new("资源", "平均在途", Num(avgInflight, "N1"), "请求",
                "同一时刻在途请求多，说明并发被较充分占用。",
                "在途请求少，可能并发尚未被用满或到达速率偏低。"),
            new("资源", "错误率", Num(errorRate, "N1"), "%",
                "失败比例高，服务稳定性需重点关注。",
                "失败比例低，调用整体稳定。"),
            new("资源", "限流次数", Num(throttled, "N0"), "次",
                "触发限流多，说明已打到速率或配额上限。",
                "基本未触发限流，速率侧尚有余量。"),
            new("资源", "实测输入吞吐", Num(measuredInputTps, "N1"), "tok/s",
                "输入（prefill）吞吐高，长提示处理能力强。",
                "输入吞吐偏低，长提示或大上下文处理会偏慢。"),
            new("资源", "实测输出吞吐", Num(measuredOutputTps, "N1"), "tok/s",
                "输出（解码）吞吐高，长回答生成能力强。",
                "输出吞吐偏低，长回答批量生成会更慢。"),
            new("资源", "平均输入 token", Num(avgInputTokens, "N0"), "token/请求",
                "输入偏长，prefill 消耗高，长上下文场景需关注首字。",
                "输入较短，prefill 压力小，更适合高频短问答。"),
            new("资源", "平均输出 token", Num(avgOutputTokens, "N0"), "token/请求",
                "输出偏长，decode 占用高，长回答场景更吃解码能力。",
                "输出较短，decode 压力小，更适合短回答。"),
            new("资源", "缓存口径", cacheMode, "",
                "热缓存会显著提高 prefill 有效容量；冷缓存结果更保守。",
                "冷缓存结果反映首次请求表现，不代表生产缓存命中后的能力。"),
            new("资源", "prefill:decode 需求比", Num(demandRatio, "N1") + ":1", "",
                "输入 token 远多于输出，prefill 更容易先成为瓶颈。",
                "输出 token 相对更多，decode 更容易先成为瓶颈。"),
        };
    }

    private static string BuildTestConditions(
        IReadOnlyList<LevelResult> levels, AssessmentQuotaSnapshot? quota, int targetUsers, string intensityLabel)
    {
        if (levels.Count == 0)
            return "未提供压测档位（无可用数据）；" + (quota is null ? "未做配额探测。" : "已结合配额探测。");

        var minSuccess = levels.Min(l => l.Success);
        var sampleText = minSuccess >= 20
            ? $"各档成功样本均 ≥20，样本充足（最小 {minSuccess} 个）"
            : $"最小档成功样本仅 {minSuccess} 个，样本偏少";
        var quotaText = quota is null ? "未做配额探测" : "已结合配额探测数据（仅作参考，不直接压容量）";
        return $"共 {levels.Count} 个压测档位；{sampleText}；{quotaText}；" +
               $"人数口径：{(targetUsers > 0 ? $"目标 {targetUsers} 名注册用户" : "目标人数自动档位（100/500/1000/2000）")}，" +
               $"使用强度「{intensityLabel}」，按场景活跃比例与峰值系数折算；容量按输入档实测上限与输入/输出吞吐折算，不使用合同 RPM/TPM。";
    }

    private static string? BuildWarning(
        IReadOnlyList<LevelResult> levels, LevelResult? selected, double measuredAvgInput)
    {
        var warnings = new List<string>();
        if (selected is null)
        {
            warnings.Add("没有压测档位数据，无法评估服务能力");
        }
        else
        {
            if (selected.Success < 20)
                warnings.Add($"所选安全档成功样本仅 {selected.Success} 个（<20），结论仅供参考");
            if (selected.Tpm is null)
                warnings.Add("该档未返回 usage / token 统计，TPM 与按量场景折算不可用");
            if (measuredAvgInput < 32)
                warnings.Add($"本次压测平均输入仅 {measuredAvgInput:0.#} token，prefill 能力未纳入折算；" +
                             "请用与目标场景匹配的输入负载（如 8K / 32K）复测");
        }
        return warnings.Count > 0 ? string.Join("；", warnings) : null;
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
