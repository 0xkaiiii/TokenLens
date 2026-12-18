using System.Globalization;

namespace MultimodalTool.Core;

/// <summary>成本与容量测算报告生成器（自包含 HTML / Markdown）。</summary>
public static class CalculatorReport
{
    private const string DefaultTitle = "成本与容量测算报告";
    private static string AssumptionNotice => Loc.T("以下为基于假设的测算，不是实测结论", "The following is a hypothetical estimate, not a measured conclusion");
    private const string Css = """
    :root{--ink:#111827;--muted:#6b7280;--line:#e5e7eb;--bg:#f5f7fb;--accent:#2563eb;
    --accent-soft:#eff6ff;--warn:#b45309;--warn-soft:#fffbeb;--ok:#15803d;--ok-soft:#ecfdf5}
    *{box-sizing:border-box}
    body{margin:0;background:var(--bg);color:var(--ink);font:14px/1.7 -apple-system,"Segoe UI","Microsoft YaHei",sans-serif}
    .page{max-width:1080px;margin:0 auto;padding:32px 24px 56px}
    .hero{background:linear-gradient(135deg,#1e3a8a,#2563eb 55%,#3b82f6);color:#fff;border-radius:16px;padding:32px;
      box-shadow:0 12px 30px rgba(30,58,138,.18)}
    .hero h1{margin:0 0 8px;font-size:25px}
    .hero .sub{opacity:.9;font-size:13px}
    .hero .meta{display:flex;flex-wrap:wrap;gap:8px;margin-top:16px}
    .hero .meta span{background:rgba(255,255,255,.16);border:1px solid rgba(255,255,255,.22);
      border-radius:999px;padding:3px 12px;font-size:12px}
    .notice{background:var(--warn-soft);border:1px solid #fde68a;border-left:4px solid var(--warn);
      border-radius:10px;padding:14px 18px;margin:20px 0 6px;font-size:13.5px;color:#92400e;font-weight:700}
    .notice small{display:block;font-weight:500;font-size:12px;color:#a16207;margin-top:4px}
    .section{background:#fff;border:1px solid var(--line);border-radius:12px;padding:22px 24px;margin-top:18px}
    .section h2{margin:0 0 16px;font-size:17px;display:flex;align-items:center;gap:9px}
    .section h2::before{content:"";width:4px;height:18px;border-radius:2px;background:var(--accent)}
    .cards{display:grid;grid-template-columns:repeat(4,1fr);gap:12px;margin:0 0 18px}
    .card{background:#fafbfe;border:1px solid var(--line);border-radius:10px;padding:13px 15px}
    .card .k{font-size:11.5px;color:var(--muted);margin-bottom:5px}
    .card .v{font-size:20px;font-weight:700;font-variant-numeric:tabular-nums}
    .card .v small{font-size:11px;font-weight:500;color:var(--muted);margin-left:3px}
    .card .d{font-size:11px;color:var(--muted);margin-top:3px}
    table{width:100%;border-collapse:collapse;font-size:12.8px;margin-top:6px}
    th,td{padding:9px 10px;border-bottom:1px solid var(--line);text-align:left;vertical-align:middle}
    th{font-size:11.5px;letter-spacing:.4px;color:var(--muted);background:#fafbfe;font-weight:600;white-space:nowrap}
    td.num{font-variant-numeric:tabular-nums;white-space:nowrap}
    .tag{display:inline-block;font-size:11px;border-radius:6px;padding:1px 7px}
    .tag.ok{background:var(--ok-soft);color:var(--ok);border:1px solid #bbf7d0}
    .tag.warn{background:var(--warn-soft);color:var(--warn);border:1px solid #fde68a}
    .muted{color:var(--muted);font-size:12px}
    .footer{text-align:center;color:#9ca3af;font-size:11.5px;margin-top:26px;line-height:1.9}
    @media(max-width:760px){.cards{grid-template-columns:repeat(2,1fr)}}
    """;

