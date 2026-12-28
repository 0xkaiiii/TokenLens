using System.Globalization;
using System.Net;

namespace MultimodalTool.Core;

/// <summary>成本与容量测算报告生成器（自包含 HTML / Markdown）。</summary>
public static class CalculatorReport
{
    private const string DefaultTitle = "成本与容量测算报告";
    private static string AssumptionNotice => Loc.T("以下为基于假设的测算，不是实测结论", "The following is a hypothetical estimate, not a measured conclusion");
    private static string AssumptionDetail => Loc.T(
        "所有数字由输入参数按公式推导，未接入真实账单或实测吞吐；输入价格、缓存命中率、并发峰值、利用率等假设变化会显著改变结论。",
        "All figures are derived from the input parameters by formula; no real billing data or measured throughput is used. Changes to assumptions such as input price, cache hit rate, peak concurrency, or utilization can significantly alter the conclusions.");

    private const string Css = """
    :root{--ink:#111827;--muted:#6b7280;--line:#e5e7eb;--bg:#f5f7fb;--accent:#4f46e5;
    --accent-soft:#eef2ff;--warn:#b45309;--warn-soft:#fffbeb;--ok:#15803d;--ok-soft:#ecfdf5;
    --bad:#b91c1c;--bad-soft:#fef2f2}
    *{box-sizing:border-box}
    body{margin:0;background:var(--bg);color:var(--ink);font:14.5px/1.65 -apple-system,"Segoe UI","Microsoft YaHei",sans-serif}
    .page{max-width:1240px;margin:0 auto;padding:34px 28px 60px}
    .hero{background:
        radial-gradient(900px 320px at 88% -18%,rgba(129,140,248,.42),transparent 62%),
        linear-gradient(135deg,#100e24 0%,#1b1840 48%,#312e81 100%);
      color:#fff;border-radius:14px;border:1px solid rgba(255,255,255,.08);
      padding:30px 32px;box-shadow:0 12px 28px rgba(20,16,48,.20)}
    .hero .brand{display:flex;align-items:center;gap:10px;margin:0 0 18px;
      color:rgba(255,255,255,.68);font-size:12px;line-height:1}
    .hero .brand img{width:26px;height:26px;border-radius:7px;background:#fff;padding:2px;object-fit:contain}
    .hero .brand .wordmark{font-size:13.5px;font-weight:700;letter-spacing:.4px;color:#fff}
    .hero .brand .tagline{padding-left:10px;border-left:1px solid rgba(255,255,255,.18)}
    .hero .brand .ver{margin-left:auto;font-size:11px;color:rgba(255,255,255,.55);
      border:1px solid rgba(255,255,255,.14);padding:2px 8px;border-radius:999px}
    .hero h1{margin:0 0 8px;font-size:27px;letter-spacing:.3px}
    .hero .sub{opacity:.9;font-size:13.5px;margin-bottom:16px;line-height:1.7}
    .hero .meta{display:flex;flex-wrap:wrap;gap:8px}
    .hero .meta span{background:rgba(255,255,255,.10);border:1px solid rgba(255,255,255,.16);
      border-radius:999px;padding:3px 12px;font-size:12px}
    .notice{background:var(--warn-soft);border:1px solid #fde68a;border-left:4px solid var(--warn);
      border-radius:10px;padding:14px 18px;margin:20px 0 6px;font-size:13.5px;color:#92400e;font-weight:700}
    .notice small{display:block;font-weight:500;font-size:12px;color:#a16207;margin-top:4px}
    .notice.info{background:var(--accent-soft);border-color:#c7d2fe;border-left-color:var(--accent);color:#312e81}
    .notice.info small{color:#4338ca}
    .section{background:#fff;border:1px solid var(--line);border-radius:14px;padding:26px 28px;margin-top:16px;
      box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .section h2{margin:0 0 16px;font-size:18px;display:flex;align-items:center;gap:9px}
    .section h2::before{content:"";width:4px;height:18px;border-radius:2px;background:var(--accent)}
    .section h3{margin:22px 0 10px;font-size:14.5px;color:#374151}
    .cards{display:grid;grid-template-columns:repeat(4,1fr);gap:14px;margin:0 0 18px}
    .cards.cards-3{grid-template-columns:repeat(3,1fr)}
    .cards.cards-2{grid-template-columns:repeat(2,1fr)}
    .card{background:#fafbfe;border:1px solid var(--line);border-radius:10px;padding:14px 16px}
    .card .k{font-size:12px;color:var(--muted);margin-bottom:5px}
    .card .v{font-size:21px;font-weight:700;font-variant-numeric:tabular-nums;line-height:1.35}
    .card .v small{font-size:11px;font-weight:500;color:var(--muted);margin-left:3px}
    .card .d{font-size:11.5px;color:var(--muted);margin-top:4px;line-height:1.55}
    .table-scroll{overflow-x:auto;margin:0 -4px;padding:0 4px}
    table{width:100%;border-collapse:collapse;font-size:13px;margin-top:4px}
    th,td{padding:10px 12px;border-bottom:1px solid var(--line);text-align:left;vertical-align:middle}
    th{font-size:12px;letter-spacing:.2px;color:var(--muted);background:#fafbfe;font-weight:600;white-space:nowrap}
    td.num{font-variant-numeric:tabular-nums;white-space:nowrap}
    tbody tr:hover td{background:#f8faff}
    details.fold{border:1px solid var(--line);border-radius:10px;padding:10px 16px 12px;margin:12px 0 0;background:#fafbfe}
    details.fold>summary{cursor:pointer;font-size:13px;font-weight:600;color:var(--accent);list-style:none;width:fit-content}
    details.fold>summary::-webkit-details-marker{display:none}
    details.fold>summary::before{content:"▸";display:inline-block;width:16px;color:var(--accent)}
    details.fold[open]>summary::before{content:"▾"}
    details.fold[open]>summary{margin-bottom:8px}
    details.fold table{background:#fff}
    details.fold.appendix{background:#fff;border-radius:14px;padding:14px 18px;margin-top:16px}
    ul.findings{margin:0;padding-left:20px}
    ul.findings li{margin:7px 0}
    .muted{color:var(--muted);font-size:12px}
    .empty{color:var(--muted);font-size:13px;line-height:1.8;margin:0}
    .toc{position:sticky;top:0;z-index:50;display:flex;gap:7px;overflow-x:auto;padding:10px 2px;
      margin:14px 0 0;background:rgba(245,247,251,.92);backdrop-filter:blur(10px);
      border-bottom:1px solid rgba(229,231,235,.75);scrollbar-width:none}
    .toc::-webkit-scrollbar{display:none}
    .toc a{flex:0 0 auto;font-size:12px;line-height:1;color:#475467;text-decoration:none;
      padding:7px 11px;border-radius:999px;border:1px solid var(--line);background:#fff}
    .toc a:hover{border-color:#c7d2fe;color:var(--accent)}
    .toc a.active{color:var(--accent);border-color:#c7d2fe;background:#eef2ff;font-weight:600}
    .section h2,details.fold>summary{scroll-margin-top:64px}
    .footer{text-align:center;color:#9ca3af;font-size:11.5px;margin-top:26px;line-height:1.9}
    @media(max-width:820px){.cards,.cards.cards-3{grid-template-columns:repeat(2,1fr)}}
    @media print{
      @page{size:A4 portrait;margin:12mm 10mm 16mm}
      html,body{background:#fff!important}
      body{font-size:9.5pt}
      .page{max-width:none;padding:0}
      .hero{background:#fff!important;color:var(--ink)!important;border:1px solid var(--line)!important;
        box-shadow:none!important;padding:6mm 7mm;margin:0 0 5mm;break-inside:avoid}
      .hero h1{font-size:18pt;margin-bottom:2mm}
      .hero .sub{opacity:1!important;color:#475467!important;margin-bottom:3mm}
      .hero .meta span{background:#f8fafc!important;border-color:var(--line)!important;color:#475467!important}
      .hero .brand{color:#667085!important;margin-bottom:3mm}
      .hero .brand .wordmark{color:#111827!important}
      .hero .brand .tagline{border-left-color:var(--line)!important}
      .hero .brand .ver{color:#667085!important;border-color:var(--line)!important}
      .toc{display:none!important}
      .notice{break-inside:avoid;margin:0 0 4mm}
      .section{background:#fff;border:0;border-radius:0;box-shadow:none;padding:0!important;margin:0 0 6mm!important;break-inside:avoid}
      .section h2{font-size:13pt;margin:0 0 3mm;break-after:avoid}
      .section h3{font-size:10.5pt;margin:3mm 0 2mm;break-after:avoid}
      .cards,.cards.cards-3{grid-template-columns:repeat(4,1fr)!important;gap:3mm;margin:0 0 4mm}
      .cards.cards-3{grid-template-columns:repeat(3,1fr)!important}
      .card{box-shadow:none;break-inside:avoid;padding:3mm}
      .card .v{font-size:14pt}
      table{font-size:8.5pt}
      th,td{padding:3px 4px}
      thead{display:table-header-group}
      tr,.card{break-inside:avoid}
      details.fold{display:block;border:0;border-radius:0;padding:0;margin:0;background:#fff;break-inside:auto}
      details.fold>summary{display:none!important}
      details.fold>*:not(summary){display:block!important}
      .table-scroll{overflow:visible!important;margin:0;padding:0}
      .footer{margin-top:4mm;font-size:8pt;color:#98a2b3}
    }
    """;

