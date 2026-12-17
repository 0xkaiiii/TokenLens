using System.Globalization;

namespace MultimodalTool.Core;

/// <summary>成本与容量测算报告生成器（自包含 HTML / Markdown）。</summary>
public static class CalculatorReport
{
    private const string AssumptionNotice = "以下为基于假设的测算，不是实测结论";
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
        string title = "成本与容量测算报告", DateTime? time = null)
    {
        var stamp = (time ?? DateTime.Now).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder();

        sb.Append("<div class=\"hero\"><h1>").Append(Esc(title)).Append("</h1>")
          .Append("<div class=\"sub\">成本毛利 · 自营容量 · 超售风险 · 容量估算 · 纯本地测算</div>")
          .Append("<div class=\"meta\"><span>生成时间 ").Append(Esc(stamp)).Append("</span>")
          .Append("<span>价格口径：人民币 / 百万 token</span><span>未发起任何网络请求</span></div></div>");

        sb.Append("<div class=\"notice\">").Append(Esc(AssumptionNotice))
          .Append("<small>所有数字由输入参数按公式推导，未接入真实账单或实测吞吐；输入价格、缓存命中率、并发峰值、利用率等假设变化会显著改变结论。</small></div>");

        var sectionNo = 1;
        if (cost is not null)
            sb.Append(CostSection(sectionNo++, costInputs, cost));
        if (selfHost is not null)
            sb.Append(SelfHostSection(sectionNo++, selfHostInputs, selfHost));
        if (oversell is not null)
            sb.Append(OversellSection(sectionNo++, oversellInputs, oversell));
        if (capacity is not null)
            sb.Append(CapacitySection(sectionNo++, capacityInputs, capacity));

        sb.Append("<div class=\"footer\">由 Token Lens 生成 · 基于假设的测算，不是实测结论<br>")
          .Append("同一套参数复算结果一致；请以真实账单与压测数据校准。</div>");

        return $"""
        <!DOCTYPE html><html lang="zh-CN"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Esc(title)}</title><style>{Css}</style></head>
        <body><div class="page">{sb}</div></body></html>
        """;
    }

    /// <summary>生成 Markdown 报告。各模型结果均可为 null，对应章节自动省略。</summary>
    public static string Markdown(
        CostInputs? costInputs = null, CostResult? cost = null,
        SelfHostInputs? selfHostInputs = null, SelfHostResult? selfHost = null,
        OversellInputs? oversellInputs = null, OversellResult? oversell = null,
        CapacityInputs? capacityInputs = null, CapacityResult? capacity = null,
        string title = "成本与容量测算报告", DateTime? time = null)
    {
        var stamp = (time ?? DateTime.Now).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var sb = new System.Text.StringBuilder();

        sb.Append("# ").Append(title).AppendLine().AppendLine();
        sb.AppendLine($"> **⚠ {AssumptionNotice}。**");
        sb.AppendLine("> 所有数字由输入参数按公式推导，未接入真实账单或实测吞吐；假设变化会显著改变结论。").AppendLine();
        sb.AppendLine($"- 生成时间：{stamp}");
        sb.AppendLine("- 价格口径：人民币 / 百万 token");
        sb.AppendLine("- 计算方式：纯本地计算，未发起任何网络请求").AppendLine();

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
        sb.AppendLine("由 Token Lens 生成 · 基于假设的测算，不是实测结论。");
        return sb.ToString();
    }

    // ---------- 各章节 HTML ----------

    private static string CostSection(int no, CostInputs? inp, CostResult r)
    {
        var i = inp ?? new CostInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(No(no)).Append("、成本毛利测算</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card("上游成本 / 请求", Money(r.UpstreamCostPerRequest), null, "按有效输入 + 输出"))
          .Append(Card("收入 / 请求", Money(r.RevenuePerRequest), null, "按销售价与命中率"))
          .Append(Card("毛利 / 请求", Money(r.GrossProfitPerRequest), null, "收入 − 成本"))
          .Append(Card("毛利率", Pct(r.GrossMargin), null, MarginHint(r.GrossMargin)))
          .Append("</div>");

        sb.Append("<div class=\"cards\">")
          .Append(Card("月成本", Money0(r.MonthlyCost), null, "含摊销固定成本"))
          .Append(Card("月收入", Money0(r.MonthlyRevenue), null, $"{Num(i.RequestsPerMonth, "0")} 请求/月"))
          .Append(Card("月毛利", Money0(r.MonthlyGrossProfit), null, "收入 − 总成本"))
          .Append(Card("保本售价（输入 / 输出）",
              $"{Money4(r.BreakEvenSellInputPerM)} / {Money4(r.BreakEvenSellOutputPerM)}", null, "¥/百万 token"))
          .Append("</div>");

        sb.Append("<h3>输入假设</h3>");
        sb.Append(Table(
            new[] { "项目", "取值" },
            new[]
            {
                new[] { "上游价格 输入 / 输出 / 缓存", $"{Money4(i.InputPricePerM)} / {Money4(i.OutputPricePerM)} / {Money4(i.CachePricePerM)} ¥/M" },
                new[] { "销售价格 输入 / 输出 / 缓存", $"{Money4(i.SellInputPerM)} / {Money4(i.SellOutputPerM)} / {Money4(i.SellCachePerM)} ¥/M" },
                new[] { "每请求 token 输入 / 输出", $"{Num(i.InputTokensPerRequest, "0")} / {Num(i.OutputTokensPerRequest, "0")}" },
                new[] { "缓存命中率", Pct0(i.CacheHitRate * 100) },
                new[] { "月请求数", Num(i.RequestsPerMonth, "0") },
                new[] { "固定成本 / 利用率", $"{Money0(i.FixedMonthlyCost)} / {Pct0(i.Utilization * 100)}" },
            }));

        sb.Append("<h3>缓存命中率敏感性</h3>");
        sb.Append(Table(
            new[] { "缓存命中率", "成本 / 请求", "收入 / 请求", "毛利 / 请求", "毛利率" },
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
        sb.Append("<div class=\"section\"><h2>").Append(No(no)).Append("、自营容量测算</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card("月输出 token", Num(r.MonthlyOutputTokens), null, "按利用率折算"))
          .Append(Card("月总 token", Num(r.MonthlyTotalTokens), null, $"输入输出比 {Num(i.InputOutputRatio, "0.#")}"))
          .Append(Card("单位成本", Money4(r.UnitCostPerMillionTokens), "¥/M", "输入 + 输出合计口径"))
          .Append(Card("按销售价毛利", Money0(r.MonthlyGrossProfit), null, $"毛利率 {Pct(r.GrossMargin)}"))
          .Append("</div>");

        sb.Append("<h3>产能与成本</h3>");
        sb.Append(Table(
            new[] { "项目", "数值" },
            new[]
            {
                new[] { "日输出 token", Num(r.DailyOutputTokens) },
                new[] { "月输出 token", Num(r.MonthlyOutputTokens) },
                new[] { "月输入 token", Num(r.MonthlyInputTokens) },
                new[] { "月总 token", Num(r.MonthlyTotalTokens) },
                new[] { "单位成本（合计口径）", Money4(r.UnitCostPerMillionTokens) + " ¥/百万 token" },
                new[] { "单位成本（输出口径）", Money4(r.UnitCostPerMillionOutputTokens) + " ¥/百万输出 token" },
                new[] { "月收入", Money0(r.MonthlyRevenue) },
                new[] { "月毛利", Money0(r.MonthlyGrossProfit) },
            }));

        sb.Append("<p class=\"muted\">假设：固定成本 ").Append(Money0(i.FixedMonthlyCost))
          .Append("，利用率 ").Append(Pct0(i.Utilization * 100))
          .Append("，实测聚合输出 ").Append(Num(i.MeasuredAggregateTps, "0")).Append(" tok/s，每月 ")
          .Append(i.DaysPerMonth).Append(" 天。</p>");
        sb.Append("</div>");
        return sb.ToString();
    }

    private static string OversellSection(int no, OversellInputs? inp, OversellResult r)
    {
        var i = inp ?? new OversellInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(No(no)).Append("、超售测算</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card("客户数", i.CustomerCount.ToString(CultureInfo.InvariantCulture), "家", "按峰值叠加售出"))
          .Append(Card("售出峰值 (TPM)", Num(r.SoldTpm), null, "客户峰值 × 客户数"))
          .Append(Card("预期同时峰值 (TPM)", Num(r.ExpectedTpm), null, $"同时系数 {Pct0(i.CoincidenceFactor * 100)}"))
          .Append(Card("余量 (TPM)", Num(r.RemainingTpm), null, r.RemainingTpm < 0 ? "预期峰值已超池" : "池容量冗余"))
          .Append("</div>");

        sb.Append("<h3>三个维度</h3>");
        sb.Append(Table(
            new[] { "维度", "池容量", "售出峰值", "超售比", "预期同时峰值", "余量", "建议最大售出" },
            new[]
            {
                new[] { "TPM", Num(i.PoolTpm), Num(r.SoldTpm), Ratio(r.OversellRatioTpm), Num(r.ExpectedTpm), Num(r.RemainingTpm), Num(r.RecommendedMaxSoldTpm) },
                new[] { "RPM", Num(i.PoolRpm), Num(r.SoldRpm), Ratio(r.OversellRatioRpm), Num(r.ExpectedRpm), Num(r.RemainingRpm), Num(r.RecommendedMaxSoldRpm) },
                new[] { "并发", Num(i.PoolConcurrency), Num(r.SoldConcurrency), Ratio(r.OversellRatioConcurrency), Num(r.ExpectedConcurrency), Num(r.RemainingConcurrency), Num(r.RecommendedMaxSoldConcurrency) },
            }));

        sb.Append("<p class=\"muted\">建议最大售出 = 池容量 × 0.8 ÷ 同时峰值系数（")
          .Append(Pct0(i.CoincidenceFactor * 100)).Append("），保留 20% 安全余量。</p>");
        sb.Append("</div>");
        return sb.ToString();
    }

    private static string CapacitySection(int no, CapacityInputs? inp, CapacityResult r)
    {
        var i = inp ?? new CapacityInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(No(no)).Append("、容量估算</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card("所需并发", r.RequiredConcurrency.ToString(CultureInfo.InvariantCulture), null, "用户 × 每用户流数"))
          .Append(Card("所需 RPM", Num(r.RequiredRpm), "req/min", "并发 × 60 ÷ 平均耗时"))
          .Append(Card("所需 TPM", Num(r.RequiredTpm), "tok/min", "输入 + 输出合计"))
          .Append(Card("所需实例数", r.RequiredInstances.ToString(CultureInfo.InvariantCulture), "台", "聚合输出 ÷ 单实例实测"))
          .Append("</div>");

        sb.Append("<h3>容量明细</h3>");
        sb.Append(Table(
            new[] { "项目", "数值" },
            new[]
            {
                new[] { "用户数 / 每用户流数", $"{i.Users} / {Num(i.StreamsPerUser, "0.#")}" },
                new[] { "所需并发", r.RequiredConcurrency.ToString(CultureInfo.InvariantCulture) },
                new[] { "所需 RPM", Num(r.RequiredRpm) },
                new[] { "所需 TPM（合计）", Num(r.RequiredTpm) },
                new[] { "所需输出 TPM", Num(r.RequiredOutputTpm) },
                new[] { "所需聚合输出 TPS", Num(r.RequiredAggregateOutputTps) + " tok/s" },
                new[] { "所需实例数", r.RequiredInstances + " 台" },
            }));

        sb.Append("<p class=\"muted\">假设：每请求输入 ").Append(Num(i.InputTokens, "0"))
          .Append(" token、输出 ").Append(Num(i.OutputTokens, "0"))
          .Append(" token，单流 ").Append(Num(i.SingleStreamTps, "0"))
          .Append(" tok/s，平均请求 ").Append(Num(i.AvgRequestSeconds, "0.#"))
          .Append(" 秒，单实例实测 ").Append(Num(i.MeasuredAggregateTpsPerInstance, "0"))
          .Append(" tok/s。</p>");
        sb.Append("</div>");
        return sb.ToString();
    }

    // ---------- 各章节 Markdown ----------

    private static string CostMarkdown(int no, CostInputs? inp, CostResult r)
    {
        var i = inp ?? new CostInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"## {no}. 成本毛利测算").AppendLine();
        sb.AppendLine("| 指标 | 数值 |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine($"| 上游成本 / 请求 | {Money(r.UpstreamCostPerRequest)} |");
        sb.AppendLine($"| 收入 / 请求 | {Money(r.RevenuePerRequest)} |");
        sb.AppendLine($"| 毛利 / 请求 | {Money(r.GrossProfitPerRequest)} |");
        sb.AppendLine($"| 毛利率 | {Pct(r.GrossMargin)} |");
        sb.AppendLine($"| 月成本 | {Money0(r.MonthlyCost)} |");
        sb.AppendLine($"| 月收入 | {Money0(r.MonthlyRevenue)} |");
        sb.AppendLine($"| 月毛利 | {Money0(r.MonthlyGrossProfit)} |");
        sb.AppendLine($"| 保本销售输入价 | {Money4(r.BreakEvenSellInputPerM)} ¥/百万 token |");
        sb.AppendLine($"| 保本销售输出价 | {Money4(r.BreakEvenSellOutputPerM)} ¥/百万 token |").AppendLine();

        sb.AppendLine("**缓存命中率敏感性**").AppendLine();
        sb.AppendLine("| 缓存命中率 | 成本 / 请求 | 收入 / 请求 | 毛利 / 请求 | 毛利率 |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
        foreach (var s in r.CacheSensitivity)
            sb.AppendLine($"| {Pct0(s.CacheHitRate * 100)} | {Money(s.CostPerRequest)} | {Money(s.RevenuePerRequest)} | {Money(s.GrossProfitPerRequest)} | {Pct(s.GrossMargin)} |");
        sb.AppendLine();

        sb.AppendLine($"参数：输入 {Num(i.InputTokensPerRequest, "0")} / 输出 {Num(i.OutputTokensPerRequest, "0")} token 每请求，命中率 {Pct0(i.CacheHitRate * 100)}，月请求 {Num(i.RequestsPerMonth, "0")}，固定成本 {Money0(i.FixedMonthlyCost)}（利用率 {Pct0(i.Utilization * 100)}）。").AppendLine();
        return sb.ToString();
    }

    private static string SelfHostMarkdown(int no, SelfHostInputs? inp, SelfHostResult r)
    {
        var i = inp ?? new SelfHostInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"## {no}. 自营容量测算").AppendLine();
        sb.AppendLine("| 指标 | 数值 |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine($"| 日输出 token | {Num(r.DailyOutputTokens)} |");
        sb.AppendLine($"| 月输出 token | {Num(r.MonthlyOutputTokens)} |");
        sb.AppendLine($"| 月输入 token | {Num(r.MonthlyInputTokens)} |");
        sb.AppendLine($"| 月总 token | {Num(r.MonthlyTotalTokens)} |");
        sb.AppendLine($"| 单位成本（合计口径） | {Money4(r.UnitCostPerMillionTokens)} ¥/百万 token |");
        sb.AppendLine($"| 单位成本（输出口径） | {Money4(r.UnitCostPerMillionOutputTokens)} ¥/百万输出 token |");
        sb.AppendLine($"| 月收入 | {Money0(r.MonthlyRevenue)} |");
        sb.AppendLine($"| 月毛利 | {Money0(r.MonthlyGrossProfit)} |");
        sb.AppendLine($"| 毛利率 | {Pct(r.GrossMargin)} |").AppendLine();
        sb.AppendLine($"参数：固定成本 {Money0(i.FixedMonthlyCost)}，利用率 {Pct0(i.Utilization * 100)}，实测聚合输出 {Num(i.MeasuredAggregateTps, "0")} tok/s，输入输出比 {Num(i.InputOutputRatio, "0.#")}，每月 {i.DaysPerMonth} 天，销售价 {Money4(i.SellPricePerM)} ¥/百万 token。").AppendLine();
        return sb.ToString();
    }

    private static string OversellMarkdown(int no, OversellInputs? inp, OversellResult r)
    {
        var i = inp ?? new OversellInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"## {no}. 超售测算").AppendLine();
        sb.AppendLine("| 维度 | 池容量 | 售出峰值 | 超售比 | 预期同时峰值 | 余量 | 建议最大售出 |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        sb.AppendLine($"| TPM | {Num(i.PoolTpm)} | {Num(r.SoldTpm)} | {Ratio(r.OversellRatioTpm)} | {Num(r.ExpectedTpm)} | {Num(r.RemainingTpm)} | {Num(r.RecommendedMaxSoldTpm)} |");
        sb.AppendLine($"| RPM | {Num(i.PoolRpm)} | {Num(r.SoldRpm)} | {Ratio(r.OversellRatioRpm)} | {Num(r.ExpectedRpm)} | {Num(r.RemainingRpm)} | {Num(r.RecommendedMaxSoldRpm)} |");
        sb.AppendLine($"| 并发 | {Num(i.PoolConcurrency)} | {Num(r.SoldConcurrency)} | {Ratio(r.OversellRatioConcurrency)} | {Num(r.ExpectedConcurrency)} | {Num(r.RemainingConcurrency)} | {Num(r.RecommendedMaxSoldConcurrency)} |").AppendLine();
        sb.AppendLine($"参数：客户 {i.CustomerCount} 家，同时峰值系数 {Pct0(i.CoincidenceFactor * 100)}；建议最大售出 = 池容量 × 0.8 ÷ 同时峰值系数。").AppendLine();
        return sb.ToString();
    }

    private static string CapacityMarkdown(int no, CapacityInputs? inp, CapacityResult r)
    {
        var i = inp ?? new CapacityInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"## {no}. 容量估算").AppendLine();
        sb.AppendLine("| 指标 | 数值 |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine($"| 所需并发 | {r.RequiredConcurrency} |");
        sb.AppendLine($"| 所需 RPM | {Num(r.RequiredRpm)} |");
        sb.AppendLine($"| 所需 TPM（合计） | {Num(r.RequiredTpm)} |");
        sb.AppendLine($"| 所需输出 TPM | {Num(r.RequiredOutputTpm)} |");
        sb.AppendLine($"| 所需聚合输出 TPS | {Num(r.RequiredAggregateOutputTps)} tok/s |");
        sb.AppendLine($"| 所需实例数 | {r.RequiredInstances} 台 |").AppendLine();
        sb.AppendLine($"参数：用户 {i.Users}，每用户流 {Num(i.StreamsPerUser, "0.#")}，输入 {Num(i.InputTokens, "0")} / 输出 {Num(i.OutputTokens, "0")} token，单流 {Num(i.SingleStreamTps, "0")} tok/s，平均请求 {Num(i.AvgRequestSeconds, "0.#")} 秒，单实例实测 {Num(i.MeasuredAggregateTpsPerInstance, "0")} tok/s。").AppendLine();
        return sb.ToString();
    }

    // ---------- 格式化与 HTML 片段 ----------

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
        < 0 => "亏损",
        < 0.2m => "偏低",
        < 0.4m => "中等",
        _ => "健康",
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
