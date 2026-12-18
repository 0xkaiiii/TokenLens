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
        if (mode.Contains("内置", StringComparison.Ordinal) || mode.Contains("Built-in", StringComparison.OrdinalIgnoreCase))
            return Loc.T("内置命中率", "Built-in hit rate");
        if (mode.Contains("热缓存", StringComparison.Ordinal) || mode.Contains("hot cache", StringComparison.OrdinalIgnoreCase))
            return Loc.T("实测热缓存", "Measured hot cache");
        if (mode.Contains("关闭", StringComparison.Ordinal) || mode.Contains("disabled", StringComparison.OrdinalIgnoreCase))
            return Loc.T("关闭缓存", "Cache disabled");
        if (mode.Contains("冷缓存", StringComparison.Ordinal) || mode.Contains("cold cache", StringComparison.OrdinalIgnoreCase))
            return Loc.T("冷缓存（随机 nonce）", "Cold cache (random nonce)");
        return mode;
    }

    /// <summary>缓存口径展示文案：兼容内部默认中文键与已本地化文案。</summary>
    private static string CacheModeDisplay(string? mode)
    {
        var m = mode ?? "";
        if (m.Contains("内置", StringComparison.Ordinal) || m.Contains("Built-in", StringComparison.OrdinalIgnoreCase))
            return Loc.T("内置场景命中率（默认）", "Built-in scenario hit rate (default)");
        if (m.Contains("热缓存", StringComparison.Ordinal) || m.Contains("hot cache", StringComparison.OrdinalIgnoreCase))
            return Loc.T("实测热缓存", "Measured hot cache");
        if (m.Contains("关闭", StringComparison.Ordinal) || m.Contains("disabled", StringComparison.OrdinalIgnoreCase))
            return Loc.T("关闭缓存（冷缓存）", "Cache disabled (cold cache)");
        if (m.Contains("冷缓存", StringComparison.Ordinal) || m.Contains("cold cache", StringComparison.OrdinalIgnoreCase))
            return Loc.T("冷缓存（随机 nonce）", "Cold cache (random nonce)");
        return m;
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
        a.textContent=it.text.replace(/^(?:[一二三四五六七八九十]+、|\d+\.\s*)/,'');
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
    {
        var lang = Loc.IsEnglish ? "en" : "zh-CN";
        var footer = Loc.F(
            "由 {0}（v{1}）于 {2} 生成<br>结果为实测快照，网络与服务波动会影响复测结果；人数折算基于假设，实际受忙时活跃比例与业务分布影响。",
            "Generated by {0} (v{1}) at {2}<br>Results are measured snapshots; network and service fluctuations may affect re-tests. User-capacity estimates are based on assumptions and are affected by peak-hour active ratio and traffic distribution.",
            ReportBrand.FooterLine, ReportBrand.Version, Esc(stamp));
        return $"""
        <!DOCTYPE html><html lang="{lang}"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Esc(title)}</title><style>{Css}</style></head>
        <body><div class="page">{body}
        <div class="footer">{footer}</div>
        </div>{RefineScript}</body></html>
        """;
    }

    private static IReadOnlyList<ScenarioCapacity> ScenariosOf(ServiceAssessment a)
        => a.Scenarios ?? Array.Empty<ScenarioCapacity>();

    /// <summary>单个输入档的逐档明细表。</summary>
    private static string LadderTable(IReadOnlyList<AssessmentLevelSnapshot> snapshots)
    {
        var rows = snapshots.Select(s => new[]
        {
            $"<td class=\"num\"><b>{Num0(s.Concurrency)}</b>{(s.IsSelected ? Loc.T(" · 选用", " · Selected") : "")}</td>",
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
            $"<td>{Esc(s.Verdict)}{(string.IsNullOrWhiteSpace(s.ErrorSummary) ? "" : Loc.T("；", "; ") + Esc(s.ErrorSummary))}</td>",
        });
        return Table(
            new[]
            {
                "~" + Loc.T("并发", "Concurrency"),
                "~" + Loc.T("请求 / 成功", "Requests / Success"),
                "~" + Loc.T("成功率", "Success Rate"),
                "~429",
                "~TTFT P95",
                "~" + Loc.T("TTFT≤SLO 占比", "TTFT≤SLO Rate"),
                "~" + Loc.T("单流 TPS P50", "Single-Stream TPS P50"),
                "~" + Loc.T("输出长度 P50 / P90 / P99", "Output Length P50 / P90 / P99"),
                "~" + Loc.T("单流速度变化", "Single-Stream Speed Change"),
                "~" + Loc.T("平均在途", "Avg In-Flight"),
                Loc.T("判定", "Verdict"),
                Loc.T("说明", "Note"),
            }, rows, "ladder-table");
    }

    /// <summary>分输入档爬坡：每个输入档的最后健康档、首错、持续失败与场景对应关系。</summary>
    private static string BucketSection(ServiceAssessment a, IReadOnlyList<ScenarioCapacity> scenarios)
    {
        if (a.Buckets.Count == 0) return "";
        var sb = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("二、分输入档爬坡结果", "2. Ramp Results by Input Bucket"))
            .Append("</h2>");
        var rows = a.Buckets.Select(b => new[]
        {
            $"<td><b>{Esc(b.Name)}</b><br><span class=\"tag-muted\">" +
            Loc.F("约 {0} 输入", "≈ {0} input", Num0(b.InputTokens)) +
            (b.Levels.Count > 0
                ? Loc.F(" · 已测 {0} 路（{1} 档）", " · Tested {0} streams ({1} tiers)",
                    string.Join(" / ", b.Levels.OrderBy(l => l.Concurrency).Select(l => Num0(l.Concurrency))),
                    b.Levels.Count)
                : Loc.T(" · 无档位", " · No tiers")) +
            "</span></td>",
            $"<td class=\"num\">{Loc.F("{0} 路", "{0} streams", Num0(b.LastHealthy?.Concurrency))}</td>",
            $"<td class=\"num\">{Loc.F("{0} 路", "{0} streams", Num0(b.SafeConcurrency))}</td>",
            $"<td class=\"num\">{Loc.F("{0} 次/分", "{0} req/min", Num0(b.SafeRpm))}</td>",
            $"<td class=\"num\">{Loc.F("{0} tok/分", "{0} tok/min", Num0(b.SafeTpm))}</td>",
            $"<td>{Esc(b.FirstFailure is null ? Loc.T("未触发", "Not triggered") : Loc.F("{0} 路", "{0} streams", b.FirstFailure.Concurrency))}</td>",
            $"<td>{Esc(b.SustainedFailure is null ? Loc.T("未触发", "Not triggered") : Loc.F("{0} 路", "{0} streams", b.SustainedFailure.Concurrency))}</td>",
            $"<td>{Esc(string.IsNullOrWhiteSpace(b.StopReason) ? "—" : b.StopReason)}</td>",
        });
        sb.Append(Table(
            new[]
            {
                Loc.T("输入档", "Input Bucket"),
                "~" + Loc.T("最后健康并发", "Last Healthy Concurrency"),
                "~" + Loc.T("安全并发", "Safe Concurrency"),
                "~" + Loc.T("安全 RPM", "Safe RPM"),
                "~" + Loc.T("安全 TPM", "Safe TPM"),
                Loc.T("首个失败", "First Failure"),
                Loc.T("持续失败", "Sustained Failure"),
                Loc.T("停止原因", "Stop Reason"),
            },
            rows, "scene-table"));
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "最后健康并发 = 未出现 429/错误且成功率 ≥99% 的最高档；安全并发 = 最后健康档 × 0.7；首错档只用于定位边界，持续失败档用于判断实际不可用点。",
            "Last healthy concurrency = highest tier with no 429/errors and a success rate ≥99%; safe concurrency = last healthy tier × 0.7; the first-failure tier only marks the boundary, while the sustained-failure tier identifies the practical unavailability point."))
            .Append("</p>");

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
                    $"<td>{(matched ? Loc.T("同量级，已采用", "Same order, applied") : "<span class=\"tag-muted\">" + Loc.T("未验证", "Not verified") + "</span>")}</td>",
                    $"<td class=\"num\"><strong>{Cust(s.MaxRegisteredUsers)}</strong></td>",
                    $"<td>{Esc(s.Bottleneck)}{(string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : $"<br><span class=\"tag-muted\">{Esc(s.BottleneckSource)}</span>")}</td>",
                };
            });
            sb.Append("<h3>").Append(Loc.T("场景与测试输入档对应关系", "Scenario-to-Test-Input-Bucket Mapping")).Append("</h3>");
            sb.Append(Table(
                new[]
                {
                    Loc.T("场景", "Scenario"),
                    "~" + Loc.T("场景输入", "Scenario Input"),
                    Loc.T("对应输入档", "Matched Input Bucket"),
                    Loc.T("是否采用", "Applied?"),
                    Loc.T("可服务注册人数", "Serviceable Registered Users"),
                    Loc.T("瓶颈", "Bottleneck"),
                },
                mappingRows, "scene-table"));
            sb.Append("<p class=\"note-line\">").Append(Loc.T(
                "只有场景输入与输入档规模在 0.5–2 倍范围内才采用该输入档的 prefill/吞吐上限；否则标为“未验证”，不会拿 32K 测试硬套 1K 场景。",
                "The prefill/throughput ceiling of an input bucket is applied only when the scenario input is within 0.5–2× of the bucket size; otherwise it is marked “Not verified” — a 32K test is never forced onto a 1K scenario."))
                .Append("</p>");
        }
        sb.Append("</div>");
        return sb.ToString();
    }

    /// <summary>报告开头的“评估口径”：把测试负载、场景假设、使用强度和主场景分开写清楚。</summary>
    private static string ScopeSection(ServiceAssessment a, IReadOnlyList<ScenarioCapacity> scenarios)
    {
        var sb = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("四、评估口径", "4. Assessment Methodology"))
            .Append("</h2>");
        sb.Append("<div class=\"cards\">")
            .Append(Card(Loc.T("测试负载", "Test Load"), string.IsNullOrWhiteSpace(a.TestLoadName) ? Loc.T("未记录", "Not recorded") : a.TestLoadName, "",
                Loc.F("约 {0} 输入 / {1} 输出上限；只用于测量服务能力", "≈ {0} input / {1} output cap; used only to measure service capability",
                    Num0(a.TestInputTokens), Num0(a.TestMaxTokens))))
            .Append(Card(Loc.T("缓存口径", "Cache Mode"), ShortCacheMode(a.CacheMode), "",
                a.CacheHitRate > 0
                    ? Loc.F("按命中率 {0} 折算", "Scaled by hit rate {0}", Pct(a.CacheHitRate * 100, 0))
                    : Loc.T("本次实测缓存条件", "Cache condition during this measurement")))
            .Append(Card(Loc.T("使用强度", "Usage Intensity"), Loc.T("自动三档", "Auto (3 levels)"), "",
                Loc.T("轻量 0.6× / 日常 1.0× / 重度 2.0×；不需要手动选择", "Light 0.6× / Daily 1.0× / Heavy 2.0×; no manual selection needed")))
            .Append(Card(Loc.T("自动推演", "Auto Projection"), Loc.F("{0} 场景 × 3 强度", "{0} scenarios × 3 intensities", scenarios.Count), "",
                Loc.T("另给 100 / 500 / 1000 / 2000 人的达标表；不再要求选报告主场景", "Also provides attainment tables for 100 / 500 / 1000 / 2000 users; no primary scenario selection required")))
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
                    $"<td>{(s.PrefillMatched ? Loc.T("匹配", "Matched") : "<span class=\"tag-muted\">" + Loc.T("未匹配", "Not matched") + "</span>")}</td>",
                };
            });
            sb.Append("<h3>").Append(Loc.T("场景假设与 prefill 匹配", "Scenario Assumptions & Prefill Matching")).Append("</h3>");
            sb.Append(Table(
                new[]
                {
                    Loc.T("场景", "Scenario"),
                    "~" + Loc.T("场景输入 / 输出", "Scenario Input / Output"),
                    "~" + Loc.T("请求时长", "Request Duration"),
                    "~" + Loc.T("基准 RPM", "Base RPM"),
                    "~" + Loc.T("强度后 RPM", "Intensity-Adjusted RPM"),
                    "~" + Loc.T("≈活跃请求/日", "≈Active Requests/Day"),
                    "~α / β",
                    "~" + Loc.T("测试负载输入", "Test Load Input"),
                    "prefill",
                },
                rows, "scene-table"));
            sb.Append("<p class=\"note-line\">").Append(Loc.T(
                "场景是业务假设，不是逐场景实测。测试负载只决定本次实测能力；prefill 仅在场景输入与测试负载输入接近时参与折算，未匹配场景只用 RPM、TPM、并发、decode 四项。 使用强度自动跑三档：轻量 0.6× / 日常 1.0× / 重度 2.0×；“≈活跃请求/日”按 8 小时工作制折算。",
                "Scenarios are business assumptions, not per-scenario measurements. The test load determines only the measured capability of this run; prefill is included in the estimate only when the scenario input is close to the test load input, and unmatched scenarios use only the four limits: RPM, TPM, concurrency and decode. Usage intensity automatically runs three levels: Light 0.6× / Daily 1.0× / Heavy 2.0×; “≈Active Requests/Day” assumes an 8-hour workday."))
                .Append("</p>");
        }

        sb.Append("<h3>").Append(Loc.T("怎么折算", "How the Conversion Works")).Append("</h3>");
        sb.Append("<ul class=\"findings\">" +
                  "<li><b>" + Loc.T("每注册用户 RPM", "RPM per Registered User") + "</b> = " +
                  Loc.T("活跃人均 RPM × 使用强度倍率（轻量 0.6× / 日常 1.0× / 重度 2.0×）× α × β。",
                        "Active RPM per user × usage intensity factor (Light 0.6× / Daily 1.0× / Heavy 2.0×) × α × β.") + "</li>" +
                  "<li><b>" + Loc.T("每注册用户 TPM / 并发", "TPM / Concurrency per Registered User") + "</b> " +
                  Loc.T("由该 RPM 和单请求输入/输出、请求时长推导。",
                        "is derived from that RPM together with per-request input/output and request duration.") + "</li>" +
                  "<li><b>" + Loc.T("可服务人数", "Serviceable Users") + "</b> = " +
                  Loc.T("RPM、TPM、并发、prefill、decode 五项上限取最小；瓶颈列会标出来源。",
                        "the minimum of the five limits: RPM, TPM, concurrency, prefill and decode; the bottleneck column shows the source.") + "</li>" +
                  "<li><b>" + Loc.T("报告不再要求选主场景", "No primary scenario selection") + "</b>" +
                  Loc.T("：自动取日常强度下可服务人数最少的场景作为“最紧场景”。",
                        ": the scenario with the fewest serviceable users at Daily intensity is automatically taken as the “tightest scenario”.") + "</li>" +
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
                sb.Append(Loc.F(
                    "实测输入 {0} tok/s，占本次 token 流量的 {1}；输入侧消化了更多 token，输入较长的场景里 prefill 通常更早逼近容量上限，表现为首 Token 变慢、排队上升。",
                    "Measured input {0} tok/s, {1} of the token traffic in this run; the input side consumed more tokens, so in input-heavy scenarios prefill usually approaches the capacity limit earlier, manifesting as slower TTFT and growing queues.",
                    Num(iv), Pct(inputShare * 100, 1)));
            }
            else
            {
                sb.Append(Loc.F(
                    "实测输出 {0} tok/s，占本次 token 流量的 {1}；输出侧消化了更多 token，长输出场景里 decode 通常更早逼近容量上限，表现为单流生成速率下降或请求长时间占用。",
                    "Measured output {0} tok/s, {1} of the token traffic in this run; the output side consumed more tokens, so in long-output scenarios decode usually approaches the capacity limit earlier, manifesting as lower single-stream generation speed or long-held requests.",
                    Num(ov), Pct((1 - inputShare) * 100, 1)));
            }
        }
        else
        {
            sb.Append(Loc.T(
                "本次输入 / 输出 tok/s 至少缺一项，无法从流量占比直接判断 prefill 与 decode 谁先紧；请结合场景瓶颈列与实测 TPM 一起观察。",
                "At least one of input / output tok/s is missing, so it is not possible to tell directly from traffic share whether prefill or decode is the tighter constraint; review it together with the scenario bottleneck column and measured TPM."));
        }

        if (a.AvgInflight is double inflight && a.SafeConcurrency > 0 && inflight >= a.SafeConcurrency * 0.9)
            sb.Append(Loc.F(
                " 平均在途 {0} 路，已接近安全并发 {1} 路，此时并发更可能是先触顶的约束，排队会直接抬高首 Token 与请求时长。",
                " Average in-flight {0} streams, close to the safe concurrency of {1} streams; concurrency is more likely the first constraint to hit its ceiling here, and queuing directly increases TTFT and request duration.",
                Num(inflight), Num0(a.SafeConcurrency)));
        else if (a.AvgInflight is double inflight2)
            sb.Append(Loc.F(
                " 平均在途 {0} 路，低于安全并发 {1} 路，并发尚未吃满，先紧的约束更可能来自 token 流量或配额。",
                " Average in-flight {0} streams, below the safe concurrency of {1} streams; concurrency is not saturated, so the tighter constraint is more likely token traffic or quota.",
                Num(inflight2), Num0(a.SafeConcurrency)));

        if (!string.IsNullOrWhiteSpace(a.PrimaryBottleneck))
            sb.Append(Loc.F(" 本次评估给出的首要瓶颈：{0}。", " Primary bottleneck given by this assessment: {0}.", a.PrimaryBottleneck));

        sb.Append(Loc.T(" 以上为方向性解读，用于判断容量先被哪一侧消耗，不代表固定结论。",
            " This is a directional reading to indicate which side consumes capacity first; it is not a fixed conclusion."));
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
        <div class="hero">{ReportBrand.HeroHtml}<h1>{Loc.T("模型服务能力评估报告", "Model Service Capability Assessment Report")}</h1>
        <div class="sub"><b>{Esc(a.Model)}</b> · {Esc(a.Endpoint)}</div>
        <div class="meta">
        <span>{Loc.F("协议 {0}", "Protocol {0}", Esc(a.Protocol))}</span>
        <span>{Loc.F("采集时间 {0}", "Collected {0}", Esc(stamp))}</span>
        <span>{Loc.F("{0} 个测试档位", "{0} test tiers", Math.Max(0, a.LevelCount))}</span>
        <span>{Loc.F("{0} 个测试输入档", "{0} test input buckets", a.Buckets.Count)}</span>
        </div></div>
        """;

        // 一页结论
        var headline = string.IsNullOrWhiteSpace(a.Headline) ? Loc.T("本次评估未提供结论摘要。", "No summary was provided for this assessment.") : a.Headline;
        var bottleneck = string.IsNullOrWhiteSpace(a.PrimaryBottleneck) ? "—" : a.PrimaryBottleneck;

        var conclusion = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("一、一页结论", "1. One-Page Summary"))
            .Append("</h2>");
        conclusion.Append($"<div class=\"summary\"><div class=\"headline\">{Esc(headline)}</div>")
            .Append($"<p><b>{Loc.T("首要瓶颈：", "Primary Bottleneck:")}</b>{Esc(bottleneck)}</p></div>");
        conclusion.Append("<div class=\"cards\">")
            .Append(Card(Loc.T("目标人数", "Target Users"), a.TargetUsers > 0 ? Num0(a.TargetUsers) : Loc.T("自动", "Auto"), a.TargetUsers > 0 ? Loc.T("人", "users") : "",
                a.TargetUsers > 0
                    ? Loc.T("按该目标做缺口分析", "Gap analysis against this target")
                    : Loc.T("按 100 / 500 / 1000 / 2000 人生成达标表", "Attainment tables for 100 / 500 / 1000 / 2000 users")))
            .Append(Card(Loc.T("实测安全并发", "Measured Safe Concurrency"), Num0(a.SafeConcurrency), Loc.T("路", "streams"),
                Loc.F("{0}：实测健康档 {1} 路 × 安全系数 0.7", "{0}: measured healthy tier {1} streams × safety factor 0.7",
                    string.IsNullOrWhiteSpace(a.TestLoadName) ? Loc.T("主输入档", "Primary input bucket") : a.TestLoadName,
                    Num(a.HealthyConcurrency))))
            .Append(Card(Loc.T("缓存口径", "Cache Mode"), ShortCacheMode(a.CacheMode), "",
                a.CacheHitRate > 0
                    ? a.PrefillLimit is null
                        ? Loc.F("按命中率 {0} 设置，但本次 prefill 未匹配，未折算", "Hit rate {0} configured, but prefill was not matched in this run; not applied", Pct(a.CacheHitRate * 100, 0))
                        : Loc.F("按命中率 {0} 折算，有效 prefill ×{1}", "Scaled by hit rate {0}; effective prefill ×{1}", Pct(a.CacheHitRate * 100, 0), Num(a.CachePrefillMultiplier))
                    : a.CacheMode.Contains("内置", StringComparison.Ordinal)
                      || a.CacheMode.Contains("Built-in", StringComparison.OrdinalIgnoreCase)
                        ? Loc.T("按各场景内置命中率折算 prefill", "Prefill scaled by each scenario's built-in hit rate")
                        : Loc.T("关闭缓存或实测热缓存", "Cache disabled or measured hot cache")))
            .Append(Card(Loc.T("实测缓存命中", "Measured Cache Hit"), a.MeasuredCacheHitRate is double mh ? Pct(mh, 1) : Loc.T("未返回", "Not returned"), "",
                a.MeasuredCacheHitRate is null
                    ? Loc.T("本次响应未携带 cached tokens 字段", "Responses in this run did not include the cached tokens field")
                    : Loc.T("来自供应商 usage 的缓存命中统计", "Cache hit statistics from the provider usage")))
            .Append("</div>");
        conclusion.Append("<p class=\"note-line\"><b>")
            .Append(Loc.T("安全并发怎么来的：", "How Safe Concurrency Is Derived:"))
            .Append("</b>")
            .Append(Esc(a.SafeConcurrencyBasis))
            .Append(Loc.F(" 实测安全并发 {0} 路；", " Measured safe concurrency {0} streams; ", Num0(a.SafeConcurrency)))
            .Append(Loc.T("逐档成功率、限流、时延与单流速度见第三节的阶梯实测表。",
                "per-tier success rate, throttling, latency and single-stream speed are shown in the ladder table in Section 3."))
            .Append("</p>");

        if (scenarios.Count > 0)
        {
            conclusion.Append("<h3>").Append(Loc.T("各场景可服务人数", "Serviceable Users by Scenario")).Append("</h3><div class=\"cards cards-4\">");
            foreach (var s in scenarios)
            {
                var detail = Loc.F("每注册用户 {0} TPM · {1} RPM", "{0} TPM · {1} RPM per registered user",
                                   Num0(s.RequiredTpmPerRegistered), Num(s.RequiredRpmPerRegistered)) +
                             (string.IsNullOrWhiteSpace(s.Bottleneck)
                                 ? ""
                                 : Loc.F(" · 瓶颈：{0}", " · Bottleneck: {0}", s.Bottleneck) +
                                   (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : Loc.F("（{0}）", " ({0})", s.BottleneckSource))) +
                             (s.TargetUsers > 0
                                 ? Loc.F(" · 目标 {0} 人需 {1} RPM / {2} 路", " · Target {0} users need {1} RPM / {2} streams",
                                     Num0(s.TargetUsers), Num0(s.TargetRpm), Num(s.TargetConcurrency))
                                 : "");
                var verified = s.MaxRegisteredUsers > 0;
                conclusion.Append(Card(ScenarioName(s),
                    verified ? $"{Cust(s.MaxRegisteredUsers)} / {Cust(s.MaxActiveUsers)}" : Loc.T("未验证", "Not verified"),
                    verified ? Loc.T("注册 / 活跃", "Registered / Active") : "",
                    verified ? detail : Loc.T("场景输入与已测输入档不是同一量级，需补测对应输入档",
                        "Scenario input is not the same order of magnitude as the measured input bucket; the matching input bucket must be tested")));
            }
            conclusion.Append("</div>");
            conclusion.Append("<p class=\"note-line\">").Append(Loc.F(
                "人数按“注册用户”为主口径，括号内为忙时活跃人数；目标 {0} 人，使用强度「{1}」（×{2:0.0}）。α / β 为场景假设，实际受业务分布影响；结论不是承诺值。",
                "User counts use “registered users” as the primary basis, with peak-hour active users in parentheses; target {0} users, usage intensity “{1}” (×{2:0.0}). α / β are scenario assumptions and actual results depend on traffic distribution; the conclusion is not a commitment.",
                Num0(a.TargetUsers), Esc(a.UsageIntensity), a.UsageIntensityFactor)).Append("</p>");
        }
        else
        {
            conclusion.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次评估未提供人员场景画像，因此不展示可服务人数。",
                    "This assessment did not provide a user scenario profile, so serviceable user counts are not shown."))
                .Append("</p>");
        }
        conclusion.Append("</div>");

        // 服务容量与场景
        var sceneSection = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("五、按场景折算的可服务人数", "5. Serviceable Users by Scenario"))
            .Append("</h2>");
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
                $"<td>{Esc(s.Bottleneck)}{(string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : $"<br><span class=\"tag-muted\">{Esc(s.BottleneckSource)}</span>")}{(s.PrefillMatched ? "" : "<br><span class=\"tag-muted\">" + Loc.T("prefill 未匹配", "prefill not matched") + "</span>")}</td>",
            });

            sceneSection.Append(Table(
                new[]
                {
                    Loc.T("场景", "Scenario"),
                    "~" + Loc.T("活跃 RPM（基准 / 强度后）", "Active RPM (Base / Adjusted)"),
                    "~α / β",
                    "~" + Loc.T("输入 / 输出 token", "Input / Output Tokens"),
                    "~" + Loc.T("请求时长", "Request Duration"),
                    "~" + Loc.T("每注册用户 TPM", "TPM per Registered User"),
                    "~" + Loc.T("每注册用户并发", "Concurrency per Registered User"),
                    Loc.T("可服务注册人数", "Serviceable Registered Users"),
                    "~" + Loc.T("忙时活跃人数", "Peak-Hour Active Users"),
                    Loc.T("瓶颈", "Bottleneck"),
                },
                sceneRows, "scene-table"));
            sceneSection.Append("<p class=\"note-line\">").Append(Loc.F(
                "按场景折算（非逐场景实测）：注册用户人均需求 = 活跃人均 RPM × 全局使用强度（×{0:0.0}）× 忙时活跃比例 α × 峰值系数 β；五项上限（RPM、TPM、并发、prefill、decode）取最小得到可服务注册人数。 瓶颈标注了是合同配额还是实测服务能力；目标人数达标表另列。",
                "Estimated by scenario (not measured per scenario): demand per registered user = active RPM per user × global usage intensity (×{0:0.0}) × peak-hour active ratio α × peak factor β; serviceable registered users is the minimum of the five limits (RPM, TPM, concurrency, prefill, decode). The bottleneck notes whether it is a contracted quota or measured service capability; target user attainment tables are listed separately.",
                a.UsageIntensityFactor)).Append("</p>");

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
                bandHeaders.Add(Loc.T("日常瓶颈", "Daily Bottleneck"));
                sceneSection.Append("<h3>").Append(Loc.T("可服务注册人数矩阵", "Serviceable Registered Users Matrix")).Append("</h3>");
                sceneSection.Append(Table(
                    new[] { Loc.T("场景", "Scenario") }.Concat(bandHeaders).ToArray(),
                    matrixRows, "scene-table"));
                sceneSection.Append("<p class=\"note-line\">").Append(Loc.T(
                    "自动推演：每个场景 × 轻量 / 日常 / 重度三档，取 RPM、TPM、并发、prefill、decode 五项上限的最小值。数值为可服务注册人数，忙时活跃人数 = 注册人数 × α。",
                    "Auto projection: for each scenario × Light / Daily / Heavy level, take the minimum of the five limits: RPM, TPM, concurrency, prefill and decode. Values are serviceable registered users; peak-hour active users = registered users × α."))
                    .Append("</p>");
            }

            var targetRows = scenarios.Select(s =>
            {
                var cells = a.TargetBands.Select(t =>
                {
                    var enough = s.MaxRegisteredUsers >= t * 0.95;
                    var gap = s.MaxRegisteredUsers > 0 ? t / s.MaxRegisteredUsers : 0;
                    return enough
                        ? "<td class=\"num\">" + Loc.T("满足", "Met") + "</td>"
                        : $"<td class=\"num\"><span class=\"tag-muted\">" + Loc.F("不足 {0}", "Short {0}", RatioText(gap)) + "</span></td>";
                }).ToList();
                var row = new List<string> { $"<td><b>{Esc(ScenarioName(s))}</b></td>" };
                row.AddRange(cells);
                row.Add($"<td>{Esc(s.Bottleneck)}</td>");
                return row.ToArray();
            });
            var targetHeaders = a.TargetBands.Select(t => "~" + Loc.F("{0:N0} 人", "{0:N0} users", t)).ToList();
            targetHeaders.Add(Loc.T("日常瓶颈", "Daily Bottleneck"));
            sceneSection.Append("<h3>").Append(Loc.T("目标人数达标表（日常强度）", "Target User Attainment Table (Daily Intensity)")).Append("</h3>");
            sceneSection.Append(Table(
                new[] { Loc.T("场景", "Scenario") }.Concat(targetHeaders).ToArray(),
                targetRows, "scene-table"));
            sceneSection.Append("<p class=\"note-line\">").Append(Loc.T(
                "“不足 2.1×”表示当前容量约为目标的 1/2.1，需要把瓶颈提升约 2.1 倍；目标人数只用于达标判断，不参与容量本身。",
                "“Short 2.1×” means current capacity is about 1/2.1 of the target, so the bottleneck needs roughly a 2.1× increase; target user counts are used only for attainment checks and do not affect capacity itself."))
                .Append("</p>");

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
                sceneSection.Append("<h3>").Append(Loc.T("缓存命中率折算", "Cache Hit Rate Adjustment")).Append("</h3>");
                sceneSection.Append(Table(
                    new[]
                    {
                        Loc.T("场景", "Scenario"),
                        "~" + Loc.T("冷缓存注册人数", "Cold-Cache Registered Users"),
                        "~" + Loc.T("按命中率注册人数", "Hit-Rate Adjusted Users"),
                        "~" + Loc.T("提升", "Lift"),
                    },
                    cacheRows, "scene-table"));
                sceneSection.Append("<p class=\"note-line\">")
                    .Append(Loc.F("按生产命中率 {0} 折算；", "Scaled by production hit rate {0}; ", Pct(a.CacheHitRate * 100, 0)))
                    .Append(Loc.F("有效 prefill 需求 = 冷缓存需求 × ((1 - 命中率) + 命中率 × {0:0.0})。",
                        "effective prefill demand = cold-cache demand × ((1 - hit rate) + hit rate × {0:0.0}).", a.CacheReadCost))
                    .Append(Loc.T(" 这里只折算 prefill；如果瓶颈是并发、decode 或 RPM，人数不会因为缓存而提升。 缓存读仍可能计入 TPM/账单，实际容量以供应商计费口径为准。",
                        " Only prefill is adjusted here; if the bottleneck is concurrency, decode or RPM, user counts do not increase because of caching. Cache reads may still count toward TPM/billing; actual capacity is subject to the provider's billing rules."))
                    .Append("</p>");
            }
        }
        else
        {
            sceneSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次评估未提供人员场景画像，暂无场景容量折算。",
                    "This assessment did not provide a user scenario profile, so no scenario capacity estimates are available."))
                .Append("</p>");
        }
        sceneSection.Append("</div>");

        // 用户体验
        var ttftP50 = Explain(a, new[] { "TTFT P50", "TTFT", "首TokenP50" },
            Loc.T("首 Token 更慢：排队或 prefill 更久，交互体感变差，长上下文和高并发时更明显。",
                  "Slower TTFT: longer queuing or prefill makes interaction feel worse, more noticeably with long contexts and high concurrency."),
            Loc.T("首 Token 更快；但过低也可能来自极短输入或缓存命中，需结合输入规模解读。",
                  "Faster TTFT; however, very low values may come from extremely short inputs or cache hits, so interpret together with input size."));
        var ttftP95 = Explain(a, new[] { "TTFT P95", "首TokenP95" },
            Loc.T("长尾等待明显：少量用户会明显感到卡顿，常见于排队、重试或突发流量。",
                  "Noticeable tail latency: a few users experience clear stutters, typically from queuing, retries or traffic bursts."),
            Loc.T("长尾更收敛：整体体验更稳定，少数慢请求的影响更小。",
                  "Tighter tail: overall experience is more stable and a few slow requests matter less."));
        var tpotP50 = Explain(a, new[] { "TPOT P50", "TPOT", "每Token间隔" },
            Loc.T("每个输出 token 间隔更长：长回答整体更慢，通常是解码受限或并发抢占。",
                  "Longer per-output-token interval: long responses are slower overall, usually due to limited decoding capacity or concurrency contention."),
            Loc.T("解码更快：长输出更流畅，同样的输出量耗时更短。",
                  "Faster decoding: long outputs stream more smoothly and take less time for the same output volume."));
        var tpsP50 = Explain(a, new[] { "单流TPS P50", "TPS P50", "单流吞吐", "SingleStreamTpsP50" },
            Loc.T("单路生成更快：单用户长文输出体验更好。",
                  "Faster single-stream generation: better experience for a single user producing long output."),
            Loc.T("单路生成更慢：长文输出耗时增加，解码能力受限或资源被并发分流。",
                  "Slower single-stream generation: long outputs take more time; decoding capacity is limited or resources are shared with concurrency."));
        var tpsP95 = Explain(a, new[] { "单流TPS P95", "TPS P95", "SingleStreamTpsP95" },
            Loc.T("部分请求生成偏快，但长尾里仍可能有慢请求，需结合 P95 与 P50 的差距看抖动。",
                  "Some requests generate faster, but slow requests may remain in the tail; check jitter by comparing P95 with P50."),
            Loc.T("生成速率的长尾偏低：少量请求明显变慢，通常是排队或降级导致。",
                  "Slow tail of generation rate: a few requests are noticeably slower, usually due to queuing or degradation."));
        var errRate = Explain(a, new[] { "错误率", "ErrorRate" },
            Loc.T("可用性下降：需排查网关、上游服务或容量是否触顶。",
                  "Lower availability: check the gateway, upstream service or whether capacity has been reached."),
            Loc.T("请求更稳定：失败请求占比更低，重试与用户感知的失败更少。",
                  "More stable requests: fewer failed requests and fewer retries and user-visible failures."));
        var throttled = Explain(a, new[] { "429", "限流", "Throttled" },
            Loc.T("触发限流的次数变多：请求速率或并发超过了允许范围，客户端需要退避重试。",
                  "More throttling: request rate or concurrency exceeded the allowed range; clients need backoff and retry."),
            Loc.T("限流更少：请求节奏在允许范围内，说明当前负载未频繁触达配额。",
                  "Less throttling: request pacing is within the allowed range, indicating the current load does not frequently reach the quota."));
        var uxRows = new[]
        {
            new[]
            {
                "<td><b>TTFT P50</b><br><span class=\"tag-muted\">" + Loc.T("首 Token 中位时延", "Median TTFT") + "</span></td>",
                $"<td class=\"num\">{Num(a.TtftP50)} ms</td>",
                $"<td>{Esc(ttftP50.High)}</td>",
                $"<td>{Esc(ttftP50.Low)}</td>",
            },
            new[]
            {
                "<td><b>TTFT P90</b><br><span class=\"tag-muted\">" + Loc.T("首 Token 生产常用尾延迟", "Common production tail TTFT") + "</span></td>",
                $"<td class=\"num\">{Num(a.TtftP90)} ms</td>",
                $"<td>{Esc(ttftP95.High)}</td>",
                $"<td>{Esc(ttftP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>TTFT P95</b><br><span class=\"tag-muted\">" + Loc.T("首 Token 长尾时延", "Long-tail TTFT") + "</span></td>",
                $"<td class=\"num\">{Num(a.TtftP95)} ms</td>",
                $"<td>{Esc(ttftP95.High)}</td>",
                $"<td>{Esc(ttftP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>TPOT P50</b><br><span class=\"tag-muted\">" + Loc.T("每输出 token 间隔", "Time per output token") + "</span></td>",
                $"<td class=\"num\">{Num(a.TpotP50)} ms</td>",
                $"<td>{Esc(tpotP50.High)}</td>",
                $"<td>{Esc(tpotP50.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("单流 TPS P50", "Single-Stream TPS P50") + "</b><br><span class=\"tag-muted\">" +
                Loc.F("在 {0} 路并发下测得的单请求生成速率", "Per-request generation rate measured at {0} concurrent streams", Num(a.MeasuredConcurrency)) + "</span></td>",
                $"<td class=\"num\">{Num(a.SingleStreamTpsP50)} tok/s</td>",
                $"<td>{Esc(tpsP50.High)}</td>",
                $"<td>{Esc(tpsP50.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("单流 TPS P95", "Single-Stream TPS P95") + "</b><br><span class=\"tag-muted\">" +
                Loc.F("在 {0} 路并发下的单请求生成速率长尾", "Long-tail per-request generation rate at {0} concurrent streams", Num(a.MeasuredConcurrency)) + "</span></td>",
                $"<td class=\"num\">{Num(a.SingleStreamTpsP95)} tok/s</td>",
                $"<td>{Esc(tpsP95.High)}</td>",
                $"<td>{Esc(tpsP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("错误率", "Error Rate") + "</b><br><span class=\"tag-muted\">" + Loc.T("失败请求占比", "Share of failed requests") + "</span></td>",
                $"<td class=\"num\">{Pct(a.ErrorRate)}</td>",
                $"<td>{Esc(errRate.High)}</td>",
                $"<td>{Esc(errRate.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("429 限流", "429 Throttling") + "</b><br><span class=\"tag-muted\">" + Loc.T("被拒绝的请求次数", "Number of rejected requests") + "</span></td>",
                $"<td class=\"num\">{Loc.F("{0} 次", "{0} times", Num0(a.Throttled))}</td>",
                $"<td>{Esc(throttled.High)}</td>",
                $"<td>{Esc(throttled.Low)}</td>",
            },
        };

        var uxSection = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("六、用户体验", "6. User Experience"))
            .Append("</h2>");
        uxSection.Append("<p class=\"note-line\">")
            .Append(Loc.T("数值为本次采集的快照，高 / 低的含义用于辅助解读方向，不代表通过或不通过的判断。",
                "Values are snapshots from this run; the meaning of higher / lower is to help interpret direction and does not represent a pass/fail judgment."))
            .Append("</p>");
        uxSection.Append(Table(new[]
        {
            Loc.T("指标", "Metric"),
            "~" + Loc.T("数值", "Value"),
            Loc.T("高了意味着", "Higher Means"),
            Loc.T("低了意味着", "Lower Means"),
        }, uxRows));

        var strict = a.Strict;
        if (strict is not null)
        {
            var strictRows = new[]
            {
                new[] { "<td>Time to Second Token</td>", $"<td class=\"num\">{Num(strict.TtstP50)} ms</td>", $"<td class=\"num\">{Num(strict.TtstP90)} ms</td>", $"<td class=\"num\">{Num(strict.TtstP99)} ms</td>", "<td>" + Loc.T("首 token 到第二 token 的间隔", "Interval from first token to second token") + "</td>" },
                new[] { "<td>Time to First Output Token</td>", $"<td class=\"num\">{Num(strict.TtfaP50)} ms</td>", $"<td class=\"num\">{Num(strict.TtfaP90)} ms</td>", $"<td class=\"num\">{Num(strict.TtfaP99)} ms</td>", "<td>" + Loc.T("首个可见正文 token；与 TTFT 分开", "First visible output token; tracked separately from TTFT") + "</td>" },
                new[] { "<td>Request Latency</td>", $"<td class=\"num\">{Num(strict.LatencyP50)} ms</td>", $"<td class=\"num\">{Num(strict.LatencyP90)} ms</td>", $"<td class=\"num\">{Num(strict.LatencyP99)} ms</td>", "<td>" + Loc.T("端到端请求耗时（含失败请求）", "End-to-end request latency (including failed requests)") + "</td>" },
                new[] { "<td>Decode Duration</td>", $"<td class=\"num\">{Num(strict.DecodeDurationP50)} ms</td>", $"<td class=\"num\">{Num(strict.DecodeDurationP90)} ms</td>", $"<td class=\"num\">{Num(strict.DecodeDurationP99)} ms</td>", "<td>" + Loc.T("总耗时减 TTFT；成功请求", "Total latency minus TTFT; successful requests") + "</td>" },
                new[] { "<td>Full Decode Duration</td>", $"<td class=\"num\">{Num(strict.FullDecodeDurationP50)} ms</td>", $"<td class=\"num\">{Num(strict.FullDecodeDurationP90)} ms</td>", $"<td class=\"num\">{Num(strict.FullDecodeDurationP99)} ms</td>", "<td>" + Loc.T("总耗时减首个可见输出 token；成功请求", "Total latency minus first visible output token; successful requests") + "</td>" },
                new[] { "<td>Inter Token Latency</td>", $"<td class=\"num\">{Num(strict.ItlP50)} ms</td>", $"<td class=\"num\">{Num(strict.ItlP90)} ms</td>", $"<td class=\"num\">{Num(strict.ItlP99)} ms</td>", "<td>" + Loc.T("单请求 token 间隔", "Per-request inter-token interval") + "</td>" },
                new[] { "<td>" + Loc.T("E2E 单用户输出吞吐", "E2E Single-User Output Throughput") + "</td>", $"<td class=\"num\">{Num(strict.E2eTpsP50)} tok/s</td>", $"<td class=\"num\">{Num(strict.E2eTpsP90)} tok/s</td>", $"<td class=\"num\">{Num(strict.E2eTpsP99)} tok/s</td>", "<td>" + Loc.T("输出 token ÷ 总请求耗时", "Output tokens ÷ total request latency") + "</td>" },
                new[] { "<td>" + Loc.T("Full-Response 单用户吞吐", "Full-Response Single-User Throughput") + "</td>", $"<td class=\"num\">{Num(strict.FullResponseTpsP50)} tok/s</td>", $"<td class=\"num\">{Num(strict.FullResponseTpsP90)} tok/s</td>", $"<td class=\"num\">{Num(strict.FullResponseTpsP99)} tok/s</td>", "<td>" + Loc.T("输出 token ÷（总耗时 - 首个可见输出 token）", "Output tokens ÷ (total latency − first visible output token)") + "</td>" },
                new[] { "<td>Error-adjusted Request Latency</td>", $"<td class=\"num\">{Num(strict.SuccessLatencyP50)} ms</td>", $"<td class=\"num\">{Num(strict.SuccessLatencyP90)} ms</td>", $"<td class=\"num\">{Num(strict.SuccessLatencyP99)} ms</td>", "<td>" + Loc.T("只统计成功请求；与原始值对比", "Successful requests only; compare with the raw value") + "</td>" },
            };
            var selectedSnapshot = a.LevelSnapshots.FirstOrDefault(s => s.IsSelected);
            if (selectedSnapshot is not null)
            {
                var errorRate = selectedSnapshot.Planned > 0
                    ? 100.0 * (selectedSnapshot.Planned - selectedSnapshot.Success) / selectedSnapshot.Planned
                    : 0;
                uxSection.Append("<p class=\"note-line\">")
                    .Append(Loc.F("选用档：请求 {0}，成功 {1}，失败 {2}，错误率 {3}。",
                        "Selected tier: {0} requests, {1} succeeded, {2} failed, error rate {3}.",
                        Num0(selectedSnapshot.Planned), Num0(selectedSnapshot.Success),
                        Num0(selectedSnapshot.Planned - selectedSnapshot.Success), Pct(errorRate, 2)))
                    .Append("</p>");
            }
            uxSection.Append("<h3>").Append(Loc.T("严格分位指标（NVIDIA GenAI-Perf / AIPerf 兼容口径）",
                "Strict Percentile Metrics (NVIDIA GenAI-Perf / AIPerf Compatible)")).Append("</h3>");
            uxSection.Append(Table(new[]
            {
                Loc.T("指标", "Metric"),
                "~P50", "~P90", "~P99",
                Loc.T("说明", "Note"),
            }, strictRows, "scene-table"));
            uxSection.Append("<p class=\"note-line\">")
                .Append(Loc.F(
                    "Request Latency min / max / std：{0} / {1} / {2} ms；TTFT min / max / std：{3} / {4} / {5} ms；输出长度 P50/P90/P99/Max/std：{6} / {7} / {8} / {9} / {10} token。 Error-adjusted 只统计成功请求；原始 Request Latency 含失败请求，两者差距大时说明失败请求返回很快、把原始分位数拉低了。",
                    "Request Latency min / max / std: {0} / {1} / {2} ms; TTFT min / max / std: {3} / {4} / {5} ms; Output length P50/P90/P99/Max/std: {6} / {7} / {8} / {9} / {10} tokens. Error-adjusted counts successful requests only; raw Request Latency includes failed requests, so a large gap means failed requests returned very quickly and pulled the raw percentiles down.",
                    Num(strict.LatencyMin), Num(strict.LatencyMax), Num(strict.LatencyStd),
                    Num(strict.TtftMin), Num(strict.TtftMax), Num(strict.TtftStd),
                    Num0(a.OutputLenP50), Num0(a.OutputLenP90), Num0(a.OutputLenP99), Num0(a.OutputLenMax), Num(strict.OutputLenStd)))
                .Append("</p>");
        }

        uxSection.Append("</div>");

        var ladderSection = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("三、阶梯实测与安全并发口径", "3. Ladder Measurements & Safe Concurrency Basis"))
            .Append("</h2>");
        var ladderBuckets = a.Buckets.Where(b => b.Snapshots.Count > 0).ToList();
        if (ladderBuckets.Count > 0)
        {
            var primaryBucket = ladderBuckets.FirstOrDefault(b => b.Name == a.TestLoadName)
                                ?? ladderBuckets.FirstOrDefault(b => b.Key == "32k")
                                ?? ladderBuckets[0];
            ladderSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("每个已选输入档独立从 1 路爬坡；点击输入档展开该档的完整阶梯。",
                    "Each selected input bucket ramps independently from 1 stream; click an input bucket to expand its full ladder."))
                .Append("</p>");
            foreach (var bucket in ladderBuckets)
            {
                var levelsText = string.Join(" / ", bucket.Levels
                    .OrderBy(l => l.Concurrency)
                    .Select(l => Num0(l.Concurrency)));
                var open = ReferenceEquals(bucket, primaryBucket) || bucket.Key == primaryBucket.Key ? " open" : "";
                ladderSection.Append($"<details class=\"fold ladder-fold\"{open}>")
                    .Append("<summary><b>").Append(Esc(bucket.Name)).Append("</b>")
                    .Append("<span class=\"fold-sub\">")
                    .Append(Loc.F("约 {0} 输入 · 已测 {1} 路（{2} 档）", "≈ {0} input · Tested {1} streams ({2} tiers)",
                        Num0(bucket.InputTokens), levelsText, bucket.Levels.Count))
                    .Append(Loc.F(" · 健康档 {0} 路 · 安全并发 {1} 路", " · Healthy tier {0} streams · Safe concurrency {1} streams",
                        Num0(bucket.LastHealthy?.Concurrency), Num0(bucket.SafeConcurrency)))
                    .Append("</span></summary>");
                ladderSection.Append(LadderTable(bucket.Snapshots));
                ladderSection.Append("</details>");
            }
            ladderSection.Append("<p class=\"note-line\">")
                .Append(Loc.T(
                    "安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；配额探测建议值仅作参考，不直接压容量。 “单流速度变化”以该输入档最低的可用样本档位为基准，用于观察加压后是否出现性能衰减；没有限流不代表没有衰减，需结合该列与 TTFT 一起看。 SLO：TTFT ≤ 2,000 ms；达标率 = TTFT≤SLO 的成功请求 ÷ 成功请求；严重超 SLO = 达标率 <50%，超 SLO = 达标率 <95%。 安全并发是规划余量，不是接口的硬性上限。",
                    "Safe concurrency = highest tier with “no throttling and success rate ≥99%” × 0.7; quota-probe suggestions are for reference only and do not directly define capacity. “Single-Stream Speed Change” is measured against the lowest usable sample tier of the input bucket to observe performance degradation under load; no throttling does not mean no degradation, so read it together with TTFT. SLO: TTFT ≤ 2,000 ms; attainment rate = successful requests with TTFT≤SLO ÷ successful requests; severe SLO breach = attainment rate <50%, SLO breach = attainment rate <95%. Safe concurrency is a planning margin, not a hard API limit."))
                .Append("</p>");
        }
        else if (a.LevelSnapshots.Count > 0)
        {
            ladderSection.Append(LadderTable(a.LevelSnapshots));
            ladderSection.Append("<p class=\"note-line\">")
                .Append(Loc.T(
                    "安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；安全并发是规划余量，不是接口的硬性上限。",
                    "Safe concurrency = highest tier with “no throttling and success rate ≥99%” × 0.7; safe concurrency is a planning margin, not a hard API limit."))
                .Append("</p>");
        }
        else
        {
            ladderSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次没有可展示的阶梯档位明细。", "No ladder tier details are available for this run."))
                .Append("</p>");
        }
        ladderSection.Append("</div>");


        // 资源与瓶颈
        var resource = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("七、资源与瓶颈", "7. Resources & Bottlenecks"))
            .Append("</h2>");
        resource.Append("<div class=\"cards\">")
            .Append(Card(Loc.T("实测输入 tok/s", "Measured Input tok/s"), Num(a.MeasuredInputTps), "tok/s",
                Loc.T("平均口径：输入 token ÷ 总请求耗时", "Average basis: input tokens ÷ total request latency")))
            .Append(Card(Loc.T("实测输出 tok/s", "Measured Output tok/s"), Num(a.MeasuredOutputTps), "tok/s",
                Loc.T("平均口径：输出 token ÷ 总请求耗时", "Average basis: output tokens ÷ total request latency")))
            .Append(Card(Loc.T("实测输入能力", "Measured Input Capacity"), Num0(a.PrefillCapacityTps), "tok/s",
                Loc.T("本次压测实测输入吞吐", "Measured input throughput in this load test")))
            .Append(Card(Loc.T("实测输出能力", "Measured Output Capacity"), Num0(a.DecodeCapacityTps), "tok/s",
                Loc.T("本次压测实测输出吞吐", "Measured output throughput in this load test")))
            .Append(Card(Loc.T("平均输入 / 输出", "Avg Input / Output"), $"{Num0(a.AvgInputTokens)} / {Num0(a.AvgOutputTokens)}",
                Loc.T("token/请求", "token/request"),
                a.InputTokensEstimated
                    ? Loc.T("供应商 usage 异常，输入按本次负载估算", "Provider usage anomaly; input estimated from this test load")
                    : Loc.T("本次实测单请求平均 token", "Measured average tokens per request")))
            .Append(Card(Loc.T("输出长度 P50 / P90 / P99", "Output Length P50 / P90 / P99"),
                $"{Num0(a.OutputLenP50)} / {Num0(a.OutputLenP90)} / {Num0(a.OutputLenP99)}", "token",
                Loc.F("最大 {0}；用于观察随机输出的长尾", "Max {0}; used to observe the tail of random output", Num0(a.OutputLenMax))))
            .Append(Card(Loc.T("prefill:decode 需求比", "prefill:decode Demand Ratio"), $"{Num(a.PrefillDecodeDemandRatio)}:1", "",
                Loc.T("输入吞吐 ÷ 输出吞吐", "Input throughput ÷ output throughput")))
            .Append(Card(Loc.T("缓存口径", "Cache Mode"), ShortCacheMode(a.CacheMode), "",
                Loc.T("本次评估的缓存条件", "Cache condition for this assessment")))
            .Append(Card(Loc.T("平均在途", "Avg In-Flight"), Num(a.AvgInflight), Loc.T("路", "streams"),
                Loc.T("采样窗口内同时进行中的请求数均值", "Mean number of simultaneous in-flight requests in the sampling window")))
            .Append(Card(Loc.T("请求时长 P90", "Request Duration P90"), Num(a.DurationP90), "ms",
                Loc.T("90% 请求的端到端耗时不超过该值", "90% of requests finish within this end-to-end latency")))
            .Append("</div>");

        resource.Append("<h3>").Append(Loc.T("实测吞吐", "Measured Throughput")).Append("</h3>");
        resource.Append(Table(new[]
        {
            Loc.T("口径", "Basis"),
            "~" + Loc.T("数值", "Value"),
            Loc.T("说明", "Note"),
        }, new[]
        {
            new[]
            {
                "<td>" + Loc.T("实测 RPM", "Measured RPM") + "</td>",
                $"<td class=\"num\">{Loc.F("{0} 次/分", "{0} req/min", Num0(a.MeasuredRpm))}</td>",
                "<td>" + Loc.T("本次采集期间每分钟成功请求数", "Successful requests per minute during this collection") + "</td>",
            },
            new[]
            {
                "<td>" + Loc.T("实测 TPM", "Measured TPM") + "</td>",
                $"<td class=\"num\">{Loc.F("{0} tok/分", "{0} tok/min", Num0(a.MeasuredTpm))}</td>",
                "<td>" + Loc.T("输入 + 输出的每分 token 吞吐", "Tokens per minute (input + output)") + "</td>",
            },
            new[]
            {
                "<td>" + Loc.T("实测输出 TPM", "Measured Output TPM") + "</td>",
                $"<td class=\"num\">{Loc.F("{0} tok/分", "{0} tok/min", Num0(a.MeasuredOutputTpm))}</td>",
                "<td>" + Loc.T("仅输出 token 的每分吞吐", "Output tokens per minute only") + "</td>",
            },
        }));

        var hasQuota = a.QuotaRpm is not null || a.QuotaTpm is not null || a.QuotaConcurrency is not null;
        resource.Append("<h3>").Append(Loc.T("配额快照", "Quota Snapshot")).Append("</h3>");
        if (hasQuota)
        {
            resource.Append(Table(new[]
            {
                Loc.T("配额项", "Quota Item"),
                "~" + Loc.T("数值", "Value"),
                Loc.T("说明", "Note"),
            }, new[]
            {
                new[]
                {
                    "<td>" + Loc.T("RPM 配额", "RPM Quota") + "</td>",
                    $"<td class=\"num\">{Loc.F("{0} 次/分", "{0} req/min", Num0(a.QuotaRpm))}</td>",
                    "<td>" + Loc.T("接口侧允许的每分钟请求上限", "API-side request limit per minute") + "</td>",
                },
                new[]
                {
                    "<td>" + Loc.T("TPM 配额", "TPM Quota") + "</td>",
                    $"<td class=\"num\">{Loc.F("{0} tok/分", "{0} tok/min", Num0(a.QuotaTpm))}</td>",
                    "<td>" + Loc.T("接口侧允许的每分钟 token 上限", "API-side token limit per minute") + "</td>",
                },
                new[]
                {
                    "<td>" + Loc.T("并发配额", "Concurrency Quota") + "</td>",
                    $"<td class=\"num\">{Loc.F("{0} 路", "{0} streams", Num0(a.QuotaConcurrency))}</td>",
                    "<td>" + Loc.T("接口侧允许的同时进行请求上限", "API-side limit on simultaneous in-flight requests") + "</td>",
                },
            }));
            resource.Append("<p class=\"note-line\">")
                .Append(Loc.T("配额快照为采集时读到的值，若接口未返回对应字段则显示 —。",
                    "Quota snapshot values are as read at collection time; — is shown if the API did not return the field."))
                .Append("</p>");
        }
        else
        {
            resource.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次未获取配额快照，以下判断仅基于实测吞吐与场景折算。",
                    "No quota snapshot was obtained in this run; the assessment below is based only on measured throughput and scenario estimates."))
                .Append("</p>");
        }

        resource.Append("<h3>").Append(Loc.T("prefill 与 decode 谁先紧", "Which Is Tighter: Prefill or Decode?"))
            .Append("</h3><div class=\"soft-note\">").Append(Esc(BottleneckReading(a))).Append("</div>");
        resource.Append("</div>");

        // 指标怎么读
        var metricSection = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("八、指标怎么读", "8. How to Read the Metrics"))
            .Append("</h2>");
        if (metrics.Count > 0)
        {
            metricSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("逐项列出本次评估涉及的指标、所在层、实测值与高 / 低的解读。数值为本次快照，仅用于理解方向。",
                    "Lists each metric involved in this assessment, its layer, measured value and the meaning of higher / lower. Values are snapshots from this run, for directional understanding only."))
                .Append("</p>");
            metricSection.Append(Table(new[]
            {
                Loc.T("层", "Layer"),
                Loc.T("指标", "Metric"),
                "~" + Loc.T("值", "Value"),
                Loc.T("高了意味着", "Higher Means"),
                Loc.T("低了意味着", "Lower Means"),
            }, metrics.Select(m => new[]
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
            metricSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次评估未提供指标说明明细；各指标的解读已在上文对应章节直接给出。",
                    "This assessment did not provide metric explanations; interpretations of each metric are given directly in the corresponding sections above."))
                .Append("</p>");
        }
        metricSection.Append("</div>");

        // 测试条件与边界
        var boundary = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("九、测试条件与边界", "9. Test Conditions & Limitations"))
            .Append("</h2>");
        boundary.Append("<h3>").Append(Loc.T("测试条件", "Test Conditions")).Append("</h3>");
        boundary.Append($"<p>{Esc(string.IsNullOrWhiteSpace(a.TestConditions) ? "—" : a.TestConditions)}</p>");
        if (!string.IsNullOrWhiteSpace(a.Warning))
            boundary.Append("<div class=\"soft-note\"><b>")
                .Append(Loc.T("需要注意：", "Note:"))
                .Append("</b>").Append(Esc(a.Warning)).Append("</div>");
        boundary.Append("<h3>").Append(Loc.T("结论边界", "Assessment Limitations")).Append("</h3><ul class=\"findings\">")
            .Append("<li><b>" + Loc.T("不做判定", "No Pass/Fail Judgment") + "</b>" +
                    Loc.T("：报告只呈现实测指标与容量折算，不做通过 / 不通过判定，也不做分级着色；是否满足业务要求由使用方结合自身标准判断。",
                          ": the report presents measured metrics and capacity estimates only; it makes no pass/fail judgment and applies no grading colors. Whether business requirements are met is left to the reader's own standards.") + "</li>")
            .Append("<li><b>" + Loc.T("不做对比排名", "No Cross-Comparison or Ranking") + "</b>" +
                    Loc.T("：不同端点、模型、输入规模与推理状态下的快照不能直接横向比较。",
                          ": snapshots from different endpoints, models, input sizes or reasoning states cannot be compared directly.") + "</li>")
            .Append("<li><b>" + Loc.T("聚焦服务侧", "Service-Side Focus") + "</b>" +
                    Loc.T("：结论只描述服务表现与人数折算，不包含设备侧指标，也不包含成本模型。",
                          ": conclusions describe service performance and user capacity estimates only; device-side metrics and cost models are not included.") + "</li>")
            .Append("<li><b>" + Loc.T("人数折算为假设值", "User Capacity Is an Estimate Based on Assumptions") + "</b>" +
                    Loc.T("：按给定人员场景画像折算，实际可服务量受忙时活跃比例、业务分布与请求长短变化影响。",
                          ": estimates are derived from the given user scenario profile; actual capacity is affected by peak-hour active ratios, traffic distribution and changes in request length.") + "</li>")
            .Append("<li><b>" + Loc.T("实测快照", "Measured Snapshot") + "</b>" +
                    Loc.T("：结果受网络、上游负载与配额策略影响，复测数值可能变化；关键结论建议多次采样后观察趋势。",
                          ": results are affected by network conditions, upstream load and quota policies, so re-tests may vary; for key conclusions, sample multiple times and observe trends.") + "</li>")
            .Append("</ul></div>");

        var bottleneckSection = new StringBuilder();
        if (a.BottleneckDetail is { } b)
        {
            bottleneckSection.Append("<div class=\"section\"><h2>")
                .Append(Loc.T("十、瓶颈与提升建议", "10. Bottlenecks & Recommendations"))
                .Append("</h2>");
            bottleneckSection.Append("<div class=\"cards\">")
                .Append(Card(Loc.T("瓶颈类型", "Bottleneck Type"), Esc(b.Kind), "", Esc(b.Source)))
                .Append(Card(Loc.T("当前", "Current"), Esc(b.CurrentValue), Esc(b.Unit),
                    Loc.T("本次评估的约束值", "Constraint value in this assessment")))
                .Append(Card(Loc.T("建议目标", "Suggested Target"), Esc(b.SuggestedTarget), "",
                    Loc.T("目标人数需要达到的容量", "Capacity required to reach the target users")))
                .Append("</div>");
            bottleneckSection.Append($"<p><b>{Loc.T("提升后预期：", "Expected After Improvement:")}</b>{Esc(b.ExpectedEffect)}</p>");
            bottleneckSection.Append($"<p><b>{Loc.T("怎么提升：", "How to Improve:")}</b>{Esc(b.Action)}</p>");
            bottleneckSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("提升到建议目标后，实际可服务人数仍受其他上限约束；以上为线性近似。",
                    "Even after reaching the suggested target, actual serviceable users remain constrained by other limits; the above is a linear approximation."))
                .Append("</p></div>");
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

        return Page(Loc.F("模型服务能力评估报告 · {0} · {1} · {2}", "Model Service Capability Assessment Report · {0} · {1} · {2}",
            a.Model, a.Endpoint, stamp), body, stamp);
    }

    // ------------------------------------------------------------------ Markdown

    public static string Markdown(ServiceAssessment a)
    {
        ArgumentNullException.ThrowIfNull(a);

        var stamp = a.At.ToString("yyyy-MM-dd HH:mm:ss");
        var scenarios = ScenariosOf(a);
        var metrics = MetricsOf(a);
        var sb = new StringBuilder();

        sb.AppendLine(Loc.F("# 模型服务能力评估报告 · {0} · {1}", "# Model Service Capability Assessment Report · {0} · {1}",
            MdText(a.Model), MdText(a.Endpoint))).AppendLine();
        sb.AppendLine(Loc.F("- **端点**：`{0}`", "- **Endpoint**: `{0}`", MdText(a.Endpoint)));
        sb.AppendLine(Loc.F("- **模型**：`{0}`", "- **Model**: `{0}`", MdText(a.Model)));
        sb.AppendLine(Loc.F("- **协议**：{0}", "- **Protocol**: {0}", MdText(a.Protocol)));
        sb.AppendLine(Loc.F("- **采集时间**：{0}", "- **Collected**: {0}", stamp));
        sb.AppendLine(Loc.F("- **测试档位**：{0} 个", "- **Test Tiers**: {0}", Math.Max(0, a.LevelCount))).AppendLine();

        // 评估口径
        sb.AppendLine(Loc.T("## 评估口径", "## Assessment Methodology")).AppendLine();
        sb.AppendLine(Loc.F(
            "- **测试负载**：{0}，约 {1} 输入 / {2} 输出上限；只用于测量服务能力",
            "- **Test Load**: {0}, ≈ {1} input / {2} output cap; used only to measure service capability",
            MdText(string.IsNullOrWhiteSpace(a.TestLoadName) ? Loc.T("未记录", "Not recorded") : a.TestLoadName),
            Num0(a.TestInputTokens), Num0(a.TestMaxTokens)));
        sb.AppendLine(Loc.F("- **缓存口径**：{0}", "- **Cache Mode**: {0}", MdText(CacheModeDisplay(a.CacheMode))));
        sb.AppendLine(Loc.T("- **使用强度**：自动三档（轻量 0.6× / 日常 1.0× / 重度 2.0×）",
            "- **Usage Intensity**: auto (3 levels: Light 0.6× / Daily 1.0× / Heavy 2.0×)")).AppendLine();
        if (scenarios.Count > 0)
        {
            sb.AppendLine(Loc.T(
                "| 场景 | 场景输入 / 输出 | 请求时长 | 基准 RPM | 强度后 RPM | ≈活跃请求/日 | α / β | 测试负载输入 | prefill |",
                "| Scenario | Scenario Input / Output | Request Duration | Base RPM | Intensity-Adjusted RPM | ≈Active Requests/Day | α / β | Test Load Input | prefill |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var s in scenarios)
            {
                var effectiveRpm = s.Scenario.ActiveUserRpm * a.UsageIntensityFactor;
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)} | {Num(s.Scenario.AvgRequestSeconds)} s | {Num(s.Scenario.ActiveUserRpm)} | {Num(effectiveRpm)} | {Num0(effectiveRpm * 8 * 60)} | {Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)} | {Num0(a.TestInputTokens)} | {(s.PrefillMatched ? Loc.T("匹配", "Matched") : Loc.T("未匹配", "Not matched"))} |");
            }
            sb.AppendLine();
            sb.AppendLine(Loc.T(
                "> 场景是业务假设，不是逐场景实测。测试负载只决定本次实测能力；prefill 仅在场景输入与测试负载输入接近时参与折算，未匹配场景只用 RPM、TPM、并发、decode 四项。使用强度自动跑轻量 0.6× / 日常 1.0× / 重度 2.0×，“≈活跃请求/日”按 8 小时折算。",
                "> Scenarios are business assumptions, not per-scenario measurements. The test load determines only the measured capability of this run; prefill is included in the estimate only when the scenario input is close to the test load input, and unmatched scenarios use only the four limits: RPM, TPM, concurrency and decode. Usage intensity automatically runs Light 0.6× / Daily 1.0× / Heavy 2.0×; “≈Active Requests/Day” assumes 8 hours.")).AppendLine();
        }

        // 一页结论
        sb.AppendLine(Loc.T("## 一、一页结论", "## 1. One-Page Summary")).AppendLine();
        sb.AppendLine($"> **{(string.IsNullOrWhiteSpace(a.Headline) ? Loc.T("本次评估未提供结论摘要。", "No summary was provided for this assessment.") : MdText(a.Headline))}**").AppendLine();
        sb.AppendLine(Loc.F("- **首要瓶颈**：{0}", "- **Primary Bottleneck**: {0}",
            MdText(string.IsNullOrWhiteSpace(a.PrimaryBottleneck) ? "—" : a.PrimaryBottleneck)));
        sb.AppendLine(a.TargetUsers > 0
            ? Loc.F("- **目标人数**：{0} 人", "- **Target Users**: {0} users", Num0(a.TargetUsers))
            : Loc.T("- **目标人数**：自动档位（100 / 500 / 1000 / 2000 人）",
                    "- **Target Users**: Auto tiers (100 / 500 / 1000 / 2000 users)"));
        sb.AppendLine(Loc.F("- **实测安全并发**：{0} 路（实测健康档 {1} 路 × 0.7）",
            "- **Measured Safe Concurrency**: {0} streams (measured healthy tier {1} streams × 0.7)",
            Num0(a.SafeConcurrency), Num(a.HealthyConcurrency)));
        sb.AppendLine(Loc.F("- **安全并发口径**：{0}", "- **Safe Concurrency Basis**: {0}", MdText(a.SafeConcurrencyBasis)));
        var contractRpm = a.ContractRpm > 0 ? Loc.F("{0} 次/分", "{0} req/min", Num0(a.ContractRpm)) : Loc.T("未填", "not set");
        var contractTpm = a.ContractTpm is > 0 ? Loc.F("{0} tok/分", "{0} tok/min", Num0(a.ContractTpm)) : Loc.T("未填", "not set");
        var contractConc = a.ContractConcurrency is double cc ? Loc.F("{0} 路", "{0} streams", Num0(cc)) : Loc.T("未填", "not set");
        sb.AppendLine(Loc.F("- **合同 RPM / TPM / 并发**：{0} / {1} / {2}",
            "- **Contracted RPM / TPM / Concurrency**: {0} / {1} / {2}", contractRpm, contractTpm, contractConc));
        sb.AppendLine(Loc.F("- **缓存口径**：{0}；实测缓存命中 {1}", "- **Cache Mode**: {0}; measured cache hit {1}",
            MdText(CacheModeDisplay(a.CacheMode)), (a.MeasuredCacheHitRate is double mh ? Pct(mh, 1) : "—")));
        if (a.CacheHitRate > 0)
            sb.AppendLine(Loc.F("- **命中率折算**：按 {0} 折算，有效 prefill ×{1}",
                "- **Hit Rate Adjustment**: scaled by {0}; effective prefill ×{1}",
                Pct(a.CacheHitRate * 100, 0), Num(a.CachePrefillMultiplier)));
        sb.AppendLine(Loc.F("- **实测 RPM / TPM**：{0} 次/分 / {1} tok/分", "- **Measured RPM / TPM**: {0} req/min / {1} tok/min",
            Num0(a.MeasuredRpm), Num0(a.MeasuredTpm))).AppendLine();

        if (scenarios.Count > 0)
        {
            sb.AppendLine(Loc.T("| 场景 | 可服务注册人数 | 忙时活跃人数 | 每注册用户 TPM | 每注册用户 RPM | 瓶颈 |",
                "| Scenario | Serviceable Registered Users | Peak-Hour Active Users | TPM per Registered User | RPM per Registered User | Bottleneck |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | --- |");
            foreach (var s in scenarios)
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {Cust(s.MaxRegisteredUsers)} | {Cust(s.MaxActiveUsers)} | {Num0(s.RequiredTpmPerRegistered)} | {Num(s.RequiredRpmPerRegistered)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : Loc.T("（", " (") + s.BottleneckSource + Loc.T("）", ")")) + (s.PrefillMatched ? "" : Loc.T("（prefill 未匹配）", " (prefill not matched)")))} |");
            sb.AppendLine();
            sb.AppendLine(Loc.T("> 人数按“注册用户”为主口径，忙时活跃人数 = 注册人数 × 繁忙比例 α。α / β 为场景假设，实际受业务分布影响。",
                "> User counts use “registered users” as the primary basis; peak-hour active users = registered users × peak-hour active ratio α. α / β are scenario assumptions and actual results depend on traffic distribution.")).AppendLine();
        }
        else
        {
            sb.AppendLine(Loc.T("本次评估未提供人员场景画像，因此不展示可服务人数。",
                "This assessment did not provide a user scenario profile, so serviceable user counts are not shown.")).AppendLine();
        }

        // 服务容量与场景
        sb.AppendLine(Loc.T("## 五、按场景折算的可服务人数", "## 5. Serviceable Users by Scenario")).AppendLine();
        if (scenarios.Count > 0)
        {
            sb.AppendLine(Loc.T("| 场景 | 活跃 RPM（基准） | α / β | 输入 / 输出 token | 请求时长 (s) | 每注册用户 TPM | 每注册用户并发 | 可服务注册人数 | 忙时活跃人数 | 瓶颈 |",
                "| Scenario | Active RPM (Base) | α / β | Input / Output Tokens | Request Duration (s) | TPM per Registered User | Concurrency per Registered User | Serviceable Registered Users | Peak-Hour Active Users | Bottleneck |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var s in scenarios)
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {Num(s.Scenario.ActiveUserRpm)} / {Num(s.Scenario.ActiveUserRpm * a.UsageIntensityFactor)} | {Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)} | {Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)} | {Num(s.Scenario.AvgRequestSeconds)} | {Num0(s.RequiredTpmPerRegistered)} | {Num(s.RequiredConcurrencyPerRegistered)} | {Cust(s.MaxRegisteredUsers)} | {Cust(s.MaxActiveUsers)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : Loc.T("（", " (") + s.BottleneckSource + Loc.T("）", ")")) + (s.PrefillMatched ? "" : Loc.T("（prefill 未匹配）", " (prefill not matched)")))} |");
            sb.AppendLine();
            sb.AppendLine(Loc.T("> 按场景折算（非逐场景实测）：注册用户人均需求 = 活跃人均 RPM × 使用强度倍率 × α × β；五项上限（RPM、TPM、并发、prefill、decode）取最小得到可服务注册人数。",
                "> Estimated by scenario (not measured per scenario): demand per registered user = active RPM per user × usage intensity factor × α × β; serviceable registered users is the minimum of the five limits (RPM, TPM, concurrency, prefill, decode).")).AppendLine();

            if (a.ScenarioBands.Count > 0)
            {
                var bandHeaders = string.Join(" | ", a.ScenarioBands.Select(b => b.Label));
                sb.AppendLine(Loc.T("### 可服务注册人数矩阵", "### Serviceable Registered Users Matrix")).AppendLine();
                sb.AppendLine($"| {Loc.T("场景", "Scenario")} | {bandHeaders} | {Loc.T("日常瓶颈", "Daily Bottleneck")} |");
                sb.AppendLine($"| --- | {string.Join(" | ", a.ScenarioBands.Select(_ => "---:"))} | --- |");
                foreach (var s in scenarios)
                {
                    var cells = a.ScenarioBands.Select(b =>
                    {
                        var cell = b.Capacities.FirstOrDefault(c => c.Scenario.Key == s.Scenario.Key);
                        return Cust(cell?.MaxRegisteredUsers ?? 0);
                    });
                    sb.AppendLine($"| {MdText(ScenarioName(s))} | {string.Join(" | ", cells)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : Loc.T("（", " (") + s.BottleneckSource + Loc.T("）", ")")))} |");
                }
                sb.AppendLine();
                sb.AppendLine(Loc.T("> 自动推演：每个场景 × 轻量 / 日常 / 重度三档，取 RPM、TPM、并发、prefill、decode 五项上限的最小值。数值为可服务注册人数，忙时活跃人数 = 注册人数 × α。",
                    "> Auto projection: for each scenario × Light / Daily / Heavy level, take the minimum of the five limits: RPM, TPM, concurrency, prefill and decode. Values are serviceable registered users; peak-hour active users = registered users × α.")).AppendLine();
            }

            sb.AppendLine(Loc.T("### 目标人数达标表（日常强度）", "### Target User Attainment Table (Daily Intensity)")).AppendLine();
            var targetHeaders = string.Join(" | ", a.TargetBands.Select(t => Loc.F("{0:N0} 人", "{0:N0} users", t)));
            sb.AppendLine($"| {Loc.T("场景", "Scenario")} | {targetHeaders} | {Loc.T("日常瓶颈", "Daily Bottleneck")} |");
            sb.AppendLine($"| --- | {string.Join(" | ", a.TargetBands.Select(_ => "---:"))} | --- |");
            foreach (var s in scenarios)
            {
                var cells = a.TargetBands.Select(t =>
                {
                    var enough = s.MaxRegisteredUsers >= t * 0.95;
                    var gap = s.MaxRegisteredUsers > 0 ? t / s.MaxRegisteredUsers : 0;
                    return enough ? Loc.T("满足", "Met") : Loc.F("不足 {0}", "Short {0}", RatioText(gap));
                });
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {string.Join(" | ", cells)} | {MdText(s.Bottleneck + (string.IsNullOrWhiteSpace(s.BottleneckSource) ? "" : Loc.T("（", " (") + s.BottleneckSource + Loc.T("）", ")")))} |");
            }
            sb.AppendLine();
            sb.AppendLine(Loc.T("> “不足 2.1×”表示当前容量约为目标的 1/2.1，需要把瓶颈提升约 2.1 倍；目标人数只用于达标判断，不参与容量本身。",
                "> “Short 2.1×” means current capacity is about 1/2.1 of the target, so the bottleneck needs roughly a 2.1× increase; target user counts are used only for attainment checks and do not affect capacity itself.")).AppendLine();

            if (a.CacheHitRate > 0 && a.CacheScenarios is { Count: > 0 })
            {
                sb.AppendLine(Loc.T("### 缓存命中率折算", "### Cache Hit Rate Adjustment")).AppendLine();
                sb.AppendLine(Loc.T("| 场景 | 冷缓存注册人数 | 按命中率注册人数 | 提升 |",
                    "| Scenario | Cold-Cache Registered Users | Hit-Rate Adjusted Users | Lift |"));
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
                sb.AppendLine(Loc.F("> 按生产命中率 {0} 折算；有效 prefill 需求 = 冷缓存需求 × ((1 - 命中率) + 命中率 × {1:0.0})。这里只折算 prefill；如果瓶颈是并发、decode 或 RPM，人数不会因为缓存而提升。缓存读仍可能计入 TPM/账单，实际容量以供应商计费口径为准。",
                    "> Scaled by production hit rate {0}; effective prefill demand = cold-cache demand × ((1 - hit rate) + hit rate × {1:0.0}). Only prefill is adjusted here; if the bottleneck is concurrency, decode or RPM, user counts do not increase because of caching. Cache reads may still count toward TPM/billing; actual capacity is subject to the provider's billing rules.",
                    Pct(a.CacheHitRate * 100, 0), a.CacheReadCost)).AppendLine();
            }
        }
        else
        {
            sb.AppendLine(Loc.T("本次评估未提供人员场景画像，暂无场景容量折算。",
                "This assessment did not provide a user scenario profile, so no scenario capacity estimates are available.")).AppendLine();
        }

        if (a.BottleneckDetail is { } bdm)
        {
            sb.AppendLine(Loc.T("## 瓶颈与提升建议", "## Bottlenecks & Recommendations")).AppendLine();
            sb.AppendLine(Loc.F("- **瓶颈类型**：{0}（{1}）", "- **Bottleneck Type**: {0} ({1})", MdText(bdm.Kind), MdText(bdm.Source)));
            sb.AppendLine(Loc.F("- **当前**：{0} {1}", "- **Current**: {0} {1}", MdText(bdm.CurrentValue), MdText(bdm.Unit)));
            sb.AppendLine(Loc.F("- **建议目标**：{0}", "- **Suggested Target**: {0}", MdText(bdm.SuggestedTarget)));
            sb.AppendLine(Loc.F("- **提升后预期**：{0}", "- **Expected After Improvement**: {0}", MdText(bdm.ExpectedEffect)));
            sb.AppendLine(Loc.F("- **怎么提升**：{0}", "- **How to Improve**: {0}", MdText(bdm.Action))).AppendLine();
        }

        // 用户体验
        var ttftP50 = Explain(a, new[] { "TTFT P50", "TTFT", "首TokenP50" },
            Loc.T("首 Token 更慢：排队或 prefill 更久，交互体感变差，长上下文和高并发时更明显。",
                  "Slower TTFT: longer queuing or prefill makes interaction feel worse, more noticeably with long contexts and high concurrency."),
            Loc.T("首 Token 更快；但过低也可能来自极短输入或缓存命中，需结合输入规模解读。",
                  "Faster TTFT; however, very low values may come from extremely short inputs or cache hits, so interpret together with input size."));
        var ttftP95 = Explain(a, new[] { "TTFT P95", "首TokenP95" },
            Loc.T("长尾等待明显：少量用户会明显感到卡顿，常见于排队、重试或突发流量。",
                  "Noticeable tail latency: a few users experience clear stutters, typically from queuing, retries or traffic bursts."),
            Loc.T("长尾更收敛：整体体验更稳定，少数慢请求的影响更小。",
                  "Tighter tail: overall experience is more stable and a few slow requests matter less."));
        var tpotP50 = Explain(a, new[] { "TPOT P50", "TPOT", "每Token间隔" },
            Loc.T("每个输出 token 间隔更长：长回答整体更慢，通常是解码受限或并发抢占。",
                  "Longer per-output-token interval: long responses are slower overall, usually due to limited decoding capacity or concurrency contention."),
            Loc.T("解码更快：长输出更流畅，同样的输出量耗时更短。",
                  "Faster decoding: long outputs stream more smoothly and take less time for the same output volume."));
        var tpsP50 = Explain(a, new[] { "单流TPS P50", "TPS P50", "单流吞吐", "SingleStreamTpsP50" },
            Loc.T("单路生成更快：单用户长文输出体验更好。",
                  "Faster single-stream generation: better experience for a single user producing long output."),
            Loc.T("单路生成更慢：长文输出耗时增加，解码能力受限或资源被并发分流。",
                  "Slower single-stream generation: long outputs take more time; decoding capacity is limited or resources are shared with concurrency."));
        var tpsP95 = Explain(a, new[] { "单流TPS P95", "TPS P95", "SingleStreamTpsP95" },
            Loc.T("部分请求生成偏快，但长尾里仍可能有慢请求，需结合 P95 与 P50 的差距看抖动。",
                  "Some requests generate faster, but slow requests may remain in the tail; check jitter by comparing P95 with P50."),
            Loc.T("生成速率的长尾偏低：少量请求明显变慢，通常是排队或降级导致。",
                  "Slow tail of generation rate: a few requests are noticeably slower, usually due to queuing or degradation."));
        var errRate = Explain(a, new[] { "错误率", "ErrorRate" },
            Loc.T("可用性下降：需排查网关、上游服务或容量是否触顶。",
                  "Lower availability: check the gateway, upstream service or whether capacity has been reached."),
            Loc.T("请求更稳定：失败请求占比更低，重试与用户感知的失败更少。",
                  "More stable requests: fewer failed requests and fewer retries and user-visible failures."));
        var throttled = Explain(a, new[] { "429", "限流", "Throttled" },
            Loc.T("触发限流的次数变多：请求速率或并发超过了允许范围，客户端需要退避重试。",
                  "More throttling: request rate or concurrency exceeded the allowed range; clients need backoff and retry."),
            Loc.T("限流更少：请求节奏在允许范围内，说明当前负载未频繁触达配额。",
                  "Less throttling: request pacing is within the allowed range, indicating the current load does not frequently reach the quota."));

        sb.AppendLine(Loc.T("## 六、用户体验", "## 6. User Experience")).AppendLine();
        sb.AppendLine(Loc.T("> 数值为本次采集的快照，高 / 低的含义用于辅助解读方向，不代表通过或不通过的判断。",
            "> Values are snapshots from this run; the meaning of higher / lower is to help interpret direction and does not represent a pass/fail judgment.")).AppendLine();
        sb.AppendLine(Loc.T("| 指标 | 数值 | 高了意味着 | 低了意味着 |", "| Metric | Value | Higher Means | Lower Means |"));
        sb.AppendLine("| --- | ---: | --- | --- |");
        sb.AppendLine(Loc.F("| TTFT P50（首 Token 中位时延） | {0} ms | {1} | {2} |",
            "| TTFT P50 (Median TTFT) | {0} ms | {1} | {2} |", Num(a.TtftP50), MdText(ttftP50.High), MdText(ttftP50.Low)));
        sb.AppendLine(Loc.F("| TTFT P90（首 Token 生产尾延迟） | {0} ms | {1} | {2} |",
            "| TTFT P90 (Common production tail TTFT) | {0} ms | {1} | {2} |", Num(a.TtftP90), MdText(ttftP95.High), MdText(ttftP95.Low)));
        sb.AppendLine(Loc.F("| TTFT P95（首 Token 长尾时延） | {0} ms | {1} | {2} |",
            "| TTFT P95 (Long-tail TTFT) | {0} ms | {1} | {2} |", Num(a.TtftP95), MdText(ttftP95.High), MdText(ttftP95.Low)));
        sb.AppendLine(Loc.F("| TPOT P50（每输出 token 间隔） | {0} ms | {1} | {2} |",
            "| TPOT P50 (Time per output token) | {0} ms | {1} | {2} |", Num(a.TpotP50), MdText(tpotP50.High), MdText(tpotP50.Low)));
        sb.AppendLine(Loc.F("| 单流 TPS P50（在 {0} 路并发下） | {1} tok/s | {2} | {3} |",
            "| Single-Stream TPS P50 (at {0} concurrent streams) | {1} tok/s | {2} | {3} |",
            Num(a.MeasuredConcurrency), Num(a.SingleStreamTpsP50), MdText(tpsP50.High), MdText(tpsP50.Low)));
        sb.AppendLine(Loc.F("| 单流 TPS P95（在 {0} 路并发下） | {1} tok/s | {2} | {3} |",
            "| Single-Stream TPS P95 (at {0} concurrent streams) | {1} tok/s | {2} | {3} |",
            Num(a.MeasuredConcurrency), Num(a.SingleStreamTpsP95), MdText(tpsP95.High), MdText(tpsP95.Low)));
        sb.AppendLine(Loc.F("| 错误率（失败请求占比） | {0} | {1} | {2} |",
            "| Error Rate (share of failed requests) | {0} | {1} | {2} |", Pct(a.ErrorRate), MdText(errRate.High), MdText(errRate.Low)));
        sb.AppendLine(Loc.F("| 429 限流（被拒绝请求次数） | {0} 次 | {1} | {2} |",
            "| 429 Throttling (number of rejected requests) | {0} times | {1} | {2} |", Num0(a.Throttled), MdText(throttled.High), MdText(throttled.Low)));
        sb.AppendLine();

        if (a.Strict is { } strict)
        {
            var selectedSnapshot = a.LevelSnapshots.FirstOrDefault(s => s.IsSelected);
            if (selectedSnapshot is not null)
            {
                var errorRate = selectedSnapshot.Planned > 0
                    ? 100.0 * (selectedSnapshot.Planned - selectedSnapshot.Success) / selectedSnapshot.Planned
                    : 0;
                sb.AppendLine(Loc.F("> 选用档：请求 {0}，成功 {1}，失败 {2}，错误率 {3}。",
                    "> Selected tier: {0} requests, {1} succeeded, {2} failed, error rate {3}.",
                    Num0(selectedSnapshot.Planned), Num0(selectedSnapshot.Success),
                    Num0(selectedSnapshot.Planned - selectedSnapshot.Success), Pct(errorRate, 2))).AppendLine();
            }
            sb.AppendLine(Loc.T("### 严格分位指标（NVIDIA GenAI-Perf / AIPerf 兼容口径）",
                "### Strict Percentile Metrics (NVIDIA GenAI-Perf / AIPerf Compatible)")).AppendLine();
            sb.AppendLine(Loc.T("| 指标 | P50 | P90 | P99 | 说明 |", "| Metric | P50 | P90 | P99 | Note |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | --- |");
            sb.AppendLine(Loc.F("| Time to Second Token | {0} ms | {1} ms | {2} ms | 首 token 到第二 token 的间隔 |",
                "| Time to Second Token | {0} ms | {1} ms | {2} ms | Interval from first token to second token |",
                Num(strict.TtstP50), Num(strict.TtstP90), Num(strict.TtstP99)));
            sb.AppendLine(Loc.F("| Time to First Output Token | {0} ms | {1} ms | {2} ms | 首个可见正文 token；与 TTFT 分开 |",
                "| Time to First Output Token | {0} ms | {1} ms | {2} ms | First visible output token; tracked separately from TTFT |",
                Num(strict.TtfaP50), Num(strict.TtfaP90), Num(strict.TtfaP99)));
            sb.AppendLine(Loc.F("| Request Latency | {0} ms | {1} ms | {2} ms | 端到端请求耗时（含失败请求） |",
                "| Request Latency | {0} ms | {1} ms | {2} ms | End-to-end request latency (including failed requests) |",
                Num(strict.LatencyP50), Num(strict.LatencyP90), Num(strict.LatencyP99)));
            sb.AppendLine(Loc.F("| Decode Duration | {0} ms | {1} ms | {2} ms | 总耗时减 TTFT；成功请求 |",
                "| Decode Duration | {0} ms | {1} ms | {2} ms | Total latency minus TTFT; successful requests |",
                Num(strict.DecodeDurationP50), Num(strict.DecodeDurationP90), Num(strict.DecodeDurationP99)));
            sb.AppendLine(Loc.F("| Full Decode Duration | {0} ms | {1} ms | {2} ms | 总耗时减首个可见输出 token；成功请求 |",
                "| Full Decode Duration | {0} ms | {1} ms | {2} ms | Total latency minus first visible output token; successful requests |",
                Num(strict.FullDecodeDurationP50), Num(strict.FullDecodeDurationP90), Num(strict.FullDecodeDurationP99)));
            sb.AppendLine(Loc.F("| Inter Token Latency | {0} ms | {1} ms | {2} ms | 单请求 token 间隔 |",
                "| Inter Token Latency | {0} ms | {1} ms | {2} ms | Per-request inter-token interval |",
                Num(strict.ItlP50), Num(strict.ItlP90), Num(strict.ItlP99)));
            sb.AppendLine(Loc.F("| E2E 单用户输出吞吐 | {0} tok/s | {1} tok/s | {2} tok/s | 输出 token ÷ 总请求耗时 |",
                "| E2E Single-User Output Throughput | {0} tok/s | {1} tok/s | {2} tok/s | Output tokens ÷ total request latency |",
                Num(strict.E2eTpsP50), Num(strict.E2eTpsP90), Num(strict.E2eTpsP99)));
            sb.AppendLine(Loc.F("| Full-Response 单用户吞吐 | {0} tok/s | {1} tok/s | {2} tok/s | 输出 token ÷（总耗时 - 首个可见输出 token） |",
                "| Full-Response Single-User Throughput | {0} tok/s | {1} tok/s | {2} tok/s | Output tokens ÷ (total latency − first visible output token) |",
                Num(strict.FullResponseTpsP50), Num(strict.FullResponseTpsP90), Num(strict.FullResponseTpsP99)));
            sb.AppendLine(Loc.F("| Error-adjusted Request Latency | {0} ms | {1} ms | {2} ms | 只统计成功请求 |",
                "| Error-adjusted Request Latency | {0} ms | {1} ms | {2} ms | Successful requests only |",
                Num(strict.SuccessLatencyP50), Num(strict.SuccessLatencyP90), Num(strict.SuccessLatencyP99)));
            sb.AppendLine();
            sb.AppendLine(Loc.F(
                "> Request Latency min / max / std：{0} / {1} / {2} ms；TTFT min / max / std：{3} / {4} / {5} ms；输出长度 P50/P90/P99/Max/std：{6} / {7} / {8} / {9} / {10} token。Error-adjusted 只统计成功请求；原始 Request Latency 含失败请求，两者差距大时说明失败请求返回很快、把原始分位数拉低了。",
                "> Request Latency min / max / std: {0} / {1} / {2} ms; TTFT min / max / std: {3} / {4} / {5} ms; Output length P50/P90/P99/Max/std: {6} / {7} / {8} / {9} / {10} tokens. Error-adjusted counts successful requests only; raw Request Latency includes failed requests, so a large gap means failed requests returned very quickly and pulled the raw percentiles down.",
                Num(strict.LatencyMin), Num(strict.LatencyMax), Num(strict.LatencyStd),
                Num(strict.TtftMin), Num(strict.TtftMax), Num(strict.TtftStd),
                Num0(a.OutputLenP50), Num0(a.OutputLenP90), Num0(a.OutputLenP99), Num0(a.OutputLenMax), Num(strict.OutputLenStd))).AppendLine();
        }

        // 资源与瓶颈
        sb.AppendLine(Loc.T("## 七、资源与瓶颈", "## 7. Resources & Bottlenecks")).AppendLine();
        sb.AppendLine(Loc.F("- **实测输入 tok/s**：{0} tok/s（平均口径：输入 token ÷ 总请求耗时）",
            "- **Measured Input tok/s**: {0} tok/s (average basis: input tokens ÷ total request latency)", Num(a.MeasuredInputTps)));
        sb.AppendLine(Loc.F("- **实测输出 tok/s**：{0} tok/s（平均口径：输出 token ÷ 总请求耗时）",
            "- **Measured Output tok/s**: {0} tok/s (average basis: output tokens ÷ total request latency)", Num(a.MeasuredOutputTps)));
        sb.AppendLine(Loc.F("- **实测输入能力**：{0} tok/s（本次压测实测输入吞吐）",
            "- **Measured Input Capacity**: {0} tok/s (measured input throughput in this load test)", Num0(a.PrefillCapacityTps)));
        sb.AppendLine(Loc.F("- **实测输出能力**：{0} tok/s（本次压测实测输出吞吐）",
            "- **Measured Output Capacity**: {0} tok/s (measured output throughput in this load test)", Num0(a.DecodeCapacityTps)));
        sb.AppendLine(Loc.F("- **平均输入 / 输出**：{0} / {1} token/请求{2}",
            "- **Avg Input / Output**: {0} / {1} token/request{2}",
            Num0(a.AvgInputTokens), Num0(a.AvgOutputTokens),
            a.InputTokensEstimated ? Loc.T("（供应商 usage 异常，输入按本次负载估算）", " (provider usage anomaly; input estimated from this test load)") : ""));
        sb.AppendLine(Loc.F("- **输出长度 P50 / P90 / P99 / Max**：{0} / {1} / {2} / {3} token",
            "- **Output Length P50 / P90 / P99 / Max**: {0} / {1} / {2} / {3} tokens",
            Num0(a.OutputLenP50), Num0(a.OutputLenP90), Num0(a.OutputLenP99), Num0(a.OutputLenMax)));
        sb.AppendLine(Loc.F("- **prefill:decode 需求比**：{0}:1（输入吞吐 ÷ 输出吞吐）",
            "- **prefill:decode Demand Ratio**: {0}:1 (input throughput ÷ output throughput)", Num(a.PrefillDecodeDemandRatio)));
        sb.AppendLine(Loc.F("- **缓存口径**：{0}", "- **Cache Mode**: {0}", MdText(CacheModeDisplay(a.CacheMode))));
        sb.AppendLine(Loc.F("- **平均在途**：{0} 路", "- **Avg In-Flight**: {0} streams", Num(a.AvgInflight)));
        sb.AppendLine(Loc.F("- **请求时长 P90**：{0} ms", "- **Request Duration P90**: {0} ms", Num(a.DurationP90)));
        sb.AppendLine(Loc.F("- **实测 RPM**：{0} 次/分", "- **Measured RPM**: {0} req/min", Num0(a.MeasuredRpm)));
        sb.AppendLine(Loc.F("- **实测 TPM**：{0} tok/分", "- **Measured TPM**: {0} tok/min", Num0(a.MeasuredTpm)));
        sb.AppendLine(Loc.F("- **实测输出 TPM**：{0} tok/分", "- **Measured Output TPM**: {0} tok/min", Num0(a.MeasuredOutputTpm))).AppendLine();

        sb.AppendLine(Loc.T("### 阶梯实测与安全并发口径", "### Ladder Measurements & Safe Concurrency Basis")).AppendLine();
        var mdBuckets = a.Buckets.Where(b => b.Snapshots.Count > 0).ToList();
        if (mdBuckets.Count > 0)
        {
            sb.AppendLine(Loc.T("每个已选输入档独立从 1 路爬坡，以下按输入档分组。",
                "Each selected input bucket ramps independently from 1 stream; grouped by input bucket below.")).AppendLine();
            foreach (var b in mdBuckets)
            {
                sb.AppendLine(Loc.F("#### {0}（约 {1} 输入，已测 {2} 档，安全并发 {3} 路）",
                    "#### {0} (≈ {1} input, {2} tiers tested, safe concurrency {3} streams)",
                    MdText(b.Name), Num0(b.InputTokens), b.Levels.Count, Num0(b.SafeConcurrency))).AppendLine();
                sb.AppendLine(Loc.T("| 并发 | 请求 / 成功 | 成功率 | 429 | TTFT P95 | TTFT≤SLO 占比 | 单流 TPS P50 | 输出长度 P50 / P90 / P99 | 单流速度变化 | 平均在途 | 判定 | 说明 |",
                    "| Concurrency | Requests / Success | Success Rate | 429 | TTFT P95 | TTFT≤SLO Rate | Single-Stream TPS P50 | Output Length P50 / P90 / P99 | Single-Stream Speed Change | Avg In-Flight | Verdict | Note |"));
                sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |");
                foreach (var x in b.Snapshots)
                    sb.AppendLine($"| {Num0(x.Concurrency)}{(x.IsSelected ? Loc.T(" · 选用", " · Selected") : "")} | {Num0(x.Planned)} / {Num0(x.Success)} | {Pct(x.SuccessRate, 1)} | {Num0(x.Throttled)} | {Num(x.TtftP95)} ms | {Pct(x.GoodRate, 1)} | {Num(x.TpsP50)} tok/s | {Num(x.OutputLenP50)} / {Num(x.OutputLenP90)} / {Num(x.OutputLenP99)} | {SignedPct(x.TpsChangePct)} | {Num(x.AvgInflight)} | {MdText(x.Health)} | {MdText(x.Verdict + (string.IsNullOrWhiteSpace(x.ErrorSummary) ? "" : Loc.T("；", "; ") + x.ErrorSummary))} |");
                sb.AppendLine();
            }
            sb.AppendLine(Loc.T("> 安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；配额探测建议值仅作参考，不直接压容量。单流速度变化以各输入档最低的可用样本档位为基准；没有限流不代表没有衰减。安全并发是规划余量，不是接口硬性上限。",
                "> Safe concurrency = highest tier with “no throttling and success rate ≥99%” × 0.7; quota-probe suggestions are for reference only and do not directly define capacity. Single-stream speed change is measured against the lowest usable sample tier of each input bucket; no throttling does not mean no degradation. Safe concurrency is a planning margin, not a hard API limit.")).AppendLine();
        }
        else if (a.LevelSnapshots.Count > 0)
        {
            sb.AppendLine(Loc.T("| 并发 | 请求 / 成功 | 成功率 | 429 | TTFT P95 | TTFT≤SLO 占比 | 单流 TPS P50 | 输出长度 P50 / P90 / P99 | 单流速度变化 | 平均在途 | 判定 | 说明 |",
                "| Concurrency | Requests / Success | Success Rate | 429 | TTFT P95 | TTFT≤SLO Rate | Single-Stream TPS P50 | Output Length P50 / P90 / P99 | Single-Stream Speed Change | Avg In-Flight | Verdict | Note |"));
            sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |");
            foreach (var x in a.LevelSnapshots)
                sb.AppendLine($"| {Num0(x.Concurrency)}{(x.IsSelected ? Loc.T(" · 选用", " · Selected") : "")} | {Num0(x.Planned)} / {Num0(x.Success)} | {Pct(x.SuccessRate, 1)} | {Num0(x.Throttled)} | {Num(x.TtftP95)} ms | {Pct(x.GoodRate, 1)} | {Num(x.TpsP50)} tok/s | {Num(x.OutputLenP50)} / {Num(x.OutputLenP90)} / {Num(x.OutputLenP99)} | {SignedPct(x.TpsChangePct)} | {Num(x.AvgInflight)} | {MdText(x.Health)} | {MdText(x.Verdict + (string.IsNullOrWhiteSpace(x.ErrorSummary) ? "" : Loc.T("；", "; ") + x.ErrorSummary))} |");
            sb.AppendLine();
            sb.AppendLine(Loc.T("> 安全并发 = 最高的“未限流且成功率 ≥99%”档位 × 0.7；安全并发是规划余量，不是接口硬性上限。",
                "> Safe concurrency = highest tier with “no throttling and success rate ≥99%” × 0.7; safe concurrency is a planning margin, not a hard API limit.")).AppendLine();
        }
        else
        {
            sb.AppendLine(Loc.T("本次没有可展示的阶梯档位明细。", "No ladder tier details are available for this run.")).AppendLine();
        }

        var hasQuota = a.QuotaRpm is not null || a.QuotaTpm is not null || a.QuotaConcurrency is not null;
        sb.AppendLine(Loc.T("### 配额快照", "### Quota Snapshot")).AppendLine();
        if (hasQuota)
        {
            sb.AppendLine(Loc.T("| 配额项 | 数值 | 说明 |", "| Quota Item | Value | Note |"));
            sb.AppendLine("| --- | ---: | --- |");
            sb.AppendLine(Loc.F("| RPM 配额 | {0} 次/分 | 接口侧允许的每分钟请求上限 |",
                "| RPM Quota | {0} req/min | API-side request limit per minute |", Num0(a.QuotaRpm)));
            sb.AppendLine(Loc.F("| TPM 配额 | {0} tok/分 | 接口侧允许的每分钟 token 上限 |",
                "| TPM Quota | {0} tok/min | API-side token limit per minute |", Num0(a.QuotaTpm)));
            sb.AppendLine(Loc.F("| 并发配额 | {0} 路 | 接口侧允许的同时进行请求上限 |",
                "| Concurrency Quota | {0} streams | API-side limit on simultaneous in-flight requests |", Num0(a.QuotaConcurrency)));
        }
        else
        {
            sb.AppendLine(Loc.T("本次未获取配额快照，以下判断仅基于实测吞吐与场景折算。",
                "No quota snapshot was obtained in this run; the assessment below is based only on measured throughput and scenario estimates."));
        }
        sb.AppendLine();
        sb.AppendLine(Loc.T("### prefill 与 decode 谁先紧", "### Which Is Tighter: Prefill or Decode?")).AppendLine();
        sb.AppendLine($"- {MdText(BottleneckReading(a))}").AppendLine();

        // 指标怎么读
        sb.AppendLine(Loc.T("## 八、指标怎么读", "## 8. How to Read the Metrics")).AppendLine();
        if (metrics.Count > 0)
        {
            sb.AppendLine(Loc.T("> 逐项列出本次评估涉及的指标、所在层、实测值与高 / 低的解读。",
                "> Lists each metric involved in this assessment, its layer, measured value and the meaning of higher / lower.")).AppendLine();
            sb.AppendLine(Loc.T("| 层 | 指标 | 值 | 高了意味着 | 低了意味着 |",
                "| Layer | Metric | Value | Higher Means | Lower Means |"));
            sb.AppendLine("| --- | --- | ---: | --- | --- |");
            foreach (var m in metrics)
                sb.AppendLine($"| {MdText(string.IsNullOrWhiteSpace(m.Layer) ? "—" : m.Layer)} | {MdText(string.IsNullOrWhiteSpace(m.Name) ? "—" : m.Name)} | {MdText(MetricWithUnit(m.Value, m.Unit))} | {MdText(string.IsNullOrWhiteSpace(m.HighMeans) ? "—" : m.HighMeans)} | {MdText(string.IsNullOrWhiteSpace(m.LowMeans) ? "—" : m.LowMeans)} |");
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine(Loc.T("本次评估未提供指标说明明细；各指标的解读已在上文对应章节直接给出。",
                "This assessment did not provide metric explanations; interpretations of each metric are given directly in the corresponding sections above.")).AppendLine();
        }

        // 测试条件与边界
        sb.AppendLine(Loc.T("## 九、测试条件与边界", "## 9. Test Conditions & Limitations")).AppendLine();
        sb.AppendLine(Loc.T("### 测试条件", "### Test Conditions")).AppendLine();
        sb.AppendLine(MdText(string.IsNullOrWhiteSpace(a.TestConditions) ? "—" : a.TestConditions)).AppendLine();
        if (!string.IsNullOrWhiteSpace(a.Warning))
            sb.AppendLine(Loc.F("> **需要注意**：{0}", "> **Note**: {0}", MdText(a.Warning))).AppendLine();
        sb.AppendLine(Loc.T("### 结论边界", "### Assessment Limitations")).AppendLine();
        sb.AppendLine(Loc.T("- **不做判定**：报告只呈现实测指标与容量折算，不做通过 / 不通过判定，也不做分级着色；是否满足业务要求由使用方结合自身标准判断。",
            "- **No Pass/Fail Judgment**: the report presents measured metrics and capacity estimates only; it makes no pass/fail judgment and applies no grading colors. Whether business requirements are met is left to the reader's own standards."));
        sb.AppendLine(Loc.T("- **不做对比排名**：不同端点、模型、输入规模与推理状态下的快照不能直接横向比较。",
            "- **No Cross-Comparison or Ranking**: snapshots from different endpoints, models, input sizes or reasoning states cannot be compared directly."));
        sb.AppendLine(Loc.T("- **聚焦服务侧**：结论只描述服务表现与人数折算，不包含设备侧指标，也不包含成本模型。",
            "- **Service-Side Focus**: conclusions describe service performance and user capacity estimates only; device-side metrics and cost models are not included."));
        sb.AppendLine(Loc.T("- **人数折算为假设值**：按给定人员场景画像折算，实际可服务量受忙时活跃比例、业务分布与请求长短变化影响。",
            "- **User Capacity Is an Estimate Based on Assumptions**: estimates are derived from the given user scenario profile; actual capacity is affected by peak-hour active ratios, traffic distribution and changes in request length."));
        sb.AppendLine(Loc.T("- **实测快照**：结果受网络、上游负载与配额策略影响，复测数值可能变化；关键结论建议多次采样后观察趋势。",
            "- **Measured Snapshot**: results are affected by network conditions, upstream load and quota policies, so re-tests may vary; for key conclusions, sample multiple times and observe trends.")).AppendLine();
        sb.AppendLine("---").AppendLine();
        sb.AppendLine(Loc.F("由 Token Lens 于 {0} 生成。结果为实测快照，网络与服务波动会影响复测结果；人数折算基于假设，实际受忙时活跃比例与业务分布影响。",
            "Generated by Token Lens at {0}. Results are measured snapshots; network and service fluctuations may affect re-tests. User-capacity estimates are based on assumptions and are affected by peak-hour active ratio and traffic distribution.",
            stamp));

        return sb.ToString();
    }
}
