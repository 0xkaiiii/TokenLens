using System.Net;
using System.Text;

namespace MultimodalTool.Core;

/// <summary>
/// 配额与限流画像报告：自包含 HTML（内联 CSS）与 Markdown。
/// 风格与主报告一致：中性灰底 + 白色卡片 + 靛蓝强调色 #4F46E5。
/// </summary>
public static class QuotaReport
{
    private const string Css = """
    :root{--ink:#1f2937;--muted:#6b7280;--line:#e5e7eb;--bg:#f5f6f8;--card:#ffffff;
    --accent:#4f46e5;--accent-soft:#eef2ff;--ok:#047857;--ok-soft:#ecfdf5;
    --warn:#b45309;--warn-soft:#fffbeb;--bad:#b91c1c;--bad-soft:#fef2f2}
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
    .hero h1{margin:0 0 8px;font-size:27px;letter-spacing:.3px}
    .hero .sub{opacity:.9;font-size:13.5px;margin-bottom:16px;line-height:1.7}
    .hero .meta{display:flex;flex-wrap:wrap;gap:8px}
    .hero .meta span{background:rgba(255,255,255,.10);border:1px solid rgba(255,255,255,.16);
      border-radius:999px;padding:3px 12px;font-size:12px}
    .section{background:var(--card);border:1px solid var(--line);border-radius:14px;
      padding:26px 28px;margin-top:16px;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .section h2{margin:0 0 16px;font-size:18px;display:flex;align-items:center;gap:9px}
    .section h2::before{content:"";width:4px;height:18px;border-radius:2px;background:var(--accent)}
    .section h3{margin:22px 0 10px;font-size:14.5px;color:#374151}
    .section h3:first-of-type{margin-top:0}
    .conds{display:grid;grid-template-columns:repeat(3,1fr);gap:12px}
    .cond{background:#fafbfe;border:1px solid var(--line);border-radius:10px;padding:11px 14px}
    .cond .k{font-size:12px;color:var(--muted)}
    .cond .v{font-size:13.5px;font-weight:600;margin-top:3px;word-break:break-all}
    table{width:100%;border-collapse:collapse;font-size:13px}
    th,td{padding:10px 12px;border-bottom:1px solid var(--line);text-align:left;vertical-align:middle}
    th{font-size:12px;letter-spacing:.2px;color:var(--muted);background:#fafbfe;font-weight:600;white-space:nowrap}
    td:first-child{white-space:nowrap}
    td.num{font-variant-numeric:tabular-nums;white-space:nowrap}
    .table-scroll{overflow-x:auto;overflow-y:visible}
    .table-scroll.tall{max-height:72vh;overflow:auto;border:1px solid var(--line);border-radius:10px;background:#fff}
    .table-scroll.tall table{margin:0}
    .table-scroll.tall thead th{position:sticky;top:0;z-index:3;box-shadow:inset 0 -1px 0 var(--line)}
    .table-scroll.tall th:first-child,.table-scroll.tall td:first-child{position:sticky;left:0;z-index:2;background:#fff}
    .table-scroll.tall th:first-child{z-index:4;background:#fafbfe}
    .m-i{display:inline-flex;align-items:center;justify-content:center;width:13px;height:13px;border-radius:50%;
      border:1px solid #cbd5e1;background:#f8fafc;color:#64748b;font-size:9px;font-weight:700;cursor:help;margin-left:4px;position:relative}
    .m-i:hover{background:#eff6ff;border-color:#93c5fd;color:#2563eb}
    .m-i:hover::after{content:attr(data-tip);position:absolute;top:18px;left:0;z-index:50;width:250px;
      background:#1f2937;color:#fff;font-size:11.5px;line-height:1.6;font-weight:400;text-align:left;
      padding:8px 10px;border-radius:6px;white-space:normal;box-shadow:0 6px 18px rgba(0,0,0,.18)}
    .dim-name{font-weight:600;white-space:nowrap}
    code{font-family:Consolas,monospace;font-size:12px;background:#f3f4f6;border-radius:5px;padding:1px 6px}
    .tag{display:inline-block;font-size:11px;border-radius:6px;padding:1px 8px;white-space:nowrap}
    .tag.ok{background:var(--ok-soft);color:var(--ok);border:1px solid #bbf7d0}
    .tag.warn{background:var(--warn-soft);color:var(--warn);border:1px solid #fde68a}
    .tag.err{background:var(--bad-soft);color:var(--bad);border:1px solid #fecaca}
    .tag.muted{background:#f3f4f6;color:var(--muted);border:1px solid var(--line)}
    .envelope{display:grid;grid-template-columns:repeat(3,1fr);gap:14px}
    .env{background:#fafbfe;border:1px solid var(--line);border-radius:12px;padding:16px 18px}
    .env .k{font-size:12px;color:var(--muted)}
    .env .v{font-size:22px;font-weight:700;margin-top:4px;color:var(--accent);font-variant-numeric:tabular-nums}
    .env .v small{font-size:12px;font-weight:500;color:var(--muted);margin-left:4px}
    .env .d{font-size:12px;color:var(--muted);margin-top:5px;line-height:1.55}
    ul.notes{margin:0;padding-left:20px}
    ul.notes li{margin:6px 0}
    details.fold{border:1px solid var(--line);border-radius:12px;padding:10px 16px 12px;margin:10px 0;background:#fafbfe}
    details.fold>summary{cursor:pointer;font-size:13px;font-weight:600;color:var(--accent);list-style:none;width:fit-content}
    details.fold>summary::-webkit-details-marker{display:none}
    details.fold>summary::before{content:"▸";display:inline-block;width:16px;color:var(--accent)}
    details.fold[open]>summary::before{content:"▾"}
    details.fold>summary:hover{color:#4338ca}
    details.fold[open]>summary{margin-bottom:8px}
    .toc{position:sticky;top:0;z-index:50;display:flex;gap:7px;overflow-x:auto;padding:10px 2px;
      margin:14px 0 0;background:rgba(245,246,248,.92);backdrop-filter:blur(10px);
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
      table{font-size:8.5pt}
      th,td{padding:3px 4px}
      thead{display:table-header-group}
      tr,.cond,.env{break-inside:avoid}
      details.fold{border:0;border-radius:0;padding:0;margin:0;background:#fff;break-inside:auto}
      details.fold>summary{display:none!important}
      details.fold:not([open])>*{display:block!important}
      details:not(.fold)>summary{display:none!important}
      details:not(.fold)>:not(summary){display:block!important}
      .table-scroll,.table-scroll.tall{max-height:none!important;overflow:visible!important;border:0!important;margin:0;padding:0}
      .table-scroll.tall th:first-child,.table-scroll.tall td:first-child{position:static!important}
      .footer{margin-top:4mm;font-size:8pt;color:#98a2b3}
    }
    @media (max-width:820px){.conds,.envelope{grid-template-columns:1fr 1fr}}
    """;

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

