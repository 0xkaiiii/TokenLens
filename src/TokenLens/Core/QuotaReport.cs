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
    :root{--muted:#6b7280;--line:#e5e7eb;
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
    .env .v.state{font-size:16px;color:var(--ink)}
    details.fold>h3:first-of-type{margin-top:4px}
    details.fold .table-scroll{margin-top:6px}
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

    private static bool IsTripped(QuotaDimensionResult r)
        => r.Count429 > 0 || r.CountTimeout > 0 || r.Behavior != QuotaThrottleBehavior.NotTriggered;

    private static double? SafeValue(QuotaDimensionResult r)
        => IsTripped(r) ? r.SuggestedSafeValue : null;

    private static bool IsTimelineError(QuotaTimelineEntry t)
    {
        if (t.StatusCode < 200 || t.StatusCode >= 300) return true;
        var o = t.Outcome ?? "";
        return o.Contains("429", StringComparison.Ordinal)
            || o.Contains("超时", StringComparison.Ordinal)
            || o.Contains("Timeout", StringComparison.OrdinalIgnoreCase)
            || o.Contains("错误", StringComparison.Ordinal)
            || o.Contains("error", StringComparison.OrdinalIgnoreCase)
            || o.Contains("失败", StringComparison.Ordinal)
            || o.Contains("failed", StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<QuotaTimelineEntry> ErrorTimeline(QuotaOutcome outcome)
        => outcome.Timeline.Where(IsTimelineError);

    private static string LowerBoundNote(QuotaDimension dim, double? lastSuccess)
        => lastSuccess is double v
            ? Loc.F("未触发 429，仅能确认不低于最后成功档 {0}", "Not triggered; only confirms ≥ last success level {0}", FmtMetric(dim, v))
            : Loc.T("未触发 429，但未记录到成功档", "Not triggered, but no successful level recorded");

    private static string SafeValueCellHtml(QuotaDimensionResult r)
    {
        if (IsTripped(r))
        {
            var safe = SafeValue(r);
            return E(safe is null
                ? Loc.T("已触发，无最后成功档", "Triggered; no last success level")
                : FmtMetric(r.Dimension, safe));
        }
        var tag = $"<span class='tag muted'>{E(Loc.T("未触发", "Not triggered"))}</span>";
        if (r.LastSuccessValue is double v)
            return tag + " <span class='muted'>" + E(Loc.F("仅确认 ≥ {0}", "only ≥ {0}", FmtMetric(r.Dimension, v))) + "</span>";
        return tag;
    }

    private static string SafeValueMd(QuotaDimensionResult r)
    {
        if (IsTripped(r))
        {
            var safe = SafeValue(r);
            return safe is null
                ? Loc.T("已触发，无最后成功档", "Triggered; no last success level")
                : FmtMetric(r.Dimension, safe);
        }
        return r.LastSuccessValue is double v
            ? Loc.F("未触发（仅确认 ≥ {0}）", "Not triggered (only ≥ {0})", FmtMetric(r.Dimension, v))
            : Loc.T("未触发", "Not triggered");
    }

    private static string TriggerCellHtml(QuotaDimensionResult r)
        => IsTripped(r) ? E(CauseOf(r.Dimension)) : E(Loc.T("未触发", "Not triggered"));

    private static string TriggerCellMd(QuotaDimensionResult r)
        => IsTripped(r) ? CauseOf(r.Dimension) : Loc.T("未触发", "Not triggered");

    private static string BehaviorDetail(QuotaThrottleBehavior behavior) => behavior switch
    {
        QuotaThrottleBehavior.HardReject => Loc.T("服务端立即返回 429（快速失败、无排队）", "the server returns 429 immediately (fast failure, no queueing)"),
        QuotaThrottleBehavior.Queue => Loc.T("请求被挂起一段时间后才返回 429", "the request is held for a while before returning 429"),
        QuotaThrottleBehavior.Timeout => Loc.T("迟迟无响应，被客户端判为超时", "no response arrives until the client times out"),
        _ => Loc.T("未触发限流", "Not triggered"),
    };

    private static string BehaviorDescription(QuotaThrottleBehavior behavior)
        => behavior == QuotaThrottleBehavior.NotTriggered
            ? BehaviorDetail(behavior)
            : (Loc.IsEnglish ? "Throttling: " : "限流表现：") + BehaviorDetail(behavior);

    private static string EnvelopeConclusionHtml(QuotaOutcome outcome)
    {
        var tripped = outcome.Results.Where(IsTripped).ToList();
        if (tripped.Count == 0)
            return Loc.T("本次请求预算内所有已探测维度均未触发 429 或超时。未触发不等于没有上限，下列结果只能作为观测下限，不能视为安全包线。",
                "No probed dimension triggered 429 or timeout within the request budget. Not triggering does not mean there is no limit; the values below are only observed lower bounds, not a safe envelope.");
        var names = string.Join(Loc.T("、", ", "), tripped.Select(r => r.Name));
        return Loc.F("本次有 {0} 个维度触发限流：{1}。仅对已触发维度按“最后成功档 × 0.7”给出建议安全值；未触发维度只给观测下限，不代表可长期使用。",
            "{0} dimension(s) triggered throttling: {1}. Recommended safe values apply only to triggered dimensions (last success level × 0.7); untriggered dimensions show observed lower bounds only and are not long-term safe limits.",
            tripped.Count, names);
    }

    public static string Html(QuotaOutcome outcome, string baseUrl, string model, string protocol,
        DateTime generatedAt)
    {
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine($"<html lang=\"{Loc.T("zh-CN", "en")}\"><head><meta charset=\"utf-8\">");
        sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.AppendLine($"<title>{Loc.T("配额与限流画像", "Quota & Rate Limit Profile")} · Token Lens</title>");
        sb.Append("<style>").Append(ReportStyles.Compose(Css)).AppendLine("</style></head><body>");
        sb.AppendLine("<div class=\"page\">");

        AppendHero(sb, outcome, baseUrl, model, protocol, generatedAt);
        if (!string.IsNullOrEmpty(outcome.Error))
            sb.Append($"<div class=\"section\"><h2>{Loc.T("预检失败", "Precheck Failed")}</h2><p>")
              .Append(E(outcome.Error)).AppendLine("</p></div>");

        AppendEnvelope(sb, outcome);
        AppendSummary(sb, outcome);
        AppendBehaviorAndErrors(sb, outcome);
        AppendConditions(sb, outcome);
        AppendStageDetails(sb, outcome);
        AppendTimeline(sb, outcome);
        AppendDiagnostics(sb, outcome);

        sb.Append($"<div class=\"footer\">{ReportBrand.FooterLine}（v{ReportBrand.Version}）· {Loc.T("配额与限流画像", "Quota & Rate Limit Profile")} · {Loc.T("生成于", "Generated at")} ")
          .Append(E(generatedAt.ToString("yyyy-MM-dd HH:mm:ss"))).AppendLine("</div>");
        sb.AppendLine("</div>").AppendLine(RefineScript).AppendLine("</body></html>");
        return sb.ToString();
    }

    public static string Markdown(QuotaOutcome outcome, string baseUrl, string model, string protocol,
        DateTime generatedAt)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {Loc.T("配额与限流画像", "Quota & Rate Limit Profile")} · Token Lens").AppendLine();
        var sep = Loc.T("：", ": ");
        sb.AppendLine($"- {Loc.T("端点", "Endpoint")}{sep}`{baseUrl}`");
        sb.AppendLine($"- {Loc.T("模型", "Model")}{sep}`{model}`");
        sb.AppendLine($"- {Loc.T("协议", "Protocol")}{sep}{protocol}");
        sb.AppendLine($"- {Loc.T("生成时间", "Generated")}{sep}{generatedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- {Loc.T("探测开始", "Probe started")}{sep}{outcome.StartedAt:HH:mm:ss}{Loc.T("，结束：", ", ended: ")}{outcome.FinishedAt:HH:mm:ss}");
        sb.AppendLine($"- {Loc.T("总请求数", "Total Requests")}{sep}{outcome.TotalRequests}");
        if (outcome.Cancelled) sb.AppendLine($"- {Loc.T("状态", "Status")}{sep}{Loc.T("已取消（结果不完整）", "Cancelled (incomplete results)")}");
        if (!string.IsNullOrEmpty(outcome.Error)) sb.AppendLine($"- {Loc.T("错误", "Error")}{sep}{outcome.Error}");
        sb.AppendLine();

        // 一、结论与建议包线
        sb.AppendLine($"## {Loc.T("一、结论与建议包线", "1. Conclusion & Recommended Envelope")}").AppendLine();
        sb.AppendLine("> " + Loc.T("未触发不等于没有上限：未触发仅表示本次请求预算内未出现 429/超时，只能确认不低于最后成功档，不能作为可长期使用的安全值。",
            "Not triggering does not mean there is no limit: it only means no 429/timeout appeared within the request budget; the value confirms a lower bound, not a long-term safe limit."));
        sb.AppendLine("> " + EnvelopeConclusionHtml(outcome)).AppendLine();
        sb.AppendLine($"| {Loc.T("指标", "Metric")} | {Loc.T("建议安全值 / 观测边界", "Recommended / Observed Bound")} | {Loc.T("已知官方值", "Known Official Value")} | {Loc.T("说明", "Explanation")} |");
        sb.AppendLine("| --- | --- | --- | --- |");
        foreach (var dim in new[] { QuotaDimension.Rpm, QuotaDimension.Tpm, QuotaDimension.InputTpm, QuotaDimension.OutputTpm, QuotaDimension.Concurrency })
        {
            var r = outcome.Find(dim);
            var name = QuotaService.DimensionName(dim);
            string value, desc;
            if (r is null)
            {
                value = Loc.T("—（本次未探测）", "— (not probed this run)");
                desc = Loc.T("未执行该维度探测，不能推断上限。", "This dimension was not probed; no limit can be inferred.");
            }
            else if (IsTripped(r))
            {
                value = SafeValue(r) is double sv
                    ? FmtMetric(dim, sv)
                    : Loc.T("已触发，但无最后成功档", "Triggered, but no last success level");
                desc = Loc.F("最后成功档 × 0.7，给突发与抖动留余量。", "Last success level × 0.7, leaving headroom for bursts and jitter.");
            }
            else if (r.LastSuccessValue is double lv)
            {
                value = Loc.T("未触发", "Not triggered");
                desc = Loc.F("本次未触发 429，仅能确认不低于最后成功档 {0}，不能视为安全上限。",
                    "No 429 triggered this run; only confirms ≥ last success level {0}; not a safe upper limit.", FmtMetric(dim, lv));
            }
            else
            {
                value = Loc.T("未触发", "Not triggered");
                desc = Loc.T("本次未触发 429，但未记录到最后成功档。", "No 429 triggered this run, but no last success level was recorded.");
            }
            var known = dim == QuotaDimension.Rpm ? outcome.SafeEnvelope.KnownRpm?.ToString("N0") ?? "—"
                : dim == QuotaDimension.Tpm ? outcome.SafeEnvelope.KnownTpm?.ToString("N0") ?? "—" : "—";
            sb.AppendLine($"| {Md(name)} | {Md(value)} | {Md(known)} | {Md(desc)} |");
        }
        sb.AppendLine();

        // 二、各维度结果主表
        sb.AppendLine($"## {Loc.T("二、各维度结果", "2. Results by Dimension")}").AppendLine();
        sb.AppendLine("> " + Loc.T("结果表中未触发的维度只展示观测下限，不显示“最后成功档 × 0.7”的伪安全值。",
            "For untriggered dimensions the results table shows observed lower bounds only, not a pseudo-safe value of “last success × 0.7”."));
        sb.AppendLine();
        sb.AppendLine($"| {Loc.T("维度", "Dimension")} | {Loc.T("最后成功档", "Last Success Level")} | {Loc.T("首个 429 档", "First 429 Level")} | {Loc.T("429 次数", "429 Count")} | {Loc.T("限流行为", "Throttle Behavior")} | {Loc.T("触发判断 / 原因", "Trigger / Cause")} | {Loc.T("单流 tok/s", "Stream tok/s")} | Retry-After |");
        sb.AppendLine("| --- | ---: | ---: | ---: | --- | --- | ---: | --- |");
        if (outcome.Results.Count == 0)
            sb.AppendLine($"| {Loc.T("（无）", "(none)")} | — | — | — | — | — | — | — | — |");
        foreach (var r in outcome.Results)
        {
            sb.AppendLine($"| {Md(r.Name)} | {Md(FmtMetric(r.Dimension, r.LastSuccessValue))} | " +
                          $"{Md(FmtMetric(r.Dimension, r.First429Value))} | {r.Count429} | {Md(r.BehaviorName)} | " +
                          $"{Md(TriggerCellMd(r))} | " +
                          $"{(r.AvgStreamTps is double tps ? tps.ToString("F1") : "—")} | {Md(r.RetryAfter ?? "—")} |");
        }
        sb.AppendLine();

        // 三、429 行为与错误分布
        sb.AppendLine($"## {Loc.T("三、429 行为与错误分布", "3. 429 Behavior & Error Distribution")}").AppendLine();
        var tripped = outcome.Results.Where(IsTripped).ToList();
        if (tripped.Count == 0)
        {
            sb.AppendLine(Loc.T("本次探测未触发 429，未观察到限流行为。", "No 429 was triggered in this run; no throttling behavior was observed.")).AppendLine();
        }
        else
        {
            sb.AppendLine(Loc.T("本次观测到的限流行为：", "Throttling behaviors observed in this run:")).AppendLine();
            foreach (var b in tripped.Select(r => r.Behavior).Distinct())
                sb.AppendLine($"- {BehaviorDescription(b)}");
            sb.AppendLine();
        }
        var errors = ErrorTimeline(outcome).ToList();
        if (errors.Count == 0)
        {
            sb.AppendLine(Loc.T("本次探测没有失败或错误记录。", "No failed or error records in this run.")).AppendLine();
        }
        else
        {
            sb.AppendLine($"### {Loc.T("错误类型分布（仅失败记录）", "Error Type Distribution (Failures Only)")}").AppendLine();
            sb.AppendLine($"| {Loc.T("结果", "Outcome")} | {Loc.T("记录次数", "Count")} | {Loc.T("涉及维度", "Dimensions")} | {Loc.T("可能原因", "Possible Cause")} |");
            sb.AppendLine("| --- | ---: | --- | --- |");
            var groups = errors
                .GroupBy(t => string.IsNullOrWhiteSpace(t.Outcome) ? $"HTTP {t.StatusCode}" : t.Outcome)
                .OrderByDescending(g => g.Count());
            foreach (var g in groups)
                sb.AppendLine($"| {Md(g.Key)} | {g.Count()} | {Md(string.Join(Loc.T("、", ", "), g.Select(t => QuotaService.DimensionName(t.Dimension)).Distinct()))} | {Md(ErrorCauseOf(g.Key, g.First().StatusCode))} |");
            sb.AppendLine();
        }

        // 附录
        sb.AppendLine($"## {Loc.T("附录一：探测配置与条件", "Appendix 1: Probe Configuration & Conditions")}").AppendLine();
        sb.AppendLine($"| {Loc.T("项目", "Item")} | {Loc.T("值", "Value")} |");
        sb.AppendLine("| --- | --- |");
        foreach (var (k, v) in ConditionPairs(outcome))
            sb.AppendLine($"| {Md(k)} | {Md(v)} |");
        sb.AppendLine();

        sb.AppendLine($"## {Loc.T("附录二：分维度阶梯明细", "Appendix 2: Per-Dimension Stage Details")}").AppendLine();
        var hasStages = false;
        foreach (var r in outcome.Results)
        {
            if (r.Stages.Count == 0) continue;
            hasStages = true;
            sb.AppendLine($"### {r.Name}").AppendLine();
            sb.AppendLine($"| {Loc.T("档位", "Level")} | {Loc.T("发出", "Issued")} | {Loc.T("成功", "Success")} | 429 | {Loc.T("超时", "Timeout")} | {Loc.T("平均延迟(ms)", "Avg Latency (ms)")} | RPM | TPM | {Loc.T("单流 tok/s", "Stream tok/s")} | {Loc.T("状态", "Status")} |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var st in r.Stages)
            {
                sb.AppendLine($"| {Md(st.Label)} | {st.Issued} | {st.Success} | {st.Throttled} | {st.Timeouts} | " +
                              $"{st.AvgLatencyMs:N0} | {st.PeakRpm:N0} | {st.PeakTpm:N0} | {st.AvgStreamTps:F1} | " +
                              $"{(st.Tripped ? Loc.T("触发限流", "Throttled") : Loc.T("正常", "OK"))} |");
            }
            if (!string.IsNullOrWhiteSpace(r.Note))
                sb.AppendLine().AppendLine($"> {r.Note}");
            sb.AppendLine();
        }
        if (!hasStages)
            sb.AppendLine(Loc.T("没有阶梯明细。", "No stage details.")).AppendLine();

        sb.AppendLine($"## {Loc.T("附录三：探测时间线", "Appendix 3: Probe Timeline")}").AppendLine();
        sb.AppendLine($"| {Loc.T("时间(s)", "Time (s)")} | {Loc.T("维度", "Dimension")} | {Loc.T("档位", "Level")} | {Loc.T("结果", "Outcome")} | {Loc.T("状态码", "Status")} | {Loc.T("延迟(ms)", "Latency (ms)")} |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- |");
        if (outcome.Timeline.Count == 0)
            sb.AppendLine("| — | — | — | — | — | — |");
        foreach (var t in outcome.Timeline)
            sb.AppendLine($"| {t.AtSeconds:F1} | {Md(QuotaService.DimensionName(t.Dimension))} | {Md(t.Stage)} | {Md(t.Outcome)} | {t.StatusCode} | {t.LatencyMs:N0} |");
        sb.AppendLine();

        sb.AppendLine($"## {Loc.T("附录四：可能原因与扩展探测建议", "Appendix 4: Possible Causes & Extended Probes")}").AppendLine();
        sb.AppendLine($"### {Loc.T("可能原因清单", "Possible Causes Checklist")}").AppendLine();
        foreach (var (text, observed) in PossibleCauses(outcome))
            sb.AppendLine($"- {Loc.T(observed ? "**已观测**" : "未验证", observed ? "**Observed**" : "Unverified")}{Loc.T("：", ": ")}{text}");
        sb.AppendLine();
        sb.AppendLine($"### {Loc.T("建议排查顺序", "Recommended Investigation Order")}").AppendLine();
        sb.AppendLine(Loc.T(
            "1. 先看 429 首次出现的维度：RPM、TPM、输入/输出 TPM、并发哪一项先到顶。\n" +
            "2. 看 Retry-After：1–5 秒更像速率/突发桶；30–60 秒更像分钟窗口；更长可能是日/月额度。\n" +
            "3. 单 key 触发、其他 key 正常 → 单 key 配额；多模型同时触发 → 共享池或账号级配额。\n" +
            "4. 固定速率正常、固定并发触发 → 并发上限；短时突发触发而稳态正常 → 可能是突发桶或短窗口限流。\n" +
            "5. 只有长上下文触发 → 上下文长度或 prefill 资源；检查 413/400 错误体。\n" +
            "6. 400/401/403/404/422 不是限流：分别检查参数、鉴权、模型名和协议兼容性。\n" +
            "7. 5xx/超时/连接重置：查上游过载、网关/WAF、区域路由和客户端超时。\n" +
            "8. 确认 429 后的自动重试是否放大了 RPM/TPM。",
            "1. Check which dimension hit 429 first: RPM, TPM, input/output TPM, or concurrency.\n" +
            "2. Check Retry-After: 1–5 s suggests a rate/burst bucket; 30–60 s suggests a per-minute window; longer may indicate daily/monthly quota.\n" +
            "3. Triggered with a single key but other keys are fine → per-key quota; triggered across multiple models → shared pool or account-level quota.\n" +
            "4. Fixed rate is fine but fixed concurrency triggers → concurrency cap; short bursts trigger while steady state is fine → possible burst bucket or short-window limit.\n" +
            "5. Only long-context requests trigger → context length or prefill resources; inspect 413/400 error bodies.\n" +
            "6. 400/401/403/404/422 are not rate limiting: check parameters, authentication, model name, and protocol compatibility respectively.\n" +
            "7. 5xx/timeout/connection reset: check upstream overload, gateway/WAF, regional routing, and client timeout.\n" +
            "8. Confirm whether automatic retries after 429 amplify RPM/TPM."));
        sb.AppendLine();
        sb.AppendLine($"### {Loc.T("扩展探测项（本次未执行）", "Extended Probes (Not Run This Time)")}").AppendLine();
        sb.AppendLine($"| {Loc.T("探测项", "Probe")} | {Loc.T("目的", "Purpose")} | {Loc.T("建议", "Recommendation")} |");
        sb.AppendLine("| --- | --- | --- |");
        foreach (var (name, purpose, advice) in ExtendedProbes())
            sb.AppendLine($"| {Md(name)} | {Md(purpose)} | {Md(advice)} |");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine($"Token Lens · {Loc.T("配额与限流画像", "Quota & Rate Limit Profile")} · v{ReportBrand.Version} · {Loc.T("生成于", "Generated at")} {generatedAt:yyyy-MM-dd HH:mm:ss}");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ HTML 片段

    private static void AppendHero(StringBuilder sb, QuotaOutcome outcome, string baseUrl, string model,
        string protocol, DateTime generatedAt)
    {
        sb.AppendLine("<div class=\"hero\">");
        sb.AppendLine(ReportBrand.HeroHtml);
        sb.AppendLine($"<h1>{Loc.T("配额与限流画像", "Quota & Rate Limit Profile")}</h1>");
        sb.AppendLine($"<div class=\"sub\">{Loc.T("阶梯加压探测 · RPM / TPM / 输入输出 TPM / 并发", "Stepped Ramp Probe · RPM / TPM / Input-Output TPM / Concurrency")}</div>");
        sb.Append("<div class=\"meta\">");
        sb.Append($"<span>{Loc.T("端点", "Endpoint")} ").Append(E(baseUrl)).Append("</span>");
        sb.Append($"<span>{Loc.T("模型", "Model")} ").Append(E(model)).Append("</span>");
        sb.Append($"<span>{Loc.T("协议", "Protocol")} ").Append(E(protocol)).Append("</span>");
        sb.Append($"<span>{Loc.T("请求", "Requests")} ").Append(outcome.TotalRequests).Append("</span>");
        sb.Append($"<span>{Loc.T("耗时", "Duration")} ").Append(E(FormatDuration(outcome))).Append("</span>");
        sb.Append("<span>").Append(E(generatedAt.ToString("yyyy-MM-dd HH:mm:ss"))).Append("</span>");
        sb.AppendLine("</div></div>");
    }

    private static void AppendConditions(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine("<details class=\"fold\"><summary>" + Loc.T("附录一：探测配置与条件", "Appendix 1: Probe Configuration & Conditions") + "</summary><div class=\"conds\">");
        foreach (var (k, v) in ConditionPairs(outcome))
        {
            sb.Append("<div class=\"cond\"><div class=\"k\">").Append(E(k)).Append("</div><div class=\"v\">")
              .Append(E(v)).AppendLine("</div></div>");
        }
        sb.AppendLine("</div></details>");
    }

    private static string H(string name, string en, bool num = false)
    {
        var plain = MetricGlossary.PlainFor(name);
        var display = Loc.T(name, en);
        var cls = num ? " class=\"num\"" : "";
        if (plain.Length == 0) return $"<th{cls}>{E(display)}</th>";
        return $"<th{cls}>{E(display)}<span class=\"m-i\" title=\"{E(plain)}\" data-tip=\"{E(plain)}\">i</span></th>";
    }

    private static void AppendSummary(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine($"<div class=\"section\"><h2>{Loc.T("二、各维度结果", "2. Results by Dimension")}</h2>");
        sb.AppendLine("<p class=\"note-line\">" + Loc.T("未触发的维度只展示观测下限，不计算“最后成功档 × 0.7”的伪安全值；安全值仅对实际触发 429 或超时的维度给出。",
            "Untriggered dimensions show observed lower bounds only, without a “last success × 0.7” pseudo-safe value; recommended safe values are given only for dimensions that actually triggered 429 or timeout.") + "</p>");
        sb.AppendLine("<div class=\"table-scroll\"><table>");
        sb.AppendLine($"<thead><tr>{H("维度", "Dimension")}{H("最后成功档", "Last Success Level", true)}{H("首个 429 档", "First 429 Level", true)}{H("429 次数", "429 Count", true)}" +
                      $"{H("限流行为", "Throttle Behavior")}{H("触发判断 / 原因", "Trigger / Cause")}{H("单流 tok/s", "Stream tok/s", true)}{H("Retry-After", "Retry-After", true)}</tr></thead><tbody>");
        if (outcome.Results.Count == 0)
            sb.AppendLine($"<tr><td colspan=\"8\" style=\"color:#9ca3af\">{Loc.T("无结果", "No results")}</td></tr>");
        foreach (var r in outcome.Results)
        {
            var tagClass = IsTripped(r) ? (r.Behavior == QuotaThrottleBehavior.Queue ? "warn" : "err") : "ok";
            sb.Append("<tr><td class=\"dim-name\">").Append(E(r.Name)).Append("</td>");
            sb.Append("<td class=\"num\">").Append(E(FmtMetric(r.Dimension, r.LastSuccessValue))).Append("</td>");
            sb.Append("<td class=\"num\">").Append(E(FmtMetric(r.Dimension, r.First429Value))).Append("</td>");
            sb.Append("<td class=\"num\">").Append(r.Count429).Append("</td>");
            sb.Append("<td><span class=\"tag ").Append(tagClass).Append("\">")
              .Append(E(r.BehaviorName)).Append("</span></td>");
            sb.Append("<td>").Append(TriggerCellHtml(r)).Append("</td>");
            sb.Append("<td class=\"num\">").Append(r.AvgStreamTps is double tps ? tps.ToString("F1") : "—").Append("</td>");
            sb.Append("<td class=\"num\">").Append(E(r.RetryAfter ?? "—")).AppendLine("</td></tr>");
        }
        sb.AppendLine("</tbody></table></div></div>");
    }

    private static void AppendStageDetails(StringBuilder sb, QuotaOutcome outcome)
    {
        if (outcome.Results.All(r => r.Stages.Count == 0)) return;
        sb.AppendLine($"<details class=\"fold\"><summary>{Loc.T("附录二：分维度阶梯明细", "Appendix 2: Per-Dimension Stage Details")}</summary>");
        foreach (var r in outcome.Results)
        {
            if (r.Stages.Count == 0) continue;
            sb.Append("<h3>").Append(E(r.Name)).AppendLine("</h3>");
            sb.AppendLine("<div class=\"table-scroll\"><table>");
            sb.AppendLine($"<thead><tr>{H("档位", "Level")}{H("发出", "Issued", true)}{H("成功", "Success", true)}{H("429", "429", true)}{H("超时", "Timeout", true)}" +
                          $"{H("平均延迟(ms)", "Avg Latency (ms)", true)}{H("RPM", "RPM", true)}{H("TPM", "TPM", true)}{H("单流 tok/s", "Stream tok/s", true)}{H("状态", "Status")}</tr></thead><tbody>");
            foreach (var st in r.Stages)
            {
                var tag = st.Tripped
                    ? $"<span class=\"tag err\">{Loc.T("触发限流", "Throttled")}</span>"
                    : $"<span class=\"tag ok\">{Loc.T("正常", "OK")}</span>";
                sb.Append("<tr><td>").Append(E(st.Label)).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.Issued).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.Success).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.Throttled).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.Timeouts).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.AvgLatencyMs.ToString("N0")).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.PeakRpm.ToString("N0")).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.PeakTpm.ToString("N0")).Append("</td>");
                sb.Append("<td class=\"num\">").Append(st.AvgStreamTps.ToString("F1")).Append("</td>");
                sb.Append("<td>").Append(tag).AppendLine("</td></tr>");
            }
            sb.AppendLine("</tbody></table></div>");
            if (!string.IsNullOrWhiteSpace(r.Note))
                sb.Append("<p style=\"color:#6b7280;font-size:12.5px\">").Append(E(r.Note)).AppendLine("</p>");
        }
        sb.AppendLine("</details>");
    }

    private static void AppendBehaviorAndErrors(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine($"<div class=\"section\"><h2>{Loc.T("三、429 行为与错误分布", "3. 429 Behavior & Error Distribution")}</h2>");
        sb.AppendLine($"<h3>{Loc.T("429 行为说明", "429 Behavior Notes")}</h3>");
        var tripped = outcome.Results.Where(IsTripped).ToList();
        if (tripped.Count == 0)
        {
            sb.AppendLine($"<p class=\"note-line\">{Loc.T("本次探测未触发 429，未观察到限流行为。", "No 429 was triggered in this run; no throttling behavior was observed.")}</p>");
        }
        else
        {
            sb.AppendLine($"<p class=\"note-line\">{Loc.T("本次观测到的限流行为类型如下；各维度具体次数与 Retry-After 已列在上表，此处不重复罗列。",
                "The throttling behavior types observed in this run are listed below; per-dimension counts and Retry-After are already in the table above and are not repeated here.")}</p>");
            sb.AppendLine("<ul class=\"notes\">");
            foreach (var behavior in tripped.Select(r => r.Behavior).Distinct())
            {
                var name = tripped.First(r => r.Behavior == behavior).BehaviorName;
                sb.Append("<li><b>").Append(E(name)).Append(Loc.IsEnglish ? "</b>: " : "</b>：").Append(E(BehaviorDetail(behavior))).AppendLine(Loc.IsEnglish ? ".</li>" : "。</li>");
            }
            sb.AppendLine("</ul>");
        }

        sb.AppendLine($"<h3>{Loc.T("错误类型分布（仅失败记录）", "Error Type Distribution (Failures Only)")}</h3>");
        var errors = ErrorTimeline(outcome).ToList();
        if (errors.Count == 0)
        {
            sb.AppendLine($"<p class=\"note-line\">{Loc.T("本次探测没有失败或错误记录。", "No failed or error records in this run.")}</p>");
        }
        else
        {
            sb.AppendLine($"<div class=\"table-scroll\"><table><thead><tr><th>{Loc.T("结果", "Outcome")}</th><th class=\"num\">{Loc.T("记录次数", "Count")}</th><th>{Loc.T("涉及维度", "Dimensions")}</th><th>{Loc.T("可能原因", "Possible Cause")}</th></tr></thead><tbody>");
            var groups = errors
                .GroupBy(t => string.IsNullOrWhiteSpace(t.Outcome) ? $"HTTP {t.StatusCode}" : t.Outcome)
                .OrderByDescending(g => g.Count());
            foreach (var g in groups)
            {
                var dims = string.Join(Loc.T("、", ", "), g.Select(t => QuotaService.DimensionName(t.Dimension)).Distinct());
                sb.AppendLine($"<tr><td>{E(g.Key)}</td><td class=\"num\">{g.Count()}</td>" +
                              $"<td>{E(dims)}</td><td>{E(ErrorCauseOf(g.Key, g.First().StatusCode))}</td></tr>");
            }
            sb.AppendLine("</tbody></table></div>");
        }
        sb.AppendLine("</div>");
    }

    private static void AppendDiagnostics(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine($"<details class=\"fold\"><summary>{Loc.T("附录四：可能原因与扩展探测建议", "Appendix 4: Possible Causes & Extended Probes")}</summary>");
        sb.AppendLine($"<h3>{Loc.T("可能原因清单", "Possible Causes Checklist")}</h3><ul class=\"notes\">");
        foreach (var (text, observed) in PossibleCauses(outcome))
            sb.AppendLine($"<li>{(observed ? $"<span class=\"tag err\">{Loc.T("已观测", "Observed")}</span>" : $"<span class=\"tag muted\">{Loc.T("未验证", "Unverified")}</span>")} {E(text)}</li>");
        sb.AppendLine("</ul>");

        sb.AppendLine($"<h3>{Loc.T("建议排查顺序", "Recommended Investigation Order")}</h3><ol class=\"notes\">" +
                      Loc.T(
                          "<li>先看 429 首次出现的维度：RPM、TPM、输入/输出 TPM、并发哪一项先到顶。</li>" +
                          "<li>看 Retry-After：1–5 秒更像速率/突发桶；30–60 秒更像分钟窗口；更长可能是日/月额度或账号级限制。</li>" +
                          "<li>同一模型单 key 触发、其他 key 正常 → 单 key 配额；多模型同时触发 → 共享池或账号级配额。</li>" +
                          "<li>固定速率正常、固定并发触发 → 并发/在途上限；短时突发触发而稳态正常 → 可能是突发桶或短窗口限流。</li>" +
                          "<li>只有长上下文请求触发 → 上下文长度或 prefill 资源；检查 413/400 错误体。</li>" +
                          "<li>400/401/403/404/422 不是限流：分别检查参数、鉴权、模型名和协议兼容性。</li>" +
                          "<li>5xx/超时/连接重置：查上游过载、网关/WAF、区域路由和客户端超时设置。</li>" +
                          "<li>确认是否有重试放大：429 后的自动重试会继续消耗 RPM/TPM，形成二次限流。</li>",
                          "<li>Check which dimension hit 429 first: RPM, TPM, input/output TPM, or concurrency.</li>" +
                          "<li>Check Retry-After: 1–5 s suggests a rate/burst bucket; 30–60 s suggests a per-minute window; longer may indicate daily/monthly quota or account-level limits.</li>" +
                          "<li>Same model triggers with one key but other keys are fine → per-key quota; triggers across multiple models → shared pool or account-level quota.</li>" +
                          "<li>Fixed rate is fine but fixed concurrency triggers → concurrency/in-flight cap; short bursts trigger while steady state is fine → possible burst bucket or short-window limit.</li>" +
                          "<li>Only long-context requests trigger → context length or prefill resources; inspect 413/400 error bodies.</li>" +
                          "<li>400/401/403/404/422 are not rate limiting: check parameters, authentication, model name, and protocol compatibility respectively.</li>" +
                          "<li>5xx/timeout/connection reset: check upstream overload, gateway/WAF, regional routing, and client timeout settings.</li>" +
                          "<li>Confirm whether retries amplify load: automatic retries after 429 keep consuming RPM/TPM and cause secondary throttling.</li>") +
                      "</ol>");

        sb.AppendLine($"<h3>{Loc.T("扩展探测项（本次未执行，可作为下一轮）", "Extended Probes (Not Run This Time; Optional Next Round)")}</h3>");
        sb.AppendLine($"<div class=\"table-scroll\"><table><thead><tr><th>{Loc.T("探测项", "Probe")}</th><th>{Loc.T("目的", "Purpose")}</th><th>{Loc.T("建议", "Recommendation")}</th></tr></thead><tbody>");
        foreach (var (name, purpose, advice) in ExtendedProbes())
            sb.AppendLine($"<tr><td>{E(name)}</td><td>{E(purpose)}</td><td>{E(advice)}</td></tr>");
        sb.AppendLine("</tbody></table></div>");
        sb.AppendLine("</details>");
    }

    private static string CauseOf(QuotaDimension dimension) => dimension switch
    {
        QuotaDimension.Rpm => Loc.T("RPM 配额或请求速率限流", "RPM quota or request rate limiting"),
        QuotaDimension.Tpm => Loc.T("总 TPM（输入+输出）配额", "Total TPM (input + output) quota"),
        QuotaDimension.InputTpm => Loc.T("输入 TPM / prefill 配额", "Input TPM / prefill quota"),
        QuotaDimension.OutputTpm => Loc.T("输出 TPM / decode 配额", "Output TPM / decode quota"),
        QuotaDimension.Concurrency => Loc.T("并发流数或排队上限", "Concurrent stream count or queueing cap"),
        _ => Loc.T("待确认", "To be confirmed"),
    };

    private static string ErrorCauseOf(string outcome, int status)
    {
        if (status == 429 || outcome.Contains("429", StringComparison.Ordinal))
            return Loc.T("限流：RPM/TPM/并发或账号级配额", "Rate limiting: RPM/TPM/concurrency or account-level quota");
        if (status == 0 || outcome.Contains("超时", StringComparison.Ordinal) || outcome.Contains("Timeout", StringComparison.OrdinalIgnoreCase))
            return Loc.T("超时：上游排队、过载、网络或客户端超时", "Timeout: upstream queueing, overload, network, or client timeout");
        if (status is 401 or 403)
            return Loc.T("鉴权/权限：key、模型权限或组织策略", "Authentication/authorization: key, model permission, or organization policy");
        if (status == 404)
            return Loc.T("模型或端点不存在，或协议路径不匹配", "Model or endpoint does not exist, or protocol path mismatch");
        if (status == 413)
            return Loc.T("请求体/上下文超过上限", "Request body/context exceeds the limit");
        if (status is 400 or 422)
            return Loc.T("参数/协议不兼容或请求格式错误", "Parameter/protocol incompatibility or malformed request");
        if (status >= 500)
            return Loc.T("上游服务或网关 5xx", "Upstream service or gateway 5xx");
        return Loc.T("其他错误，需结合错误体判断", "Other error; inspect the error body to determine");
    }

    private static IEnumerable<(string Text, bool Observed)> PossibleCauses(QuotaOutcome outcome)
    {
        var tripped = outcome.Results.Where(r => r.Behavior != QuotaThrottleBehavior.NotTriggered).ToList();
        bool Hit(QuotaDimension d) => tripped.Any(r => r.Dimension == d);
        yield return (Loc.T("RPM（每分钟请求数）到顶", "RPM (requests per minute) exhausted"), Hit(QuotaDimension.Rpm));
        yield return (Loc.T("总 TPM（输入+输出）到顶", "Total TPM (input + output) exhausted"), Hit(QuotaDimension.Tpm));
        yield return (Loc.T("输入 TPM / prefill 到顶", "Input TPM / prefill exhausted"), Hit(QuotaDimension.InputTpm));
        yield return (Loc.T("输出 TPM / decode 到顶", "Output TPM / decode exhausted"), Hit(QuotaDimension.OutputTpm));
        yield return (Loc.T("并发流数或在途请求上限", "Concurrent stream count or in-flight request cap"), Hit(QuotaDimension.Concurrency));
        yield return (Loc.T("日/月累计额度或预算耗尽（需要跨时间探测）", "Daily/monthly cumulative quota or budget exhausted (requires probing across time)"), false);
        yield return (Loc.T("单 key / 单账号 / 单 IP 限流（需要多 key 对照）", "Per-key / per-account / per-IP rate limit (requires multi-key comparison)"), false);
        yield return (Loc.T("模型级或共享池配额（多模型对照）", "Model-level or shared-pool quota (requires multi-model comparison)"), false);
        yield return (Loc.T("固定窗口与滑动窗口边界（整分钟附近触发）", "Fixed-window vs sliding-window boundary (triggers near minute boundaries)"), false);
        yield return (Loc.T("缓存命中/未命中导致的有效 TPM 差异", "Effective TPM difference from cache hit/miss"), false);
        yield return (Loc.T("上下文长度或请求体过大（413/400）", "Context length or request body too large (413/400)"), false);
        yield return (Loc.T("输出上限/截断（max_tokens 或 finish_reason=length）", "Output cap/truncation (max_tokens or finish_reason=length)"), false);
        yield return (Loc.T("鉴权/权限（401/403）", "Authentication/authorization (401/403)"), false);
        yield return (Loc.T("模型名/端点/协议不匹配（404/400/422）", "Model name/endpoint/protocol mismatch (404/400/422)"), false);
        yield return (Loc.T("上游 5xx、过载、超时或连接重置", "Upstream 5xx, overload, timeout, or connection reset"), outcome.Timeline.Any(t => t.StatusCode == 0 || t.StatusCode >= 500));
        yield return (Loc.T("网关/WAF/内容安全拦截", "Gateway/WAF/content safety blocking"), false);
        yield return (Loc.T("429 后自动重试放大 RPM/TPM", "Auto-retry after 429 amplifying RPM/TPM"), false);
        yield return (Loc.T("长流空闲超时或流式中断", "Long-stream idle timeout or stream interruption"), false);
    }

    private static IEnumerable<(string Name, string Purpose, string Advice)> ExtendedProbes()
    {
        yield return (Loc.T("上下文上限", "Context Cap"), Loc.T("测 4K/16K/32K/64K/128K 输入是否被接受", "Test whether 4K/16K/32K/64K/128K inputs are accepted"), Loc.T("每档单请求，观察 413/400 与 TTFT", "One request per level; watch 413/400 and TTFT"));
        yield return (Loc.T("输出上限/截断", "Output Cap/Truncation"), Loc.T("测 1K/2K/4K/8K 输出是否被截断", "Test whether 1K/2K/4K/8K outputs are truncated"), Loc.T("检查 finish_reason=length 与 400/422", "Check finish_reason=length and 400/422"));
        yield return (Loc.T("多 key 分摊", "Multi-key Split"), Loc.T("区分单 key 配额与账号/共享池配额", "Distinguish per-key quota from account/shared-pool quota"), Loc.T("准备 2–3 个 key，同模型同负载对照", "Prepare 2–3 keys; compare with the same model under the same load"));
        yield return (Loc.T("日/月额度", "Daily/Monthly Quota"), Loc.T("确认是否有累计预算", "Confirm whether there is a cumulative budget"), Loc.T("隔时间窗口复测，或查账单/用量接口", "Re-test across time windows or check billing/usage APIs"));
        yield return (Loc.T("限流响应头", "Rate Limit Headers"), Loc.T("读取 x-ratelimit-remaining/reset", "Read x-ratelimit-remaining/reset"), Loc.T("优先用响应头而不是只靠 429 推断", "Prefer response headers rather than inferring only from 429"));
        yield return (Loc.T("缓存命中差异", "Cache Hit Difference"), Loc.T("比较冷缓存/热缓存的 TPM 与 429", "Compare TPM and 429 for cold vs warm cache"), Loc.T("固定前缀 + warmup 后复测", "Use a fixed prefix + warmup, then re-test"));
        yield return (Loc.T("模型共享池", "Model Shared Pool"), Loc.T("多模型同时打，观察是否互相挤占", "Load multiple models simultaneously and observe contention"), Loc.T("同 key 下两个模型并行压测", "Stress two models in parallel under the same key"));
        yield return (Loc.T("窗口类型", "Window Type"), Loc.T("固定窗口 vs 滑动窗口", "Fixed window vs sliding window"), Loc.T("在整分钟前后各打一轮", "Run one round before and after the minute boundary"));
        yield return (Loc.T("重试放大", "Retry Amplification"), Loc.T("429 后自动重试是否加剧限流", "Whether auto-retry after 429 worsens throttling"), Loc.T("关闭客户端重试复测", "Re-test with client retries disabled"));
        yield return (Loc.T("长流超时", "Long-stream Timeout"), Loc.T("超长流是否被网关切断", "Whether very long streams are cut off by the gateway"), Loc.T("单请求长输出 + 低速率", "Single long-output request + low rate"));
    }

    private static void AppendEnvelope(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine($"<div class=\"section\"><h2>{Loc.T("一、结论与建议包线", "1. Conclusion & Recommended Envelope")}</h2>");
        sb.AppendLine("<p class=\"note-line\">" + Loc.T("未触发不等于没有上限：未触发仅表示本次请求预算内未出现 429/超时，只能确认不低于最后成功档，不能作为可长期使用的安全值。",
            "Not triggering does not mean there is no limit: it only means no 429/timeout appeared within the request budget; the value confirms a lower bound, not a long-term safe limit.") + "</p>");
        sb.AppendLine("<p class=\"note-line\">" + E(EnvelopeConclusionHtml(outcome)) + "</p>");
        sb.AppendLine("<div class=\"envelope\">");
        AppendEnvelopeCard(sb, outcome, QuotaDimension.Rpm, "RPM", "RPM");
        AppendEnvelopeCard(sb, outcome, QuotaDimension.Tpm, "TPM", "TPM");
        AppendEnvelopeCard(sb, outcome, QuotaDimension.InputTpm, Loc.T("输入 TPM", "Input TPM"), "TPM");
        AppendEnvelopeCard(sb, outcome, QuotaDimension.OutputTpm, Loc.T("输出 TPM", "Output TPM"), "TPM");
        AppendEnvelopeCard(sb, outcome, QuotaDimension.Concurrency, Loc.T("最大并发流", "Max Concurrent Streams"), Loc.T("路", "streams"));

        var env = outcome.SafeEnvelope;
        if (env.KnownRpm is not null || env.KnownTpm is not null)
        {
            var parts = new List<string>();
            if (env.KnownRpm is not null) parts.Add($"RPM {env.KnownRpm.Value:N0}");
            if (env.KnownTpm is not null) parts.Add($"TPM {env.KnownTpm.Value:N0}");
            sb.AppendLine("<div class=\"env\"><div class=\"k\">" + E(Loc.T("官方参照", "Official Reference")) + "</div>");
            sb.AppendLine("<div class=\"v state\">" + E(string.Join(" · ", parts)) + "</div>");
            sb.AppendLine("<div class=\"d\">" + E(Loc.T("已知官方值，仅作对照，不参与本次建议值计算。", "Known official values, for reference only; not used to calculate recommended values.")) + "</div></div>");
        }
        sb.AppendLine("</div></div>");
    }

    private static void AppendEnvelopeCard(StringBuilder sb, QuotaOutcome outcome, QuotaDimension dim, string title, string unit)
    {
        var r = outcome.Find(dim);
        sb.Append("<div class=\"env\"><div class=\"k\">").Append(E(title)).Append("</div>");
        if (r is null)
        {
            sb.AppendLine("<div class=\"v state\">—</div>");
            sb.AppendLine("<div class=\"d\">" + E(Loc.T("本次未探测该维度。", "This dimension was not probed this run.")) + "</div></div>");
            return;
        }
        if (IsTripped(r))
        {
            var safe = SafeValue(r);
            if (safe is null)
            {
                sb.AppendLine("<div class=\"v state\">—</div>");
                sb.AppendLine("<div class=\"d\">" + E(Loc.T("已触发限流，但未记录到最后成功档，无法计算建议安全值。", "Triggered throttling, but no last success level was recorded; cannot calculate a recommended value.")) + "</div></div>");
                return;
            }
            sb.Append("<div class=\"v\">").Append(safe.Value.ToString("N0")).Append("<small>").Append(E(unit)).AppendLine("</small></div>");
            sb.AppendLine("<div class=\"d\">" + E(Loc.T("已触发限流：最后成功档 × 0.7，留 30% 余量。", "Triggered throttling: last success level × 0.7, leaving 30% headroom.")) + "</div></div>");
            return;
        }
        sb.AppendLine("<div class=\"v state\">" + E(Loc.T("未触发", "Not triggered")) + "</div>");
        sb.AppendLine("<div class=\"d\">" + E(LowerBoundNote(dim, r.LastSuccessValue)) + Loc.T("；不能视为安全上限。", "; not a safe upper limit.") + "</div></div>");
    }

    private static void AppendTimeline(StringBuilder sb, QuotaOutcome outcome)
    {
        sb.AppendLine($"<details class=\"fold\"><summary>{Loc.T("附录三：探测时间线", "Appendix 3: Probe Timeline")}</summary><div class=\"table-scroll\"><table>");
        sb.AppendLine($"<thead><tr><th class=\"num\">{Loc.T("时间(s)", "Time (s)")}</th><th>{Loc.T("维度", "Dimension")}</th><th>{Loc.T("档位", "Level")}</th><th>{Loc.T("结果", "Outcome")}</th>" +
                      $"<th class=\"num\">{Loc.T("状态码", "Status")}</th><th class=\"num\">{Loc.T("延迟(ms)", "Latency (ms)")}</th></tr></thead><tbody>");
        if (outcome.Timeline.Count == 0)
        {
            sb.AppendLine($"<tr><td colspan=\"6\" style=\"color:#9ca3af\">{Loc.T("无记录", "No records")}</td></tr>");
        }
        else
        {
            foreach (var t in outcome.Timeline)
            {
                var tag = t.StatusCode == 429
                    ? "<span class=\"tag err\">429</span>"
                    : t.StatusCode is >= 200 and < 300
                        ? "<span class=\"tag ok\">" + t.StatusCode + "</span>"
                        : "<span class=\"tag muted\">" + (t.StatusCode > 0 ? t.StatusCode.ToString() : "—") + "</span>";
                sb.Append("<tr><td class=\"num\">").Append(t.AtSeconds.ToString("F1")).Append("</td>");
                sb.Append("<td>").Append(E(QuotaService.DimensionName(t.Dimension))).Append("</td>");
                sb.Append("<td>").Append(E(t.Stage)).Append("</td>");
                sb.Append("<td>").Append(E(t.Outcome)).Append("</td>");
                sb.Append("<td class=\"num\">").Append(tag).Append("</td>");
                sb.Append("<td class=\"num\">").Append(t.LatencyMs.ToString("N0")).AppendLine("</td></tr>");
            }
        }
        sb.AppendLine("</tbody></table></div></details>");
    }

    // ------------------------------------------------------------------ 辅助

    private static IEnumerable<(string Key, string Value)> ConditionPairs(QuotaOutcome outcome)
    {
        var o = outcome.Options;
        var dims = string.Join(Loc.T("、", ", "), ProbeOrderName(o.Dimensions));
        yield return (Loc.T("探测维度", "Probed Dimensions"), dims.Length == 0 ? Loc.T("无", "None") : dims);
        yield return (Loc.T("每维度请求预算", "Request Budget per Dimension"), $"{o.MaxRequestsPerProbe}");
        yield return (Loc.T("速率阶梯", "Rate Ladder"), $"{o.StartRate:0.#} → {o.MaxRate:0.#} req/s");
        yield return (Loc.T("每档保持", "Hold per Level"), Loc.F("{0} s（受预算约束压缩）", "{0} s (compressed by request budget)", o.RampHoldSeconds));
        yield return (Loc.T("并发上限", "Concurrency Cap"), Loc.F("{0} 路", "{0} streams", o.MaxConcurrent));
        yield return (Loc.T("每请求输入/输出", "Input/Output per Request"), $"{o.InputTokens} / {o.OutputTokens} token");
        yield return (Loc.T("遇首个 429", "On First 429"), o.StopOnFirst429
            ? Loc.T("单次 429 先冷却复测确认，确认后结束该维度", "A single 429 is confirmed by a cooldown retry; confirmed trips end the dimension")
            : Loc.T("继续加压", "Continue Ramping"));
        yield return (Loc.T("维度间冷却", "Cooldown Between Dimensions"), Loc.F("限流后 {0} 秒窗口冷却（或按 Retry-After 延长）", "{0} s rate-window cooldown after a trip (or Retry-After if longer)", o.SettleAfterTripSeconds));
        yield return (Loc.T("档间冷却", "Cooldown Between Levels"), $"{o.CooldownMs} ms");
        yield return (Loc.T("总请求数", "Total Requests"), outcome.TotalRequests.ToString("N0"));
        yield return (Loc.T("探测耗时", "Probe Duration"), FormatDuration(outcome));
        yield return (Loc.T("状态", "Status"), outcome.Cancelled ? Loc.T("已取消（结果不完整）", "Cancelled (incomplete results)") : Loc.T("完成", "Completed"));
    }

    private static IEnumerable<string> ProbeOrderName(QuotaDimension dimensions)
    {
        var order = new[]
        {
            QuotaDimension.Rpm, QuotaDimension.Tpm, QuotaDimension.InputTpm,
            QuotaDimension.OutputTpm, QuotaDimension.Concurrency,
        };
        return order.Where(d => (dimensions & d) != 0).Select(QuotaService.DimensionName);
    }

    private static string FormatDuration(QuotaOutcome outcome)
    {
        var seconds = (outcome.FinishedAt - outcome.StartedAt).TotalSeconds;
        if (seconds < 1) return Loc.T("<1 秒", "<1 s");
        return seconds < 60
            ? Loc.F("{0:F0} 秒", "{0:F0} s", seconds)
            : Loc.F("{0:F1} 分钟", "{0:F1} min", seconds / 60);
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