    /// <summary>生成自包含 HTML 报告。各模型结果均可为 null，对应章节自动省略。</summary>
    public static string Html(
        CostInputs? costInputs = null, CostResult? cost = null,
        SelfHostInputs? selfHostInputs = null, SelfHostResult? selfHost = null,
        OversellInputs? oversellInputs = null, OversellResult? oversell = null,
        CapacityInputs? capacityInputs = null, CapacityResult? capacity = null,
        string title = DefaultTitle, DateTime? time = null)
    {
        var displayTitle = title == DefaultTitle ? Loc.T(DefaultTitle, "Cost & Capacity Estimate Report") : title;
        var stamp = (time ?? DateTime.Now).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var lang = Loc.T("zh-CN", "en");
        var sb = new System.Text.StringBuilder();

        sb.Append("<div class=\"hero\"><h1>").Append(Esc(displayTitle)).Append("</h1>")
          .Append("<div class=\"sub\">")
          .Append(Loc.T("成本毛利 · 自营容量 · 超售风险 · 容量估算 · 纯本地测算",
              "Cost & Margin · Self-Hosted Capacity · Oversell Risk · Capacity Estimate · Fully Local Calculation"))
          .Append("</div>")
          .Append("<div class=\"meta\"><span>").Append(Loc.T("生成时间 ", "Generated at ")).Append(Esc(stamp)).Append("</span>")
          .Append("<span>").Append(Loc.T("价格口径：人民币 / 百万 token", "Pricing basis: CNY / M tokens")).Append("</span>")
          .Append("<span>").Append(Loc.T("未发起任何网络请求", "No network requests made")).Append("</span></div></div>");

        sb.Append("<div class=\"notice\">").Append(Esc(AssumptionNotice))
          .Append("<small>")
          .Append(Loc.T("所有数字由输入参数按公式推导，未接入真实账单或实测吞吐；输入价格、缓存命中率、并发峰值、利用率等假设变化会显著改变结论。",
              "All figures are derived from the input parameters by formula; no real billing data or measured throughput is used. Changes to assumptions such as input price, cache hit rate, peak concurrency, or utilization can significantly alter the conclusions."))
          .Append("</small></div>");

        var sectionNo = 1;
        if (cost is not null)
            sb.Append(CostSection(sectionNo++, costInputs, cost));
        if (selfHost is not null)
            sb.Append(SelfHostSection(sectionNo++, selfHostInputs, selfHost));
        if (oversell is not null)
            sb.Append(OversellSection(sectionNo++, oversellInputs, oversell));
        if (capacity is not null)
            sb.Append(CapacitySection(sectionNo++, capacityInputs, capacity));

        sb.Append("<div class=\"footer\">")
          .Append(Loc.T("由 Token Lens 生成 · 基于假设的测算，不是实测结论", "Generated by Token Lens · Hypothetical estimate, not a measured conclusion"))
          .Append("<br>")
          .Append(Loc.T("同一套参数复算结果一致；请以真实账单与压测数据校准。", "Recomputing with the same parameters gives identical results; validate against real billing and load test data."))
          .Append("</div>");

        return $"""
        <!DOCTYPE html><html lang="{lang}"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Esc(displayTitle)}</title><style>{Css}</style></head>
        <body><div class="page">{sb}</div></body></html>
        """;
    }

    /// <summary>生成 Markdown 报告。各模型结果均可为 null，对应章节自动省略。</summary>
    public static string Markdown(
        CostInputs? costInputs = null, CostResult? cost = null,
        SelfHostInputs? selfHostInputs = null, SelfHostResult? selfHost = null,
        OversellInputs? oversellInputs = null, OversellResult? oversell = null,
        CapacityInputs? capacityInputs = null, CapacityResult? capacity = null,
        string title = DefaultTitle, DateTime? time = null)
    {
        var displayTitle = title == DefaultTitle ? Loc.T(DefaultTitle, "Cost & Capacity Estimate Report") : title;
        var stamp = (time ?? DateTime.Now).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder();

        sb.Append("# ").Append(displayTitle).AppendLine().AppendLine();
        sb.AppendLine(Loc.F("> **⚠ {0}。**", "> **⚠ {0}.**", AssumptionNotice));
        sb.AppendLine("> " + Loc.T("所有数字由输入参数按公式推导，未接入真实账单或实测吞吐；假设变化会显著改变结论。",
            "All figures are derived from the input parameters by formula; no real billing data or measured throughput is used. Changes to assumptions can significantly alter the conclusions.")).AppendLine();
        sb.AppendLine("- " + Loc.F("生成时间：{0}", "Generated at: {0}", stamp));
        sb.AppendLine("- " + Loc.T("价格口径：人民币 / 百万 token", "Pricing basis: CNY / M tokens"));
        sb.AppendLine("- " + Loc.T("计算方式：纯本地计算，未发起任何网络请求", "Calculation: fully local, no network requests made")).AppendLine();

        var sectionNo = 1;
        if (cost is not null)
            sb.Append(CostMarkdown(sectionNo++, costInputs, cost));
        if (selfHost is not null)
            sb.Append(SelfHostMarkdown(sectionNo++, selfHostInputs, selfHost));
        if (oversell is not null)
            sb.Append(OversellMarkdown(sectionNo++, oversellInputs, oversell));
        if (capacity is not null)
            sb.Append(CapacityMarkdown(sectionNo++, capacityInputs, capacity));

        sb.AppendLine("---");
        sb.AppendLine(Loc.T("由 Token Lens 生成 · 基于假设的测算，不是实测结论。", "Generated by Token Lens · Hypothetical estimate, not a measured conclusion."));
        return sb.ToString();
    }

