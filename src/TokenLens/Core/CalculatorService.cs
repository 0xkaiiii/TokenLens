using System.Globalization;

namespace MultimodalTool.Core;

// 成本与容量测算的纯计算核心。
// 所有价格统一为「人民币 / 百万 token」（缓存价同口径）。
// 纯本地计算，不发起任何网络请求；所有输入均做 null 安全、越界钳制与除零保护。

/// <summary>成本毛利模型输入。价格单位均为 ¥ / 百万 token。</summary>
public sealed record CostInputs
{
    // 上游成本价
    public decimal InputPricePerM { get; init; }
    public decimal OutputPricePerM { get; init; }
    /// <summary>命中缓存的输入 token 单价。</summary>
    public decimal CachePricePerM { get; init; }

    // 对客户销售价
    public decimal SellInputPerM { get; init; } = 10m;
    public decimal SellOutputPerM { get; init; } = 30m;
    /// <summary>对客户的缓存输入单价。</summary>
    public decimal SellCachePerM { get; init; } = 2m;

    // 业务口径
    public double InputTokensPerRequest { get; init; } = 2000;
    public double OutputTokensPerRequest { get; init; } = 500;
    /// <summary>缓存命中率，0–1。</summary>
    public double CacheHitRate { get; init; } = 0;
    public double RequestsPerMonth { get; init; } = 10_000;

    /// <summary>每月固定成本（可选）；按 Utilization 摊销。</summary>
    public decimal FixedMonthlyCost { get; init; }
    /// <summary>自营利用率，0–1；用于摊销固定成本，默认 1。</summary>
    public double Utilization { get; init; } = 1;
}

/// <summary>某一缓存命中率下的毛利情景。</summary>
public sealed record CostScenario
{
    public double CacheHitRate { get; init; }
    public decimal CostPerRequest { get; init; }
    public decimal RevenuePerRequest { get; init; }
    public decimal GrossProfitPerRequest { get; init; }
    public decimal GrossMargin { get; init; }
}

/// <summary>成本毛利模型结果。毛利率为 0–1 的比例。</summary>
public sealed record CostResult
{
    public decimal UpstreamCostPerRequest { get; init; }
    public decimal RevenuePerRequest { get; init; }
    public decimal GrossProfitPerRequest { get; init; }
    /// <summary>毛利率，0–1；收入为 0 时为 0。</summary>
    public decimal GrossMargin { get; init; }

    public decimal MonthlyVariableCost { get; init; }
    public decimal MonthlyFixedCost { get; init; }
    public decimal MonthlyCost { get; init; }
    public decimal MonthlyRevenue { get; init; }
    public decimal MonthlyGrossProfit { get; init; }

    /// <summary>保持输出售价与缓存价相对关系不变时的保本销售输入价（¥/百万 token）。</summary>
    public decimal BreakEvenSellInputPerM { get; init; }
    /// <summary>保持输入售价不变时的保本销售输出价（¥/百万 token）。</summary>
    public decimal BreakEvenSellOutputPerM { get; init; }

    /// <summary>缓存命中率敏感性：0% / 25% / 50% / 75%。</summary>
    public IReadOnlyList<CostScenario> CacheSensitivity { get; init; } = Array.Empty<CostScenario>();
}

/// <summary>自营容量模型输入。</summary>
public sealed record SelfHostInputs
{
    public decimal FixedMonthlyCost { get; init; } = 30_000m;
    /// <summary>利用率，0–1。</summary>
    public double Utilization { get; init; } = 0.6;
    /// <summary>实测聚合输出吞吐，tok/s。</summary>
    public double MeasuredAggregateTps { get; init; } = 2000;
    /// <summary>输入 token ÷ 输出 token，默认 9。</summary>
    public double InputOutputRatio { get; init; } = 9;
    public int DaysPerMonth { get; init; } = 30;
    /// <summary>对外销售均价（输入 + 输出合计口径），¥/百万 token。</summary>
    public decimal SellPricePerM { get; init; } = 10m;
}

/// <summary>自营容量模型结果。</summary>
public sealed record SelfHostResult
{
    public double DailyOutputTokens { get; init; }
    public double MonthlyOutputTokens { get; init; }
    public double MonthlyInputTokens { get; init; }
    public double MonthlyTotalTokens { get; init; }
    /// <summary>单位成本（输入 + 输出合计），¥/百万 token。</summary>
    public decimal UnitCostPerMillionTokens { get; init; }
    /// <summary>按输出 token 折算的单位成本，¥/百万输出 token。</summary>
    public decimal UnitCostPerMillionOutputTokens { get; init; }
    public decimal MonthlyRevenue { get; init; }
    public decimal MonthlyGrossProfit { get; init; }
    public decimal GrossMargin { get; init; }
}