    public static string Html(QuotaOutcome outcome, string baseUrl, string model, string protocol,
        DateTime generatedAt)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"zh-CN\"><head><meta charset=\"utf-8\">");
        sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.AppendLine("<title>配额与限流画像 · Token Lens</title>");
        sb.Append("<style>").Append(Css).AppendLine("</style></head><body>");
        sb.AppendLine("<div class=\"page\">");

        AppendHero(sb, outcome, baseUrl, model, protocol, generatedAt);
        if (!string.IsNullOrEmpty(outcome.Error))
            sb.Append("<div class=\"section\"><h2>预检失败</h2><p>")
              .Append(E(outcome.Error)).AppendLine("</p></div>");

        AppendConditions(sb, outcome);
        AppendEnvelope(sb, outcome);
        AppendSummary(sb, outcome);
        AppendThrottleBehavior(sb, outcome);
        AppendCauseAnalysis(sb, outcome);
        AppendStageDetails(sb, outcome);
        AppendTimeline(sb, outcome);

        sb.Append($"<div class=\"footer\">{ReportBrand.FooterLine}（v{ReportBrand.Version}）· 配额与限流画像 · 生成于 ")
          .Append(E(generatedAt.ToString("yyyy-MM-dd HH:mm:ss"))).AppendLine("</div>");
        sb.AppendLine("</div>").AppendLine(RefineScript).AppendLine("</body></html>");
        return sb.ToString();
    }

    public static string Markdown(QuotaOutcome outcome, string baseUrl, string model, string protocol,
        DateTime generatedAt)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# 配额与限流画像 · Token Lens");
        sb.AppendLine();
        sb.AppendLine($"- 端点：`{baseUrl}`");
        sb.AppendLine($"- 模型：`{model}`");
        sb.AppendLine($"- 协议：{protocol}");
        sb.AppendLine($"- 生成时间：{generatedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- 探测开始：{outcome.StartedAt:HH:mm:ss}，结束：{outcome.FinishedAt:HH:mm:ss}");
        sb.AppendLine($"- 总请求数：{outcome.TotalRequests}");
        if (outcome.Cancelled) sb.AppendLine("- 状态：已取消（结果不完整）");
        if (!string.IsNullOrEmpty(outcome.Error)) sb.AppendLine($"- 错误：{outcome.Error}");
        sb.AppendLine();

        sb.AppendLine("## 探测条件");
        sb.AppendLine();
        sb.AppendLine("| 项目 | 值 |");
        sb.AppendLine("| --- | --- |");
        foreach (var (k, v) in ConditionPairs(outcome))
            sb.AppendLine($"| {Md(k)} | {Md(v)} |");
        sb.AppendLine();

        sb.AppendLine("## 各维度结果");
        sb.AppendLine();
        sb.AppendLine("| 维度 | 最后成功档 | 首个 429 档 | 429 次数 | 限流行为 | 建议安全值 | Retry-After |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
        if (outcome.Results.Count == 0)
        {
            sb.AppendLine("| （无） | — | — | — | — | — | — |");
        }
        else
        {
            foreach (var r in outcome.Results)
            {
                sb.AppendLine($"| {Md(r.Name)} | {Md(FmtMetric(r.Dimension, r.LastSuccessValue))} | " +
                              $"{Md(FmtMetric(r.Dimension, r.First429Value))} | {r.Count429} | " +
                              $"{Md(r.BehaviorName)} | {Md(FmtMetric(r.Dimension, r.SuggestedSafeValue))} | " +
                              $"{Md(r.RetryAfter ?? "—")} |");
            }
        }
        sb.AppendLine();

        foreach (var r in outcome.Results)
        {
            if (r.Stages.Count == 0) continue;
            sb.AppendLine($"### {r.Name}");
            sb.AppendLine();
            sb.AppendLine("| 档位 | 发出 | 成功 | 429 | 超时 | 平均延迟(ms) | RPM | TPM | 单流 tok/s | 状态 |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            foreach (var s in r.Stages)
            {
                sb.AppendLine($"| {Md(s.Label)} | {s.Issued} | {s.Success} | {s.Throttled} | {s.Timeouts} | " +
                              $"{s.AvgLatencyMs:N0} | {s.PeakRpm:N0} | {s.PeakTpm:N0} | {s.AvgStreamTps:F1} | " +
                              $"{(s.Tripped ? "触发限流" : "正常")} |");
            }
            if (!string.IsNullOrWhiteSpace(r.Note))
            {
                sb.AppendLine();
                sb.AppendLine($"> {r.Note}");
            }
            sb.AppendLine();
        }

        sb.AppendLine("## 429 行为说明");
        sb.AppendLine();
        var tripped = outcome.Results.Where(r => r.Behavior != QuotaThrottleBehavior.NotTriggered).ToList();
        if (tripped.Count == 0)
        {
            sb.AppendLine("所有维度在请求预算内均未触发 429，未观察到限流行为。");
        }
        else
        {
            foreach (var r in tripped)
            {
                var retry = string.IsNullOrEmpty(r.RetryAfter) ? "" : $"，Retry-After≈{r.RetryAfter}";
                sb.AppendLine($"- **{r.Name}**：{r.BehaviorName}，429 共 {r.Count429} 次" +
                              (r.CountTimeout > 0 ? $"，超时 {r.CountTimeout} 次" : "") + retry + "。");
            }
        }
        sb.AppendLine();

        sb.AppendLine("## 触发原因与错误归因");
        sb.AppendLine();
        sb.AppendLine("> 已观测 = 本次探测中出现 429/超时/错误；可能 = 需要额外探测或多 key 才能确认。");
        sb.AppendLine();
        if (tripped.Count > 0)
        {
            sb.AppendLine("| 来源维度 | 最后成功 | 首次触发 | 429 | 超时 | 行为 | Retry-After | 判断 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | --- | --- | --- |");
            foreach (var r in tripped)
                sb.AppendLine($"| {Md(r.Name)} | {Md(FmtMetric(r.Dimension, r.LastSuccessValue))} | {Md(FmtMetric(r.Dimension, r.First429Value))} | {r.Count429} | {r.CountTimeout} | {Md(r.BehaviorName)} | {Md(r.RetryAfter ?? "—")} | {Md(CauseOf(r.Dimension))} |");
            sb.AppendLine();
        }
        var errorGroups = outcome.Timeline
            .GroupBy(t => string.IsNullOrWhiteSpace(t.Outcome) ? $"HTTP {t.StatusCode}" : t.Outcome)
            .OrderByDescending(g => g.Count())
            .ToList();
        if (errorGroups.Count > 0)
        {
            sb.AppendLine("### 错误类型分布（按档位聚合）");
            sb.AppendLine();
            sb.AppendLine("| 结果 | 档位次数 | 涉及维度 | 可能原因 |");
            sb.AppendLine("| --- | ---: | --- | --- |");
            foreach (var g in errorGroups)
                sb.AppendLine($"| {Md(g.Key)} | {g.Count()} | {Md(string.Join("、", g.Select(t => QuotaService.DimensionName(t.Dimension)).Distinct()))} | {Md(ErrorCauseOf(g.Key, g.First().StatusCode))} |");
            sb.AppendLine();
        }
        sb.AppendLine("### 可能原因清单");
        sb.AppendLine();
        foreach (var (text, observed) in PossibleCauses(outcome))
            sb.AppendLine($"- {(observed ? "**已观测**" : "未验证")}：{text}");
        sb.AppendLine();
        sb.AppendLine("### 建议排查顺序");
        sb.AppendLine();
        sb.AppendLine("1. 先看 429 首次出现的维度：RPM、TPM、输入/输出 TPM、并发、突发哪一项先到顶。");
        sb.AppendLine("2. 看 Retry-After：1–5 秒更像速率/突发桶；30–60 秒更像分钟窗口；更长可能是日/月额度。");
        sb.AppendLine("3. 单 key 触发、其他 key 正常 → 单 key 配额；多模型同时触发 → 共享池或账号级配额。");
        sb.AppendLine("4. 固定速率正常、固定并发触发 → 并发上限；短突发触发、稳态正常 → burst 桶。");
        sb.AppendLine("5. 只有长上下文触发 → 上下文长度或 prefill 资源；检查 413/400 错误体。");
        sb.AppendLine("6. 400/401/403/404/422 不是限流：分别检查参数、鉴权、模型名和协议兼容性。");
        sb.AppendLine("7. 5xx/超时/连接重置：查上游过载、网关/WAF、区域路由和客户端超时。");
        sb.AppendLine("8. 确认 429 后的自动重试是否放大了 RPM/TPM。");
        sb.AppendLine();
        sb.AppendLine("### 扩展探测项（本次未执行）");
        sb.AppendLine();
        sb.AppendLine("| 探测项 | 目的 | 建议 |");
        sb.AppendLine("| --- | --- | --- |");
        foreach (var (name, purpose, advice) in ExtendedProbes())
            sb.AppendLine($"| {Md(name)} | {Md(purpose)} | {Md(advice)} |");
        sb.AppendLine();

        sb.AppendLine("## 建议安全包线");
        sb.AppendLine();
        sb.AppendLine("> 取各维度最后成功档 × 0.7，给突发与抖动留余量。");
        sb.AppendLine();
        sb.AppendLine("| 指标 | 建议值 | 已知官方值 |");
        sb.AppendLine("| --- | --- | --- |");
        var env = outcome.SafeEnvelope;
        sb.AppendLine($"| RPM | {Md(FmtPlain(env.RecommendedRpm, "RPM"))} | {Md(env.KnownRpm?.ToString("N0") ?? "—")} |");
        sb.AppendLine($"| TPM | {Md(FmtPlain(env.RecommendedTpm, "TPM"))} | {Md(env.KnownTpm?.ToString("N0") ?? "—")} |");
        sb.AppendLine($"| 输入 TPM | {Md(FmtPlain(env.RecommendedInputTpm, "TPM"))} | — |");
        sb.AppendLine($"| 输出 TPM | {Md(FmtPlain(env.RecommendedOutputTpm, "TPM"))} | — |");
        sb.AppendLine($"| 最大并发流 | {Md(FmtPlain(env.RecommendedConcurrency, "路"))} | — |");
        sb.AppendLine();

        sb.AppendLine("## 探测时间线");
        sb.AppendLine();
        sb.AppendLine("| 时间(s) | 维度 | 档位 | 结果 | 状态 | 延迟(ms) |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- |");
        if (outcome.Timeline.Count == 0)
        {
            sb.AppendLine("| — | — | — | — | — | — |");
        }
        else
        {
            foreach (var t in outcome.Timeline)
            {
                sb.AppendLine($"| {t.AtSeconds:F1} | {Md(QuotaService.DimensionName(t.Dimension))} | " +
                              $"{Md(t.Stage)} | {Md(t.Outcome)} | {t.StatusCode} | {t.LatencyMs:N0} |");
            }
        }
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine("Token Lens · 配额与限流画像");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ HTML 片段

    private static void AppendHero(StringBuilder sb, QuotaOutcome outcome, string baseUrl, string model,
        string protocol, DateTime generatedAt)
    {
        sb.AppendLine("<div class=\"hero\">");
        sb.AppendLine(ReportBrand.HeroHtml);
        sb.AppendLine("<h1>配额与限流画像</h1>");
        sb.AppendLine("<div class=\"sub\">阶梯加压探测 · RPM / TPM / 并发 / 突发</div>");
        sb.Append("<div class=\"meta\">");
        sb.Append("<span>端点 ").Append(E(baseUrl)).Append("</span>");
        sb.Append("<span>模型 ").Append(E(model)).Append("</span>");
        sb.Append("<span>协议 ").Append(E(protocol)).Append("</span>");
        sb.Append("<span>请求 ").Append(outcome.TotalRequests).Append("</span>");
        sb.Append("<span>耗时 ").Append(E(FormatDuration(outcome))).Append("</span>");
        sb.Append("<span>").Append(E(generatedAt.ToString("yyyy-MM-dd HH:mm:ss"))).Append("</span>");
        sb.AppendLine("</div></div>");
    }

    private static void AppendConditions(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine("<div class=\"section\"><h2>探测条件</h2><div class=\"conds\">");
        foreach (var (k, v) in ConditionPairs(outcome))
        {
            sb.Append("<div class=\"cond\"><div class=\"k\">").Append(E(k)).Append("</div><div class=\"v\">")
              .Append(E(v)).AppendLine("</div></div>");
        }
        sb.AppendLine("</div></div>");
    }

    private static string H(string name)
    {
        var plain = MetricGlossary.PlainFor(name);
        if (plain.Length == 0) return E(name);
        return $"<th>{E(name)}<span class=\"m-i\" title=\"{E(plain)}\" data-tip=\"{E(plain)}\">i</span></th>";
    }

    private static void AppendSummary(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine("<div class=\"section\"><h2>各维度结果</h2><div class=\"table-scroll\"><table>");
        sb.AppendLine($"<thead><tr>{H("维度")}{H("最后成功档")}{H("首个 429 档")}{H("429 次数")}" +
                      $"{H("限流行为")}{H("建议安全值")}{H("单流 tok/s")}{H("Retry-After")}</tr></thead><tbody>");
        if (outcome.Results.Count == 0)
            sb.AppendLine("<tr><td colspan=\"8\" style=\"color:#9ca3af\">无结果</td></tr>");
        foreach (var r in outcome.Results)
        {
            var tagClass = r.Behavior switch
            {
                QuotaThrottleBehavior.NotTriggered => "ok",
                QuotaThrottleBehavior.Queue => "warn",
                _ => "err",
            };
            sb.Append("<tr><td class=\"dim-name\">").Append(E(r.Name)).Append("</td>");
            sb.Append("<td class=\"num\">").Append(E(FmtMetric(r.Dimension, r.LastSuccessValue))).Append("</td>");
            sb.Append("<td class=\"num\">").Append(E(FmtMetric(r.Dimension, r.First429Value))).Append("</td>");
            sb.Append("<td class=\"num\">").Append(r.Count429).Append("</td>");
            sb.Append("<td><span class=\"tag ").Append(tagClass).Append("\">")
              .Append(E(r.BehaviorName)).Append("</span></td>");
            sb.Append("<td class=\"num\">").Append(E(FmtMetric(r.Dimension, r.SuggestedSafeValue))).Append("</td>");
            sb.Append("<td class=\"num\">").Append(r.AvgStreamTps is double tps ? tps.ToString("F1") : "—").Append("</td>");
            sb.Append("<td class=\"num\">").Append(E(r.RetryAfter ?? "—")).AppendLine("</td></tr>");
        }
        sb.AppendLine("</tbody></table></div></div>");
    }

    private static void AppendStageDetails(StringBuilder sb, QuotaOutcome outcome)
    {
        if (outcome.Results.All(r => r.Stages.Count == 0)) return;
        sb.AppendLine("<details class=\"fold\"><summary>分维度阶梯明细</summary><div class=\"section\"><h2>分维度阶梯明细</h2>");
        foreach (var r in outcome.Results)
        {
            if (r.Stages.Count == 0) continue;
            sb.Append("<h3>").Append(E(r.Name)).AppendLine("</h3>");
            sb.AppendLine("<div class=\"table-scroll\"><table>");
            sb.AppendLine($"<thead><tr>{H("档位")}{H("发出")}{H("成功")}{H("429")}{H("超时")}" +
                          $"{H("平均延迟(ms)")}{H("RPM")}{H("TPM")}{H("单流 tok/s")}{H("状态")}</tr></thead><tbody>");
            foreach (var s in r.Stages)
            {
                var tag = s.Tripped
                    ? "<span class=\"tag err\">触发限流</span>"
                    : "<span class=\"tag ok\">正常</span>";
                sb.Append("<tr><td class=\"num\">").Append(E(s.Label)).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.Issued).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.Success).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.Throttled).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.Timeouts).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.AvgLatencyMs.ToString("N0")).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.PeakRpm.ToString("N0")).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.PeakTpm.ToString("N0")).Append("</td>");
                sb.Append("<td class=\"num\">").Append(s.AvgStreamTps.ToString("F1")).Append("</td>");
                sb.Append("<td>").Append(tag).AppendLine("</td></tr>");
            }
            sb.AppendLine("</tbody></table></div>");
            if (!string.IsNullOrWhiteSpace(r.Note))
                sb.Append("<p style=\"color:#6b7280;font-size:12.5px\">").Append(E(r.Note)).AppendLine("</p>");
        }
        sb.AppendLine("</div></details>");
    }

    private static void AppendThrottleBehavior(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine("<div class=\"section\"><h2>429 行为说明</h2>");
        var tripped = outcome.Results.Where(r => r.Behavior != QuotaThrottleBehavior.NotTriggered).ToList();
        if (tripped.Count == 0)
        {
            sb.AppendLine("<ul class=\"notes\"><li>所有维度在请求预算内均未触发 429，未观察到限流行为。</li></ul></div>");
            return;
        }

        sb.AppendLine("<ul class=\"notes\">");
        foreach (var r in tripped)
        {
            var retry = string.IsNullOrEmpty(r.RetryAfter) ? "" : $"，Retry-After ≈ {r.RetryAfter}";
            sb.Append("<li><b>").Append(E(r.Name)).Append("</b>：").Append(E(r.BehaviorName))
              .Append("，429 共 ").Append(r.Count429).Append(" 次");
            if (r.CountTimeout > 0) sb.Append("，超时 ").Append(r.CountTimeout).Append(" 次");
            sb.Append(E(retry)).Append("。</li>");
        }
        sb.AppendLine("</ul>");
        sb.AppendLine("<p style=\"color:#6b7280;font-size:12.5px\">" +
                      "硬拒绝表示服务端立即返回 429（快速失败、无排队）；排队表示请求被挂起一段时间后才返回 429；" +
                      "超时表示迟迟无响应，被客户端判为超时。</p>");
        sb.AppendLine("</div>");
    }

    private static void AppendCauseAnalysis(StringBuilder sb, QuotaOutcome outcome)
    {
        var tripped = outcome.Results
            .Where(r => r.Behavior != QuotaThrottleBehavior.NotTriggered)
            .ToList();
        sb.AppendLine("<div class=\"section\"><h2>触发原因与错误归因</h2>");
        sb.AppendLine("<p class=\"note-line\">先列本次已观测到的触发原因，再列可能但未验证的原因。已观测 = 本次探测中出现 429/超时/错误；可能 = 需要额外探测或多 key 才能确认。</p>");

        sb.AppendLine("<h3>已观测到的触发原因</h3>");
        if (tripped.Count == 0)
        {
            sb.AppendLine("<p>本次请求预算内所有维度均未触发 429 或超时。</p>");
        }
        else
        {
            sb.AppendLine("<div class=\"table-scroll\"><table><thead><tr>" +
                          "<th>来源维度</th><th>最后成功</th><th>首次触发</th><th>429</th><th>超时</th>" +
                          "<th>行为</th><th>Retry-After</th><th>判断</th></tr></thead><tbody>");
            foreach (var r in tripped)
            {
                sb.AppendLine($"<tr><td class=\"dim-name\">{E(r.Name)}</td>" +
                              $"<td class=\"num\">{E(FmtMetric(r.Dimension, r.LastSuccessValue))}</td>" +
                              $"<td class=\"num\">{E(FmtMetric(r.Dimension, r.First429Value))}</td>" +
                              $"<td class=\"num\">{r.Count429}</td><td class=\"num\">{r.CountTimeout}</td>" +
                              $"<td>{E(r.BehaviorName)}</td><td>{E(r.RetryAfter ?? "—")}</td>" +
                              $"<td>{E(CauseOf(r.Dimension))}</td></tr>");
            }
            sb.AppendLine("</tbody></table></div>");
        }

        sb.AppendLine("<h3>错误类型分布（按档位聚合）</h3>");
        var groups = outcome.Timeline
            .GroupBy(t => string.IsNullOrWhiteSpace(t.Outcome) ? $"HTTP {t.StatusCode}" : t.Outcome)
            .OrderByDescending(g => g.Count())
            .ToList();
        if (groups.Count == 0)
        {
            sb.AppendLine("<p>没有可用的请求时间线。</p>");
        }
        else
        {
            sb.AppendLine("<div class=\"table-scroll\"><table><thead><tr><th>结果</th><th>档位次数</th><th>涉及维度</th><th>可能原因</th></tr></thead><tbody>");
            foreach (var g in groups)
            {
                var dims = string.Join("、", g.Select(t => QuotaService.DimensionName(t.Dimension)).Distinct());
                sb.AppendLine($"<tr><td>{E(g.Key)}</td><td class=\"num\">{g.Count()}</td>" +
                              $"<td>{E(dims)}</td><td>{E(ErrorCauseOf(g.Key, g.First().StatusCode))}</td></tr>");
            }
            sb.AppendLine("</tbody></table></div>");
        }

        sb.AppendLine("<h3>可能原因清单</h3><ul class=\"notes\">");
        foreach (var (text, observed) in PossibleCauses(outcome))
            sb.AppendLine($"<li>{(observed ? "<span class=\"tag err\">已观测</span> " : "<span class=\"tag muted\">未验证</span> ")}{E(text)}</li>");
        sb.AppendLine("</ul>");

        sb.AppendLine("<h3>建议排查顺序</h3><ol class=\"notes\">" +
                      "<li>先看 429 首次出现的维度：RPM、TPM、输入/输出 TPM、并发、突发哪一项先到顶。</li>" +
                      "<li>看 Retry-After：1–5 秒更像速率/突发桶；30–60 秒更像分钟窗口；更长可能是日/月额度或账号级限制。</li>" +
                      "<li>同一模型单 key 触发、其他 key 正常 → 单 key 配额；多模型同时触发 → 共享池或账号级配额。</li>" +
                      "<li>固定速率正常、固定并发触发 → 并发/在途上限；短突发触发、稳态正常 → burst 桶。</li>" +
                      "<li>只有长上下文请求触发 → 上下文长度或 prefill 资源；检查 413/400 错误体。</li>" +
                      "<li>400/401/403/404/422 不是限流：分别检查参数、鉴权、模型名和协议兼容性。</li>" +
                      "<li>5xx/超时/连接重置：查上游过载、网关/WAF、区域路由和客户端超时设置。</li>" +
                      "<li>确认是否有重试放大：429 后的自动重试会继续消耗 RPM/TPM，形成二次限流。</li>" +
                      "</ol>");

        sb.AppendLine("<h3>扩展探测项（本次未执行，可作为下一轮）</h3>");
        sb.AppendLine("<div class=\"table-scroll\"><table><thead><tr><th>探测项</th><th>目的</th><th>建议</th></tr></thead><tbody>");
        foreach (var (name, purpose, advice) in ExtendedProbes())
            sb.AppendLine($"<tr><td>{E(name)}</td><td>{E(purpose)}</td><td>{E(advice)}</td></tr>");
        sb.AppendLine("</tbody></table></div>");
        sb.AppendLine("</div>");
    }

    private static string CauseOf(QuotaDimension dimension) => dimension switch
    {
        QuotaDimension.Rpm => "RPM 配额或请求速率限流",
        QuotaDimension.Tpm => "总 TPM（输入+输出）配额",
        QuotaDimension.InputTpm => "输入 TPM / prefill 配额",
        QuotaDimension.OutputTpm => "输出 TPM / decode 配额",
        QuotaDimension.Concurrency => "并发流数或排队上限",
        QuotaDimension.Burst => "突发桶 / 短窗口速率",
        _ => "待确认",
    };

    private static string ErrorCauseOf(string outcome, int status)
    {
        if (status == 429 || outcome.Contains("429", StringComparison.Ordinal))
            return "限流：RPM/TPM/并发/突发或账号级配额";
        if (status == 0 || outcome.Contains("超时", StringComparison.Ordinal))
            return "超时：上游排队、过载、网络或客户端超时";
        if (status is 401 or 403)
            return "鉴权/权限：key、模型权限或组织策略";
        if (status == 404)
            return "模型或端点不存在，或协议路径不匹配";
        if (status == 413)
            return "请求体/上下文超过上限";
        if (status is 400 or 422)
            return "参数/协议不兼容或请求格式错误";
        if (status >= 500)
            return "上游服务或网关 5xx";
        return "其他错误，需结合错误体判断";
    }

    private static IEnumerable<(string Text, bool Observed)> PossibleCauses(QuotaOutcome outcome)
    {
        var tripped = outcome.Results.Where(r => r.Behavior != QuotaThrottleBehavior.NotTriggered).ToList();
        bool Hit(QuotaDimension d) => tripped.Any(r => r.Dimension == d);
        yield return ("RPM（每分钟请求数）到顶", Hit(QuotaDimension.Rpm));
        yield return ("总 TPM（输入+输出）到顶", Hit(QuotaDimension.Tpm));
        yield return ("输入 TPM / prefill 到顶", Hit(QuotaDimension.InputTpm));
        yield return ("输出 TPM / decode 到顶", Hit(QuotaDimension.OutputTpm));
        yield return ("并发流数或在途请求上限", Hit(QuotaDimension.Concurrency));
        yield return ("突发桶/短窗口速率（稳态正常、瞬时触发）", Hit(QuotaDimension.Burst));
        yield return ("日/月累计额度或预算耗尽（需要跨时间探测）", false);
        yield return ("单 key / 单账号 / 单 IP 限流（需要多 key 对照）", false);
        yield return ("模型级或共享池配额（多模型对照）", false);
        yield return ("固定窗口与滑动窗口边界（整分钟附近触发）", false);
        yield return ("缓存命中/未命中导致的有效 TPM 差异", false);
        yield return ("上下文长度或请求体过大（413/400）", false);
        yield return ("输出上限/截断（max_tokens 或 finish_reason=length）", false);
        yield return ("鉴权/权限（401/403）", false);
        yield return ("模型名/端点/协议不匹配（404/400/422）", false);
        yield return ("上游 5xx、过载、超时或连接重置", outcome.Timeline.Any(t => t.StatusCode == 0 || t.StatusCode >= 500));
        yield return ("网关/WAF/内容安全拦截", false);
        yield return ("429 后自动重试放大 RPM/TPM", false);
        yield return ("长流空闲超时或流式中断", false);
    }

    private static IEnumerable<(string Name, string Purpose, string Advice)> ExtendedProbes()
    {
        yield return ("上下文上限", "测 4K/16K/32K/64K/128K 输入是否被接受", "每档单请求，观察 413/400 与 TTFT");
        yield return ("输出上限/截断", "测 1K/2K/4K/8K 输出是否被截断", "检查 finish_reason=length 与 400/422");
        yield return ("多 key 分摊", "区分单 key 配额与账号/共享池配额", "准备 2–3 个 key，同模型同负载对照");
        yield return ("日/月额度", "确认是否有累计预算", "隔时间窗口复测，或查账单/用量接口");
        yield return ("限流响应头", "读取 x-ratelimit-remaining/reset", "优先用响应头而不是只靠 429 推断");
        yield return ("缓存命中差异", "比较冷缓存/热缓存的 TPM 与 429", "固定前缀 + warmup 后复测");
        yield return ("模型共享池", "多模型同时打，观察是否互相挤占", "同 key 下两个模型并行压测");
        yield return ("窗口类型", "固定窗口 vs 滑动窗口", "在整分钟前后各打一轮");
        yield return ("重试放大", "429 后自动重试是否加剧限流", "关闭客户端重试复测");
        yield return ("长流超时", "超长流是否被网关切断", "单请求长输出 + 低速率");
    }

    private static void AppendEnvelope(StringBuilder sb, QuotaOutcome outcome)
    {
        var env = outcome.SafeEnvelope;
        sb.AppendLine("<div class=\"section\"><h2>建议安全包线</h2>");
        sb.AppendLine("<p style=\"color:#6b7280;font-size:12.5px;margin-top:-4px\">" +
                      "取各维度最后成功档 × 0.7，给突发与抖动留余量。</p>");
        sb.AppendLine("<div class=\"envelope\">");
        AppendEnv(sb, "RPM", env.RecommendedRpm, "RPM", "请求/分钟");
        AppendEnv(sb, "TPM", env.RecommendedTpm, "TPM", "输入 + 输出 token/分钟");
        AppendEnv(sb, "输入 TPM", env.RecommendedInputTpm, "TPM", "输入 token/分钟");
        AppendEnv(sb, "输出 TPM", env.RecommendedOutputTpm, "TPM", "输出 token/分钟");
        AppendEnv(sb, "最大并发流", env.RecommendedConcurrency, "路", "同时进行的流式请求");
        AppendEnv(sb, "官方参照", null, "", env.KnownRpm is null && env.KnownTpm is null
            ? "未提供已知官方值"
            : $"RPM {(env.KnownRpm?.ToString("N0") ?? "—")} · TPM {(env.KnownTpm?.ToString("N0") ?? "—")}");
        sb.AppendLine("</div></div>");
    }

    private static void AppendEnv(StringBuilder sb, string title, double? value, string unit, string desc)
    {
        sb.Append("<div class=\"env\"><div class=\"k\">").Append(E(title)).Append("</div><div class=\"v\">");
        if (value is { } v && !string.IsNullOrEmpty(unit))
            sb.Append(v.ToString("N0")).Append("<small>").Append(E(unit)).Append("</small>");
        else
            sb.Append("<span style=\"font-size:14px;font-weight:500;color:#6b7280\">—</span>");
        sb.Append("</div><div class=\"d\">").Append(E(desc)).AppendLine("</div></div>");
    }

    private static void AppendTimeline(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine("<details class=\"fold\"><summary>探测时间线</summary><div class=\"section\"><h2>探测时间线</h2><div class=\"table-scroll\"><table>");
        sb.AppendLine("<thead><tr><th>时间(s)</th><th>维度</th><th>档位</th><th>结果</th>" +
                      "<th>状态</th><th>延迟(ms)</th></tr></thead><tbody>");
        if (outcome.Timeline.Count == 0)
        {
            sb.AppendLine("<tr><td colspan=\"6\" style=\"color:#9ca3af\">无记录</td></tr>");
        }
        else
        {
            foreach (var t in outcome.Timeline)
            {
                var tag = t.StatusCode == 429
                    ? "<span class=\"tag err\">429</span>"
                    : t.StatusCode == 200
                        ? "<span class=\"tag ok\">200</span>"
                        : "<span class=\"tag muted\">—</span>";
                sb.Append("<tr><td class=\"num\">").Append(t.AtSeconds.ToString("F1")).Append("</td>");
                sb.Append("<td>").Append(E(QuotaService.DimensionName(t.Dimension))).Append("</td>");
                sb.Append("<td class=\"num\">").Append(E(t.Stage)).Append("</td>");
                sb.Append("<td>").Append(E(t.Outcome)).Append("</td>");
                sb.Append("<td>").Append(tag).Append("</td>");
                sb.Append("<td class=\"num\">").Append(t.LatencyMs.ToString("N0")).AppendLine("</td></tr>");
            }
        }
        sb.AppendLine("</tbody></table></div></div></details>");
    }

    // ------------------------------------------------------------------ 辅助

    private static IEnumerable<(string Key, string Value)> ConditionPairs(QuotaOutcome outcome)
    {
        var o = outcome.Options;
        var dims = string.Join("、", ProbeOrderName(o.Dimensions));
        yield return ("探测维度", dims.Length == 0 ? "无" : dims);
        yield return ("每维度请求预算", $"{o.MaxRequestsPerProbe}");
        yield return ("速率阶梯", $"{o.StartRate:0.#} → {o.MaxRate:0.#} req/s");
        yield return ("每档保持", $"{o.RampHoldSeconds} s（受预算约束压缩）");
        yield return ("并发上限", $"{o.MaxConcurrent} 路");
        yield return ("每请求输入/输出", $"{o.InputTokens} / {o.OutputTokens} token");
        yield return ("遇首个 429", o.StopOnFirst429 ? "立即结束该维度" : "继续加压");
        yield return ("档间冷却", $"{o.CooldownMs} ms");
        yield return ("总请求数", outcome.TotalRequests.ToString("N0"));
        yield return ("探测耗时", FormatDuration(outcome));
        yield return ("状态", outcome.Cancelled ? "已取消（结果不完整）" : "完成");
    }

    private static IEnumerable<string> ProbeOrderName(QuotaDimension dimensions)
    {
        var order = new[]
        {
            QuotaDimension.Rpm, QuotaDimension.Tpm, QuotaDimension.InputTpm,
            QuotaDimension.OutputTpm, QuotaDimension.Concurrency, QuotaDimension.Burst,
        };
        return order.Where(d => (dimensions & d) != 0).Select(QuotaService.DimensionName);
    }

    private static string FormatDuration(QuotaOutcome outcome)
    {
        var seconds = (outcome.FinishedAt - outcome.StartedAt).TotalSeconds;
        if (seconds < 1) return "<1 秒";
        return seconds < 60 ? $"{seconds:F0} 秒" : $"{seconds / 60:F1} 分钟";
    }

    private static string FmtMetric(QuotaDimension dimension, double? value)
        => value is null ? "—" : FmtPlain(value, QuotaService.DimensionUnit(dimension));

    private static string FmtPlain(double? value, string unit)
        => value is null ? "—" : $"{value.Value:N0} {unit}".Trim();

    private static string E(string? text) => WebUtility.HtmlEncode(text ?? "");

    private static string Md(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "—";
        return text.Replace("|", "\\|").Replace("\n", " ").Replace("\r", " ");
    }
}
