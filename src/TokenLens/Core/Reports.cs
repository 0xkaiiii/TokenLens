using System.IO;
using System.Net;
using System.Text;

namespace MultimodalTool.Core;

public static class Reports
{
    private const string Css = """
    :root{--ink:#111827;--muted:#6b7280;--line:#e5e7eb;--bg:#f5f7fb;--accent:#2563eb;
    --accent-soft:#eff6ff;--ok:#15803d;--ok-soft:#ecfdf5;--warn:#b45309;--warn-soft:#fffbeb;
    --bad:#b91c1c;--bad-soft:#fef2f2}
    *{box-sizing:border-box}
    body{margin:0;background:var(--bg);color:var(--ink);font:14.5px/1.65 -apple-system,"Segoe UI","Microsoft YaHei",sans-serif}
    .page{max-width:1240px;margin:0 auto;padding:34px 28px 60px}
    .hero{background:
        radial-gradient(900px 320px at 88% -18%,rgba(96,165,250,.38),transparent 62%),
        linear-gradient(135deg,#0b1220 0%,#111c33 48%,#1e3a8a 100%);
      color:#fff;border-radius:14px;border:1px solid rgba(255,255,255,.08);
      padding:30px 32px;box-shadow:0 12px 28px rgba(15,23,42,.18)}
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
    .cards{display:grid;grid-template-columns:repeat(4,1fr);gap:14px;margin:20px 0 6px}
    .cards.cards-5{grid-template-columns:repeat(5,1fr)}
    .cards.cards-4{grid-template-columns:repeat(4,1fr)}
    .cards.cards-3{grid-template-columns:repeat(3,1fr)}
    .cards.cards-2{grid-template-columns:repeat(2,1fr)}
    .cards.cards-primary{grid-template-columns:repeat(4,1fr);margin:18px 0 0}
    .cards.cards-primary.cards-3{grid-template-columns:repeat(3,1fr)}
    .cards.cards-secondary{margin:10px 0 6px}
    .card.primary{padding:18px 20px}
    .card.primary .k{font-size:12.5px;color:#475467}
    .card.primary .v{font-size:30px;letter-spacing:-.3px}
    .card.primary .d{font-size:12px}
    .card.compact{padding:12px 16px;background:#fcfdff}
    .card.compact .v{font-size:20px}
    .card.compact .d{font-size:11.5px;margin-top:3px}
    .card{background:#fff;border:1px solid var(--line);border-radius:12px;padding:16px 18px;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .card .k{font-size:12.5px;color:var(--muted);margin-bottom:6px}
    .card .v{font-size:24px;font-weight:700;font-variant-numeric:tabular-nums}
    .card .v small{font-size:12px;font-weight:500;color:var(--muted);margin-left:3px}
    .card .d{font-size:12px;color:var(--muted);margin-top:5px;line-height:1.55}
    .section{background:#fff;border:1px solid var(--line);border-radius:14px;padding:26px 28px;margin-top:16px;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .section h2{margin:0 0 16px;font-size:18px;display:flex;align-items:center;gap:9px}
    .section h2::before{content:"";width:4px;height:18px;border-radius:2px;background:var(--accent)}
    .section h3{margin:22px 0 10px;font-size:14.5px;color:#374151}
    table{width:100%;border-collapse:collapse;font-size:13px}
    th,td{padding:10px 12px;border-bottom:1px solid var(--line);text-align:left;vertical-align:middle}
    th{font-size:12px;letter-spacing:.2px;color:var(--muted);background:#fafbfe;font-weight:600;white-space:nowrap}
    td:first-child{white-space:nowrap}
    td.num{font-variant-numeric:tabular-nums;white-space:nowrap}
    .model-cell{display:inline-block;max-width:230px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis;vertical-align:bottom}
    .table-scroll{overflow-x:auto;margin:0 -6px;padding:0 6px 4px}
    .table-scroll.tall{max-height:72vh;overflow:auto;border:1px solid var(--line);border-radius:10px;background:#fff;margin:0;padding:0}
    .table-scroll.tall table{margin:0}
    .table-scroll.tall thead th{position:sticky;top:0;z-index:3;box-shadow:inset 0 -1px 0 var(--line)}
    .table-scroll.tall th:first-child,.table-scroll.tall td:first-child{position:sticky;left:0;z-index:2;background:#fff}
    .table-scroll.tall th:first-child{z-index:4;background:#fafbfe}
    .load-table{min-width:1040px;font-size:12.2px}
    .load-table th,.load-table td{white-space:nowrap;padding:8px 7px}
    .load-table .model-cell{max-width:200px}
    .load-table th:first-child,.load-table td:first-child{position:sticky;left:0;z-index:1;background:#fff}
    .load-table th:first-child{background:#fafbfe}
    code{font-family:Consolas,monospace;font-size:12px;background:#f3f4f6;border-radius:5px;padding:1px 6px;word-break:break-all}
    .pill{display:inline-block;font-size:11px;border-radius:999px;padding:2px 9px;background:var(--accent-soft);
      color:#1d4ed8;border:1px solid #dbeafe;white-space:nowrap}
    .score{display:inline-block;min-width:38px;text-align:center;font-weight:700;border-radius:7px;padding:2px 8px}
    .score.hi{background:var(--ok-soft);color:var(--ok);border:1px solid #bbf7d0}
    .score.mid{background:var(--warn-soft);color:var(--warn);border:1px solid #fde68a}
    .score.lo{background:var(--bad-soft);color:var(--bad);border:1px solid #fecaca}
    .bar{height:5px;border-radius:99px;background:#eef1f6;margin-top:5px;overflow:hidden}
    .bar i{display:block;height:100%;border-radius:99px;background:linear-gradient(90deg,#60a5fa,#2563eb)}
    .rtt-chart{display:flex;align-items:flex-end;gap:6px;height:96px;padding:8px 2px 0}
    .rtt-col{flex:1;display:flex;flex-direction:column;justify-content:flex-end;align-items:center;gap:4px;height:100%}
    .rtt-col .v{font-size:10px;color:var(--muted)}
    .rtt-col .b{width:100%;max-width:34px;border-radius:4px 4px 0 0;background:linear-gradient(180deg,#93c5fd,#2563eb)}
    .rtt-col .l{font-size:10px;color:#9ca3af}
    .stat-grid{display:grid;grid-template-columns:repeat(4,1fr);gap:12px;margin-bottom:18px}
    .stat{background:#fafbfe;border:1px solid var(--line);border-radius:10px;padding:12px 14px}
    .stat .k{font-size:11.5px;color:var(--muted)}
    .stat .v{font-size:19px;font-weight:700;margin-top:2px}
    .stat .v small{font-size:11px;color:var(--muted);font-weight:500}
    .tag{display:inline-block;font-size:11px;border-radius:6px;padding:1px 7px;white-space:nowrap}
    .tag.ok{background:var(--ok-soft);color:var(--ok);border:1px solid #bbf7d0}
    .tag.err{background:var(--bad-soft);color:var(--bad);border:1px solid #fecaca}
    ul.findings{margin:0;padding-left:20px}
    ul.findings li{margin:7px 0}
    .advice{display:grid;grid-template-columns:1fr 1fr;gap:12px}
    .advice .box{border:1px solid var(--line);border-radius:10px;padding:14px 16px;background:#fafbfe}
    .advice .box b{display:block;font-size:12px;color:var(--muted);margin-bottom:5px}
    .advice .box .who{font-size:13.5px;font-weight:700;margin-bottom:4px}
    pre.prompt{white-space:pre-wrap;word-break:break-word;background:#f8fafc;border:1px solid var(--line);
      border-radius:10px;padding:16px 18px;font-size:12.4px;line-height:1.75;margin:8px 0 0;
      font-family:Consolas,monospace;color:#334155;max-height:520px;overflow:auto}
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
      .card.primary{padding:3mm 4mm}
      .card.primary .v{font-size:16pt}
      .card.compact{padding:2.5mm 3mm}
      table{font-size:8.5pt}
      th,td{padding:3px 4px}
      .note-line{font-size:8.5pt;line-height:1.5}
      .banner{break-inside:auto}.summary,.soft-note{break-inside:avoid}
      .advice{grid-template-columns:repeat(2,1fr)!important}
      .advice .box,.stat,.rtt-chart,ul.findings li{break-inside:avoid}
      p,li{orphans:3;widows:3}
      thead{display:table-header-group}
      tr{break-inside:avoid}
      details.fold{border:0;border-radius:0;padding:0;margin:0;background:#fff;break-inside:auto}
      details.fold>summary{display:none!important}
      details.fold:not([open])>*{display:block!important}
      details:not(.fold)>summary{display:none!important}
      details:not(.fold)>:not(summary){display:block!important}
      .table-scroll,.table-scroll.tall{max-height:none!important;overflow:visible!important;border:0!important;margin:0;padding:0}
      .scene-table th:first-child,.scene-table td:first-child,
      .table-scroll.tall th:first-child,.table-scroll.tall td:first-child{position:static!important}
      .load-full th:nth-child(2),.load-full td:nth-child(2),
      .load-full th:nth-child(6),.load-full td:nth-child(6),
      .load-full th:nth-child(9),.load-full td:nth-child(9),
      .load-full th:nth-child(11),.load-full td:nth-child(11),
      .load-full th:nth-child(12),.load-full td:nth-child(12),
      .load-full th:nth-child(14),.load-full td:nth-child(14),
      .load-full th:nth-child(15),.load-full td:nth-child(15),
      .load-full th:nth-child(16),.load-full td:nth-child(16),
      .load-full th:nth-child(17),.load-full td:nth-child(17),
      .load-full th:nth-child(18),.load-full td:nth-child(18),
      .load-full th:nth-child(19),.load-full td:nth-child(19),
      .load-full th:nth-child(20),.load-full td:nth-child(20){display:none!important}
      .load-full{font-size:8pt}
      .load-full .model-cell{max-width:38mm}
      .footer{margin-top:4mm;font-size:8pt;color:#98a2b3}
    }
    .media-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(340px,1fr));gap:16px}
    .shot{border:1px solid var(--line);border-radius:12px;padding:14px;background:#fff;display:flex;flex-direction:column;gap:10px}
    .shot-head{display:flex;justify-content:space-between;align-items:center;gap:8px}
    .shot-model{font-weight:700;font-size:13px;word-break:break-all}
    .shot-media{background:#0f172a0d;border-radius:10px;overflow:hidden;display:flex;align-items:center;justify-content:center;min-height:180px}
    .shot-media img,.shot-media video{width:100%;max-height:520px;object-fit:contain;display:block}
    .shot-media .none{color:var(--muted);font-size:12px;padding:28px 12px;text-align:center;word-break:break-all}
    .shot-meta{display:flex;flex-wrap:wrap;gap:6px 14px;font-size:11.5px;color:var(--muted)}
    .shot details summary{cursor:pointer;font-size:12px;color:var(--accent)}
    .banner{background:#fbfcfe;border:1px solid var(--line);border-left:3px solid var(--accent);border-radius:10px;
      padding:14px 18px;margin:20px 0 4px}
    .banner p{margin:0 0 7px;font-size:12.5px;line-height:1.7;color:#475467}
    .banner p:last-child{margin-bottom:0}
    .banner b{color:#1e3a8a}
    .kv td:first-child{width:150px;background:#fafbfe;color:var(--muted);font-weight:600;white-space:nowrap}
    details.fold{border:1px solid var(--line);border-radius:12px;padding:10px 16px 12px;margin:10px 0;background:#fafbfe}
    details.fold>summary{cursor:pointer;font-size:13px;font-weight:600;color:var(--accent);list-style:none;width:fit-content}
    details.fold>summary::-webkit-details-marker{display:none}
    details.fold>summary::before{content:"▸";display:inline-block;width:16px;color:var(--accent)}
    details.fold[open]>summary::before{content:"▾"}
    details.fold>summary:hover{color:#1d4ed8}
    details.fold[open]>summary{margin-bottom:8px}
    details.fold table{background:#fff}
    .lamp{display:inline-block;width:9px;height:9px;border-radius:50%;vertical-align:middle;margin-right:6px}
    .lamp.green{background:#15803d}.lamp.yellow{background:#c48a12}.lamp.red{background:#b91c1c}
    .legend{display:flex;gap:18px;font-size:11.5px;color:var(--muted);margin:0 0 8px;padding-left:4px}
    .legend i{display:inline-block;width:10px;height:10px;border-radius:3px;margin-right:5px;vertical-align:-1px}
    .legend i.cur{background:linear-gradient(180deg,#60a5fa,#2563eb)}
    .legend i.base{background:#cbd5e1}
    .lat-chart{display:flex;align-items:flex-end;justify-content:center;gap:10px;height:190px;padding:8px 2px 0;margin-bottom:4px}
    .lat-col{flex:1;max-width:150px;display:flex;flex-direction:column;justify-content:flex-end;align-items:center;gap:6px;height:100%}
    .lat-bars{display:flex;align-items:flex-end;justify-content:center;gap:3px;width:100%;flex:1;min-height:4px}
    .lat-bars .b{width:38%;max-width:26px;border-radius:3px 3px 0 0;min-height:2px}
    .lat-bars .b.cur{background:linear-gradient(180deg,#60a5fa,#2563eb)}
    .lat-bars .b.base{background:#cbd5e1}
    .lat-col .v{font-size:10.5px;font-weight:600;color:var(--ink)}
    .lat-col .l{font-size:10.5px;color:#9ca3af;white-space:nowrap}
    .verdict{display:flex;align-items:center;gap:16px;margin-bottom:16px}
    .verdict .big{font-size:26px;font-weight:800;white-space:nowrap}
    .verdict .desc{font-size:12.5px;color:var(--muted);line-height:1.65}
    ul.risks{margin:0;padding-left:0;list-style:none}
    ul.risks li{position:relative;padding-left:20px;margin:8px 0;font-size:13px;line-height:1.7}
    ul.risks li::before{content:"";position:absolute;left:2px;top:8px;width:8px;height:8px;border-radius:50%;background:#c48a12}
    ul.risks li.red::before{background:#b91c1c}
    .note-line{color:#667085;font-size:12.5px;line-height:1.65;margin:0 0 12px}
    th.sortable-head{white-space:nowrap}
    th.sortable-head{cursor:pointer;user-select:none}
    .mh{position:relative;display:inline-flex;align-items:center;gap:4px}
    .m-i{display:inline-flex;align-items:center;justify-content:center;width:13px;height:13px;border-radius:50%;
      border:1px solid #cbd5e1;background:#f8fafc;color:#64748b;font-size:9px;font-weight:700;cursor:help;position:relative}
    .m-i:hover{background:#eff6ff;border-color:#93c5fd;color:#2563eb}
    .m-i:hover::after{content:attr(data-tip);position:absolute;top:18px;left:0;z-index:50;width:260px;
      background:#1f2937;color:#fff;font-size:11.5px;line-height:1.6;font-weight:400;text-align:left;
      padding:8px 10px;border-radius:6px;white-space:normal;box-shadow:0 6px 18px rgba(0,0,0,.18)}
    .table-scroll{overflow-x:auto;overflow-y:visible}
    .sortbtn{display:inline-flex;align-items:center;justify-content:center;width:17px;height:17px;margin-left:5px;
      border:1px solid #d8dee9;border-radius:4px;background:#fff;color:#8b95a5;font-size:10px;line-height:1;
      cursor:pointer;padding:0;vertical-align:1px}
    .sortbtn:hover{border-color:#94a3b8;color:#2563eb;background:#eff6ff}
    th[data-dir="asc"] .sortbtn,th[data-dir="desc"] .sortbtn{color:#2563eb;border-color:#93c5fd;background:#eff6ff}
    @media(max-width:820px){.cards,.stat-grid,.cards.cards-primary,.cards.cards-3,.cards.cards-2{grid-template-columns:repeat(2,1fr)}.advice,.media-grid{grid-template-columns:1fr}}
    """;

    private static string Esc(string? text) => WebUtility.HtmlEncode(text ?? "");

    private static string ShortModel(string? model)
    {
        if (string.IsNullOrWhiteSpace(model)) return model ?? "";
        var i = model.LastIndexOf('/');
        return i >= 0 && i < model.Length - 1 ? model[(i + 1)..] : model;
    }