/// <summary>超售模型输入。</summary>
public sealed record OversellInputs
{
    public double PoolTpm { get; init; } = 10_000_000;
    public double PoolRpm { get; init; } = 60_000;
    public double PoolConcurrency { get; init; } = 2000;

    public double CustomerPeakTpm { get; init; } = 100_000;
    public double CustomerPeakRpm { get; init; } = 600;
    public double CustomerPeakConcurrency { get; init; } = 20;

    public int CustomerCount { get; init; } = 50;
    /// <summary>同时峰值系数，0–1，默认 0.7；意味着各客户峰值并非全部同时发生。</summary>
    public double CoincidenceFactor { get; init; } = 0.7;
}

/// <summary>超售模型结果。三个维度（TPM / RPM / 并发）分别给出售出、超售比、预期同时峰值与余量。</summary>
public sealed record OversellResult
{
    public double SoldTpm { get; init; }
    public double SoldRpm { get; init; }
    public double SoldConcurrency { get; init; }

    public double OversellRatioTpm { get; init; }
    public double OversellRatioRpm { get; init; }
    public double OversellRatioConcurrency { get; init; }

    public double ExpectedTpm { get; init; }
    public double ExpectedRpm { get; init; }
    public double ExpectedConcurrency { get; init; }

    /// <summary>池减预期同时峰值；为负表示预期峰值已超过池容量。</summary>
    public double RemainingTpm { get; init; }
    public double RemainingRpm { get; init; }
    public double RemainingConcurrency { get; init; }

    /// <summary>建议最大售出量 = 池容量 × 0.8 ÷ 同时峰值系数。</summary>
    public double RecommendedMaxSoldTpm { get; init; }
    public double RecommendedMaxSoldRpm { get; init; }
    public double RecommendedMaxSoldConcurrency { get; init; }
}

/// <summary>容量估算输入。</summary>
public sealed record CapacityInputs
{
    public int Users { get; init; } = 1000;
    public double StreamsPerUser { get; init; } = 1;
    public double InputTokens { get; init; } = 2000;
    public double OutputTokens { get; init; } = 500;
    /// <summary>单流输出速率，tok/s。</summary>
    public double SingleStreamTps { get; init; } = 50;
    /// <summary>平均单请求耗时，秒。</summary>
    public double AvgRequestSeconds { get; init; } = 30;
    /// <summary>实测单实例聚合输出吞吐，tok/s。</summary>
    public double MeasuredAggregateTpsPerInstance { get; init; } = 2000;
}

/// <summary>容量估算结果。</summary>
public sealed record CapacityResult
{
    public int RequiredConcurrency { get; init; }
    public double RequiredRpm { get; init; }
    /// <summary>所需 TPM（输入 + 输出合计）。</summary>
    public double RequiredTpm { get; init; }
    /// <summary>所需输出 TPM。</summary>
    public double RequiredOutputTpm { get; init; }
    public double RequiredAggregateOutputTps { get; init; }
    public int RequiredInstances { get; init; }
}

/// <summary>成本与容量测算的纯计算核心。</summary>
public static class CalculatorService
{
    private const decimal TokenUnit = 1_000_000m;

    // ---------- 成本毛利 ----------

    public static CostResult EstimateCost(CostInputs? inputs)
    {
        var i = inputs ?? new CostInputs();
        var rate = Clamp01(i.CacheHitRate);

        var hit = CostWithRate(i, rate);
        var monthlyRequests = ToDecimal(Math.Max(0, i.RequestsPerMonth));
        var variableCost = hit.Cost * monthlyRequests;
        var fixedMonthly = i.FixedMonthlyCost > 0
            ? i.FixedMonthlyCost / ToDecimal(ClampUtilization(i.Utilization))
            : 0m;
        var revenue = hit.Revenue * monthlyRequests;
        var totalCost = variableCost + fixedMonthly;
        var profit = revenue - totalCost;

        var scenarios = new[] { 0.0, 0.25, 0.5, 0.75 }
            .Select(r =>
            {
                var s = CostWithRate(i, r);
                return new CostScenario
                {
                    CacheHitRate = r,
                    CostPerRequest = s.Cost,
                    RevenuePerRequest = s.Revenue,
                    GrossProfitPerRequest = s.Revenue - s.Cost,
                    GrossMargin = Margin(s.Revenue - s.Cost, s.Revenue),
                };
            })
            .ToList();

        return new CostResult
        {
            UpstreamCostPerRequest = hit.Cost,
            RevenuePerRequest = hit.Revenue,
            GrossProfitPerRequest = hit.Revenue - hit.Cost,
            GrossMargin = Margin(hit.Revenue - hit.Cost, hit.Revenue),
            MonthlyVariableCost = variableCost,
            MonthlyFixedCost = fixedMonthly,
            MonthlyCost = totalCost,
            MonthlyRevenue = revenue,
            MonthlyGrossProfit = profit,
            BreakEvenSellInputPerM = BreakEvenInput(i, hit),
            BreakEvenSellOutputPerM = BreakEvenOutput(i, hit),
            CacheSensitivity = scenarios,
        };
    }