    private const string Script = """
    <script>
    (function(){
      const page=document.querySelector('.page'); if(!page) return;
      const items=[...page.querySelectorAll(':scope > .section > h2, :scope > details.fold > summary')].map(function(el){
        return {el:el, text:el.textContent, fold:el.parentElement.matches('details.fold') ? el.parentElement : null};
      });
      if(items.length<3) return;
      const nav=document.createElement('nav'); nav.className='toc';
      const links=[];
      items.forEach(function(it,i){
        if(!it.el.id) it.el.id=(it.fold?'fold-':'sec-')+(i+1);
        const a=document.createElement('a');
        a.href='#'+it.el.id;
        a.textContent=it.text.replace(/^[一二三四五六七八九十]+、/,'').replace(/^附录：/,'');
        a.addEventListener('click',function(ev){
          ev.preventDefault();
          if(it.fold) it.fold.open=true;
          it.el.scrollIntoView({behavior:'smooth',block:'start'});
          links.forEach(function(x){x.classList.toggle('active',x===a);});
        });
        nav.appendChild(a); links.push(a);
      });
      const hero=page.querySelector('.hero');
      (hero||page.firstElementChild).insertAdjacentElement('afterend',nav);
      const io=new IntersectionObserver(function(es){
        es.forEach(function(e){
          if(e.isIntersecting){
            links.forEach(function(a){a.classList.toggle('active',a.getAttribute('href')==='#'+e.target.id);});
          }
        });
      },{rootMargin:'-72px 0px -68% 0px'});
      items.forEach(function(it){io.observe(it.el);});
    })();
    </script>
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
        var count = (cost is null ? 0 : 1) + (selfHost is null ? 0 : 1) + (oversell is null ? 0 : 1) + (capacity is null ? 0 : 1);
        var sb = new System.Text.StringBuilder();

        sb.Append("<div class=\"hero\">").Append(ReportBrand.HeroHtml)
          .Append("<h1>").Append(E(displayTitle)).Append("</h1>")
          .Append("<div class=\"sub\">")
          .Append(Loc.T("成本毛利 · 自营容量 · 超售风险 · 容量估算 · 纯本地测算",
              "Cost &amp; Margin · Self-Hosted Capacity · Oversell Risk · Capacity Estimate · Fully Local Calculation"))
          .Append("</div><div class=\"meta\">")
          .Append("<span>").Append(Loc.T("生成时间 ", "Generated at ")).Append(E(stamp)).Append("</span>")
          .Append("<span>").Append(Loc.T("价格口径：人民币 / 百万 token", "Pricing basis: CNY / M tokens")).Append("</span>")
          .Append("<span>").Append(Loc.T("未发起任何网络请求", "No network requests made")).Append("</span>")
          .Append("</div></div>");

        sb.Append("<div class=\"notice\">").Append(E(AssumptionNotice))
          .Append("<small>").Append(E(AssumptionDetail)).Append("</small></div>");
        if (count > 1)
            sb.Append("<div class=\"notice info\">")
              .Append(Loc.F("本报告包含 {0} 个独立测算", "This report contains {0} independent estimates", count))
              .Append("<small>").Append(Loc.T(
                  "各章节使用各自的输入参数，时间与假设可能不同，不能合并解读；请按章节分别查看。",
                  "Each section uses its own input parameters and may differ in time and assumptions; do not combine them—read each section separately."))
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

        if (count == 0)
            sb.Append("<div class=\"section\"><h2>").Append(Loc.T("尚无可导出的测算结果", "No Estimate Results Yet"))
              .Append("</h2><p class=\"empty\">")
              .Append(Loc.T("请先在任一计算器页面输入参数并点击测算，再导出报告；当前报告仅包含口径说明。",
                  "Enter parameters and run an estimate on any calculator page before exporting; this report currently contains definitions only."))
              .Append("</p></div>");

        sb.Append(AppendixHtml());

        sb.Append("<div class=\"footer\">")
          .Append(Loc.F("由 {0}（v{1}）生成", "Generated by {0} (v{1})", E(ReportBrand.FooterLine), E(ReportBrand.Version)))
          .Append(" · ").Append(Loc.F("生成时间 {0}", "Generated {0}", E(stamp)))
          .Append(" · ").Append(Loc.T("基于假设的测算", "Hypothetical estimate"))
          .Append("</div>");

        return $"""
        <!DOCTYPE html><html lang="{lang}"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{E(displayTitle)}</title><style>{ReportStyles.Compose(Css)}</style></head>
        <body><div class="page">{sb}
        </div>{Script}</body></html>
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
        var count = (cost is null ? 0 : 1) + (selfHost is null ? 0 : 1) + (oversell is null ? 0 : 1) + (capacity is null ? 0 : 1);
        var sb = new System.Text.StringBuilder();