    private static string Num(double? value, string unit = "")
        => value is null ? "—" : $"{Math.Round(value.Value)}{unit}";

    private static string ShowNum(double? value)
        => value is null ? "—" : Math.Round(value.Value, 1).ToString("0.#");

    /// <summary>分位数样本门槛：P95 ≥20、P99 ≥100、P99.9 ≥1000；不足时返回 null。</summary>
    private static double? GateSamples(double? value, int samples, int minSamples)
        => value is not null && samples >= minSamples ? value : null;

    private static string InfoHeader(string header)
    {
        var plain = MetricGlossary.PlainFor(header);
        if (plain.Length == 0) return Esc(header);
        return $"<span class=\"mh\">{Esc(header)}<span class=\"m-i\" title=\"{Esc(plain)}\" data-tip=\"{Esc(plain)}\">i</span></span>";
    }

    private static string Card(string label, string value, string unit, string detail, string cls = "")
    {
        var klass = string.IsNullOrEmpty(cls) ? "card" : $"card {cls}";
        return $"<div class=\"{klass}\"><div class=\"k\">{Esc(label)}</div><div class=\"v\">{Esc(value)}" +
               (value == "—" || string.IsNullOrEmpty(unit) ? "" : $"<small>{Esc(unit)}</small>") +
               $"</div><div class=\"d\">{Esc(detail)}</div></div>";
    }

    private static string Stat(string label, string value, string unit)
        => $"<div class=\"stat\"><div class=\"k\">{Esc(label)}</div><div class=\"v\">{Esc(value)}<small> {Esc(unit)}</small></div></div>";

    private static string Table(string[] headers, IEnumerable<string[]> rows, bool head = true,
        string extraClass = "", bool sortButtons = true)
    {
        var cls = head ? "sortable" + (extraClass.Length > 0 ? " " + extraClass : "") : "";
        var sb = new StringBuilder(head ? $"<table class=\"{cls}\">" : "<table>");
        if (head)
            sb.Append("<thead><tr>").AppendJoin("", headers.Select(h =>
                {
                    var head = InfoHeader(h);
                    return sortButtons
                        ? $"<th class=\"sortable-head\">{head}<button type=\"button\" class=\"sortbtn\" title=\"升序 / 降序排序\">↕</button></th>"
                        : $"<th class=\"sortable-head\" title=\"点击排序\">{head}</th>";
                }))
                .Append("</tr></thead>");
        sb.Append("<tbody>");
        foreach (var row in rows)
            sb.Append("<tr>").AppendJoin("", row.Select(c =>
                c.TrimStart().StartsWith("<td", StringComparison.OrdinalIgnoreCase) ? c : $"<td>{c}</td>")).Append("</tr>");
        sb.Append("</tbody></table>");
        return sb.ToString();
    }

    private const string SortScript = """
        <script>
        (function(){
          document.querySelectorAll('table.sortable').forEach(function(table){
            var body = table.tBodies[0]; if(!body) return;
            table.querySelectorAll('thead th').forEach(function(th, col){
              var btn = th.querySelector('.sortbtn');
              (btn || th).addEventListener('click', function(){
                var dir = th.dataset.dir === 'asc' ? 'desc' : 'asc';
                table.querySelectorAll('thead th').forEach(function(h){
                  h.dataset.dir = '';
                  var b = h.querySelector('.sortbtn'); if(b) b.textContent = '↕';
                });
                th.dataset.dir = dir; if(btn) btn.textContent = dir === 'asc' ? '↑' : '↓';
                var rows = Array.prototype.slice.call(body.rows);
                function val(row){
                  var cell = row.cells[col]; if(!cell) return '';
                  var raw = (cell.dataset.sort || cell.innerText || '').replace(/,/g, '');
                  var m = raw.match(/-?\d+(\.\d+)?/);
                  return m ? parseFloat(m[0]) : raw.trim().toLowerCase();
                }
                rows.sort(function(a,b){
                  var x = val(a), y = val(b);
                  var nx = typeof x === 'number' && !isNaN(x);
                  var ny = typeof y === 'number' && !isNaN(y);
                  if(nx && ny) return dir === 'asc' ? x - y : y - x;
                  if(nx !== ny) return nx ? -1 : 1;
                  var s = String(x).localeCompare(String(y), 'zh-CN');
                  return dir === 'asc' ? s : -s;
                });
                rows.forEach(function(r){ body.appendChild(r); });
              });
            });
          });
        })();
        </script>
        """;

    private static string SloText(SloProfile slo)
    {
        var parts = new List<string>
        {
            $"TTFT P50 ≤ {slo.TtftP50:0.##} ms",
        };
        if (slo.TtftP75 is double p75) parts.Add($"P75 ≤ {p75:0.##} ms");
        if (slo.TtftP90 is double p90) parts.Add($"P90 ≤ {p90:0.##} ms");
        parts.Add($"P99 ≤ {slo.TtftP99:0.##} ms");
        parts.Add($"TPOT P50 ≤ {slo.TpotP50:0.##} ms");
        if (slo.TpotP99 is double t99) parts.Add($"TPOT P99 ≤ {t99:0.##} ms");
        if (slo.ItlMaxP99 is double i99) parts.Add($"包间延迟 P99 ≤ {i99:0.##} ms");
        parts.Add($"解码 ≥ {slo.OutputTps:0.##} tok/s");
        parts.Add($"错误率 ≤ {slo.ErrorRate:0.##}%");
        return string.Join("，", parts);
    }