    // ---------- 各章节 HTML ----------

    private static string CostSection(int no, CostInputs? inp, CostResult r)
    {
        var i = inp ?? new CostInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(SectionTitle(no, "成本毛利测算", "Cost & Margin Estimate")).Append("</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("上游成本 / 请求", "Upstream Cost / Request"), Money(r.UpstreamCostPerRequest), null, Loc.T("按有效输入 + 输出", "Based on effective input + output")))
          .Append(Card(Loc.T("收入 / 请求", "Revenue / Request"), Money(r.RevenuePerRequest), null, Loc.T("按销售价与命中率", "Based on sell price and hit rate")))
          .Append(Card(Loc.T("毛利 / 请求", "Gross Profit / Request"), Money(r.GrossProfitPerRequest), null, Loc.T("收入 − 成本", "Revenue − Cost")))
          .Append(Card(Loc.T("毛利率", "Gross Margin"), Pct(r.GrossMargin), null, MarginHint(r.GrossMargin)))
          .Append("</div>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("月成本", "Monthly Cost"), Money0(r.MonthlyCost), null, Loc.T("含摊销固定成本", "Includes amortized fixed cost")))
          .Append(Card(Loc.T("月收入", "Monthly Revenue"), Money0(r.MonthlyRevenue), null, Loc.F("{0} 请求/月", "{0} requests/mo", Num(i.RequestsPerMonth, "0"))))
          .Append(Card(Loc.T("月毛利", "Monthly Gross Profit"), Money0(r.MonthlyGrossProfit), null, Loc.T("收入 − 总成本", "Revenue − Total Cost")))
          .Append(Card(Loc.T("保本售价（输入 / 输出）", "Break-even Sell Price (Input / Output)"),
              $"{Money4(r.BreakEvenSellInputPerM)} / {Money4(r.BreakEvenSellOutputPerM)}", null, Loc.T("¥/百万 token", "¥/M tokens")))
          .Append("</div>");

        sb.Append("<h3>").Append(Loc.T("输入假设", "Input Assumptions")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("取值", "Value") },
            new[]
            {
                new[] { Loc.T("上游价格 输入 / 输出 / 缓存", "Upstream Price Input / Output / Cache"), $"{Money4(i.InputPricePerM)} / {Money4(i.OutputPricePerM)} / {Money4(i.CachePricePerM)} ¥/M" },
                new[] { Loc.T("销售价格 输入 / 输出 / 缓存", "Sell Price Input / Output / Cache"), $"{Money4(i.SellInputPerM)} / {Money4(i.SellOutputPerM)} / {Money4(i.SellCachePerM)} ¥/M" },
                new[] { Loc.T("每请求 token 输入 / 输出", "Tokens per Request Input / Output"), $"{Num(i.InputTokensPerRequest, "0")} / {Num(i.OutputTokensPerRequest, "0")}" },
                new[] { Loc.T("缓存命中率", "Cache Hit Rate"), Pct0(i.CacheHitRate * 100) },
                new[] { Loc.T("月请求数", "Monthly Requests"), Num(i.RequestsPerMonth, "0") },
                new[] { Loc.T("固定成本 / 利用率", "Fixed Cost / Utilization"), $"{Money0(i.FixedMonthlyCost)} / {Pct0(i.Utilization * 100)}" },
            }));

        sb.Append("<h3>").Append(Loc.T("缓存命中率敏感性", "Cache Hit Rate Sensitivity")).Append("</h3>");
        sb.Append(Table(
            new[]
            {
                Loc.T("缓存命中率", "Cache Hit Rate"),
                Loc.T("成本 / 请求", "Cost / Request"),
                Loc.T("收入 / 请求", "Revenue / Request"),
                Loc.T("毛利 / 请求", "Gross Profit / Request"),
                Loc.T("毛利率", "Gross Margin"),
            },
            r.CacheSensitivity.Select(s => new[]
            {
                Pct0(s.CacheHitRate * 100),
                Money(s.CostPerRequest),
                Money(s.RevenuePerRequest),
                Money(s.GrossProfitPerRequest),
                Pct(s.GrossMargin),
            })));

        sb.Append("</div>");
        return sb.ToString();
    }

