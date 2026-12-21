using System.Globalization;
using System.Text;
using System.Windows;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class MainWindow
{
    private CostInputs? _calcCostInputs;
    private CostResult? _calcCostResult;
    private SelfHostInputs? _calcSelfInputs;
    private SelfHostResult? _calcSelfResult;
    private OversellInputs? _calcOverInputs;
    private OversellResult? _calcOverResult;
    private CapacityInputs? _calcCapInputs;
    private CapacityResult? _calcCapResult;

    private static double DOf(string? text, double fallback)
        => double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
            ? value : fallback;

    private static decimal MOf(string? text, decimal fallback)
        => decimal.TryParse((text ?? "").Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var value)
            ? value : fallback;

    private static string Money(decimal value) => $"¥{value:N4}";

    private void CalcTab_Changed(object sender, RoutedEventArgs e)
    {
        if (CalcTabCost is null || CalcTabOversell is null || CalcTabCapacity is null) return;
        var index = CalcTabCapacityButton.IsChecked == true ? 2 : CalcTabOversellButton.IsChecked == true ? 1 : 0;
        CalcTabCost.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        CalcTabOversell.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        CalcTabCapacity.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string BuildSelfHostText(SelfHostResult result)
    {
        if (Loc.IsEnglish)
            return $"""
            Self-Hosted Capacity Estimate (hypothetical, not measured)
            ────────────────────────────
            Monthly output tokens: {result.MonthlyOutputTokens:N0}
            Monthly total tokens (incl. input): {result.MonthlyTotalTokens:N0}
            Unit cost: {Money(result.UnitCostPerMillionTokens)} / million tokens
            Output-basis unit cost: {Money(result.UnitCostPerMillionOutputTokens)} / million output tokens
            Monthly revenue: {Money(result.MonthlyRevenue)}
            Monthly gross profit: {Money(result.MonthlyGrossProfit)}
            Gross margin: {result.GrossMargin * 100:F1}%
            """;

        return $"""
        自营算力测算（假设，不是实测结论）
        ────────────────────────────
        月输出 token：{result.MonthlyOutputTokens:N0}
        月总 token（含输入）：{result.MonthlyTotalTokens:N0}
        单位成本：{Money(result.UnitCostPerMillionTokens)} / 百万 token
        输出口径单位成本：{Money(result.UnitCostPerMillionOutputTokens)} / 百万输出 token
        月收入：{Money(result.MonthlyRevenue)}
        月毛利：{Money(result.MonthlyGrossProfit)}
        毛利率：{result.GrossMargin * 100:F1}%
        """;
    }

    private static string BuildCostText(CostResult cost)
    {
        var sb = new StringBuilder();
        if (Loc.IsEnglish)
        {
            sb.AppendLine("API Resale Cost Estimate (hypothetical, not measured)");
            sb.AppendLine("────────────────────────────");
            sb.AppendLine($"Upstream cost/request: {Money(cost.UpstreamCostPerRequest)}");
            sb.AppendLine($"Revenue/request: {Money(cost.RevenuePerRequest)}");
            sb.AppendLine($"Gross profit/request: {Money(cost.GrossProfitPerRequest)}");
            sb.AppendLine($"Gross margin: {cost.GrossMargin * 100:F1}%");
            sb.AppendLine($"Monthly cost: {Money(cost.MonthlyCost)} (variable {Money(cost.MonthlyVariableCost)} + fixed {Money(cost.MonthlyFixedCost)})");
            sb.AppendLine($"Monthly revenue: {Money(cost.MonthlyRevenue)}");
            sb.AppendLine($"Monthly gross profit: {Money(cost.MonthlyGrossProfit)}");
            sb.AppendLine();
            sb.AppendLine($"Break-even sell input price: {Money(cost.BreakEvenSellInputPerM)} / million tokens");
            sb.AppendLine($"Break-even sell output price: {Money(cost.BreakEvenSellOutputPerM)} / million tokens");
            sb.AppendLine();
            sb.AppendLine("Cache hit sensitivity:");
            foreach (var item in cost.CacheSensitivity)
                sb.AppendLine($"  {item.CacheHitRate * 100,3:F0}% hit → cost {Money(item.CostPerRequest)} / request, gross margin {item.GrossMargin * 100:F1}%");
            return sb.ToString();
        }

        sb.AppendLine("API 中转成本测算（假设，不是实测结论）");
        sb.AppendLine("────────────────────────────");
        sb.AppendLine($"上游成本/请求：{Money(cost.UpstreamCostPerRequest)}");
        sb.AppendLine($"收入/请求：{Money(cost.RevenuePerRequest)}");
        sb.AppendLine($"毛利/请求：{Money(cost.GrossProfitPerRequest)}");
        sb.AppendLine($"毛利率：{cost.GrossMargin * 100:F1}%");
        sb.AppendLine($"月成本：{Money(cost.MonthlyCost)}（变量 {Money(cost.MonthlyVariableCost)} + 固定 {Money(cost.MonthlyFixedCost)}）");
        sb.AppendLine($"月收入：{Money(cost.MonthlyRevenue)}");
        sb.AppendLine($"月毛利：{Money(cost.MonthlyGrossProfit)}");
        sb.AppendLine();
        sb.AppendLine($"保本销售输入价：{Money(cost.BreakEvenSellInputPerM)} / 百万 token");
        sb.AppendLine($"保本销售输出价：{Money(cost.BreakEvenSellOutputPerM)} / 百万 token");
        sb.AppendLine();
        sb.AppendLine("缓存命中敏感性：");
        foreach (var item in cost.CacheSensitivity)
            sb.AppendLine($"  {item.CacheHitRate * 100,3:F0}% 命中 → 成本 {Money(item.CostPerRequest)} / 请求，毛利率 {item.GrossMargin * 100:F1}%");
        return sb.ToString();
    }

    private static string BuildOversellText(OversellResult result)
    {
        if (Loc.IsEnglish)
            return $"""
            Oversell & Quota Estimate (hypothetical, not measured)
            ────────────────────────────
            TPM: sold {result.SoldTpm:N0} · oversell ratio {result.OversellRatioTpm:F2} · expected concurrent {result.ExpectedTpm:N0} · headroom {result.RemainingTpm:N0}
            RPM: sold {result.SoldRpm:N0} · oversell ratio {result.OversellRatioRpm:F2} · expected concurrent {result.ExpectedRpm:N0} · headroom {result.RemainingRpm:N0}
            Concurrency: sold {result.SoldConcurrency:N0} · oversell ratio {result.OversellRatioConcurrency:F2} · expected concurrent {result.ExpectedConcurrency:N0} · headroom {result.RemainingConcurrency:N0}

            Recommended max sold (80% of pool capacity / coincidence factor):
            TPM {result.RecommendedMaxSoldTpm:N0} · RPM {result.RecommendedMaxSoldRpm:N0} · Concurrency {result.RecommendedMaxSoldConcurrency:N0}
            """;

        return $"""
        超售与配额测算（假设，不是实测结论）
        ────────────────────────────
        TPM：售出 {result.SoldTpm:N0} · 超售比 {result.OversellRatioTpm:F2} · 预期同时 {result.ExpectedTpm:N0} · 余量 {result.RemainingTpm:N0}
        RPM：售出 {result.SoldRpm:N0} · 超售比 {result.OversellRatioRpm:F2} · 预期同时 {result.ExpectedRpm:N0} · 余量 {result.RemainingRpm:N0}
        并发：售出 {result.SoldConcurrency:N0} · 超售比 {result.OversellRatioConcurrency:F2} · 预期同时 {result.ExpectedConcurrency:N0} · 余量 {result.RemainingConcurrency:N0}

        建议最大售出量（按池容量 80% / 重合系数）：
        TPM {result.RecommendedMaxSoldTpm:N0} · RPM {result.RecommendedMaxSoldRpm:N0} · 并发 {result.RecommendedMaxSoldConcurrency:N0}
        """;
    }

    private static string BuildCapacityText(CapacityResult result)
    {
        if (Loc.IsEnglish)
            return $"""
            Capacity Estimate (hypothetical, not measured)
            ────────────────────────────
            Required concurrency: {result.RequiredConcurrency:N0}
            Required RPM: {result.RequiredRpm:N1}
            Required TPM (input + output): {result.RequiredTpm:N0}
            Required output TPM: {result.RequiredOutputTpm:N0}
            Required aggregate output TPS: {result.RequiredAggregateOutputTps:N0} tok/s
            Required instances (by measured per-instance aggregate TPS): {result.RequiredInstances:N0}
            """;

        return $"""
        容量估算（假设，不是实测结论）
        ────────────────────────────
        所需并发：{result.RequiredConcurrency:N0}
        所需 RPM：{result.RequiredRpm:N1}
        所需 TPM（输入+输出）：{result.RequiredTpm:N0}
        所需输出 TPM：{result.RequiredOutputTpm:N0}
        所需聚合输出 TPS：{result.RequiredAggregateOutputTps:N0} tok/s
        所需实例数（按实测单实例聚合 TPS）：{result.RequiredInstances:N0}
        """;
    }

    private void CostCalc_Click(object sender, RoutedEventArgs e)
    {
        var inputTokens = DOf(CostInputTokensBox.Text, 2000);
        var outputTokens = DOf(CostOutputTokensBox.Text, 500);
        if (CostModeBox.SelectedIndex == 1)
        {
            var self = new SelfHostInputs
            {
                FixedMonthlyCost = MOf(CostFixedBox.Text, 30000m),
                Utilization = Math.Clamp(DOf(CostUtilBox.Text, 60) / 100.0, 0.01, 1),
                MeasuredAggregateTps = Math.Max(1, DOf(CostAggTpsBox.Text, 2000)),
                InputOutputRatio = Math.Max(0.01, inputTokens / Math.Max(1, outputTokens)),
                SellPricePerM = MOf(CostSelfSellBox.Text, 10m),
            };
            var result = CalculatorService.EstimateSelfHost(self);
            _calcSelfInputs = self;
            _calcSelfResult = result;
            _calcCostInputs = null;
            _calcCostResult = null;
            CostResultText.Text = BuildSelfHostText(result);
            return;
        }

        var inputs = new CostInputs
        {
            InputPricePerM = MOf(CostUpInBox.Text, 2m),
            OutputPricePerM = MOf(CostUpOutBox.Text, 8m),
            CachePricePerM = MOf(CostUpCacheBox.Text, 0.2m),
            SellInputPerM = MOf(CostSellInBox.Text, 3m),
            SellOutputPerM = MOf(CostSellOutBox.Text, 12m),
            SellCachePerM = MOf(CostSellCacheBox.Text, 0.3m),
            InputTokensPerRequest = Math.Max(0, inputTokens),
            OutputTokensPerRequest = Math.Max(0, outputTokens),
            CacheHitRate = Math.Clamp(DOf(CostCacheHitBox.Text, 0) / 100.0, 0, 1),
            RequestsPerMonth = Math.Max(0, DOf(CostRequestsBox.Text, 1_000_000)),
            FixedMonthlyCost = MOf(CostFixedBox.Text, 0m),
            Utilization = Math.Clamp(DOf(CostUtilBox.Text, 50) / 100.0, 0.01, 1),
        };
        var cost = CalculatorService.EstimateCost(inputs);
        _calcCostInputs = inputs;
        _calcCostResult = cost;
        _calcSelfInputs = null;
        _calcSelfResult = null;
        CostResultText.Text = BuildCostText(cost);
    }

    private void OversellCalc_Click(object sender, RoutedEventArgs e)
    {
        var inputs = new OversellInputs
        {
            PoolTpm = Math.Max(0, DOf(OverPoolTpmBox.Text, 30_000_000)),
            PoolRpm = Math.Max(0, DOf(OverPoolRpmBox.Text, 10_000)),
            PoolConcurrency = Math.Max(0, DOf(OverPoolConcBox.Text, 500)),
            CustomerPeakTpm = Math.Max(0, DOf(OverCustTpmBox.Text, 20_000_000)),
            CustomerPeakRpm = Math.Max(0, DOf(OverCustRpmBox.Text, 250)),
            CustomerPeakConcurrency = Math.Max(0, DOf(OverCustConcBox.Text, 25)),
            CustomerCount = Math.Max(1, (int)DOf(OverCustomerCountBox.Text, 1)),
            CoincidenceFactor = Math.Clamp(DOf(OverCoincidenceBox.Text, 70) / 100.0, 0.01, 1),
        };
        var result = CalculatorService.EstimateOversell(inputs);
        _calcOverInputs = inputs;
        _calcOverResult = result;
        OversellResultText.Text = BuildOversellText(result);
    }

    private void CapacityCalc_Click(object sender, RoutedEventArgs e)
    {
        var inputs = new CapacityInputs
        {
            Users = Math.Max(1, (int)DOf(CapUsersBox.Text, 1000)),
            StreamsPerUser = Math.Max(0.1, DOf(CapStreamsBox.Text, 1)),
            InputTokens = Math.Max(0, DOf(CapInputTokensBox.Text, 2000)),
            OutputTokens = Math.Max(0, DOf(CapOutputTokensBox.Text, 500)),
            SingleStreamTps = Math.Max(0.1, DOf(CapSingleTpsBox.Text, 50)),
            AvgRequestSeconds = Math.Max(0.1, DOf(CapRequestSecondsBox.Text, 30)),
            MeasuredAggregateTpsPerInstance = Math.Max(0.1, DOf(CapAggTpsBox.Text, 2000)),
        };
        var result = CalculatorService.EstimateCapacity(inputs);
        _calcCapInputs = inputs;
        _calcCapResult = result;
        CapacityResultText.Text = BuildCapacityText(result);
    }

    private void RefreshCalculatorLanguage()
    {
        if (_calcSelfResult is not null)
            CostResultText.Text = BuildSelfHostText(_calcSelfResult);
        else if (_calcCostResult is not null)
            CostResultText.Text = BuildCostText(_calcCostResult);
        if (_calcOverResult is not null)
            OversellResultText.Text = BuildOversellText(_calcOverResult);
        if (_calcCapResult is not null)
            CapacityResultText.Text = BuildCapacityText(_calcCapResult);
    }

    private int ActiveCalcTab()
        => CalcTabCapacityButton.IsChecked == true ? 2 : CalcTabOversellButton.IsChecked == true ? 1 : 0;

    private void CalcExportHtml_Click(object sender, RoutedEventArgs e)
    {
        var html = ActiveCalcTab() switch
        {
            2 => CalculatorReport.Html(capacityInputs: _calcCapInputs, capacity: _calcCapResult),
            1 => CalculatorReport.Html(oversellInputs: _calcOverInputs, oversell: _calcOverResult),
            _ => _calcSelfResult is not null
                ? CalculatorReport.Html(selfHostInputs: _calcSelfInputs, selfHost: _calcSelfResult)
                : CalculatorReport.Html(costInputs: _calcCostInputs, cost: _calcCostResult),
        };
        ExportCalculated(html, "html", Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"));
    }

    private void CalcExportMd_Click(object sender, RoutedEventArgs e)
    {
        var markdown = ActiveCalcTab() switch
        {
            2 => CalculatorReport.Markdown(capacityInputs: _calcCapInputs, capacity: _calcCapResult),
            1 => CalculatorReport.Markdown(oversellInputs: _calcOverInputs, oversell: _calcOverResult),
            _ => _calcSelfResult is not null
                ? CalculatorReport.Markdown(selfHostInputs: _calcSelfInputs, selfHost: _calcSelfResult)
                : CalculatorReport.Markdown(costInputs: _calcCostInputs, cost: _calcCostResult),
        };
        ExportCalculated(markdown, "md", Loc.T("Markdown 文件|*.md|所有文件|*.*", "Markdown Files|*.md|All Files|*.*"));
    }

    private void ExportCalculated(string content, string ext, string filter)
    {
        var path = Save(this, Loc.T("导出测算报告", "Export Estimate Report"), filter,
            $"{Loc.T("成本与容量测算", "CostCapacityEstimate")}_{DateTime.Now:yyyyMMdd_HHmmss}.{ext}");
        if (string.IsNullOrWhiteSpace(path)) return;
        System.IO.File.WriteAllText(path, content, Encoding.UTF8);
    }
}