    private static (decimal Cost, decimal Revenue) CostWithRate(CostInputs i, double rate)
    {
        var inTok = ToDecimal(Math.Max(0, i.InputTokensPerRequest));
        var outTok = ToDecimal(Math.Max(0, i.OutputTokensPerRequest));
        var hitTok = inTok * ToDecimal(Clamp01(rate));
        var missTok = inTok - hitTok;

        var cost = (missTok * i.InputPricePerM
                    + hitTok * i.CachePricePerM
                    + outTok * i.OutputPricePerM) / TokenUnit;
        var revenue = (missTok * i.SellInputPerM
                       + hitTok * i.SellCachePerM
                       + outTok * i.SellOutputPerM) / TokenUnit;
        return (cost, revenue);
    }

    private static decimal BreakEvenInput(CostInputs i, (decimal Cost, decimal Revenue) hit)
    {
        var inTok = ToDecimal(Math.Max(0, i.InputTokensPerRequest));
        var outTok = ToDecimal(Math.Max(0, i.OutputTokensPerRequest));
        var hitTok = inTok * ToDecimal(Clamp01(i.CacheHitRate));
        var missTok = inTok - hitTok;

        // 缓存售价随输入售价按当前比例同步变化。
        var cacheRatio = i.SellInputPerM > 0 ? i.SellCachePerM / i.SellInputPerM : 1m;
        if (cacheRatio < 0) cacheRatio = 0;
        var equivalentInputTokens = missTok + hitTok * cacheRatio;
        if (equivalentInputTokens <= 0) return 0m;

        var outputRevenue = outTok * i.SellOutputPerM / TokenUnit;
        var value = (hit.Cost - outputRevenue) * TokenUnit / equivalentInputTokens;
        return value > 0 ? value : 0m;
    }

    private static decimal BreakEvenOutput(CostInputs i, (decimal Cost, decimal Revenue) hit)
    {
        var inTok = ToDecimal(Math.Max(0, i.InputTokensPerRequest));
        var outTok = ToDecimal(Math.Max(0, i.OutputTokensPerRequest));
        var hitTok = inTok * ToDecimal(Clamp01(i.CacheHitRate));
        var missTok = inTok - hitTok;

        if (outTok <= 0) return 0m;
        var inputRevenue = (missTok * i.SellInputPerM + hitTok * i.SellCachePerM) / TokenUnit;
        var value = (hit.Cost - inputRevenue) * TokenUnit / outTok;
        return value > 0 ? value : 0m;
    }

    // ---------- 自营容量 ----------

    public static SelfHostResult EstimateSelfHost(SelfHostInputs? inputs)
    {
        var i = inputs ?? new SelfHostInputs();
        var utilization = ClampUtilization(i.Utilization);
        var tps = Math.Max(0, i.MeasuredAggregateTps);
        var days = Math.Max(0, i.DaysPerMonth);
        var ratio = Math.Max(0, i.InputOutputRatio);

        var dailyOutput = tps * 86_400.0 * utilization;
        var monthlyOutput = dailyOutput * days;
        var monthlyInput = monthlyOutput * ratio;
        var monthlyTotal = monthlyOutput + monthlyInput;

        decimal unitCost = 0m;
        decimal unitCostOutput = 0m;
        if (monthlyTotal > 0)
            unitCost = i.FixedMonthlyCost / ToDecimal(monthlyTotal) * TokenUnit;
        if (monthlyOutput > 0)
            unitCostOutput = i.FixedMonthlyCost / ToDecimal(monthlyOutput) * TokenUnit;

        var revenue = ToDecimal(monthlyTotal) / TokenUnit * i.SellPricePerM;
        var profit = revenue - i.FixedMonthlyCost;

        return new SelfHostResult
        {
            DailyOutputTokens = dailyOutput,
            MonthlyOutputTokens = monthlyOutput,
            MonthlyInputTokens = monthlyInput,
            MonthlyTotalTokens = monthlyTotal,
            UnitCostPerMillionTokens = unitCost,
            UnitCostPerMillionOutputTokens = unitCostOutput,
            MonthlyRevenue = revenue,
            MonthlyGrossProfit = profit,
            GrossMargin = Margin(profit, revenue),
        };
    }