    private static string SelfHostSection(int no, SelfHostInputs? inp, SelfHostResult r)
    {
        var i = inp ?? new SelfHostInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(SectionTitle(no, "自营容量测算", "Self-Hosted Capacity Estimate")).Append("</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("月输出 token", "Monthly Output Tokens"), Num(r.MonthlyOutputTokens), null, Loc.T("按利用率折算", "Adjusted for utilization")))
          .Append(Card(Loc.T("月总 token", "Monthly Total Tokens"), Num(r.MonthlyTotalTokens), null, Loc.F("输入输出比 {0}", "Input/output ratio {0}", Num(i.InputOutputRatio, "0.#"))))
          .Append(Card(Loc.T("单位成本", "Unit Cost"), Money4(r.UnitCostPerMillionTokens), "¥/M", Loc.T("输入 + 输出合计口径", "Combined input + output basis")))
          .Append(Card(Loc.T("按销售价毛利", "Gross Profit at Sell Price"), Money0(r.MonthlyGrossProfit), null, Loc.F("毛利率 {0}", "Gross margin {0}", Pct(r.GrossMargin))))
          .Append("</div>");

        sb.Append("<h3>").Append(Loc.T("产能与成本", "Capacity & Cost")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("数值", "Value") },
            new[]
            {
                new[] { Loc.T("日输出 token", "Daily Output Tokens"), Num(r.DailyOutputTokens) },
                new[] { Loc.T("月输出 token", "Monthly Output Tokens"), Num(r.MonthlyOutputTokens) },
                new[] { Loc.T("月输入 token", "Monthly Input Tokens"), Num(r.MonthlyInputTokens) },
                new[] { Loc.T("月总 token", "Monthly Total Tokens"), Num(r.MonthlyTotalTokens) },
                new[] { Loc.T("单位成本（合计口径）", "Unit Cost (Combined Basis)"), Money4(r.UnitCostPerMillionTokens) + Loc.T(" ¥/百万 token", " ¥/M tokens") },
                new[] { Loc.T("单位成本（输出口径）", "Unit Cost (Output Basis)"), Money4(r.UnitCostPerMillionOutputTokens) + Loc.T(" ¥/百万输出 token", " ¥/M output tokens") },
                new[] { Loc.T("月收入", "Monthly Revenue"), Money0(r.MonthlyRevenue) },
                new[] { Loc.T("月毛利", "Monthly Gross Profit"), Money0(r.MonthlyGrossProfit) },
            }));