    /// <summary>报告抬头用的输入规模摘要，例如 “256 / 1024 / 8K / 32K”。</summary>
    private static string InputSizeText(IEnumerable<StressScenarioResult> textResults)
    {
        static string Fmt(int n) => n >= 1000 ? $"{n / 1000.0:0.#}K" : n.ToString();
        var sizes = textResults
            .Select(r => StressService.ApproxInputTokens(r.Scenario))
            .Where(n => n > 0)
            .Distinct()
            .OrderBy(n => n)
            .ToList();
        return sizes.Count == 0 ? "—" : string.Join(" / ", sizes.Select(Fmt));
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
        <div class="footer">由 {ReportBrand.FooterLine}（v{ReportBrand.Version}）于 {Esc(stamp)} 生成<br>结果为实测快照，网络与模型服务波动会影响复测结果。</div>
        </div>{SortScript}{RefineScript}</body></html>
        """;

    public static string BenchmarkMarkdown(string baseUrl, string protocol, int concurrency, int repeat,
        int maxTokens, bool agentMode, IReadOnlyList<StreamResult> results, DateTime time,
        string profileName = "", string profileDetail = "", string reasoningLabel = "")
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# 大模型 API 基础性能测试报告 —— {baseUrl}").AppendLine();
        sb.AppendLine($"- 生成时间：{time:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"- Base URL：`{baseUrl}`");
        sb.AppendLine($"- 协议：{protocol}");
        sb.AppendLine($"- 并发：{concurrency}，每模型 {repeat} 次{(repeat > 1 ? "（取中位数）" : "（单次采样）")}，最大输出 {maxTokens}");
        if (profileName.Length > 0)
            sb.AppendLine($"- 测试负载：**{profileName}**（{profileDetail}；输入按目标规模用中性背景材料填充，各模型口径一致）");
        sb.AppendLine($"- 模式：{(agentMode ? "模拟 Agent（系统提示 + 多约束任务）" : "普通单轮复合任务")}");
        if (reasoningLabel.Length > 0) sb.AppendLine($"- 推理口径：{reasoningLabel}");
        sb.AppendLine("- 推理模型规则：自动把推理模型的最大输出提升到 ≥1024，避免思考占满预算").AppendLine();
        sb.AppendLine("| 模型 | 首 Token(ms) | 生成速率(tok/s) | TPOT(ms) | Tokens | 结果 |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | --- |");
        foreach (var r in results)
            sb.AppendLine($"| {r.Model} | {Num(r.Ttft)} | {(r.Tps is null ? "—" : Math.Round(r.Tps.Value, 1))} | {(r.Tpot is null ? "—" : Math.Round(r.Tpot.Value, 1))} | {r.Tokens?.ToString() ?? "—"} | {(r.Ok ? "成功" : "失败：" + r.Error)} |");
        return sb.ToString();
    }

    public static string BenchmarkHtml(string baseUrl, string protocol, int concurrency, int repeat,
        int maxTokens, bool agentMode, LatencyResult? latency, IReadOnlyList<StreamResult> results,
        string prompt, string systemText, DateTime time,
        string profileName = "", string profileDetail = "", string reasoningLabel = "")
    {
        var ok = results.Where(r => r.Ok).OrderBy(r => r.Ttft ?? double.MaxValue).ToList();
        var bad = results.Where(r => !r.Ok).ToList();
        var total = results.Count;
        var successRate = total > 0 ? ok.Count * 100.0 / total : 0;
        var avgTtft = ok.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value).DefaultIfEmpty(double.NaN).Average();
        var avgTps = ok.Where(r => r.Tps.HasValue).Select(r => r.Tps!.Value).DefaultIfEmpty(double.NaN).Average();
        var fastest = ok.Where(r => r.Ttft.HasValue).OrderBy(r => r.Ttft).FirstOrDefault();
        var highestTps = ok.Where(r => r.Tps.HasValue).OrderByDescending(r => r.Tps).FirstOrDefault();
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var host = Uri.TryCreate(ApiClient.NormalizeBase(baseUrl), UriKind.Absolute, out var uri) ? uri.Host : baseUrl;

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>大模型 API 基础性能测试报告</h1>
        <div class="sub"><b>Base URL：{Esc(baseUrl)}</b> · {Esc(host)} · 并发实测 · {Esc(profileName.Length > 0 ? profileName : (agentMode ? "模拟 Agent 场景" : "普通单轮复合任务"))} · 首 Token、生成速率与网络质量</div>
        <div class="meta"><span>生成时间 {stamp}</span><span>协议 {Esc(protocol)}</span>
        <span>并发 {concurrency}</span><span>{repeat} 轮/模型{(repeat > 1 ? " · 取中位数" : " · 单次")}</span><span>{total} 个模型</span></div></div>
        """;
        var primaryCards = string.Concat(
            Card("测试模型", total.ToString(), "个", $"成功 {ok.Count} · 失败 {bad.Count}", "primary"),
            Card("成功率", $"{successRate:F0}", "%", $"{ok.Count}/{total} 可用", "primary"),
            Card("平均首 Token", double.IsNaN(avgTtft) ? "—" : Math.Round(avgTtft).ToString(), "ms",
                repeat > 1 ? "各模型首 Token 中位数的平均" : "单次结果的平均（建议 ≥3 次）", "primary"),
            Card("平均生成速率", double.IsNaN(avgTps) ? "—" : avgTps.ToString("F1"), "tok/s", "端到端 token 速率", "primary"));
        var secondaryCards = string.Concat(
            Card("最快首 Token", fastest?.Ttft is double ft ? Math.Round(ft).ToString() : "—", "ms",
                fastest?.Model ?? "无可用模型", "compact"),
            Card("最高生成速率", highestTps?.Tps is double ht ? ht.ToString("F1") : "—", "tok/s",
                highestTps?.Model ?? "无可用模型", "compact"),
            Card("网络平均延迟", latency is { Success: true } ? Math.Round(latency.Avg).ToString() : "—", "ms",
                latency is { Success: true } ? $"抖动 {Math.Round(latency.Jitter)} ms" : "探测失败", "compact"),
            Card("网络抖动系数",
                latency is { Success: true } && latency.Avg > 0 ? (latency.Jitter / latency.Avg * 100).ToString("F1") : "—", "%",
                latency is { Success: true } && latency.Avg > 0 && latency.Jitter / latency.Avg < 0.1 ? "非常稳定" : "存在波动", "compact"));
        var cards = $"<div class=\"cards cards-primary\">{primaryCards}</div>" +
                    $"<div class=\"cards cards-secondary\">{secondaryCards}</div>";

        var configRows = new List<string[]>
        {
            new[] { "<b>Base URL</b>", $"<code>{Esc(baseUrl)}</code>" },
            new[] { "<b>协议模式</b>", Esc(protocol) },
            new[] { "<b>测试负载</b>", profileName.Length > 0 ? $"<b>{Esc(profileName)}</b>（{Esc(profileDetail)}）" : "自定义" },
            new[] { "<b>输入构造</b>", "任务指令 + 中性背景材料填充到目标输入规模，保证各模型输入口径一致" },
            new[] { "<b>测试模式</b>", agentMode ? "<b>模拟 Agent</b>（系统提示 + 工具约束 + 多约束任务）" : "普通单轮复合任务" },
            new[] { "<b>推理口径</b>", reasoningLabel.Length > 0 ? Esc(reasoningLabel) : "按模型默认" },
            new[] { "<b>推理模型规则</b>", "自动把推理模型的最大输出提升到 ≥1024，避免思考占满预算；仅返回思考的请求仍计入吞吐并单独标注" },
            new[] { "<b>最大输出</b>", $"{maxTokens} tokens" },
            new[] { "<b>并发数</b>", concurrency.ToString() },
            new[] { "<b>每模型重复次数</b>", repeat > 1 ? $"{repeat} 次，取中位数（P50）" : "1 次（单次结果，无中位数；建议 ≥3 次）" },
            new[] { "<b>网络探测次数</b>", $"{(latency?.Probes ?? 0)} 次" },
            new[] { "<b>测试模型数</b>", $"{total}（成功 <span class=\"tag ok\">{ok.Count}</span> / 失败 <span class=\"tag err\">{bad.Count}</span>）" },
        };
        var configSection = $"<div class=\"section\"><h2>三、测试配置</h2>{Table(Array.Empty<string>(), configRows, false)}</div>";

        var networkSection = new StringBuilder("<div class=\"section\"><h2>四、网络质量</h2>");
        if (latency is { Success: true })
        {
            networkSection.Append("<div class=\"stat-grid\">")
                .Append(Stat("平均延迟 Avg RTT", Math.Round(latency.Avg).ToString(), "ms"))
                .Append(Stat("最小 / 最大", $"{Math.Round(latency.Min)} / {Math.Round(latency.Max)}", "ms"))
                .Append(Stat("抖动 σ", Math.Round(latency.Jitter).ToString(), "ms"))
                .Append(Stat("抖动系数 CV", (latency.Jitter / Math.Max(1, latency.Avg) * 100).ToString("F1"), "%"))
                .Append("</div>");
            var max = latency.Samples.Where(s => !double.IsNaN(s)).DefaultIfEmpty(1).Max();
            networkSection.Append("<h3>探测阶梯 RTT</h3><div class=\"rtt-chart\">");
            for (var i = 0; i < latency.Samples.Count; i++)
            {
                var sample = latency.Samples[i];
                var height = double.IsNaN(sample) ? 8 : Math.Max(8, sample / Math.Max(1, max) * 78);
                networkSection.Append($"<div class=\"rtt-col\"><div class=\"v\">{(double.IsNaN(sample) ? "—" : Math.Round(sample).ToString())}</div><div class=\"b\" style=\"height:{height:F0}px\"></div><div class=\"l\">#{i + 1}</div></div>");
            }
            networkSection.Append("</div>");
        }
        else
        {
            networkSection.Append("<p>网络探测失败或未执行。</p>");
        }
        networkSection.Append("</div>");

        var maxTtft = ok.Where(r => r.Ttft.HasValue).Select(r => r.Ttft!.Value).DefaultIfEmpty(1).Max();
        var maxTps = ok.Where(r => r.Tps.HasValue).Select(r => r.Tps!.Value).DefaultIfEmpty(1).Max();
        var rankRows = ok.Select(r =>
        {
            var onlyReasoning = r.ContentChars == 0 && r.ReasoningChars > 0;
            return new[]
            {
                $"<td><b>{Esc(r.Model)}</b></td>",
                $"<td class=\"num\">{Num(r.Ttft)}<div class=\"bar\"><i style=\"width:{(r.Ttft is null ? 0 : Math.Min(100, r.Ttft.Value / maxTtft * 100)):F1}%\"></i></div></td>",
                $"<td class=\"num\">{(r.Tps is null ? "—" : r.Tps.Value.ToString("F1"))}<div class=\"bar\"><i style=\"width:{(r.Tps is null ? 0 : Math.Min(100, r.Tps.Value / maxTps * 100)):F1}%\"></i></div></td>",
                $"<td class=\"num\">{(r.Tpot is null ? "—" : r.Tpot.Value.ToString("F1"))}</td>",
                $"<td class=\"num\">{r.Tokens?.ToString() ?? "—"}{(r.Truncated ? " <span class=\"tag err\">截断</span>" : "")}" +
                $"{(onlyReasoning ? " <span class=\"tag err\">仅思考</span>" : "")}</td>",
            };
        });
        var rankSection = new StringBuilder("<div class=\"section\"><h2>二、模型性能排行</h2>");
        rankSection.Append(Table(new[] { "模型", "首 Token (ms)", "生成速率 (tok/s)", "TPOT (ms)", "Tokens" }, rankRows));
        if (bad.Count > 0)
        {
            rankSection.Append("<h3>失败模型</h3>")
                .Append(Table(new[] { "模型", "状态", "错误类型", "详情" }, bad.Select(r => new[]
                {
                    $"<code>{Esc(r.Model)}</code>", r.StatusCode?.ToString() ?? "—",
                    Esc(ApiClient.ClassifyError(r.Error)), Esc(ApiClient.Truncate(r.Error ?? "", 160)),
                })));
        }
        rankSection.Append("</div>");

        var advice = $"""
        <div class="advice">
        <div class="box"><b>首 Token 最低</b><div class="who">{Esc(fastest?.Model ?? "无可用模型")}</div>
        <div class="muted">首 Token {Num(fastest?.Ttft)}，适合实时对话与流式展示。</div></div>
        <div class="box"><b>生成速率最高</b><div class="who">{Esc(highestTps?.Model ?? "—")}</div>
        <div class="muted">生成速率 {(highestTps?.Tps is null ? "—" : highestTps.Tps.Value.ToString("F1") + " tok/s")}，适合长输出任务。</div></div>
        <div class="box"><b>网络环境</b><div class="who">{(latency is { Success: true } ? $"{Math.Round(latency.Avg)} ms" : "探测失败")}</div>
        <div class="muted">平均 RTT 越低、抖动越小，TTFT 越稳定。</div></div>
        <div class="box"><b>结果口径</b><div class="who">原始指标</div>
        <div class="muted">不合成总分；按业务目标在首 Token、生成速率与 TPOT 之间取舍。</div></div>
        </div>
        """;
        var adviceSection = $"<div class=\"section\"><h2>一、结论与建议</h2>{advice}</div>";

        var methodology = """
        <div class="section"><h2>五、测试方法与口径</h2><ul class="findings">
        <li><b>请求方式</b>：流式 SSE，逐 token 记录时间戳；每个模型重复执行并取中位数，降低单次波动影响。重复次数为 1 时没有中位数，结果等同于单次采样，建议至少 3 次。</li>
        <li><b>负载口径</b>：使用固定输入规模与输出上限的负载模板，任务要求结构化输出（分点 + 结尾 JSON），避免“话多话少”造成速率失真。</li>
        <li><b>TTFT</b>：从发出 HTTP 请求到收到第一条非空流式增量（content 或 reasoning_content）的时间，包含 DNS/建连/TLS、服务端排队、prefill 与思考；推理模型的思考 token 计入 TTFT。首字（TTFA）另算，是第一条非思考正文的时间。若网关隐藏思考内容（如 OpenAI 推理系列），TTFT 实际等于首字。</li>
        <li><b>生成速率</b>：有效输出 token 数 ÷ 端到端耗时；优先使用接口返回的 usage 统计。</li>
        <li><b>TPOT</b>：首 token 之后的平均每 token 间隔，反映纯解码速度，不受首包与提示词长度影响。</li>
        <li><b>推理模型规则</b>：模型名先验识别 + 实测只返回思考时自动加倍预算重跑，确保拿到正文；仍无正文的请求在状态列标注「仅思考」。</li>
        <li><b>网络质量</b>：对 /v1/models 连续探测 10 次，统计平均、最小、最大与抖动。</li>
        <li><b>评价口径</b>：不合成综合总分；首 Token、生成速率、TPOT 等原始指标独立展示，跨模型比较需结合业务目标与 SLO。</li>
        </ul></div>
        """;

        var promptSection = new StringBuilder("<div class=\"section\"><h2>附一、测试提示词</h2>");
        if (!string.IsNullOrWhiteSpace(systemText))
            promptSection.Append($"<h3>系统上下文</h3><pre class=\"prompt\">{Esc(systemText)}</pre>");
        promptSection.Append($"<h3>用户任务</h3><pre class=\"prompt\">{Esc(prompt)}</pre>");
        promptSection.Append("<p class=\"muted\">实际发送时会在任务前拼接中性背景材料，把输入填充到负载指定的 token 规模；此处仅展示任务指令原文。</p></div>");

        var previewSection = new StringBuilder("<div class=\"section\"><h2>附二、输出预览</h2>");
        foreach (var r in ok.Take(8))
        {
            previewSection.Append($"<div class=\"preview\"><b>{Esc(r.Model)}</b>");
            if (r.ContentChars == 0 && r.ReasoningChars > 0)
            {
                // 思考占满预算、没来得及产出正文：不要把空预览伪装成正常输出
                previewSection.Append("<p class=\"muted\">本次仅返回思考内容（思考 " +
                    $"{r.ReasoningChars} 字" +
                    $"{(r.FinishReason is { Length: > 0 } fr ? $"，finish={Esc(fr)}" : "")}" +
                    $"{(r.MaxTokens is int mt ? $"，输出预算 {mt} tokens" : "")}" +
                    "），未产出正文，因此正文预览为空；可提高最大输出后重测。" +
                    "表中的首 Token 与吞吐反映的是思考阶段的速度。</p></div>");
            }
            else
            {
                var text = r.Output.Length > 600 ? r.Output[..600] + "…" : r.Output;
                previewSection.Append($"<pre class=\"prompt\">{Esc(text)}</pre><details><summary>展开完整输出</summary><pre class=\"prompt\">{Esc(r.Output)}</pre></details>");
                previewSection.Append("</div>");
            }
        }
        previewSection.Append("</div>");

        var detailSections =
            "<details class=\"fold\"><summary>测试配置与网络质量</summary>" + configSection + networkSection + "</details>" +
            "<details class=\"fold\"><summary>测试方法与提示词</summary>" + methodology + promptSection + "</details>" +
            "<details class=\"fold\"><summary>输出预览</summary>" + previewSection + "</details>";
        var body = hero + cards + adviceSection + rankSection + detailSections;
        return Page($"大模型 API 基础性能测试报告 · {baseUrl} · {stamp}", body, stamp);
    }

    public static string StressMarkdown(string model, string baseUrl, string protocol, int repeat,
        IReadOnlyList<StressScenarioResult> results, StressSummary summary, List<PerfRow> rows,
        string overall, ModelTier tier, PerfBaseline? selfBaseline, DateTime time,
        bool reasoningModel = false, int effectiveMaxTokens = 0, string modelTierLabel = "",
        string reasoningBasis = "", int rounds = 1, string officialNote = "", string effortLabel = "",
        ModelCapability? capability = null)
    {
        var sb = new StringBuilder();
        var textResults = results.Where(r => r.Scenario.Kind == ScenarioKind.Chat && r.Scenario.DurationSeconds == 0).ToList();
        var l2 = results.Where(r => r.Scenario.Group.Contains("并发")).ToList();
        var cases = textResults.Where(r => !r.Scenario.Group.Contains("并发")).ToList();
        var scenarioCount = results.Select(r => r.Scenario.Key).Distinct().Count();
        var l2Count = l2.Select(r => r.Scenario.Key).Distinct().Count();
        var caseCount = cases.Select(r => r.Scenario.Key).Distinct().Count();
        var mm = results.Where(r => r.Scenario.Kind is ScenarioKind.MultimodalImage or ScenarioKind.MultimodalVideo).ToList();
        var cache = results.Where(r => r.Scenario.Kind == ScenarioKind.Cache).ToList();
        var capacity = results.Where(r => r.Scenario.DurationSeconds > 0).ToList();
        var slo = StressService.Slo[tier];
        var sloText = SloText(slo);
        var forcedThinking = capability?.ForcedThinking ?? !ReasoningControl.Resolve(model).CanDisable;
        var reasoningText = forcedThinking ? "强制思考（无法关闭）" : reasoningModel ? "开启" : "关闭";
        var inputText = InputSizeText(textResults);
        var redCount = rows.Count(r => r.Grade == "红");
        var yellowCount = rows.Count(r => r.Grade == "黄");
        var effortText = effortLabel.Length > 0 ? effortLabel : "按模型默认";

        sb.AppendLine("# 大模型 API 深度性能测试报告").AppendLine();
        sb.AppendLine($"**被测**：`{model}` @ `{baseUrl}`　|　**协议**：{protocol}　|　**时间**：{time:yyyy-MM-dd HH:mm:ss}"
                      + (modelTierLabel.Length > 0 ? $"　|　**模型定位**：{modelTierLabel}" : ""));
        sb.AppendLine();
        sb.AppendLine("| 测试概览 | |");
        sb.AppendLine("| --- | --- |");
        sb.AppendLine($"| 本次推理 | {reasoningText}；思考强度 {effortText}；输出上限 {effectiveMaxTokens} tokens |");
        sb.AppendLine($"| 采样 | {rounds} 轮 × 每场景 {repeat} 次，共 {summary.Total} 次；输入约 {inputText} tokens |");
        sb.AppendLine($"| 覆盖 | {scenarioCount} 个场景（并发/容量 {l2Count} + 用例 {caseCount}）；文本 {summary.ChatTotal} 次"
                      + (summary.MmTotal > 0 ? $"，多模态 {summary.MmTotal} 次" : "") + " |");
        sb.AppendLine($"| 自基线 | {(selfBaseline is null ? "未采集" : selfBaseline.At.ToString("yyyy-MM-dd HH:mm"))} |");
        sb.AppendLine();
        sb.AppendLine("## 看数字前，先对齐三件事");
        sb.AppendLine();
        sb.AppendLine("1. **是否推理**：思考开着，首 Token 里就包含思考时间；关不掉思考的模型不能和关闭思考的模型直接比首 Token。");
        sb.AppendLine("2. **思考强度**：各厂商的 low / high / max 含义不同，思考 token 可能相差数倍，直接改变 TTFT、首字和输出量。");
        sb.AppendLine("3. **上下文长度**：输入越长，首 Token 越慢（prefill 成本）；跨场景、跨报告比较时必须对齐输入长度。");
        sb.AppendLine();
        sb.AppendLine("**TTFT 和“首字”不是一回事**：TTFT 是第一个非空输出 token（思考流式返回时含思考，与 NVIDIA / Azure / vLLM 口径一致）；" +
                      "首字 / TTFA 是第一条可见正文，才是用户真正看到答案的时间。");
        sb.AppendLine();
        if (reasoningBasis.Length > 0) sb.AppendLine($"> 推理判定：{reasoningBasis}");
        if (tier == ModelTier.Acceptance && summary.Total < 1000)
            sb.AppendLine("> 采样提示：验证 99.9% 成功率建议至少 1000 次采样。");
        sb.AppendLine();
        sb.AppendLine("## 一、结果摘要");
        sb.AppendLine($"- **请求**：接口成功 {summary.HttpSuccess}/{summary.Total}（接口错误率 {summary.ApiErrorRate:F2}%）；有效输出成功 {summary.Success}/{summary.Total}"
                      + (summary.MmTotal > 0 ? $"；多模态识别 {summary.MmSuccess}/{summary.MmTotal}" : "") + "。");
        if (summary.ChatTotal > 0)
        {
            sb.AppendLine($"- **文本时延**：TTFT P50/P75/P90/P99 = {Num(summary.TtftP50)} / {Num(GateSamples(summary.TtftP75, summary.ChatSuccess, 10))} / " +
                          $"{Num(GateSamples(summary.TtftP90, summary.ChatSuccess, 20))} / {Num(GateSamples(summary.TtftP99, summary.ChatSuccess, 100))} ms；" +
                          $"TTFA（可见正文）P50/P99 = {Num(summary.TtfaP50)} / {Num(GateSamples(summary.TtfaP99, summary.ChatSuccess, 100))} ms。");
            sb.AppendLine($"- **文本吞吐**：TPOT P50/P99 = {Num(summary.TpotP50)} / {Num(GateSamples(summary.TpotP99, summary.ChatSuccess, 100))} ms；解码 P50 = {Num(summary.OutputTps)} tok/s；" +
                          $"单请求最大包间隔 P99 = {Num(GateSamples(summary.ItlMaxP99, summary.ChatSuccess, 100))} ms。");
        }
        else
        {
            sb.AppendLine("- **文本**：本次没有按次数的文本场景，未计算文本分位。");
        }
        sb.AppendLine($"- **分位样本**：文本成功 {summary.ChatSuccess} 个；P95 需 ≥20、P99 需 ≥100、P99.9 需 ≥1000，样本不足显示为 —。");
        if (summary.MmTotal > 0)
            sb.AppendLine($"- **多模态（单独统计）**：TTFT P50/P90/P99 = {Num(summary.MmTtftP50)} / {Num(GateSamples(summary.MmTtftP90, summary.MmSuccess, 20))} / " +
                          $"{Num(GateSamples(summary.MmTtftP99, summary.MmSuccess, 100))} ms；" +
                          $"TPOT P50/P99 = {Num(summary.MmTpotP50)} / {Num(GateSamples(summary.MmTpotP99, summary.MmSuccess, 100))} ms；解码 P50 = {Num(summary.MmOutputTps)} tok/s。");
        if (summary.CacheHitRate is not null)
            sb.AppendLine($"- **文本缓存**：命中率 {summary.CacheHitRate:F1}%（cached {summary.CachedTokens} / prompt {summary.PrefillTokens} tokens）。");
        if (summary.ReasoningTokens > 0)
            sb.AppendLine($"- **思考输出**：{summary.ReasoningTokens} 个思考 token；{summary.ReasoningOnly} 次只有思考没有正文；{summary.Truncated} 次因输出上限截断。");
        if (summary.Rounds.Count > 1)
        {
            sb.AppendLine().AppendLine("### 轮间稳定性（每轮独立执行）");
            sb.AppendLine("| 轮次 | 文本样本 | TTFT P50 | TTFT P99 | TPOT P50 | 解码 tok/s | 包间隔 P99 |");
            sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var r in summary.Rounds)
                sb.AppendLine($"| R{r.Round} | {r.TextSuccess}/{r.TextTotal} | {Num(r.TtftP50)} | {Num(GateSamples(r.TtftP99, r.TextSuccess, 100))} | {Num(r.TpotP50)} | {Num(r.OutputTps)} | {Num(GateSamples(r.ItlMaxP99, r.TextSuccess, 100))} |");
        }
        sb.AppendLine();
        sb.AppendLine("> 说明：文本、多模态、缓存、容量四类结果分别统计，分位数不相加、不混算。端到端耗时随输出长度变化，仅作参考。");
        sb.AppendLine();
        sb.AppendLine("## 二、场景结果总览");
        sb.AppendLine("| 场景 | 轮次 | 分组 | 并发 | 成功/总 | 错误率 | 平均(ms) | P95(ms) | TTFT P50 | TTFT P99 | 解码 tok/s（场景聚合） |");
        sb.AppendLine("| --- | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var r in textResults)
            sb.AppendLine($"| {r.Scenario.Name} | R{r.Round} | {r.Scenario.Group} | {r.Scenario.Concurrency} | {r.Success}/{r.Total} | {r.ErrorRate:F2}% | {Num(r.AvgLatency)} | {Num(GateSamples(r.P95, r.Success, 20))} | {Num(r.TtftP50)} | {Num(GateSamples(r.TtftP99, r.Success, 100))} | {(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))} |");
        sb.AppendLine();
        sb.AppendLine("> 场景表按轮次分行；P95 需 ≥20、P99 需 ≥100 个成功样本，不足显示为 —。");
        sb.AppendLine().AppendLine("### 并发 / 容量");
        sb.AppendLine("| 并发 | 输入 token | 成功/总 | 平均耗时 | 总耗时 | prefill | decode | HTTP 分布 |");
        sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
        foreach (var r in l2)
            sb.AppendLine($"| {r.Scenario.Concurrency} | {r.Scenario.InputTokens} | {r.Success}/{r.Total} | {(r.AvgLatency is null ? "—" : Math.Round(r.AvgLatency.Value) + " ms")} | {r.Duration:F2} s | {r.Results.Sum(x => x.PromptTokens ?? 0)} | {r.Results.Sum(x => x.CompletionTokens ?? x.Tokens ?? 0)} | {string.Join("、", r.HttpCounts.Select(kv => kv.Key + "×" + kv.Value))} |");
        sb.AppendLine().AppendLine("### 代表性用例");
        sb.AppendLine("| 用例 | 并发 | 成功/总 | 总耗时 | 平均耗时 | TTFT P50 | 说明 |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | --- |");
        foreach (var r in cases)
            sb.AppendLine($"| {r.Scenario.Name} | {r.Scenario.Concurrency} | {r.Success}/{r.Total} | {r.Duration:F2} s | {(r.AvgLatency is null ? "—" : Math.Round(r.AvgLatency.Value) + " ms")} | {Num(r.TtftP50)} | {r.Scenario.Description} |");
        if (mm.Count > 0)
        {
            sb.AppendLine().AppendLine("### 多模态识别（独立统计，不与文本混合）");
            sb.AppendLine("| 场景 | 请求数 | 成功 | 失败率 | 平均耗时 | TTFT P50 | TTFT P99 | 解码 tok/s | 说明 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var r in mm)
                sb.AppendLine($"| {r.Scenario.Name} | {r.Total} | {r.Success} | {r.ErrorRate:F2}% | {Num(r.AvgLatency)} | {Num(r.TtftP50)} | {Num(GateSamples(r.TtftP99, r.Success, 100))} | {(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))} | {r.Scenario.Description} |");
        }
        if (capacity.Count > 0)
        {
            sb.AppendLine().AppendLine("### 容量与 TPM（定时长）");
            sb.AppendLine("| 场景 | 并发 | 请求数 | 成功 | 时长 | TPM（计费） | 输出 TPM | RPM（成功） | 峰值 RPM | 峰值 TPM | 平均耗时 | P95 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var r in capacity)
                sb.AppendLine($"| {r.Scenario.Name} | {StressService.ConcurrencyOf(r.Scenario)} | {r.Total} | {r.Success} | {r.Duration:F1} s | " +
                              $"{Num(r.Tpm)} | {Num(r.OutputTpm)} | {r.SuccessRpm:F1} | {Num(r.PeakRpm)} | {Num(r.PeakTpm)} | {Num(r.AvgLatency)} | {Num(r.P95)} |");
        }
        if (cache.Count > 0)
        {
            sb.AppendLine().AppendLine("### 缓存命中（D 组，串行 >1s 间隔）");
            sb.AppendLine("| 场景 | 请求数 | 成功 | 实测命中率 | 理论命中率 | 差值(百分点) | 判定 |");
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var r in cache)
            {
                var actual = r.CacheHitRate;
                var theory = r.CacheTheoretical;
                var delta = actual is not null && theory is not null ? actual - theory : null;
                var verdict = StressService.CacheVerdict(r);
                sb.AppendLine($"| {r.Scenario.Name} | {r.Total} | {r.Success} | {Num(actual)}% | {Num(theory)}% | {Num(delta)} | {verdict} |");
            }
        }
        sb.AppendLine().AppendLine("## 三、历史自基线对照");
        sb.AppendLine("仅与同端点、同模型、同推理状态的上次采集结果对比，不涉及 SLO 或通过/不通过判定。");
        if (selfBaseline is null)
        {
            sb.AppendLine("尚未采集自基线。完成一次健康压测后点击「采集基线」，之后的复测会显示相对变化。");
        }
        else
        {
            sb.AppendLine($"基线采集时间：{selfBaseline.At:yyyy-MM-dd HH:mm}");
            sb.AppendLine("| 指标 | 历史基线 | 本次 | 变化 |");
            sb.AppendLine("| --- | ---: | ---: | ---: |");
            static string Delta(double? before, double? now, bool higherBetter)
            {
                if (before is null || now is null || before == 0) return "—";
                var pct = (now.Value - before.Value) / before.Value * 100;
                var improved = higherBetter ? pct >= 0 : pct <= 0;
                return $"{pct:+0.#;-0.#;0}% {(Math.Abs(pct) < 5 ? "持平" : improved ? "改善" : "回退")}";
            }
            sb.AppendLine($"| 首 Token P50 | {ShowNum(selfBaseline.TtftP50)} | {ShowNum(summary.TtftP50)} | {Delta(selfBaseline.TtftP50, summary.TtftP50, false)} |");
            sb.AppendLine($"| 首 Token P99 | {ShowNum(selfBaseline.TtftP99)} | {ShowNum(summary.TtftP99)} | {Delta(selfBaseline.TtftP99, summary.TtftP99, false)} |");
            sb.AppendLine($"| 每 Token 间隔 P50 | {ShowNum(selfBaseline.TpotP50)} | {ShowNum(summary.TpotP50)} | {Delta(selfBaseline.TpotP50, summary.TpotP50, false)} |");
            sb.AppendLine($"| 解码速度 | {ShowNum(selfBaseline.OutputTps)} | {ShowNum(summary.OutputTps)} | {Delta(selfBaseline.OutputTps, summary.OutputTps, true)} |");
            sb.AppendLine($"| 错误率 | {selfBaseline.ErrorRate:F2}% | {summary.ErrorRate:F2}% | {Delta(selfBaseline.ErrorRate, summary.ErrorRate, false)} |");
        }
        sb.AppendLine().AppendLine("## 四、状态分布与错误");
        sb.AppendLine("| HTTP 状态 | 次数 |");
        sb.AppendLine("| --- | ---: |");
        foreach (var kv in summary.HttpCounts.OrderByDescending(kv => kv.Value))
            sb.AppendLine($"| {kv.Key} | {kv.Value} |");
        if (summary.ErrorKinds.Count > 0)
        {
            sb.AppendLine().AppendLine("| 错误类型 | 次数 |");
            sb.AppendLine("| --- | ---: |");
            foreach (var kv in summary.ErrorKinds.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"| {kv.Key} | {kv.Value} |");
        }
        return sb.ToString();
    }

    public static string StressHtml(string model, string baseUrl, string protocol, int repeat,
        IReadOnlyList<StressScenarioResult> results, StressSummary summary, List<PerfRow> rows,
        string overall, ModelTier tier, PerfBaseline? selfBaseline, DateTime time,
        bool reasoningModel = false, int effectiveMaxTokens = 0, string modelTierLabel = "",
        string reasoningBasis = "", int rounds = 1, string officialNote = "", string effortLabel = "",
        ModelCapability? capability = null)
    {
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var host = Uri.TryCreate(ApiClient.NormalizeBase(baseUrl), UriKind.Absolute, out var uri) ? uri.Host : baseUrl;
        var slo = StressService.Slo[tier];
        var sloText = SloText(slo);
        var tierLabel = StressService.TierLabel(tier);
        var forcedThinking = capability?.ForcedThinking ?? !ReasoningControl.Resolve(model).CanDisable;
        var reasoningText = forcedThinking ? "强制思考（无法关闭）" : reasoningModel ? "开启" : "关闭";
        var effortText = effortLabel.Length > 0 ? effortLabel : "按模型默认";
        var all = results.SelectMany(r => r.Results).ToList();
        var textResults = results.Where(r => r.Scenario.Kind == ScenarioKind.Chat && r.Scenario.DurationSeconds == 0).ToList();
        var inputText = InputSizeText(textResults);
        var mmResults = results.Where(r => r.Scenario.Kind is ScenarioKind.MultimodalImage or ScenarioKind.MultimodalVideo).ToList();
        var cacheResults = results.Where(r => r.Scenario.Kind == ScenarioKind.Cache).ToList();
        var capacityResults = results.Where(r => r.Scenario.DurationSeconds > 0).ToList();
        var l2 = results.Where(r => r.Scenario.Group.Contains("并发")).ToList();
        var cases = textResults.Where(r => !r.Scenario.Group.Contains("并发")).ToList();
        var scenarioCount = results.Select(r => r.Scenario.Key).Distinct().Count();
        var l2Count = l2.Select(r => r.Scenario.Key).Distinct().Count();
        var caseCount = cases.Select(r => r.Scenario.Key).Distinct().Count();
        var red = rows.Count(r => r.Grade == "红");
        var yellow = rows.Count(r => r.Grade == "黄");
        var verdictColor = overall == "通过" ? "var(--ok)" : overall == "预警" ? "var(--warn)" : "var(--bad)";
        var verdictText = overall switch
        {
            "通过" => "全部指标达到同类 SLO，未发现容量或稳定性风险。",
            "预警" => "存在未达同类 SLO 的指标，服务可用但仍有优化空间。",
            _ => "存在明显低于同类 SLO 的指标，当前配置不建议直接上线。",
        };
        var suggestion = overall switch
        {
            "通过" => "指标全部达标，可按计划灰度或小流量上线，上线后持续观察 P99 与错误率。",
            "预警" => "建议针对未达 SLO 的指标做参数或链路优化，在业务高峰前复测。",
            _ => "建议先定位明显低于 SLO 的指标（时延、错误率或限流）原因并修复，复测通过后再上线。",
        };

        static string HttpDist(IReadOnlyDictionary<string, int> counts) => counts.Count == 0
            ? "—"
            : string.Join("、", counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key)
                .Select(kv => $"{Esc(kv.Key)} × {kv.Value}"));

        var risks = new List<(bool Red, string Text)>();
        foreach (var row in rows.Where(r => r.Grade != "绿").OrderBy(r => r.Score).Take(4))
            risks.Add((row.Grade == "红",
                $"{row.Item}实测 {(row.Value is null ? "—" : Math.Round(row.Value.Value, 2).ToString())}，同类 SLO {Math.Round(row.Standard, 2)}，" +
                (row.Grade == "红" ? "明显低于 SLO" : "低于 SLO")));
        foreach (var r in results.Where(r => r.Total > 0 && r.Failed > 0).OrderByDescending(r => r.ErrorRate).Take(3))
            risks.Add((r.ErrorRate > 50,
                $"{r.Scenario.Name} {r.Failed}/{r.Total} 次失败（{r.ErrorRate:F1}%），错误类型：{(r.ErrorKinds.Count == 0 ? "—" : string.Join("、", r.ErrorKinds.Keys))}"));

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>大模型 API 深度性能测试报告</h1>
        <div class="sub"><b>Base URL：{Esc(baseUrl)}</b> · {Esc(host)} · {Esc(model)} · 并发/容量矩阵 + 代表性用例 · 客观指标与自基线对照</div>
        <div class="meta"><span>生成时间 {stamp}</span><span>协议 {Esc(protocol)}</span>
        <span>每场景 {repeat} 次</span><span>{scenarioCount} 个场景</span></div></div>
        """;

        var banner = new StringBuilder("<div class=\"banner\">");
        banner.Append($"<p><b>本次推理：</b>{Esc(reasoningText)}；<b>思考强度</b> {Esc(effortText)}；输出上限 {effectiveMaxTokens} tokens；" +
                      $"{rounds} 轮 × 每场景 {repeat} 次；输入约 {Esc(inputText)} tokens。</p>");
        banner.Append("<p><b>看数字前先对齐三件事：</b>① <b>是否推理</b>——思考开着，首 Token 就含思考时间，关不掉思考的模型不能和关闭思考的模型直接比；" +
                      "② <b>思考强度</b>——各家 low / high / max 含义不同，思考 token 可能差几倍，直接改变 TTFT、首字和输出量；" +
                      "③ <b>上下文长度</b>——输入越长首 Token 越慢，跨场景、跨报告比较必须对齐输入长度。</p>");
        banner.Append("<p><b>TTFT 和“首字”不是一回事：</b>TTFT 是第一个非空输出 token（思考流式返回时含思考，与 NVIDIA / Azure / vLLM 口径一致）；" +
                      "首字 / TTFA 是第一条可见正文，才是用户看到答案的时间。</p>");
        if (reasoningBasis.Length > 0)
            banner.Append($"<p><b>推理判定：</b>{Esc(reasoningBasis)}</p>");
        banner.Append($"<p><b>请求与成功：</b>接口成功 {summary.HttpSuccess}/{summary.Total}（接口错误率 {summary.ApiErrorRate:F2}%）；" +
                      $"有效输出成功 {summary.Success}/{summary.Total}"
                      + (summary.MmTotal > 0 ? $"；多模态识别 {summary.MmSuccess}/{summary.MmTotal}" : "") + "。</p>");
        if (summary.ChatTotal > 0)
        {
            banner.Append($"<p><b>文本时延：</b>TTFT P50/P75/P90/P99 = {Num(summary.TtftP50)} / {Num(GateSamples(summary.TtftP75, summary.ChatSuccess, 10))} / " +
                          $"{Num(GateSamples(summary.TtftP90, summary.ChatSuccess, 20))} / {Num(GateSamples(summary.TtftP99, summary.ChatSuccess, 100))} ms；" +
                          $"TTFA（可见正文）P50/P99 = {Num(summary.TtfaP50)} / {Num(GateSamples(summary.TtfaP99, summary.ChatSuccess, 100))} ms。</p>");
            banner.Append($"<p><b>文本吞吐：</b>TPOT P50/P99 = {Num(summary.TpotP50)} / {Num(GateSamples(summary.TpotP99, summary.ChatSuccess, 100))} ms；解码 P50 {Num(summary.OutputTps, " tok/s")}；" +
                          $"单请求最大包间隔 P99 {Num(GateSamples(summary.ItlMaxP99, summary.ChatSuccess, 100), " ms")}。</p>");
        }
        else
        {
            banner.Append("<p><b>文本：</b>本次没有按次数的文本场景，未计算文本分位；缓存与容量结果单列。</p>");
        }
        if (summary.MmTotal > 0)
            banner.Append($"<p><b>多模态识别（独立统计）：</b>{summary.MmSuccess}/{summary.MmTotal}（失败率 {summary.MmErrorRate:F2}%）；" +
                          $"TTFT P50/P90/P99 = {Num(summary.MmTtftP50)} / {Num(GateSamples(summary.MmTtftP90, summary.MmSuccess, 20))} / " +
                          $"{Num(GateSamples(summary.MmTtftP99, summary.MmSuccess, 100))} ms；" +
                          $"解码 P50 {Num(summary.MmOutputTps, " tok/s")}。图片/视频输入的时延含视觉编码与上传，不与纯文本混算。</p>");
        if (summary.CacheHitRate is not null)
            banner.Append($"<p><b>文本缓存：</b>命中率 {summary.CacheHitRate:F1}%（cached {summary.CachedTokens} / prompt {summary.PrefillTokens} tokens）。</p>");
        if (summary.ReasoningTokens > 0)
            banner.Append($"<p><b>思考输出：</b>{summary.ReasoningTokens} 个思考 token；{summary.ReasoningOnly} 次只有思考没有正文；{summary.Truncated} 次因输出上限截断。</p>");
        if (tier == ModelTier.Acceptance && summary.Total < 1000)
            banner.Append($"<p><b>采样提示：</b>本次 {summary.Total} 次请求；验证 99.9% 成功率建议至少 1000 次采样。</p>");
        banner.Append($"<p><b>分位样本：</b>文本成功 {summary.ChatSuccess} 个；P95 需 ≥20、P99 需 ≥100、P99.9 需 ≥1000，" +
                      "样本不足的项显示为 —。</p>");
        banner.Append("</div>");

        var primaryCards = string.Concat(
            Card("场景数", scenarioCount.ToString(), "个", $"{rounds} 轮 × 每场景 {repeat} 次，共 {summary.Total} 次请求", "primary"),
            Card("成功率", $"{(summary.Total > 0 ? summary.Success * 100.0 / summary.Total : 0):F1}", "%", $"失败 {summary.Failed} 次", "primary"),
            Card("端到端 P95", Num(summary.LatencyP95), "ms", $"P50 {Num(summary.LatencyP50)} ms", "primary"),
            Card("文本首 Token P50", Num(summary.TtftP50), "ms",
                summary.ChatSuccess >= 100 ? $"P99 {Num(summary.TtftP99)} ms" : $"P99 样本不足（{summary.ChatSuccess} 次）", "primary"));
        var secondaryCards = string.Concat(
            Card("聚合吞吐（含并发）", summary.TextDuration > 0 ? (summary.DecodeTokens / summary.TextDuration).ToString("F1") : "—", "tok/s",
                $"{summary.DecodeTokens} tokens ÷ {summary.TextDuration:F0} s；单请求解码中位数 {Num(summary.OutputTps, " tok/s")}", "compact"),
            Card("错误率", summary.ErrorRate.ToString("F2"), "%", "全部请求口径", "compact"),
            Card("P99.9", Num(GateSamples(summary.LatencyP999, summary.ChatSuccess, 1000)), "ms",
                summary.ChatSuccess >= 1000 ? "长尾时延" : $"样本 {summary.ChatSuccess}，不足 1000", "compact"));
        var cards = $"<div class=\"cards cards-primary\">{primaryCards}</div>" +
                    $"<div class=\"cards cards-secondary cards-3\">{secondaryCards}</div>";

        var configRows = new List<string[]>
        {
            new[] { "被测对象", $"<code>{Esc(model)}</code> @ <code>{Esc(baseUrl)}</code>" },
            new[] { "模型定位", (string.IsNullOrWhiteSpace(modelTierLabel) ? Esc(tierLabel) : Esc(modelTierLabel)) + "（仅分类展示，不参与判定）" },
            new[] { "协议 / 客户端", $"{Esc(protocol)} · Token Lens · WPF / .NET 8" },
            new[] { "负载", $"并发/容量矩阵 + 代表性用例；{rounds} 轮 × 每场景 {repeat} 次，{scenarioCount} 个场景（并发/容量 {l2Count} + 用例 {caseCount}）" },
            new[] { "成功判据", "接口成功率按 HTTP 2xx 计；HTTP 200 但无任何输出记为有效输出失败" },
            new[] { "自基线", selfBaseline is null ? "未采集（可在压测页点「采集基线」）" : $"{selfBaseline.At:yyyy-MM-dd HH:mm}（TTFT P50 {Num(selfBaseline.TtftP50)} ms · 解码 {Num(selfBaseline.OutputTps)} tok/s）" },
            new[] { "时间 / 证据等级", $"{stamp} · B 本机实测 / C 推算（不含服务端直读）" },
        };
        var configSection = new StringBuilder("<div class=\"section\"><h2>附录：测试配置</h2><table class=\"kv\">");
        foreach (var row in configRows)
            configSection.Append("<tr><td>").Append(row[0]).Append("</td><td>").Append(row[1]).Append("</td></tr>");
        configSection.Append("</table></div>");

        var scenarioRows = textResults.Select(r => new[]
        {
            $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
            $"<td class=\"num\">R{r.Round}</td>",
            $"<td><span class=\"pill\">{Esc(r.Scenario.Group)}</span></td>",
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{r.ErrorRate:F1}%</td>",
            $"<td class=\"num\">{Num(r.AvgLatency)}</td>",
            $"<td class=\"num\">{Num(GateSamples(r.P95, r.Success, 20))}</td>",
            $"<td class=\"num\">{Num(r.TtftP50)}</td>",
            $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.Success, 100))}</td>",
            $"<td class=\"num\">{(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))}</td>",
        });
        var summaryRows = textResults.Select(r => new[]
        {
            $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{Num(r.TtftP50)}</td>",
            $"<td class=\"num\">{(r.ErrorRate > 0 ? $"<span class=\"tag err\">{r.ErrorRate:F1}%</span>" : "<span class=\"tag ok\">0%</span>")}</td>",
        });
        var scenarioSection = $"<div class=\"section\"><h2>二、场景结果总览（文本对话）</h2>" +
            Table(new[] { "场景", "~并发", "~成功/总", "~TTFT P50", "~错误率" }, summaryRows) +
            "<details class=\"fold\"><summary>查看完整场景指标</summary>" +
            Table(new[] { "场景", "轮次", "分组", "并发", "成功/总", "错误率", "平均 (ms)", "P95 (ms)", "TTFT P50", "TTFT P99", "解码 tok/s（场景聚合）" }, scenarioRows) +
            "</details>" +
            "<p class=\"note-line\">按轮次分行，避免同名场景在不同轮被当成矛盾数据；P95 需 ≥20、P99 需 ≥100 个成功样本，不足显示为 —。</p></div>";

        var l2Rows = l2.Select(r => new[]
        {
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Scenario.InputTokens}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
            $"<td class=\"num\">{r.Duration:F2} s</td>",
            $"<td class=\"num\">{r.Results.Sum(x => x.PromptTokens ?? 0)}</td>",
            $"<td class=\"num\">{r.Results.Sum(x => x.CompletionTokens ?? x.Tokens ?? 0)}</td>",
            $"<td>{HttpDist(r.HttpCounts)}</td>",
        });
        var l2Section = new StringBuilder("<div class=\"section\"><h2>三、并发 / 容量</h2>");
        l2Section.Append("<p class=\"note-line\">同一输入规模下不同并发路数的成功情况与流量分布，prefill / decode 为接口 usage 累计值。</p>");
        l2Section.Append(Table(new[] { "并发", "输入 token", "成功/总", "平均耗时", "总耗时", "prefill 量", "decode 量", "HTTP 分布" }, l2Rows));
        l2Section.Append("</div>");

        var caseRows = cases.Select(r => new[]
        {
            $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
            $"<td class=\"num\">{r.Scenario.Concurrency}</td>",
            $"<td class=\"num\">{r.Success}/{r.Total}</td>",
            $"<td class=\"num\">{r.Duration:F2} s</td>",
            $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
            $"<td class=\"num\">{Num(r.TtftP50, " ms")}</td>",
            $"<td class=\"num\">{(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))}</td>",
            $"<td>{HttpDist(r.HttpCounts)}</td>",
        });
        var casesSection = new StringBuilder("<div class=\"section\"><h2>四、代表性用例</h2>");
        casesSection.Append(Table(new[] { "用例", "并发", "成功/总", "总耗时", "平均耗时", "TTFT P50", "解码 tok/s", "HTTP 分布" }, caseRows));
        if (cases.Count > 0)
        {
            casesSection.Append("<h3>用例说明</h3>");
            casesSection.Append(Table(new[] { "用例", "设计目的" }, cases.Select(r => new[]
            {
                $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                $"<td>{Esc(r.Scenario.Description)}</td>",
            })));
        }
        casesSection.Append("</div>");

        if (all.Count > 0)
        {
            static List<string[]> BuildReqRows(IEnumerable<StressScenarioResult> src)
            {
                var rows = new List<string[]>();
                foreach (var r in src)
                {
                    for (var i = 0; i < r.Results.Count; i++)
                    {
                        var x = r.Results[i];
                        var elapsed = x.Elapsed is null ? "—" : Math.Round(x.Elapsed.Value).ToString();
                        var ttft = x.Ttft is null ? "—" : Math.Round(x.Ttft.Value).ToString();
                        var tokens = (x.CompletionTokens ?? x.Tokens)?.ToString() ?? "—";
                        var state = x.Ok
                            ? "<span class=\"tag ok\">成功</span>"
                            : "<span class=\"tag err\">失败</span>";
                        var note = x.Ok
                            ? (x.ContentChars == 0 && x.ReasoningChars > 0
                                ? "OK（仅返回思考，无正文；思考 token 已计入吞吐）"
                                : x.Truncated ? "OK（finish_reason=length，输出被截断）" : "OK")
                            : Esc(ApiClient.Truncate(x.Error ?? "", 120));
                        rows.Add(new[]
                        {
                            $"<td>{Esc(r.Scenario.Name)}</td>",
                            $"<td class=\"num\">R{r.Round}</td>",
                            $"<td class=\"num\">#{i + 1}</td>",
                            $"<td class=\"num\">{x.StatusCode?.ToString() ?? (x.Error is null ? "200" : "网络")}</td>",
                            $"<td class=\"num\">{elapsed}</td>",
                            $"<td class=\"num\">{ttft}</td>",
                            $"<td class=\"num\">{tokens}</td>",
                            $"<td>{state}</td>",
                            $"<td class=\"muted\">{note}</td>",
                        });
                    }
                }
                return rows;
            }

            var textReqRows = BuildReqRows(textResults);
            if (textReqRows.Count > 0)
                casesSection.Append($"<details class=\"fold\"><summary>展开全部 {textReqRows.Count} 条文本请求明细</summary>")
                    .Append(Table(new[] { "用例", "轮次", "#", "状态", "耗时 (ms)", "TTFT (ms)", "输出 tokens", "结果", "说明" }, textReqRows))
                    .Append("</details>");
            var mmReqRows = BuildReqRows(mmResults);
            if (mmReqRows.Count > 0)
                casesSection.Append($"<details class=\"fold\"><summary>展开全部 {mmReqRows.Count} 条多模态识别明细（独立统计）</summary>")
                    .Append(Table(new[] { "场景", "轮次", "#", "状态", "耗时 (ms)", "TTFT (ms)", "输出 tokens", "结果", "说明" }, mmReqRows))
                    .Append("</details>");
        }

        var excerpts = new StringBuilder();
        foreach (var r in results)
        {
            var sample = r.Results.FirstOrDefault(x => x.Ok && x.Output.Length > 0);
            if (sample is null) continue;
            var text = sample.Output.Length > 360 ? sample.Output[..360] + "…" : sample.Output;
            excerpts.Append($"<h3>{Esc(r.Scenario.Name)}</h3><pre class=\"prompt\">{Esc(text)}</pre>");
        }
        if (excerpts.Length > 0)
            casesSection.Append("<details class=\"fold\"><summary>查看各用例的输出摘要</summary>").Append(excerpts).Append("</details>");

        static string Chart((string Label, double? Cur, double? Base)[] items)
        {
            var max = items.SelectMany(i => new[] { i.Cur ?? 0, i.Base ?? 0 }).DefaultIfEmpty(1).Max();
            var sb = new StringBuilder("<div class=\"lat-chart\">");
            foreach (var item in items)
            {
                var curHeight = item.Cur is null ? 2 : Math.Max(2, item.Cur.Value / Math.Max(1, max) * 120);
                var curText = item.Cur is null ? "—" : Math.Round(item.Cur.Value).ToString();
                sb.Append("<div class=\"lat-col\"><div class=\"lat-bars\">")
                    .Append($"<div class=\"b cur\" style=\"height:{curHeight:F0}px\" title=\"实测 {curText} ms\"></div>");
                if (item.Base is double b)
                    sb.Append($"<div class=\"b base\" style=\"height:{Math.Max(2, b / Math.Max(1, max) * 120):F0}px\" title=\"基线 {Math.Round(b)} ms\"></div>");
                sb.Append($"</div><div class=\"v\">{curText}</div><div class=\"l\">{Esc(item.Label)}</div></div>");
            }
            return sb.Append("</div>").ToString();
        }

        // 报告只展示本次实测与自基线，不再内置厂商参考基线
        var hasRefBaseline = false;
        double? Ref(string key) => null;
        var latencySection = new StringBuilder(hasRefBaseline
            ? "<div class=\"section\"><h2>五、时延分布（实测 vs 基线）</h2>"
            : "<div class=\"section\"><h2>五、时延分布（实测）</h2>");
        latencySection.Append("<div class=\"legend\"><span><i class=\"cur\"></i>实测</span>"
            + (hasRefBaseline ? "<span><i class=\"base\"></i>参考基线（仅对照）</span>" : "")
            + "</div>");
        latencySection.Append("<h3>端到端时延</h3>")
            .Append(Chart(new (string, double?, double?)[]
            {
                ("P50", summary.LatencyP50, Ref("latency_p50")),
                ("P75", summary.LatencyP75, Ref("latency_p75")),
                ("P90", summary.LatencyP90, Ref("latency_p90")),
                ("P95", summary.LatencyP95, Ref("latency_p95")),
                ("P99", GateSamples(summary.LatencyP99, summary.ChatSuccess, 100), Ref("latency_p99")),
                ("P99.9", GateSamples(summary.LatencyP999, summary.ChatSuccess, 1000), Ref("latency_p999")),
            }));
        latencySection.Append("<h3>首 Token 时延</h3>")
            .Append(Chart(new (string, double?, double?)[]
            {
                ("TTFT P50", summary.TtftP50, Ref("ttft_p50")),
                ("TTFT P99", GateSamples(summary.TtftP99, summary.ChatSuccess, 100), Ref("ttft_p99")),
            }));
        latencySection.Append("<p class=\"note-line\" style=\"margin-top:12px\">端到端时延随输出长度变化，仅作纵向观察；报告不做 SLO 判定，是否达标由使用方自行判断。每组直方按组内最大值归一，柱子悬停可查看精确数值。P99 需 ≥100、P99.9 需 ≥1000 个成功样本，不足时不展示。</p>");
        latencySection.Append("</div>");

        var roundsSection = new StringBuilder();
        if (summary.Rounds.Count > 1)
        {
            roundsSection.Append("<div class=\"section\"><h2>轮间稳定性（每轮独立执行）</h2>");
            roundsSection.Append("<p class=\"note-line\">每轮重新建连、按同一参数复测；总分位取多轮合并样本，本表用于判断是否存在单轮异常。</p>");
            roundsSection.Append(Table(new[] { "轮次", "文本样本", "TTFT P50", "TTFT P99", "TPOT P50", "解码 tok/s", "包间隔 P99" },
                summary.Rounds.Select(r => new[]
                {
                    $"<td class=\"num\">R{r.Round}</td>",
                    $"<td class=\"num\">{r.TextSuccess}/{r.TextTotal}</td>",
                    $"<td class=\"num\">{Num(r.TtftP50, " ms")}</td>",
                    $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.TextSuccess, 100), " ms")}</td>",
                    $"<td class=\"num\">{Num(r.TpotP50, " ms")}</td>",
                    $"<td class=\"num\">{Num(r.OutputTps, " tok/s")}</td>",
                    $"<td class=\"num\">{Num(GateSamples(r.ItlMaxP99, r.TextSuccess, 100), " ms")}</td>",
                })));
            roundsSection.Append("<p class=\"note-line\">每轮样本通常不足 100，P99 显示为 —；判断轮间异常优先看 P50 与成功率。</p>");
            roundsSection.Append("</div>");
        }

        var baselineSection = new StringBuilder("<div class=\"section\"><h2>六、历史自基线对照</h2>");
        baselineSection.Append("<p class=\"note-line\">仅与同一端点、同一模型、同一推理状态下上次采集的结果对比，不涉及 SLO 或通过/不通过判定。</p>");
        if (selfBaseline is null)
        {
            baselineSection.Append("<p class=\"note-line\">尚未采集自基线。完成一次压测后点击「采集基线」，后续复测会显示相对变化。</p>");
        }
        else
        {
            static string DeltaTag(double? before, double? now, bool higherBetter)
            {
                if (before is null || now is null) return "<span class=\"muted\">—</span>";
                if (before == 0)
                    return now == 0
                        ? "<span class=\"tag ok\">持平</span>"
                        : "<span class=\"tag err\">出现失败</span>";
                var pct = (now.Value - before.Value) / before.Value * 100;
                var flat = Math.Abs(pct) < 5;
                var improved = higherBetter ? pct >= 0 : pct <= 0;
                var word = flat ? "持平" : improved ? "改善" : "回退";
                var cls = flat || improved ? "ok" : "err";
                return $"<span class=\"tag {cls}\">{word} {pct:+0.#;-0.#;0}%</span>";
            }
            baselineSection.Append($"<p class=\"note-line\">基线采集于 {selfBaseline.At:yyyy-MM-dd HH:mm}，变化幅度小于 5% 视为持平。</p>");
            baselineSection.Append(Table(new[] { "指标", "历史基线", "本次", "变化" }, new[]
            {
                new[] { "首 Token P50 (ms)", ShowNum(selfBaseline.TtftP50), ShowNum(summary.TtftP50), DeltaTag(selfBaseline.TtftP50, summary.TtftP50, false) },
                new[] { "首 Token P99 (ms)", ShowNum(selfBaseline.TtftP99), ShowNum(summary.TtftP99), DeltaTag(selfBaseline.TtftP99, summary.TtftP99, false) },
                new[] { "每 Token 间隔 P50 (ms)", ShowNum(selfBaseline.TpotP50), ShowNum(summary.TpotP50), DeltaTag(selfBaseline.TpotP50, summary.TpotP50, false) },
                new[] { "解码速度 (tok/s)", ShowNum(selfBaseline.OutputTps), ShowNum(summary.OutputTps), DeltaTag(selfBaseline.OutputTps, summary.OutputTps, true) },
                new[] { "错误率 (%)", selfBaseline.ErrorRate.ToString("F2"), summary.ErrorRate.ToString("F2"), DeltaTag(selfBaseline.ErrorRate, summary.ErrorRate, false) },
            }));
        }
        baselineSection.Append("</div>");

        var statusSection = new StringBuilder("<div class=\"section\"><h2>七、状态分布与错误类型</h2>");
        statusSection.Append("<div class=\"stat-grid\">")
            .Append(Stat("HTTP 2xx", summary.HttpCounts.Where(kv => kv.Key.StartsWith("HTTP 2")).Sum(kv => kv.Value).ToString(), "次"))
            .Append(Stat("非 2xx 响应", summary.HttpCounts.Where(kv => !kv.Key.StartsWith("HTTP 2")).Sum(kv => kv.Value).ToString(), "次"))
            .Append(Stat("错误类型", summary.ErrorKinds.Count.ToString(), "类"))
            .Append(Stat("请求总数", summary.Total.ToString(), "次"))
            .Append("</div>");
        statusSection.Append("<h3>HTTP 状态分布</h3>")
            .Append(Table(new[] { "状态", "次数" }, summary.HttpCounts.OrderByDescending(kv => kv.Value)
                .Select(kv => new[] { Esc(kv.Key), $"<td class=\"num\">{kv.Value}</td>" })));
        statusSection.Append("<h3>错误类型</h3>")
            .Append(Table(new[] { "类型", "次数" }, summary.ErrorKinds.OrderByDescending(kv => kv.Value)
                .Select(kv => new[] { Esc(kv.Key), $"<td class=\"num\">{kv.Value}</td>" })));
        var errGroups = all.Where(x => !x.Ok).GroupBy(x => x.Error ?? "未知错误").OrderByDescending(g => g.Count()).Take(10).ToList();
        if (errGroups.Count > 0)
        {
            statusSection.Append("<h3>错误信息明细</h3>")
                .Append(Table(new[] { "错误信息", "次数" }, errGroups.Select(g => new[]
                {
                    $"<td><code>{Esc(ApiClient.Truncate(g.Key, 180))}</code></td>",
                    $"<td class=\"num\">{g.Count()}</td>",
                })));
        }
        statusSection.Append("</div>");

        var methodology = """
        <div class="section"><h2>附录：测试方法与口径</h2><ul class="findings">
        <li><b>测试项来源</b>：覆盖并发/容量矩阵与代表性用例，对应客户报告中的 L2 与 L7 层；勾选「测试多模态识别」时追加 L8 图片/视频识别场景。</li>
        <li><b>多模态识别</b>：使用 exe 同目录 samples 文件夹中的固定图片/视频作为输入，每个素材发一条请求，要求模型描述内容、识别文字与图表；TTFT 包含上传与视觉编码耗时，仅用于衡量识别效率。<b>多模态与文本的成功率、TTFT、TPOT、端到端分位数全部独立计算，不合并样本、不互相插值</b>；报告中的“文本性能”一栏只使用文本对话请求。</li>
        <li><b>请求构造</b>：按目标输入 token 数拼接背景材料与任务指令（中文约 1.5 字/token），每条请求独立，避免前缀缓存抬高吞吐。</li>
        <li><b>执行方式</b>：每个场景按设定并发同时发起请求，每路重复 N 次；并发与串行分开统计。</li>
        <li><b>成功判据</b>：接口成功率按 HTTP 2xx 判定（5xx、超时、连接断开为失败）；有效输出成功率另计，HTTP 200 但流为空视为失败，并在错误明细中记录事件数与 finish_reason。</li>
        <li><b>时延口径</b>：TTFT = 首个可见 token 时间；首字（TTFA）= 首个非思考正文 token 时间；TPOT = 首 token 之后的平均每 token 间隔；解码速度 ≈ 1000 ÷ TPOT；包间延迟 = 单条请求内最大相邻包间隔，再取 P99；端到端耗时 = 请求发出到最后一次输出，随输出长度变化，仅作参考。</li>
        <li><b>缓存口径</b>：命中率 = cached_tokens ÷ prompt_tokens，取接口 usage 返回值；用于验证前缀缓存是否生效。</li>
        <li><b>思考内容</b>：同时识别 reasoning_content、reasoning、thinking 三种思考流字段。推理模型在小 max_tokens 下可能把预算全部用于思考、没有正文，这类请求仍计入吞吐与 TTFT，但会在请求明细中标注「仅思考，无正文」。</li>
        <li><b>不做 SLO 判定</b>：报告只呈现实测指标与自基线变化，不设通过/不通过、红黄绿灯或综合评分；业务侧可自行拿数据与合同或内部标准比对。</li>
        <li><b>自基线</b>：同一模型 + 端点的历史结果用于回归对比，变化幅度小于 5% 视为持平；不用于通过/不通过判定。</li>
        <li><b>推理模式</b>：测试默认关闭推理，以观察模型直接作答的真实返回；DeepSeek / Kimi / Qwen 通过 thinking.type 或 enable_thinking 关闭。GLM-5.3 系列、Kimi K3 系列与 OpenAI 推理系列无法真正关闭思考，会按官方最低强度发送，并在报告中标注为「强制思考（无法关闭）」。开启或关不掉思考时，输出上限自动抬高（GLM / OpenAI 推理系列 ≥4096，Kimi K3 ≥16000）；自基线按推理状态分开保存。</li>
        <li><b>端到端时延</b>：随输出长度变化，报告保留 P50–P99.9 供纵向观察，但不作为跨模型判级依据。</li>
        <li><b>证据等级</b>：本报告为 B 本机实测与 C 推算结果，未包含服务端直读指标；token 统计以接口 usage 为准，缺失时标注。</li>
        </ul></div>
        """;

        var capacitySection = new StringBuilder();
        if (capacityResults.Count > 0)
        {
            capacitySection.Append("<div class=\"section\"><h2>容量与 TPM（定时长）</h2>");
            capacitySection.Append("<p class=\"note-line\">按设定时长持续加压。TPM = 成功请求的（prompt + completion）tokens ÷ 实际时长 × 60；" +
                                   "RPM = 请求数 ÷ 实际时长 × 60；峰值取 60 秒滑动窗口（不足 60 秒按实际窗口折算）。失败请求不贡献 token，但占用时长。</p>");
            capacitySection.Append("<div class=\"table-scroll\" tabindex=\"0\">");
            capacitySection.Append(Table(new[]
            {
                "场景", "并发", "请求数", "成功", "时长", "TPM（计费）", "输出 TPM",
                "RPM（成功）", "峰值 RPM", "峰值 TPM", "平均耗时", "P95",
            }, capacityResults.Select(r => new[]
            {
                $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                $"<td class=\"num\">{StressService.ConcurrencyOf(r.Scenario)}</td>",
                $"<td class=\"num\">{r.Total}</td>",
                $"<td class=\"num\">{r.Success}</td>",
                $"<td class=\"num\">{r.Duration:F1} s</td>",
                $"<td class=\"num\">{Num(r.Tpm)}</td>",
                $"<td class=\"num\">{Num(r.OutputTpm)}</td>",
                $"<td class=\"num\">{r.SuccessRpm:F1}</td>",
                $"<td class=\"num\">{Num(r.PeakRpm)}</td>",
                $"<td class=\"num\">{Num(r.PeakTpm)}</td>",
                $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
                $"<td class=\"num\">{Num(r.P95, " ms")}</td>",
            }), extraClass: "load-table", sortButtons: false));
            capacitySection.Append("</div>");
            capacitySection.Append("</div>");
        }

        var cacheSection = new StringBuilder();
        if (cacheResults.Count > 0)
        {
            cacheSection.Append("<div class=\"section\"><h2>缓存命中（D 组，串行 &gt;1s 间隔）</h2>");
            cacheSection.Append("<p class=\"note-line\">实测命中率 = cached_tokens ÷ prompt_tokens；理论命中率 = 共享前缀 token ÷ 平均 prompt token。判据：D1/D2 ≥ 理论值 − 2 个百分点，D3 应接近 0。</p>");
            cacheSection.Append(Table(new[] { "场景", "请求数", "成功", "实测命中率", "理论命中率", "差值(百分点)", "判定" },
                cacheResults.Select(r =>
                {
                    var actual = r.CacheHitRate;
                    var theory = r.CacheTheoretical;
                    var delta = actual is not null && theory is not null ? actual - theory : null;
                    var verdict = StressService.CacheVerdict(r);
                    return new[]
                    {
                        $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                        $"<td class=\"num\">{r.Total}</td>",
                        $"<td class=\"num\">{r.Success}</td>",
                        $"<td class=\"num\">{Num(actual)}%</td>",
                        $"<td class=\"num\">{Num(theory)}%</td>",
                        $"<td class=\"num\">{Num(delta)}</td>",
                        $"<td>{Esc(verdict)}</td>",
                    };
                })));
            cacheSection.Append("</div>");
        }

        var mmList = mmResults;
        var mmSection = new StringBuilder();
        if (mmList.Count > 0)
        {
            mmSection.Append("<div class=\"section\"><h2>多模态识别（可选，独立统计）</h2>");
            mmSection.Append("<p class=\"note-line\">素材来自 exe 同目录 samples 文件夹（随程序自动释放）。成功判据：HTTP 2xx 且返回可见正文；" +
                             "TTFT 包含文件上传与视觉编码耗时，用于衡量模型对图片/视频内容的识别效率。" +
                             "本节数据与文本性能完全分开，不与文本分位数混算。</p>");
            mmSection.Append(Table(new[] { "总体", "请求数", "成功", "失败率", "TTFT P50", "TTFT P90", "TTFT P99", "TPOT P50", "解码 P50", "端到端 P50" },
                new[]
                {
                    new[]
                    {
                        $"<td><b>全部多模态</b></td>",
                        $"<td class=\"num\">{summary.MmTotal}</td>",
                        $"<td class=\"num\">{summary.MmSuccess}</td>",
                        $"<td class=\"num\">{summary.MmErrorRate:F2}%</td>",
                        $"<td class=\"num\">{Num(summary.MmTtftP50, " ms")}</td>",
                        $"<td class=\"num\">{Num(GateSamples(summary.MmTtftP90, summary.MmSuccess, 20), " ms")}</td>",
                        $"<td class=\"num\">{Num(GateSamples(summary.MmTtftP99, summary.MmSuccess, 100), " ms")}</td>",
                        $"<td class=\"num\">{Num(summary.MmTpotP50, " ms")}</td>",
                        $"<td class=\"num\">{Num(summary.MmOutputTps, " tok/s")}</td>",
                        $"<td class=\"num\">{Num(summary.MmLatencyP50, " ms")}</td>",
                    },
                }));
            mmSection.Append("<h3>按场景</h3>");
            mmSection.Append(Table(new[] { "场景", "请求数", "成功", "失败率", "平均耗时", "TTFT P50", "TTFT P99", "解码 tok/s", "说明" },
                mmList.Select(r => new[]
                {
                    $"<td><code>{Esc(r.Scenario.Name)}</code></td>",
                    $"<td class=\"num\">{r.Total}</td>",
                    $"<td class=\"num\"><span class=\"tag {(r.ErrorRate == 0 ? "ok" : "err")}\">{r.Success}</span></td>",
                    $"<td class=\"num\">{r.ErrorRate:F2}%</td>",
                    $"<td class=\"num\">{Num(r.AvgLatency, " ms")}</td>",
                    $"<td class=\"num\">{Num(r.TtftP50, " ms")}</td>",
                    $"<td class=\"num\">{Num(GateSamples(r.TtftP99, r.Success, 100), " ms")}</td>",
                    $"<td class=\"num\">{Num(r.DecodeTps, "")}</td>",
                    $"<td class=\"muted\">{Esc(r.Scenario.Description)}</td>",
                })));
            mmSection.Append("</div>");
        }

        var riskSection = new StringBuilder();
        if (risks.Count > 0)
        {
            riskSection.Append("<div class=\"section\"><h2>一、关键风险</h2><ul class=\"risks\">");
            foreach (var (isRed, text) in risks.Take(4))
                riskSection.Append($"<li{(isRed ? " class=\"red\"" : "")}>{Esc(text)}</li>");
            riskSection.Append("</ul></div>");
        }
        var detailSections =
            "<details class=\"fold\"><summary>测试配置与口径</summary>" + configSection + methodology + "</details>" +
            "<details class=\"fold\"><summary>并发 / 容量、缓存与多模态</summary>" +
            l2Section + capacitySection + cacheSection + mmSection + "</details>" +
            "<details class=\"fold\"><summary>时延、轮间稳定性、自基线与错误</summary>" +
            latencySection + roundsSection + baselineSection + statusSection + "</details>" +
            "<details class=\"fold\"><summary>代表性用例</summary>" + casesSection + "</details>";
        var body = hero + cards + riskSection + banner + scenarioSection + detailSections;
        return Page($"大模型 API 深度性能测试报告 · {baseUrl} · {model} · {stamp}", body.ToString(), stamp);
    }

    // ------------------------------------------------------------------ 文生图 / 文生视频对比报告
    // ------------------------------------------------------------------ 并发测试
    private static string LoadModeLabel(LoadMode mode) => mode switch
    {
        LoadMode.Rate => "固定速率（开环）",
        LoadMode.Ladder => "自动阶梯",
        LoadMode.Burst => "突发/爬升",
        LoadMode.Mixed => "混合负载",
        _ => "固定并发（闭环）",
    };

    private static List<(string Key, string Value)> LoadConfigPairs(LoadOptions options,
        int maxTokens, string profileName, string reasoningLabel)
    {
        var pairs = new List<(string, string)> { ("压测模式", LoadModeLabel(options.Mode)) };
        if (options.Mode == LoadMode.Fixed)
        {
            pairs.Add(("压测并发", $"{options.Concurrency} 路（同时对同一个模型发起）"));
            pairs.Add(("轮次", $"每路 {options.Rounds} 次，每模型共 {options.Concurrency * options.Rounds} 个请求"));
        }
        else if (options.Mode == LoadMode.Ladder)
        {
            pairs.Add(("阶梯", $"1→2→4…→{options.Concurrency}；每档 {options.Rounds} 轮"));
            pairs.Add(("自动停止", options.AutoStop
                ? "成功率 <95%、限流 ≥5% 或 TTFT P95 超稳定基线 5 倍"
                : "已关闭（强制跑满所选阶梯）"));
        }
        else if (options.Mode == LoadMode.Burst)
        {
            var target = options.BurstTargetRate > 0 ? options.BurstTargetRate : options.Rate;
            pairs.Add(("目标速率", $"{target:0.##} req/s"));
            pairs.Add(("爬升 / 保持", $"{options.BurstRampSeconds:0.#} s / {options.BurstHoldSeconds:0.#} s"));
            pairs.Add(("最大在途", options.Concurrency.ToString()));
        }
        else if (options.Mode == LoadMode.Mixed)
        {
            pairs.Add(("请求速率", $"{options.Rate:0.##} req/s（泊松到达）"));
            pairs.Add(("最大在途", options.Concurrency.ToString()));
            pairs.Add(("总请求数", options.TotalRequests.ToString()));
            var mix = options.MixClasses is { Count: > 0 }
                ? string.Join(" / ", options.MixClasses.Select(c => $"{c.Name} {c.Weight * 100:F0}%"))
                : "内置 50% 短对话 / 50% 标准负载";
            pairs.Add(("负载构成", mix));
        }
        else
        {
            pairs.Add(("请求速率", $"{options.Rate:0.##} req/s（泊松到达）"));
            pairs.Add(("最大在途", options.Concurrency.ToString()));
            pairs.Add(("总请求数", options.TotalRequests.ToString()));
        }
        pairs.Add(("随机 nonce", options.RandomizePrompt ? "是（每条请求加随机前缀，避开前缀缓存）" : "否"));
        pairs.Add(("测试负载", profileName));
        pairs.Add(("推理口径", reasoningLabel.Length > 0 ? reasoningLabel : "按模型默认"));
        pairs.Add(("最大输出", $"{maxTokens} tokens"));
        return pairs;
    }

    private static string LoadConfigMarkdown(LoadOptions options, int maxTokens,
        string profileName, string reasoningLabel)
        => string.Concat(LoadConfigPairs(options, maxTokens, profileName, reasoningLabel)
            .Select(p => $"| {p.Key} | {p.Value} |{Environment.NewLine}"));

    private static string LoadConfigHtml(LoadOptions options, int maxTokens,
        string profileName, string reasoningLabel)
        => string.Concat(LoadConfigPairs(options, maxTokens, profileName, reasoningLabel)
            .Select(p => $"<tr><th>{Esc(p.Key)}</th><td>{Esc(p.Value)}</td></tr>"));

    private sealed record LoadInsight(
        string Model, LevelResult First, LevelResult Peak, LevelResult? Saturation,
        LevelResult? GoodPeak, LevelResult? Recommended,
        double? TpotDeltaPct, double? TpsDeltaPct, double OutputGrowth, string StopText);

    /// <summary>按模型串联各档数据：找饱和点、有效吞吐拐点，并判断瓶颈在排队还是解码。</summary>
    private static List<LoadInsight> AnalyzeLoad(IReadOnlyList<LevelResult> results, string stopReason, int sloMs)
    {
        var insights = new List<LoadInsight>();
        foreach (var group in results.GroupBy(r => r.Model))
        {
            var rows = group.OrderBy(r => r.Concurrency).ThenBy(r => r.Rate ?? 0).ToList();
            if (rows.Count == 0) continue;
            var first = rows[0];
            var peak = rows[^1];
            var sat = rows.FirstOrDefault(r => r.Success > 0 &&
                (r.GoodRate < 95 || (r.TtftP50 is double p50 && p50 > sloMs)));
            var goodPeak = rows.OrderByDescending(r => r.GoodQps).First();
            var recommended = rows.Where(r => r.SuccessRate >= 99 && r.GoodRate >= 95)
                .OrderByDescending(r => r.Concurrency).FirstOrDefault();
            double? tpotPct = first.TpotP50 is double a && a > 0 && peak.TpotP50 is double b
                ? (b - a) * 100.0 / a : null;
            double? tpsPct = first.TpsP50 is double ta && ta > 0 && peak.TpsP50 is double tb
                ? (tb - ta) * 100.0 / ta : null;
            var growth = first.OutputTps > 0 ? peak.OutputTps / first.OutputTps : 0;
            var stop = stopReason.Split('；', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault(s => s.Contains(group.Key, StringComparison.OrdinalIgnoreCase)) ?? "";
            insights.Add(new LoadInsight(group.Key, first, peak, sat, goodPeak, recommended,
                tpotPct, tpsPct, growth, stop));
        }
        return insights;
    }

    private static string LevelLabel(LevelResult r)
        => r.Rate is double rate ? $"{rate:0.##} req/s" : $"{r.Concurrency} 并发";

    private static string LoadVerdictSummary(LoadInsight insight, int sloMs)
    {
        if (insight.Saturation is not { } sat)
            return $"{insight.Model}：在最高 {LevelLabel(insight.Peak)} 内未出现明显饱和。";
        var peakMetric = ConcurrencyService.DisplayP95(insight.Peak) is double p95
            ? $"P95 首 Token {Num(p95)}"
            : $"首 Token P50 {Num(insight.Peak.TtftP50)}（样本不足，未出 P95）";
        return $"{insight.Model}：{LevelLabel(sat)} 起有效吞吐跌破 95%，首 Token 已超 SLO（{sloMs} ms）；" +
               $"最高档 {peakMetric}，首档 P50 为 {Num(insight.First.TtftP50)}。";
    }

    private static string LoadAttribution(LoadInsight insight)
    {
        var tpot = insight.TpotDeltaPct;
        var tps = insight.TpsDeltaPct;
        var decode = tpot is <= 20 && tps is < 0
            ? $"解码侧稳定：TPOT {ShowNum(insight.First.TpotP50)}→{ShowNum(insight.Peak.TpotP50)} ms，" +
              $"聚合输出增长 {insight.OutputGrowth:F1} 倍，但单请求速率下降 {Math.Abs(tps!.Value):F0}% —— " +
              "瓶颈是排队导致首 Token 变慢，不是解码算力退化。"
            : tpot is > 50
                ? $"TPOT 上升 {tpot:F0}%，解码侧明显退化；继续加压会同时恶化首字与出字。"
                : tpot is double p
                    ? $"TPOT 上升 {p:F0}%（批处理变大的常见副作用），但聚合输出仍增长 {insight.OutputGrowth:F1} 倍，" +
                      "主要瓶颈仍是排队。"
                    : "样本不足以判断解码侧是否退化。";
        var plateau = insight.GoodPeak is { } gp && insight.Peak.Concurrency > 0 && gp.Concurrency < insight.Peak.Concurrency
            ? $"有效 QPS 在 {LevelLabel(gp)} 附近见顶（{gp.GoodQps:F2} req/s），之后加并发只推高延迟。"
            : "";
        var stop = insight.StopText.Length > 0 ? $"阶梯在 {insight.StopText}。" : "";
        return decode + (plateau.Length > 0 ? " " + plateau : "") + (stop.Length > 0 ? " " + stop : "");
    }

    public static string ConcurrencyMarkdown(string baseUrl, string protocol,
        LoadOptions options, int maxTokens, string profileName, string reasoningLabel,
        DateTime time, IReadOnlyList<LevelResult> results, string stopReason = "")
    {
        var sb = new StringBuilder();
        var modelCount = results.Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        sb.AppendLine("# 大模型 API 并发测试报告").AppendLine();
        sb.AppendLine($"**Base URL**：`{baseUrl}`　|　**协议**：{protocol}　|　**时间**：{time:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();
        sb.AppendLine($"**模型**：{modelCount} 个　|　**档位**：{results.Count} 个");
        sb.AppendLine();
        sb.AppendLine("| 配置 | 说明 |");
        sb.AppendLine("| --- | --- |");
        sb.Append(LoadConfigMarkdown(options, maxTokens, profileName, reasoningLabel));
        sb.AppendLine();
        sb.AppendLine("> 口径：各档串行执行，全部结束后统计。QPS = 总请求数 ÷ 总墙钟（各档墙钟之和）；");
        sb.AppendLine($"> P95 需 ≥20 个成功样本、P99 需 ≥100 个，样本不足显示为 —；");
        sb.AppendLine("> TTFT 是第一个非空输出 token（思考流式返回时含思考），不是第一条可见正文。");
        if (stopReason.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"> 阶梯提前停止：{stopReason}");
        }
        sb.AppendLine();
        sb.AppendLine("| 模型 | 模式 | 并发 | 请求/成功 | 成功率 | QPS | RPM(成功) | TPM(计费) | 输出 TPM | 输出 tok/s | TTFT P50 | TTFT P90 | TTFT P95 | TTFT P99 | TPOT P50 | 单请求 tok/s | TPS P95 | TPS P99 | 平均在途 | 时长 P90 | 429 |");
        sb.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var r in results)
        {
            sb.AppendLine($"| {r.Model} | {r.Mode} | {r.Concurrency} | {r.Planned}/{r.Success} | {r.SuccessRate:F1}% | " +
                          $"{r.Qps:F2} | {r.SuccessRpm:F0} | {Num(r.Tpm)} | {Num(r.OutputTpm)} | {r.OutputTps:F1} | {Num(r.TtftP50)} | {Num(r.TtftP90)} | " +
                          $"{Num(ConcurrencyService.DisplayP95(r))} | {Num(ConcurrencyService.DisplayP99(r))} | " +
                          $"{Num(r.TpotP50)} | {ShowNum(r.TpsP50)} | {Num(r.TpsP95)} | {Num(r.TpsP99)} | " +
                          $"{r.AvgInflight:F2} | {Num(r.DurationP90)} | {r.Throttled} |");
        }
        sb.AppendLine();
        sb.AppendLine("### RPM / TPM 汇总");
        sb.AppendLine("| 模型 | 平均 RPM(成功) | 平均 TPM(计费) | 平均输出 TPM | 峰值 RPM | 峰值 TPM | 峰值输出 TPM | usage 覆盖 |");
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var group in results.GroupBy(r => r.Model))
        {
            var rows = group.ToList();
            var seconds = rows.Sum(x => x.WallMs) / 1000.0;
            var ok = rows.Sum(x => x.Success);
            var usage = rows.Sum(x => x.UsageSamples);
            var input = rows.Sum(x => x.InputTokens);
            var output = rows.Sum(x => x.OutputTokens);
            double? avgTpm = seconds > 0 && usage > 0 ? (input + output) * 60.0 / seconds : null;
            double? avgOutTpm = seconds > 0 && usage > 0 ? output * 60.0 / seconds : null;
            double? peakTpm = usage > 0 ? rows.Max(x => x.PeakTpm) : null;
            double? peakOutTpm = usage > 0 ? rows.Max(x => x.PeakOutputTpm) : null;
            sb.AppendLine($"| {group.Key} | {(seconds > 0 ? (ok * 60.0 / seconds).ToString("F0") : "—")} | {Num(avgTpm)} | " +
                          $"{Num(avgOutTpm)} | {Num(rows.Max(x => x.PeakRpm))} | {Num(peakTpm)} | {Num(peakOutTpm)} | " +
                          $"{(ok > 0 ? usage * 100.0 / ok : 0):F0}% |");
        }
        sb.AppendLine("> RPM = 成功请求 ÷ 总墙钟 × 60；TPM =（输入 + 输出 token）÷ 总墙钟 × 60；峰值取 60 秒滑动窗口，不足 60 秒按实际窗口折算。");
        if (results.Any(r => r.ErrorSummary.Length > 0))
        {
            sb.AppendLine();
            sb.AppendLine("## 失败分布");
            foreach (var r in results.Where(r => r.ErrorSummary.Length > 0))
                sb.AppendLine($"- **{r.Model}**（{r.Mode} {r.Concurrency}）：{r.ErrorSummary}");
        }

        if (stopReason.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine($"> 阶梯提前停止：{stopReason}");
        }
        sb.AppendLine();
        sb.AppendLine("> 说明：报告只呈现实测数据，不设 SLO 或通过/不通过判定；P95 需 ≥20、P99 需 ≥100 个成功样本。");
        return sb.ToString();
    }

    public static string ConcurrencyHtml(string baseUrl, string protocol,
        LoadOptions options, int maxTokens, string profileName, string reasoningLabel,
        DateTime time, IReadOnlyList<LevelResult> results, string stopReason = "")
    {
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var modelCount = results.Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var totalRequests = results.Sum(r => r.Planned);
        var success = results.Sum(r => r.Success);
        var totalInput = results.Sum(r => r.InputTokens);
        var totalTokens = results.Sum(r => r.OutputTokens);
        var usageSamples = results.Sum(r => r.UsageSamples);
        var wall = results.Sum(r => r.WallMs) / 1000.0;
        var avgQps = wall > 0 ? totalRequests / wall : 0;
        var avgRpm = wall > 0 ? totalRequests * 60.0 / wall : 0;
        var avgSuccessRpm = wall > 0 ? success * 60.0 / wall : 0;
        double? avgTpm = wall > 0 && usageSamples > 0 ? (totalInput + totalTokens) * 60.0 / wall : null;
        double? avgOutputTpm = wall > 0 && usageSamples > 0 ? totalTokens * 60.0 / wall : null;
        var windowNote = wall > 0 && wall < 60 ? "本次不足 60 秒，速率为折算值" : "60 秒窗口";

        var primaryCards = string.Concat(
            Card("成功请求", success.ToString(), $"/ {totalRequests}",
                $"{modelCount} 个模型 · {results.Count} 个档位", "primary"),
            Card("综合 QPS", avgQps.ToString("F2"), "req/s", "总请求 ÷ 总墙钟（各档合计）", "primary"),
            Card("综合 RPM", avgRpm.ToString("F0"), "req/min", $"成功 {avgSuccessRpm:F0}；{windowNote}", "primary"),
            Card("综合 TPM", avgTpm?.ToString("F0") ?? "—", "tok/min",
                usageSamples > 0 ? $"输入+输出；输出 {avgOutputTpm:F0}" : "usage 缺失，不可用", "primary"));
        var cards = $"<div class=\"cards cards-primary\">{primaryCards}</div>";

        var tableRows = new List<string[]>();
        foreach (var r in results)
        {
            tableRows.Add(new[]
            {
                $"<td title=\"{Esc(r.Model)}\"><span class=\"model-cell\">{Esc(ShortModel(r.Model))}</span></td>",
                $"<td>{Esc(r.Mode)}</td>",
                $"<td class=\"num\">{r.Concurrency}</td>",
                $"<td class=\"num\">{r.Planned}/{r.Success}</td>",
                $"<td class=\"num\">{r.SuccessRate:F1}%</td>",
                $"<td class=\"num\">{r.Qps:F2}</td>",
                $"<td class=\"num\">{r.SuccessRpm:F0}</td>",
                $"<td class=\"num\">{Num(r.Tpm)}</td>",
                $"<td class=\"num\">{Num(r.OutputTpm)}</td>",
                $"<td class=\"num\">{r.OutputTps:F1}</td>",
                $"<td class=\"num\">{Num(r.TtftP50)}</td>",
                $"<td class=\"num\">{Num(r.TtftP90)}</td>",
                $"<td class=\"num\">{Num(ConcurrencyService.DisplayP95(r))}</td>",
                $"<td class=\"num\">{Num(ConcurrencyService.DisplayP99(r))}</td>",
                $"<td class=\"num\">{Num(r.TpotP50)}</td>",
                $"<td class=\"num\">{ShowNum(r.TpsP50)}</td>",
                $"<td class=\"num\">{Num(r.TpsP95)}</td>",
                $"<td class=\"num\">{Num(r.TpsP99)}</td>",
                $"<td class=\"num\">{r.AvgInflight:F2}</td>",
                $"<td class=\"num\">{Num(r.DurationP90)}</td>",
                $"<td class=\"num\">{r.Throttled}</td>",
            });
        }
        var summaryRows = results.Select(r => new[]
        {
            $"<td title=\"{Esc(r.Model)}\"><span class=\"model-cell\">{Esc(ShortModel(r.Model))}</span></td>",
            $"<td class=\"num\">{r.Concurrency}</td>",
            $"<td class=\"num\">{r.Planned}/{r.Success}</td>",
            $"<td class=\"num\">{Num(ConcurrencyService.DisplayP95(r), " ms")}</td>",
            $"<td>{(r.Throttled > 0 ? $"<span class=\"tag err\">429×{r.Throttled}</span>" : r.SuccessRate < 100 ? $"<span class=\"tag err\">失败 {r.Failed}</span>" : "<span class=\"tag ok\">正常</span>")}</td>",
        });
        var summaryTable = Table(new[] { "模型", "~并发", "~请求/成功", "~TTFT P95", "结果" },
            summaryRows, extraClass: "load-table", sortButtons: false);
        var fullTable = Table(new[]
        {
            "模型", "模式", "并发", "请求/成功", "成功率", "QPS", "RPM（成功）", "TPM（计费）", "输出 TPM",
            "输出 tok/s", "TTFT P50", "TTFT P90", "TTFT P95", "TTFT P99", "TPOT P50", "单请求 tok/s",
            "TPS P95", "TPS P99", "平均在途", "时长 P90", "429",
        }, tableRows, extraClass: "load-table load-full", sortButtons: false);
        var resultTable = summaryTable +
            "<details class=\"fold\"><summary>查看完整指标</summary>" + fullTable + "</details>";

        var errors = results.Where(r => r.ErrorSummary.Length > 0).ToList();
        var errorSection = errors.Count == 0 ? "" : $"""
        <div class="section"><h2>失败分布</h2><ul class="risks">
        {string.Concat(errors.Select(r => $"<li class=\"red\"><b>{Esc(r.Model)}</b>（{Esc(r.Mode)} {r.Concurrency}）：{Esc(r.ErrorSummary)}</li>"))}
        </ul></div>
        """;
        var stopNote = stopReason.Length == 0 ? ""
            : $"<p class=\"note-line\"><b>阶梯提前停止：</b>{Esc(stopReason)}</p>";

        var rateRows = results.GroupBy(r => r.Model).Select(group =>
        {
            var rows = group.ToList();
            var seconds = rows.Sum(x => x.WallMs) / 1000.0;
            var ok = rows.Sum(x => x.Success);
            var usage = rows.Sum(x => x.UsageSamples);
            var input = rows.Sum(x => x.InputTokens);
            var output = rows.Sum(x => x.OutputTokens);
            double? avgTpm = seconds > 0 && usage > 0 ? (input + output) * 60.0 / seconds : null;
            double? avgOutTpm = seconds > 0 && usage > 0 ? output * 60.0 / seconds : null;
            double? peakTpm = usage > 0 ? rows.Max(x => x.PeakTpm) : null;
            double? peakOutTpm = usage > 0 ? rows.Max(x => x.PeakOutputTpm) : null;
            var coverage = ok > 0 ? usage * 100.0 / ok : 0;
            return new[]
            {
                $"<td title=\"{Esc(group.Key)}\"><span class=\"model-cell\">{Esc(ShortModel(group.Key))}</span></td>",
                $"<td class=\"num\">{(seconds > 0 ? (ok * 60.0 / seconds).ToString("F0") : "—")}</td>",
                $"<td class=\"num\">{Num(avgTpm)}</td>",
                $"<td class=\"num\">{Num(avgOutTpm)}</td>",
                $"<td class=\"num\">{Num(rows.Max(x => x.PeakRpm))}</td>",
                $"<td class=\"num\">{Num(peakTpm)}</td>",
                $"<td class=\"num\">{Num(peakOutTpm)}</td>",
                $"<td class=\"num\">{coverage:F0}%</td>",
            };
        }).ToList();
        var rateSection = $"""
        <div class="section"><h2>RPM / TPM</h2>
        <div class="table-scroll" tabindex="0">{Table(new[]
        {
            "模型", "平均 RPM（成功）", "平均 TPM（计费）", "平均输出 TPM",
            "峰值 RPM", "峰值 TPM", "峰值输出 TPM", "usage 覆盖",
        }, rateRows, extraClass: "load-table", sortButtons: false)}</div>
        <p class="note-line">RPM = 成功请求数 ÷ 总墙钟 × 60；TPM（计费）=（输入 + 输出 token）÷ 总墙钟 × 60；
        峰值取 60 秒滑动窗口，本次不足 60 秒时按实际窗口折算。阶梯各档连续执行，峰值取各档最大值；
        usage 覆盖为返回 prompt_tokens 的成功请求占比，过低时 TPM 仅供参考。</p></div>
        """;

        var body = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>大模型 API 并发测试报告</h1>
        <div class="sub"><b>Base URL：{Esc(baseUrl)}</b> · {Esc(LoadModeLabel(options.Mode))} · 成功率 / 聚合吞吐 / 时延分布</div>
        <div class="meta"><span>生成时间 {stamp}</span><span>协议 {Esc(protocol)}</span>
        <span>并发 {options.Concurrency}</span><span>{modelCount} 个模型</span><span>{results.Count} 个档位</span></div></div>
        {cards}
        {errorSection}
        <div class="section"><h2>结果</h2>
        <div class="table-scroll" tabindex="0">{resultTable}</div>
        <p class="note-line">表格较宽时可在表格内左右滚动，模型列会固定在最左侧；P95 需 ≥20、P99 需 ≥100 个成功样本。</p></div>
        <details class="fold"><summary>测试配置与口径</summary>
        <div class="section"><h2>测试配置</h2><table>
        {LoadConfigHtml(options, maxTokens, profileName, reasoningLabel)}
        </table>
        {stopNote}
        <p class="note-line">各档串行执行，全部结束后统计。QPS = 总请求数 ÷ 总墙钟（各档墙钟之和），含最后一个慢请求的尾流；
        TTFT 为第一个非空输出 token（思考流式返回时含思考），不是第一条可见正文。</p></div>
        {rateSection}
        </details>
        """;
        return Page("大模型 API 并发测试报告", body, stamp);
    }

    public static string AuthenticityHtml(AuthenticityReport report)
    {
        var stamp = report.At.ToString("yyyy-MM-dd HH:mm:ss");
        var rows = report.Checks.Select(c => new[]
        {
            $"<b>{Esc(c.Name)}</b>",
            $"<span class=\"tag {(c.Status == AuthCheckStatus.Pass ? "ok" : c.Status == AuthCheckStatus.Fail ? "err" : "")}\">" +
            $"{Esc(c.StatusText)}</span>",
            Esc(c.Summary),
            $"<span class=\"muted\">{Esc(c.Detail).Replace("\n", "<br>")}</span>",
        });
        var body = new StringBuilder();
        body.Append($"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>模型掺水检测报告</h1>
        <div class="sub"><b>被测：{Esc(report.Model)}</b> @ {Esc(report.BaseUrl)} · 协议 {Esc(report.Protocol)} · 用时 {report.ElapsedMs / 1000.0:F1}s</div>
        <div class="meta"><span>生成时间 {stamp}</span><span>返回模型 {Esc(report.ReturnedModel.Length > 0 ? report.ReturnedModel : "未返回")}</span></div></div>
        """);
        var passCount = report.Checks.Count(c => c.Status == AuthCheckStatus.Pass);
        var failCount = report.Checks.Count(c => c.Status == AuthCheckStatus.Fail);
        var warnCount = report.Checks.Count - passCount - failCount;
        body.Append($"<div class=\"cards cards-3\">{Card("通过项", passCount.ToString(), "项", "官方行为匹配")}{Card("失败项", failCount.ToString(), "项", "疑似转换/不兼容")}{Card("警告项", warnCount.ToString(), "项", "需人工判断")}</div>");
        body.Append("<div class=\"section\"><h2>检测结果</h2>")
            .Append(Table(new[] { "检查项", "结论", "说明", "证据" }, rows))
            .Append("</div>");

        body.Append("""
        <details class="fold"><summary>方法与边界</summary><div class="section"><h2>方法与边界</h2>
        <ul>
        <li><b>响应格式</b>：官方 Messages 接口应返回 type=message、id 以 msg_ 开头，usage 含 input_tokens / output_tokens；这一项只能筛掉最粗糙的转换。</li>
        <li><b>提示缓存</b>：约 2 万 token 的系统提示带 cache_control，连发两次；第一次应产生 cache_creation_input_tokens，第二次应读回相近的 cache_read_input_tokens。</li>
        <li><b>思考签名</b>：把带签名的思考块与工具调用原样回传应通过；修改签名一个字符应被 400 拒绝。篡改仍通过说明上游没有校验 Anthropic 签名。</li>
        </ul>
        <p class="muted">这三项能证明上游是否按 Anthropic 官方行为工作，<b>不能证明答你的是你选的具体档位</b>。档位需结合返回的 model 字段、账单与复杂任务表现判断。检测只是一次抽样，建议隔一段时间复测。</p>
        </div></details>
        """);

        var raw = report.Checks.Where(c => c.Raw.Length > 0)
            .Select(c => $"<h3>{Esc(c.Name)}</h3><pre>{Esc(TruncateForReport(c.Raw, 6000))}</pre>");
        body.Append("<details class=\"fold\"><summary>原始响应</summary><div class=\"section\">").Append(string.Concat(raw)).Append("</div></details>");
        return Page($"模型掺水检测报告 · {report.Model} · {stamp}", body.ToString(), stamp);
    }

    private static string TruncateForReport(string text, int max)
        => text.Length <= max ? text : text[..max] + "…";

    public static string GenCompareHtml(string baseUrl, IReadOnlyList<GenResult> results, DateTime time)
    {
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var host = Uri.TryCreate(ApiClient.NormalizeBase(baseUrl), UriKind.Absolute, out var uri) ? uri.Host : baseUrl;
        var ok = results.Where(r => r.Ok).ToList();
        var bad = results.Where(r => !r.Ok).ToList();
        var models = results.Select(r => r.Model).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var prompts = results.Select(r => r.Prompt).Where(p => !string.IsNullOrWhiteSpace(p)).Distinct().ToList();
        var avgSeconds = ok.Where(r => r.ElapsedMs > 0).Select(r => r.ElapsedMs / 1000).DefaultIfEmpty(0).Average();
        long embeddedBytes = 0;
        var embeddedCount = 0;

        var hero = $"""
        <div class="hero">{ReportBrand.HeroHtml}<h1>多模态生成对比报告</h1>
        <div class="sub">{Esc(host)} · 文生图 / 文生视频 · 同一提示词下的模型产出横向对比 · 图片与视频已内嵌</div>
        <div class="meta"><span>生成时间 {stamp}</span><span>Base URL {Esc(baseUrl)}</span>
        <span>{models.Count} 个模型</span><span>{ok.Count} 次成功 / {bad.Count} 次失败</span></div></div>
        """;

        var overviewRows = new List<string[]>();
        var gallery = new StringBuilder();

        foreach (var r in results)
        {
            var kind = r.Kind == "video" ? "文生视频" : "文生图";
            var param = r.Kind == "video"
                ? $"{r.Size} · {r.Seconds?.ToString() ?? "?"} s"
                : $"{r.Size} · {r.Files.Count} 张";
            var media = new StringBuilder();
            var shotBytes = 0L;
            foreach (var file in r.Files)
            {
                var (tag, size) = EmbedMedia(file);
                if (tag is null) continue;
                media.Append(tag);
                shotBytes += size;
                embeddedCount++;
            }
            foreach (var url in r.Urls)
            {
                if (media.Length == 0)
                    media.Append($"<div class=\"none\">未能下载产出，原始链接：<br><a href=\"{Esc(url)}\" target=\"_blank\" rel=\"noreferrer\">{Esc(url)}</a></div>");
            }
            if (media.Length == 0)
                media.Append($"<div class=\"none\">{(r.Ok ? "无产出文件" : "失败：" + Esc(r.Error))}</div>");
            embeddedBytes += shotBytes;

            overviewRows.Add(new[]
            {
                $"<td><code>{Esc(r.Model)}</code></td>",
                $"<td><span class=\"pill\">{kind}</span></td>",
                $"<td class=\"num\">{Esc(param)}</td>",
                $"<td class=\"num\">{r.ElapsedMs / 1000:F1} s</td>",
                $"<td>{r.At:HH:mm:ss}</td>",
                $"<td>{(r.Ok ? "<span class=\"tag ok\">成功</span>" : $"<span class=\"tag err\">失败</span>")}</td>",
            });

            gallery.Append($"""
            <div class="shot">
              <div class="shot-head"><div class="shot-model">{Esc(r.Model)}</div>
                {(r.Ok ? "<span class=\"tag ok\">成功</span>" : "<span class=\"tag err\">失败</span>")}</div>
              <div class="shot-media">{media}</div>
              <div class="shot-meta"><span>{kind}</span><span>{Esc(param)}</span><span>耗时 {r.ElapsedMs / 1000:F1} s</span><span>{r.At:yyyy-MM-dd HH:mm:ss}</span></div>
              <details><summary>查看提示词</summary><pre class="prompt">{Esc(r.Prompt)}</pre></details>
            </div>
            """);
        }

        var cards = string.Concat(
            Card("生成记录", results.Count.ToString(), "次", $"成功 {ok.Count} · 失败 {bad.Count}"),
            Card("覆盖模型", models.Count.ToString(), "个", models.Count > 0 ? string.Join("、", models.Take(2)) : "—"),
            Card("提示词", prompts.Count.ToString(), "条", "用于横向对比"),
            Card("平均耗时", avgSeconds.ToString("F1"), "s", "含排队与下载"),
            Card("内嵌媒体", (embeddedBytes / 1024.0 / 1024.0).ToString("F1"), "MB", $"{embeddedCount} 个文件 · base64"),
            Card("文生图 / 视频", $"{ok.Count(r => r.Kind != "video")} / {ok.Count(r => r.Kind == "video")}", "条", "按成功记录统计"));

        var configRows = new List<string[]>
        {
            new[] { "<b>Base URL</b>", $"<code>{Esc(baseUrl)}</code>" },
            new[] { "<b>记录范围</b>", "本次会话内「多模态模型测试」页的全部生成结果" },
            new[] { "<b>对比方式</b>", "同一提示词下不同模型 / 不同参数的实际产出，直接查看画面与镜头感受" },
            new[] { "<b>媒体内嵌</b>", "图片与视频以 base64 内嵌，报告为单文件，可离线转发" },
        };
        var configSection = $"<div class=\"section\"><h2>附录：报告说明</h2>{Table(Array.Empty<string>(), configRows, false)}</div>";

        var overviewSection = new StringBuilder("<div class=\"section\"><h2>一、生成记录总览</h2>");
        overviewSection.Append(Table(new[] { "模型", "类型", "参数", "耗时", "时间", "结果" }, overviewRows));
        if (bad.Count > 0)
        {
            overviewSection.Append("<h3>失败详情</h3>")
                .Append(Table(new[] { "模型", "类型", "状态码", "错误" }, bad.Select(r => new[]
                {
                    $"<code>{Esc(r.Model)}</code>", r.Kind == "video" ? "文生视频" : "文生图",
                    r.StatusCode?.ToString() ?? "—", Esc(ApiClient.Truncate(r.Error ?? "失败", 220)),
                })));
        }
        overviewSection.Append("</div>");

        var gallerySection = $"<div class=\"section\"><h2>二、产出对比</h2><div class=\"media-grid\">{gallery}</div></div>";

        var promptSection = new StringBuilder("<div class=\"section\"><h2>附录：提示词</h2>");
        if (prompts.Count == 0)
            promptSection.Append("<p>未记录提示词。</p>");
        foreach (var p in prompts)
            promptSection.Append($"<pre class=\"prompt\">{Esc(p)}</pre>");
        promptSection.Append("</div>");

        var method = """
        <div class="section"><h2>附录：口径说明</h2><ul class="findings">
        <li><b>产出比较</b>：画面构图、主体一致性、光影与风格、视频运镜与时长感知，建议逐条打开对比。</li>
        <li><b>耗时</b>：从提交请求到文件保存完成，视频包含排队与轮询时间。</li>
        <li><b>媒体格式</b>：按文件头识别 png/jpg/webp/gif 与 mp4/webm，统一 base64 内嵌。</li>
        <li><b>失败记录</b>：失败仅记录网关返回的错误，不参与画面评价。</li>
        </ul></div>
        """;

        var body = hero + $"<div class=\"cards cards-3\">{cards}</div>" + overviewSection +
                   "<details class=\"fold\"><summary>产出对比（图片 / 视频）</summary>" + gallerySection + "</details>" +
                   "<details class=\"fold\"><summary>报告说明、提示词与口径</summary>" + configSection + promptSection + method + "</details>";
        return Page($"多模态生成对比报告 · {host} · {stamp}", body, stamp);
    }

    /// <summary>把产出文件转成内嵌 base64 的 HTML 标签，返回标签与原始字节数。</summary>
    private static (string? Tag, long Bytes) EmbedMedia(string path)
    {
        try
        {
            if (!File.Exists(path)) return (null, 0);
            var bytes = File.ReadAllBytes(path);
            var mime = MediaMime(path, bytes);
            var data = Convert.ToBase64String(bytes);
            var tag = mime.StartsWith("video/", StringComparison.Ordinal)
                ? $"<video controls preload=\"metadata\" src=\"data:{mime};base64,{data}\"></video>"
                : $"<img alt=\"生成结果\" src=\"data:{mime};base64,{data}\">";
            return (tag, bytes.LongLength);
        }
        catch
        {
            return (null, 0);
        }
    }

    private static string MediaMime(string path, byte[] bytes)
    {
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50) return "image/png";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) return "image/jpeg";
        if (bytes.Length >= 4 && bytes[0] == (byte)'G' && bytes[1] == (byte)'I') return "image/gif";
        if (bytes.Length >= 12 && bytes[8] == (byte)'W' && bytes[9] == (byte)'E') return "image/webp";
        if (bytes.Length >= 12 && Encoding.ASCII.GetString(bytes, 4, 4) == "ftyp") return "video/mp4";
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".mov" => "video/quicktime",
            _ => "application/octet-stream",
        };
    }
}
