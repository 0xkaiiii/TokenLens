using System.IO;
using System.Net;
using System.Text;

namespace MultimodalTool.Core;

public static partial class Reports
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
    .muted{color:var(--muted);font-size:12px}
    ul.notes{margin:10px 0 0;padding-left:20px}
    ul.notes li{margin:6px 0;line-height:1.7}
    .gen-group{margin:0 0 26px}
    .gen-group:last-child{margin-bottom:0}
    .gen-group-head{display:flex;flex-wrap:wrap;align-items:center;gap:8px;padding:10px 12px;margin-bottom:12px;
      border:1px solid var(--line);border-radius:10px;background:#fafbfe}
    .gen-group-head .muted{line-height:1.5}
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

    /// <summary>错误类型显示名：源分类值保持内部键，仅在英文报告中映射显示。</summary>
    private static string ErrorKindText(string kind) => ApiClient.ErrorKindDisplay(kind);

    /// <summary>缓存判定显示名：源判定值保持内部键，仅在英文报告中映射显示。</summary>
    private static string CacheVerdictText(string verdict) => !Loc.IsEnglish ? verdict : verdict switch
    {
        "无数据（未返回 usage）" => "No data (usage not returned)",
        "无数据（未返回 cached_tokens）" => "No data (cached_tokens not returned)",
        "对照组正常（≈0）" => "Control normal (≈0)",
        "异常：冷前缀也命中" => "Abnormal: cold prefix also hit",
        "无理论值" => "No theoretical value",
        "未达标（低于理论 2 个百分点）" => "Below target (2 pp below theoretical)",
        "达标" => "Meets target",
        _ => verdict,
    };

    /// <summary>HTTP 分布键的显示名（内部键保持不变）。</summary>
    private static string HttpKeyText(string key) => !Loc.IsEnglish ? key : key == "网络/协议错误" ? "Network/Protocol Error" : key;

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

    private static bool IsNumericCell(string cell)
    {
        var s = cell.TrimStart();
        if (!s.StartsWith("<td", StringComparison.OrdinalIgnoreCase)) return false;
        var end = s.IndexOf('>');
        var openTag = end >= 0 ? s[..end] : s;
        return openTag.Contains("class=\"num\"", StringComparison.Ordinal) ||
               openTag.Contains("class=\"num ", StringComparison.Ordinal);
    }

    private static string Table(string[] headers, IEnumerable<string[]> rows, bool head = true,
        string extraClass = "", bool sortButtons = true, IEnumerable<int>? numericColumns = null)
    {
        var rowList = rows.ToList();
        var numeric = new HashSet<int>(numericColumns ?? Enumerable.Empty<int>());
        var columnCount = Math.Max(headers.Length, rowList.Count == 0 ? 0 : rowList.Max(r => r.Length));
        for (var c = 0; c < columnCount; c++)
        {
            if (c < headers.Length && headers[c].StartsWith("~", StringComparison.Ordinal))
                numeric.Add(c);
            else if (rowList.Count > 0 && rowList.All(r => c < r.Length && IsNumericCell(r[c])))
                numeric.Add(c);
        }

        var cls = head ? "sortable" + (extraClass.Length > 0 ? " " + extraClass : "") : "";
        var sb = new StringBuilder("<div class=\"table-scroll\" tabindex=\"0\">");
        sb.Append(head ? $"<table class=\"{cls}\">" : "<table>");
        if (head)
            sb.Append("<thead><tr>").AppendJoin("", headers.Select((h, index) =>
                {
                    var isNum = h.StartsWith("~", StringComparison.Ordinal);
                    var head = InfoHeader(isNum ? h[1..] : h);
                    var thClass = numeric.Contains(index) ? "sortable-head num" : "sortable-head";
                    return sortButtons
                        ? $"<th class=\"{thClass}\">{head}<button type=\"button\" class=\"sortbtn\" title=\"{Esc(Loc.T("升序 / 降序排序", "Sort ascending / descending"))}\">↕</button></th>"
                        : $"<th class=\"{thClass}\" title=\"{Esc(Loc.T("点击排序", "Click to sort"))}\">{head}</th>";
                }))
                .Append("</tr></thead>");
        sb.Append("<tbody>");
        foreach (var row in rowList)
            sb.Append("<tr>").AppendJoin("", row.Select((c, index) =>
                c.TrimStart().StartsWith("<td", StringComparison.OrdinalIgnoreCase)
                    ? c
                    : numeric.Contains(index) ? $"<td class=\"num\">{c}</td>" : $"<td>{c}</td>")).Append("</tr>");
        sb.Append("</tbody></table></div>");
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
        if (slo.ItlMaxP99 is double i99)
            parts.Add(Loc.F("包间延迟 P99 ≤ {0:0.##} ms", "Inter-Chunk Latency P99 ≤ {0:0.##} ms", i99));
        parts.Add(Loc.F("解码 ≥ {0:0.##} tok/s", "Decode ≥ {0:0.##} tok/s", slo.OutputTps));
        parts.Add(Loc.F("错误率 ≤ {0:0.##}%", "Error Rate ≤ {0:0.##}%", slo.ErrorRate));
        return string.Join(Loc.T("，", ", "), parts);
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

    private static string BrandHeroHtml() => ReportBrand.HeroHtml;

    private static string BrandFooterLine => ReportBrand.FooterLine;

    private static string Page(string title, string body, string stamp)
    {
        var lang = Loc.T("zh-CN", "en");
        var footer = Loc.T(
            $"由 {ReportBrand.FooterLine}（v{ReportBrand.Version}）于 {Esc(stamp)} 生成<br>结果为实测快照，网络与模型服务波动会影响复测结果。",
            $"Generated by {BrandFooterLine} (v{ReportBrand.Version}) on {Esc(stamp)}<br>Results are a measured snapshot; network and model service fluctuations may affect re-test results.");
        return $"""
        <!DOCTYPE html><html lang="{lang}"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Esc(title)}</title><style>{ReportStyles.Compose(Css)}</style></head>
        <body><div class="page">{body}
        <div class="footer">{footer}</div>
        </div>{SortScript}{RefineScript}</body></html>
        """;
    }

    public static string BenchmarkMarkdown(string baseUrl, string protocol, int concurrency, int repeat,
        int maxTokens, bool agentMode, IReadOnlyList<StreamResult> results, DateTime time,
        string profileName = "", string profileDetail = "", string reasoningLabel = "",
        LatencyResult? latency = null)
    {
        var ok = results.Where(r => r.Ok).OrderBy(r => r.Ttft ?? double.MaxValue).ToList();
        var bad = results.Where(r => !r.Ok).ToList();
        var total = results.Count;
        var successRate = total > 0 ? ok.Count * 100.0 / total : 0;
        var fastest = ok.Where(r => r.Ttft.HasValue).OrderBy(r => r.Ttft).FirstOrDefault();
        var highestTps = ok.Where(r => r.Tps.HasValue).OrderByDescending(r => r.Tps).FirstOrDefault();
        var noModel = Loc.T("无可用模型", "No available model");
        var profile = BenchmarkService.Profiles.FirstOrDefault(p => p.Name == profileName || p.Key == profileName);
        var prompt = profile?.Task ?? "";
        var systemText = profile?.System ?? "";

        var sb = new StringBuilder();
        sb.AppendLine(Loc.F("# 大模型 API 基础性能测试报告 —— {0}", "# LLM API Basic Performance Test Report — {0}", baseUrl)).AppendLine();
        sb.AppendLine(Loc.T("- 生成时间：", "- Generated: ") + $"{time:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine(Loc.F("- Base URL：`{0}`", "- Base URL: `{0}`", baseUrl));
        sb.AppendLine(Loc.F("- 协议：{0}", "- Protocol: {0}", protocol));
        sb.AppendLine(Loc.F("- 并发：{0}，每模型 {1} 次{2}，最大输出 {3}",
            "- Concurrency: {0}, {1} runs per model{2}, max output {3}",
            concurrency, repeat, Loc.T("（取中位数）", " (median)"), maxTokens));
        if (profileName.Length > 0)
            sb.AppendLine(Loc.F("- 测试负载：**{0}**（{1}；输入按目标规模用中性背景材料填充，各模型口径一致）",
                "- Test Load: **{0}** ({1}; input padded to the target size with neutral background material, consistent across models)",
                profileName, profileDetail));
        sb.AppendLine(Loc.T("- 模式：", "- Mode: ") + (agentMode
            ? Loc.T("模拟 Agent（系统提示 + 多约束任务）", "Simulated Agent (system prompt + multi-constraint task)")
            : Loc.T("普通单轮复合任务", "Standard single-turn composite task")));
        if (reasoningLabel.Length > 0) sb.AppendLine(Loc.T("- 推理口径：", "- Reasoning Policy: ") + reasoningLabel);
        sb.AppendLine(Loc.T("- 推理模型规则：自动把推理模型的最大输出提升到 ≥1024，避免思考占满预算",
            "- Reasoning Model Rule: automatically raise the max output of reasoning models to ≥1024 so reasoning does not exhaust the budget")).AppendLine();

        sb.AppendLine(Loc.T("## 关键结论", "## Key Findings")).AppendLine();
        sb.AppendLine(Loc.T("| 指标 | 结果 | 说明 |", "| Metric | Result | Note |"));
        sb.AppendLine("| --- | ---: | --- |");
        sb.AppendLine($"| {Loc.T("测试模型", "Models Tested")} | {total} | {Loc.F("成功 {0} · 失败 {1}", "Success {0} · Failed {1}", ok.Count, bad.Count)} |");
        sb.AppendLine($"| {Loc.T("成功率", "Success Rate")} | {successRate:F0}% | {Loc.F("{0}/{1} 可用", "{0}/{1} available", ok.Count, total)} |");
        sb.AppendLine($"| {Loc.T("最快首 Token", "Fastest TTFT")} | {(fastest?.Ttft is double ft ? Math.Round(ft) + " ms" : "—")} | {fastest?.Model ?? noModel} |");
        sb.AppendLine($"| {Loc.T("最高生成速率", "Highest Generation Speed")} | {(highestTps?.Tps is double ht ? ht.ToString("F1") + " tok/s" : "—")} | {highestTps?.Model ?? noModel} |").AppendLine();

        sb.AppendLine(Loc.T("## 一、结论与建议", "## I. Conclusion & Recommendations")).AppendLine();
        sb.AppendLine(Loc.T("- **交互体验**：实时对话、流式展示优先看首 Token（TTFT）与首字体验，不被单一吞吐数字替代。",
            "- **Interactive experience**: For real-time chat and streaming, prioritize TTFT and time to first visible token rather than a single throughput figure."));
        sb.AppendLine(Loc.T("- **长输出任务**：关注生成速率与 TPOT，避免只看首 Token 做选型。",
            "- **Long-output tasks**: Watch generation speed and TPOT; do not choose a model based on TTFT alone."));
        sb.AppendLine(repeat > 1
            ? Loc.T("- **对比前提**：跨模型比较必须对齐输入规模、输出上限、推理模式与思考强度；本次已按每模型多轮取中位数降低波动。",
                "- **Comparison basis**: Align input size, output cap, reasoning mode, and effort across models; this run uses the median of multiple rounds per model to reduce variance.")
            : Loc.T("- **对比前提**：跨模型比较必须对齐输入规模、输出上限、推理模式与思考强度；本次每模型仅 1 次，结果属于单次采样，建议至少重复 3 次。",
                "- **Comparison basis**: Align input size, output cap, reasoning mode, and effort across models; this run has 1 sample per model, so results are single-run snapshots—at least 3 runs are recommended."));
        sb.AppendLine(bad.Count > 0
            ? Loc.T("- **评价口径**：不合成综合总分，按业务目标在首 Token、生成速率与 TPOT 之间取舍；本次存在失败模型，详见下方失败模型表。",
                "- **Evaluation basis**: No composite score is synthesized; trade off TTFT, generation speed, and TPOT against business goals. Some models failed; see the failed-model table below.")
            : Loc.T("- **评价口径**：不合成综合总分，按业务目标在首 Token、生成速率与 TPOT 之间取舍。",
                "- **Evaluation basis**: No composite score is synthesized; trade off TTFT, generation speed, and TPOT against business goals.")).AppendLine();

        sb.AppendLine(Loc.T("## 二、模型结果对比", "## II. Model Results Comparison")).AppendLine();
        sb.AppendLine(Loc.T("> 默认按首 Token 从低到高排列；不同模型档位与推理模式不同，需结合业务目标解读。",
            "> Sorted by TTFT ascending by default; models may differ in tier and reasoning mode, so interpret with business goals."));
        sb.AppendLine();
        sb.AppendLine(Loc.T("| 模型 | 首 Token(ms) | 生成速率(tok/s) | TPOT(ms) | Tokens |", "| Model | TTFT (ms) | Generation Speed (tok/s) | TPOT (ms) | Tokens |"));
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: |");
        foreach (var r in ok)
            sb.AppendLine($"| {r.Model} | {Num(r.Ttft)} | {(r.Tps is null ? "—" : Math.Round(r.Tps.Value, 1))} | {(r.Tpot is null ? "—" : Math.Round(r.Tpot.Value, 1))} | {r.Tokens?.ToString() ?? "—"} |");
        if (bad.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine(Loc.T("### 失败模型", "### Failed Models")).AppendLine();
            sb.AppendLine(Loc.T("| 模型 | 状态码 | 错误类型 | 详情 |", "| Model | Status | Error Type | Details |"));
            sb.AppendLine("| --- | ---: | --- | --- |");
            foreach (var r in bad)
                sb.AppendLine($"| {r.Model} | {r.StatusCode?.ToString() ?? "—"} | {ErrorKindText(ApiClient.ClassifyError(r.Error))} | {ApiClient.Truncate(r.Error ?? "", 160).Replace("|", "\\|")} |");
        }
        sb.AppendLine();

        sb.AppendLine(Loc.T("## 附录 A：测试配置与网络质量", "## Appendix A: Test Configuration & Network Quality")).AppendLine();
        sb.AppendLine(Loc.T("### 测试配置", "### Test Configuration")).AppendLine();
        sb.AppendLine(Loc.T("| 项目 | 内容 |", "| Item | Value |"));
        sb.AppendLine("| --- | --- |");
        sb.AppendLine($"| Base URL | `{baseUrl}` |");
        sb.AppendLine($"| {Loc.T("协议模式", "Protocol Mode")} | {protocol} |");
        sb.AppendLine($"| {Loc.T("测试负载", "Test Load")} | {(profileName.Length > 0 ? $"{profileName}（{profileDetail}）" : Loc.T("自定义", "Custom"))} |");
        sb.AppendLine($"| {Loc.T("测试模式", "Test Mode")} | {(agentMode ? Loc.T("模拟 Agent", "Simulated Agent") : Loc.T("普通单轮复合任务", "Standard single-turn composite task"))} |");
        sb.AppendLine($"| {Loc.T("推理口径", "Reasoning Policy")} | {(reasoningLabel.Length > 0 ? reasoningLabel : Loc.T("按模型默认", "Model default"))} |");
        sb.AppendLine($"| {Loc.T("最大输出 / 并发 / 每模型重复", "Max Output / Concurrency / Runs per Model")} | {maxTokens} tokens / {concurrency} / {repeat} |");
        sb.AppendLine($"| {Loc.T("测试模型数", "Models Tested")} | {Loc.F("{0}（成功 {1} / 失败 {2}）", "{0} (success {1} / failed {2})", total, ok.Count, bad.Count)} |").AppendLine();

        sb.AppendLine(Loc.T("### 网络质量探测", "### Network Quality Probe")).AppendLine();
        sb.AppendLine(Loc.T("> 网络质量反映本机到网关的网络环境，仅作环境诊断，不计入模型性能指标，也不参与模型间对比。",
            "> Network quality reflects the network environment from this machine to the gateway; it is an environment diagnostic only and is not a model performance KPI or part of model comparison."));
        sb.AppendLine();
        if (latency is { Success: true })
        {
            sb.AppendLine(Loc.T("| 指标 | 数值 |", "| Metric | Value |"));
            sb.AppendLine("| --- | ---: |");
            sb.AppendLine($"| {Loc.T("平均延迟 Avg RTT", "Average Latency Avg RTT")} | {Math.Round(latency.Avg)} ms |");
            sb.AppendLine($"| {Loc.T("最小 / 最大", "Min / Max")} | {Math.Round(latency.Min)} / {Math.Round(latency.Max)} ms |");
            sb.AppendLine($"| {Loc.T("抖动 σ", "Jitter σ")} | {Math.Round(latency.Jitter)} ms |");
            sb.AppendLine($"| {Loc.T("抖动系数 CV", "Jitter Coefficient CV")} | {(latency.Jitter / Math.Max(1, latency.Avg) * 100):F1}% |");
        }
        else if (latency is not null)
        {
            sb.AppendLine(Loc.T("网络探测失败或未执行。", "Network probe failed or was not performed."));
        }
        else
        {
            sb.AppendLine(Loc.T("本次 Markdown 导出未附带网络探测采样；网络探测仅作环境诊断，详见 HTML 报告或原始数据。",
                "This Markdown export does not include network probe samples; network probing is an environment diagnostic only—see the HTML report or raw data."));
        }
        sb.AppendLine();

        sb.AppendLine(Loc.T("## 附录 B：测试方法与口径", "## Appendix B: Test Methodology & Definitions")).AppendLine();
        sb.AppendLine(Loc.T("- **请求方式**：流式 SSE，逐 token 记录时间戳；每个模型重复执行并取中位数，降低单次波动影响。重复次数为 1 时没有中位数，结果等同于单次采样，建议至少 3 次。",
            "- **Request Method**: Streaming SSE with per-token timestamps; each model is run repeatedly and the median is used to reduce single-run variance. With 1 run there is no median and the result equals a single sample; at least 3 runs are recommended."));
        sb.AppendLine(Loc.T("- **负载口径**：使用固定输入规模与输出上限的负载模板，任务要求结构化输出（分点 + 结尾 JSON），避免“话多话少”造成速率失真。",
            "- **Load Basis**: A load template with fixed input size and output cap; the task requires structured output (bullet points + trailing JSON) to avoid speed distortion from varying verbosity."));
        sb.AppendLine(Loc.T("- **TTFT**：从发出 HTTP 请求到收到第一条非空流式增量（content 或 reasoning_content）的时间，包含 DNS/建连/TLS、服务端排队、prefill 与思考；推理模型的思考 token 计入 TTFT。首字（TTFA）另算，是第一条非思考正文的时间。若网关隐藏思考内容（如 OpenAI 推理系列），TTFT 实际等于首字。",
            "- **TTFT**: Time from sending the HTTP request to receiving the first non-empty streaming delta (content or reasoning_content), including DNS/connection/TLS, server queueing, prefill, and reasoning; reasoning tokens count toward TTFT for reasoning models. First visible token (TTFA) is measured separately as the time of the first non-reasoning content. If the gateway hides reasoning content (e.g., OpenAI reasoning series), TTFT effectively equals TTFA."));
        sb.AppendLine(Loc.T("- **生成速率**：有效输出 token 数 ÷ 端到端耗时；优先使用接口返回的 usage 统计。TPOT 为首 token 之后的平均每 token 间隔，反映纯解码速度。",
            "- **Generation Speed**: Effective output tokens ÷ end-to-end latency; API-returned usage statistics are preferred. TPOT is the average inter-token interval after the first token, reflecting pure decode speed."));
        sb.AppendLine(Loc.T("- **推理模型规则**：模型名先验识别 + 实测只返回思考时自动加倍预算重跑，确保拿到正文；仍无正文的请求在状态列标注「仅思考」。",
            "- **Reasoning Model Rules**: Prior identification by model name + automatic retry with doubled budget when only reasoning is returned, ensuring content is obtained; requests still lacking content are marked \"Reasoning Only\" in the status column."));
        sb.AppendLine(Loc.T("- **网络质量**：对 /v1/models 连续探测 10 次，统计平均、最小、最大与抖动；仅作环境诊断，不计入模型性能指标。",
            "- **Network Quality**: Probes /v1/models 10 times consecutively and reports average, min, max, and jitter; for environment diagnostics only and not a model performance KPI."));
        sb.AppendLine(Loc.T("- **评价口径**：不合成综合总分；首 Token、生成速率、TPOT 等原始指标独立展示，跨模型比较需结合业务目标与 SLO。",
            "- **Evaluation Basis**: No composite score is synthesized; raw metrics such as TTFT, generation speed, and TPOT are shown independently; cross-model comparison should consider business goals and SLOs.")).AppendLine();

        sb.AppendLine(Loc.T("## 附录 C：测试提示词", "## Appendix C: Test Prompts")).AppendLine();
        if (!string.IsNullOrWhiteSpace(systemText))
            sb.AppendLine($"### {Loc.T("系统上下文", "System Context")}").AppendLine().AppendLine("```text").AppendLine(systemText).AppendLine("```").AppendLine();
        sb.AppendLine($"### {Loc.T("用户任务", "User Task")}").AppendLine().AppendLine("```text").AppendLine(prompt).AppendLine("```").AppendLine();
        sb.AppendLine(Loc.T("> 实际发送时会在任务前拼接中性背景材料，把输入填充到负载指定的 token 规模；此处仅展示任务指令原文。",
            "> At actual send time, neutral background material is prepended to the task to pad the input to the token size specified by the load; only the raw task instruction is shown here.")).AppendLine();

        sb.AppendLine(Loc.T("## 附录 D：输出预览", "## Appendix D: Output Preview")).AppendLine();
        foreach (var r in ok.Take(8))
        {
            sb.AppendLine($"### {r.Model}").AppendLine();
            if (r.ContentChars == 0 && r.ReasoningChars > 0)
            {
                var finish = r.FinishReason is { Length: > 0 } fr ? Loc.F("，finish={0}", ", finish={0}", fr) : "";
                var budget = r.MaxTokens is int mt ? Loc.F("，输出预算 {0} tokens", ", output budget {0} tokens", mt) : "";
                sb.AppendLine(Loc.F("本次仅返回思考内容（思考 {0} 字{1}{2}），未产出正文，因此正文预览为空；可提高最大输出后重测。",
                    "This run returned only reasoning content ({0} chars of reasoning{1}{2}) with no visible content, so the preview is empty; increase the max output and re-test.",
                    r.ReasoningChars, finish, budget));
            }
            else
            {
                var text = r.Output.Length > 600 ? r.Output[..600] + "…" : r.Output;
                sb.AppendLine("```text").AppendLine(text).AppendLine("```");
            }
            sb.AppendLine();
        }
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
        var fastest = ok.Where(r => r.Ttft.HasValue).OrderBy(r => r.Ttft).FirstOrDefault();
        var highestTps = ok.Where(r => r.Tps.HasValue).OrderByDescending(r => r.Tps).FirstOrDefault();
        var noModel = Loc.T("无可用模型", "No available model");
        var stamp = time.ToString("yyyy-MM-dd HH:mm:ss");
        var host = Uri.TryCreate(ApiClient.NormalizeBase(baseUrl), UriKind.Absolute, out var uri) ? uri.Host : baseUrl;

        var heroScenario = profileName.Length > 0
            ? profileName
            : Loc.T(agentMode ? "模拟 Agent 场景" : "普通单轮复合任务",
                agentMode ? "Simulated Agent scenario" : "Standard single-turn composite task");
        var hero = $"""
        <div class="hero">{BrandHeroHtml()}<h1>{Loc.T("大模型 API 基础性能测试报告", "LLM API Basic Performance Test Report")}</h1>
        <div class="sub"><b>{Loc.T("Base URL：", "Base URL: ")}{Esc(baseUrl)}</b> · {Esc(host)} · {Loc.T("并发实测", "Live concurrency test")} · {Esc(heroScenario)} · {Loc.T("首 Token 与生成速率", "TTFT and generation speed")}</div>
        <div class="meta"><span>{Loc.T("生成时间 ", "Generated ")}{stamp}</span><span>{Loc.T("协议 ", "Protocol ")}{Esc(protocol)}</span>
        <span>{Loc.T("并发 ", "Concurrency ")}{concurrency}</span><span>{repeat} {Loc.T("轮/模型", "rounds/model")}{(repeat > 1 ? Loc.T(" · 取中位数", " · median") : Loc.T(" · 单次", " · single"))}</span><span>{total} {Loc.T("个模型", "models")}</span></div></div>
        """;
        var primaryCards = string.Concat(
            Card(Loc.T("测试模型", "Models Tested"), total.ToString(), Loc.T("个", ""),
                Loc.F("成功 {0} · 失败 {1}", "Success {0} · Failed {1}", ok.Count, bad.Count), "primary"),
            Card(Loc.T("成功率", "Success Rate"), $"{successRate:F0}", "%",
                Loc.F("{0}/{1} 可用", "{0}/{1} available", ok.Count, total), "primary"),
            Card(Loc.T("最快首 Token", "Fastest TTFT"), fastest?.Ttft is double ft ? Math.Round(ft).ToString() : "—", "ms",
                fastest?.Model ?? noModel, "primary"),
            Card(Loc.T("最高生成速率", "Highest Generation Speed"), highestTps?.Tps is double ht ? ht.ToString("F1") : "—", "tok/s",
                highestTps?.Model ?? noModel, "primary"));
        var cards = $"<div class=\"cards cards-primary\">{primaryCards}</div>";

        var configRows = new List<string[]>
        {
            new[] { "<b>Base URL</b>", $"<code>{Esc(baseUrl)}</code>" },
            new[] { $"<b>{Loc.T("协议模式", "Protocol Mode")}</b>", Esc(protocol) },
            new[] { $"<b>{Loc.T("测试负载", "Test Load")}</b>", profileName.Length > 0
                ? Loc.F("<b>{0}</b>（{1}）", "<b>{0}</b> ({1})", Esc(profileName), Esc(profileDetail))
                : Loc.T("自定义", "Custom") },
            new[] { $"<b>{Loc.T("输入构造", "Input Construction")}</b>",
                Loc.T("任务指令 + 中性背景材料填充到目标输入规模，保证各模型输入口径一致",
                    "Task instruction + neutral background material padded to the target input size, ensuring consistent input across models") },
            new[] { $"<b>{Loc.T("测试模式", "Test Mode")}</b>", agentMode
                ? Loc.T("<b>模拟 Agent</b>（系统提示 + 工具约束 + 多约束任务）",
                    "<b>Simulated Agent</b> (system prompt + tool constraints + multi-constraint task)")
                : Loc.T("普通单轮复合任务", "Standard single-turn composite task") },
            new[] { $"<b>{Loc.T("推理口径", "Reasoning Policy")}</b>", reasoningLabel.Length > 0 ? Esc(reasoningLabel) : Loc.T("按模型默认", "Model default") },
            new[] { $"<b>{Loc.T("推理模型规则", "Reasoning Model Rules")}</b>",
                Loc.T("自动把推理模型的最大输出提升到 ≥1024，避免思考占满预算；仅返回思考的请求仍计入吞吐并单独标注",
                    "Automatically raise the max output of reasoning models to ≥1024 so reasoning does not exhaust the budget; requests returning only reasoning are still counted in throughput and flagged separately") },
            new[] { $"<b>{Loc.T("最大输出", "Max Output")}</b>", $"{maxTokens} tokens" },
            new[] { $"<b>{Loc.T("并发数", "Concurrency")}</b>", concurrency.ToString() },
            new[] { $"<b>{Loc.T("每模型重复次数", "Runs per Model")}</b>", repeat > 1
                ? Loc.F("{0} 次，取中位数（P50）", "{0} runs, median (P50)", repeat)
                : Loc.T("1 次（单次结果，无中位数；建议 ≥3 次）", "1 run (single result, no median; ≥3 runs recommended)") },
            new[] { $"<b>{Loc.T("网络探测次数", "Network Probes")}</b>", Loc.F("{0} 次", "{0} probes", latency?.Probes ?? 0) },
            new[] { $"<b>{Loc.T("测试模型数", "Models Tested")}</b>",
                Loc.F("{0}（成功 <span class=\"tag ok\">{1}</span> / 失败 <span class=\"tag err\">{2}</span>）",
                    "{0} (success <span class=\"tag ok\">{1}</span> / failed <span class=\"tag err\">{2}</span>)",
                    total, ok.Count, bad.Count) },
        };
        var appendixA = new StringBuilder("<div class=\"section\">");
        appendixA.Append($"<h3>{Loc.T("测试配置", "Test Configuration")}</h3>")
            .Append(Table(Array.Empty<string>(), configRows, false));
        appendixA.Append($"<h3>{Loc.T("网络质量探测", "Network Quality Probe")}</h3>");
        appendixA.Append("<p class=\"note-line\">" + Loc.T(
            "网络质量反映本机到网关的网络环境，仅作环境诊断，不计入模型性能指标，也不参与模型间对比。",
            "Network quality reflects the network environment from this machine to the gateway; it is an environment diagnostic only and is not a model performance KPI or part of model comparison.") + "</p>");
        if (latency is { Success: true })
        {
            appendixA.Append("<div class=\"stat-grid\">")
                .Append(Stat(Loc.T("平均延迟 Avg RTT", "Average Latency Avg RTT"), Math.Round(latency.Avg).ToString(), "ms"))
                .Append(Stat(Loc.T("最小 / 最大", "Min / Max"), $"{Math.Round(latency.Min)} / {Math.Round(latency.Max)}", "ms"))
                .Append(Stat(Loc.T("抖动 σ", "Jitter σ"), Math.Round(latency.Jitter).ToString(), "ms"))
                .Append(Stat(Loc.T("抖动系数 CV", "Jitter Coefficient CV"), (latency.Jitter / Math.Max(1, latency.Avg) * 100).ToString("F1"), "%"))
                .Append("</div>");
            var max = latency.Samples.Where(s => !double.IsNaN(s)).DefaultIfEmpty(1).Max();
            appendixA.Append("<div class=\"rtt-chart\">");
            for (var i = 0; i < latency.Samples.Count; i++)
            {
                var sample = latency.Samples[i];
                var height = double.IsNaN(sample) ? 8 : Math.Max(8, sample / Math.Max(1, max) * 78);
                appendixA.Append($"<div class=\"rtt-col\"><div class=\"v\">{(double.IsNaN(sample) ? "—" : Math.Round(sample).ToString())}</div><div class=\"b\" style=\"height:{height:F0}px\"></div><div class=\"l\">#{i + 1}</div></div>");
            }
            appendixA.Append("</div>");
        }
        else
        {
            appendixA.Append($"<p>{Loc.T("网络探测失败或未执行。", "Network probe failed or was not performed.")}</p>");
        }
        appendixA.Append("</div>");

        var bestTtft = ok.Where(r => r.Ttft is > 0).Select(r => r.Ttft!.Value).DefaultIfEmpty(1).Min();
        var maxTps = ok.Where(r => r.Tps.HasValue).Select(r => r.Tps!.Value).DefaultIfEmpty(1).Max();
        static double TtftBarWidth(double? value, double best)
            => value is > 0 && best > 0 ? Math.Clamp(best / value.Value * 100, 4, 100) : 0;
        var rankRows = ok.Select(r =>
        {
            var onlyReasoning = r.ContentChars == 0 && r.ReasoningChars > 0;
            return new[]
            {
                $"<td><b>{Esc(r.Model)}</b></td>",
                $"<td class=\"num\">{Num(r.Ttft)}<div class=\"bar\"><i style=\"width:{TtftBarWidth(r.Ttft, bestTtft):F1}%\"></i></div></td>",
                $"<td class=\"num\">{(r.Tps is null ? "—" : r.Tps.Value.ToString("F1"))}<div class=\"bar\"><i style=\"width:{(r.Tps is null ? 0 : Math.Min(100, r.Tps.Value / maxTps * 100)):F1}%\"></i></div></td>",
                $"<td class=\"num\">{(r.Tpot is null ? "—" : r.Tpot.Value.ToString("F1"))}</td>",
                $"<td class=\"num\">{r.Tokens?.ToString() ?? "—"}{(r.Truncated ? $" <span class=\"tag err\">{Loc.T("截断", "Truncated")}</span>" : "")}" +
                $"{(onlyReasoning ? $" <span class=\"tag err\">{Loc.T("仅思考", "Reasoning Only")}</span>" : "")}</td>",
            };
        });
        var compareSection = new StringBuilder($"<div class=\"section\"><h2>{Loc.T("二、模型结果对比", "2. Model Results Comparison")}</h2>");
        compareSection.Append("<p class=\"note-line\">" + Loc.T(
            "默认按首 Token 从低到高排列；点击表头可切换排序。不同模型档位、推理模式与思考强度不同，需结合业务目标解读。条形长度表示相对该列最优值的表现占比，越满越好。",
            "Sorted by TTFT ascending by default; click table headers to sort. Models may differ in tier, reasoning mode, and effort; interpret with business goals. Bars show each row's performance relative to the best value in that column; fuller is better.") + "</p>");
        compareSection.Append(Table(new[]
        {
            Loc.T("模型", "Model"), Loc.T("首 Token (ms)", "TTFT (ms)"),
            Loc.T("生成速率 (tok/s)", "Generation Speed (tok/s)"), "TPOT (ms)", "Tokens",
        }, rankRows));
        if (bad.Count > 0)
        {
            compareSection.Append($"<h3>{Loc.T("失败模型", "Failed Models")}</h3>")
                .Append(Table(new[] { Loc.T("模型", "Model"), Loc.T("状态", "Status"), Loc.T("错误类型", "Error Type"), Loc.T("详情", "Details") }, bad.Select(r => new[]
                {
                    $"<code>{Esc(r.Model)}</code>", r.StatusCode?.ToString() ?? "—",
                    Esc(ErrorKindText(ApiClient.ClassifyError(r.Error))), Esc(ApiClient.Truncate(r.Error ?? "", 160)),
                })));
        }
        compareSection.Append("</div>");

        var basisTip = repeat > 1
            ? Loc.T("跨模型比较必须对齐输入规模、输出上限、推理模式与思考强度；本次已按每模型多轮取中位数降低波动。",
                "Align input size, output cap, reasoning mode, and effort across models; this run uses the median of multiple rounds per model to reduce variance.")
            : Loc.T("跨模型比较必须对齐输入规模、输出上限、推理模式与思考强度；本次每模型仅 1 次，结果属于单次采样，建议至少重复 3 次。",
                "Align input size, output cap, reasoning mode, and effort across models; this run has 1 sample per model, so results are single-run snapshots—at least 3 runs are recommended.");
        var evalTip = bad.Count > 0
            ? Loc.T("不合成综合总分，按业务目标在首 Token、生成速率与 TPOT 之间取舍；本次存在失败模型，详见下方失败模型表。",
                "No composite score is synthesized; trade off TTFT, generation speed, and TPOT against business goals. Some models failed; see the failed-model table below.")
            : Loc.T("不合成综合总分，按业务目标在首 Token、生成速率与 TPOT 之间取舍。",
                "No composite score is synthesized; trade off TTFT, generation speed, and TPOT against business goals.");
        var adviceSection = $"<div class=\"section\"><h2>{Loc.T("一、结论与建议", "1. Conclusion &amp; Recommendations")}</h2>{ConclusionHtml.Benchmark(results, repeat, basisTip, evalTip)}</div>";

        var methodology = $"""
        <div class="section"><ul class="findings">
        <li>{Loc.T("<b>请求方式</b>：流式 SSE，逐 token 记录时间戳；每个模型重复执行并取中位数，降低单次波动影响。重复次数为 1 时没有中位数，结果等同于单次采样，建议至少 3 次。", "<b>Request Method</b>: Streaming SSE with per-token timestamps; each model is run repeatedly and the median is used to reduce single-run variance. With 1 run there is no median and the result equals a single sample; at least 3 runs are recommended.")}</li>
        <li>{Loc.T("<b>负载口径</b>：使用固定输入规模与输出上限的负载模板，任务要求结构化输出（分点 + 结尾 JSON），避免“话多话少”造成速率失真。", "<b>Load Basis</b>: A load template with fixed input size and output cap; the task requires structured output (bullet points + trailing JSON) to avoid speed distortion from varying verbosity.")}</li>
        <li>{Loc.T("<b>TTFT</b>：从发出 HTTP 请求到收到第一条非空流式增量（content 或 reasoning_content）的时间，包含 DNS/建连/TLS、服务端排队、prefill 与思考；推理模型的思考 token 计入 TTFT。首字（TTFA）另算，是第一条非思考正文的时间。若网关隐藏思考内容（如 OpenAI 推理系列），TTFT 实际等于首字。", "<b>TTFT</b>: Time from sending the HTTP request to receiving the first non-empty streaming delta (content or reasoning_content), including DNS/connection/TLS, server queueing, prefill, and reasoning; reasoning tokens count toward TTFT for reasoning models. First visible token (TTFA) is measured separately as the time of the first non-reasoning content. If the gateway hides reasoning content (e.g., OpenAI reasoning series), TTFT effectively equals TTFA.")}</li>
        <li>{Loc.T("<b>生成速率</b>：有效输出 token 数 ÷ 端到端耗时；优先使用接口返回的 usage 统计。", "<b>Generation Speed</b>: Effective output tokens ÷ end-to-end latency; API-returned usage statistics are preferred.")}</li>
        <li>{Loc.T("<b>TPOT</b>：首 token 之后的平均每 token 间隔，反映纯解码速度，不受首包与提示词长度影响。", "<b>TPOT</b>: Average inter-token interval after the first token, reflecting pure decode speed independent of first chunk and prompt length.")}</li>
        <li>{Loc.T("<b>推理模型规则</b>：模型名先验识别 + 实测只返回思考时自动加倍预算重跑，确保拿到正文；仍无正文的请求在状态列标注「仅思考」。", "<b>Reasoning Model Rules</b>: Prior identification by model name + automatic retry with doubled budget when only reasoning is returned, ensuring content is obtained; requests still lacking content are marked \"Reasoning Only\" in the status column.")}</li>
        <li>{Loc.T("<b>网络质量</b>：对 /v1/models 连续探测 10 次，统计平均、最小、最大与抖动；仅作环境诊断，不计入模型性能指标。", "<b>Network Quality</b>: Probes /v1/models 10 times consecutively and reports average, min, max, and jitter; for environment diagnostics only and not a model performance KPI.")}</li>
        <li>{Loc.T("<b>评价口径</b>：不合成综合总分；首 Token、生成速率、TPOT 等原始指标独立展示，跨模型比较需结合业务目标与 SLO。", "<b>Evaluation Basis</b>: No composite score is synthesized; raw metrics such as TTFT, generation speed, and TPOT are shown independently; cross-model comparison should consider business goals and SLOs.")}</li>
        </ul></div>
        """;

        var promptSection = new StringBuilder("<div class=\"section\">");
        if (!string.IsNullOrWhiteSpace(systemText))
            promptSection.Append($"<h3>{Loc.T("系统上下文", "System Context")}</h3><pre class=\"prompt\">{Esc(systemText)}</pre>");
        promptSection.Append($"<h3>{Loc.T("用户任务", "User Task")}</h3><pre class=\"prompt\">{Esc(prompt)}</pre>");
        promptSection.Append($"<p class=\"muted\">{Loc.T("实际发送时会在任务前拼接中性背景材料，把输入填充到负载指定的 token 规模；此处仅展示任务指令原文。", "At actual send time, neutral background material is prepended to the task to pad the input to the token size specified by the load; only the raw task instruction is shown here.")}</p></div>");

        var previewSection = new StringBuilder("<div class=\"section\">");
        foreach (var r in ok.Take(8))
        {
            previewSection.Append($"<div class=\"preview\"><b>{Esc(r.Model)}</b>");
            if (r.ContentChars == 0 && r.ReasoningChars > 0)
            {
                // 思考占满预算、没来得及产出正文：不要把空预览伪装成正常输出
                var finish = r.FinishReason is { Length: > 0 } fr
                    ? Loc.F("，finish={0}", ", finish={0}", Esc(fr))
                    : "";
                var budget = r.MaxTokens is int mt
                    ? Loc.F("，输出预算 {0} tokens", ", output budget {0} tokens", mt)
                    : "";
                previewSection.Append($"<p class=\"muted\">{Loc.F(
                    "本次仅返回思考内容（思考 {0} 字{1}{2}），未产出正文，因此正文预览为空；可提高最大输出后重测。表中的首 Token 与吞吐反映的是思考阶段的速度。",
                    "This run returned only reasoning content ({0} chars of reasoning{1}{2}) with no visible content, so the preview is empty; increase the max output and re-test. The TTFT and throughput in the table reflect the reasoning phase speed.",
                    r.ReasoningChars, finish, budget)}</p></div>");
            }
            else
            {
                var text = r.Output.Length > 600 ? r.Output[..600] + "…" : r.Output;
                previewSection.Append($"<pre class=\"prompt\">{Esc(text)}</pre><details><summary>{Loc.T("展开完整输出", "Show full output")}</summary><pre class=\"prompt\">{Esc(r.Output)}</pre></details>");
                previewSection.Append("</div>");
            }
        }
        previewSection.Append("</div>");

        var detailSections =
            $"<details class=\"fold\"><summary>{Loc.T("附录 A：测试配置与网络质量", "Appendix A: Test Configuration &amp; Network Quality")}</summary>" + appendixA + "</details>" +
            $"<details class=\"fold\"><summary>{Loc.T("附录 B：测试方法与口径", "Appendix B: Test Methodology &amp; Definitions")}</summary>" + methodology + "</details>" +
            $"<details class=\"fold\"><summary>{Loc.T("附录 C：测试提示词", "Appendix C: Test Prompts")}</summary>" + promptSection + "</details>" +
            $"<details class=\"fold\"><summary>{Loc.T("附录 D：输出预览", "Appendix D: Output Preview")}</summary>" + previewSection + "</details>";
        var body = hero + cards + adviceSection + compareSection + detailSections;
        return Page(Loc.F("大模型 API 基础性能测试报告 · {0} · {1}", "LLM API Basic Performance Test Report · {0} · {1}", baseUrl, stamp), body, stamp);
    }

    public static string StressMarkdown(string model, string baseUrl, string protocol, int repeat,
        IReadOnlyList<StressScenarioResult> results, StressSummary summary, List<PerfRow> rows,
        string overall, ModelTier tier, PerfBaseline? selfBaseline, DateTime time,
        bool reasoningModel = false, int effectiveMaxTokens = 0, string modelTierLabel = "",
        string reasoningBasis = "", int rounds = 1, string officialNote = "", string effortLabel = "",
        ModelCapability? capability = null)
    {
        var sb = new StringBuilder();
        var all = results.SelectMany(r => r.Results).ToList();
        var textResults = results.Where(r => r.Scenario.Kind == ScenarioKind.Chat && r.Scenario.DurationSeconds == 0).ToList();
        var mm = results.Where(r => r.Scenario.Kind is ScenarioKind.MultimodalImage or ScenarioKind.MultimodalVideo).ToList();
        var cache = results.Where(r => r.Scenario.Kind == ScenarioKind.Cache).ToList();
        var capacity = results.Where(r => r.Scenario.DurationSeconds > 0).ToList();
        var l2 = textResults.Where(r => r.Scenario.Group.Contains("并发")).ToList();
        var cases = textResults.Where(r => !r.Scenario.Group.Contains("并发")).ToList();
        var scenarioCount = results.Select(r => r.Scenario.Key).Distinct().Count();
        var textScenarioCount = textResults.Select(r => r.Scenario.Key).Distinct().Count();
        var caseCount = cases.Select(r => r.Scenario.Key).Distinct().Count();
        var slo = StressService.Slo[tier];
        var sloText = SloText(slo);
        var tierLabel = StressService.TierLabel(tier);
        var forcedThinking = capability?.ForcedThinking ?? !ReasoningControl.Resolve(model).CanDisable;
        var reasoningText = forcedThinking
            ? Loc.T("强制思考（无法关闭）", "Forced reasoning (cannot disable)")
            : reasoningModel ? Loc.T("开启", "On") : Loc.T("关闭", "Off");
        var effortText = effortLabel.Length > 0 ? effortLabel : Loc.T("按模型默认", "Model default");
        var inputText = InputSizeText(textResults);
        var redCount = rows.Count(r => r.Grade == "红");
        var yellowCount = rows.Count(r => r.Grade == "黄");
        var ungradedCount = rows.Count(r => r.Grade == "—");
        var verdictText = overall switch
        {
            "通过" => Loc.T("全部已判定指标达到同类 SLO，未发现明显容量或稳定性风险。", "All graded metrics meet the tier SLO; no obvious capacity or stability risk found."),
            "预警" => Loc.T("存在未达同类 SLO 的指标，服务可用但仍有优化空间。", "Some graded metrics miss the tier SLO; the service is usable but room for optimization remains."),
            "未通过" => Loc.T("存在明显低于同类 SLO 的指标，当前配置不建议直接上线。", "Some graded metrics are clearly below the tier SLO; current configuration is not recommended for direct launch."),
            _ => Loc.T("没有足够的有效样本形成判定。", "Not enough valid samples to form a verdict."),
        };
        var suggestion = overall switch
        {
            "通过" => Loc.T("指标全部达标，可按计划灰度或小流量上线，上线后持续观察 P99 与错误率。", "All metrics pass; roll out gradually or at low traffic as planned, and keep monitoring P99 and error rate."),
            "预警" => Loc.T("建议针对未达 SLO 的指标做参数或链路优化，在业务高峰前复测。", "Tune parameters or the request path for metrics missing SLO, and retest before peak traffic."),
            "未通过" => Loc.T("建议先定位明显低于 SLO 的指标（时延、错误率或限流）原因并修复，复测通过后再上线。", "First identify and fix the causes of metrics clearly below SLO (latency, error rate, or throttling), then retest before launch."),
            _ => Loc.T("建议先补齐缺失数据或增加样本量后复测。", "Collect the missing data or add more samples, then retest."),
        };

        sb.AppendLine(Loc.T("# 大模型 API 深度性能测试报告", "# LLM API In-Depth Performance Test Report")).AppendLine();
        var headerLine = Loc.F(
            "**被测**：`{0}` @ `{1}`　|　**协议**：{2}　|　**时间**：{3:yyyy-MM-dd HH:mm:ss}",
            "**Model Under Test**: `{0}` @ `{1}`  |  **Protocol**: {2}  |  **Time**: {3:yyyy-MM-dd HH:mm:ss}",
            model, baseUrl, protocol, time);
        if (modelTierLabel.Length > 0)
            headerLine += Loc.F("　|　**模型定位**：{0}", "  |  **Model Tier**: {0}", modelTierLabel);
        sb.AppendLine(headerLine);
        sb.AppendLine();
        sb.AppendLine($"- {Loc.T("本次推理", "Reasoning this run")}：{reasoningText}；{Loc.T("思考强度", "reasoning effort")} {effortText}；{Loc.T("输出上限", "max output")} {effectiveMaxTokens} tokens");
        sb.AppendLine($"- {Loc.T("采样", "Sampling")}：{rounds} × {repeat}，{summary.Total} {Loc.T("次请求", "total requests")}；{Loc.T("输入约", "input ≈")} {inputText} tokens");
        sb.AppendLine($"- {Loc.T("覆盖", "Coverage")}：{scenarioCount} {Loc.T("个场景", "scenarios")}（{Loc.T("文本场景", "text scenarios")} {textScenarioCount} + {Loc.T("用例", "cases")} {caseCount}）；{Loc.T("文本", "text")} {summary.ChatTotal} {Loc.T("次", "runs")}" +
                      (summary.MmTotal > 0 ? Loc.F("；多模态 {0} 次", "; multimodal {0} runs", summary.MmTotal) : ""));
        sb.AppendLine($"- {Loc.T("自基线", "Self-baseline")}：{(selfBaseline is null ? Loc.T("未采集", "Not collected") : selfBaseline.At.ToString("yyyy-MM-dd HH:mm"))}");
        sb.AppendLine();

        sb.AppendLine("## " + Loc.T("一、结论与关键风险", "1. Conclusion & Key Risks")).AppendLine();
        sb.AppendLine($"**{Loc.T("总体结论", "Overall verdict")}**：{StressService.OverallLabel(overall)} — {verdictText}").AppendLine();
        sb.AppendLine($"- {Loc.T("建议", "Recommendation")}：{suggestion}");
        sb.AppendLine($"- {Loc.T("参考 SLO", "Reference SLO")}（{tierLabel}）：{sloText}。{Loc.T("该分级为横向参考，不是合同验收结论。", "This grading is a peer reference, not a contractual acceptance result.")}");
        if (reasoningBasis.Length > 0) sb.AppendLine($"- {Loc.T("推理判定", "Reasoning determination")}：{reasoningBasis}");
        foreach (var row in rows.Where(r => r.Grade is "红" or "黄").OrderBy(r => r.Score).Take(4))
        {
            var val = row.Value is null ? "—" : Math.Round(row.Value.Value, 2).ToString();
            sb.AppendLine($"- {row.Item}{Loc.F("：实测 {0}，同类 SLO {1}，", ": measured {0}, tier SLO {1}, ", val, Math.Round(row.Standard, 2))}{(row.Grade == "红" ? Loc.T("明显低于 SLO", "clearly below SLO") : Loc.T("低于 SLO", "below SLO"))}");
        }
        foreach (var r in results.Where(r => r.Total > 0 && r.Failed > 0).OrderByDescending(r => r.ErrorRate).Take(3))
            sb.AppendLine("- " + Loc.F("{0}：{1}/{2} 次失败（{3:F1}%），错误类型：{4}",
                "{0}: {1}/{2} requests failed ({3:F1}%), error types: {4}", r.Scenario.Name, r.Failed, r.Total, r.ErrorRate,
                r.ErrorKinds.Count == 0 ? "—" : string.Join(", ", r.ErrorKinds.Keys.Select(ErrorKindText))));
        if (ungradedCount > 0)
            sb.AppendLine("- " + Loc.F("另有 {0} 项未判定（无有效数据或样本不足，标为 —），不计入风险与总体结论。",
                "{0} item(s) are ungraded (no valid data or insufficient samples, shown as —) and do not count toward risks or the overall verdict.", ungradedCount));
        sb.AppendLine();

        // Scope summary
        var cacheTotal = cache.Sum(r => r.Total);
        var cacheSuccess = cache.Sum(r => r.Success);
        var capTotal = capacity.Sum(r => r.Total);
        var capSuccess = capacity.Sum(r => r.Success);
        static string ScopeRowMd(string label, int total, int success, string note)
        {
            var err = total > 0 ? (total - success) * 100.0 / total : 0;
            return $"| {label} | {total} | {success} | {(total > 0 ? $"{err:F2}%" : "—")} | {note} |";
        }
        sb.AppendLine("## " + Loc.T("二、测试范围与口径摘要", "2. Scope & Summary")).AppendLine();
        sb.AppendLine(Loc.T("| 范围 | 请求数 | 有效成功 | 失败率 | 口径说明 |", "| Scope | Requests | Valid success | Failure rate | Scope note |"));
        sb.AppendLine("| --- | ---: | ---: | ---: | --- |");
        sb.AppendLine(ScopeRowMd(Loc.T("全部请求（汇总计数）", "All requests (counts)"), summary.Total, summary.Success, Loc.T("只作总览；分位与吞吐不跨范围合并", "Overview only; percentiles/throughput are never merged across scopes")));
        sb.AppendLine(ScopeRowMd(Loc.T("文本场景（按次数）", "Text scenarios (fixed-count)"), summary.ChatTotal, summary.ChatSuccess, Loc.T("TTFT、TPOT、解码、端到端分位只取此范围", "TTFT/TPOT/decode/E2E percentiles use this scope only")));
        sb.AppendLine(ScopeRowMd(Loc.T("多模态识别", "Multimodal recognition"), summary.MmTotal, summary.MmSuccess, Loc.T("独立统计；TTFT 含上传与视觉编码", "Separate statistics; TTFT includes upload and vision encoding")));
        sb.AppendLine(ScopeRowMd(Loc.T("缓存专项", "Cache scenarios"), cacheTotal, cacheSuccess, Loc.T("只验证缓存命中，不计入文本分位", "Cache validation only; not included in text percentiles")));
        sb.AppendLine(ScopeRowMd(Loc.T("并发 / 容量（定时长）", "Concurrency / capacity (timed)"), capTotal, capSuccess, Loc.T("按设定时长持续加压，单独列表", "Sustained timed load; reported separately")));
        sb.AppendLine();

        // Text scenario results aggregated by scenario
        sb.AppendLine("## " + Loc.T("三、文本场景结果", "3. Text Scenario Results")).AppendLine();
        sb.AppendLine(Loc.T("> 主表按场景合并各轮样本，一行一个场景；P95 需 ≥20、P99 需 ≥100 个成功样本，不足显示为 —。",
            "> The main table pools samples across rounds, one row per scenario; P95 requires ≥20 and P99 requires ≥100 successful samples; otherwise shown as —.")).AppendLine();
        sb.AppendLine(Loc.T("| 场景 | 分组 | 并发 | 轮次 | 成功/总 | 错误率 | TTFT P50 | TTFT P99 | 平均耗时 | 解码 tok/s（场景聚合） |",
            "| Scenario | Group | Concurrency | Rounds | Success/Total | Error Rate | TTFT P50 | TTFT P99 | Avg Latency | Decode tok/s (scenario) |"));
        sb.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
        var scenarioGroups = textResults
            .GroupBy(r => r.Scenario.Key)
            .Select(g => new
            {
                First = g.First(),
                Rounds = g.Select(x => x.Round).Distinct().Count(),
                Agg = StressService.SummarizeScenario(g.First().Scenario, g.SelectMany(x => x.Results).ToList(), g.Sum(x => x.Duration), 0),
            })
            .ToList();
        foreach (var x in scenarioGroups)
            sb.AppendLine($"| {x.First.Scenario.Name} | {StressService.GroupLabel(x.First.Scenario)} | {StressService.ConcurrencyOf(x.First.Scenario)} | {x.Rounds} | {x.Agg.Success}/{x.Agg.Total} | {x.Agg.ErrorRate:F2}% | {Num(x.Agg.TtftP50)} | {Num(GateSamples(x.Agg.TtftP99, x.Agg.Success, 100))} | {Num(x.Agg.AvgLatency)} | {(x.Agg.DecodeTps is null ? "—" : x.Agg.DecodeTps.Value.ToString("F1"))} |");
        sb.AppendLine();
        if (textResults.Count > 0)
        {
            sb.AppendLine("### " + Loc.T("分轮次明细", "Per-round details")).AppendLine();
            sb.AppendLine(Loc.T("| 场景 | 轮次 | 并发 | 成功/总 | 错误率 | 平均(ms) | P95(ms) | TTFT P50 | TTFT P99 | 解码 tok/s |",
                "| Scenario | Round | Concurrency | Success/Total | Error Rate | Avg (ms) | P95 (ms) | TTFT P50 | TTFT P99 | Decode tok/s |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            foreach (var r in textResults)
                sb.AppendLine($"| {r.Scenario.Name} | R{r.Round} | {r.Scenario.Concurrency} | {r.Success}/{r.Total} | {r.ErrorRate:F1}% | {Num(r.AvgLatency)} | {Num(GateSamples(r.P95, r.Success, 20))} | {Num(r.TtftP50)} | {Num(GateSamples(r.TtftP99, r.Success, 100))} | {(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))} |");
            sb.AppendLine();
        }

        // Concurrency / capacity & cache
        sb.AppendLine("## " + Loc.T("四、并发 / 容量与缓存", "4. Concurrency / Capacity & Cache")).AppendLine();
        if (capacity.Count > 0)
        {
            sb.AppendLine("### " + Loc.T("定时长容量（B 组）", "Timed Capacity (Group B)")).AppendLine();
            sb.AppendLine(Loc.T("| 场景 | 并发 | 轮次 | 请求数 | 成功 | 总时长 | TPM（计费） | 输出 TPM | RPM（成功） | 峰值 RPM | 峰值 TPM | 平均耗时 |",
                "| Scenario | Concurrency | Rounds | Requests | Success | Total Duration | TPM (billed) | Output TPM | RPM (success) | Peak RPM | Peak TPM | Avg Latency |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
            var capGroups = capacity.GroupBy(r => r.Scenario.Key).ToList();
            foreach (var g in capGroups)
            {
                var first = g.First();
                var total = g.Sum(x => x.Total);
                var success = g.Sum(x => x.Success);
                var duration = g.Sum(x => x.Duration);
                var usage = g.Sum(x => x.UsageSamples);
                var tokens = g.Sum(x => x.InputTokens + x.OutputTokens);
                var outTokens = g.Sum(x => x.OutputTokens);
                double? tpm = duration > 0 && usage > 0 ? tokens * 60.0 / duration : null;
                double? outTpm = duration > 0 && usage > 0 ? outTokens * 60.0 / duration : null;
                double? successRpm = duration > 0 ? success * 60.0 / duration : null;
                var peakRpm = g.Max(x => x.PeakRpm);
                double? peakTpm = usage > 0 ? g.Max(x => x.PeakTpm) : null;
                double? avgLatency = success > 0
                    ? g.Where(x => x.AvgLatency is not null).Sum(x => x.AvgLatency!.Value * x.Success) / Math.Max(1, g.Where(x => x.AvgLatency is not null).Sum(x => x.Success))
                    : null;
                sb.AppendLine($"| {first.Scenario.Name} | {StressService.ConcurrencyOf(first.Scenario)} | {g.Count()} | {total} | {success} | {duration:F1} s | {Num(tpm)} | {Num(outTpm)} | {(successRpm is null ? "—" : successRpm.Value.ToString("F1"))} | {Num(peakRpm)} | {Num(peakTpm)} | {Num(avgLatency)} |");
            }
            sb.AppendLine();
            if (capacity.Count > capGroups.Count)
            {
                sb.AppendLine("#### " + Loc.T("分轮次明细", "Per-round details")).AppendLine();
                sb.AppendLine(Loc.T("| 场景 | 轮次 | 请求数 | 成功 | 时长 | TPM（计费） | 输出 TPM | RPM（成功） | 峰值 RPM | 峰值 TPM | 平均耗时 | P95 |",
                    "| Scenario | Round | Requests | Success | Duration | TPM (billed) | Output TPM | RPM (success) | Peak RPM | Peak TPM | Avg Latency | P95 |"));
                sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
                foreach (var r in capacity)
                    sb.AppendLine($"| {r.Scenario.Name} | R{r.Round} | {r.Total} | {r.Success} | {r.Duration:F1} s | {Num(r.Tpm)} | {Num(r.OutputTpm)} | {r.SuccessRpm:F1} | {Num(r.PeakRpm)} | {Num(r.PeakTpm)} | {Num(r.AvgLatency)} | {Num(r.P95)} |");
                sb.AppendLine();
            }
        }
        if (l2.Count > 0)
        {
            sb.AppendLine("### " + Loc.T("并发场景流量分布（L2，按次数）", "Concurrency Flow Distribution (L2, fixed-count)")).AppendLine();
            sb.AppendLine(Loc.T("| 场景 | 轮次 | 总耗时 | prefill 量 | decode 量 | HTTP 分布 |",
                "| Scenario | Round | Total time | Prefill volume | Decode volume | HTTP distribution |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | --- |");
            foreach (var r in l2)
                sb.AppendLine($"| {r.Scenario.Name} | R{r.Round} | {r.Duration:F2} s | {r.Results.Sum(x => x.PromptTokens ?? 0)} | {r.Results.Sum(x => x.CompletionTokens ?? x.Tokens ?? 0)} | {string.Join(", ", r.HttpCounts.Select(kv => HttpKeyText(kv.Key) + "×" + kv.Value))} |");
            sb.AppendLine();
        }
        if (cache.Count > 0)
        {
            sb.AppendLine("### " + Loc.T("缓存命中（D 组，串行 >1s 间隔）", "Cache Hits (Group D, serial >1s interval)")).AppendLine();
            sb.AppendLine(Loc.T("| 场景 | 请求数 | 成功 | 实测命中率 | 理论命中率 | 差值(百分点) | 判定 |",
                "| Scenario | Requests | Success | Measured Hit Rate | Theoretical Hit Rate | Difference (pp) | Verdict |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var r in cache)
            {
                var actual = r.CacheHitRate;
                var theory = r.CacheTheoretical;
                var delta = actual is not null && theory is not null ? actual - theory : null;
                sb.AppendLine($"| {r.Scenario.Name} | {r.Total} | {r.Success} | {Num(actual)}% | {Num(theory)}% | {Num(delta)} | {CacheVerdictText(StressService.CacheVerdict(r))} |");
            }
            sb.AppendLine();
        }

        // Multimodal
        if (mm.Count > 0)
        {
            sb.AppendLine("## " + Loc.T("五、多模态识别（独立统计）", "5. Multimodal Recognition (separate statistics)")).AppendLine();
            sb.AppendLine(Loc.T("| 场景 | 请求数 | 成功 | 失败率 | 平均耗时 | TTFT P50 | TTFT P99 | 解码 tok/s | 说明 |",
                "| Scenario | Requests | Success | Failure Rate | Avg Latency | TTFT P50 | TTFT P99 | Decode tok/s | Description |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var r in mm)
                sb.AppendLine($"| {r.Scenario.Name} | {r.Total} | {r.Success} | {r.ErrorRate:F2}% | {Num(r.AvgLatency)} | {Num(r.TtftP50)} | {Num(GateSamples(r.TtftP99, r.Success, 100))} | {(r.DecodeTps is null ? "—" : r.DecodeTps.Value.ToString("F1"))} | {r.Scenario.Description} |");
            sb.AppendLine();
        }

        // Latency & rounds
        if (summary.ChatTotal > 0)
        {
            sb.AppendLine("## " + Loc.T("六、时延分布与轮间稳定性", "6. Latency Distribution & Round Stability")).AppendLine();
            sb.AppendLine(Loc.T("| 指标 | 文本实测 |", "| Metric | Text measured |"));
            sb.AppendLine("| --- | ---: |");
            sb.AppendLine($"| TTFT P50 / P75 / P90 / P99 | {Num(summary.TtftP50)} / {Num(GateSamples(summary.TtftP75, summary.ChatSuccess, 10))} / {Num(GateSamples(summary.TtftP90, summary.ChatSuccess, 20))} / {Num(GateSamples(summary.TtftP99, summary.ChatSuccess, 100))} ms |");
            sb.AppendLine($"| TTFA（可见正文）P50 / P99 | {Num(summary.TtfaP50)} / {Num(GateSamples(summary.TtfaP99, summary.ChatSuccess, 100))} ms |");
            sb.AppendLine($"| TPOT P50 / P99 | {Num(summary.TpotP50)} / {Num(GateSamples(summary.TpotP99, summary.ChatSuccess, 100))} ms |");
            sb.AppendLine($"| 解码 P50 | {Num(summary.OutputTps)} tok/s |");
            sb.AppendLine($"| 单请求最大包间隔 P99 | {Num(GateSamples(summary.ItlMaxP99, summary.ChatSuccess, 100))} ms |");
            sb.AppendLine($"| 端到端 P50 / P95 / P99 / P99.9 | {Num(summary.LatencyP50)} / {Num(summary.LatencyP95)} / {Num(GateSamples(summary.LatencyP99, summary.ChatSuccess, 100))} / {Num(GateSamples(summary.LatencyP999, summary.ChatSuccess, 1000))} ms |");
            sb.AppendLine();
            sb.AppendLine(Loc.T("> 端到端时延随输出长度变化，仅作纵向观察，不参与同类 SLO 判定。P99 需 ≥100、P99.9 需 ≥1000 个成功样本。",
                "> End-to-end latency varies with output length and is for longitudinal observation only; it is not used for tier SLO grading. P99 requires ≥100 and P99.9 requires ≥1000 successful samples.")).AppendLine();
            if (summary.Rounds.Count > 1)
            {
                sb.AppendLine("### " + Loc.T("轮间稳定性（每轮独立执行）", "Round-to-Round Stability (each round runs independently)")).AppendLine();
                sb.AppendLine(Loc.T("| 轮次 | 文本样本 | TTFT P50 | TTFT P99 | TPOT P50 | 解码 tok/s | 包间隔 P99 |",
                    "| Round | Text Samples | TTFT P50 | TTFT P99 | TPOT P50 | Decode tok/s | Inter-Chunk P99 |"));
                sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: |");
                foreach (var r in summary.Rounds)
                    sb.AppendLine($"| R{r.Round} | {r.TextSuccess}/{r.TextTotal} | {Num(r.TtftP50)} | {Num(GateSamples(r.TtftP99, r.TextSuccess, 100))} | {Num(r.TpotP50)} | {Num(r.OutputTps)} | {Num(GateSamples(r.ItlMaxP99, r.TextSuccess, 100))} |");
                sb.AppendLine();
            }
        }

        // Self baseline
        sb.AppendLine("## " + Loc.T("七、历史自基线对照", "7. Historical Self-Baseline Comparison")).AppendLine();
        sb.AppendLine(Loc.T("> 仅与同端点、同模型、同推理状态的上次采集结果对比，不涉及同类 SLO 分级或通过/不通过判定；变化幅度小于 5% 视为持平。",
            "> Compared only with the last captured result for the same endpoint, model, and reasoning state; does not involve tier SLO grading or pass/fail judgments; changes under 5% are treated as flat.")).AppendLine();
        if (selfBaseline is null)
            sb.AppendLine(Loc.T("尚未采集自基线。完成一次健康压测后点击「采集基线」，之后的复测会显示相对变化。",
                "No self-baseline has been captured yet. Run a healthy stress test and click \"Capture Baseline\"; subsequent retests will show relative changes.")).AppendLine();
        else
        {
            static string Delta(double? before, double? now, bool higherBetter)
            {
                if (before is null || now is null || before == 0) return "—";
                var pct = (now.Value - before.Value) / before.Value * 100;
                var improved = higherBetter ? pct >= 0 : pct <= 0;
                var label = Math.Abs(pct) < 5 ? Loc.T("持平", "Flat") : improved ? Loc.T("改善", "Improved") : Loc.T("回退", "Regression");
                return $"{pct:+0.#;-0.#;0}% {label}";
            }
            sb.AppendLine(Loc.F("基线采集时间：{0:yyyy-MM-dd HH:mm}", "Baseline Captured: {0:yyyy-MM-dd HH:mm}", selfBaseline.At)).AppendLine();
            sb.AppendLine(Loc.T("| 指标 | 历史基线 | 本次 | 变化 |", "| Metric | Historical Baseline | Current | Change |"));
            sb.AppendLine("| --- | ---: | ---: | ---: |");
            sb.AppendLine($"| {Loc.T("首 Token P50", "TTFT P50")} | {ShowNum(selfBaseline.TtftP50)} | {ShowNum(summary.TtftP50)} | {Delta(selfBaseline.TtftP50, summary.TtftP50, false)} |");
            sb.AppendLine($"| {Loc.T("首 Token P99", "TTFT P99")} | {ShowNum(selfBaseline.TtftP99)} | {ShowNum(summary.TtftP99)} | {Delta(selfBaseline.TtftP99, summary.TtftP99, false)} |");
            sb.AppendLine($"| {Loc.T("每 Token 间隔 P50", "TPOT P50")} | {ShowNum(selfBaseline.TpotP50)} | {ShowNum(summary.TpotP50)} | {Delta(selfBaseline.TpotP50, summary.TpotP50, false)} |");
            sb.AppendLine($"| {Loc.T("解码速度", "Decode Speed")} | {ShowNum(selfBaseline.OutputTps)} | {ShowNum(summary.OutputTps)} | {Delta(selfBaseline.OutputTps, summary.OutputTps, true)} |");
            sb.AppendLine($"| {Loc.T("错误率", "Error Rate")} | {selfBaseline.ErrorRate:F2}% | {summary.ErrorRate:F2}% | {Delta(selfBaseline.ErrorRate, summary.ErrorRate, false)} |");
            sb.AppendLine();
        }

        // Status & errors
        sb.AppendLine("## " + Loc.T("八、错误与状态分布", "8. Status & Error Distribution")).AppendLine();
        sb.AppendLine(Loc.T("| HTTP 状态 | 次数 |", "| HTTP Status | Count |"));
        sb.AppendLine("| --- | ---: |");
        foreach (var kv in summary.HttpCounts.OrderByDescending(kv => kv.Value))
            sb.AppendLine($"| {HttpKeyText(kv.Key)} | {kv.Value} |");
        if (summary.ErrorKinds.Count > 0)
        {
            sb.AppendLine().AppendLine(Loc.T("| 错误类型 | 次数 |", "| Error Type | Count |"));
            sb.AppendLine("| --- | ---: |");
            foreach (var kv in summary.ErrorKinds.OrderByDescending(kv => kv.Value))
                sb.AppendLine($"| {ErrorKindText(kv.Key)} | {kv.Value} |");
        }
        var errGroups = all.Where(x => !x.Ok).GroupBy(x => x.Error ?? Loc.T("未知错误", "Unknown error")).OrderByDescending(g => g.Count()).Take(10).ToList();
        if (errGroups.Count > 0)
        {
            sb.AppendLine().AppendLine(Loc.T("| 错误信息 | 次数 |", "| Error message | Count |"));
            sb.AppendLine("| --- | ---: |");
            foreach (var g in errGroups)
                sb.AppendLine($"| {ApiClient.Truncate(g.Key, 180).Replace("|", "\\|")} | {g.Count()} |");
        }
        sb.AppendLine();

        // Representative cases (unique)
        if (cases.Count > 0)
        {
            sb.AppendLine("## " + Loc.T("九、代表性用例", "9. Representative Cases")).AppendLine();
            sb.AppendLine(Loc.T("> 每个用例只出现一次，不按轮次重复；指标见“文本场景结果”。",
                "> Each case appears once, not repeated per round; metrics are in “Text Scenario Results”.")).AppendLine();
            sb.AppendLine(Loc.T("| 用例 | 设计目的 | 并发 | 轮次 | 输出摘要 |", "| Case | Purpose | Concurrency | Rounds | Output excerpt |"));
            sb.AppendLine("| --- | --- | ---: | ---: | --- |");
            foreach (var g in cases.GroupBy(r => r.Scenario.Key))
            {
                var first = g.First();
                var sample = g.SelectMany(x => x.Results).FirstOrDefault(x => x.Ok && x.Output.Length > 0);
                var excerpt = sample is null ? Loc.T("—（无成功正文）", "— (no successful answer text)") : ApiClient.Truncate(sample.Output.Replace("\r", " ").Replace("\n", " "), 180);
                sb.AppendLine($"| {first.Scenario.Name} | {first.Scenario.Description} | {first.Scenario.Concurrency} | {g.Select(x => x.Round).Distinct().Count()} | {excerpt.Replace("|", "\\|")} |");
            }
            sb.AppendLine();
        }

        // Appendix
        sb.AppendLine("## " + Loc.T("附录：测试配置与口径", "Appendix: Test Configuration & Definitions")).AppendLine();
        sb.AppendLine($"- {Loc.T("被测对象", "Target")}：`{model}` @ `{baseUrl}`");
        sb.AppendLine($"- {Loc.T("模型档位（用于同类 SLO 参考）", "Model tier (for peer SLO reference)")}：{tierLabel}{(string.IsNullOrWhiteSpace(modelTierLabel) || modelTierLabel == tierLabel ? "" : " · " + modelTierLabel)}");
        sb.AppendLine($"- {Loc.T("协议 / 客户端", "Protocol / Client")}：{protocol} · Token Lens · WPF / .NET 8");
        sb.AppendLine($"- {Loc.T("负载", "Load")}：{rounds} × {repeat}，{scenarioCount} scenarios（{Loc.T("文本场景", "text scenarios")} {textScenarioCount} + {Loc.T("用例", "cases")} {caseCount}）");
        sb.AppendLine($"- {Loc.T("成功判据", "Success criteria")}：HTTP 2xx 且有效输出；HTTP 200 但无输出计为有效输出失败");
        sb.AppendLine($"- {Loc.T("时间 / 证据等级", "Time / Evidence grade")}：{time:yyyy-MM-dd HH:mm:ss} · B 本机实测 / C 推算（不含服务端直读）");
        sb.AppendLine($"- {Loc.T("同类 SLO 参考分级", "Peer SLO reference grading")}：按模型档位对指标分别给出绿/黄/红与“通过/预警/未通过”参考结论，不是合同验收结论；无有效数据或样本不足（P95 < 20、P99 < 100、P99.9 < 1000）标为 — 且不参与判定。");
        sb.AppendLine($"- {Loc.T("多模态 / 缓存 / 容量", "Multimodal / cache / capacity")}：均与文本分位数分开统计，不合并样本、不互相插值。");
        sb.AppendLine($"- {Loc.T("时延与吞吐口径", "Latency & throughput definitions")}：TTFT 为首个非空输出 token（含流式思考）；TTFA 为首个非思考正文 token；TPOT 为首 token 后的平均 token 间隔；解码速度 ≈ 1000 ÷ TPOT；端到端时延随输出长度变化，仅作参考。");
        sb.AppendLine($"- {Loc.T("自基线", "Self-baseline")}：同端点 + 同模型 + 同推理状态对比，变化 <5% 为持平，不用于 SLO 分级。");
        sb.AppendLine();
        return sb.ToString();
    }
}