        sb.Append("<p class=\"muted\">")
          .Append(Loc.F("假设：固定成本 {0}，利用率 {1}，实测聚合输出 {2} tok/s，每月 {3} 天。",
              "Assumptions: fixed cost {0}, utilization {1}, measured aggregate output {2} tok/s, {3} days per month.",
              Money0(i.FixedMonthlyCost), Pct0(i.Utilization * 100), Num(i.MeasuredAggregateTps, "0"), i.DaysPerMonth))
          .Append("</p>");
        sb.Append("</div>");
        return sb.ToString();
    }

    private static string OversellSection(int no, OversellInputs? inp, OversellResult r)
    {
        var i = inp ?? new OversellInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(SectionTitle(no, "超售测算", "Oversell Estimate")).Append("</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("客户数", "Customers"), i.CustomerCount.ToString(CultureInfo.InvariantCulture), Loc.T("家", "customers"), Loc.T("按峰值叠加售出", "Sold as sum of peaks")))
          .Append(Card(Loc.T("售出峰值 (TPM)", "Sold Peak (TPM)"), Num(r.SoldTpm), null, Loc.T("客户峰值 × 客户数", "Customer peak × customer count")))
          .Append(Card(Loc.T("预期同时峰值 (TPM)", "Expected Concurrent Peak (TPM)"), Num(r.ExpectedTpm), null, Loc.F("同时系数 {0}", "Coincidence factor {0}", Pct0(i.CoincidenceFactor * 100))))
          .Append(Card(Loc.T("余量 (TPM)", "Headroom (TPM)"), Num(r.RemainingTpm), null, r.RemainingTpm < 0 ? Loc.T("预期峰值已超池", "Expected peak exceeds pool") : Loc.T("池容量冗余", "Pool capacity headroom")))
          .Append("</div>");

        sb.Append("<h3>").Append(Loc.T("三个维度", "Three Dimensions")).Append("</h3>");
        sb.Append(Table(
            new[]
            {
                Loc.T("维度", "Dimension"),
                Loc.T("池容量", "Pool Capacity"),
                Loc.T("售出峰值", "Sold Peak"),
                Loc.T("超售比", "Oversell Ratio"),
                Loc.T("预期同时峰值", "Expected Concurrent Peak"),
                Loc.T("余量", "Headroom"),
                Loc.T("建议最大售出", "Recommended Max Sold"),
            },
            new[]
            {
                new[] { "TPM", Num(i.PoolTpm), Num(r.SoldTpm), Ratio(r.OversellRatioTpm), Num(r.ExpectedTpm), Num(r.RemainingTpm), Num(r.RecommendedMaxSoldTpm) },
                new[] { "RPM", Num(i.PoolRpm), Num(r.SoldRpm), Ratio(r.OversellRatioRpm), Num(r.ExpectedRpm), Num(r.RemainingRpm), Num(r.RecommendedMaxSoldRpm) },
                new[] { Loc.T("并发", "Concurrency"), Num(i.PoolConcurrency), Num(r.SoldConcurrency), Ratio(r.OversellRatioConcurrency), Num(r.ExpectedConcurrency), Num(r.RemainingConcurrency), Num(r.RecommendedMaxSoldConcurrency) },
            }));

        sb.Append("<p class=\"muted\">")
          .Append(Loc.F("建议最大售出 = 池容量 × 0.8 ÷ 同时峰值系数（{0}），保留 20% 安全余量。",
              "Recommended max sold = pool capacity × 0.8 ÷ coincidence factor ({0}), retaining a 20% safety margin.",
              Pct0(i.CoincidenceFactor * 100)))
          .Append("</p>");
        sb.Append("</div>");
        return sb.ToString();
    }

    private static string CapacitySection(int no, CapacityInputs? inp, CapacityResult r)
    {
        var i = inp ?? new CapacityInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(SectionTitle(no, "容量估算", "Capacity Estimate")).Append("</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("所需并发", "Required Concurrency"), r.RequiredConcurrency.ToString(CultureInfo.InvariantCulture), null, Loc.T("用户 × 每用户流数", "Users × streams per user")))
          .Append(Card(Loc.T("所需 RPM", "Required RPM"), Num(r.RequiredRpm), "req/min", Loc.T("并发 × 60 ÷ 平均耗时", "Concurrency × 60 ÷ avg latency")))
          .Append(Card(Loc.T("所需 TPM", "Required TPM"), Num(r.RequiredTpm), "tok/min", Loc.T("输入 + 输出合计", "Combined input + output")))
          .Append(Card(Loc.T("所需实例数", "Required Instances"), r.RequiredInstances.ToString(CultureInfo.InvariantCulture), Loc.T("台", "instances"), Loc.T("聚合输出 ÷ 单实例实测", "Aggregate output ÷ per-instance measured")))
          .Append("</div>");

        sb.Append("<h3>").Append(Loc.T("容量明细", "Capacity Details")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("数值", "Value") },
            new[]
            {
                new[] { Loc.T("用户数 / 每用户流数", "Users / Streams per User"), $"{i.Users} / {Num(i.StreamsPerUser, "0.#")}" },
                new[] { Loc.T("所需并发", "Required Concurrency"), r.RequiredConcurrency.ToString(CultureInfo.InvariantCulture) },
                new[] { Loc.T("所需 RPM", "Required RPM"), Num(r.RequiredRpm) },
                new[] { Loc.T("所需 TPM（合计）", "Required TPM (Total)"), Num(r.RequiredTpm) },
                new[] { Loc.T("所需输出 TPM", "Required Output TPM"), Num(r.RequiredOutputTpm) },
                new[] { Loc.T("所需聚合输出 TPS", "Required Aggregate Output TPS"), Num(r.RequiredAggregateOutputTps) + " tok/s" },
                new[] { Loc.T("所需实例数", "Required Instances"), r.RequiredInstances + Loc.T(" 台", " instances") },
            }));

        sb.Append("<p class=\"muted\">")
          .Append(Loc.F("假设：每请求输入 {0} token、输出 {1} token，单流 {2} tok/s，平均请求 {3} 秒，单实例实测 {4} tok/s。",
              "Assumptions: {0} input tokens and {1} output tokens per request, {2} tok/s per stream, {3} s average request, {4} tok/s measured per instance.",
              Num(i.InputTokens, "0"), Num(i.OutputTokens, "0"), Num(i.SingleStreamTps, "0"), Num(i.AvgRequestSeconds, "0.#"), Num(i.MeasuredAggregateTpsPerInstance, "0")))
          .Append("</p>");
        sb.Append("</div>");
        return sb.ToString();
    }

    // ---------- 各章节 Markdown ----------

    private static string CostMarkdown(int no, CostInputs? inp, CostResult r)
    {
        var i = inp ?? new CostInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(Loc.F("## {0}. 成本毛利测算", "## {0}. Cost & Margin Estimate", no)).AppendLine();
        sb.AppendLine("| " + Loc.T("指标", "Metric") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("上游成本 / 请求", "Upstream Cost / Request") + $" | {Money(r.UpstreamCostPerRequest)} |");
        sb.AppendLine("| " + Loc.T("收入 / 请求", "Revenue / Request") + $" | {Money(r.RevenuePerRequest)} |");
        sb.AppendLine("| " + Loc.T("毛利 / 请求", "Gross Profit / Request") + $" | {Money(r.GrossProfitPerRequest)} |");
        sb.AppendLine("| " + Loc.T("毛利率", "Gross Margin") + $" | {Pct(r.GrossMargin)} |");
        sb.AppendLine("| " + Loc.T("月成本", "Monthly Cost") + $" | {Money0(r.MonthlyCost)} |");
        sb.AppendLine("| " + Loc.T("月收入", "Monthly Revenue") + $" | {Money0(r.MonthlyRevenue)} |");
        sb.AppendLine("| " + Loc.T("月毛利", "Monthly Gross Profit") + $" | {Money0(r.MonthlyGrossProfit)} |");
        sb.AppendLine("| " + Loc.T("保本销售输入价", "Break-even Input Sell Price") + $" | {Money4(r.BreakEvenSellInputPerM)}" + Loc.T(" ¥/百万 token", " ¥/M tokens") + " |");
        sb.AppendLine("| " + Loc.T("保本销售输出价", "Break-even Output Sell Price") + $" | {Money4(r.BreakEvenSellOutputPerM)}" + Loc.T(" ¥/百万 token", " ¥/M tokens") + " |").AppendLine();

        sb.AppendLine("**" + Loc.T("缓存命中率敏感性", "Cache Hit Rate Sensitivity") + "**").AppendLine();
        sb.AppendLine($"| {Loc.T("缓存命中率", "Cache Hit Rate")} | {Loc.T("成本 / 请求", "Cost / Request")} | {Loc.T("收入 / 请求", "Revenue / Request")} | {Loc.T("毛利 / 请求", "Gross Profit / Request")} | {Loc.T("毛利率", "Gross Margin")} |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
        foreach (var s in r.CacheSensitivity)
            sb.AppendLine($"| {Pct0(s.CacheHitRate * 100)} | {Money(s.CostPerRequest)} | {Money(s.RevenuePerRequest)} | {Money(s.GrossProfitPerRequest)} | {Pct(s.GrossMargin)} |");
        sb.AppendLine();

        sb.AppendLine(Loc.F("参数：输入 {0} / 输出 {1} token 每请求，命中率 {2}，月请求 {3}，固定成本 {4}（利用率 {5}）。",
            "Parameters: input {0} / output {1} tokens per request, hit rate {2}, monthly requests {3}, fixed cost {4} (utilization {5}).",
            Num(i.InputTokensPerRequest, "0"), Num(i.OutputTokensPerRequest, "0"), Pct0(i.CacheHitRate * 100), Num(i.RequestsPerMonth, "0"), Money0(i.FixedMonthlyCost), Pct0(i.Utilization * 100))).AppendLine();
        return sb.ToString();
    }

    private static string SelfHostMarkdown(int no, SelfHostInputs? inp, SelfHostResult r)
    {
        var i = inp ?? new SelfHostInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(Loc.F("## {0}. 自营容量测算", "## {0}. Self-Hosted Capacity Estimate", no)).AppendLine();
        sb.AppendLine("| " + Loc.T("指标", "Metric") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("日输出 token", "Daily Output Tokens") + $" | {Num(r.DailyOutputTokens)} |");
        sb.AppendLine("| " + Loc.T("月输出 token", "Monthly Output Tokens") + $" | {Num(r.MonthlyOutputTokens)} |");
        sb.AppendLine("| " + Loc.T("月输入 token", "Monthly Input Tokens") + $" | {Num(r.MonthlyInputTokens)} |");
        sb.AppendLine("| " + Loc.T("月总 token", "Monthly Total Tokens") + $" | {Num(r.MonthlyTotalTokens)} |");
        sb.AppendLine("| " + Loc.T("单位成本（合计口径）", "Unit Cost (Combined Basis)") + $" | {Money4(r.UnitCostPerMillionTokens)}" + Loc.T(" ¥/百万 token", " ¥/M tokens") + " |");
        sb.AppendLine("| " + Loc.T("单位成本（输出口径）", "Unit Cost (Output Basis)") + $" | {Money4(r.UnitCostPerMillionOutputTokens)}" + Loc.T(" ¥/百万输出 token", " ¥/M output tokens") + " |");
        sb.AppendLine("| " + Loc.T("月收入", "Monthly Revenue") + $" | {Money0(r.MonthlyRevenue)} |");
        sb.AppendLine("| " + Loc.T("月毛利", "Monthly Gross Profit") + $" | {Money0(r.MonthlyGrossProfit)} |");
        sb.AppendLine("| " + Loc.T("毛利率", "Gross Margin") + $" | {Pct(r.GrossMargin)} |").AppendLine();
        sb.AppendLine(Loc.F("参数：固定成本 {0}，利用率 {1}，实测聚合输出 {2} tok/s，输入输出比 {3}，每月 {4} 天，销售价 {5} ¥/百万 token。",
            "Parameters: fixed cost {0}, utilization {1}, measured aggregate output {2} tok/s, input/output ratio {3}, {4} days per month, sell price {5} ¥/M tokens.",
            Money0(i.FixedMonthlyCost), Pct0(i.Utilization * 100), Num(i.MeasuredAggregateTps, "0"), Num(i.InputOutputRatio, "0.#"), i.DaysPerMonth, Money4(i.SellPricePerM))).AppendLine();
        return sb.ToString();
    }

    private static string OversellMarkdown(int no, OversellInputs? inp, OversellResult r)
    {
        var i = inp ?? new OversellInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(Loc.F("## {0}. 超售测算", "## {0}. Oversell Estimate", no)).AppendLine();
        sb.AppendLine($"| {Loc.T("维度", "Dimension")} | {Loc.T("池容量", "Pool Capacity")} | {Loc.T("售出峰值", "Sold Peak")} | {Loc.T("超售比", "Oversell Ratio")} | {Loc.T("预期同时峰值", "Expected Concurrent Peak")} | {Loc.T("余量", "Headroom")} | {Loc.T("建议最大售出", "Recommended Max Sold")} |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        sb.AppendLine($"| TPM | {Num(i.PoolTpm)} | {Num(r.SoldTpm)} | {Ratio(r.OversellRatioTpm)} | {Num(r.ExpectedTpm)} | {Num(r.RemainingTpm)} | {Num(r.RecommendedMaxSoldTpm)} |");
        sb.AppendLine($"| RPM | {Num(i.PoolRpm)} | {Num(r.SoldRpm)} | {Ratio(r.OversellRatioRpm)} | {Num(r.ExpectedRpm)} | {Num(r.RemainingRpm)} | {Num(r.RecommendedMaxSoldRpm)} |");
        sb.AppendLine($"| {Loc.T("并发", "Concurrency")} | {Num(i.PoolConcurrency)} | {Num(r.SoldConcurrency)} | {Ratio(r.OversellRatioConcurrency)} | {Num(r.ExpectedConcurrency)} | {Num(r.RemainingConcurrency)} | {Num(r.RecommendedMaxSoldConcurrency)} |").AppendLine();
        sb.AppendLine(Loc.F("参数：客户 {0} 家，同时峰值系数 {1}；建议最大售出 = 池容量 × 0.8 ÷ 同时峰值系数。",
            "Parameters: {0} customers, coincidence factor {1}; recommended max sold = pool capacity × 0.8 ÷ coincidence factor.",
            i.CustomerCount, Pct0(i.CoincidenceFactor * 100))).AppendLine();
        return sb.ToString();
    }

    private static string CapacityMarkdown(int no, CapacityInputs? inp, CapacityResult r)
    {
        var i = inp ?? new CapacityInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(Loc.F("## {0}. 容量估算", "## {0}. Capacity Estimate", no)).AppendLine();
        sb.AppendLine("| " + Loc.T("指标", "Metric") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("所需并发", "Required Concurrency") + $" | {r.RequiredConcurrency} |");
        sb.AppendLine("| " + Loc.T("所需 RPM", "Required RPM") + $" | {Num(r.RequiredRpm)} |");
        sb.AppendLine("| " + Loc.T("所需 TPM（合计）", "Required TPM (Total)") + $" | {Num(r.RequiredTpm)} |");
        sb.AppendLine("| " + Loc.T("所需输出 TPM", "Required Output TPM") + $" | {Num(r.RequiredOutputTpm)} |");
        sb.AppendLine("| " + Loc.T("所需聚合输出 TPS", "Required Aggregate Output TPS") + $" | {Num(r.RequiredAggregateOutputTps)} tok/s |");
        sb.AppendLine("| " + Loc.T("所需实例数", "Required Instances") + $" | {r.RequiredInstances}" + Loc.T(" 台", " instances") + " |").AppendLine();
        sb.AppendLine(Loc.F("参数：用户 {0}，每用户流 {1}，输入 {2} / 输出 {3} token，单流 {4} tok/s，平均请求 {5} 秒，单实例实测 {6} tok/s。",
            "Parameters: {0} users, {1} streams per user, input {2} / output {3} tokens, {4} tok/s per stream, {5} s average request, {6} tok/s measured per instance.",
            i.Users, Num(i.StreamsPerUser, "0.#"), Num(i.InputTokens, "0"), Num(i.OutputTokens, "0"), Num(i.SingleStreamTps, "0"), Num(i.AvgRequestSeconds, "0.#"), Num(i.MeasuredAggregateTpsPerInstance, "0"))).AppendLine();
        return sb.ToString();
    }

    // ---------- 格式化与 HTML 片段 ----------

    private static string SectionTitle(int n, string zh, string en) =>
        Loc.IsEnglish
            ? $"{n.ToString(CultureInfo.InvariantCulture)}. {en}"
            : $"{No(n)}、{zh}";

    private static string No(int n) => n switch
    {
        1 => "一",
        2 => "二",
        3 => "三",
        4 => "四",
        _ => n.ToString(CultureInfo.InvariantCulture),
    };

    private static string Esc(string? text) => System.Net.WebUtility.HtmlEncode(text ?? "");

    private static string MarginHint(decimal margin) => margin switch
    {
        < 0 => Loc.T("亏损", "Loss"),
        < 0.2m => Loc.T("偏低", "Low"),
        < 0.4m => Loc.T("中等", "Moderate"),
        _ => Loc.T("健康", "Healthy"),
    };

    private static string Card(string key, string value, string? unit, string detail)
        => $"<div class=\"card\"><div class=\"k\">{Esc(key)}</div><div class=\"v\">{Esc(value)}" +
           (unit is null ? "" : $"<small>{Esc(unit)}</small>") +
           $"</div><div class=\"d\">{Esc(detail)}</div></div>";

    private static string Table(string[] headers, IEnumerable<string[]> rows)
    {
        var sb = new System.Text.StringBuilder("<div style=\"overflow-x:auto\"><table>");
        if (headers.Length > 0)
        {
            sb.Append("<thead><tr>");
            foreach (var h in headers) sb.Append("<th>").Append(Esc(h)).Append("</th>");
            sb.Append("</tr></thead>");
        }
        sb.Append("<tbody>");
        foreach (var row in rows)
        {
            sb.Append("<tr>");
            for (var c = 0; c < row.Length; c++)
                sb.Append("<td class=\"num\">").Append(Esc(row[c])).Append("</td>");
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table></div>");
        return sb.ToString();
    }

    private static string Money(decimal v) => "¥" + v.ToString("N2", CultureInfo.InvariantCulture);
    private static string Money0(decimal v) => "¥" + v.ToString("N0", CultureInfo.InvariantCulture);
    private static string Money4(decimal v) => "¥" + v.ToString("N4", CultureInfo.InvariantCulture);
    private static string Pct(decimal ratio) => (ratio * 100m).ToString("F1", CultureInfo.InvariantCulture) + "%";
    private static string Pct0(double percent) => percent.ToString("0.#", CultureInfo.InvariantCulture) + "%";
    private static string Ratio(double v) => v.ToString("0.00", CultureInfo.InvariantCulture) + "×";
    private static string Num(double v) => FormatNum(v);
    private static string Num(double v, string format) => v.ToString(format, CultureInfo.InvariantCulture);

    private static string FormatNum(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "—";
        var abs = Math.Abs(v);
        return abs switch
        {
            >= 1_000_000_000 => (v / 1_000_000_000).ToString("0.##", CultureInfo.InvariantCulture) + "B",
            >= 1_000_000 => (v / 1_000_000).ToString("0.##", CultureInfo.InvariantCulture) + "M",
            >= 10_000 => (v / 1000).ToString("0.#", CultureInfo.InvariantCulture) + "K",
            >= 100 => v.ToString("N0", CultureInfo.InvariantCulture),
            >= 1 => v.ToString("0.##", CultureInfo.InvariantCulture),
            _ => v.ToString("0.###", CultureInfo.InvariantCulture),
        };
    }
}
