using System.Globalization;
using System.Net;
using System.Text;

namespace MultimodalTool.Core;

/// <summary>
/// “模型服务能力评估报告”的 HTML / Markdown 生成器。
/// 只呈现实测与折算结果，不做通过/不通过判定，也不输出分级着色。
/// </summary>
public static class ServiceAssessmentReport
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Css = """
    :root{--ink:#111827;--muted:#6b7280;--line:#e5e7eb;--bg:#f5f7fb;--accent:#4f46e5;
    --accent-2:#6366f1;--soft:#eef2ff;--soft-line:#e0e7ff}
    *{box-sizing:border-box}
    body{margin:0;background:var(--bg);color:var(--ink);
      font:14.5px/1.65 -apple-system,"Segoe UI","Microsoft YaHei",sans-serif}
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
    .hero h1{margin:0 0 8px;font-size:27px;letter-spacing:.3px;word-break:break-all}
    .hero h1 .ids{display:block;font-size:15px;font-weight:600;opacity:.92;margin-top:6px;letter-spacing:0}
    .hero .sub{opacity:.9;font-size:13.5px;margin-bottom:16px;line-height:1.7}
    .hero .meta{display:flex;flex-wrap:wrap;gap:8px}
    .hero .meta span{background:rgba(255,255,255,.10);border:1px solid rgba(255,255,255,.16);
      border-radius:999px;padding:3px 12px;font-size:12px;max-width:100%;word-break:break-all}
    .cards{display:grid;grid-template-columns:repeat(auto-fit,minmax(190px,1fr));gap:14px;margin:18px 0 6px}
    .cards.cards-4{grid-template-columns:repeat(4,1fr)}
    .card{background:#fff;border:1px solid var(--line);border-radius:12px;padding:16px 18px;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .card .k{font-size:12.5px;color:var(--muted);margin-bottom:6px}
    .card .v{font-size:24px;font-weight:700;word-break:break-word;font-variant-numeric:tabular-nums}
    .card .v small{font-size:12px;font-weight:500;color:var(--muted);margin-left:4px}
    .card .d{font-size:12px;color:var(--muted);margin-top:5px;line-height:1.55}
    .section{background:#fff;border:1px solid var(--line);border-radius:14px;padding:26px 28px;margin-top:16px;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .section h2{margin:0 0 16px;font-size:18px;display:flex;align-items:center;gap:9px}
    .section h2::before{content:"";width:4px;height:18px;border-radius:2px;background:var(--accent)}
    .section h3{margin:22px 0 10px;font-size:14.5px;color:#374151}
    .table-scroll{overflow-x:auto;margin:0 -6px;padding:0 6px 4px;-webkit-overflow-scrolling:touch}
    .table-scroll.tall{max-height:72vh;overflow:auto;border:1px solid var(--line);border-radius:10px;background:#fff;margin:0;padding:0}
    .table-scroll.tall table{margin:0}
    .table-scroll.tall thead th{position:sticky;top:0;z-index:3;box-shadow:inset 0 -1px 0 var(--line)}
    .table-scroll.tall th:first-child,.table-scroll.tall td:first-child{position:sticky;left:0;z-index:2;background:#fff}
    .table-scroll.tall th:first-child{z-index:4;background:#fafbfe}
    table{width:100%;border-collapse:collapse;font-size:13px;min-width:680px}
    th,td{padding:10px 12px;border-bottom:1px solid var(--line);text-align:left;vertical-align:middle}
    th{font-size:12px;letter-spacing:.2px;color:var(--muted);background:#fafbfe;font-weight:600;white-space:nowrap}
    td:first-child{white-space:nowrap}
    td.num{font-variant-numeric:tabular-nums;white-space:nowrap;text-align:right}
    th.num{text-align:right}
    td.num strong{font-size:13.5px;color:var(--accent)}
    .scene-table{min-width:980px}
    .ladder-table{min-width:1080px}
    .scene-table th:first-child,.scene-table td:first-child{position:sticky;left:0;z-index:1;background:#fff}
    .scene-table th:first-child{background:#fafbfe}
    .summary{border:1px solid var(--soft-line);background:linear-gradient(180deg,#f7f8ff,#fff);
      border-left:4px solid var(--accent);border-radius:12px;padding:20px 22px;margin:18px 0 4px}
    .summary .headline{margin:0 0 8px;font-size:20px;font-weight:700;line-height:1.55}
    .summary p{margin:0;font-size:13.5px;color:#374151;line-height:1.8}
    .summary p b{color:#312e81}
    .note-line{color:#667085;font-size:12.5px;margin:12px 0 0;line-height:1.65}
    .soft-note{background:#fafbfe;border:1px solid var(--line);border-radius:10px;
      padding:12px 16px;margin-top:14px;font-size:12.5px;color:#4b5563;line-height:1.8}
    .soft-note b{color:var(--ink)}
    code{font-family:Consolas,monospace;font-size:12px;background:#f3f4f6;border-radius:5px;
      padding:1px 6px;word-break:break-all}
    .pill{display:inline-block;font-size:11px;border-radius:999px;padding:2px 9px;background:var(--soft);
      color:#4338ca;border:1px solid var(--soft-line);white-space:nowrap}
    .tag-muted{display:inline-block;font-size:11px;border-radius:6px;padding:1px 7px;
      border:1px solid var(--line);background:#fafbfe;color:var(--muted);white-space:nowrap}
    ul.findings{margin:0;padding-left:20px}
    ul.findings li{margin:8px 0;line-height:1.8}
    .kv td:first-child{width:160px;background:#fafbfe;color:var(--muted);font-weight:600;white-space:nowrap}
    details.fold{border:1px solid var(--line);border-radius:12px;padding:10px 16px 12px;margin:10px 0;background:#fafbfe}
    details.fold>summary{cursor:pointer;font-size:13px;font-weight:600;color:#312e81;list-style:none}
    details.fold>summary::-webkit-details-marker{display:none}
    details.fold>summary::before{content:"▸";display:inline-block;width:16px;color:var(--accent)}
    details.fold[open]>summary::before{content:"▾"}
    details.fold[open]>summary{margin-bottom:8px}
    details.fold table{background:#fff}
    .fold-sub{display:block;font-size:12px;font-weight:400;color:var(--muted);margin-top:3px;padding-left:16px}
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
    tbody tr:hover td{background:#f8faff}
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
      .section{background:#fff;border:0;border-radius:0;box-shadow:none;padding:0!important;margin:0 0 6mm!important;break-inside:avoid}
      .cards,.cards.cards-primary,.cards.cards-4{grid-template-columns:repeat(4,1fr)!important}
      .cards.cards-5{grid-template-columns:repeat(5,1fr)!important}
      .cards.cards-3{grid-template-columns:repeat(3,1fr)!important}
      .cards.cards-2{grid-template-columns:repeat(2,1fr)!important}
      .section h2{font-size:13pt;margin:0 0 3mm;break-after:avoid}
      .section h3{font-size:10.5pt;margin:3mm 0 2mm;break-after:avoid}
      .cards{gap:3mm;margin:0 0 4mm}
      .card{box-shadow:none;break-inside:avoid}
      .summary,.soft-note,.banner{break-inside:avoid}
      table{font-size:8.5pt}
      th,td{padding:3px 4px}
      .note-line{font-size:8.5pt;line-height:1.5}
      thead{display:table-header-group}
      tr{break-inside:avoid}
      details.fold{border:0;border-radius:0;padding:0;margin:0;background:#fff;break-inside:auto}
      details.fold>summary{display:none!important}
      details.fold:not([open])>*{display:block!important}
      details:not(.fold)>summary{display:none!important}
      details:not(.fold)>:not(summary){display:block!important}
      details.ladder-fold>summary{display:block!important;font-size:10pt;color:var(--ink);margin:2mm 0}
      details.ladder-fold>summary::before{content:""}
      details.ladder-fold>.fold-sub{display:block!important;font-size:8.5pt;color:#667085;padding-left:0}
      .table-scroll,.table-scroll.tall{max-height:none!important;overflow:visible!important;border:0!important;margin:0;padding:0}
      .scene-table th:first-child,.scene-table td:first-child,
      .table-scroll.tall th:first-child,.table-scroll.tall td:first-child{position:static!important}
      .ladder-table th:nth-child(10),.ladder-table td:nth-child(10),
      .ladder-table th:nth-child(12),.ladder-table td:nth-child(12){display:none!important}
      .footer{margin-top:4mm;font-size:8pt;color:#98a2b3}
    }
    @media(max-width:820px){
      .page{padding:20px 12px 40px}
      .hero{padding:24px}
      .section{padding:18px 16px}
      .cards.cards-4{grid-template-columns:repeat(2,1fr)}
    }
    """;

    // ------------------------------------------------------------------ 格式化

    private static string Esc(string? text) => WebUtility.HtmlEncode(text ?? "");

    private static string MdText(string? text) => (text ?? "")
        .Replace("|", "\\|")
        .Replace("\r", "")
        .Replace("\n", " ")
        .Trim();

    private static string ShortCacheMode(string mode)
    {
        if (mode.Contains("内置", StringComparison.Ordinal)) return "内置命中率";
        if (mode.Contains("热缓存", StringComparison.Ordinal)) return "实测热缓存";
        if (mode.Contains("关闭", StringComparison.Ordinal)) return "关闭缓存";
        return mode;
    }

    private static string Num(double? value)
        => value is null ? "—" : value.Value.ToString("#,##0.##", Inv);

    private static string Num0(double? value)
        => value is null ? "—" : value.Value.ToString("#,##0", Inv);

    private static string Cust(double value)
        => value > 0 && value < 1 ? "<1" : Num0(value);

    private static string Pct(double? value, int decimals = 2)
        => value is null ? "—" : value.Value.ToString("0." + new string('0', decimals), Inv) + "%";

    /// <summary>带正负号的百分比，用于对比不同并发档的单流速度变化。</summary>
    private static string SignedPct(double? value)
        => value is null ? "—" : value.Value.ToString("+0.#;-0.#;0", Inv) + "%";

    private static double RatioValue(double required, double? limit)
        => limit is double l && l > 0 && required > 0 ? required / l : 0;

    private static string RatioText(double value)
        => value > 0 ? value.ToString("0.0", Inv) + "x" : "—";

    /// <summary>指标里的值本身是字符串，能解析成数字就按千分位重排，否则原样展示。</summary>
    private static string MetricValue(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "—";
        var text = raw.Trim();
        return double.TryParse(text, NumberStyles.Any, Inv, out var parsed)
            ? parsed.ToString("#,##0.##", Inv)
            : text;
    }

    private static string MetricWithUnit(string? raw, string? unit)
    {
        var value = MetricValue(raw);
        if (string.IsNullOrWhiteSpace(unit)) return value;
        var u = unit.Trim();
        return u == "%" ? $"{value}%" : $"{value} {u}";
    }

    private static string Clean(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToLowerInvariant(ch));
        return sb.ToString();
    }

    // ------------------------------------------------------------------ 组装工具

    private static string Card(string label, string value, string unit, string detail)
        => $"<div class=\"card\"><div class=\"k\">{Esc(label)}</div>" +
           $"<div class=\"v\">{Esc(value)}" +
           (value == "—" || string.IsNullOrEmpty(unit) ? "" : $"<small>{Esc(unit)}</small>") +
           $"</div><div class=\"d\">{Esc(detail)}</div></div>";

    private static string Table(string[] headers, IEnumerable<string[]> rows, string tableClass = "")
    {
        var cls = tableClass.Length > 0 ? $" class=\"{tableClass}\"" : "";
        var sb = new StringBuilder();
        sb.Append("<div class=\"table-scroll\"><table").Append(cls).Append("><thead><tr>");
        foreach (var h in headers)
            sb.Append(h.StartsWith("~", StringComparison.Ordinal)
                ? $"<th class=\"num\">{Esc(h[1..])}</th>"
                : $"<th>{Esc(h)}</th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var row in rows)
        {
            sb.Append("<tr>");
            foreach (var cell in row)
                sb.Append(cell.TrimStart().StartsWith("<td", StringComparison.OrdinalIgnoreCase)
                    ? cell
                    : $"<td>{cell}</td>");
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table></div>");
        return sb.ToString();
    }

    private const string RefineScript = """
    <script>
    (function(){
      const page=document.querySelector('.page'); if(!page) return;
      const sections=[...page.querySelectorAll('.section > h2')].filter(function(h){return !h.closest('details');});
      const folds=sections.length<4
        ? [...page.children].filter(function(el){return el.matches('details.fold');})
            .map(function(d){return d.querySelector(':scope > summary');}).filter(Boolean)
        : [];
      const items=sections.map(function(h){return {el:h,text:h.textContent};})
        .concat(folds.map(function(x){return {el:x,text:x.textContent,fold:x.parentElement};}));
      if(items.length<4) return;
      const nav=document.createElement('nav'); nav.className='toc';
      items.forEach(function(it,i){
        if(!it.el.id) it.el.id=(it.fold?'fold-':'sec-')+(i+1);
        const a=document.createElement('a');
        a.href='#'+it.el.id;
        a.textContent=it.text.replace(/^[一二三四五六七八九十]+、/,'');
        a.addEventListener('click',function(ev){
          ev.preventDefault();
          if(it.fold) it.fold.open=true;
          it.el.scrollIntoView({behavior:'smooth',block:'start'});
          links.forEach(function(x){x.classList.toggle('active',x===a);});
        });
        nav.appendChild(a);
      });
      const hero=page.querySelector('.hero');
      (hero||page.firstElementChild).insertAdjacentElement('afterend',nav);
      const links=[...nav.children];
      const io=new IntersectionObserver(function(es){
        es.forEach(function(e){
          if(e.isIntersecting){
            links.forEach(function(a){a.classList.toggle('active',a.getAttribute('href')==='#'+e.target.id);});
          }
        });
      },{rootMargin:'-72px 0px -68% 0px'});
      sections.forEach(function(h){io.observe(h);});
      page.querySelectorAll('table').forEach(function(t){
        const n=t.tBodies.length?t.tBodies[0].rows.length:0;
        if(n<12) return;
        let w=t.parentElement;
        if(!w.classList.contains('table-scroll')){
          w=document.createElement('div'); w.className='table-scroll';
          t.parentElement.insertBefore(w,t); w.appendChild(t);
        }
        w.classList.add('tall');
      });
    })();
    </script>
    """;

    private static string Page(string title, string body, string stamp)
        => $"""
        <!DOCTYPE html><html lang="zh-CN"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Esc(title)}</title><style>{Css}</style></head>
        <body><div class="page">{body}
        <div class="footer">由 {ReportBrand.FooterLine}（v{ReportBrand.Version}）于 {Esc(stamp)} 生成<br>
        结果为实测快照，网络与服务波动会影响复测结果；人数折算基于假设，实际受忙时活跃比例与业务分布影响。</div>
        </div>{RefineScript}</body></html>
        """;

    private static IReadOnlyList<ScenarioCapacity> ScenariosOf(ServiceAssessment a)
        => a.Scenarios ?? Array.Empty<ScenarioCapacity>();

    /// <summary>单个输入档的逐档明细表。</summary>
    private static string LadderTable(IReadOnlyList<AssessmentLevelSnapshot> snapshots)
    {
        var rows = snapshots.Select(s => new[]
        {
            $"<td class=\"num\"><b>{Num0(s.Concurrency)}</b>{(s.IsSelected ? " · 选用" : "")}</td>",
            $"<td class=\"num\">{Num0(s.Planned)} / {Num0(s.Success)}</td>",
            $"<td class=\"num\">{Pct(s.SuccessRate, 1)}</td>",
            $"<td class=\"num\">{Num0(s.Throttled)}</td>",
            $"<td class=\"num\">{Num(s.TtftP95)} ms</td>",
            $"<td class=\"num\">{Pct(s.GoodRate, 1)}</td>",
            $"<td class=\"num\">{Num(s.TpsP50)} tok/s</td>",
            $"<td class=\"num\">{Num(s.OutputLenP50)} / {Num(s.OutputLenP90)} / {Num(s.OutputLenP99)}</td>",
            $"<td class=\"num\">{SignedPct(s.TpsChangePct)}</td>",
            $"<td class=\"num\">{Num(s.AvgInflight)}</td>",
            $"<td>{Esc(s.Health)}</td>",
            $"<td>{Esc(s.Verdict)}{(string.IsNullOrWhiteSpace(s.ErrorSummary) ? "" : "；" + Esc(s.ErrorSummary))}</td>",
        });
        return Table(
            new[]
            {
                "~并发", "~请求 / 成功", "~成功率", "~429", "~TTFT P95", "~TTFT≤SLO 占比",
                "~单流 TPS P50", "~输出长度 P50 / P90 / P99", "~单流速度变化", "~平均在途", "判定", "说明",
            }, rows, "ladder-table");
    }

    /// <summary>分输入档爬坡：每个输入档的最后健康档、首错、持续失败与场景对应关系。</summary>
    private static string BucketSection(ServiceAssessment a, IReadOnlyList<ScenarioCapacity> scenarios)
    {
        if (a.Buckets.Count == 0) return "";
        var sb = new StringBuilder("<div class=\"section\"><h2>二、分输入档爬坡结果</h2>");
        var rows = a.Buckets.Select(b => new[]
        {
            $"<td><b>{Esc(b.Name)}</b><br><span class=\"tag-muted\">约 {Num0(b.InputTokens)} 输入" +
            (b.Levels.Count > 0
                ? $" · 已测 {string.Join(" / ", b.Levels.OrderBy(l => l.Concurrency).Select(l => Num0(l.Concurrency)))} 路（{b.Levels.Count} 档）"
                : " · 无档位") +
            "</span></td>",
            $"<td class=\"num\">{Num0(b.LastHealthy?.Concurrency)} 路</td>",
            $"<td class=\"num\">{Num0(b.SafeConcurrency)} 路</td>",
            $"<td class=\"num\">{Num0(b.SafeRpm)} 次/分</td>",
            $"<td class=\"num\">{Num0(b.SafeTpm)} tok/分</td>",
            $"<td>{Esc(b.FirstFailure is null ? "未触发" : $"{b.FirstFailure.Concurrency} 路")}</td>",
            $"<td>{Esc(b.SustainedFailure is null ? "未触发" : $"{b.SustainedFailure.Concurrency} 路")}</td>",
            $"<td>{Esc(string.IsNullOrWhiteSpace(b.StopReason) ? "—" : b.StopReason)}</td>",
        });
        sb.Append(Table(
            new[] { "输入档", "~最后健康并发", "~安全并发", "~安全 RPM", "~安全 TPM", "首个失败", "持续失败", "停止原因" },
            rows, "scene-table"));
        sb.Append("<p class=\"note-line\">最后健康并发 = 未出现 429/错误且成功率 ≥99% 的最高档；安全并发 = 最后健康档 × 0.7；" +
                  "首错档只用于定位边界，持续失败档用于判断实际不可用点。</p>");

        if (scenarios.Count > 0)
        {
            var mappingRows = scenarios.Select(s =>
            {
                var bucket = a.Buckets
                    .OrderBy(b => Math.Abs(Math.Log(Math.Max(1, s.Scenario.InputTokens) / (double)Math.Max(1, b.InputTokens))))
                    .FirstOrDefault();
                var ratio = bucket is null ? 0 : s.Scenario.InputTokens / (double)Math.Max(1, bucket.InputTokens);
                var matched = bucket is not null && ratio is >= 0.5 and <= 2.0;
                return new[]
                {
                    $"<td><b>{Esc(ScenarioName(s))}</b></td>",
                    $"<td class=\"num\">{Num0(s.Scenario.InputTokens)}</td>",
                    $"<td>{Esc(bucket?.Name ?? "—")}</td>",
                    $"<td>{(matched ? "同量级，已采用" : "<span class=\"tag-muted\">未验证</span>")}</td>",
                    $"<td class=\"num\"><strong>{Cust(s.MaxRegisteredUsers)}</strong></td>",
                    $"<td>{Esc(s.Bottleneck)}{(string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : $"<br><span class=\"tag-muted\">{Esc(s.BottleneckSource)}</span>")}</td>",
                };
            });
            sb.Append("<h3>场景与测试输入档对应关系</h3>");
            sb.Append(Table(
                new[] { "场景", "~场景输入", "对应输入档", "是否采用", "可服务注册人数", "瓶颈" },
                mappingRows, "scene-table"));
            sb.Append("<p class=\"note-line\">只有场景输入与输入档规模在 0.5–2 倍范围内才采用该输入档的 prefill/吞吐上限；" +
                      "否则标为“未验证”，不会拿 32K 测试硬套 1K 场景。</p>");
        }
        sb.Append("</div>");
        return sb.ToString();
    }

    /// <summary>报告开头的“评估口径”：把测试负载、场景假设、使用强度和主场景分开写清楚。</summary>
    private static string ScopeSection(ServiceAssessment a, IReadOnlyList<ScenarioCapacity> scenarios)
    {
        var sb = new StringBuilder("<div class=\"section\"><h2>四、评估口径</h2>");
        sb.Append("<div class=\"cards\">")
            .Append(Card("测试负载", string.IsNullOrWhiteSpace(a.TestLoadName) ? "未记录" : a.TestLoadName, "",
                $"约 {Num0(a.TestInputTokens)} 输入 / {Num0(a.TestMaxTokens)} 输出上限；只用于测量服务能力"))
            .Append(Card("缓存口径", ShortCacheMode(a.CacheMode), "",
                a.CacheHitRate > 0 ? $"按命中率 {Pct(a.CacheHitRate * 100, 0)} 折算" : "本次实测缓存条件"))
            .Append(Card("使用强度", "自动三档", "",
                "轻量 0.6× / 日常 1.0× / 重度 2.0×；不需要手动选择"))
            .Append(Card("自动推演", $"{scenarios.Count} 场景 × 3 强度", "",
                "另给 100 / 500 / 1000 / 2000 人的达标表；不再要求选报告主场景"))
            .Append("</div>");

        if (scenarios.Count > 0)
        {
            var rows = scenarios.Select(s =>
            {
                var effectiveRpm = s.Scenario.ActiveUserRpm * a.UsageIntensityFactor;
                return new[]
                {
                    $"<td><b>{Esc(ScenarioName(s))}</b></td>",
                    $"<td class=\"num\">{Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)}</td>",
                    $"<td class=\"num\">{Num(s.Scenario.AvgRequestSeconds)} s</td>",
                    $"<td class=\"num\">{Num(s.Scenario.ActiveUserRpm)}</td>",
                    $"<td class=\"num\">{Num(effectiveRpm)}</td>",
                    $"<td class=\"num\">{Num0(effectiveRpm * 8 * 60)}</td>",
                    $"<td class=\"num\">{Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)}</td>",
                    $"<td class=\"num\">{Num0(a.TestInputTokens)}</td>",
                    $"<td>{(s.PrefillMatched ? "匹配" : "<span class=\"tag-muted\">未匹配</span>")}</td>",
                };
            });
            sb.Append("<h3>场景假设与 prefill 匹配</h3>");
            sb.Append(Table(
                new[] { "场景", "~场景输入 / 输出", "~请求时长", "~基准 RPM", "~强度后 RPM", "~≈活跃请求/日", "~α / β", "~测试负载输入", "prefill" },
                rows, "scene-table"));
            sb.Append("<p class=\"note-line\">场景是业务假设，不是逐场景实测。测试负载只决定本次实测能力；" +
                      "prefill 仅在场景输入与测试负载输入接近时参与折算，未匹配场景只用 RPM、TPM、并发、decode 四项。" +
                      " 使用强度自动跑三档：轻量 0.6× / 日常 1.0× / 重度 2.0×；" +
                      "“≈活跃请求/日”按 8 小时工作制折算。</p>");
        }

        sb.Append("<h3>怎么折算</h3>");
        sb.Append("<ul class=\"findings\">" +
                  "<li><b>每注册用户 RPM</b> = 活跃人均 RPM × 使用强度倍率（轻量 0.6× / 日常 1.0× / 重度 2.0×）× α × β。</li>" +
                  "<li><b>每注册用户 TPM / 并发</b> 由该 RPM 和单请求输入/输出、请求时长推导。</li>" +
                  "<li><b>可服务人数</b> = RPM、TPM、并发、prefill、decode 五项上限取最小；瓶颈列会标出来源。</li>" +
                  "<li><b>报告不再要求选主场景</b>：自动取日常强度下可服务人数最少的场景作为“最紧场景”。</li>" +
                  "</ul>");
        sb.Append("</div>");
        return sb.ToString();
    }

    private static IReadOnlyList<AssessmentMetric> MetricsOf(ServiceAssessment a)
        => a.Metrics ?? Array.Empty<AssessmentMetric>();

    /// <summary>优先采用评估结果里自带的指标解释，缺失时退回报告内置说明。</summary>
    private static (string High, string Low) Explain(ServiceAssessment a, string[] names, string high, string low)
    {
        var wanted = names.Select(Clean).Where(n => n.Length > 0).ToArray();
        var metric = MetricsOf(a).FirstOrDefault(m =>
        {
            var name = Clean(m.Name);
            return name.Length > 0 && wanted.Any(w => name.Contains(w, StringComparison.Ordinal));
        });
        return (string.IsNullOrWhiteSpace(metric?.HighMeans) ? high : metric!.HighMeans,
                string.IsNullOrWhiteSpace(metric?.LowMeans) ? low : metric!.LowMeans);
    }

    private static string ScenarioName(ScenarioCapacity s)
        => string.IsNullOrWhiteSpace(s.Scenario.Name) ? s.Scenario.Key : s.Scenario.Name;

    private static string ScenarioNote(ScenarioCapacity s)
        => string.IsNullOrWhiteSpace(s.Bottleneck) ? "—" : s.Bottleneck;

    /// <summary>根据实测输入/输出流量占比，给出 prefill 与 decode 谁先紧的方向性说明。</summary>
    private static string BottleneckReading(ServiceAssessment a)
    {
        var inputTps = a.MeasuredInputTps;
        var outputTps = a.MeasuredOutputTps;
        var sb = new StringBuilder();

        if (inputTps is double iv && outputTps is double ov && iv + ov > 0)
        {
            var inputShare = iv / (iv + ov);
            if (inputShare >= 0.5)
            {
                sb.Append($"实测输入 {Num(iv)} tok/s，占本次 token 流量的 {Pct(inputShare * 100, 1)}；" +
                          "输入侧消化了更多 token，输入较长的场景里 prefill 通常更早逼近容量上限，表现为首 Token 变慢、排队上升。");
            }
            else
            {
                sb.Append($"实测输出 {Num(ov)} tok/s，占本次 token 流量的 {Pct((1 - inputShare) * 100, 1)}；" +
                          "输出侧消化了更多 token，长输出场景里 decode 通常更早逼近容量上限，表现为单流生成速率下降或请求长时间占用。");
            }
        }
        else
        {
            sb.Append("本次输入 / 输出 tok/s 至少缺一项，无法从流量占比直接判断 prefill 与 decode 谁先紧；" +
                      "请结合场景瓶颈列与实测 TPM 一起观察。");
        }

        if (a.AvgInflight is double inflight && a.SafeConcurrency > 0 && inflight >= a.SafeConcurrency * 0.9)
            sb.Append($" 平均在途 {Num(inflight)} 路，已接近安全并发 {Num0(a.SafeConcurrency)} 路，" +
                      "此时并发更可能是先触顶的约束，排队会直接抬高首 Token 与请求时长。");
        else if (a.AvgInflight is double inflight2)
            sb.Append($" 平均在途 {Num(inflight2)} 路，低于安全并发 {Num0(a.SafeConcurrency)} 路，" +
                      "并发尚未吃满，先紧的约束更可能来自 token 流量或配额。");

        if (!string.IsNullOrWhiteSpace(a.PrimaryBottleneck))
            sb.Append($" 本次评估给出的首要瓶颈：{a.PrimaryBottleneck}。");

        sb.Append(" 以上为方向性解读，用于判断容量先被哪一侧消耗，不代表固定结论。");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ HTML

    public static string Html(ServiceAssessment a)
    {
        ArgumentNullException.ThrowIfNull(a);

        var stamp = a.At.ToString("yyyy-MM-dd HH:mm:ss");
        var scenarios = ScenariosOf(a);
        var metrics = MetricsOf(a);

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>模型服务能力评估报告</h1>
        <div class="sub"><b>{Esc(a.Model)}</b> · {Esc(a.Endpoint)}</div>
        <div class="meta">
        <span>协议 {Esc(a.Protocol)}</span>
        <span>采集时间 {Esc(stamp)}</span>
        <span>{Math.Max(0, a.LevelCount)} 个测试档位</span>
        <span>{a.Buckets.Count} 个测试输入档</span>
        </div></div>
        """;

        // 一页结论
        var headline = string.IsNullOrWhiteSpace(a.Headline) ? "本次评估未提供结论摘要。" : a.Headline;
        var bottleneck = string.IsNullOrWhiteSpace(a.PrimaryBottleneck) ? "—" : a.PrimaryBottleneck;

        var conclusion = new StringBuilder("<div class=\"section\"><h2>一、一页结论</h2>");
        conclusion.Append($"<div class=\"summary\"><div class=\"headline\">{Esc(headline)}</div>")
            .Append($"<p><b>首要瓶颈：</b>{Esc(bottleneck)}</p></div>");
        conclusion.Append("<div class=\"cards\">")
            .Append(Card("目标人数", a.TargetUsers > 0 ? Num0(a.TargetUsers) : "自动", a.TargetUsers > 0 ? "人" : "",
                a.TargetUsers > 0 ? "按该目标做缺口分析" : "按 100 / 500 / 1000 / 2000 人生成达标表"))
            .Append(Card("实测安全并发", Num0(a.SafeConcurrency), "路",
                $"{(string.IsNullOrWhiteSpace(a.TestLoadName) ? "主输入档" : a.TestLoadName)}：实测健康档 {Num(a.HealthyConcurrency)} 路 × 安全系数 0.7"))
            .Append(Card("缓存口径", ShortCacheMode(a.CacheMode), "",
                a.CacheHitRate > 0
                    ? a.PrefillLimit is null
                        ? $"按命中率 {Pct(a.CacheHitRate * 100, 0)} 设置，但本次 prefill 未匹配，未折算"
                        : $"按命中率 {Pct(a.CacheHitRate * 100, 0)} 折算，有效 prefill ×{Num(a.CachePrefillMultiplier)}"
                    : a.CacheMode.Contains("内置", StringComparison.Ordinal)
                        ? "按各场景内置命中率折算 prefill"
                        : "关闭缓存或实测热缓存"))
            .Append(Card("实测缓存命中", a.MeasuredCacheHitRate is double mh ? Pct(mh, 1) : "未返回", "",
                a.MeasuredCacheHitRate is null ? "本次响应未携带 cached tokens 字段" : "来自供应商 usage 的缓存命中统计"))
            .Append("</div>");
        conclusion.Append($"<p class=\"note-line\"><b>安全并发怎么来的：</b>{Esc(a.SafeConcurrencyBasis)}" +
                          $" 实测安全并发 {Num0(a.SafeConcurrency)} 路；" +
                          "逐档成功率、限流、时延与单流速度见第三节的阶梯实测表。</p>");

        if (scenarios.Count > 0)
        {
            conclusion.Append("<h3>各场景可服务人数</h3><div class=\"cards cards-4\">");
            foreach (var s in scenarios)
            {
                var detail = $"每注册用户 {Num0(s.RequiredTpmPerRegistered)} TPM · {Num(s.RequiredRpmPerRegistered)} RPM" +
                             (string.IsNullOrWhiteSpace(s.Bottleneck) ? "" : $" · 瓶颈：{s.Bottleneck}" +
                                 (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : $"（{s.BottleneckSource}）")) +
                             (s.TargetUsers > 0 ? $" · 目标 {Num0(s.TargetUsers)} 人需 {Num0(s.TargetRpm)} RPM / {Num(s.TargetConcurrency)} 路" : "");
                var verified = s.MaxRegisteredUsers > 0;
                conclusion.Append(Card(ScenarioName(s),
                    verified ? $"{Cust(s.MaxRegisteredUsers)} / {Cust(s.MaxActiveUsers)}" : "未验证",
                    verified ? "注册 / 活跃" : "",
                    verified ? detail : "场景输入与已测输入档不是同一量级，需补测对应输入档"));
            }
            conclusion.Append("</div>");
            conclusion.Append($"<p class=\"note-line\">人数按“注册用户”为主口径，括号内为忙时活跃人数；目标 {Num0(a.TargetUsers)} 人，使用强度「{Esc(a.UsageIntensity)}」（×{a.UsageIntensityFactor:0.0}）。α / β 为场景假设，实际受业务分布影响；结论不是承诺值。</p>");
        }
        else
        {
            conclusion.Append("<p class=\"note-line\">本次评估未提供人员场景画像，因此不展示可服务人数。</p>");
        }
        conclusion.Append("</div>");

        // 服务容量与场景
        var sceneSection = new StringBuilder("<div class=\"section\"><h2>五、按场景折算的可服务人数</h2>");
        if (scenarios.Count > 0)
        {
            var sceneRows = scenarios.Select(s => new[]
            {
                $"<td><b>{Esc(ScenarioName(s))}</b>" +
                (string.IsNullOrWhiteSpace(s.Scenario.Key) ? "" : $"<br><span class=\"tag-muted\">{Esc(s.Scenario.Key)}</span>") +
                "</td>",
                $"<td class=\"num\">{Num(s.Scenario.ActiveUserRpm)} / {Num(s.Scenario.ActiveUserRpm * a.UsageIntensityFactor)}</td>",
                $"<td class=\"num\">{Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)}</td>",
                $"<td class=\"num\">{Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)}</td>",
                $"<td class=\"num\">{Num(s.Scenario.AvgRequestSeconds)} s</td>",
                $"<td class=\"num\">{Num0(s.RequiredTpmPerRegistered)}</td>",
                $"<td class=\"num\">{Num(s.RequiredConcurrencyPerRegistered)}</td>",
                $"<td class=\"num\"><strong>{Cust(s.MaxRegisteredUsers)}</strong></td>",
                $"<td class=\"num\">{Cust(s.MaxActiveUsers)}</td>",
                $"<td class=\"num\">{Num(s.TargetConcurrency)}</td>",
                $"<td>{Esc(s.Bottleneck)}{(string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : $"<br><span class=\"tag-muted\">{Esc(s.BottleneckSource)}</span>")}{(s.PrefillMatched ? "" : "<br><span class=\"tag-muted\">prefill 未匹配</span>")}</td>",
            });

            sceneSection.Append(Table(
                new[]
                {
                    "场景", "~活跃 RPM（基准 / 强度后）", "~α / β", "~输入 / 输出 token", "~请求时长",
                    "~每注册用户 TPM", "~每注册用户并发", "可服务注册人数", "~忙时活跃人数", "瓶颈",
                },
                sceneRows, "scene-table"));
            sceneSection.Append($"<p class=\"note-line\">按场景折算（非逐场景实测）：注册用户人均需求 = 活跃人均 RPM × 全局使用强度（×{a.UsageIntensityFactor:0.0}）× 忙时活跃比例 α × 峰值系数 β；五项上限（RPM、TPM、并发、prefill、decode）取最小得到可服务注册人数。" +
                                " 瓶颈标注了是合同配额还是实测服务能力；目标人数达标表另列。</p>");

            if (a.ScenarioBands.Count > 0)
            {
                var matrixRows = scenarios.Select(s =>
                {
                    var cells = a.ScenarioBands.Select(b =>
                    {
                        var cell = b.Capacities.FirstOrDefault(c => c.Scenario.Key == s.Scenario.Key);
                        return $"<td class=\"num\">{Cust(cell?.MaxRegisteredUsers ?? 0)}</td>";
                    }).ToList();
                    var row = new List<string>
                    {
                        $"<td><b>{Esc(ScenarioName(s))}</b><br><span class=\"tag-muted\">{Esc(s.Scenario.Key)}</span></td>",
                    };
                    row.AddRange(cells);
                    row.Add($"<td>{Esc(s.Bottleneck)}<br><span class=\"tag-muted\">{Esc(s.BottleneckSource)}</span></td>");
                    return row.ToArray();
                });
                var bandHeaders = a.ScenarioBands.Select(b => $"~{b.Label}").ToList();
                bandHeaders.Add("日常瓶颈");
                sceneSection.Append("<h3>可服务注册人数矩阵</h3>");
                sceneSection.Append(Table(
                    new[] { "场景" }.Concat(bandHeaders).ToArray(),
                    matrixRows, "scene-table"));
                sceneSection.Append("<p class=\"note-line\">自动推演：每个场景 × 轻量 / 日常 / 重度三档，取 RPM、TPM、并发、prefill、decode 五项上限的最小值。数值为可服务注册人数，忙时活跃人数 = 注册人数 × α。</p>");
            }

            var targetRows = scenarios.Select(s =>
            {
                var cells = a.TargetBands.Select(t =>
                {
                    var enough = s.MaxRegisteredUsers >= t * 0.95;
                    var gap = s.MaxRegisteredUsers > 0 ? t / s.MaxRegisteredUsers : 0;
                    return enough
                        ? "<td class=\"num\">满足</td>"
                        : $"<td class=\"num\"><span class=\"tag-muted\">不足 {RatioText(gap)}</span></td>";
                }).ToList();
                var row = new List<string> { $"<td><b>{Esc(ScenarioName(s))}</b></td>" };
                row.AddRange(cells);
                row.Add($"<td>{Esc(s.Bottleneck)}</td>");
                return row.ToArray();
            });
            var targetHeaders = a.TargetBands.Select(t => $"~{t:N0} 人").ToList();
            targetHeaders.Add("日常瓶颈");
            sceneSection.Append("<h3>目标人数达标表（日常强度）</h3>");
            sceneSection.Append(Table(
                new[] { "场景" }.Concat(targetHeaders).ToArray(),
                targetRows, "scene-table"));
            sceneSection.Append("<p class=\"note-line\">“不足 2.1×”表示当前容量约为目标的 1/2.1，需要把瓶颈提升约 2.1 倍；目标人数只用于达标判断，不参与容量本身。</p>");

            if (a.CacheHitRate > 0 && a.CacheScenarios is { Count: > 0 })
            {
                var cacheRows = scenarios.Select(s =>
                {
                    var adjusted = a.CacheScenarios.FirstOrDefault(c => c.Scenario.Key == s.Scenario.Key);
                    var before = s.MaxRegisteredUsers;
                    var after = adjusted?.MaxRegisteredUsers ?? 0;
                    var lift = before > 0 ? after / before : 0;
                    return new[]
                    {
                        $"<td><b>{Esc(ScenarioName(s))}</b></td>",
                        $"<td class=\"num\">{Cust(before)}</td>",
                        $"<td class=\"num\"><strong>{Cust(after)}</strong></td>",
                        $"<td class=\"num\">{RatioText(lift)}</td>",
                    };
                });
                sceneSection.Append("<h3>缓存命中率折算</h3>");
                sceneSection.Append(Table(
                    new[] { "场景", "~冷缓存注册人数", "~按命中率注册人数", "~提升" },
                    cacheRows, "scene-table"));
                sceneSection.Append($"<p class=\"note-line\">按生产命中率 {Pct(a.CacheHitRate * 100, 0)} 折算；" +
                                    $"有效 prefill 需求 = 冷缓存需求 × ((1 - 命中率) + 命中率 × {a.CacheReadCost:0.0})。" +
                                    " 这里只折算 prefill；如果瓶颈是并发、decode 或 RPM，人数不会因为缓存而提升。" +
                                    " 缓存读仍可能计入 TPM/账单，实际容量以供应商计费口径为准。</p>");
            }
        }
        else
        {
            sceneSection.Append("<p class=\"note-line\">本次评估未提供人员场景画像，暂无场景容量折算。</p>");
        }
        sceneSection.Append("</div>");

        // 用户体验
        var ttftP50 = Explain(a, new[] { "TTFT P50", "TTFT", "首TokenP50" },
            "首 Token 更慢：排队或 prefill 更久，交互体感变差，长上下文和高并发时更明显。",
            "首 Token 更快；但过低也可能来自极短输入或缓存命中，需结合输入规模解读。");
        var ttftP95 = Explain(a, new[] { "TTFT P95", "首TokenP95" },
            "长尾等待明显：少量用户会明显感到卡顿，常见于排队、重试或突发流量。",
            "长尾更收敛：整体体验更稳定，少数慢请求的影响更小。");
        var tpotP50 = Explain(a, new[] { "TPOT P50", "TPOT", "每Token间隔" },
            "每个输出 token 间隔更长：长回答整体更慢，通常是解码受限或并发抢占。",
            "解码更快：长输出更流畅，同样的输出量耗时更短。");
        var tpsP50 = Explain(a, new[] { "单流TPS P50", "TPS P50", "单流吞吐", "SingleStreamTpsP50" },
            "单路生成更快：单用户长文输出体验更好。",
            "单路生成更慢：长文输出耗时增加，解码能力受限或资源被并发分流。");
        var tpsP95 = Explain(a, new[] { "单流TPS P95", "TPS P95", "SingleStreamTpsP95" },
            "部分请求生成偏快，但长尾里仍可能有慢请求，需结合 P95 与 P50 的差距看抖动。",
            "生成速率的长尾偏低：少量请求明显变慢，通常是排队或降级导致。");
        var errRate = Explain(a, new[] { "错误率", "ErrorRate" },
            "可用性下降：需排查网关、上游服务或容量是否触顶。",
            "请求更稳定：失败请求占比更低，重试与用户感知的失败更少。");
        var throttled = Explain(a, new[] { "429", "限流", "Throttled" },
            "触发限流的次数变多：请求速率或并发超过了允许范围，客户端需要退避重试。",
            "限流更少：请求节奏在允许范围内，说明当前负载未频繁触达配额。");
        var uxRows = new[]
        {
            new[]
            {
                "<td><b>TTFT P50</b><br><span class=\"tag-muted\">首 Token 中位时延</span></td>",
                $"<td class=\"num\">{Num(a.TtftP50)} ms</td>",
                $"<td>{Esc(ttftP50.High)}</td>",
                $"<td>{Esc(ttftP50.Low)}</td>",
            },
            new[]
            {
                "<td><b>TTFT P90</b><br><span class=\"tag-muted\">首 Token 生产常用尾延迟</span></td>",
                $"<td class=\"num\">{Num(a.TtftP90)} ms</td>",
                $"<td>{Esc(ttftP95.High)}</td>",
                $"<td>{Esc(ttftP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>TTFT P95</b><br><span class=\"tag-muted\">首 Token 长尾时延</span></td>",
                $"<td class=\"num\">{Num(a.TtftP95)} ms</td>",
                $"<td>{Esc(ttftP95.High)}</td>",
                $"<td>{Esc(ttftP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>TPOT P50</b><br><span class=\"tag-muted\">每输出 token 间隔</span></td>",
                $"<td class=\"num\">{Num(a.TpotP50)} ms</td>",
                $"<td>{Esc(tpotP50.High)}</td>",
                $"<td>{Esc(tpotP50.Low)}</td>",
            },
            new[]
            {
                $"<td><b>单流 TPS P50</b><br><span class=\"tag-muted\">在 {Num(a.MeasuredConcurrency)} 路并发下测得的单请求生成速率</span></td>",
                $"<td class=\"num\">{Num(a.SingleStreamTpsP50)} tok/s</td>",
                $"<td>{Esc(tpsP50.High)}</td>",
                $"<td>{Esc(tpsP50.Low)}</td>",
            },
            new[]
            {
                $"<td><b>单流 TPS P95</b><br><span class=\"tag-muted\">在 {Num(a.MeasuredConcurrency)} 路并发下的单请求生成速率长尾</span></td>",
                $"<td class=\"num\">{Num(a.SingleStreamTpsP95)} tok/s</td>",
                $"<td>{Esc(tpsP95.High)}</td>",
                $"<td>{Esc(tpsP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>错误率</b><br><span class=\"tag-muted\">失败请求占比</span></td>",
                $"<td class=\"num\">{Pct(a.ErrorRate)}</td>",
                $"<td>{Esc(errRate.High)}</td>",
                $"<td>{Esc(errRate.Low)}</td>",
            },
            new[]
            {
                "<td><b>429 限流</b><br><span class=\"tag-muted\">被拒绝的请求次数</span></td>",
                $"<td class=\"num\">{Num0(a.Throttled)} 次</td>",
                $"<td>{Esc(throttled.High)}</td>",
                $"<td>{Esc(throttled.Low)}</td>",
            },
        };

        var uxSection = new StringBuilder("<div class=\"section\"><h2>六、用户体验</h2>");
        uxSection.Append("<p class=\"note-line\">数值为本次采集的快照，高 / 低的含义用于辅助解读方向，不代表通过或不通过的判断。</p>");
        uxSection.Append(Table(new[] { "指标", "~数值", "高了意味着", "低了意味着" }, uxRows));

        var strict = a.Strict;
        if (strict is not null)
        {
            var strictRows = new[]
            {
                new[] { "<td>Time to Second Token</td>", $"<td class=\"num\">{Num(strict.TtstP50)} ms</td>", $"<td class=\"num\">{Num(strict.TtstP90)} ms</td>", $"<td class=\"num\">{Num(strict.TtstP99)} ms</td>", "<td>首 token 到第二 token 的间隔</td>" },
                new[] { "<td>Time to First Output Token</td>", $"<td class=\"num\">{Num(strict.TtfaP50)} ms</td>", $"<td class=\"num\">{Num(strict.TtfaP90)} ms</td>", $"<td class=\"num\">{Num(strict.TtfaP99)} ms</td>", "<td>首个可见正文 token；与 TTFT 分开</td>" },
                new[] { "<td>Request Latency</td>", $"<td class=\"num\">{Num(strict.LatencyP50)} ms</td>", $"<td class=\"num\">{Num(strict.LatencyP90)} ms</td>", $"<td class=\"num\">{Num(strict.LatencyP99)} ms</td>", "<td>端到端请求耗时（含失败请求）</td>" },
                new[] { "<td>Decode Duration</td>", $"<td class=\"num\">{Num(strict.DecodeDurationP50)} ms</td>", $"<td class=\"num\">{Num(strict.DecodeDurationP90)} ms</td>", $"<td class=\"num\">{Num(strict.DecodeDurationP99)} ms</td>", "<td>总耗时减 TTFT；成功请求</td>" },
                new[] { "<td>Full Decode Duration</td>", $"<td class=\"num\">{Num(strict.FullDecodeDurationP50)} ms</td>", $"<td class=\"num\">{Num(strict.FullDecodeDurationP90)} ms</td>", $"<td class=\"num\">{Num(strict.FullDecodeDurationP99)} ms</td>", "<td>总耗时减首个可见输出 token；成功请求</td>" },
                new[] { "<td>Inter Token Latency</td>", $"<td class=\"num\">{Num(strict.ItlP50)} ms</td>", $"<td class=\"num\">{Num(strict.ItlP90)} ms</td>", $"<td class=\"num\">{Num(strict.ItlP99)} ms</td>", "<td>单请求 token 间隔</td>" },
                new[] { "<td>E2E 单用户输出吞吐</td>", $"<td class=\"num\">{Num(strict.E2eTpsP50)} tok/s</td>", $"<td class=\"num\">{Num(strict.E2eTpsP90)} tok/s</td>", $"<td class=\"num\">{Num(strict.E2eTpsP99)} tok/s</td>", "<td>输出 token ÷ 总请求耗时</td>" },
                new[] { "<td>Full-Response 单用户吞吐</td>", $"<td class=\"num\">{Num(strict.FullResponseTpsP50)} tok/s</td>", $"<td class=\"num\">{Num(strict.FullResponseTpsP90)} tok/s</td>", $"<td class=\"num\">{Num(strict.FullResponseTpsP99)} tok/s</td>", "<td>输出 token ÷（总耗时 - 首个可见输出 token）</td>" },
                new[] { "<td>Error-adjusted Request Latency</td>", $"<td class=\"num\">{Num(strict.SuccessLatencyP50)} ms</td>", $"<td class=\"num\">{Num(strict.SuccessLatencyP90)} ms</td>", $"<td class=\"num\">{Num(strict.SuccessLatencyP99)} ms</td>", "<td>只统计成功请求；与原始值对比</td>" },
            };
            var selectedSnapshot = a.LevelSnapshots.FirstOrDefault(s => s.IsSelected);
            if (selectedSnapshot is not null)
            {
                var errorRate = selectedSnapshot.Planned > 0
                    ? 100.0 * (selectedSnapshot.Planned - selectedSnapshot.Success) / selectedSnapshot.Planned
                    : 0;
                uxSection.Append($"<p class=\"note-line\">选用档：请求 {Num0(selectedSnapshot.Planned)}，成功 {Num0(selectedSnapshot.Success)}，" +
                                 $"失败 {Num0(selectedSnapshot.Planned - selectedSnapshot.Success)}，错误率 {Pct(errorRate, 2)}。</p>");
            }
            uxSection.Append("<h3>严格分位指标（NVIDIA GenAI-Perf / AIPerf 兼容口径）</h3>");
            uxSection.Append(Table(new[] { "指标", "~P50", "~P90", "~P99", "说明" }, strictRows, "scene-table"));
            uxSection.Append("<p class=\"note-line\">Request Latency min / max / std：" +
                             $"{Num(strict.LatencyMin)} / {Num(strict.LatencyMax)} / {Num(strict.LatencyStd)} ms；" +
                             $"TTFT min / max / std：{Num(strict.TtftMin)} / {Num(strict.TtftMax)} / {Num(strict.TtftStd)} ms；" +
                             $"输出长度 P50/P90/P99/Max/std：{Num0(a.OutputLenP50)} / {Num0(a.OutputLenP90)} / {Num0(a.OutputLenP99)} / {Num0(a.OutputLenMax)} / {Num(strict.OutputLenStd)} token。" +
                             " Error-adjusted 只统计成功请求；原始 Request Latency 含失败请求，两者差距大时说明失败请求返回很快、把原始分位数拉低了。</p>");
        }

        uxSection.Append("</div>");

        var ladderSection = new StringBuilder(
            "<div class=\"section\"><h2>三、阶梯实测与安全并发口径</h2>");
        var ladderBuckets = a.Buckets.Where(b => b.Snapshots.Count > 0).ToList();
        if (ladderBuckets.Count > 0)
        {
            var primaryBucket = ladderBuckets.FirstOrDefault(b => b.Name == a.TestLoadName)
                                ?? ladderBuckets.FirstOrDefault(b => b.Key == "32k")
                                ?? ladderBuckets[0];
            ladderSection.Append("<p class=\"note-line\">每个已选输入档独立从 1 路爬坡；点击输入档展开该档的完整阶梯。</p>");
            foreach (var bucket in ladderBuckets)
            {
                var levelsText = string.Join(" / ", bucket.Levels
                    .OrderBy(l => l.Concurrency)
                    .Select(l => Num0(l.Concurrency)));
                var open = ReferenceEquals(bucket, primaryBucket) || bucket.Key == primaryBucket.Key ? " open" : "";
                ladderSection.Append($"<details class=\"fold ladder-fold\"{open}>")
                    .Append("<summary><b>").Append(Esc(bucket.Name)).Append("</b>")
                    .Append("<span class=\"fold-sub\">")
                    .Append($"约 {Num0(bucket.InputTokens)} 输入 · 已测 {levelsText} 路（{bucket.Levels.Count} 档）")
                    .Append($" · 健康档 {Num0(bucket.LastHealthy?.Concurrency)} 路 · 安全并发 {Num0(bucket.SafeConcurrency)} 路")
                    .Append("</span></summary>");
                ladderSection.Append(LadderTable(bucket.Snapshots));
                ladderSection.Append("</details>");
            }
            ladderSection.Append("<p class=\"note-line\">" +
                "安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；配额探测建议值仅作参考，不直接压容量。" +
                " “单流速度变化”以该输入档最低的可用样本档位为基准，用于观察加压后是否出现性能衰减；没有限流不代表没有衰减，需结合该列与 TTFT 一起看。" +
                " SLO：TTFT ≤ 2,000 ms；达标率 = TTFT≤SLO 的成功请求 ÷ 成功请求；严重超 SLO = 达标率 <50%，超 SLO = 达标率 <95%。" +
                " 安全并发是规划余量，不是接口的硬性上限。</p>");
        }
        else if (a.LevelSnapshots.Count > 0)
        {
            ladderSection.Append(LadderTable(a.LevelSnapshots));
            ladderSection.Append("<p class=\"note-line\">安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；安全并发是规划余量，不是接口的硬性上限。</p>");
        }
        else
        {
            ladderSection.Append("<p class=\"note-line\">本次没有可展示的阶梯档位明细。</p>");
        }
        ladderSection.Append("</div>");


        // 资源与瓶颈
        var resource = new StringBuilder("<div class=\"section\"><h2>七、资源与瓶颈</h2>");
        resource.Append("<div class=\"cards\">")
            .Append(Card("实测输入 tok/s", Num(a.MeasuredInputTps), "tok/s", "平均口径：输入 token ÷ 总请求耗时"))
            .Append(Card("实测输出 tok/s", Num(a.MeasuredOutputTps), "tok/s", "平均口径：输出 token ÷ 总请求耗时"))
            .Append(Card("实测输入能力", Num0(a.PrefillCapacityTps), "tok/s", "本次压测实测输入吞吐"))
            .Append(Card("实测输出能力", Num0(a.DecodeCapacityTps), "tok/s", "本次压测实测输出吞吐"))
            .Append(Card("平均输入 / 输出", $"{Num0(a.AvgInputTokens)} / {Num0(a.AvgOutputTokens)}", "token/请求",
                a.InputTokensEstimated ? "供应商 usage 异常，输入按本次负载估算" : "本次实测单请求平均 token"))
            .Append(Card("输出长度 P50 / P90 / P99",
                $"{Num0(a.OutputLenP50)} / {Num0(a.OutputLenP90)} / {Num0(a.OutputLenP99)}", "token",
                $"最大 {Num0(a.OutputLenMax)}；用于观察随机输出的长尾"))
            .Append(Card("prefill:decode 需求比", $"{Num(a.PrefillDecodeDemandRatio)}:1", "", "输入吞吐 ÷ 输出吞吐"))
            .Append(Card("缓存口径", ShortCacheMode(a.CacheMode), "", "本次评估的缓存条件"))
            .Append(Card("平均在途", Num(a.AvgInflight), "路", "采样窗口内同时进行中的请求数均值"))
            .Append(Card("请求时长 P90", Num(a.DurationP90), "ms", "90% 请求的端到端耗时不超过该值"))
            .Append("</div>");

        resource.Append("<h3>实测吞吐</h3>");
        resource.Append(Table(new[] { "口径", "~数值", "说明" }, new[]
        {
            new[]
            {
                "<td>实测 RPM</td>",
                $"<td class=\"num\">{Num0(a.MeasuredRpm)} 次/分</td>",
                "<td>本次采集期间每分钟成功请求数</td>",
            },
            new[]
            {
                "<td>实测 TPM</td>",
                $"<td class=\"num\">{Num0(a.MeasuredTpm)} tok/分</td>",
                "<td>输入 + 输出的每分 token 吞吐</td>",
            },
            new[]
            {
                "<td>实测输出 TPM</td>",
                $"<td class=\"num\">{Num0(a.MeasuredOutputTpm)} tok/分</td>",
                "<td>仅输出 token 的每分吞吐</td>",
            },
        }));

        var hasQuota = a.QuotaRpm is not null || a.QuotaTpm is not null || a.QuotaConcurrency is not null;
        resource.Append("<h3>配额快照</h3>");
        if (hasQuota)
        {
            resource.Append(Table(new[] { "配额项", "~数值", "说明" }, new[]
            {
                new[]
                {
                    "<td>RPM 配额</td>",
                    $"<td class=\"num\">{Num0(a.QuotaRpm)} 次/分</td>",
                    "<td>接口侧允许的每分钟请求上限</td>",
                },
                new[]
                {
                    "<td>TPM 配额</td>",
                    $"<td class=\"num\">{Num0(a.QuotaTpm)} tok/分</td>",
                    "<td>接口侧允许的每分钟 token 上限</td>",
                },
                new[]
                {
                    "<td>并发配额</td>",
                    $"<td class=\"num\">{Num0(a.QuotaConcurrency)} 路</td>",
                    "<td>接口侧允许的同时进行请求上限</td>",
                },
            }));
            resource.Append("<p class=\"note-line\">配额快照为采集时读到的值，若接口未返回对应字段则显示 —。</p>");
        }
        else
        {
            resource.Append("<p class=\"note-line\">本次未获取配额快照，以下判断仅基于实测吞吐与场景折算。</p>");
        }

        resource.Append($"<h3>prefill 与 decode 谁先紧</h3><div class=\"soft-note\">{Esc(BottleneckReading(a))}</div>");
        resource.Append("</div>");

        // 指标怎么读
        var metricSection = new StringBuilder("<div class=\"section\"><h2>八、指标怎么读</h2>");
        if (metrics.Count > 0)
        {
            metricSection.Append("<p class=\"note-line\">逐项列出本次评估涉及的指标、所在层、实测值与高 / 低的解读。数值为本次快照，仅用于理解方向。</p>");
            metricSection.Append(Table(new[] { "层", "指标", "~值", "高了意味着", "低了意味着" }, metrics.Select(m => new[]
            {
                $"<td>{Esc(string.IsNullOrWhiteSpace(m.Layer) ? "—" : m.Layer)}</td>",
                $"<td><b>{Esc(string.IsNullOrWhiteSpace(m.Name) ? "—" : m.Name)}</b></td>",
                $"<td class=\"num\">{Esc(MetricWithUnit(m.Value, m.Unit))}</td>",
                $"<td>{Esc(string.IsNullOrWhiteSpace(m.HighMeans) ? "—" : m.HighMeans)}</td>",
                $"<td>{Esc(string.IsNullOrWhiteSpace(m.LowMeans) ? "—" : m.LowMeans)}</td>",
            })));
        }
        else
        {
            metricSection.Append("<p class=\"note-line\">本次评估未提供指标说明明细；各指标的解读已在上文对应章节直接给出。</p>");
        }
        metricSection.Append("</div>");

        // 测试条件与边界
        var boundary = new StringBuilder("<div class=\"section\"><h2>九、测试条件与边界</h2>");
        boundary.Append("<h3>测试条件</h3>");
        boundary.Append($"<p>{Esc(string.IsNullOrWhiteSpace(a.TestConditions) ? "—" : a.TestConditions)}</p>");
        if (!string.IsNullOrWhiteSpace(a.Warning))
            boundary.Append($"<div class=\"soft-note\"><b>需要注意：</b>{Esc(a.Warning)}</div>");
        boundary.Append("<h3>结论边界</h3><ul class=\"findings\">")
            .Append("<li><b>不做判定</b>：报告只呈现实测指标与容量折算，不做通过 / 不通过判定，也不做分级着色；是否满足业务要求由使用方结合自身标准判断。</li>")
            .Append("<li><b>不做对比排名</b>：不同端点、模型、输入规模与推理状态下的快照不能直接横向比较。</li>")
            .Append("<li><b>聚焦服务侧</b>：结论只描述服务表现与人数折算，不包含设备侧指标，也不包含成本模型。</li>")
            .Append("<li><b>人数折算为假设值</b>：按给定人员场景画像折算，实际可服务量受忙时活跃比例、业务分布与请求长短变化影响。</li>")
            .Append("<li><b>实测快照</b>：结果受网络、上游负载与配额策略影响，复测数值可能变化；关键结论建议多次采样后观察趋势。</li>")
            .Append("</ul></div>");

        var bottleneckSection = new StringBuilder();
        if (a.BottleneckDetail is { } b)
        {
            bottleneckSection.Append("<div class=\"section\"><h2>十、瓶颈与提升建议</h2>");
            bottleneckSection.Append("<div class=\"cards\">")
                .Append(Card("瓶颈类型", Esc(b.Kind), "", Esc(b.Source)))
                .Append(Card("当前", Esc(b.CurrentValue), Esc(b.Unit), "本次评估的约束值"))
                .Append(Card("建议目标", Esc(b.SuggestedTarget), "", "目标人数需要达到的容量"))
                .Append("</div>");
            bottleneckSection.Append($"<p><b>提升后预期：</b>{Esc(b.ExpectedEffect)}</p>");
            bottleneckSection.Append($"<p><b>怎么提升：</b>{Esc(b.Action)}</p>");
            bottleneckSection.Append("<p class=\"note-line\">提升到建议目标后，实际可服务人数仍受其他上限约束；以上为线性近似。</p></div>");
        }

        var body = new StringBuilder()
            .Append(hero)
            .Append(conclusion)
            .Append(BucketSection(a, scenarios))
            .Append(ladderSection)
            .Append(ScopeSection(a, scenarios))
            .Append(sceneSection)
            .Append(uxSection)
            .Append(resource)
            .Append(metricSection)
            .Append(boundary)
            .Append(bottleneckSection)
            .ToString();

        return Page($"模型服务能力评估报告 · {a.Model} · {a.Endpoint} · {stamp}", body, stamp);
    }

    // ------------------------------------------------------------------ Markdown

    public static string Markdown(ServiceAssessment a)
    {
        ArgumentNullException.ThrowIfNull(a);

        var stamp = a.At.ToString("yyyy-MM-dd HH:mm:ss");
        var scenarios = ScenariosOf(a);
        var metrics = MetricsOf(a);
        var sb = new StringBuilder();

        sb.AppendLine($"# 模型服务能力评估报告 · {MdText(a.Model)} · {MdText(a.Endpoint)}").AppendLine();
        sb.AppendLine($"- **端点**：`{MdText(a.Endpoint)}`");
        sb.AppendLine($"- **模型**：`{MdText(a.Model)}`");
        sb.AppendLine($"- **协议**：{MdText(a.Protocol)}");
        sb.AppendLine($"- **采集时间**：{stamp}");
        sb.AppendLine($"- **测试档位**：{Math.Max(0, a.LevelCount)} 个").AppendLine();

        // 评估口径
        sb.AppendLine("## 评估口径").AppendLine();
        sb.AppendLine($"- **测试负载**：{MdText(string.IsNullOrWhiteSpace(a.TestLoadName) ? "未记录" : a.TestLoadName)}，约 {Num0(a.TestInputTokens)} 输入 / {Num0(a.TestMaxTokens)} 输出上限；只用于测量服务能力");
        sb.AppendLine($"- **缓存口径**：{MdText(a.CacheMode)}");
        sb.AppendLine("- **使用强度**：自动三档（轻量 0.6× / 日常 1.0× / 重度 2.0×）").AppendLine();
        if (scenarios.Count > 0)
        {
            sb.AppendLine("| 场景 | 场景输入 / 输出 | 请求时长 | 基准 RPM | 强度后 RPM | ≈活跃请求/日 | α / β | 测试负载输入 | prefill |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var s in scenarios)
            {
                var effectiveRpm = s.Scenario.ActiveUserRpm * a.UsageIntensityFactor;
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)} | {Num(s.Scenario.AvgRequestSeconds)} s | {Num(s.Scenario.ActiveUserRpm)} | {Num(effectiveRpm)} | {Num0(effectiveRpm * 8 * 60)} | {Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)} | {Num0(a.TestInputTokens)} | {(s.PrefillMatched ? "匹配" : "未匹配")} |");
            }
            sb.AppendLine();
            sb.AppendLine("> 场景是业务假设，不是逐场景实测。测试负载只决定本次实测能力；prefill 仅在场景输入与测试负载输入接近时参与折算，未匹配场景只用 RPM、TPM、并发、decode 四项。使用强度自动跑轻量 0.6× / 日常 1.0× / 重度 2.0×，“≈活跃请求/日”按 8 小时折算。").AppendLine();
        }

        // 一页结论
        sb.AppendLine("## 一、一页结论").AppendLine();
        sb.AppendLine($"> **{(string.IsNullOrWhiteSpace(a.Headline) ? "本次评估未提供结论摘要。" : MdText(a.Headline))}**").AppendLine();
        sb.AppendLine($"- **首要瓶颈**：{MdText(string.IsNullOrWhiteSpace(a.PrimaryBottleneck) ? "—" : a.PrimaryBottleneck)}");
        sb.AppendLine(a.TargetUsers > 0
            ? $"- **目标人数**：{Num0(a.TargetUsers)} 人"
            : "- **目标人数**：自动档位（100 / 500 / 1000 / 2000 人）");
        sb.AppendLine($"- **实测安全并发**：{Num0(a.SafeConcurrency)} 路（实测健康档 {Num(a.HealthyConcurrency)} 路 × 0.7）");
        sb.AppendLine($"- **安全并发口径**：{MdText(a.SafeConcurrencyBasis)}");
        sb.AppendLine($"- **合同 RPM / TPM / 并发**：{(a.ContractRpm > 0 ? Num0(a.ContractRpm) + " 次/分" : "未填")} / {(a.ContractTpm is > 0 ? Num0(a.ContractTpm) + " tok/分" : "未填")} / {(a.ContractConcurrency is double cc ? Num0(cc) + " 路" : "未填")}");
        sb.AppendLine($"- **缓存口径**：{MdText(a.CacheMode)}；实测缓存命中 { (a.MeasuredCacheHitRate is double mh ? Pct(mh, 1) : "—") }");
        if (a.CacheHitRate > 0)
            sb.AppendLine($"- **命中率折算**：按 {Pct(a.CacheHitRate * 100, 0)} 折算，有效 prefill ×{Num(a.CachePrefillMultiplier)}");
        sb.AppendLine($"- **实测 RPM / TPM**：{Num0(a.MeasuredRpm)} 次/分 / {Num0(a.MeasuredTpm)} tok/分").AppendLine();

        if (scenarios.Count > 0)
        {
            sb.AppendLine("| 场景 | 可服务注册人数 | 忙时活跃人数 | 每注册用户 TPM | 每注册用户 RPM | 瓶颈 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | --- |");
            foreach (var s in scenarios)
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {Cust(s.MaxRegisteredUsers)} | {Cust(s.MaxActiveUsers)} | {Num0(s.RequiredTpmPerRegistered)} | {Num(s.RequiredRpmPerRegistered)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : "（" + s.BottleneckSource + "）") + (s.PrefillMatched ? "" : "（prefill 未匹配）"))} |");
            sb.AppendLine();
            sb.AppendLine("> 人数按“注册用户”为主口径，忙时活跃人数 = 注册人数 × 繁忙比例 α。α / β 为场景假设，实际受业务分布影响。").AppendLine();
        }
        else
        {
            sb.AppendLine("本次评估未提供人员场景画像，因此不展示可服务人数。").AppendLine();
        }

        // 服务容量与场景
        sb.AppendLine("## 五、按场景折算的可服务人数").AppendLine();
        if (scenarios.Count > 0)
        {
            sb.AppendLine("| 场景 | 活跃 RPM（基准） | α / β | 输入 / 输出 token | 请求时长 (s) | 每注册用户 TPM | 每注册用户并发 | 可服务注册人数 | 忙时活跃人数 | 瓶颈 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var s in scenarios)
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {Num(s.Scenario.ActiveUserRpm)} / {Num(s.Scenario.ActiveUserRpm * a.UsageIntensityFactor)} | {Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)} | {Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)} | {Num(s.Scenario.AvgRequestSeconds)} | {Num0(s.RequiredTpmPerRegistered)} | {Num(s.RequiredConcurrencyPerRegistered)} | {Cust(s.MaxRegisteredUsers)} | {Cust(s.MaxActiveUsers)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : "（" + s.BottleneckSource + "）") + (s.PrefillMatched ? "" : "（prefill 未匹配）"))} |");
            sb.AppendLine();
            sb.AppendLine("> 按场景折算（非逐场景实测）：注册用户人均需求 = 活跃人均 RPM × 使用强度倍率 × α × β；五项上限（RPM、TPM、并发、prefill、decode）取最小得到可服务注册人数。").AppendLine();

            if (a.ScenarioBands.Count > 0)
            {
                var bandHeaders = string.Join(" | ", a.ScenarioBands.Select(b => b.Label));
                sb.AppendLine("### 可服务注册人数矩阵").AppendLine();
                sb.AppendLine($"| 场景 | {bandHeaders} | 日常瓶颈 |");
                sb.AppendLine($"| --- | {string.Join(" | ", a.ScenarioBands.Select(_ => "---:"))} | --- |");
                foreach (var s in scenarios)
                {
                    var cells = a.ScenarioBands.Select(b =>
                    {
                        var cell = b.Capacities.FirstOrDefault(c => c.Scenario.Key == s.Scenario.Key);
                        return Cust(cell?.MaxRegisteredUsers ?? 0);
                    });
                    sb.AppendLine($"| {MdText(ScenarioName(s))} | {string.Join(" | ", cells)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : "（" + s.BottleneckSource + "）"))} |");
                }
                sb.AppendLine();
                sb.AppendLine("> 自动推演：每个场景 × 轻量 / 日常 / 重度三档，取 RPM、TPM、并发、prefill、decode 五项上限的最小值。数值为可服务注册人数，忙时活跃人数 = 注册人数 × α。").AppendLine();
            }

            sb.AppendLine("### 目标人数达标表（日常强度）").AppendLine();
            var targetHeaders = string.Join(" | ", a.TargetBands.Select(t => $"{t:N0} 人"));
            sb.AppendLine($"| 场景 | {targetHeaders} | 日常瓶颈 |");
            sb.AppendLine($"| --- | {string.Join(" | ", a.TargetBands.Select(_ => "---:"))} | --- |");
            foreach (var s in scenarios)
            {
                var cells = a.TargetBands.Select(t =>
                {
                    var enough = s.MaxRegisteredUsers >= t * 0.95;
                    var gap = s.MaxRegisteredUsers > 0 ? t / s.MaxRegisteredUsers : 0;
                    return enough ? "满足" : $"不足 {RatioText(gap)}";
                });
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {string.Join(" | ", cells)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : "（" + s.BottleneckSource + "）"))} |");
            }
            sb.AppendLine();
            sb.AppendLine("> “不足 2.1×”表示当前容量约为目标的 1/2.1，需要把瓶颈提升约 2.1 倍；目标人数只用于达标判断，不参与容量本身。").AppendLine();

            if (a.CacheHitRate > 0 && a.CacheScenarios is { Count: > 0 })
            {
                sb.AppendLine("### 缓存命中率折算").AppendLine();
                sb.AppendLine("| 场景 | 冷缓存注册人数 | 按命中率注册人数 | 提升 |");
                sb.AppendLine("| --- | ---: | ---: | ---: |");
                foreach (var s in scenarios)
                {
                    var adjusted = a.CacheScenarios.FirstOrDefault(c => c.Scenario.Key == s.Scenario.Key);
                    var before = s.MaxRegisteredUsers;
                    var after = adjusted?.MaxRegisteredUsers ?? 0;
                    var lift = before > 0 ? after / before : 0;
                    sb.AppendLine($"| {MdText(ScenarioName(s))} | {Cust(before)} | {Cust(after)} | {RatioText(lift)} |");
                }
                sb.AppendLine();
                sb.AppendLine($"> 按生产命中率 {Pct(a.CacheHitRate * 100, 0)} 折算；有效 prefill 需求 = 冷缓存需求 × ((1 - 命中率) + 命中率 × {a.CacheReadCost:0.0})。这里只折算 prefill；如果瓶颈是并发、decode 或 RPM，人数不会因为缓存而提升。缓存读仍可能计入 TPM/账单，实际容量以供应商计费口径为准。").AppendLine();
            }
        }
        else
        {
            sb.AppendLine("本次评估未提供人员场景画像，暂无场景容量折算。").AppendLine();
        }

        if (a.BottleneckDetail is { } bdm)
        {
            sb.AppendLine("## 瓶颈与提升建议").AppendLine();
            sb.AppendLine($"- **瓶颈类型**：{MdText(bdm.Kind)}（{MdText(bdm.Source)}）");
            sb.AppendLine($"- **当前**：{MdText(bdm.CurrentValue)} {MdText(bdm.Unit)}");
            sb.AppendLine($"- **建议目标**：{MdText(bdm.SuggestedTarget)}");
            sb.AppendLine($"- **提升后预期**：{MdText(bdm.ExpectedEffect)}");
            sb.AppendLine($"- **怎么提升**：{MdText(bdm.Action)}").AppendLine();
        }

        // 用户体验
        var ttftP50 = Explain(a, new[] { "TTFT P50", "TTFT", "首TokenP50" },
            "首 Token 更慢：排队或 prefill 更久，交互体感变差，长上下文和高并发时更明显。",
            "首 Token 更快；但过低也可能来自极短输入或缓存命中，需结合输入规模解读。");
        var ttftP95 = Explain(a, new[] { "TTFT P95", "首TokenP95" },
            "长尾等待明显：少量用户会明显感到卡顿，常见于排队、重试或突发流量。",
            "长尾更收敛：整体体验更稳定，少数慢请求的影响更小。");
        var tpotP50 = Explain(a, new[] { "TPOT P50", "TPOT", "每Token间隔" },
            "每个输出 token 间隔更长：长回答整体更慢，通常是解码受限或并发抢占。",
            "解码更快：长输出更流畅，同样的输出量耗时更短。");
        var tpsP50 = Explain(a, new[] { "单流TPS P50", "TPS P50", "单流吞吐", "SingleStreamTpsP50" },
            "单路生成更快：单用户长文输出体验更好。",
            "单路生成更慢：长文输出耗时增加，解码能力受限或资源被并发分流。");
        var tpsP95 = Explain(a, new[] { "单流TPS P95", "TPS P95", "SingleStreamTpsP95" },
            "部分请求生成偏快，但长尾里仍可能有慢请求，需结合 P95 与 P50 的差距看抖动。",
            "生成速率的长尾偏低：少量请求明显变慢，通常是排队或降级导致。");
        var errRate = Explain(a, new[] { "错误率", "ErrorRate" },
            "可用性下降：需排查网关、上游服务或容量是否触顶。",
            "请求更稳定：失败请求占比更低，重试与用户感知的失败更少。");
        var throttled = Explain(a, new[] { "429", "限流", "Throttled" },
            "触发限流的次数变多：请求速率或并发超过了允许范围，客户端需要退避重试。",
            "限流更少：请求节奏在允许范围内，说明当前负载未频繁触达配额。");

        sb.AppendLine("## 六、用户体验").AppendLine();
        sb.AppendLine("> 数值为本次采集的快照，高 / 低的含义用于辅助解读方向，不代表通过或不通过的判断。").AppendLine();
        sb.AppendLine("| 指标 | 数值 | 高了意味着 | 低了意味着 |");
        sb.AppendLine("| --- | ---: | --- | --- |");
        sb.AppendLine($"| TTFT P50（首 Token 中位时延） | {Num(a.TtftP50)} ms | {MdText(ttftP50.High)} | {MdText(ttftP50.Low)} |");
        sb.AppendLine($"| TTFT P90（首 Token 生产尾延迟） | {Num(a.TtftP90)} ms | {MdText(ttftP95.High)} | {MdText(ttftP95.Low)} |");
        sb.AppendLine($"| TTFT P95（首 Token 长尾时延） | {Num(a.TtftP95)} ms | {MdText(ttftP95.High)} | {MdText(ttftP95.Low)} |");
        sb.AppendLine($"| TPOT P50（每输出 token 间隔） | {Num(a.TpotP50)} ms | {MdText(tpotP50.High)} | {MdText(tpotP50.Low)} |");
        sb.AppendLine($"| 单流 TPS P50（在 {Num(a.MeasuredConcurrency)} 路并发下） | {Num(a.SingleStreamTpsP50)} tok/s | {MdText(tpsP50.High)} | {MdText(tpsP50.Low)} |");
        sb.AppendLine($"| 单流 TPS P95（在 {Num(a.MeasuredConcurrency)} 路并发下） | {Num(a.SingleStreamTpsP95)} tok/s | {MdText(tpsP95.High)} | {MdText(tpsP95.Low)} |");
        sb.AppendLine($"| 错误率（失败请求占比） | {Pct(a.ErrorRate)} | {MdText(errRate.High)} | {MdText(errRate.Low)} |");
        sb.AppendLine($"| 429 限流（被拒绝请求次数） | {Num0(a.Throttled)} 次 | {MdText(throttled.High)} | {MdText(throttled.Low)} |");
        sb.AppendLine();

        if (a.Strict is { } strict)
        {
            var selectedSnapshot = a.LevelSnapshots.FirstOrDefault(s => s.IsSelected);
            if (selectedSnapshot is not null)
            {
                var errorRate = selectedSnapshot.Planned > 0
                    ? 100.0 * (selectedSnapshot.Planned - selectedSnapshot.Success) / selectedSnapshot.Planned
                    : 0;
                sb.AppendLine($"> 选用档：请求 {Num0(selectedSnapshot.Planned)}，成功 {Num0(selectedSnapshot.Success)}，" +
                              $"失败 {Num0(selectedSnapshot.Planned - selectedSnapshot.Success)}，错误率 {Pct(errorRate, 2)}。").AppendLine();
            }
            sb.AppendLine("### 严格分位指标（NVIDIA GenAI-Perf / AIPerf 兼容口径）").AppendLine();
            sb.AppendLine("| 指标 | P50 | P90 | P99 | 说明 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | --- |");
            sb.AppendLine($"| Time to Second Token | {Num(strict.TtstP50)} ms | {Num(strict.TtstP90)} ms | {Num(strict.TtstP99)} ms | 首 token 到第二 token 的间隔 |");
            sb.AppendLine($"| Time to First Output Token | {Num(strict.TtfaP50)} ms | {Num(strict.TtfaP90)} ms | {Num(strict.TtfaP99)} ms | 首个可见正文 token；与 TTFT 分开 |");
            sb.AppendLine($"| Request Latency | {Num(strict.LatencyP50)} ms | {Num(strict.LatencyP90)} ms | {Num(strict.LatencyP99)} ms | 端到端请求耗时（含失败请求） |");
            sb.AppendLine($"| Decode Duration | {Num(strict.DecodeDurationP50)} ms | {Num(strict.DecodeDurationP90)} ms | {Num(strict.DecodeDurationP99)} ms | 总耗时减 TTFT；成功请求 |");
            sb.AppendLine($"| Full Decode Duration | {Num(strict.FullDecodeDurationP50)} ms | {Num(strict.FullDecodeDurationP90)} ms | {Num(strict.FullDecodeDurationP99)} ms | 总耗时减首个可见输出 token；成功请求 |");
            sb.AppendLine($"| Inter Token Latency | {Num(strict.ItlP50)} ms | {Num(strict.ItlP90)} ms | {Num(strict.ItlP99)} ms | 单请求 token 间隔 |");
            sb.AppendLine($"| E2E 单用户输出吞吐 | {Num(strict.E2eTpsP50)} tok/s | {Num(strict.E2eTpsP90)} tok/s | {Num(strict.E2eTpsP99)} tok/s | 输出 token ÷ 总请求耗时 |");
            sb.AppendLine($"| Full-Response 单用户吞吐 | {Num(strict.FullResponseTpsP50)} tok/s | {Num(strict.FullResponseTpsP90)} tok/s | {Num(strict.FullResponseTpsP99)} tok/s | 输出 token ÷（总耗时 - 首个可见输出 token） |");
            sb.AppendLine($"| Error-adjusted Request Latency | {Num(strict.SuccessLatencyP50)} ms | {Num(strict.SuccessLatencyP90)} ms | {Num(strict.SuccessLatencyP99)} ms | 只统计成功请求 |");
            sb.AppendLine();
            sb.AppendLine($"> Request Latency min / max / std：{Num(strict.LatencyMin)} / {Num(strict.LatencyMax)} / {Num(strict.LatencyStd)} ms；TTFT min / max / std：{Num(strict.TtftMin)} / {Num(strict.TtftMax)} / {Num(strict.TtftStd)} ms；输出长度 P50/P90/P99/Max/std：{Num0(a.OutputLenP50)} / {Num0(a.OutputLenP90)} / {Num0(a.OutputLenP99)} / {Num0(a.OutputLenMax)} / {Num(strict.OutputLenStd)} token。Error-adjusted 只统计成功请求；原始 Request Latency 含失败请求，两者差距大时说明失败请求返回很快、把原始分位数拉低了。").AppendLine();
        }

        // 资源与瓶颈
        sb.AppendLine("## 七、资源与瓶颈").AppendLine();
        sb.AppendLine($"- **实测输入 tok/s**：{Num(a.MeasuredInputTps)} tok/s（平均口径：输入 token ÷ 总请求耗时）");
        sb.AppendLine($"- **实测输出 tok/s**：{Num(a.MeasuredOutputTps)} tok/s（平均口径：输出 token ÷ 总请求耗时）");
        sb.AppendLine($"- **实测输入能力**：{Num0(a.PrefillCapacityTps)} tok/s（本次压测实测输入吞吐）");
        sb.AppendLine($"- **实测输出能力**：{Num0(a.DecodeCapacityTps)} tok/s（本次压测实测输出吞吐）");
        sb.AppendLine($"- **平均输入 / 输出**：{Num0(a.AvgInputTokens)} / {Num0(a.AvgOutputTokens)} token/请求" +
                      (a.InputTokensEstimated ? "（供应商 usage 异常，输入按本次负载估算）" : ""));
        sb.AppendLine($"- **输出长度 P50 / P90 / P99 / Max**：{Num0(a.OutputLenP50)} / {Num0(a.OutputLenP90)} / {Num0(a.OutputLenP99)} / {Num0(a.OutputLenMax)} token");
        sb.AppendLine($"- **prefill:decode 需求比**：{Num(a.PrefillDecodeDemandRatio)}:1（输入吞吐 ÷ 输出吞吐）");
        sb.AppendLine($"- **缓存口径**：{MdText(a.CacheMode)}");
        sb.AppendLine($"- **平均在途**：{Num(a.AvgInflight)} 路");
        sb.AppendLine($"- **请求时长 P90**：{Num(a.DurationP90)} ms");
        sb.AppendLine($"- **实测 RPM**：{Num0(a.MeasuredRpm)} 次/分");
        sb.AppendLine($"- **实测 TPM**：{Num0(a.MeasuredTpm)} tok/分");
        sb.AppendLine($"- **实测输出 TPM**：{Num0(a.MeasuredOutputTpm)} tok/分").AppendLine();

        sb.AppendLine("### 阶梯实测与安全并发口径").AppendLine();
        var mdBuckets = a.Buckets.Where(b => b.Snapshots.Count > 0).ToList();
        if (mdBuckets.Count > 0)
        {
            sb.AppendLine("每个已选输入档独立从 1 路爬坡，以下按输入档分组。").AppendLine();
            foreach (var b in mdBuckets)
            {
                sb.AppendLine($"#### {MdText(b.Name)}（约 {Num0(b.InputTokens)} 输入，已测 {b.Levels.Count} 档，安全并发 {Num0(b.SafeConcurrency)} 路）").AppendLine();
                sb.AppendLine("| 并发 | 请求 / 成功 | 成功率 | 429 | TTFT P95 | TTFT≤SLO 占比 | 单流 TPS P50 | 输出长度 P50 / P90 / P99 | 单流速度变化 | 平均在途 | 判定 | 说明 |");
                sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |");
                foreach (var x in b.Snapshots)
                    sb.AppendLine($"| {Num0(x.Concurrency)}{(x.IsSelected ? " · 选用" : "")} | {Num0(x.Planned)} / {Num0(x.Success)} | {Pct(x.SuccessRate, 1)} | {Num0(x.Throttled)} | {Num(x.TtftP95)} ms | {Pct(x.GoodRate, 1)} | {Num(x.TpsP50)} tok/s | {Num(x.OutputLenP50)} / {Num(x.OutputLenP90)} / {Num(x.OutputLenP99)} | {SignedPct(x.TpsChangePct)} | {Num(x.AvgInflight)} | {MdText(x.Health)} | {MdText(x.Verdict + (string.IsNullOrWhiteSpace(x.ErrorSummary) ? "" : "；" + x.ErrorSummary))} |");
                sb.AppendLine();
            }
            sb.AppendLine("> 安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；配额探测建议值仅作参考，不直接压容量。单流速度变化以各输入档最低的可用样本档位为基准；没有限流不代表没有衰减。安全并发是规划余量，不是接口硬性上限。").AppendLine();
        }
        else if (a.LevelSnapshots.Count > 0)
        {
            sb.AppendLine("| 并发 | 请求 / 成功 | 成功率 | 429 | TTFT P95 | TTFT≤SLO 占比 | 单流 TPS P50 | 输出长度 P50 / P90 / P99 | 单流速度变化 | 平均在途 | 判定 | 说明 |");
            sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |");
            foreach (var x in a.LevelSnapshots)
                sb.AppendLine($"| {Num0(x.Concurrency)}{(x.IsSelected ? " · 选用" : "")} | {Num0(x.Planned)} / {Num0(x.Success)} | {Pct(x.SuccessRate, 1)} | {Num0(x.Throttled)} | {Num(x.TtftP95)} ms | {Pct(x.GoodRate, 1)} | {Num(x.TpsP50)} tok/s | {Num(x.OutputLenP50)} / {Num(x.OutputLenP90)} / {Num(x.OutputLenP99)} | {SignedPct(x.TpsChangePct)} | {Num(x.AvgInflight)} | {MdText(x.Health)} | {MdText(x.Verdict + (string.IsNullOrWhiteSpace(x.ErrorSummary) ? "" : "；" + x.ErrorSummary))} |");
            sb.AppendLine();
            sb.AppendLine("> 安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；安全并发是规划余量，不是接口硬性上限。").AppendLine();
        }
        else
        {
            sb.AppendLine("本次没有可展示的阶梯档位明细。").AppendLine();
        }

        var hasQuota = a.QuotaRpm is not null || a.QuotaTpm is not null || a.QuotaConcurrency is not null;
        sb.AppendLine("### 配额快照").AppendLine();
        if (hasQuota)
        {
            sb.AppendLine("| 配额项 | 数值 | 说明 |");
            sb.AppendLine("| --- | ---: | --- |");
            sb.AppendLine($"| RPM 配额 | {Num0(a.QuotaRpm)} 次/分 | 接口侧允许的每分钟请求上限 |");
            sb.AppendLine($"| TPM 配额 | {Num0(a.QuotaTpm)} tok/分 | 接口侧允许的每分钟 token 上限 |");
            sb.AppendLine($"| 并发配额 | {Num0(a.QuotaConcurrency)} 路 | 接口侧允许的同时进行请求上限 |");
        }
        else
        {
            sb.AppendLine("本次未获取配额快照，以下判断仅基于实测吞吐与场景折算。");
        }
        sb.AppendLine();
        sb.AppendLine("### prefill 与 decode 谁先紧").AppendLine();
        sb.AppendLine($"- {MdText(BottleneckReading(a))}").AppendLine();

        // 指标怎么读
        sb.AppendLine("## 八、指标怎么读").AppendLine();
        if (metrics.Count > 0)
        {
            sb.AppendLine("> 逐项列出本次评估涉及的指标、所在层、实测值与高 / 低的解读。").AppendLine();
            sb.AppendLine("| 层 | 指标 | 值 | 高了意味着 | 低了意味着 |");
            sb.AppendLine("| --- | --- | ---: | --- | --- |");
            foreach (var m in metrics)
                sb.AppendLine($"| {MdText(string.IsNullOrWhiteSpace(m.Layer) ? "—" : m.Layer)} | {MdText(string.IsNullOrWhiteSpace(m.Name) ? "—" : m.Name)} | {MdText(MetricWithUnit(m.Value, m.Unit))} | {MdText(string.IsNullOrWhiteSpace(m.HighMeans) ? "—" : m.HighMeans)} | {MdText(string.IsNullOrWhiteSpace(m.LowMeans) ? "—" : m.LowMeans)} |");
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("本次评估未提供指标说明明细；各指标的解读已在上文对应章节直接给出。").AppendLine();
        }

        // 测试条件与边界
        sb.AppendLine("## 九、测试条件与边界").AppendLine();
        sb.AppendLine("### 测试条件").AppendLine();
        sb.AppendLine(MdText(string.IsNullOrWhiteSpace(a.TestConditions) ? "—" : a.TestConditions)).AppendLine();
        if (!string.IsNullOrWhiteSpace(a.Warning))
            sb.AppendLine($"> **需要注意**：{MdText(a.Warning)}").AppendLine();
        sb.AppendLine("### 结论边界").AppendLine();
        sb.AppendLine("- **不做判定**：报告只呈现实测指标与容量折算，不做通过 / 不通过判定，也不做分级着色；是否满足业务要求由使用方结合自身标准判断。");
        sb.AppendLine("- **不做对比排名**：不同端点、模型、输入规模与推理状态下的快照不能直接横向比较。");
        sb.AppendLine("- **聚焦服务侧**：结论只描述服务表现与人数折算，不包含设备侧指标，也不包含成本模型。");
        sb.AppendLine("- **人数折算为假设值**：按给定人员场景画像折算，实际可服务量受忙时活跃比例、业务分布与请求长短变化影响。");
        sb.AppendLine("- **实测快照**：结果受网络、上游负载与配额策略影响，复测数值可能变化；关键结论建议多次采样后观察趋势。").AppendLine();
        sb.AppendLine("---").AppendLine();
        sb.AppendLine($"由 Token Lens 于 {stamp} 生成。结果为实测快照，网络与服务波动会影响复测结果；人数折算基于假设，实际受忙时活跃比例与业务分布影响。");

        return sb.ToString();
    }
}