        sb.Append("# ").Append(displayTitle).AppendLine().AppendLine();
        sb.AppendLine(Loc.F("> **⚠ {0}。**", "> **⚠ {0}.**", AssumptionNotice));
        sb.AppendLine("> " + AssumptionDetail).AppendLine();
        sb.AppendLine("- " + Loc.F("生成时间：{0}", "Generated at: {0}", stamp));
        sb.AppendLine("- " + Loc.T("价格口径：人民币 / 百万 token", "Pricing basis: CNY / M tokens"));
        sb.AppendLine("- " + Loc.T("计算方式：纯本地计算，未发起任何网络请求", "Calculation: fully local, no network requests made"));
        if (count > 1)
            sb.AppendLine(Loc.F("- **报告范围：** 本报告包含 {0} 个独立测算，各章节使用各自的输入参数，时间与假设可能不同，不能合并解读。",
                "- **Report scope:** This report contains {0} independent estimates; each section uses its own input parameters and may differ in time and assumptions—do not combine them.", count));
        sb.AppendLine();

        if (count == 0)
        {
            sb.AppendLine(Loc.T("## 尚无可导出的测算结果", "## No Estimate Results Yet")).AppendLine();
            sb.AppendLine(Loc.T("请先在任一计算器页面输入参数并点击测算，再导出报告；当前报告仅包含口径说明。",
                "Enter parameters and run an estimate on any calculator page before exporting; this report currently contains definitions only.")).AppendLine();
        }

        var sectionNo = 1;
        if (cost is not null)
            sb.Append(CostMarkdown(sectionNo++, costInputs, cost));
        if (selfHost is not null)
            sb.Append(SelfHostMarkdown(sectionNo++, selfHostInputs, selfHost));
        if (oversell is not null)
            sb.Append(OversellMarkdown(sectionNo++, oversellInputs, oversell));
        if (capacity is not null)
            sb.Append(CapacityMarkdown(sectionNo++, capacityInputs, capacity));

        sb.Append(AppendixMarkdown());