    // ---------- 超售 ----------

    public static OversellResult EstimateOversell(OversellInputs? inputs)
    {
        var i = inputs ?? new OversellInputs();
        var count = ToDecimal(Math.Max(0, i.CustomerCount));
        var cf = Math.Clamp(i.CoincidenceFactor, 0.01, 1.0);

        var soldTpm = Math.Max(0, i.CustomerPeakTpm) * (double)count;
        var soldRpm = Math.Max(0, i.CustomerPeakRpm) * (double)count;
        var soldConc = Math.Max(0, i.CustomerPeakConcurrency) * (double)count;

        var poolTpm = Math.Max(0, i.PoolTpm);
        var poolRpm = Math.Max(0, i.PoolRpm);
        var poolConc = Math.Max(0, i.PoolConcurrency);

        var expectedTpm = soldTpm * cf;
        var expectedRpm = soldRpm * cf;
        var expectedConc = soldConc * cf;

        return new OversellResult
        {
            SoldTpm = soldTpm,
            SoldRpm = soldRpm,
            SoldConcurrency = soldConc,
            OversellRatioTpm = SafeRatio(soldTpm, poolTpm),
            OversellRatioRpm = SafeRatio(soldRpm, poolRpm),
            OversellRatioConcurrency = SafeRatio(soldConc, poolConc),
            ExpectedTpm = expectedTpm,
            ExpectedRpm = expectedRpm,
            ExpectedConcurrency = expectedConc,
            RemainingTpm = poolTpm - expectedTpm,
            RemainingRpm = poolRpm - expectedRpm,
            RemainingConcurrency = poolConc - expectedConc,
            RecommendedMaxSoldTpm = poolTpm * 0.8 / cf,
            RecommendedMaxSoldRpm = poolRpm * 0.8 / cf,
            RecommendedMaxSoldConcurrency = poolConc * 0.8 / cf,
        };
    }

    // ---------- 容量估算 ----------

    public static CapacityResult EstimateCapacity(CapacityInputs? inputs)
    {
        var i = inputs ?? new CapacityInputs();
        var users = Math.Max(0, i.Users);
        var streams = Math.Max(0, i.StreamsPerUser);
        var concurrency = (int)Math.Ceiling(users * streams);

        var seconds = Math.Max(0, i.AvgRequestSeconds);
        var rpm = seconds > 0 ? concurrency * 60.0 / seconds : 0;
        var inTok = Math.Max(0, i.InputTokens);
        var outTok = Math.Max(0, i.OutputTokens);

        var outputTps = concurrency * Math.Max(0, i.SingleStreamTps);
        var instanceTps = Math.Max(0, i.MeasuredAggregateTpsPerInstance);
        var instances = instanceTps > 0 ? (int)Math.Ceiling(outputTps / instanceTps) : 0;

        return new CapacityResult
        {
            RequiredConcurrency = concurrency,
            RequiredRpm = rpm,
            RequiredTpm = rpm * (inTok + outTok),
            RequiredOutputTpm = rpm * outTok,
            RequiredAggregateOutputTps = outputTps,
            RequiredInstances = instances,
        };
    }

    // ---------- 工具 ----------

    internal static double Clamp01(double value)
        => double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Clamp(value, 0, 1);

    internal static double ClampUtilization(double value)
        => double.IsNaN(value) || double.IsInfinity(value) ? 1 : Math.Clamp(value, 0.01, 1);

    private static decimal Margin(decimal profit, decimal revenue)
        => revenue > 0 ? profit / revenue : 0m;

    private static double SafeRatio(double numerator, double denominator)
        => denominator > 0 ? numerator / denominator : 0;

    private static decimal ToDecimal(double value)
        => double.IsNaN(value) || double.IsInfinity(value) ? 0m : (decimal)value;
}