        sb.AppendLine("---");
        sb.AppendLine(Loc.F("由 {0}（v{1}）生成 · 生成时间 {2} · 基于假设的测算。",
            "Generated by {0} (v{1}) · Generated {2} · Hypothetical estimate.",
            ReportBrand.FooterLine, ReportBrand.Version, stamp));
        return sb.ToString();
    }

    // ---------- 各章节 HTML ----------

    private static string CostSection(int no, CostInputs? inp, CostResult r)
    {
        var i = inp ?? new CostInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(E(SectionTitle(no, "成本毛利测算", "Cost & Margin Estimate"))).Append("</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("上游成本 / 请求", "Upstream Cost / Request"), Money(r.UpstreamCostPerRequest), null, Loc.T("按有效输入 + 输出", "Based on effective input + output")))
          .Append(Card(Loc.T("收入 / 请求", "Revenue / Request"), Money(r.RevenuePerRequest), null, Loc.T("按销售价与命中率", "Based on sell price and hit rate")))
          .Append(Card(Loc.T("毛利 / 请求", "Gross Profit / Request"), Money(r.GrossProfitPerRequest), null, Loc.T("收入 − 成本", "Revenue − Cost")))
          .Append(Card(Loc.T("毛利率", "Gross Margin"), Pct(r.GrossMargin), null, MarginHint(r.GrossMargin)))
          .Append("</div>");

        sb.Append("<h3>").Append(Loc.T("月度与保本结果", "Monthly & Break-even Results")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("数值", "Value") },
            new[]
            {
                new[] { Loc.T("月成本", "Monthly Cost"), Money0(r.MonthlyCost) + Loc.T("（含摊销固定成本）", " (incl. amortized fixed cost)") },
                new[] { Loc.T("月收入", "Monthly Revenue"), Money0(r.MonthlyRevenue) },
                new[] { Loc.T("月毛利", "Monthly Gross Profit"), Money0(r.MonthlyGrossProfit) },
                new[] { Loc.T("保本销售输入价", "Break-even Input Sell Price"), Money4(r.BreakEvenSellInputPerM) + Loc.T(" ¥/百万 token", " ¥/M tokens") },
                new[] { Loc.T("保本销售输出价", "Break-even Output Sell Price"), Money4(r.BreakEvenSellOutputPerM) + Loc.T(" ¥/百万 token", " ¥/M tokens") },
            }));

        sb.Append("<details class=\"fold\"><summary>").Append(Loc.T("输入假设与缓存敏感性", "Input Assumptions & Cache Sensitivity")).Append("</summary>");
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
            }), firstColumnNumeric: true));
        sb.Append("</details></div>");
        return sb.ToString();
    }

    private static string SelfHostSection(int no, SelfHostInputs? inp, SelfHostResult r)
    {
        var i = inp ?? new SelfHostInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(E(SectionTitle(no, "自营容量测算", "Self-Hosted Capacity Estimate"))).Append("</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("月输出 token", "Monthly Output Tokens"), Num(r.MonthlyOutputTokens), null, Loc.T("按利用率折算", "Adjusted for utilization")))
          .Append(Card(Loc.T("单位成本（合计口径）", "Unit Cost (Combined Basis)"), Money4(r.UnitCostPerMillionTokens), "¥/M", Loc.T("输入 + 输出合计", "Input + output combined")))
          .Append(Card(Loc.T("月收入", "Monthly Revenue"), Money0(r.MonthlyRevenue), null, Loc.T("按销售均价折算", "At average sell price")))
          .Append(Card(Loc.T("月毛利", "Monthly Gross Profit"), Money0(r.MonthlyGrossProfit), null, Loc.F("毛利率 {0}", "Gross margin {0}", Pct(r.GrossMargin))))
          .Append("</div>");

        sb.Append("<details class=\"fold\"><summary>").Append(Loc.T("输入假设与计算明细", "Input Assumptions & Calculation Details")).Append("</summary>");
        sb.Append("<h3>").Append(Loc.T("产能与成本明细", "Capacity & Cost Details")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("数值", "Value") },
            new[]
            {
                new[] { Loc.T("日输出 token", "Daily Output Tokens"), Num(r.DailyOutputTokens) },
                new[] { Loc.T("月输入 token", "Monthly Input Tokens"), Num(r.MonthlyInputTokens) },
                new[] { Loc.T("月总 token", "Monthly Total Tokens"), Num(r.MonthlyTotalTokens) },
                new[] { Loc.T("单位成本（输出口径）", "Unit Cost (Output Basis)"), Money4(r.UnitCostPerMillionOutputTokens) + Loc.T(" ¥/百万输出 token", " ¥/M output tokens") },
            }));

        sb.Append("<h3>").Append(Loc.T("输入假设", "Input Assumptions")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("取值", "Value") },
            new[]
            {
                new[] { Loc.T("固定成本", "Fixed Monthly Cost"), Money0(i.FixedMonthlyCost) },
                new[] { Loc.T("利用率", "Utilization"), Pct0(i.Utilization * 100) },
                new[] { Loc.T("实测聚合输出吞吐", "Measured Aggregate Output"), $"{Num(i.MeasuredAggregateTps, "0")} tok/s" },
                new[] { Loc.T("输入输出比", "Input/Output Ratio"), Num(i.InputOutputRatio, "0.#") },
                new[] { Loc.T("每月天数", "Days per Month"), i.DaysPerMonth.ToString(CultureInfo.InvariantCulture) },
                new[] { Loc.T("销售均价", "Average Sell Price"), Money4(i.SellPricePerM) + Loc.T(" ¥/百万 token", " ¥/M tokens") },
            }));
        sb.Append("</details></div>");
        return sb.ToString();
    }

    private static string OversellSection(int no, OversellInputs? inp, OversellResult r)
    {
        var i = inp ?? new OversellInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(E(SectionTitle(no, "超售测算", "Oversell Estimate"))).Append("</h2>");

        sb.Append("<div class=\"cards cards-3\">")
          .Append(Card(Loc.T("建议最大售出（TPM）", "Recommended Max Sold (TPM)"), Num(r.RecommendedMaxSoldTpm), null, Loc.T("保留 20% 安全余量", "20% safety margin retained")))
          .Append(Card(Loc.T("建议最大售出（RPM）", "Recommended Max Sold (RPM)"), Num(r.RecommendedMaxSoldRpm), null, Loc.T("保留 20% 安全余量", "20% safety margin retained")))
          .Append(Card(Loc.T("建议最大售出（并发）", "Recommended Max Sold (Concurrency)"), Num(r.RecommendedMaxSoldConcurrency), null, Loc.T("保留 20% 安全余量", "20% safety margin retained")))
          .Append("</div>");

        sb.Append("<details class=\"fold\"><summary>").Append(Loc.T("输入假设与三维度明细", "Input Assumptions & Three-Dimension Details")).Append("</summary>");
        sb.Append("<h3>").Append(Loc.T("三个维度明细", "Three Dimensions")).Append("</h3>");
        sb.Append(Table(
            new[]
            {
                Loc.T("维度", "Dimension"),
                Loc.T("池容量", "Pool Capacity"),
                Loc.T("售出峰值", "Sold Peak"),
                Loc.T("超售比", "Oversell Ratio"),
                Loc.T("预期同时峰值", "Expected Concurrent Peak"),
                Loc.T("余量", "Headroom"),
            },
            new[]
            {
                new[] { "TPM", Num(i.PoolTpm), Num(r.SoldTpm), Ratio(r.OversellRatioTpm), Num(r.ExpectedTpm), Num(r.RemainingTpm) },
                new[] { "RPM", Num(i.PoolRpm), Num(r.SoldRpm), Ratio(r.OversellRatioRpm), Num(r.ExpectedRpm), Num(r.RemainingRpm) },
                new[] { Loc.T("并发", "Concurrency"), Num(i.PoolConcurrency), Num(r.SoldConcurrency), Ratio(r.OversellRatioConcurrency), Num(r.ExpectedConcurrency), Num(r.RemainingConcurrency) },
            }));

        sb.Append("<h3>").Append(Loc.T("输入假设", "Input Assumptions")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("取值", "Value") },
            new[]
            {
                new[] { Loc.T("客户数", "Customers"), i.CustomerCount.ToString(CultureInfo.InvariantCulture) },
                new[] { Loc.T("每客户峰值 TPM", "Customer Peak TPM"), Num(i.CustomerPeakTpm) },
                new[] { Loc.T("每客户峰值 RPM", "Customer Peak RPM"), Num(i.CustomerPeakRpm) },
                new[] { Loc.T("每客户峰值并发", "Customer Peak Concurrency"), Num(i.CustomerPeakConcurrency) },
                new[] { Loc.T("同时峰值系数", "Coincidence Factor"), Pct0(i.CoincidenceFactor * 100) },
            }));
        sb.Append("</details></div>");
        return sb.ToString();
    }

    private static string CapacitySection(int no, CapacityInputs? inp, CapacityResult r)
    {
        var i = inp ?? new CapacityInputs();
        var sb = new System.Text.StringBuilder();
        sb.Append("<div class=\"section\"><h2>").Append(E(SectionTitle(no, "容量估算", "Capacity Estimate"))).Append("</h2>");

        sb.Append("<div class=\"cards\">")
          .Append(Card(Loc.T("所需并发", "Required Concurrency"), r.RequiredConcurrency.ToString(CultureInfo.InvariantCulture), null, Loc.T("用户 × 每用户流数", "Users × streams per user")))
          .Append(Card(Loc.T("所需 RPM", "Required RPM"), Num(r.RequiredRpm), "req/min", Loc.T("并发 × 60 ÷ 平均耗时", "Concurrency × 60 ÷ avg latency")))
          .Append(Card(Loc.T("所需 TPM", "Required TPM"), Num(r.RequiredTpm), "tok/min", Loc.T("输入 + 输出合计", "Combined input + output")))
          .Append(Card(Loc.T("所需实例数", "Required Instances"), r.RequiredInstances.ToString(CultureInfo.InvariantCulture), Loc.T("台", "instances"), Loc.T("聚合输出 ÷ 单实例实测", "Aggregate output ÷ per-instance measured")))
          .Append("</div>");

        sb.Append("<details class=\"fold\"><summary>").Append(Loc.T("输入假设与计算明细", "Input Assumptions & Calculation Details")).Append("</summary>");
        sb.Append("<h3>").Append(Loc.T("补充结果", "Additional Results")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("数值", "Value") },
            new[]
            {
                new[] { Loc.T("所需输出 TPM", "Required Output TPM"), Num(r.RequiredOutputTpm) },
                new[] { Loc.T("所需聚合输出 TPS", "Required Aggregate Output TPS"), Num(r.RequiredAggregateOutputTps) + " tok/s" },
            }));

        sb.Append("<h3>").Append(Loc.T("输入假设", "Input Assumptions")).Append("</h3>");
        sb.Append(Table(
            new[] { Loc.T("项目", "Item"), Loc.T("取值", "Value") },
            new[]
            {
                new[] { Loc.T("用户数 / 每用户流数", "Users / Streams per User"), $"{i.Users} / {Num(i.StreamsPerUser, "0.#")}" },
                new[] { Loc.T("每请求输入 token", "Input Tokens per Request"), Num(i.InputTokens, "0") },
                new[] { Loc.T("每请求输出 token", "Output Tokens per Request"), Num(i.OutputTokens, "0") },
                new[] { Loc.T("单流输出速率", "Single-Stream Output Speed"), $"{Num(i.SingleStreamTps, "0")} tok/s" },
                new[] { Loc.T("平均请求耗时", "Average Request Duration"), $"{Num(i.AvgRequestSeconds, "0.#")} s" },
                new[] { Loc.T("单实例实测聚合吞吐", "Measured Aggregate TPS per Instance"), $"{Num(i.MeasuredAggregateTpsPerInstance, "0")} tok/s" },
            }));
        sb.Append("</details></div>");
        return sb.ToString();
    }

    private static string AppendixHtml() => $"""
    <details class="fold appendix"><summary>{E(Loc.T("附录：口径与公式说明", "Appendix: Definitions & Formulas"))}</summary>
    <ul class="findings">
    <li><b>{E(Loc.T("通用口径", "General basis"))}</b>：{E(Loc.T("所有价格单位为人民币 / 百万 token；自营与容量测算按全月固定成本口径，不考虑阶梯折扣、税费与运维人力；全部为假设测算，不是实测结论。",
        "All prices are CNY per million tokens; self-hosted and capacity estimates use a full-month fixed-cost basis and exclude tiered discounts, taxes, and staffing; all figures are hypothetical estimates, not measured conclusions."))}</li>
    <li><b>{E(Loc.T("成本毛利", "Cost & Margin"))}</b>：{E(Loc.T("上游成本 / 请求 = [输入 × (1 − 命中率) × 输入价 + 输入 × 命中率 × 缓存价 + 输出 × 输出价] ÷ 1,000,000；收入 / 请求按销售价同式计算；月成本 = 单请求成本 × 月请求数 + 固定成本 ÷ 利用率；月毛利 = 月收入 − 月成本；毛利率 = 月毛利 ÷ 月收入（单请求毛利率同一口径）。保本售价为保持其他价格关系不变、使单请求毛利为 0 的输入或输出销售价。",
        "Upstream cost/request = [input × (1 − hit rate) × input price + input × hit rate × cache price + output × output price] ÷ 1,000,000; revenue/request uses the same formula with sell prices; monthly cost = cost/request × monthly requests + fixed cost ÷ utilization; monthly gross profit = monthly revenue − monthly cost; gross margin = gross profit ÷ revenue. Break-even sell price is the input or output sell price that makes per-request gross profit zero while holding other price relationships constant."))}</li>
    <li><b>{E(Loc.T("自营容量", "Self-Hosted Capacity"))}</b>：{E(Loc.T("日输出 token = 实测聚合输出 tok/s × 86,400 × 利用率；月输出 = 日输出 × 每月天数；月输入 = 月输出 × 输入输出比；月总 token = 月输出 + 月输入；单位成本（合计口径）= 固定成本 ÷ 月总 token × 1,000,000；输出口径单位成本 = 固定成本 ÷ 月输出 token × 1,000,000；月收入 = 月总 token ÷ 1,000,000 × 销售均价；月毛利 = 月收入 − 固定成本。",
        "Daily output tokens = measured aggregate tok/s × 86,400 × utilization; monthly output = daily output × days per month; monthly input = monthly output × input/output ratio; monthly total = output + input; unit cost (combined) = fixed cost ÷ monthly total tokens × 1,000,000; output-basis unit cost = fixed cost ÷ monthly output tokens × 1,000,000; monthly revenue = monthly total tokens ÷ 1,000,000 × average sell price; monthly gross profit = revenue − fixed cost."))}</li>
    <li><b>{E(Loc.T("超售测算", "Oversell Estimate"))}</b>：{E(Loc.T("售出峰值 = 单客户峰值 × 客户数；超售比 = 售出峰值 ÷ 池容量；预期同时峰值 = 售出峰值 × 同时峰值系数；余量 = 池容量 − 预期同时峰值；建议最大售出 = 池容量 × 0.8 ÷ 同时峰值系数（保留 20% 安全余量）。",
        "Sold peak = customer peak × customer count; oversell ratio = sold peak ÷ pool capacity; expected concurrent peak = sold peak × coincidence factor; headroom = pool capacity − expected concurrent peak; recommended max sold = pool capacity × 0.8 ÷ coincidence factor (20% safety margin retained)."))}</li>
    <li><b>{E(Loc.T("容量估算", "Capacity Estimate"))}</b>：{E(Loc.T("所需并发 = ⌈用户数 × 每用户流数⌉；所需 RPM = 所需并发 × 60 ÷ 平均请求秒数；所需 TPM = 所需 RPM ×（输入 + 输出 token）；所需输出 TPM = 所需 RPM × 输出 token；所需聚合输出 TPS = 所需并发 × 单流 tok/s；所需实例数 = ⌈所需聚合输出 TPS ÷ 单实例实测聚合 tok/s⌉。",
        "Required concurrency = ⌈users × streams per user⌉; required RPM = required concurrency × 60 ÷ average request seconds; required TPM = required RPM × (input + output tokens); required output TPM = required RPM × output tokens; required aggregate output TPS = required concurrency × single-stream tok/s; required instances = ⌈required aggregate output TPS ÷ measured aggregate tok/s per instance⌉."))}</li>
    </ul></details>
    """;

    // ---------- 各章节 Markdown ----------

    private static string CostMarkdown(int no, CostInputs? inp, CostResult r)
    {
        var i = inp ?? new CostInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("## " + SectionTitle(no, "成本毛利测算", "Cost & Margin Estimate")).AppendLine();
        sb.AppendLine("### " + Loc.T("关键结论", "Key Results")).AppendLine();
        sb.AppendLine("| " + Loc.T("指标", "Metric") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("上游成本 / 请求", "Upstream Cost / Request") + $" | {Money(r.UpstreamCostPerRequest)} |");
        sb.AppendLine("| " + Loc.T("收入 / 请求", "Revenue / Request") + $" | {Money(r.RevenuePerRequest)} |");
        sb.AppendLine("| " + Loc.T("毛利 / 请求", "Gross Profit / Request") + $" | {Money(r.GrossProfitPerRequest)} |");
        sb.AppendLine("| " + Loc.T("毛利率", "Gross Margin") + $" | {Pct(r.GrossMargin)} |").AppendLine();

        sb.AppendLine("### " + Loc.T("月度与保本结果", "Monthly & Break-even Results")).AppendLine();
        sb.AppendLine("| " + Loc.T("项目", "Item") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("月成本", "Monthly Cost") + $" | {Money0(r.MonthlyCost)}" + Loc.T("（含摊销固定成本）", " (incl. amortized fixed cost)") + " |");
        sb.AppendLine("| " + Loc.T("月收入", "Monthly Revenue") + $" | {Money0(r.MonthlyRevenue)} |");
        sb.AppendLine("| " + Loc.T("月毛利", "Monthly Gross Profit") + $" | {Money0(r.MonthlyGrossProfit)} |");
        sb.AppendLine("| " + Loc.T("保本销售输入价", "Break-even Input Sell Price") + $" | {Money4(r.BreakEvenSellInputPerM)}" + Loc.T(" ¥/百万 token", " ¥/M tokens") + " |");
        sb.AppendLine("| " + Loc.T("保本销售输出价", "Break-even Output Sell Price") + $" | {Money4(r.BreakEvenSellOutputPerM)}" + Loc.T(" ¥/百万 token", " ¥/M tokens") + " |").AppendLine();

        sb.AppendLine("### " + Loc.T("输入假设与缓存敏感性", "Input Assumptions & Cache Sensitivity")).AppendLine();
        sb.AppendLine("| " + Loc.T("项目", "Item") + " | " + Loc.T("取值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("上游价格 输入 / 输出 / 缓存", "Upstream Price Input / Output / Cache") + $" | {Money4(i.InputPricePerM)} / {Money4(i.OutputPricePerM)} / {Money4(i.CachePricePerM)} ¥/M |");
        sb.AppendLine("| " + Loc.T("销售价格 输入 / 输出 / 缓存", "Sell Price Input / Output / Cache") + $" | {Money4(i.SellInputPerM)} / {Money4(i.SellOutputPerM)} / {Money4(i.SellCachePerM)} ¥/M |");
        sb.AppendLine("| " + Loc.T("每请求 token 输入 / 输出", "Tokens per Request Input / Output") + $" | {Num(i.InputTokensPerRequest, "0")} / {Num(i.OutputTokensPerRequest, "0")} |");
        sb.AppendLine("| " + Loc.T("缓存命中率", "Cache Hit Rate") + $" | {Pct0(i.CacheHitRate * 100)} |");
        sb.AppendLine("| " + Loc.T("月请求数", "Monthly Requests") + $" | {Num(i.RequestsPerMonth, "0")} |");
        sb.AppendLine("| " + Loc.T("固定成本 / 利用率", "Fixed Cost / Utilization") + $" | {Money0(i.FixedMonthlyCost)} / {Pct0(i.Utilization * 100)} |").AppendLine();

        sb.AppendLine("#### " + Loc.T("缓存命中率敏感性", "Cache Hit Rate Sensitivity")).AppendLine();
        sb.AppendLine($"| {Loc.T("缓存命中率", "Cache Hit Rate")} | {Loc.T("成本 / 请求", "Cost / Request")} | {Loc.T("收入 / 请求", "Revenue / Request")} | {Loc.T("毛利 / 请求", "Gross Profit / Request")} | {Loc.T("毛利率", "Gross Margin")} |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: |");
        foreach (var s in r.CacheSensitivity)
            sb.AppendLine($"| {Pct0(s.CacheHitRate * 100)} | {Money(s.CostPerRequest)} | {Money(s.RevenuePerRequest)} | {Money(s.GrossProfitPerRequest)} | {Pct(s.GrossMargin)} |");
        sb.AppendLine();
        return sb.ToString();
    }

    private static string SelfHostMarkdown(int no, SelfHostInputs? inp, SelfHostResult r)
    {
        var i = inp ?? new SelfHostInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("## " + SectionTitle(no, "自营容量测算", "Self-Hosted Capacity Estimate")).AppendLine();
        sb.AppendLine("### " + Loc.T("关键结论", "Key Results")).AppendLine();
        sb.AppendLine("| " + Loc.T("指标", "Metric") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("月输出 token", "Monthly Output Tokens") + $" | {Num(r.MonthlyOutputTokens)} |");
        sb.AppendLine("| " + Loc.T("单位成本（合计口径）", "Unit Cost (Combined Basis)") + $" | {Money4(r.UnitCostPerMillionTokens)}" + Loc.T(" ¥/百万 token", " ¥/M tokens") + " |");
        sb.AppendLine("| " + Loc.T("月收入", "Monthly Revenue") + $" | {Money0(r.MonthlyRevenue)} |");
        sb.AppendLine("| " + Loc.T("月毛利", "Monthly Gross Profit") + $" | {Money0(r.MonthlyGrossProfit)} |").AppendLine();

        sb.AppendLine("### " + Loc.T("输入假设与计算明细", "Input Assumptions & Calculation Details")).AppendLine();
        sb.AppendLine("| " + Loc.T("项目", "Item") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("日输出 token", "Daily Output Tokens") + $" | {Num(r.DailyOutputTokens)} |");
        sb.AppendLine("| " + Loc.T("月输入 token", "Monthly Input Tokens") + $" | {Num(r.MonthlyInputTokens)} |");
        sb.AppendLine("| " + Loc.T("月总 token", "Monthly Total Tokens") + $" | {Num(r.MonthlyTotalTokens)} |");
        sb.AppendLine("| " + Loc.T("单位成本（输出口径）", "Unit Cost (Output Basis)") + $" | {Money4(r.UnitCostPerMillionOutputTokens)}" + Loc.T(" ¥/百万输出 token", " ¥/M output tokens") + " |");
        sb.AppendLine("| " + Loc.T("固定成本", "Fixed Monthly Cost") + $" | {Money0(i.FixedMonthlyCost)} |");
        sb.AppendLine("| " + Loc.T("利用率", "Utilization") + $" | {Pct0(i.Utilization * 100)} |");
        sb.AppendLine("| " + Loc.T("实测聚合输出吞吐", "Measured Aggregate Output") + $" | {Num(i.MeasuredAggregateTps, "0")} tok/s |");
        sb.AppendLine("| " + Loc.T("输入输出比", "Input/Output Ratio") + $" | {Num(i.InputOutputRatio, "0.#")} |");
        sb.AppendLine("| " + Loc.T("每月天数", "Days per Month") + $" | {i.DaysPerMonth} |");
        sb.AppendLine("| " + Loc.T("销售均价", "Average Sell Price") + $" | {Money4(i.SellPricePerM)}" + Loc.T(" ¥/百万 token", " ¥/M tokens") + " |");
        sb.AppendLine("| " + Loc.T("毛利率", "Gross Margin") + $" | {Pct(r.GrossMargin)} |").AppendLine();
        return sb.ToString();
    }

    private static string OversellMarkdown(int no, OversellInputs? inp, OversellResult r)
    {
        var i = inp ?? new OversellInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("## " + SectionTitle(no, "超售测算", "Oversell Estimate")).AppendLine();
        sb.AppendLine("### " + Loc.T("关键结论", "Key Results")).AppendLine();
        sb.AppendLine("| " + Loc.T("维度", "Dimension") + " | " + Loc.T("建议最大售出", "Recommended Max Sold") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine($"| TPM | {Num(r.RecommendedMaxSoldTpm)} |");
        sb.AppendLine($"| RPM | {Num(r.RecommendedMaxSoldRpm)} |");
        sb.AppendLine($"| {Loc.T("并发", "Concurrency")} | {Num(r.RecommendedMaxSoldConcurrency)} |").AppendLine();

        sb.AppendLine("### " + Loc.T("输入假设与三维度明细", "Input Assumptions & Three-Dimension Details")).AppendLine();
        sb.AppendLine($"| {Loc.T("维度", "Dimension")} | {Loc.T("池容量", "Pool Capacity")} | {Loc.T("售出峰值", "Sold Peak")} | {Loc.T("超售比", "Oversell Ratio")} | {Loc.T("预期同时峰值", "Expected Concurrent Peak")} | {Loc.T("余量", "Headroom")} |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: |");
        sb.AppendLine($"| TPM | {Num(i.PoolTpm)} | {Num(r.SoldTpm)} | {Ratio(r.OversellRatioTpm)} | {Num(r.ExpectedTpm)} | {Num(r.RemainingTpm)} |");
        sb.AppendLine($"| RPM | {Num(i.PoolRpm)} | {Num(r.SoldRpm)} | {Ratio(r.OversellRatioRpm)} | {Num(r.ExpectedRpm)} | {Num(r.RemainingRpm)} |");
        sb.AppendLine($"| {Loc.T("并发", "Concurrency")} | {Num(i.PoolConcurrency)} | {Num(r.SoldConcurrency)} | {Ratio(r.OversellRatioConcurrency)} | {Num(r.ExpectedConcurrency)} | {Num(r.RemainingConcurrency)} |").AppendLine();
        sb.AppendLine(Loc.F("输入假设：客户 {0} 家，每客户峰值 TPM/RPM/并发 = {1} / {2} / {3}，同时峰值系数 {4}。",
            "Input assumptions: {0} customers, customer peak TPM/RPM/concurrency = {1} / {2} / {3}, coincidence factor {4}.",
            i.CustomerCount, Num(i.CustomerPeakTpm), Num(i.CustomerPeakRpm), Num(i.CustomerPeakConcurrency), Pct0(i.CoincidenceFactor * 100))).AppendLine();
        return sb.ToString();
    }

    private static string CapacityMarkdown(int no, CapacityInputs? inp, CapacityResult r)
    {
        var i = inp ?? new CapacityInputs();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("## " + SectionTitle(no, "容量估算", "Capacity Estimate")).AppendLine();
        sb.AppendLine("### " + Loc.T("关键结论", "Key Results")).AppendLine();
        sb.AppendLine("| " + Loc.T("指标", "Metric") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("所需并发", "Required Concurrency") + $" | {r.RequiredConcurrency} |");
        sb.AppendLine("| " + Loc.T("所需 RPM", "Required RPM") + $" | {Num(r.RequiredRpm)} |");
        sb.AppendLine("| " + Loc.T("所需 TPM", "Required TPM") + $" | {Num(r.RequiredTpm)} |");
        sb.AppendLine("| " + Loc.T("所需实例数", "Required Instances") + $" | {r.RequiredInstances} |").AppendLine();

        sb.AppendLine("### " + Loc.T("输入假设与计算明细", "Input Assumptions & Calculation Details")).AppendLine();
        sb.AppendLine("| " + Loc.T("项目", "Item") + " | " + Loc.T("数值", "Value") + " |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine("| " + Loc.T("所需输出 TPM", "Required Output TPM") + $" | {Num(r.RequiredOutputTpm)} |");
        sb.AppendLine("| " + Loc.T("所需聚合输出 TPS", "Required Aggregate Output TPS") + $" | {Num(r.RequiredAggregateOutputTps)} tok/s |");
        sb.AppendLine("| " + Loc.T("用户数 / 每用户流数", "Users / Streams per User") + $" | {i.Users} / {Num(i.StreamsPerUser, "0.#")} |");
        sb.AppendLine("| " + Loc.T("每请求输入 token", "Input Tokens per Request") + $" | {Num(i.InputTokens, "0")} |");
        sb.AppendLine("| " + Loc.T("每请求输出 token", "Output Tokens per Request") + $" | {Num(i.OutputTokens, "0")} |");
        sb.AppendLine("| " + Loc.T("单流输出速率", "Single-Stream Output Speed") + $" | {Num(i.SingleStreamTps, "0")} tok/s |");
        sb.AppendLine("| " + Loc.T("平均请求耗时", "Average Request Duration") + $" | {Num(i.AvgRequestSeconds, "0.#")} s |");
        sb.AppendLine("| " + Loc.T("单实例实测聚合吞吐", "Measured Aggregate TPS per Instance") + $" | {Num(i.MeasuredAggregateTpsPerInstance, "0")} tok/s |").AppendLine();
        return sb.ToString();
    }

    private static string AppendixMarkdown()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("## " + Loc.T("附录：口径与公式说明", "Appendix: Definitions & Formulas")).AppendLine();
        sb.AppendLine("- **" + Loc.T("通用口径", "General basis") + "**：" + Loc.T(
            "所有价格单位为人民币 / 百万 token；自营与容量测算按全月固定成本口径，不考虑阶梯折扣、税费与运维人力；全部为假设测算，不是实测结论。",
            "All prices are CNY per million tokens; self-hosted and capacity estimates use a full-month fixed-cost basis and exclude tiered discounts, taxes, and staffing; all figures are hypothetical estimates, not measured conclusions."));
        sb.AppendLine("- **" + Loc.T("成本毛利", "Cost & Margin") + "**：" + Loc.T(
            "上游成本 / 请求 = [输入 × (1 − 命中率) × 输入价 + 输入 × 命中率 × 缓存价 + 输出 × 输出价] ÷ 1,000,000；收入 / 请求按销售价同式计算；月成本 = 单请求成本 × 月请求数 + 固定成本 ÷ 利用率；月毛利 = 月收入 − 月成本；毛利率 = 月毛利 ÷ 月收入（单请求毛利率同一口径）。保本售价为保持其他价格关系不变、使单请求毛利为 0 的输入或输出销售价。",
            "Upstream cost/request = [input × (1 − hit rate) × input price + input × hit rate × cache price + output × output price] ÷ 1,000,000; revenue/request uses the same formula with sell prices; monthly cost = cost/request × monthly requests + fixed cost ÷ utilization; monthly gross profit = monthly revenue − monthly cost; gross margin = gross profit ÷ revenue. Break-even sell price is the input or output sell price that makes per-request gross profit zero while holding other price relationships constant."));
        sb.AppendLine("- **" + Loc.T("自营容量", "Self-Hosted Capacity") + "**：" + Loc.T(
            "日输出 token = 实测聚合输出 tok/s × 86,400 × 利用率；月输出 = 日输出 × 每月天数；月输入 = 月输出 × 输入输出比；月总 token = 月输出 + 月输入；单位成本（合计口径）= 固定成本 ÷ 月总 token × 1,000,000；输出口径单位成本 = 固定成本 ÷ 月输出 token × 1,000,000；月收入 = 月总 token ÷ 1,000,000 × 销售均价；月毛利 = 月收入 − 固定成本。",
            "Daily output tokens = measured aggregate tok/s × 86,400 × utilization; monthly output = daily output × days per month; monthly input = monthly output × input/output ratio; monthly total = output + input; unit cost (combined) = fixed cost ÷ monthly total tokens × 1,000,000; output-basis unit cost = fixed cost ÷ monthly output tokens × 1,000,000; monthly revenue = monthly total tokens ÷ 1,000,000 × average sell price; monthly gross profit = revenue − fixed cost."));
        sb.AppendLine("- **" + Loc.T("超售测算", "Oversell Estimate") + "**：" + Loc.T(
            "售出峰值 = 单客户峰值 × 客户数；超售比 = 售出峰值 ÷ 池容量；预期同时峰值 = 售出峰值 × 同时峰值系数；余量 = 池容量 − 预期同时峰值；建议最大售出 = 池容量 × 0.8 ÷ 同时峰值系数（保留 20% 安全余量）。",
            "Sold peak = customer peak × customer count; oversell ratio = sold peak ÷ pool capacity; expected concurrent peak = sold peak × coincidence factor; headroom = pool capacity − expected concurrent peak; recommended max sold = pool capacity × 0.8 ÷ coincidence factor (20% safety margin retained)."));
        sb.AppendLine("- **" + Loc.T("容量估算", "Capacity Estimate") + "**：" + Loc.T(
            "所需并发 = ⌈用户数 × 每用户流数⌉；所需 RPM = 所需并发 × 60 ÷ 平均请求秒数；所需 TPM = 所需 RPM ×（输入 + 输出 token）；所需输出 TPM = 所需 RPM × 输出 token；所需聚合输出 TPS = 所需并发 × 单流 tok/s；所需实例数 = ⌈所需聚合输出 TPS ÷ 单实例实测聚合 tok/s⌉。",
            "Required concurrency = ⌈users × streams per user⌉; required RPM = required concurrency × 60 ÷ average request seconds; required TPM = required RPM × (input + output tokens); required output TPM = required RPM × output tokens; required aggregate output TPS = required concurrency × single-stream tok/s; required instances = ⌈required aggregate output TPS ÷ measured aggregate tok/s per instance⌉.")).AppendLine();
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

    private static string E(string? text) => WebUtility.HtmlEncode(text ?? "");

    private static string MarginHint(decimal margin) => margin switch
    {
        < 0 => Loc.T("亏损", "Loss"),
        < 0.2m => Loc.T("偏低", "Low"),
        < 0.4m => Loc.T("中等", "Moderate"),
        _ => Loc.T("健康", "Healthy"),
    };

    private static string Card(string key, string value, string? unit, string detail)
        => $"<div class=\"card\"><div class=\"k\">{E(key)}</div><div class=\"v\">{E(value)}" +
           (unit is null ? "" : $"<small>{E(unit)}</small>") +
           $"</div><div class=\"d\">{E(detail)}</div></div>";

    /// <summary>首列文本、其余数值列右对齐的表格；headers 为空时不输出表头。</summary>
    private static string Table(string[] headers, IEnumerable<string[]> rows, bool firstColumnNumeric = false)
    {
        var sb = new System.Text.StringBuilder("<div class=\"table-scroll\" tabindex=\"0\"><table>");
        if (headers.Length > 0)
        {
            sb.Append("<thead><tr>");
            for (var c = 0; c < headers.Length; c++)
                sb.Append(c == 0 && !firstColumnNumeric ? "<th>" : "<th class=\"num\">").Append(E(headers[c])).Append("</th>");
            sb.Append("</tr></thead>");
        }
        sb.Append("<tbody>");
        foreach (var row in rows)
        {
            sb.Append("<tr>");
            for (var c = 0; c < row.Length; c++)
                sb.Append(c == 0 && !firstColumnNumeric ? "<td>" : "<td class=\"num\">").Append(E(row[c])).Append("</td>");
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
