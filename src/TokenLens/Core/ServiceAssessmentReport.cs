using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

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
    .tag-warn{display:inline-block;font-size:11px;border-radius:6px;padding:1px 7px;
      border:1px solid #fde68a;background:#fffbeb;color:#92400e;white-space:nowrap}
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
    .ux-controls{display:flex;flex-wrap:wrap;gap:12px 18px;align-items:flex-end;margin:0 0 10px}
    .ux-controls label{display:flex;flex-direction:column;gap:4px;font-size:11.5px;color:var(--muted);min-width:160px}
    .ux-controls select{height:32px;border:1px solid var(--line);border-radius:7px;background:#fff;
      color:var(--ink);padding:0 9px;font:12.5px/1.2 inherit;min-width:150px;cursor:pointer}
    .ux-controls select:focus{outline:2px solid rgba(79,70,229,.25);border-color:var(--accent)}
    .ux-selection{font-size:12px;color:#374151;line-height:1.7;margin:0 0 12px}
    tbody tr:hover td{background:#f8faff}
    /* ---- scenario boxes / current-scenario card ---- */
    .scenario-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(210px,1fr));gap:12px;margin:16px 0 6px}
    .scenario-box{border:1px solid var(--line);border-radius:12px;padding:12px 14px;background:#fff;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .scenario-box.is-tightest{border-color:#c7d2fe;background:linear-gradient(180deg,#eef2ff 0%,#fff 70%);box-shadow:0 0 0 2px rgba(99,102,241,.12)}
    .scenario-box.is-unverified{background:#fafbfe}
    .scenario-box .sb-head{display:flex;align-items:flex-start;justify-content:space-between;gap:8px;margin-bottom:10px}
    .scenario-box .sb-name{font-weight:700;font-size:14px}
    .scenario-box .sb-tags{display:flex;flex-wrap:wrap;gap:4px;justify-content:flex-end}
    .sb-tag{display:inline-block;font-size:10.5px;line-height:16px;border-radius:999px;padding:0 7px;border:1px solid var(--line);background:#fff;color:var(--muted);white-space:nowrap}
    .sb-tag.tag-tight{color:#4338ca;background:#eef2ff;border-color:#c7d2fe;font-weight:600}
    .sb-tag.tag-muted{color:#667085;background:#f8fafc;border-color:var(--line)}
    .sb-tag.tag-warn{color:#92400e;background:#fffbeb;border-color:#fde68a}
    .scenario-box .sb-users{display:flex;align-items:center;gap:14px;margin:6px 0 10px}
    .scenario-box .sb-u{flex:1;min-width:0}
    .scenario-box .sb-lbl{display:block;font-size:11px;color:var(--muted);margin-bottom:2px}
    .scenario-box .sb-u b{font-size:22px;line-height:1.1;color:var(--ink)}
    .scenario-box.is-tightest .sb-u:first-child b{color:var(--accent)}
    .scenario-box .sb-div{width:1px;height:34px;background:var(--line)}
    .scenario-box .sb-meta{font-size:11.5px;color:var(--muted);border-top:1px dashed var(--line);padding-top:8px}
    .current-scenario-card{border:1px solid #c7d2fe;background:linear-gradient(180deg,#eef2ff 0%,#fff 100%);border-radius:12px;padding:14px 16px;margin:12px 0 8px}
    .csc-top{display:flex;flex-wrap:wrap;gap:8px 14px;align-items:center;justify-content:space-between}
    .csc-title-wrap{display:flex;flex-wrap:wrap;align-items:center;gap:8px}
    .csc-kicker{font-size:11px;color:var(--muted)}
    .csc-name{font-size:18px;font-weight:700;color:#312e81}
    .csc-status{font-size:12px;border-radius:999px;padding:2px 10px;border:1px solid var(--line);font-weight:600}
    .csc-status.status-ok{color:#15803d;background:#ecfdf5;border-color:#bbf7d0}
    .csc-status.status-bad{color:#b91c1c;background:#fef2f2;border-color:#fecaca}
    .csc-condition{font-size:12px;color:#475467}
    .csc-stats{display:grid;grid-template-columns:repeat(auto-fit,minmax(145px,1fr));gap:10px;margin-top:12px}
    .csc-stat-box{border:1px solid var(--line);border-radius:10px;padding:10px 12px;background:#fff}
    .csc-stat-box.csc-users-box{border-color:#c7d2fe;background:#f5f7ff}
    .csc-stat-box.csc-active-box{border-color:#c7d2fe;background:#f8fafc}
    .csc-stat-label{font-size:11px;color:var(--muted);margin-bottom:3px}
    .csc-stat-value{font-size:24px;font-weight:700;color:var(--accent);line-height:1.15;font-variant-numeric:tabular-nums}
    .csc-active-box .csc-stat-value{color:#312e81}
    .csc-stat-value.csc-small{font-size:18px;color:var(--ink)}
    .csc-stat-sub{font-size:10.5px;color:var(--muted);margin-top:4px;line-height:1.45}
    .csc-metric{color:var(--accent)}
    .csc-rpm-box,.csc-tpm-box{border-color:#c7d2fe;background:#f7f8ff}
    .csc-selection{margin-top:10px;padding:9px 12px;border-left:3px solid var(--accent);border-radius:8px;background:#fff;border:1px solid #e0e7ff;border-left:3px solid var(--accent);font-size:12.5px;color:#374151;line-height:1.65;font-weight:500}
    .csc-hint{font-size:11px;color:var(--muted);margin-top:7px;padding-left:12px}
    .csc-claim{margin-top:10px;padding:8px 12px;border-radius:8px;background:#fff;border:1px solid #e0e7ff;font-size:12px;color:#475467;line-height:1.7}
    .csc-claim>b{color:#312e81}
    /* ---- capacity table target lines ---- */
    .capacity-table td.need-cell{vertical-align:top;min-width:300px}
    .capacity-table .need-line{line-height:1.55;white-space:normal}
    .capacity-table .need-line + .need-line{margin-top:3px}
    .capacity-table .need-line[title]{cursor:help}
    .capacity-table .need-tier{display:inline-block;min-width:34px;font-weight:600;color:#374151;font-variant-numeric:tabular-nums}
    .capacity-table .need-ok{color:#16a34a;font-weight:700}
    /* ---- compact raw overview / ladder tables ---- */
    .scene-table.raw-overview-table{table-layout:fixed;width:100%;min-width:0;font-size:12px}
    .raw-overview-table th,.raw-overview-table td{padding:9px 6px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
    .raw-overview-table th{font-size:11px;letter-spacing:0}
    .raw-overview-table th:first-child,.raw-overview-table td:first-child{position:static}
    .raw-overview-table td[title]{cursor:help}
    .ladder-table{table-layout:fixed;width:100%;min-width:0;font-size:12px}
    .ladder-table th,.ladder-table td{padding:8px 6px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
    .ladder-table th{font-size:11px;letter-spacing:0}
    .ladder-table th:first-child,.ladder-table td:first-child{position:static}
    .ladder-table td[title]{cursor:help}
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
      .ux-controls{display:none!important}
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
        var m = mode ?? "";
        if (m.Contains("热", StringComparison.Ordinal) || m.Contains("warm", StringComparison.OrdinalIgnoreCase))
            return Loc.T("热缓存（内置命中率）", "Warm cache (built-in)");
        if (m.Contains("冷", StringComparison.Ordinal) || m.Contains("cold", StringComparison.OrdinalIgnoreCase)
            || m.Contains("关闭", StringComparison.Ordinal) || m.Contains("disabled", StringComparison.OrdinalIgnoreCase))
            return Loc.T("冷缓存（不开启缓存）", "Cold cache (disabled)");
        if (m.Contains("内置", StringComparison.Ordinal) || m.Contains("built-in", StringComparison.OrdinalIgnoreCase))
            return Loc.T("内置命中率", "Built-in hit rate");
        return m;
    }

    /// <summary>缓存口径展示文案：兼容新旧内部键与已本地化文案。</summary>
    private static string CacheModeDisplay(string? mode)
    {
        var m = mode ?? "";
        if (m.Contains("热", StringComparison.Ordinal) || m.Contains("warm", StringComparison.OrdinalIgnoreCase))
            return Loc.T("热缓存（场景内置命中率）", "Warm cache (built-in hit rate per scenario)");
        if (m.Contains("冷", StringComparison.Ordinal) || m.Contains("cold", StringComparison.OrdinalIgnoreCase)
            || m.Contains("关闭", StringComparison.Ordinal) || m.Contains("disabled", StringComparison.OrdinalIgnoreCase))
            return Loc.T("冷缓存（不开启缓存）", "Cold cache (cache disabled)");
        if (m.Contains("内置", StringComparison.Ordinal) || m.Contains("built-in", StringComparison.OrdinalIgnoreCase))
            return Loc.T("内置场景命中率", "Built-in scenario hit rate");
        return m;
    }

    /// <summary>场景内置缓存命中率摘要（供报告卡片/说明展示）。</summary>
    private static string BuiltInCacheRatioSummary()
        => string.Join(" · ", ServiceAssessmentService.DefaultScenarios.Select(sc =>
            $"{sc.Name} {sc.CacheHitRate * 100:0}%"));

    private static string CacheStatusText(double? measured)
    {
        if (measured is not double m)
            return Loc.T("未返回缓存字段（按未命中折算）", "No cache fields reported (converted as misses)");
        return m > 0.005
            ? Loc.T("已生效", "Active")
            : Loc.T("未生效（按未命中折算）", "Not effective (converted as misses)");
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

    /// <summary>TPM 统一以 M（百万 token）/分 展示的数值部分；空值返回 —。</summary>
    private static string TpmM(double? value)
        => value is null ? "—" : (value.Value / 1_000_000).ToString("#,##0.00", Inv);

    private static string TpmMT(double? value)
        => value is null ? "—" : TpmM(value) + " M/分";

    /// <summary>兼容旧快照中的 SLO 措辞，输出统一改用直白表达。</summary>
    private static string PlainVerdict(string? verdict)
    {
        if (string.IsNullOrEmpty(verdict)) return "";
        return verdict
            .Replace("严重超 SLO", Loc.T("首字等待严重超限", "Severely over first-token wait target"))
            .Replace("超 SLO", Loc.T("首字等待超限", "Over first-token wait target"));
    }

    private static string PlainNum(double value)
        => Math.Abs(value - Math.Round(value)) < 0.05
            ? value.ToString("#,##0", Inv)
            : value.ToString("#,##0.#", Inv);

    private static string TargetTps(double value)
    {
        if (value >= 10_000) return (value / 1000).ToString("#,##0.#", Inv) + " K tok/s";
        return value.ToString("#,##0", Inv) + " tok/s";
    }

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

    /// <summary>宣称 RPM/TPM 文本（没有时为空串）。</summary>
    private static string ClaimedLimitText(ServiceAssessment a)
    {
        var parts = new List<string>();
        if (a.ClaimedRpm is double rpm)
            parts.Add(Loc.F("RPM {0} 次/分", "RPM {0} req/min", Num0(rpm)));
        if (a.ClaimedTpm is double tpm)
            parts.Add(Loc.F("TPM {0} M token/分", "TPM {0} M token/min", TpmM(tpm)));
        return string.Join(" · ", parts);
    }

    /// <summary>资源卡片主视图的测试条件（输入档、并发、输出上限、缓存口径）。</summary>
    private static string MainConditionText(ServiceAssessment a)
    {
        var parts = new List<string>();
        parts.Add(string.IsNullOrWhiteSpace(a.TestLoadName)
            ? Loc.F("输入约 {0} token", "≈ {0} input tokens", Num0(a.TestInputTokens))
            : Loc.F("{0}（输入约 {1} token）", "{0} (≈ {1} input tokens)", a.TestLoadName, Num0(a.TestInputTokens)));
        if (a.MeasuredConcurrency > 0)
            parts.Add(Loc.F("{0} 路并发", "{0} concurrent streams", Num0(a.MeasuredConcurrency)));
        if (a.TestMaxTokens > 0)
            parts.Add(Loc.F("输出上限 {0} token", "output cap {0} tokens", Num0(a.TestMaxTokens)));
        parts.Add(Loc.F("缓存口径：{0}", "cache mode: {0}", CacheModeDisplay(a.CacheMode)));
        return string.Join(" · ", parts);
    }

    private static string SourceShort(string id)
    {
        var source = ServiceResearchData.SourceFor(id);
        return source?.Publisher ?? id;
    }

    /// <summary>实测对照表的行：测试条件、请求/成功/429、成功请求速率与 token 速率。</summary>
    private sealed record MeasuredRowData(
        string Condition, int Planned, int Success, int Throttled,
        double? SuccessRpm, double? Tpm, string Note);

    private static LevelResult? BucketResourceLevel(AssessmentBucket bucket)
    {
        if (bucket.LastHealthy is not null) return bucket.LastHealthy;
        var levels = bucket.Levels ?? Array.Empty<LevelResult>();
        return levels.Where(l => l.Success > 0 && l.Throttled == 0 && l.Failed == 0 && l.SuccessRate >= 99)
                   .OrderByDescending(l => l.Concurrency).FirstOrDefault()
               ?? levels.OrderByDescending(l => l.Concurrency).FirstOrDefault();
    }

    private static MeasuredRowData MakeMeasuredRow(AssessmentBucket bucket, LevelResult level, string note)
    {
        var condition = Loc.F("{0} · {1} 路并发", "{0} · {1} concurrent streams", bucket.Name, Num0(level.Concurrency))
            + (bucket.MaxTokens > 0 ? Loc.F(" · 输出上限 {0}", " · output cap {0}", Num0(bucket.MaxTokens)) : "")
            + Loc.F(" · 测试窗口 {0:0.#}s", " · test window {0:0.#}s", level.WallMs / 1000.0);
        return new MeasuredRowData(
            condition, level.Planned, level.Success, level.Throttled,
            level.SuccessRpm > 0 ? level.SuccessRpm : null,
            level.Tpm,
            note);
    }

    private static List<MeasuredRowData> BuildMeasuredRows(ServiceAssessment a)
    {
        var rows = new List<MeasuredRowData>();
        foreach (var bucket in a.Buckets.Where(b => b is not null))
        {
            var reference = BucketResourceLevel(bucket);
            if (reference is not null)
                rows.Add(MakeMeasuredRow(bucket, reference, Loc.T("最后健康档", "Last healthy tier")));
            var throttled = (bucket.Levels ?? Array.Empty<LevelResult>())
                .Where(l => l.Throttled > 0)
                .OrderByDescending(l => l.Concurrency)
                .FirstOrDefault();
            if (throttled is not null && !ReferenceEquals(throttled, reference))
                rows.Add(MakeMeasuredRow(bucket, throttled, Loc.T("触发限流档（429）", "Rate-limited tier (429)")));
        }
        if (rows.Count == 0 && (a.MeasuredRpm > 0 || a.MeasuredTpm is not null))
        {
            var condition = (string.IsNullOrWhiteSpace(a.TestLoadName) ? Loc.T("主档", "Main tier") : a.TestLoadName)
                + (a.MeasuredConcurrency > 0 ? Loc.F(" · {0} 路并发", " · {0} concurrent streams", Num0(a.MeasuredConcurrency)) : "");
            rows.Add(new MeasuredRowData(condition, 0, 0, 0, a.MeasuredRpm, a.MeasuredTpm, Loc.T("主档实测", "Main-tier measurement")));
        }
        return rows;
    }

    /// <summary>宣称 RPM/TPM 与实测值对照章节（客观展示，不做定性判定）。</summary>
    private static string ClaimVsMeasuredHtml(ServiceAssessment a)
    {
        var sb = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("三、宣称 RPM / TPM 与实测对照", "3. Claimed vs Measured RPM / TPM"))
            .Append("</h2>");
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "宣称值优先取手工填写；留空时取 429 报错中出现的数值；仍找不到则显示 —。429 中的数值可能是分组共享或上游配额，归属不确定，仅作提示；短时压测折算的速率受测试窗口影响，不代表长期可持续能力。本表只客观展示数值，不做定性判定。",
            "Claimed values come from manual entry first; when left blank they are taken from 429 error messages; if still not found, — is shown. Values in 429 messages may reflect a shared-group or upstream quota with uncertain scope and are shown as hints only; short-window extrapolated rates depend on the test window and do not represent long-term sustainable capacity. This table reports values objectively without further qualitative judgment."))
            .Append("</p>");
        sb.Append("<h3>").Append(Loc.T("宣称值", "Claimed Values")).Append("</h3>");
        var claimedRows = new List<string[]>
        {
            new[]
            {
                "<td>" + Loc.T("RPM", "RPM") + "</td>",
                $"<td class=\"num\">{(a.ClaimedRpm is double cr ? Loc.F("{0} 次/分", "{0} req/min", Num0(cr)) : "—")}</td>",
                $"<td>{(string.IsNullOrWhiteSpace(a.ClaimedRpmSource) ? "—" : Esc(a.ClaimedRpmSource))}</td>",
            },
            new[]
            {
                "<td>" + Loc.T("TPM", "TPM") + "</td>",
                $"<td class=\"num\">{(a.ClaimedTpm is double ct ? Loc.F("{0} M token/分", "{0} M token/min", TpmM(ct)) : "—")}</td>",
                $"<td>{(string.IsNullOrWhiteSpace(a.ClaimedTpmSource) ? "—" : Esc(a.ClaimedTpmSource))}</td>",
            },
        };
        sb.Append(Table(new[]
        {
            Loc.T("指标", "Metric"),
            "~" + Loc.T("宣称值", "Claimed Value"),
            Loc.T("来源", "Source"),
        }, claimedRows));
        if (!string.IsNullOrWhiteSpace(a.ClaimedLimitEvidence))
        {
            sb.Append("<details class=\"fold\"><summary>")
                .Append(Loc.T("429 报错原文（提示数值来源）", "429 Error Message (hint value source)"))
                .Append("</summary><p class=\"note-line\">").Append(Esc(a.ClaimedLimitEvidence))
                .Append("</p></details>");
        }

        sb.Append("<h3>").Append(Loc.T("实测值（按输入档与并发）", "Measured Values (by Input Tier and Concurrency)")).Append("</h3>");
        var rows = BuildMeasuredRows(a);
        if (rows.Count == 0)
        {
            sb.Append("<p class=\"note-line\">").Append(Loc.T("本次没有可展示的实测值。", "No measured values available in this run."))
                .Append("</p></div>");
            return sb.ToString();
        }
        var measuredHtml = rows.Select(r => new[]
        {
            $"<td>{Esc(r.Condition)}<br><span class=\"tag-muted\">{Esc(r.Note)}</span></td>",
            $"<td class=\"num\">{Num0(r.Planned)} / {Num0(r.Success)} / {Num0(r.Throttled)}</td>",
            $"<td class=\"num\">{(r.SuccessRpm is double rpm ? Loc.F("{0} 次/分", "{0} req/min", Num0(rpm)) : "—")}</td>",
            $"<td class=\"num\">{(r.Tpm is double tpm ? Loc.F("{0} M token/分", "{0} M token/min", TpmM(tpm)) : "—")}</td>",
        }).ToList();
        sb.Append(Table(new[]
        {
            Loc.T("测试条件", "Test Condition"),
            "~" + Loc.T("请求 / 成功 / 429", "Requests / Success / 429"),
            "~" + Loc.T("成功请求速率", "Successful Request Rate"),
            "~" + Loc.T("成功 Token 速率", "Successful Token Rate"),
        }, measuredHtml, "scene-table"));
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "实测值按该档实际测试时长折算为每分钟；并发路数为发起路数，实际平均在途见“实测体验与资源”章节。429 拒绝的请求不计入成功速率；单次测试窗口较短，折算值不等同于可长期维持的速率。",
            "Measured values are extrapolated to per-minute from the actual test window. Concurrency is the launched stream count; see the Experience & Resources section for average in-flight. 429-rejected requests are excluded from successful rates; short test windows mean the extrapolated rate is not a long-term sustainable rate."))
            .Append("</p></div>");
        return sb.ToString();
    }

    /// <summary>按输入档列出的实测资源表（每个输入档取最后健康档，标注完整测试条件）。</summary>
    private static string BucketResourceTableHtml(ServiceAssessment a)
    {
        var buckets = a.Buckets.Where(b => b is not null).ToList();
        if (buckets.Count == 0) return "";
        var rows = buckets.Select(bucket =>
        {
            var level = BucketResourceLevel(bucket);
            if (level is null)
                return new[]
                {
                    $"<td><b>{Esc(bucket.Name)}</b></td>",
                    "<td>—</td>", "<td class=\"num\">—</td>", "<td class=\"num\">—</td>",
                    "<td class=\"num\">—</td>", "<td class=\"num\">—</td>", "<td class=\"num\">—</td>",
                };
            var condition = Loc.F("{0} · {1} 路并发", "{0} · {1} concurrent streams", bucket.Name, Num0(level.Concurrency))
                + (bucket.MaxTokens > 0 ? Loc.F(" · 输出上限 {0}", " · output cap {0}", Num0(bucket.MaxTokens)) : "")
                + Loc.F(" · 测试窗口 {0:0.#}s · 成功样本 {1}", " · test window {0:0.#}s · successes {1}", level.WallMs / 1000.0, Num0(level.Success));
            var inputTps = level.WallMs > 0 ? level.InputTokens * 1000.0 / level.WallMs : (double?)null;
            var outputTps = level.WallMs > 0 ? level.OutputTokens * 1000.0 / level.WallMs : (double?)null;
            return new[]
            {
                $"<td>{Esc(condition)}</td>",
                $"<td class=\"num\">{Num0(level.Planned)} / {Num0(level.Success)} / {Num0(level.Throttled)}</td>",
                $"<td class=\"num\">{Num(level.TtftP95)} ms</td>",
                $"<td class=\"num\">{Num(level.TpsP50)} tok/s</td>",
                $"<td class=\"num\">{Num(inputTps)}</td>",
                $"<td class=\"num\">{Num(outputTps)}</td>",
                $"<td class=\"num\">{Num(level.AvgInflight)}</td>",
            };
        }).ToList();
        var sb = new StringBuilder("<h3>").Append(Loc.T("分输入档实测资源（按最后健康档）", "Measured Resources by Input Tier (Last Healthy Tier)"))
            .Append("</h3>");
        sb.Append(Table(new[]
        {
            Loc.T("测试条件（输入档 · 并发 · 输出上限 · 窗口）", "Test Condition (tier · concurrency · output cap · window)"),
            "~" + Loc.T("请求 / 成功 / 429", "Requests / Success / 429"),
            "~" + Loc.T("首字等待 P95", "First-Token Wait P95"),
            "~" + Loc.T("单流输出 P50", "Stream Output P50"),
            "~" + Loc.T("实测输入 tok/s", "Measured Input tok/s"),
            "~" + Loc.T("实测输出 tok/s", "Measured Output tok/s"),
            "~" + Loc.T("平均在途", "Avg In-Flight"),
        }, rows, "scene-table"));
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "不同输入档、不同并发下的数据不能直接横向比较；每个数值都只对应其“测试条件”列明的输入规模、并发与缓存条件。完整逐档数据见附录。",
            "Values from different input tiers or concurrency levels cannot be compared directly; each value corresponds only to the input size, concurrency and cache conditions listed in its Test Condition cell. Full per-tier data is in the appendix."))
            .Append("</p>");
        return sb.ToString();
    }

    /// <summary>配额探测快照（辅助原始数据，放附录）。</summary>
    private static string QuotaSnapshotHtml(ServiceAssessment a)
    {
        var hasQuota = a.QuotaRpm is not null || a.QuotaTpm is not null || a.QuotaConcurrency is not null;
        if (!hasQuota)
            return "<p class=\"note-line\">" + Loc.T("本次未获取配额探测快照。",
                "No quota-probe snapshot was obtained in this run.") + "</p>";
        var rows = new[]
        {
            new[]
            {
                "<td>" + Loc.T("RPM 探测建议", "RPM Probe Estimate") + "</td>",
                $"<td class=\"num\">{Loc.F("{0} 次/分", "{0} req/min", Num0(a.QuotaRpm))}</td>",
                "<td>" + Loc.T("配额维度阶梯探测最后成功档 × 0.7（独立探测，条件与容量阶梯不同）",
                    "Last successful quota-probe tier × 0.7 (separate probe; conditions differ from the capacity ladder)") + "</td>",
            },
            new[]
            {
                "<td>" + Loc.T("TPM 探测建议", "TPM Probe Estimate") + "</td>",
                $"<td class=\"num\">{Loc.F("{0} M token/分", "{0} M token/min", TpmM(a.QuotaTpm))}</td>",
                "<td>" + Loc.T("配额维度阶梯探测最后成功档 × 0.7（独立探测，仅作参考）",
                    "Last successful quota-probe tier × 0.7 (separate probe, reference only)") + "</td>",
            },
            new[]
            {
                "<td>" + Loc.T("并发探测建议", "Concurrency Probe Estimate") + "</td>",
                $"<td class=\"num\">{Loc.F("{0} 路", "{0} streams", Num0(a.QuotaConcurrency))}</td>",
                "<td>" + Loc.T("配额维度阶梯探测最后成功档 × 0.7（独立探测，仅作参考）",
                    "Last successful quota-probe tier × 0.7 (separate probe, reference only)") + "</td>",
            },
        };
        var sb = new StringBuilder();
        sb.Append(Table(new[]
        {
            Loc.T("探测项", "Probe Item"),
            "~" + Loc.T("建议值", "Suggested Value"),
            Loc.T("说明", "Note"),
        }, rows));
        return sb.ToString();
    }

    /// <summary>概念解释与行业参考数据（默认折叠放在报告底部）。</summary>
    private static string ResearchAppendixHtml()
    {
        var sb = new StringBuilder("<details class=\"fold\"><summary>");
        sb.Append(Loc.T("概念解释与行业参考数据（含来源）", "Concepts & Industry Reference Data (with Sources)"))
            .Append("</summary>");
        sb.Append("<h4>").Append(Loc.T("怎么理解这些指标", "How to Read These Metrics")).Append("</h4>");
        sb.Append("<ul class=\"findings\">")
            .Append("<li><b>" + Loc.T("首字等待", "First-token wait") + "</b>：" + Loc.T(
                "从发出请求到看到第一个字的时间；“首字等待 P95”表示 95% 的请求不超过该时间。",
                "Time from sending a request to seeing the first output token; “First-Token Wait P95” means 95% of requests are within this time.") + "</li>")
            .Append("<li><b>" + Loc.T("出字速度", "Streaming speed") + "</b>：" + Loc.T(
                "单条流式回复平均每秒生成的 token 数（token/s）。",
                "Average tokens generated per second in a single streamed response (token/s).") + "</li>")
            .Append("<li><b>RPM / TPM</b>：" + Loc.T(
                "每分钟成功请求数 / 每分钟成功处理的 token 数（输入 + 输出）。",
                "Successful requests per minute / successful tokens processed per minute (input + output).") + "</li>")
            .Append("<li><b>" + Loc.T("并发路数", "Launched concurrency") + "</b>：" + Loc.T(
                "发起测试时同时启动的请求路数；实际同时在途的均值见“平均在途”。",
                "Number of requests launched at the same time; see “Avg In-Flight” for the actual average in flight.") + "</li>")
            .Append("<li><b>" + Loc.T("平均在途", "Avg in-flight") + "</b>：" + Loc.T(
                "测试窗口内同时处于处理中的请求数均值，受单请求时长和完成快慢影响。",
                "Average number of requests simultaneously in flight in the test window, affected by request duration and completion timing.") + "</li>")
            .Append("<li><b>" + Loc.T("缓存命中", "Cache hit") + "</b>：" + Loc.T(
                "重复前缀被缓存后，预填充成本会降低；冷缓存口径每条请求带随机标识、不预热，是保守基线；热缓存口径按各场景内置命中率构造稳定前缀并预热后实测，报告单列实测缓存读取占比。",
                "Cached repeated prefixes reduce prefill cost; the cold-cache mode adds a random marker to every request with no warmup and is a conservative baseline; the warm-cache mode builds and warms a stable prefix at each scenario's built-in hit rate and reports the measured cache-read share separately.") + "</li>")
            .Append("<li><b>" + Loc.T("宣称 RPM / TPM", "Claimed RPM / TPM") + "</b>：" + Loc.T(
                "手工填写的服务商宣称值，或留空时取自 429 报错中的提示数值；只与实测值并列展示，不参与容量折算，也不据此判定真伪。",
                "Manually entered provider claims, or—when blank—numeric hints found in 429 responses; shown alongside measured values only, not used in capacity conversion or truth judgments.") + "</li>")
            .Append("</ul>");

        sb.Append("<h4>").Append(Loc.T("场景体验要求（报告折算采用的参考线）", "Scenario Experience Requirements (Reference Lines Used in This Report)"))
            .Append("</h4>");
        var standardRows = ServiceAssessmentService.DefaultScenarios.Select(sc =>
        {
            var note = ServiceResearchData.NoteFor(sc.Key);
            var sourceText = string.Join("、", note?.SourceIds.Select(SourceShort) ?? Array.Empty<string>());
            return new[]
            {
                $"<td><b>{Esc(sc.Name)}</b></td>",
                $"<td class=\"num\">{Loc.F("{0} / {1} token", "{0} / {1} tokens", Num0(sc.InputTokens), Num0(sc.OutputTokens))}</td>",
                $"<td class=\"num\">{Loc.F("≤ {0:0.#} 秒（95% 请求）", "≤ {0:0.#} s (95% of requests)", sc.TtftSloMs / 1000.0)}</td>",
                $"<td class=\"num\">{Loc.F("≥ {0} token/s", "≥ {0} token/s", Num(sc.TargetStreamTps))}</td>",
                $"<td>{Esc(note?.Basis.Value ?? "—")}</td>",
                $"<td>{Esc(note?.Confidence.Value ?? "—")}</td>",
                $"<td>{Esc(sourceText)}</td>",
            };
        }).ToList();
        sb.Append(Table(new[]
        {
            Loc.T("场景", "Scenario"),
            "~" + Loc.T("典型输入 / 输出", "Typical Input / Output"),
            "~" + Loc.T("首字等待要求", "First-Token Wait Requirement"),
            "~" + Loc.T("出字速度要求", "Streaming Speed Requirement"),
            Loc.T("依据", "Basis"),
            Loc.T("置信度", "Confidence"),
            Loc.T("来源", "Sources"),
        }, standardRows, "scene-table"));

        sb.Append("<h4>").Append(Loc.T("场景内置缓存命中率（热缓存压测口径）", "Built-in Scenario Cache Hit Rates (Warm-Cache Test Basis)")).Append("</h4>");
        var cacheRatioRows = ServiceAssessmentService.DefaultScenarios.Select(sc =>
        {
            var note = ServiceResearchData.CacheNoteFor(sc.Key);
            var sourceText = string.Join(Loc.T("、", ", "), note?.SourceIds.Select(SourceShort) ?? Array.Empty<string>());
            return new[]
            {
                $"<td><b>{Esc(sc.Name)}</b></td>",
                $"<td class=\"num\">{Pct(sc.CacheHitRate * 100, 0)}</td>",
                $"<td>{Esc(note?.Basis.Value ?? "—")}</td>",
                $"<td>{Esc(note?.Confidence.Value ?? "—")}</td>",
                $"<td>{Esc(sourceText)}</td>",
            };
        }).ToList();
        sb.Append(Table(new[]
        {
            Loc.T("场景", "Scenario"),
            "~" + Loc.T("内置命中率", "Built-in Hit Rate"),
            Loc.T("依据", "Basis"),
            Loc.T("置信度", "Confidence"),
            Loc.T("来源", "Sources"),
        }, cacheRatioRows, "scene-table"));
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "命中率为输入 token 中缓存读取的占比（缓存读取 token ÷ 总输入 token），不是“命中请求占比”。热缓存压测按此比例构造稳定前缀并预热，报告再与实测缓存读取占比对照。",
            "Hit rate is the share of input tokens read from cache (cached tokens ÷ total input tokens), not the share of requests that hit. Warm-cache tests build and warm a stable prefix at this rate, and the report compares it with the measured cache-read share."))
            .Append("</p>");

        sb.Append("<h4>").Append(Loc.T("行业公开参考数据", "Public Industry Reference Data")).Append("</h4>");
        var dataRows = ServiceResearchData.Benchmarks.Select(row => new[]
        {
            $"<td><b>{Esc(row.Metric.Value)}</b></td>",
            $"<td>{Esc(row.Condition.Value)}</td>",
            $"<td>{Esc(row.Value.Value)}</td>",
            $"<td>{Esc(SourceShort(row.SourceId))}</td>",
        }).ToList();
        sb.Append(Table(new[]
        {
            Loc.T("指标", "Metric"),
            Loc.T("口径 / 条件", "Scope / Condition"),
            Loc.T("数值 / 观察", "Value / Observation"),
            Loc.T("来源", "Source"),
        }, dataRows, "scene-table"));
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "说明：OpenRouter、Datadog 为公开平台/行业报告；Artificial Analysis 与 tokenusage.dev 为输出速度实测榜单；Agentic 请求的“每次请求”默认指一次模型 API 调用。",
            "Notes: OpenRouter and Datadog are public platform/industry reports; Artificial Analysis and tokenusage.dev are measured output-speed leaderboards; agentic “per request” refers to one model API call unless stated."))
            .Append("</p>");

        sb.Append("<h4>").Append(Loc.T("数据来源", "Sources")).Append("</h4><ul class=\"findings\">");
        foreach (var source in ServiceResearchData.Sources)
        {
            sb.Append("<li><b>").Append(Esc(source.Title)).Append("</b> — ")
                .Append(Esc(source.Publisher)).Append(" · <a href=\"").Append(Esc(source.Url)).Append("\">")
                .Append(Esc(source.Url)).Append("</a><br/><span class=\"tag-muted\">")
                .Append(Esc(source.Note.Value)).Append("</span></li>");
        }
        sb.Append("</ul></details>");
        return sb.ToString();
    }

    /// <summary>宣称 RPM/TPM 与实测对照（Markdown 版本）。</summary>
    private static void AppendClaimVsMeasuredMd(StringBuilder sb, ServiceAssessment a)
    {
        sb.AppendLine(Loc.T("## 三、宣称 RPM / TPM 与实测对照", "## 3. Claimed vs Measured RPM / TPM")).AppendLine();
        sb.AppendLine(Loc.T(
            "> 宣称值优先取手工填写；留空时取 429 报错中出现的数值；仍找不到则显示 —。429 中的数值可能是分组共享或上游配额，归属不确定，仅作提示；短时压测折算的速率受测试窗口影响，不代表长期可持续能力。本表只客观展示数值，不做定性判定。",
            "> Claimed values come from manual entry first; when left blank they are taken from 429 error messages; if still not found, — is shown. Values in 429 messages may reflect a shared-group or upstream quota with uncertain scope and are shown as hints only; short-window extrapolated rates depend on the test window and do not represent long-term sustainable capacity. This table reports values objectively without further qualitative judgment.")).AppendLine();
        sb.AppendLine(Loc.T("### 宣称值", "### Claimed Values")).AppendLine();
        sb.AppendLine(Loc.T("| 指标 | 宣称值 | 来源 |", "| Metric | Claimed Value | Source |"));
        sb.AppendLine("| --- | ---: | --- |");
        sb.AppendLine($"| RPM | {(a.ClaimedRpm is double cr ? Loc.F("{0} 次/分", "{0} req/min", Num0(cr)) : "—")} | {(string.IsNullOrWhiteSpace(a.ClaimedRpmSource) ? "—" : MdText(a.ClaimedRpmSource))} |");
        sb.AppendLine($"| TPM | {(a.ClaimedTpm is double ct ? Loc.F("{0} M token/分", "{0} M token/min", TpmM(ct)) : "—")} | {(string.IsNullOrWhiteSpace(a.ClaimedTpmSource) ? "—" : MdText(a.ClaimedTpmSource))} |");
        sb.AppendLine();
        if (!string.IsNullOrWhiteSpace(a.ClaimedLimitEvidence))
            sb.AppendLine(Loc.F("> 429 报错原文：{0}", "> 429 error message: {0}", MdText(a.ClaimedLimitEvidence))).AppendLine();
        sb.AppendLine(Loc.T("### 实测值（按输入档与并发）", "### Measured Values (by Input Tier and Concurrency)")).AppendLine();
        var rows = BuildMeasuredRows(a);
        if (rows.Count == 0)
        {
            sb.AppendLine(Loc.T("本次没有可展示的实测值。", "No measured values available in this run.")).AppendLine();
            return;
        }
        sb.AppendLine(Loc.T(
            "| 测试条件 | 请求 / 成功 / 429 | 成功请求速率 | 成功 Token 速率 |",
            "| Test Condition | Requests / Success / 429 | Successful Request Rate | Successful Token Rate |"));
        sb.AppendLine("| --- | ---: | ---: | ---: |");
        foreach (var r in rows)
        {
            sb.AppendLine($"| {MdText(r.Condition)}（{MdText(r.Note)}） | {Num0(r.Planned)} / {Num0(r.Success)} / {Num0(r.Throttled)} | {(r.SuccessRpm is double rpm ? Loc.F("{0} 次/分", "{0} req/min", Num0(rpm)) : "—")} | {(r.Tpm is double tpm ? Loc.F("{0} M token/分", "{0} M token/min", TpmM(tpm)) : "—")} |");
        }
        sb.AppendLine();
        sb.AppendLine(Loc.T(
            "> 实测值按该档实际测试时长折算为每分钟；并发路数为发起路数，实际平均在途见“实测体验与资源”章节。429 拒绝的请求不计入成功速率；单次测试窗口较短，折算值不等同于可长期维持的速率。",
            "> Measured values are extrapolated to per-minute from the actual test window. Concurrency is the launched stream count; see the Experience & Resources section for average in-flight. 429-rejected requests are excluded from successful rates; short test windows mean the extrapolated rate is not a long-term sustainable rate.")).AppendLine();
    }

    /// <summary>按输入档列出的实测资源表（Markdown 版本）。</summary>
    private static void AppendBucketResourceTableMd(StringBuilder sb, ServiceAssessment a)
    {
        var buckets = a.Buckets.Where(b => b is not null).ToList();
        if (buckets.Count == 0) return;
        sb.AppendLine(Loc.T("### 分输入档实测资源（按最后健康档）", "### Measured Resources by Input Tier (Last Healthy Tier)")).AppendLine();
        sb.AppendLine(Loc.T(
            "| 测试条件（输入档 · 并发 · 输出上限 · 窗口） | 请求 / 成功 / 429 | 首字等待 P95 | 单流输出 P50 | 实测输入 tok/s | 实测输出 tok/s | 平均在途 |",
            "| Test Condition (tier · concurrency · output cap · window) | Requests / Success / 429 | First-Token Wait P95 | Stream Output P50 | Measured Input tok/s | Measured Output tok/s | Avg In-Flight |"));
        sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var bucket in buckets)
        {
            var level = BucketResourceLevel(bucket);
            if (level is null)
            {
                sb.AppendLine($"| {MdText(bucket.Name)} | — | — | — | — | — | — |");
                continue;
            }
            var condition = Loc.F("{0} · {1} 路并发", "{0} · {1} concurrent streams", bucket.Name, Num0(level.Concurrency))
                + (bucket.MaxTokens > 0 ? Loc.F(" · 输出上限 {0}", " · output cap {0}", Num0(bucket.MaxTokens)) : "")
                + Loc.F(" · 测试窗口 {0:0.#}s · 成功样本 {1}", " · test window {0:0.#}s · successes {1}", level.WallMs / 1000.0, Num0(level.Success));
            var inputTps = level.WallMs > 0 ? level.InputTokens * 1000.0 / level.WallMs : (double?)null;
            var outputTps = level.WallMs > 0 ? level.OutputTokens * 1000.0 / level.WallMs : (double?)null;
            sb.AppendLine($"| {MdText(condition)} | {Num0(level.Planned)} / {Num0(level.Success)} / {Num0(level.Throttled)} | {Num(level.TtftP95)} ms | {Num(level.TpsP50)} tok/s | {Num(inputTps)} | {Num(outputTps)} | {Num(level.AvgInflight)} |");
        }
        sb.AppendLine();
        sb.AppendLine(Loc.T(
            "> 不同输入档、不同并发下的数据不能直接横向比较；每个数值都只对应其“测试条件”列明的输入规模、并发与缓存条件。完整逐档数据见附录。",
            "> Values from different input tiers or concurrency levels cannot be compared directly; each value corresponds only to the input size, concurrency and cache conditions listed in its Test Condition cell. Full per-tier data is in the appendix.")).AppendLine();
    }

    /// <summary>配额探测快照（Markdown 版本，放附录）。</summary>
    private static void AppendQuotaSnapshotMd(StringBuilder sb, ServiceAssessment a)
    {
        if (a.QuotaRpm is null && a.QuotaTpm is null && a.QuotaConcurrency is null)
        {
            sb.AppendLine(Loc.T("> 本次未获取配额探测快照。", "> No quota-probe snapshot was obtained in this run.")).AppendLine();
            return;
        }
        sb.AppendLine(Loc.T("### 配额探测快照（独立探测，仅作参考）", "### Quota Probe Snapshot (Separate Probe, Reference Only)")).AppendLine();
        sb.AppendLine(Loc.T("| 探测项 | 建议值 | 说明 |", "| Probe Item | Suggested Value | Note |"));
        sb.AppendLine("| --- | ---: | --- |");
        sb.AppendLine(Loc.F("| RPM 探测建议 | {0} 次/分 | 配额维度阶梯探测最后成功档 × 0.7（独立探测，条件与容量阶梯不同） |",
            "| RPM Probe Estimate | {0} req/min | Last successful quota-probe tier × 0.7 (separate probe; conditions differ from the capacity ladder) |", Num0(a.QuotaRpm)));
        sb.AppendLine(Loc.F("| TPM 探测建议 | {0} M token/分 | 配额维度阶梯探测最后成功档 × 0.7（独立探测，仅作参考） |",
            "| TPM Probe Estimate | {0} M token/min | Last successful quota-probe tier × 0.7 (separate probe, reference only) |", TpmM(a.QuotaTpm)));
        sb.AppendLine(Loc.F("| 并发探测建议 | {0} 路 | 配额维度阶梯探测最后成功档 × 0.7（独立探测，仅作参考） |",
            "| Concurrency Probe Estimate | {0} streams | Last successful quota-probe tier × 0.7 (separate probe, reference only) |", Num0(a.QuotaConcurrency)));
        sb.AppendLine();
    }

    /// <summary>概念解释与行业参考数据（Markdown 版本，放在报告最底部）。</summary>
    private static void AppendResearchAppendixMd(StringBuilder sb)
    {
        sb.AppendLine(Loc.T("### 概念解释与行业参考数据（含来源）", "### Concepts & Industry Reference Data (with Sources)")).AppendLine();
        sb.AppendLine(Loc.T("### 怎么理解这些指标", "### How to Read These Metrics")).AppendLine();
        sb.AppendLine(Loc.T("- **首字等待**：从发出请求到看到第一个字的时间；“首字等待 P95”表示 95% 的请求不超过该时间。",
            "- **First-token wait**: time from sending a request to seeing the first output token; “First-Token Wait P95” means 95% of requests are within this time."));
        sb.AppendLine(Loc.T("- **出字速度**：单条流式回复平均每秒生成的 token 数（token/s）。",
            "- **Streaming speed**: average tokens generated per second in a single streamed response (token/s)."));
        sb.AppendLine(Loc.T("- **RPM / TPM**：每分钟成功请求数 / 每分钟成功处理的 token 数（输入 + 输出）。",
            "- **RPM / TPM**: successful requests per minute / successful tokens processed per minute (input + output)."));
        sb.AppendLine(Loc.T("- **并发路数**：发起测试时同时启动的请求路数；实际同时在途的均值见“平均在途”。",
            "- **Launched concurrency**: number of requests launched at the same time; see “Avg In-Flight” for the actual average in flight."));
        sb.AppendLine(Loc.T("- **平均在途**：测试窗口内同时处于处理中的请求数均值，受单请求时长和完成快慢影响。",
            "- **Avg in-flight**: average number of requests simultaneously in flight in the test window, affected by request duration and completion timing."));
        sb.AppendLine(Loc.T("- **缓存命中**：重复前缀被缓存后，预填充成本会降低；冷缓存口径每条请求带随机标识、不预热，是保守基线；热缓存口径按各场景内置命中率构造稳定前缀并预热后实测，报告单列实测缓存读取占比。",
            "- **Cache hit**: cached repeated prefixes reduce prefill cost; the cold-cache mode adds a random marker to every request with no warmup and is a conservative baseline; the warm-cache mode builds and warms a stable prefix at each scenario's built-in hit rate and reports the measured cache-read share separately."));
        sb.AppendLine(Loc.T("- **宣称 RPM / TPM**：手工填写的服务商宣称值，或留空时取自 429 报错中的提示数值；只与实测值并列展示，不参与容量折算，也不据此判定真伪。",
            "- **Claimed RPM / TPM**: manually entered provider claims, or—when blank—numeric hints found in 429 responses; shown alongside measured values only, not used in capacity conversion or truth judgments.")).AppendLine();

        sb.AppendLine(Loc.T("### 场景体验要求（报告折算采用的参考线）", "### Scenario Experience Requirements (Reference Lines Used in This Report)")).AppendLine();
        sb.AppendLine(Loc.T(
            "| 场景 | 典型输入 / 输出 | 首字等待要求 | 出字速度要求 | 依据 | 置信度 | 来源 |",
            "| Scenario | Typical Input / Output | First-Token Wait Requirement | Streaming Speed Requirement | Basis | Confidence | Sources |"));
        sb.AppendLine("| --- | ---: | ---: | ---: | --- | --- | --- |");
        foreach (var sc in ServiceAssessmentService.DefaultScenarios)
        {
            var note = ServiceResearchData.NoteFor(sc.Key);
            var sourceText = string.Join(Loc.T("、", ", "), note?.SourceIds.Select(SourceShort) ?? Array.Empty<string>());
            sb.AppendLine($"| {MdText(sc.Name)} | {Num0(sc.InputTokens)} / {Num0(sc.OutputTokens)} token | {Loc.F("≤ {0:0.#} 秒（95% 请求）", "≤ {0:0.#} s (95% of requests)", sc.TtftSloMs / 1000.0)} | {Loc.F("≥ {0} token/s", "≥ {0} token/s", Num(sc.TargetStreamTps))} | {MdText(note?.Basis.Value ?? "—")} | {MdText(note?.Confidence.Value ?? "—")} | {MdText(sourceText)} |");
        }
        sb.AppendLine();

        sb.AppendLine(Loc.T("### 场景内置缓存命中率（热缓存压测口径）", "### Built-in Scenario Cache Hit Rates (Warm-Cache Test Basis)")).AppendLine();
        sb.AppendLine(Loc.T("| 场景 | 内置命中率 | 依据 | 置信度 | 来源 |", "| Scenario | Built-in Hit Rate | Basis | Confidence | Sources |"));
        sb.AppendLine("| --- | ---: | --- | --- | --- |");
        foreach (var sc in ServiceAssessmentService.DefaultScenarios)
        {
            var note = ServiceResearchData.CacheNoteFor(sc.Key);
            var sourceText = string.Join(Loc.T("、", ", "), note?.SourceIds.Select(SourceShort) ?? Array.Empty<string>());
            sb.AppendLine($"| {MdText(sc.Name)} | {Pct(sc.CacheHitRate * 100, 0)} | {MdText(note?.Basis.Value ?? "—")} | {MdText(note?.Confidence.Value ?? "—")} | {MdText(sourceText)} |");
        }
        sb.AppendLine();
        sb.AppendLine(Loc.T(
            "> 命中率为输入 token 中缓存读取的占比（缓存读取 token ÷ 总输入 token），不是“命中请求占比”。热缓存压测按此比例构造稳定前缀并预热，报告再与实测缓存读取占比对照。",
            "> Hit rate is the share of input tokens read from cache (cached tokens ÷ total input tokens), not the share of requests that hit. Warm-cache tests build and warm a stable prefix at this rate, and the report compares it with the measured cache-read share.")).AppendLine();

        sb.AppendLine(Loc.T("### 行业公开参考数据", "### Public Industry Reference Data")).AppendLine();
        sb.AppendLine(Loc.T("| 指标 | 口径 / 条件 | 数值 / 观察 | 来源 |", "| Metric | Scope / Condition | Value / Observation | Source |"));
        sb.AppendLine("| --- | --- | --- | --- |");
        foreach (var row in ServiceResearchData.Benchmarks)
            sb.AppendLine($"| {MdText(row.Metric.Value)} | {MdText(row.Condition.Value)} | {MdText(row.Value.Value)} | {MdText(SourceShort(row.SourceId))} |");
        sb.AppendLine();
        sb.AppendLine(Loc.T(
            "> 说明：OpenRouter、Datadog 为公开平台/行业报告；Artificial Analysis 与 tokenusage.dev 为输出速度实测榜单；Agentic 请求的“每次请求”默认指一次模型 API 调用。",
            "> Notes: OpenRouter and Datadog are public platform/industry reports; Artificial Analysis and tokenusage.dev are measured output-speed leaderboards; agentic “per request” refers to one model API call unless stated.")).AppendLine();

        sb.AppendLine(Loc.T("### 数据来源", "### Sources")).AppendLine();
        foreach (var source in ServiceResearchData.Sources)
            sb.AppendLine($"- **{MdText(source.Title)}** — {MdText(source.Publisher)} · <{source.Url}> — {MdText(source.Note.Value)}");
        sb.AppendLine();
    }

    private static string Card(string label, string value, string unit, string detail)
        => $"<div class=\"card\"><div class=\"k\">{Esc(label)}</div>" +
           $"<div class=\"v\">{Esc(value)}" +
           (value == "—" || string.IsNullOrEmpty(unit) ? "" : $"<small>{Esc(unit)}</small>") +
           $"</div><div class=\"d\">{Esc(detail)}</div></div>";

    private static bool IsNumericCell(string cell)
    {
        var s = cell.TrimStart();
        if (!s.StartsWith("<td", StringComparison.OrdinalIgnoreCase)) return false;
        var end = s.IndexOf('>');
        var openTag = end >= 0 ? s[..end] : s;
        return openTag.Contains("class=\"num\"", StringComparison.Ordinal) ||
               openTag.Contains("class=\"num ", StringComparison.Ordinal);
    }

    private static string Table(string[] headers, IEnumerable<string[]> rows, string tableClass = "")
    {
        var rowList = rows.ToList();
        var numeric = new HashSet<int>();
        var columnCount = Math.Max(headers.Length, rowList.Count == 0 ? 0 : rowList.Max(r => r.Length));
        for (var c = 0; c < columnCount; c++)
        {
            if (c < headers.Length && headers[c].StartsWith("~", StringComparison.Ordinal))
                numeric.Add(c);
            else if (rowList.Count > 0 && rowList.All(r => c < r.Length && IsNumericCell(r[c])))
                numeric.Add(c);
        }

        var cls = tableClass.Length > 0 ? $" class=\"{tableClass}\"" : "";
        var sb = new StringBuilder();
        sb.Append("<div class=\"table-scroll\" tabindex=\"0\"><table").Append(cls).Append("><thead><tr>");
        for (var i = 0; i < headers.Length; i++)
        {
            var h = headers[i];
            var text = h.StartsWith("~", StringComparison.Ordinal) ? h[1..] : h;
            sb.Append(numeric.Contains(i) ? $"<th class=\"num\">{Esc(text)}</th>" : $"<th>{Esc(text)}</th>");
        }
        sb.Append("</tr></thead><tbody>");
        foreach (var row in rowList)
        {
            sb.Append("<tr>");
            for (var c = 0; c < row.Length; c++)
            {
                var cell = row[c];
                sb.Append(cell.TrimStart().StartsWith("<td", StringComparison.OrdinalIgnoreCase)
                    ? cell
                    : numeric.Contains(c) ? $"<td class=\"num\">{cell}</td>" : $"<td>{cell}</td>");
            }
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

    private const string UxScript = """
    <script>
    (function(){
      const dataEl=document.getElementById('ux-data');
      if(!dataEl) return;
      const data=JSON.parse(dataEl.textContent);
      const sSel=document.getElementById('ux-scenario');
      const cSel=document.getElementById('ux-concurrency');
      const note=document.getElementById('ux-selection-note');
      if(!sSel||!cSel||!note) return;
      const setById=(id,text)=>{const el=document.getElementById(id); if(el) el.textContent=text;};
      const scenarioOf=key=>data.scenarios.find(s=>s.key===key);
      const bucketOf=name=>data.buckets.find(b=>b.name===name);
      const fmt=(v,d)=>{ if(v===null||v===undefined||!isFinite(v)) return '—'; return Number(v).toLocaleString('en-US',{maximumFractionDigits:d===undefined?2:d}); };
      const setText=(field,text)=>{document.querySelectorAll('[data-ux="'+field+'"]').forEach(el=>{el.textContent=text;});};
      const setVal=(field,v,unit)=>setText(field, v===null||v===undefined||!isFinite(v) ? '—' : fmt(v)+(unit?' '+unit:''));
      function fillLevels(sc,bucket){
        cSel.innerHTML='';
        const snaps=bucket?bucket.snapshots:[];
        snaps.forEach(sn=>{
          const opt=document.createElement('option');
          opt.value=String(sn.concurrency);
          const q=sc&&sc.qualified!==null&&sc.qualified!==undefined&&Math.abs(sn.concurrency-sc.qualified)<0.001;
          opt.textContent=fmt(sn.concurrency,0)+(q?' ('+data.labels.qualified+')':'');
          cSel.appendChild(opt);
        });
        if(sc&&sc.qualified!==null&&sc.qualified!==undefined) cSel.value=String(sc.qualified);
        if(!cSel.value&&snaps.length) cSel.value=String(snaps[snaps.length-1].concurrency);
      }
      function render(){
        const sc=scenarioOf(sSel.value);
        const bucket=sc?bucketOf(sc.bucket):null;
        const snap=bucket?bucket.snapshots.find(x=>String(x.concurrency)===cSel.value):null;
        if(!sc||!bucket||!snap) return;
        setText('scenarioName',sc.name);
        setText('bucketName',bucket.name);
        setVal('concurrencyLabel',snap.concurrency,'');
        setById('csc-name',sc.name);
        const cscTags=[];
        if(sc.tightest) cscTags.push('<span class="sb-tag tag-tight">'+data.labels.tightest+'</span>');
        if(!sc.matched) cscTags.push('<span class="sb-tag tag-muted">'+data.labels.unverified+'</span>');
        else if(!sc.prefill) cscTags.push('<span class="sb-tag tag-muted">'+data.labels.longInputUntested+'</span>');
        if(sc.low) cscTags.push('<span class="sb-tag tag-warn">'+data.labels.lowConf+'</span>');
        const tagsEl=document.getElementById('csc-tags'); if(tagsEl) tagsEl.innerHTML=cscTags.join('');
        setById('csc-condition','输入档 '+bucket.name+' · 并发 '+fmt(snap.concurrency,0)+' 路 · 首字等待要求 ≤'+(sc.sloMs/1000).toFixed(1).replace(/\.0$/,'')+' 秒 · 出字速度要求 ≥'+sc.targetTps+' tok/s');
        setById('csc-users',sc.matched?fmt(sc.users,0):'—');
        setById('csc-active',sc.matched?fmt(sc.active,0):'—');
        setById('csc-rpm',snap.rpm!==null&&snap.rpm!==undefined&&isFinite(snap.rpm)?fmt(snap.rpm,0):'—');
        setById('csc-tpm',snap.tpm!==null&&snap.tpm!==undefined&&isFinite(snap.tpm)?fmt(snap.tpm/1000000)+' M':'—');
        setById('csc-bottleneck',sc.bottleneck||'—');
        setById('csc-source',sc.source||'—');
        setVal('ttftP50',snap.ttftP50,'ms');
        setVal('ttftP90',snap.ttftP90,'ms');
        setVal('ttftP95',snap.ttftP95,'ms');
        setVal('tpotP50',snap.tpotP50,'ms');
        setVal('tpsP50',snap.tpsP50,'tok/s');
        setVal('tpsP95',snap.tpsP95,'tok/s');
        setText('outputLenCombined',fmt(snap.outputLenP50,0)+' / '+fmt(snap.outputLenP90,0)+' / '+fmt(snap.outputLenP99,0)+' token');
        const errRate=snap.planned>0?100*Math.max(0,snap.planned-snap.success)/snap.planned:0;
        setText('errorRate',fmt(errRate)+'%');
        setText('throttledText',data.labels.times.replace('{0}',fmt(snap.throttled,0)));
        const strict=snap.strict||{};
        document.querySelectorAll('[data-ux-strict]').forEach(cell=>{
          const k=cell.getAttribute('data-ux-strict');
          const v=strict[k];
          cell.textContent=(v===null||v===undefined||!isFinite(v))?'—':fmt(v)+(cell.dataset.unit?' '+cell.dataset.unit:'');
        });
        const noteMap={
          latencyMin:strict.LatencyMin, latencyMax:strict.LatencyMax, latencyStd:strict.LatencyStd,
          ttftMin:strict.TtftMin, ttftMax:strict.TtftMax, ttftStd:strict.TtftStd,
          outputLenP50:snap.outputLenP50, outputLenP90:snap.outputLenP90, outputLenP99:snap.outputLenP99,
          outputLenMax:snap.outputLenMax, outputLenStd:strict.OutputLenStd
        };
        document.querySelectorAll('[data-ux-note]').forEach(el=>{
          const v=noteMap[el.getAttribute('data-ux-note')];
          el.textContent=(v===null||v===undefined||!isFinite(v))?'—':fmt(v,0);
        });
        const p95=snap.ttftP95===null||snap.ttftP95===undefined?null:snap.ttftP95;
        const verdict=p95!==null&&p95<=sc.sloMs?data.labels.sloMet:data.labels.sloOver;
        const statusEl=document.getElementById('csc-status');
        if(statusEl){ statusEl.textContent=verdict; statusEl.className='csc-status '+(p95!==null&&p95<=sc.sloMs?'status-ok':'status-bad'); }
        note.textContent=data.labels.selection
          .replace('{scenario}',sc.name)
          .replace('{bucket}',bucket.name)
          .replace('{streams}',fmt(snap.concurrency,0))
          .replace('{planned}',fmt(snap.planned,0))
          .replace('{success}',fmt(snap.success,0))
          .replace('{failed}',fmt(snap.planned-snap.success,0))
          .replace('{p95}',p95===null?'—':fmt(p95))
          .replace('{verdict}',verdict)
          .replace('{slo}',(sc.sloMs/1000).toFixed(1)+' s');
      }
      sSel.addEventListener('change',function(){
        const sc=scenarioOf(sSel.value);
        fillLevels(sc,sc?bucketOf(sc.bucket):null);
        render();
      });
      cSel.addEventListener('change',render);
      const initial=scenarioOf(sSel.value)||data.scenarios[0];
      if(initial){ sSel.value=initial.key; fillLevels(initial,bucketOf(initial.bucket)); }
      render();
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
        <title>{Esc(title)}</title><style>{ReportStyles.Compose(Css)}</style></head>
        <body><div class="page">{body}
        <div class="footer">{footer}</div>
        </div>{RefineScript}</body></html>
        """;
    }

    private static IReadOnlyList<ScenarioCapacity> ScenariosOf(ServiceAssessment a)
        => a.Scenarios ?? Array.Empty<ScenarioCapacity>();

    /// <summary>按输入档汇总“最后健康档”资源的紧凑概览表（过长内容省略，悬停查看完整文本）。</summary>
    private static string RawOverviewTableHtml(IReadOnlyList<AssessmentBucket> buckets)
    {
        var headers = new[]
        {
            Loc.T("输入档", "Input Tier"),
            Loc.T("测试输入", "Test Input"),
            Loc.T("已测档位", "Tested Tiers"),
            Loc.T("最后健康档 · 条件", "Last Healthy Tier · Condition"),
            Loc.T("请求 / 成功 / 429", "Requests / Success / 429"),
            "RPM",
            "TPM（M token/分）",
            Loc.T("首字等待 P95", "First-Token Wait P95"),
            Loc.T("单流输出", "Stream Output"),
            Loc.T("输入 tok/s", "Input tok/s"),
            Loc.T("输出 tok/s", "Output tok/s"),
            Loc.T("平均在途", "Avg In-Flight"),
            Loc.T("停止原因", "Stop Reason"),
            Loc.T("安全并发", "Safe Concurrency"),
        };
        var widths = new[] { 50, 56, 110, 140, 86, 52, 78, 84, 80, 78, 78, 56, 162, 62 };
        var sb = new StringBuilder("<div class=\"table-scroll\" tabindex=\"0\"><table class=\"scene-table raw-overview-table\"><colgroup>");
        foreach (var w in widths) sb.Append($"<col style=\"width:{w}px\">");
        sb.Append("</colgroup><thead><tr>");
        for (var i = 0; i < headers.Length; i++)
            sb.Append($"<th title=\"{Esc(headers[i])}\">{Esc(headers[i])}</th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var b in buckets)
        {
            var ordered = b.Levels.OrderBy(l => l.Concurrency).ToList();
            var levelsText = ordered.Count == 0
                ? "—"
                : Loc.F("{0} 档（{1}→{2} 路）", "{0} tiers ({1}→{2} streams)",
                    ordered.Count, Num0(ordered[0].Concurrency), Num0(ordered[^1].Concurrency));
            var lv = BucketResourceLevel(b);
            var lastText = lv is null
                ? "—"
                : Loc.F("{0} 路", "{0} streams", Num(lv.Concurrency)) +
                  (b.MaxTokens > 0 ? Loc.F(" · 输出上限 {0}", " · output cap {0}", Num0(b.MaxTokens)) : "") +
                  (lv.WallMs > 0 ? Loc.F(" · 窗口 {0:0.#}s", " · window {0:0.#}s", lv.WallMs / 1000.0) : "");
            var reqText = lv is null ? "—" : $"{Num0(lv.Planned)} / {Num0(lv.Success)} / {Num0(lv.Throttled)}";
            var rpmText = lv?.SuccessRpm is double rpm && rpm > 0 ? Num0(rpm) : "—";
            var tpmText = lv?.Tpm is double tpm ? TpmM(tpm) + " M" : "—";
            var p95Text = lv?.TtftP95 is double p95 ? Num(p95) + " ms" : "—";
            var tpsText = lv?.TpsP50 is double tps ? Num(tps) + " tok/s" : "—";
            var inputTps = lv is null || lv.WallMs <= 0 ? (double?)null : lv.InputTokens * 1000.0 / lv.WallMs;
            var outputTps = lv is null || lv.WallMs <= 0 ? (double?)null : lv.OutputTokens * 1000.0 / lv.WallMs;
            var inflightText = lv?.AvgInflight is double inf ? Num(inf) : "—";
            var stopText = string.IsNullOrWhiteSpace(b.StopReason) ? "—" : b.StopReason;
            if (b.LowConfidence && !string.IsNullOrWhiteSpace(b.ConfidenceNote))
                stopText += Loc.T(" · ", " · ") + b.ConfidenceNote;
            var safeText = Loc.F("{0} 路", "{0} streams", Num0(b.SafeConcurrency));
            var cells = new[]
            {
                b.Name + (b.LowConfidence ? Loc.T("（低置信）", " (low confidence)") : ""),
                Num0(b.InputTokens), levelsText, lastText, reqText, rpmText, tpmText, p95Text, tpsText,
                Num(inputTps), Num(outputTps), inflightText, stopText, safeText,
            };
            sb.Append("<tr>");
            for (var i = 0; i < cells.Length; i++)
            {
                var cls = i is 0 or 2 or 3 or 12 ? "" : " class=\"num\"";
                var inner = i == 0 ? $"<b>{Esc(cells[i])}</b>" : Esc(cells[i]);
                sb.Append($"<td{cls} title=\"{Esc(cells[i])}\">{inner}</td>");
            }
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table></div>");
        return sb.ToString();
    }

    /// <summary>单个输入档的逐档明细表（固定列宽，单行省略，悬停显示完整内容）。</summary>
    private static string LadderTable(IReadOnlyList<AssessmentLevelSnapshot> snapshots)
    {
        var headers = new[]
        {
            Loc.T("并发", "Concurrency"),
            Loc.T("请求 / 成功", "Requests / Success"),
            Loc.T("成功率", "Success Rate"),
            "429",
            Loc.T("首字等待 P95", "First-Token Wait P95"),
            Loc.T("首字等待达标占比", "First-Token Wait Within Target Rate"),
            Loc.T("单流 TPS P50", "Single-Stream TPS P50"),
            Loc.T("输出长度 P50 / P90 / P99", "Output Length P50 / P90 / P99"),
            Loc.T("单流速度变化", "Single-Stream Speed Change"),
            Loc.T("平均在途", "Avg In-Flight"),
            Loc.T("判定", "Verdict"),
            Loc.T("说明", "Note"),
        };
        var widths = new[] { 52, 80, 60, 44, 94, 98, 88, 108, 82, 62, 104, 312 };
        var sb = new StringBuilder("<div class=\"table-scroll\" tabindex=\"0\"><table class=\"ladder-table\"><colgroup>");
        foreach (var w in widths) sb.Append($"<col style=\"width:{w}px\">");
        sb.Append("</colgroup><thead><tr>");
        for (var i = 0; i < headers.Length; i++)
            sb.Append($"<th title=\"{Esc(headers[i])}\">{Esc(headers[i])}</th>");
        sb.Append("</tr></thead><tbody>");
        foreach (var x in snapshots)
        {
            var note = PlainVerdict(x.Verdict) +
                (string.IsNullOrWhiteSpace(x.ErrorSummary) ? "" : Loc.T("；", "; ") + x.ErrorSummary) +
                (string.IsNullOrWhiteSpace(x.ThrottleDetail) ? "" : Loc.T("（", " (") + x.ThrottleDetail + Loc.T("）", ")")) +
                (string.IsNullOrWhiteSpace(x.RetryNote) ? "" : Loc.T("；", "; ") + x.RetryNote);
            var concText = Num0(x.Concurrency) + (x.IsSelected ? Loc.T(" · 选用", " · Selected") : "");
            var cells = new[]
            {
                concText,
                $"{Num0(x.Planned)} / {Num0(x.Success)}",
                Pct(x.SuccessRate, 1),
                Num0(x.Throttled),
                Num(x.TtftP95) + " ms",
                Pct(x.GoodRate, 1),
                Num(x.TpsP50) + " tok/s",
                $"{Num(x.OutputLenP50)} / {Num(x.OutputLenP90)} / {Num(x.OutputLenP99)}",
                SignedPct(x.TpsChangePct),
                Num(x.AvgInflight),
                x.Health,
                note,
            };
            sb.Append("<tr>");
            for (var i = 0; i < cells.Length; i++)
            {
                var cls = i is 10 or 11 ? "" : " class=\"num\"";
                var inner = i == 0 ? $"<b>{Esc(cells[i])}</b>" : Esc(cells[i]);
                sb.Append($"<td{cls} title=\"{Esc(cells[i])}\">{inner}</td>");
            }
            sb.Append("</tr>");
        }
        sb.Append("</tbody></table></div>");
        return sb.ToString();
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
            $"<td><b>{Esc(b.Name)}</b>" +
            (b.LowConfidence ? "<br><span class=\"tag-warn\">" + Loc.T("低置信 · 建议复测", "Low confidence · Re-test") + "</span>" : "") +
            "<br><span class=\"tag-muted\">" +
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
            $"<td class=\"num\">{Loc.F("{0} M token/分", "{0} M token/min", TpmM(b.SafeTpm))}</td>",
            $"<td class=\"num\">{Esc(b.FirstFailure is null ? Loc.T("未触发", "Not triggered") : Loc.F("{0} 路", "{0} streams", b.FirstFailure.Concurrency))}</td>",
            $"<td class=\"num\">{Esc(b.SustainedFailure is null ? Loc.T("未触发", "Not triggered") : Loc.F("{0} 路", "{0} streams", b.SustainedFailure.Concurrency))}</td>",
            $"<td>{Esc(string.IsNullOrWhiteSpace(b.StopReason) ? "—" : b.StopReason)}" +
            (b.LowConfidence && !string.IsNullOrWhiteSpace(b.ConfidenceNote)
                ? "<br><span class=\"tag-warn\">" + Esc(b.ConfidenceNote) + "</span>"
                : "") + "</td>",
        });
        sb.Append(Table(
            new[]
            {
                Loc.T("输入档", "Input Bucket"),
                "~" + Loc.T("最后健康并发", "Last Healthy Concurrency"),
                "~" + Loc.T("安全并发", "Safe Concurrency"),
                "~" + Loc.T("安全 RPM", "Safe RPM"),
                "~" + Loc.T("安全 TPM", "Safe TPM"),
                "~" + Loc.T("首个失败", "First Failure"),
                "~" + Loc.T("持续失败", "Sustained Failure"),
                Loc.T("停止原因", "Stop Reason"),
            },
            rows, "scene-table"));
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "最后健康并发 = 未出现 429/错误且成功率 ≥99% 的最高档；安全并发 = 最后健康档 × 0.7；首错档只用于定位边界，持续失败档用于判断实际不可用点。 此表只反映限流/成功率，不含场景首字等待体验要求；可服务人数按各场景自己的体验达标档折算，见第三章「场景容量与可服务人数」。",
            "Last healthy concurrency = highest tier with no 429/errors and a success rate ≥99%; safe concurrency = last healthy tier × 0.7; the first-failure tier only marks the boundary, while the sustained-failure tier identifies the practical unavailability point. This table covers throttling/success only and excludes scenario first-token wait experience requirements; serviceable user counts use each scenario's own experience-qualified tier (see Section 3, Scenario Capacity & Serviceable Users)."))
            .Append("</p>");
        if (a.Buckets.Any(b => b.LowConfidence))
        {
            sb.Append("<p class=\"note-line\">").Append(Loc.T(
                "标注“低置信”的输入档是在低并发下因小样本偶发 429 提前终止（仅少数请求被拒），不代表该输入档真实容量上限；对应场景人数仅作参考，未参与最紧场景与首要瓶颈判定，建议复测。",
                "Buckets marked “Low confidence” stopped early at low concurrency on a small-sample sporadic 429 (only a few requests rejected) and do not represent the input bucket's true capacity ceiling; the affected scenario user counts are for reference only, are excluded from the tightest-scenario and primary-bottleneck selection, and re-testing is recommended."))
                .Append("</p>");
        }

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
                    "~" + Loc.T("可服务注册人数", "Serviceable Registered Users"),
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

    /// <summary>第三章：场景容量与可服务人数（按场景列出人数、当前瓶颈与达到目标需提升的指标）。</summary>
    private static string SceneCapacitySection(ServiceAssessment a, IReadOnlyList<ScenarioCapacity> scenarios)
    {
        var sb = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("三、场景容量与可服务人数", "3. Scenario Capacity & Serviceable Users"))
            .Append("</h2>");
        if (scenarios.Count == 0)
        {
            sb.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次评估未提供人员场景画像，暂无场景容量折算。",
                    "This assessment did not provide a user scenario profile, so no scenario capacity estimates are available."))
                .Append("</p></div>");
            return sb.ToString();
        }

        var ConcLabel = Loc.T("并发", "Concurrency");

        string FmtReq(string kind, double v) => kind switch
        {
            "conc" => PlainNum(v) + Loc.T(" 路", " streams"),
            "rpm" => PlainNum(v) + Loc.T(" 次/分", " req/min"),
            "tpm" => TpmMT(v),
            "in" or "out" => TargetTps(v),
            _ => Num(v),
        };

        string FmtLimit(string kind, double v) => kind switch
        {
            "conc" => PlainNum(v) + Loc.T(" 路", " streams"),
            "rpm" => PlainNum(v) + Loc.T(" 次/分", " req/min"),
            "tpm" => TpmMT(v),
            "in" or "out" => Num0(v) + " tok/s",
            _ => Num(v),
        };

        string TargetHtml(ScenarioCapacity s)
        {
            if (!s.BucketMatched) return "—";
            var bands = a.TargetBands is { Count: > 0 } ? a.TargetBands : new[] { 100, 500, 1000, 2000 };
            var reqRpm = s.RequiredRpmPerRegistered;
            var reqTpm = s.RequiredTpmPerRegistered;
            var reqConc = s.RequiredConcurrencyPerRegistered;
            var reqIn = reqRpm * s.Scenario.InputTokens / 60.0;
            var reqOut = reqRpm * s.Scenario.OutputTokens / 60.0;
            var metrics = new (string Key, string Name, double? Limit, double Req)[]
            {
                ("conc", ConcLabel, s.ConcurrencyLimit, reqConc),
                ("rpm", "RPM", s.RpmLimit, reqRpm),
                ("tpm", "TPM", s.TpmLimit, reqTpm),
                ("in", "prefill", s.PrefillLimit, reqIn),
                ("out", "decode", s.DecodeLimit, reqOut),
            };
            var html = new StringBuilder();
            foreach (var t in bands)
            {
                var fails = metrics
                    .Where(m => m.Limit is double lim && lim > 0 && m.Req > 0 && t * m.Req / lim > 1.0001)
                    .OrderByDescending(m => t * m.Req / (m.Limit ?? 1))
                    .ToList();
                if (fails.Count == 0)
                {
                    html.Append("<div class=\"need-line\"><span class=\"need-tier\">").Append(Num0(t))
                        .Append("</span> <span class=\"need-ok\">✓</span></div>");
                    continue;
                }
                var groups = new List<string>();
                if (fails.Any(m => m.Key == "conc"))
                    groups.Add(ConcLabel + " " + FmtReq("conc", t * reqConc));
                if (fails.Any(m => m.Key == "rpm"))
                    groups.Add("RPM " + FmtReq("rpm", t * reqRpm));
                var sides = new List<string>();
                if (fails.Any(m => m.Key == "in"))
                    sides.Add($"prefill ≥ {TargetTps(t * reqIn)}");
                if (fails.Any(m => m.Key == "out"))
                    sides.Add($"decode ≥ {TargetTps(t * reqOut)}");
                if (fails.Any(m => m.Key == "tpm"))
                {
                    var txt = "TPM " + TpmMT(t * reqTpm);
                    if (sides.Count > 0) txt += "（" + string.Join(Loc.T("、", ", "), sides) + "）";
                    groups.Add(txt);
                }
                else if (sides.Count > 0)
                {
                    groups.Add(string.Join(Loc.T("、", ", "), sides));
                }
                var tips = new List<string>();
                foreach (var m in fails.OrderBy(m => Array.FindIndex(metrics, x => x.Key == m.Key)))
                {
                    if (m.Limit is not double lim) continue;
                    tips.Add($"{m.Name} {FmtLimit(m.Key, lim)} → {FmtReq(m.Key, t * m.Req)}");
                }
                var title = Loc.F("目标 {0} 人：{1}", "Target {0} users: {1}", Num0(t), string.Join(Loc.T("；", "; "), tips));
                html.Append("<div class=\"need-line\" title=\"").Append(Esc(title))
                    .Append("\"><span class=\"need-tier\">").Append(Num0(t)).Append("</span> ")
                    .Append(Esc(string.Join(Loc.T("、", ", "), groups))).Append("</div>");
            }
            return html.ToString();
        }

        string BottleneckHtml(ScenarioCapacity s)
        {
            if (!s.BucketMatched)
                return Loc.T("数据不足", "Insufficient data") + "<br><span class=\"tag-muted\">" + Loc.T("长输入未测", "Long input untested") + "</span>";
            var b = s.Bottleneck ?? "";
            var key = b switch
            {
                "并发" or "Concurrency" => "conc",
                "RPM" => "rpm",
                "TPM" => "tpm",
                "prefill 输入" or "Prefill Input" => "in",
                "解码 输出" or "Decode Output" => "out",
                _ => "",
            };
            var label = key switch
            {
                "conc" => ConcLabel,
                "rpm" => "RPM",
                "tpm" => "TPM",
                "in" => "prefill",
                "out" => "decode",
                _ => string.IsNullOrWhiteSpace(b) ? "—" : b,
            };
            var limits = new List<string>();
            void AddLimit(string k, string nm, double? lim)
            {
                if (lim is double v && v > 0) limits.Add(nm + " " + FmtLimit(k, v));
            }
            AddLimit("conc", ConcLabel, s.ConcurrencyLimit);
            AddLimit("rpm", "RPM", s.RpmLimit);
            AddLimit("tpm", "TPM", s.TpmLimit);
            AddLimit("in", "prefill", s.PrefillLimit);
            AddLimit("out", "decode", s.DecodeLimit);
            var tip = Loc.T("当前安全限额（×0.7）：", "Current safety limits (×0.7): ") + string.Join(Loc.T("；", "; "), limits);
            var val = key switch
            {
                "conc" => s.ConcurrencyLimit is double v && v > 0 ? FmtLimit("conc", v) : "",
                "rpm" => s.RpmLimit is double v && v > 0 ? FmtLimit("rpm", v) : "",
                "tpm" => s.TpmLimit is double v && v > 0 ? FmtLimit("tpm", v) : "",
                "in" => s.PrefillLimit is double v && v > 0 ? FmtLimit("in", v) : "",
                "out" => s.DecodeLimit is double v && v > 0 ? FmtLimit("out", v) : "",
                _ => "",
            };
            var txt = string.IsNullOrEmpty(val) ? $"<b>{Esc(label)}</b>" : $"<b>{Esc(label)}</b> · {Esc(val)}";
            if (!s.PrefillMatched && key != "in")
                txt += " <span class=\"tag-muted\">" + Loc.T("长输入未测", "Long input untested") + "</span>";
            return $"<span title=\"{Esc(tip)}\">{txt}</span>";
        }

        var rows = scenarios.Select(s => new[]
        {
            $"<td><b>{Esc(ScenarioName(s))}</b>" +
            (string.IsNullOrWhiteSpace(s.Scenario.Key) ? "" : $"<br><span class=\"tag-muted\">{Esc(s.Scenario.Key)}</span>") + "</td>",
            $"<td>{(s.BucketMatched
                ? $"<b>{Esc(s.BucketName)}</b><br><span class=\"tag-muted\">" +
                  (s.TtftSloMet && s.SloLevelConcurrency is int qc
                      ? Loc.F("{0} 路体验达标档", "{0}-stream experience-qualified tier", Num0(qc))
                      : Loc.T("无合格档", "No qualifying tier")) + "</span>" +
                  (s.LowConfidence
                      ? "<br><span class=\"tag-warn\">" + Loc.T("低置信 · 未参与最紧判定", "Low confidence · excluded from tightest") + "</span>"
                      : "")
                : "<span class=\"tag-muted\">" + Loc.T("未验证", "Not verified") + "</span>")}</td>",
            $"<td class=\"num\">{(s.BucketMatched ? $"<strong>{Cust(s.MaxRegisteredUsers)}</strong> / {Cust(s.MaxActiveUsers)}" : "—")}<br><span class=\"tag-muted\">{Loc.T("注册 / 活跃", "Registered / Active")}</span></td>",
            $"<td>{BottleneckHtml(s)}</td>",
            $"<td class=\"need-cell\">{TargetHtml(s)}</td>",
        });
        sb.Append(Table(new[]
        {
            Loc.T("场景", "Scenario"),
            Loc.T("匹配档", "Matched Tier"),
            "~" + Loc.T("可服务人数（注册 / 活跃）", "Serviceable Users (Reg / Active)"),
            Loc.T("当前瓶颈（安全限额）", "Current Bottleneck (Safety Limit)"),
            Loc.T("达到目标需提升指标", "Required Targets"),
        }, rows, "scene-table capacity-table"));

        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "可服务人数：先在各场景匹配输入档中取“无 429/错误、成功率 ≥99%、首字等待 P95 ≤ 场景容忍上限、单流 TPS 达标”的最高合格档（×0.7），再对 RPM、TPM、并发、prefill、decode 五项上限取最小。达到目标列保留英文术语：RPM 为每分钟请求数；TPM 为所需总 token/分（输入+输出），括号内标注仍不足的 decode（输出侧）/ prefill（输入侧）；列出的是达到该目标人数所需的最小安全容量（已含 ×0.7 安全系数），同一目标下列出的指标需要同时提升到达标，未列出的指标已满足该目标；悬停可查看当前安全限额与目标所需数值。完整公式与假设见下方折叠明细及附录。",
            "Serviceable users: in each scenario's matched input tier, take the highest qualifying tier (no 429/errors, ≥99% success, first-token wait P95 within the scenario tolerance, target single-stream TPS) × 0.7, then take the minimum across the five limits (RPM, TPM, concurrency, prefill, decode). The target requirements keep the English terms: RPM is requests per minute; TPM is required total tokens/min (input + output), with decode (output side) / prefill (input side) in parentheses when still insufficient. Listed values are the minimum safe capacity required to reach that target (including the ×0.7 safety factor); all listed metrics must be raised together, and unlisted metrics already suffice. Hover to see current safety limits vs target requirements. See the fold below and the appendix for full formulas and assumptions."))
            .Append("</p>");

        // 注册 / 活跃 / 并发换算提示
        var sample = scenarios.FirstOrDefault(s => s.Scenario.Key == "chat" && s.BucketMatched)
                     ?? scenarios.FirstOrDefault(s => s.BucketMatched);
        var hint = new StringBuilder();
        hint.Append(Loc.T("注册用户 × 忙时活跃比例 = 忙时活跃用户；活跃用户 → 并发 = 人均请求频率 × 峰值系数 × 平均请求时长 ÷ 60；并发安全限额 = 体验达标档并发 × 0.7。",
            "Registered users × peak-hour active ratio = peak-hour active users; active users → concurrency = per-user request rate × peak factor × average request duration ÷ 60; concurrency safety limit = experience-qualified tier concurrency × 0.7. "));
        if (sample is not null)
        {
            var perActive = sample.Scenario.ActiveUserRpm * sample.Scenario.PeakFactor * sample.Scenario.AvgRequestSeconds / 60.0;
            var activeRounded = Cust(sample.MaxActiveUsers);
            hint.Append(Loc.F("例：{0} {1} × {2} = {3} 活跃；{4} × {5} × {6} × {7} ÷ 60 ≈ {8} 路；{9} 路达标档 × 0.7 = {10} 路。",
                "Example: {0} {1} × {2} = {3} active; {4} × {5} × {6} × {7} ÷ 60 ≈ {8} streams; {9}-stream qualified tier × 0.7 = {10} streams.",
                ScenarioName(sample), Cust(sample.MaxRegisteredUsers), Num(sample.Scenario.ActiveRatio), activeRounded,
                activeRounded, Num(sample.Scenario.ActiveUserRpm), Num(sample.Scenario.PeakFactor), Num(sample.Scenario.AvgRequestSeconds),
                Num(sample.MaxActiveUsers * perActive), Num0(sample.SloLevelConcurrency ?? 0),
                Num(sample.SloLevelConcurrency is int qc0 ? qc0 * 0.7 : sample.ConcurrencyLimit)));
        }
        sb.Append("<div class=\"soft-note\"><b>").Append(Esc(Loc.T("注册 / 活跃 / 并发怎么换算：", "How registered, active and concurrency relate: ")))
            .Append("</b>").Append(Esc(hint.ToString())).Append("</div>");
        sb.Append("<p class=\"note-line\">")
            .Append(Loc.T("该结果是偏保守的体验达标规划值，不是纯吞吐极限；各场景体验标准、依据与保守性说明见附录「口径、边界与公式」。",
                "These results are conservative experience-qualified planning estimates, not a raw throughput ceiling; see the appendix “Methodology, Boundaries & Formulas” for per-scenario standards, sources and conservative assumptions."))
            .Append("</p>");

        var detailRows = scenarios.Select(s =>
        {
            var effectiveRpm = s.Scenario.ActiveUserRpm * a.UsageIntensityFactor;
            return new[]
            {
                $"<td><b>{Esc(ScenarioName(s))}</b></td>",
                $"<td class=\"num\">{Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)}</td>",
                $"<td class=\"num\">{Num(s.Scenario.AvgRequestSeconds)} s</td>",
                $"<td class=\"num\">{Num(s.Scenario.ActiveUserRpm)} / {Num(effectiveRpm)}</td>",
                $"<td class=\"num\">{Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)}</td>",
                $"<td class=\"num\">{Num0(effectiveRpm * 8 * 60)}</td>",
                $"<td class=\"num\">{Num0(s.RequiredTpmPerRegistered)}</td>",
                $"<td class=\"num\">{Num(s.RequiredConcurrencyPerRegistered)}</td>",
                $"<td class=\"num\">{(s.MeasuredAvgInputTokens is double mai ? Num0(mai) : "—")}</td>",
                $"<td>{(s.PrefillMatched ? Loc.T("匹配", "Matched") : "<span class=\"tag-muted\">" + Loc.T("未匹配", "Not matched") + "</span>")}</td>",
            };
        });
        sb.Append("<details class=\"fold\"><summary>").Append(Loc.T("场景假设与折算明细", "Scenario Assumptions & Conversion Details")).Append("</summary>");
        sb.Append(Table(new[]
        {
            Loc.T("场景", "Scenario"),
            "~" + Loc.T("输入 / 输出", "Input / Output"),
            "~" + Loc.T("请求时长", "Request Duration"),
            "~" + Loc.T("活跃 RPM（基准 / 强度后）", "Active RPM (Base / Adjusted)"),
            "~α / β",
            "~" + Loc.T("≈活跃请求/日", "≈Active Requests/Day"),
            "~" + Loc.T("每注册用户 TPM", "TPM per Registered User"),
            "~" + Loc.T("每注册用户并发", "Concurrency per Registered User"),
            "~" + Loc.T("匹配档实测平均输入", "Measured Avg Input in Matched Tier"),
            Loc.T("prefill", "prefill"),
        }, detailRows, "scene-table"));
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "场景是业务假设，不是逐场景实测；“≈活跃请求/日”按 8 小时工作制折算。prefill 仅在场景输入与匹配档实际平均输入接近时参与折算，未匹配场景只用 RPM、TPM、并发、decode 四项。",
            "Scenarios are business assumptions, not per-scenario measurements; “≈Active Requests/Day” assumes an 8-hour workday. Prefill is included only when the scenario input is close to the actual average input of the matched tier; unmatched scenarios use only RPM, TPM, concurrency and decode."))
            .Append("</p></details>");

        if (a.WarmCache && scenarios.Any(s => s.BucketMatched))
        {
            var cacheRows = scenarios.Where(s => s.BucketMatched).Select(s => new[]
            {
                $"<td><b>{Esc(ScenarioName(s))}</b></td>",
                $"<td class=\"num\">{Pct(s.CacheHitRatePreset is double p ? p * 100 : null, 0)}</td>",
                $"<td class=\"num\">{Pct(s.CacheHitRateMeasured is double m ? m * 100 : null, 1)}</td>",
                $"<td>{Esc(CacheStatusText(s.CacheHitRateMeasured))}</td>",
            }).ToList();
            sb.Append("<details class=\"fold\"><summary>").Append(Loc.T("热缓存命中率：内置比例与实测对照", "Warm Cache Hit Rate: Built-in vs. Measured")).Append("</summary>");
            sb.Append(Table(new[]
            {
                Loc.T("场景", "Scenario"),
                "~" + Loc.T("内置命中率", "Built-in Hit Rate"),
                "~" + Loc.T("实测缓存读取占比", "Measured Cache Read Share"),
                Loc.T("状态", "Status"),
            }, cacheRows, "scene-table"));
            sb.Append("<p class=\"note-line\">")
                .Append(Loc.T("命中率为输入 token 中缓存读取的占比；热缓存压测按场景内置命中率构造稳定前缀并预热，实测值取自匹配输入档的体验达标档。",
                    "Hit rate is the share of input tokens read from cache; warm-cache tests build and warm a stable prefix at each scenario's built-in rate, and measured values come from the experience-qualified tier of the matched input tier."))
                .Append(Loc.F("折算时缓存读取按 {0:0.0}× 计入 prefill；渠道未返回缓存字段或实测为 0 时按未命中保守处理。只折算 prefill，若瓶颈是并发、decode 或 RPM，缓存不会增加可服务人数。",
                    "In conversion, cache reads count as {0:0.0}× prefill; when the channel reports no cache fields or measured reads are 0, cache misses are assumed conservatively. Only prefill is adjusted; if the bottleneck is concurrency, decode or RPM, caching does not increase serviceable users.",
                    a.CacheReadCost))
                .Append("</p></details>");
        }

        if (a.BottleneckDetail is { } bd)
        {
            sb.Append("<details class=\"fold\"><summary>").Append(Loc.T("最紧场景瓶颈与提升建议", "Tightest Scenario: Bottleneck & Recommendations")).Append("</summary>");
            sb.Append("<div class=\"cards\">")
                .Append(Card(Loc.T("瓶颈类型", "Bottleneck Type"), bd.Kind, "", bd.Source))
                .Append(Card(Loc.T("当前", "Current"), bd.CurrentValue, bd.Unit,
                    Loc.T("本次评估的约束值", "Constraint value in this assessment")))
                .Append(Card(Loc.T("建议目标", "Suggested Target"), bd.SuggestedTarget, "",
                    Loc.T("目标人数需要达到的容量", "Capacity required to reach the target users")))
                .Append("</div>");
            sb.Append($"<p><b>{Loc.T("提升后预期：", "Expected After Improvement:")}</b>{Esc(bd.ExpectedEffect)}</p>");
            sb.Append($"<p><b>{Loc.T("怎么提升：", "How to Improve:")}</b>{Esc(bd.Action)}</p>");
            sb.Append("<p class=\"note-line\">")
                .Append(Loc.T("提升到建议目标后，实际可服务人数仍受其他上限约束；以上为线性近似。",
                    "Even after reaching the suggested target, actual serviceable users remain constrained by other limits; the above is a linear approximation."))
                .Append("</p></details>");
        }
        sb.Append("</div>");
        return sb.ToString();
    }

    /// <summary>场景体验标准（首字等待 P95 容忍上限）的设定依据，用于报告中解释保守口径。</summary>
    private static string SloStandardBasis(string key)
        => ServiceResearchData.NoteFor(key)?.Basis.Value ?? Loc.T("按业务体验偏好配置", "Configured from business experience preference");

    private static string SloStandardSource => Loc.T(
        "主要依据：2026-12-29 Artificial Analysis 榜单 194 个模型输出速度（P10 66.2 / 中位 120.4 / P75 176.5 tok/s，≥60 占 91%）、tokenusage.dev 每日输出速度实测（快模型 110–240 tok/s）、MLPerf Inference Rules 的 Interactive 档位（约 25–66.7 tok/s）、Nielsen Norman Group 响应时间阈值、599 名代码补全从业者调研（arXiv:2301.03846）及 Redis 流式交互实践。各场景统一采用 60 tok/s 作为基本流畅门槛（非 Flash 模型也可达标）；完整数据与来源链接见附录「概念解释与行业参考数据」；以上为体验假设，可按实际业务调整。",
        "Main references: Artificial Analysis models leaderboard fetched 2026-12-29 (194 models; P10 66.2 / median 120.4 / P75 176.5 tok/s; 91% ≥60), tokenusage.dev daily output-speed measurements (fast models 110–240 tok/s), MLPerf Inference Rules Interactive tiers (~25–66.7 tok/s), Nielsen Norman Group response-time limits, a 599-practitioner code-completion survey (arXiv:2301.03846) and Redis streaming guidance. All scenarios use 60 tok/s as the basic fluid-reading threshold so non-Flash models can also qualify; full data and source links are in the appendix “Concepts & Industry Reference Data”; these are experience assumptions and can be adjusted to each business.");

    /// <summary>报告末尾的“口径、边界与公式”：所有定义、体验要求、公式、样本限制集中出现一次。</summary>
    private static string ScopeSection(ServiceAssessment a, IReadOnlyList<ScenarioCapacity> scenarios)
    {
        var sb = new StringBuilder();
        sb.Append("<div class=\"cards\">")
            .Append(Card(Loc.T("测试负载", "Test Load"), string.IsNullOrWhiteSpace(a.TestLoadName) ? Loc.T("未记录", "Not recorded") : a.TestLoadName, "",
                Loc.F("约 {0} 输入 / {1} 输出上限；只用于测量服务能力", "≈ {0} input / {1} output cap; used only to measure service capability",
                    Num0(a.TestInputTokens), Num0(a.TestMaxTokens))))
            .Append(Card(Loc.T("缓存口径", "Cache Mode"), ShortCacheMode(a.CacheMode), "",
                a.WarmCache
                    ? Loc.F("按各场景内置命中率构造稳定前缀并预热，实测缓存读取；内置比例：{0}；折算时缓存读取按 {1:0.0}× 计 prefill",
                        "Built and warmed a stable prefix at each scenario's built-in hit rate and measured cache reads; built-in rates: {0}; cache reads count as {1:0.0}× prefill in conversion",
                        BuiltInCacheRatioSummary(), a.CacheReadCost)
                    : Loc.T("未开启缓存：每条请求随机 nonce、不预热，结果为冷缓存保守基线",
                        "Cache disabled: each request carries a random nonce with no warmup; results are a conservative cold-cache baseline")))
            .Append(Card(Loc.T("使用强度", "Usage Intensity"), Loc.T("自动三档", "Auto (3 levels)"), "",
                Loc.T("轻量 0.6× / 日常 1.0× / 重度 2.0×；不需要手动选择", "Light 0.6× / Daily 1.0× / Heavy 2.0×; no manual selection needed")))
            .Append(Card(Loc.T("达到目标需提升指标", "Required Targets"), Loc.T("目标所需容量", "Required capacity"), "",
                Loc.T("列出达到目标人数所需的最小安全容量（含 ×0.7）；同一目标下列出的指标需同时提升，未列出表示已满足", "Lists the minimum safe capacity required to reach the target (including ×0.7); all listed metrics must be raised together, and unlisted metrics already suffice")))
            .Append("</div>");

        sb.Append("<h3>").Append(Loc.T("5.1 折算公式与体验口径", "5.1 Conversion Formulas & Experience Basis")).Append("</h3>");
        sb.Append("<ul class=\"findings\">" +
                  "<li><b>" + Loc.T("每注册用户 RPM", "RPM per Registered User") + "</b> = " +
                  Loc.T("活跃人均 RPM × 使用强度倍率（轻量 0.6× / 日常 1.0× / 重度 2.0×）× 忙时活跃比例 α × 峰值系数 β。",
                        "Active RPM per user × usage intensity factor (Light 0.6× / Daily 1.0× / Heavy 2.0×) × peak-hour active ratio α × peak factor β.") + "</li>" +
                  "<li><b>" + Loc.T("每注册用户 TPM / 并发", "TPM / Concurrency per Registered User") + "</b> " +
                  Loc.T("由该 RPM 与单请求输入/输出 token、平均请求时长推导。",
                        "is derived from that RPM together with per-request input/output tokens and average request duration.") + "</li>" +
                  "<li><b>" + Loc.T("体验达标档", "Experience-Qualified Tier") + "</b>：" +
                  Loc.T("在每个场景匹配的输入档内，取满足“无 429/错误、成功率 ≥99%、首字等待 P95 ≤ 该场景首字等待容忍上限、单流 TPS P50 ≥ 目标速度”的最高档；人数折算使用该档 × 0.7。",
                        "within each scenario's matched input tier, take the highest tier meeting no 429/errors, ≥99% success, first-token wait P95 ≤ the scenario's tolerance, and single-stream TPS P50 ≥ target speed; user conversion uses that tier × 0.7.") + "</li>" +
                  "<li><b>" + Loc.T("可服务人数", "Serviceable Users") + "</b> = " +
                  Loc.T("内部按 RPM、TPM、并发、prefill、decode 五项上限取最小；展示时保留 RPM、TPM、prefill、decode 等英文术语，括号中标注仍不足的输出侧 decode / 输入侧 prefill。",
                        "internally the minimum of the five limits: RPM, TPM, concurrency, prefill and decode; the report keeps the English terms RPM, TPM, prefill and decode and notes insufficient output-side decode / input-side prefill in parentheses.") + "</li>" +
                  "<li><b>" + Loc.T("约束性质与阶段口径", "Constraint Types & Stage Basis") + "</b>：" +
                  Loc.T("RPM、TPM 通常来自供应商配额（配额型）；并发安全值来自体验达标档 × 0.7 的规划值，部分供应商也可能设置显式并发限制；prefill（首 Token 之前处理输入）与 decode（首 Token 之后持续生成输出）均为实测服务能力上限（实测吞吐 × 0.7），不是供应商可直接配置的配额，提升依赖扩容实例/GPU、推理优化、换更快模型或降低输入输出负载。TTFT（首字等待）= 排队 + prefill + 首个输出 token；单流 TPS / 出字速度反映单请求 decode 快慢，decode 输出容量反映整个服务的总输出吞吐。",
                        "RPM and TPM usually come from provider quotas; the concurrency safety value is a planning value from the experience-qualified tier × 0.7, and some providers may impose an explicit concurrency limit. prefill (processing input before the first token) and decode (generating output after the first token) are measured service capacity limits (measured throughput × 0.7), not quotas a provider can configure directly; improving them depends on adding instances/GPUs, inference optimization, a faster model, or lower input/output load. TTFT (first-token wait) = queuing + prefill + first output token; single-stream TPS / streaming speed reflects per-request decode speed, while decode output capacity reflects aggregate output throughput of the service.") + "</li>" +
                  "<li><b>" + Loc.T("宣称 RPM / TPM", "Claimed RPM / TPM") + "</b>：" +
                  Loc.T("手工填写的服务商宣称值优先，留空时取 429 报错中的数值，仍无则显示 —；只与实测值并列展示，不参与容量折算，也不据以判定真伪。429 中的数值可能是分组共享或上游总额度，归属不确定；短时压测折算的速率受测试窗口影响，不能直接当作长期可持续能力。",
                        "provider claims entered manually take priority; when blank, numeric hints in 429 responses are used; if still unavailable, — is shown. They are displayed alongside measured values only, are not used in capacity conversion, and are not used to judge truthfulness. Values in 429 messages may reflect a shared-group or upstream quota with uncertain scope; short-window extrapolated rates are not long-term sustainable capacity.") + "</li>" +
                  "<li><b>" + Loc.T("最紧场景", "Tightest Scenario") + "</b>：" +
                  Loc.T("自动取日常强度下可服务注册人数最少的已验证场景（匹配输入档因小样本偶发 429 提前终止的低置信场景不参与）；目标列列出达到目标人数所需的最小安全容量（含 ×0.7），未列出的指标表示已满足。",
                        "automatically the verified scenario with the fewest serviceable registered users at Daily intensity (scenarios whose matched input tier stopped early on a small-sample sporadic 429 are low-confidence and excluded); target requirements list the minimum safe capacity required to reach each target (including ×0.7), and unlisted metrics already suffice.") + "</li>" +
                  "<li><b>" + Loc.T("阶梯观测口径", "Ladder Observation Basis") + "</b>：" +
                  Loc.T("阶梯表中的“首字等待达标占比”统一按 2,000 ms 观察口径展示；“单流速度变化”以该输入档最低可用样本档位为基准；“最后健康档”只按无 429/错误且成功率 ≥99% 判定，含首字等待体验的达标档见第三章「场景容量与可服务人数」。",
                        "the ladder table's “First-Token Wait Within Target Rate” uses a uniform 2,000 ms observation basis; “Single-Stream Speed Change” is based on the lowest usable sample tier of that input tier; “Last Healthy Tier” only checks no 429/errors and ≥99% success, while the first-token wait experience-qualified tier is in Section 3, Scenario Capacity & Serviceable Users.") + "</li>" +
                  "</ul>");
        if (!string.IsNullOrWhiteSpace(a.SafeConcurrencyBasis))
            sb.Append("<p class=\"note-line\"><b>").Append(Loc.T("主档吞吐安全并发口径：", "Main-tier throughput safe concurrency: "))
                .Append("</b>").Append(Esc(a.SafeConcurrencyBasis)).Append("</p>");

        sb.Append("<h3>").Append(Loc.T("5.2 体验标准与保守性说明", "5.2 Experience Standards & Conservative Basis")).Append("</h3>");
        sb.Append("<p class=\"note-line\">").Append(Loc.T(
            "本报告给出的是<strong>偏保守的体验达标规划容量</strong>，不是纯吞吐极限：先用各场景首字等待 P95 体验门槛淘汰不达标档位，再在合格档基础上乘 0.7 安全系数；因此人数可能明显低于只看“不限流/成功率”的乐观口径，但更接近用户实际可感知的可用容量。",
            "This report provides a <strong>conservative experience-qualified planning capacity</strong>, not a raw throughput ceiling: tiers failing each scenario's first-token wait P95 threshold are excluded first, then the qualified tier is multiplied by a 0.7 safety factor. User counts may therefore be notably lower than an optimistic “no throttling / success rate only” view, but are closer to capacity users can actually experience.")).Append("</p>");
        var experienceScenarios = scenarios
            .GroupBy(x => x.Scenario.Key)
            .Select(g => g.First())
            .ToList();
        var standardRows = experienceScenarios.Select(sc => new[]
        {
            $"<td><b>{Esc(ScenarioName(sc))}</b></td>",
            $"<td class=\"num\">{sc.Scenario.TtftSloMs / 1000.0:0.#} s</td>",
            $"<td class=\"num\">{Num(sc.Scenario.TargetStreamTps)} tok/s</td>",
            $"<td>{Esc(SloStandardBasis(sc.Scenario.Key))}</td>",
        }).ToList();
        if (standardRows.Count == 0)
        {
            standardRows = ServiceAssessmentService.DefaultScenarios.Select(sc => new[]
            {
                $"<td><b>{Esc(sc.Name)}</b></td>",
                $"<td class=\"num\">{sc.TtftSloMs / 1000.0:0.#} s</td>",
                $"<td class=\"num\">{Num(sc.TargetStreamTps)} tok/s</td>",
                $"<td>{Esc(SloStandardBasis(sc.Key))}</td>",
            }).ToList();
        }
        sb.Append(Table(new[]
        {
            Loc.T("场景", "Scenario"), "~" + Loc.T("首字等待 P95 上限", "First-Token Wait P95 Tolerance"),
            "~" + Loc.T("目标单流速度", "Target Single-Stream Speed"), Loc.T("设定依据", "Basis"),
        }, standardRows));
        sb.Append("<p class=\"note-line\">").Append(Esc(SloStandardSource)).Append("</p>");
        sb.Append("<ul class=\"findings\">" +
            "<li><b>" + Loc.T("分位而非均值", "Percentile, Not Average") + "</b>：" +
            Loc.T("采用 首字等待 P95，要求 95% 的成功请求满足体验阈值；均值/中位数达标但尾部严重卡顿的档位会被淘汰。",
                "First-token wait P95 requires 95% of successful requests to meet the experience threshold; tiers with acceptable means/medians but severe tail latency are excluded.") + "</li>" +
            "<li><b>" + Loc.T("多条件同时满足", "All Gates Must Pass") + "</b>：" +
            Loc.T("无 429/错误、成功率 ≥99%、首字等待 P95 达标、单流 TPS P50 达标，任一不满足即整档不用。",
                "No 429/errors, success rate ≥99%, first-token wait P95 within tolerance and single-stream TPS P50 at or above target—failing any one disqualifies the entire tier.") + "</li>" +
            "<li><b>" + Loc.T("再乘 0.7 安全系数", "Additional 0.7 Safety Factor") + "</b>：" +
            Loc.T("合格档的并发、RPM、TPM、prefill、decode 能力均按 70% 折算，为突发、重试与上游抖动留出余量。",
                "The qualified tier's concurrency, RPM, TPM, prefill and decode capacities are scaled to 70%, leaving headroom for bursts, retries and upstream jitter.") + "</li>" +
            "<li><b>" + Loc.T("输入档不硬套", "No Forced Input-Tier Substitution") + "</b>：" +
            Loc.T("场景只采用同量级输入档；不匹配或落在档位中点时标为“未验证”，不拿小上下文成绩外推大上下文；样本不足也会提示仅供参考。",
                "Scenarios use only same-scale input tiers; unmatched scenarios or exact midpoint cases are marked “not verified” instead of extrapolating small-context results; small samples are flagged as reference only.") + "</li>" +
            "<li><b>" + Loc.T("缓存只减 prefill", "Cache Only Relieves Prefill") + "</b>：" +
            Loc.T("冷缓存口径不做缓存折算；热缓存口径按实测缓存读取调整 prefill 压力。若瓶颈是 RPM、并发或 decode，缓存不会增加可服务人数。",
                "The cold-cache mode applies no cache conversion; the warm-cache mode adjusts prefill pressure by the measured cache reads. If the bottleneck is RPM, concurrency or decode, caching does not increase serviceable users.") + "</li>" +
            "<li><b>" + Loc.T("因此", "Therefore") + "</b>：" +
            Loc.T("报告人数是偏保守的规划基线，适合容量评估与预算/扩容决策；极限压测或放宽体验要求后可能服务更多人，但不代表稳定体验承诺。",
                "Reported user counts are a conservative planning baseline for capacity assessment and budget/scaling decisions; extreme load or a relaxed experience requirement may serve more users, but that is not a stable experience commitment.") + "</li>" +
            "</ul>");
        sb.Append("<h3>").Append(Loc.T("5.3 测试条件与边界", "5.3 Test Conditions & Limitations")).Append("</h3>");
        sb.Append("<p>").Append(Esc(string.IsNullOrWhiteSpace(a.TestConditions) ? "—" : a.TestConditions)).Append("</p>");
        if (!string.IsNullOrWhiteSpace(a.Warning))
            sb.Append("<div class=\"soft-note\"><b>").Append(Loc.T("需要注意：", "Note:"))
                .Append("</b>").Append(Esc(a.Warning)).Append("</div>");
        sb.Append("<ul class=\"findings\">")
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
            .Append("</ul>");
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

    /// <summary>
    /// 最紧场景候选：匹配输入档因小样本偶发 429 提前终止（低置信）的场景不参与；
    /// 若全部场景都是低置信，则退回全部已验证场景，避免无结论。
    /// </summary>
    private static List<ScenarioCapacity> TightestPool(IEnumerable<ScenarioCapacity> matched)
    {
        var list = matched.ToList();
        var trusted = list.Where(s => !s.LowConfidence).ToList();
        return trusted.Count > 0 ? trusted : list;
    }

    /// <summary>场景首字等待要求与采用的合格档，便于报告核对人数为何下降。</summary>
    private static string SloText(ScenarioCapacity s)
    {
        var slo = $"{s.TtftSloMs / 1000.0:0.#} s";
        if (!s.BucketMatched) return "—";
        if (!s.TtftSloMet) return slo + Loc.T(" · 无合格档", " · no qualifying tier");
        return s.SloLevelConcurrency is int c
            ? slo + Loc.F(" · {0} 路档", " · {0}-stream tier", c)
            : slo;
    }

    private static string ScenarioNote(ScenarioCapacity s)
        => string.IsNullOrWhiteSpace(s.Bottleneck) ? "—" : s.Bottleneck;

    /// <summary>根据实测输入/输出流量占比，给出 prefill 与 decode 谁先紧的方向性说明。</summary>
    private static string BottleneckReading(ServiceAssessment a)
    {
        var primary = TightestPool(ScenariosOf(a).Where(s => s.BucketMatched))
            .OrderBy(s => s.MaxRegisteredUsers)
            .ThenBy(s => s.Scenario.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        var inputTps = primary?.MeasuredInputTps ?? a.MeasuredInputTps;
        var outputTps = primary?.MeasuredOutputTps ?? a.MeasuredOutputTps;
        var sb = new StringBuilder();
        if (primary is not null)
        {
            sb.Append(Loc.F("按最紧场景「{0}」的体验达标档（{1}{2}）：",
                "For the tightest scenario \"{0}\" at its experience-qualified tier ({1}{2}): ",
                ScenarioName(primary), primary.BucketName,
                primary.SloLevelConcurrency is int lc ? Loc.F(" {0} 路", " {0} streams", lc) : ""));
        }

        if (inputTps is double iv && outputTps is double ov && iv + ov > 0)
        {
            var inputShare = iv / (iv + ov);
            if (inputShare >= 0.5)
            {
                sb.Append(Loc.F(
                    "实测输入 {0} tok/s，占 token 流量的 {1}；输入侧消化了更多 token，输入较长的场景里 prefill 通常更早逼近容量上限，表现为首字等待变慢、排队上升。",
                    "measured input {0} tok/s, {1} of the token traffic; the input side consumed more tokens, so in input-heavy scenarios prefill usually approaches the capacity limit earlier, manifesting as slower first-token wait and growing queues.",
                    Num(iv), Pct(inputShare * 100, 1)));
            }
            else
            {
                sb.Append(Loc.F(
                    "实测输出 {0} tok/s，占 token 流量的 {1}；输出侧消化了更多 token，长输出场景里 decode 通常更早逼近容量上限，表现为单流生成速率下降或请求长时间占用。",
                    "measured output {0} tok/s, {1} of the token traffic; the output side consumed more tokens, so in long-output scenarios decode usually approaches the capacity limit earlier, manifesting as lower single-stream generation speed or long-held requests.",
                    Num(ov), Pct((1 - inputShare) * 100, 1)));
            }
        }
        else
        {
            sb.Append(Loc.T(
                "输入 / 输出 tok/s 至少缺一项，无法从流量占比直接判断 prefill 与 decode 谁先紧；请结合场景瓶颈列与实测 TPM 一起观察。",
                "At least one of input / output tok/s is missing, so it is not possible to tell directly from traffic share whether prefill or decode is the tighter constraint; review it together with the scenario bottleneck column and measured TPM."));
        }

        var inflight = primary?.MeasuredAvgInflight ?? a.AvgInflight;
        var safeConc = primary?.SloSafeConcurrency ?? a.SafeConcurrency;
        if (inflight is double inf && safeConc > 0 && inf >= safeConc * 0.9)
            sb.Append(Loc.F(
                " 平均在途 {0} 路，已达到或超过该场景体验要求下的安全并发 {1} 路，此时并发更可能是先触顶的约束，排队会直接抬高首字等待与请求时长。",
                " Average in-flight {0} streams, at or above the scenario's experience-requirement-safe concurrency of {1} streams; concurrency is more likely the first constraint to hit its ceiling here, and queuing directly increases first-token wait and request duration.",
                Num(inf), Num0(safeConc)));
        else if (inflight is double inflight2)
            sb.Append(Loc.F(
                " 平均在途 {0} 路，低于该场景体验要求下的安全并发 {1} 路，并发尚未吃满，先紧的约束更可能来自 token 流量或配额。",
                " Average in-flight {0} streams, below the scenario's experience-requirement-safe concurrency of {1} streams; concurrency is not saturated, so the tighter constraint is more likely token traffic or quota.",
                Num(inflight2), Num0(safeConc)));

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
        var concludedMatched = scenarios
            .Where(s => s.BucketMatched)
            .OrderBy(s => s.MaxRegisteredUsers)
            .ThenBy(s => s.Scenario.Key, StringComparer.Ordinal)
            .ToList();
        var concludedPool = TightestPool(concludedMatched)
            .OrderBy(s => s.MaxRegisteredUsers)
            .ThenBy(s => s.Scenario.Key, StringComparer.Ordinal)
            .ToList();
        var concludedPositive = concludedPool.Where(s => s.MaxRegisteredUsers > 0).ToList();
        var concludedWorst = concludedPool.FirstOrDefault();
        static string HeadPeople(double value) => value > 0 && value < 1 ? "<1" : value.ToString("N0", CultureInfo.InvariantCulture);
        var concludedRange = concludedPositive.Count == 0
            ? "—"
            : (Math.Abs(concludedPositive[^1].MaxRegisteredUsers - concludedPositive[0].MaxRegisteredUsers) < 0.5
                ? HeadPeople(concludedPositive[0].MaxRegisteredUsers)
                : $"{HeadPeople(concludedPositive[0].MaxRegisteredUsers)}–{HeadPeople(concludedPositive[^1].MaxRegisteredUsers)}");
        var concludedWorstSlo = concludedWorst is null ? "—" : $"≤{concludedWorst.TtftSloMs / 1000.0:0.#}s";
        conclusion.Append("<div class=\"scenario-grid\">");
        foreach (var s in scenarios)
        {
            var isTight = concludedWorst is not null && string.Equals(s.Scenario.Key, concludedWorst.Scenario.Key, StringComparison.OrdinalIgnoreCase) && s.BucketMatched;
            var cls = "scenario-box" + (isTight ? " is-tightest" : "") + (!s.BucketMatched ? " is-unverified" : "");
            var tags = new StringBuilder();
            if (isTight) tags.Append("<span class=\"sb-tag tag-tight\">").Append(Loc.T("最紧场景", "Tightest")).Append("</span>");
            if (!s.BucketMatched) tags.Append("<span class=\"sb-tag tag-muted\">").Append(Loc.T("未验证", "Not verified")).Append("</span>");
            else if (!s.PrefillMatched) tags.Append("<span class=\"sb-tag tag-muted\">").Append(Loc.T("长输入未测", "Long input untested")).Append("</span>");
            if (s.LowConfidence) tags.Append("<span class=\"sb-tag tag-warn\">").Append(Loc.T("低置信", "Low confidence")).Append("</span>");
            var sourceMeta = s.BucketMatched && !string.IsNullOrWhiteSpace(s.BottleneckSource)
                ? Loc.T(" · ", " · ") + $"<b>{Esc(s.BottleneckSource)}</b>" : "";
            conclusion.Append($"<div class=\"{cls}\"><div class=\"sb-head\"><span class=\"sb-name\">{Esc(ScenarioName(s))}</span><span class=\"sb-tags\">{tags}</span></div>")
                .Append("<div class=\"sb-users\"><div class=\"sb-u\"><span class=\"sb-lbl\">")
                .Append(Loc.T("可服务注册用户", "Serviceable Registered Users"))
                .Append($"</span><b>{(s.BucketMatched ? Cust(s.MaxRegisteredUsers) : "—")}</b></div><div class=\"sb-div\"></div>")
                .Append("<div class=\"sb-u\"><span class=\"sb-lbl\">")
                .Append(Loc.T("忙时活跃用户", "Peak-Hour Active Users"))
                .Append($"</span><b>{(s.BucketMatched ? Cust(s.MaxActiveUsers) : "—")}</b></div></div>")
                .Append($"<div class=\"sb-meta\">{Loc.T("瓶颈：", "Bottleneck: ")}<b>{Esc(string.IsNullOrWhiteSpace(s.Bottleneck) ? "—" : s.Bottleneck)}</b>{sourceMeta}</div></div>");
        }
        conclusion.Append("</div>");
        var targetInfo = a.TargetUsers > 0
            ? Loc.F("目标 {0} 人", "target {0} users", Num0(a.TargetUsers))
            : Loc.T("目标自动档位（100 / 500 / 1000 / 2000 人）", "automatic target tiers (100 / 500 / 1000 / 2000 users)");
        conclusion.Append("<p class=\"note-line\">").Append(Loc.F(
            "{0}；使用强度「{1}」（×{2:0.0}）；缓存口径：{3}。人数按注册用户口径，括号内为忙时活跃人数；完整公式、体验要求与边界见附录。",
            "{0}; usage intensity “{1}” (×{2:0.0}); cache mode: {3}. Counts use registered users, with peak-hour active users in parentheses; see the appendix for formulas, experience requirements and boundaries.",
            targetInfo, Esc(a.UsageIntensity), a.UsageIntensityFactor, Esc(CacheModeDisplay(a.CacheMode))))
            .Append("</p>");
        if (a.ClaimedRpm is not null || a.ClaimedTpm is not null)
        {
            var claimSources = new[] { a.ClaimedRpmSource, a.ClaimedTpmSource }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            conclusion.Append("<p class=\"note-line\"><b>")
                .Append(Loc.T("宣称 RPM / TPM：", "Claimed RPM / TPM: "))
                .Append("</b>").Append(Esc(ClaimedLimitText(a)));
            if (claimSources.Count > 0)
                conclusion.Append(Loc.T("（来源：", " (source: "))
                    .Append(Esc(string.Join(Loc.T("、", ", "), claimSources))).Append("）");
            conclusion.Append(Loc.T("；仅作对照，不参与容量折算。",
                "; shown for comparison only and not used in capacity calculations."))
                .Append("</p>");
        }
        if (scenarios.Count == 0)
        {
            conclusion.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次评估未提供人员场景画像，因此不展示可服务人数。",
                    "This assessment did not provide a user scenario profile, so serviceable user counts are not shown."))
                .Append("</p>");
        }
        // 用户体验：按场景 × 并发查看，不再把单个主档快照当作全体用户体验
        var uxScenarios = scenarios
            .Where(s => s.BucketMatched && a.Buckets.Any(b => b.Name == s.BucketName && b.Snapshots.Count > 0))
            .ToList();
        var uxPrimary = TightestPool(uxScenarios)
            .OrderBy(s => s.MaxRegisteredUsers)
            .ThenBy(s => s.Scenario.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        var uxInitialBucket = uxPrimary is null
            ? null
            : a.Buckets.FirstOrDefault(b => b.Name == uxPrimary.BucketName && b.Snapshots.Count > 0);
        var uxInitialSnapshots = uxInitialBucket?.Snapshots ?? Array.Empty<AssessmentLevelSnapshot>();
        var uxInitialSnap = uxPrimary?.SloLevelConcurrency is int initConc
            ? uxInitialSnapshots.FirstOrDefault(x => Math.Abs(x.Concurrency - initConc) < 0.001)
            : null;
        uxInitialSnap ??= uxInitialSnapshots.OrderBy(x => x.Concurrency).LastOrDefault();
        var uxHasSelector = uxScenarios.Count > 0 && uxInitialBucket is not null && uxInitialSnap is not null;
        double? UxOf(Func<AssessmentLevelSnapshot, double?> get, double? fallback)
            => uxHasSelector && uxInitialSnap is not null ? get(uxInitialSnap) : fallback;
        var uxTtftP50 = UxOf(x => x.TtftP50, a.TtftP50);
        var uxTtftP90 = UxOf(x => x.TtftP90, a.TtftP90);
        var uxTtftP95 = UxOf(x => x.TtftP95, a.TtftP95);
        var uxTpotP50 = UxOf(x => x.TpotP50, a.TpotP50);
        var uxTpsP50 = UxOf(x => x.TpsP50, a.SingleStreamTpsP50);
        var uxTpsP95 = UxOf(x => x.TpsP95, a.SingleStreamTpsP95);
        var uxOutP50 = UxOf(x => x.OutputLenP50, a.OutputLenP50);
        var uxOutP90 = UxOf(x => x.OutputLenP90, a.OutputLenP90);
        var uxOutP99 = UxOf(x => x.OutputLenP99, a.OutputLenP99);
        var uxOutMax = UxOf(x => x.OutputLenMax, a.OutputLenMax);
        var uxMeasuredConc = uxHasSelector && uxInitialSnap is not null ? uxInitialSnap.Concurrency : a.MeasuredConcurrency;
        var uxErrorRate = uxHasSelector && uxInitialSnap is not null
            ? (uxInitialSnap.Planned > 0
                ? 100.0 * Math.Max(0, uxInitialSnap.Planned - uxInitialSnap.Success) / uxInitialSnap.Planned
                : 0)
            : a.ErrorRate;
        var uxThrottled = uxHasSelector && uxInitialSnap is not null ? uxInitialSnap.Throttled : a.Throttled;
        var uxStrict = uxHasSelector && uxInitialSnap is not null ? uxInitialSnap.Strict : a.Strict;

        var ttftP50 = Explain(a, new[] { "首字等待 P50", "首字等待", "首TokenP50" },
            Loc.T("首字等待更慢：排队或 prefill 更久，交互体感变差，长上下文和高并发时更明显。",
                  "Slower first-token wait: longer queuing or prefill makes interaction feel worse, more noticeably with long contexts and high concurrency."),
            Loc.T("首字等待更快；但过低也可能来自极短输入或缓存命中，需结合输入规模解读。",
                  "Faster first-token wait; however, very low values may come from extremely short inputs or cache hits, so interpret together with input size."));
        var ttftP95 = Explain(a, new[] { "首字等待 P95", "首TokenP95" },
            Loc.T("长尾等待明显：少量用户会明显感到卡顿，常见于排队、重试或突发流量。",
                  "Noticeable tail latency: a few users experience clear stutters, typically from queuing, retries or traffic bursts."),
            Loc.T("长尾更收敛：整体体验更稳定，少数慢请求的影响更小。",
                  "Tighter tail: overall experience is more stable and a few slow requests matter less."));
        var tpotP50 = Explain(a, new[] { "出字间隔 P50", "出字间隔", "TPOT P50", "TPOT", "每Token间隔" },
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

        string UxNum(double? value, string unit)
            => value is double d && double.IsFinite(d)
                ? $"{Num(d)}{(unit.Length > 0 ? " " + unit : "")}"
                : "—";
        string UxCell(string field, string text) => $"<td class=\"num\" data-ux=\"{field}\">{text}</td>";
        string StrictCell(string field, double? value, string unit)
            => $"<td class=\"num\" data-ux-strict=\"{field}\" data-unit=\"{unit}\">{UxNum(value, unit)}</td>";
        var concLabel = $"<span data-ux=\"concurrencyLabel\">{Num(uxMeasuredConc)}</span>";
        var uxRows = new[]
        {
            new[]
            {
                "<td><b>首字等待 P50</b><br><span class=\"tag-muted\">" + Loc.T("首字等待中位时延", "Median first-token wait") + "</span></td>",
                UxCell("ttftP50", UxNum(uxTtftP50, "ms")),
                $"<td>{Esc(ttftP50.High)}</td>",
                $"<td>{Esc(ttftP50.Low)}</td>",
            },
            new[]
            {
                "<td><b>首字等待 P90</b><br><span class=\"tag-muted\">" + Loc.T("首字等待尾延迟", "Common production tail first-token wait") + "</span></td>",
                UxCell("ttftP90", UxNum(uxTtftP90, "ms")),
                $"<td>{Esc(ttftP95.High)}</td>",
                $"<td>{Esc(ttftP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>首字等待 P95</b><br><span class=\"tag-muted\">" + Loc.T("首字等待长尾时延", "Long-tail first-token wait") + "</span></td>",
                UxCell("ttftP95", UxNum(uxTtftP95, "ms")),
                $"<td>{Esc(ttftP95.High)}</td>",
                $"<td>{Esc(ttftP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>出字间隔 P50</b><br><span class=\"tag-muted\">" + Loc.T("每输出 token 间隔", "Time per output token") + "</span></td>",
                UxCell("tpotP50", UxNum(uxTpotP50, "ms")),
                $"<td>{Esc(tpotP50.High)}</td>",
                $"<td>{Esc(tpotP50.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("单流 TPS P50", "Single-Stream TPS P50") + "</b><br><span class=\"tag-muted\">" +
                Loc.F("在 {0} 路并发下测得的单请求生成速率", "Per-request generation rate measured at {0} concurrent streams", concLabel) + "</span></td>",
                UxCell("tpsP50", UxNum(uxTpsP50, "tok/s")),
                $"<td>{Esc(tpsP50.High)}</td>",
                $"<td>{Esc(tpsP50.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("单流 TPS P95", "Single-Stream TPS P95") + "</b><br><span class=\"tag-muted\">" +
                Loc.F("在 {0} 路并发下的单请求生成速率长尾", "Long-tail per-request generation rate at {0} concurrent streams", concLabel) + "</span></td>",
                UxCell("tpsP95", UxNum(uxTpsP95, "tok/s")),
                $"<td>{Esc(tpsP95.High)}</td>",
                $"<td>{Esc(tpsP95.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("输出长度 P50 / P90 / P99", "Output Length P50 / P90 / P99") + "</b><br><span class=\"tag-muted\">" +
                Loc.T("成功请求的输出 token 分布", "Output token distribution of successful requests") + "</span></td>",
                UxCell("outputLenCombined", $"{Num0(uxOutP50)} / {Num0(uxOutP90)} / {Num0(uxOutP99)} token"),
                $"<td>{Esc(Loc.T("输出越长，长回答越耗时，也更容易放大高并发下的等待。", "Longer outputs take longer and amplify waiting under high concurrency."))}</td>",
                $"<td>{Esc(Loc.T("输出较短，回答更快结束。", "Shorter outputs finish sooner."))}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("错误率", "Error Rate") + "</b><br><span class=\"tag-muted\">" + Loc.T("失败请求占比", "Share of failed requests") + "</span></td>",
                UxCell("errorRate", Pct(uxErrorRate)),
                $"<td>{Esc(errRate.High)}</td>",
                $"<td>{Esc(errRate.Low)}</td>",
            },
            new[]
            {
                "<td><b>" + Loc.T("429 限流", "429 Throttling") + "</b><br><span class=\"tag-muted\">" + Loc.T("被拒绝的请求次数", "Number of rejected requests") + "</span></td>",
                UxCell("throttledText", Loc.F("{0} 次", "{0} times", Num0(uxThrottled))),
                $"<td>{Esc(throttled.High)}</td>",
                $"<td>{Esc(throttled.Low)}</td>",
            },
        };

        var uxSection = new StringBuilder("<h3>")
            .Append(Loc.T("2.1 实测体验（按场景 × 并发）", "2.1 Measured Experience (Scenario × Concurrency)"))
            .Append("</h3>");
        if (uxHasSelector)
        {
            var scenarioOptions = new StringBuilder();
            foreach (var s in uxScenarios)
            {
                var selected = uxPrimary is not null && s.Scenario.Key == uxPrimary.Scenario.Key ? " selected" : "";
                scenarioOptions.Append($"<option value=\"{Esc(s.Scenario.Key)}\"{selected}>{Esc(ScenarioName(s))}</option>");
            }
            var concOptions = new StringBuilder();
            foreach (var x in uxInitialSnapshots.OrderBy(x => x.Concurrency))
            {
                var selected = uxInitialSnap is not null && Math.Abs(x.Concurrency - uxInitialSnap.Concurrency) < 0.001 ? " selected" : "";
                var qualified = uxPrimary?.SloLevelConcurrency is int qc && Math.Abs(x.Concurrency - qc) < 0.001
                    ? Loc.T("（体验达标档）", " (experience-qualified)") : "";
                concOptions.Append($"<option value=\"{x.Concurrency.ToString("0.###", Inv)}\"{selected}>{Num0(x.Concurrency)}{qualified}</option>");
            }
            uxSection.Append("<div class=\"ux-controls\">")
                .Append("<label>").Append(Esc(Loc.T("场景", "Scenario"))).Append("<select id=\"ux-scenario\">")
                .Append(scenarioOptions).Append("</select></label>")
                .Append("<label>").Append(Esc(Loc.T("并发路数", "Concurrency"))).Append("<select id=\"ux-concurrency\">")
                .Append(concOptions).Append("</select></label>")
                .Append("</div>");
        }
        var uxInitialVerdict = uxHasSelector && uxInitialSnap?.TtftP95 is double initP95 && uxPrimary is not null
            ? (initP95 <= uxPrimary.TtftSloMs ? Loc.T("达标", "within target") : Loc.T("未达标", "over target"))
            : "";
        var uxSelectionText = uxHasSelector && uxPrimary is not null && uxInitialSnap is not null
            ? Loc.F(
                "当前查看：场景 {0} · 输入档 {1} · 并发 {2} 路 · 请求 {3} / 成功 {4} / 失败 {5} · 首字等待 P95 {6} ms（目标 {7:0.#}s，{8}）",
                "Viewing: scenario {0} · input tier {1} · {2} concurrent streams · {3} requests / {4} succeeded / {5} failed · First-Token Wait P95 {6} ms (target {7:0.#}s, {8})",
                ScenarioName(uxPrimary), uxInitialBucket!.Name, Num0(uxInitialSnap.Concurrency),
                Num0(uxInitialSnap.Planned), Num0(uxInitialSnap.Success), Num0(uxInitialSnap.Planned - uxInitialSnap.Success),
                Num(uxInitialSnap.TtftP95), uxPrimary.TtftSloMs / 1000.0, uxInitialVerdict)
            : "";
        var uxInitialLevel = uxInitialBucket?.Levels.FirstOrDefault(l =>
            uxInitialSnap is not null && Math.Abs(l.Concurrency - uxInitialSnap.Concurrency) < 0.001);
        if (uxHasSelector && uxPrimary is not null && uxInitialSnap is not null)
        {
            var tagsHtml = new StringBuilder();
            if (uxPrimary.BucketMatched && TightestPool(uxScenarios).Any(x => string.Equals(x.Scenario.Key, uxPrimary.Scenario.Key, StringComparison.OrdinalIgnoreCase)))
                tagsHtml.Append("<span class=\"sb-tag tag-tight\">").Append(Loc.T("最紧场景", "Tightest")).Append("</span>");
            if (!uxPrimary.BucketMatched) tagsHtml.Append("<span class=\"sb-tag tag-muted\">").Append(Loc.T("未验证", "Not verified")).Append("</span>");
            else if (!uxPrimary.PrefillMatched) tagsHtml.Append("<span class=\"sb-tag tag-muted\">").Append(Loc.T("长输入未测", "Long input untested")).Append("</span>");
            if (uxPrimary.LowConfidence) tagsHtml.Append("<span class=\"sb-tag tag-warn\">").Append(Loc.T("低置信", "Low confidence")).Append("</span>");
            var statusOk = Loc.T("达标", "within target");
            var statusBad = Loc.T("未达标", "over target");
            var initP95Val = uxInitialSnap.TtftP95;
            var initOk = initP95Val is double pv && pv <= uxPrimary.TtftSloMs;
            var initRpm = uxInitialLevel?.SuccessRpm is double rpm0 && rpm0 > 0 ? Num0(rpm0) : "—";
            var initTpm = uxInitialLevel?.Tpm is double tpm0 ? TpmM(tpm0) + " M" : "—";
            var claimParts = new List<string>();
            claimParts.Add(Loc.T("宣称 RPM ", "Claimed RPM ") + "<b>" +
                (a.ClaimedRpm is double cr0 ? Loc.F("{0} 次/分", "{0} req/min", Num0(cr0)) : "—") + "</b>" +
                (string.IsNullOrWhiteSpace(a.ClaimedRpmSource) ? "" : Loc.T("（来源：", " (source: ") + Esc(a.ClaimedRpmSource) + "）"));
            claimParts.Add(Loc.T("宣称 TPM ", "Claimed TPM ") + "<b>" +
                (a.ClaimedTpm is double ct0 ? TpmMT(ct0) : "—") + "</b>" +
                (string.IsNullOrWhiteSpace(a.ClaimedTpmSource) ? "" : Loc.T("（来源：", " (source: ") + Esc(a.ClaimedTpmSource) + "）"));
            uxSection.Append("<div class=\"current-scenario-card\" id=\"current-scenario-card\">")
                .Append("<div class=\"csc-top\"><div class=\"csc-title-wrap\"><span class=\"csc-kicker\">")
                .Append(Loc.T("当前场景", "Current scenario"))
                .Append("</span><span class=\"csc-name\" id=\"csc-name\">").Append(Esc(ScenarioName(uxPrimary)))
                .Append("</span><span class=\"csc-tags\" id=\"csc-tags\">").Append(tagsHtml)
                .Append("</span><span class=\"csc-status ").Append(initOk ? "status-ok" : "status-bad").Append("\" id=\"csc-status\">")
                .Append(initOk ? statusOk : statusBad)
                .Append("</span></div><div class=\"csc-condition\" id=\"csc-condition\">")
                .Append(Esc(Loc.F("输入档 {0} · 并发 {1} 路 · 首字等待要求 ≤{2} 秒 · 出字速度要求 ≥{3} tok/s",
                    "Input tier {0} · {1} concurrent streams · First-token wait target ≤{2}s · Output speed target ≥{3} tok/s",
                    uxInitialBucket!.Name, Num0(uxInitialSnap.Concurrency), uxInitialSnap.TtftSloMs > 0 ? (uxPrimary.TtftSloMs / 1000.0).ToString("0.#", Inv) : "—",
                    Num(uxPrimary.Scenario.TargetStreamTps))))
                .Append("</div></div><div class=\"csc-stats\">")
                .Append("<div class=\"csc-stat-box csc-users-box\"><div class=\"csc-stat-label\">").Append(Loc.T("可服务注册用户", "Serviceable Registered Users"))
                .Append("</div><div class=\"csc-stat-value\" id=\"csc-users\">").Append(Cust(uxPrimary.MaxRegisteredUsers))
                .Append("</div><div class=\"csc-stat-sub\">").Append(Loc.T("按当前场景体验要求折算", "Converted using this scenario's experience requirements")).Append("</div></div>")
                .Append("<div class=\"csc-stat-box csc-active-box\"><div class=\"csc-stat-label\">").Append(Loc.T("忙时活跃用户", "Peak-Hour Active Users"))
                .Append("</div><div class=\"csc-stat-value\" id=\"csc-active\">").Append(Cust(uxPrimary.MaxActiveUsers))
                .Append("</div><div class=\"csc-stat-sub\">").Append(Loc.T("注册用户 × 忙时活跃比例", "Registered users × peak-hour active ratio")).Append("</div></div>")
                .Append("<div class=\"csc-stat-box csc-rpm-box\"><div class=\"csc-stat-label\">").Append(Loc.T("实测 RPM", "Measured RPM"))
                .Append("</div><div class=\"csc-stat-value csc-metric\" id=\"csc-rpm\">").Append(initRpm)
                .Append("</div><div class=\"csc-stat-sub\">").Append(Loc.T("当前档每分钟成功请求数 · 次/分", "Successful requests/min at this tier · req/min")).Append("</div></div>")
                .Append("<div class=\"csc-stat-box csc-tpm-box\"><div class=\"csc-stat-label\">").Append(Loc.T("实测 TPM", "Measured TPM"))
                .Append("</div><div class=\"csc-stat-value csc-metric\" id=\"csc-tpm\">").Append(initTpm)
                .Append("</div><div class=\"csc-stat-sub\">").Append(Loc.T("当前档每分钟成功处理 token（输入+输出）· M = 百万 token", "Successful tokens (input+output)/min at this tier · M = million tokens")).Append("</div></div>")
                .Append("<div class=\"csc-stat-box\"><div class=\"csc-stat-label\">").Append(Loc.T("当前档瓶颈", "Current-tier bottleneck"))
                .Append("</div><div class=\"csc-stat-value csc-small\" id=\"csc-bottleneck\">").Append(Esc(string.IsNullOrWhiteSpace(uxPrimary.Bottleneck) ? "—" : uxPrimary.Bottleneck))
                .Append("</div><div class=\"csc-stat-sub\" id=\"csc-source\">").Append(Esc(string.IsNullOrWhiteSpace(uxPrimary.BottleneckSource) ? "—" : uxPrimary.BottleneckSource)).Append("</div></div>")
                .Append("</div><div class=\"csc-claim\"><b>").Append(Loc.T("平台宣称/提示值（仅对照，不参与折算）：", "Claimed/hint limits (comparison only, not used in capacity): "))
                .Append("</b><span>").Append(string.Join(Loc.T(" · ", " · "), claimParts).Replace(" · <b>", " · <b>")).Append("</span></div>")
                .Append("<div class=\"csc-selection\" id=\"ux-selection-note\">").Append(Esc(uxSelectionText))
                .Append("</div><div class=\"csc-hint\">").Append(Loc.T("切换场景或并发可查看对应档位；默认显示最紧场景的体验达标档。", "Switch scenario or concurrency to inspect another tier; the default is the tightest scenario's experience-qualified tier."))
                .Append("</div></div>");
        }
        else
        {
            uxSection.Append("<p class=\"note-line\" id=\"ux-selection-note\">")
                .Append(Esc(uxSelectionText.Length > 0
                    ? uxSelectionText
                    : Loc.T("数值为本次采集的快照，高 / 低的含义用于辅助解读方向，不代表通过或不通过的判断。",
                        "Values are snapshots from this run; the meaning of higher / lower is to help interpret direction and does not represent a pass/fail judgment.")))
                .Append("</p>");
        }
        uxSection.Append(Table(new[]
        {
            Loc.T("指标", "Metric"),
            "~" + Loc.T("数值", "Value"),
            Loc.T("高了意味着", "Higher Means"),
            Loc.T("低了意味着", "Lower Means"),
        }, uxRows));
        uxSection.Append("<div class=\"soft-note\"><b>")
            .Append(Loc.T("prefill 与 decode 谁先紧：", "Which Is Tighter: Prefill or Decode? "))
            .Append("</b>").Append(Esc(BottleneckReading(a))).Append("</div>");

        if (uxStrict is not null || uxHasSelector)
        {
            var strictRows = new[]
            {
                new[] { "<td>Time to Second Token</td>", StrictCell("TtstP50", uxStrict?.TtstP50, "ms"), StrictCell("TtstP90", uxStrict?.TtstP90, "ms"), StrictCell("TtstP99", uxStrict?.TtstP99, "ms"), "<td>" + Loc.T("首 token 到第二 token 的间隔", "Interval from first token to second token") + "</td>" },
                new[] { "<td>Time to First Output Token</td>", StrictCell("TtfaP50", uxStrict?.TtfaP50, "ms"), StrictCell("TtfaP90", uxStrict?.TtfaP90, "ms"), StrictCell("TtfaP99", uxStrict?.TtfaP99, "ms"), "<td>" + Loc.T("首个可见正文 token；与 首字等待 分开", "First visible output token; tracked separately from 首字等待") + "</td>" },
                new[] { "<td>Request Latency</td>", StrictCell("LatencyP50", uxStrict?.LatencyP50, "ms"), StrictCell("LatencyP90", uxStrict?.LatencyP90, "ms"), StrictCell("LatencyP99", uxStrict?.LatencyP99, "ms"), "<td>" + Loc.T("端到端请求耗时（含失败请求）", "End-to-end request latency (including failed requests)") + "</td>" },
                new[] { "<td>Decode Duration</td>", StrictCell("DecodeDurationP50", uxStrict?.DecodeDurationP50, "ms"), StrictCell("DecodeDurationP90", uxStrict?.DecodeDurationP90, "ms"), StrictCell("DecodeDurationP99", uxStrict?.DecodeDurationP99, "ms"), "<td>" + Loc.T("总耗时减首字等待；成功请求", "Total latency minus first-token wait; successful requests") + "</td>" },
                new[] { "<td>Full Decode Duration</td>", StrictCell("FullDecodeDurationP50", uxStrict?.FullDecodeDurationP50, "ms"), StrictCell("FullDecodeDurationP90", uxStrict?.FullDecodeDurationP90, "ms"), StrictCell("FullDecodeDurationP99", uxStrict?.FullDecodeDurationP99, "ms"), "<td>" + Loc.T("总耗时减首个可见输出 token；成功请求", "Total latency minus first visible output token; successful requests") + "</td>" },
                new[] { "<td>Inter Token Latency</td>", StrictCell("ItlP50", uxStrict?.ItlP50, "ms"), StrictCell("ItlP90", uxStrict?.ItlP90, "ms"), StrictCell("ItlP99", uxStrict?.ItlP99, "ms"), "<td>" + Loc.T("单请求 token 间隔", "Per-request inter-token interval") + "</td>" },
                new[] { "<td>" + Loc.T("E2E 单用户输出吞吐", "E2E Single-User Output Throughput") + "</td>", StrictCell("E2eTpsP50", uxStrict?.E2eTpsP50, "tok/s"), StrictCell("E2eTpsP90", uxStrict?.E2eTpsP90, "tok/s"), StrictCell("E2eTpsP99", uxStrict?.E2eTpsP99, "tok/s"), "<td>" + Loc.T("输出 token ÷ 总请求耗时", "Output tokens ÷ total request latency") + "</td>" },
                new[] { "<td>" + Loc.T("Full-Response 单用户吞吐", "Full-Response Single-User Throughput") + "</td>", StrictCell("FullResponseTpsP50", uxStrict?.FullResponseTpsP50, "tok/s"), StrictCell("FullResponseTpsP90", uxStrict?.FullResponseTpsP90, "tok/s"), StrictCell("FullResponseTpsP99", uxStrict?.FullResponseTpsP99, "tok/s"), "<td>" + Loc.T("输出 token ÷（总耗时 - 首个可见输出 token）", "Output tokens ÷ (total latency − first visible output token)") + "</td>" },
                new[] { "<td>Error-adjusted Request Latency</td>", StrictCell("SuccessLatencyP50", uxStrict?.SuccessLatencyP50, "ms"), StrictCell("SuccessLatencyP90", uxStrict?.SuccessLatencyP90, "ms"), StrictCell("SuccessLatencyP99", uxStrict?.SuccessLatencyP99, "ms"), "<td>" + Loc.T("只统计成功请求；与原始值对比", "Successful requests only; compare with the raw value") + "</td>" },
            };
            uxSection.Append("<h3>").Append(Loc.T("严格分位指标（NVIDIA GenAI-Perf / AIPerf 兼容口径）",
                "Strict Percentile Metrics (NVIDIA GenAI-Perf / AIPerf Compatible)")).Append("</h3>");
            uxSection.Append(Table(new[]
            {
                Loc.T("指标", "Metric"),
                "~P50", "~P90", "~P99",
                Loc.T("说明", "Note"),
            }, strictRows, "scene-table"));
            uxSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("Request Latency min / max / std：", "Request Latency min / max / std: "))
                .Append("<span data-ux-note=\"latencyMin\">").Append(Num(uxStrict?.LatencyMin)).Append("</span> / ")
                .Append("<span data-ux-note=\"latencyMax\">").Append(Num(uxStrict?.LatencyMax)).Append("</span> / ")
                .Append("<span data-ux-note=\"latencyStd\">").Append(Num(uxStrict?.LatencyStd)).Append("</span> ms")
                .Append(Loc.T("；first-token wait min / max / std：", "; first-token wait min / max / std: "))
                .Append("<span data-ux-note=\"ttftMin\">").Append(Num(uxStrict?.TtftMin)).Append("</span> / ")
                .Append("<span data-ux-note=\"ttftMax\">").Append(Num(uxStrict?.TtftMax)).Append("</span> / ")
                .Append("<span data-ux-note=\"ttftStd\">").Append(Num(uxStrict?.TtftStd)).Append("</span> ms")
                .Append(Loc.T("；输出长度 P50/P90/P99/Max/std：", "; Output length P50/P90/P99/Max/std: "))
                .Append("<span data-ux-note=\"outputLenP50\">").Append(Num0(uxOutP50)).Append("</span> / ")
                .Append("<span data-ux-note=\"outputLenP90\">").Append(Num0(uxOutP90)).Append("</span> / ")
                .Append("<span data-ux-note=\"outputLenP99\">").Append(Num0(uxOutP99)).Append("</span> / ")
                .Append("<span data-ux-note=\"outputLenMax\">").Append(Num0(uxOutMax)).Append("</span> / ")
                .Append("<span data-ux-note=\"outputLenStd\">").Append(Num(uxStrict?.OutputLenStd)).Append("</span> token")
                .Append(Loc.T("。 Error-adjusted 只统计成功请求；原始 Request Latency 含失败请求，两者差距大时说明失败请求返回很快、把原始分位数拉低了。",
                    ". Error-adjusted counts successful requests only; raw Request Latency includes failed requests, so a large gap means failed requests returned very quickly and pulled the raw percentiles down."))
                .Append("</p>");
        }

        if (uxHasSelector)
        {
            var uxLabels = new
            {
                qualified = Loc.T("体验达标档", "experience-qualified"),
                times = Loc.T("{0} 次", "{0} times"),
                sloMet = Loc.T("达标", "within target"),
                sloOver = Loc.T("未达标", "over target"),
                tightest = Loc.T("最紧场景", "Tightest"),
                unverified = Loc.T("未验证", "Not verified"),
                longInputUntested = Loc.T("长输入未测", "Long input untested"),
                lowConf = Loc.T("低置信", "Low confidence"),
                selection = Loc.T(
                    "当前查看：场景 {scenario} · 输入档 {bucket} · 并发 {streams} 路 · 请求 {planned} / 成功 {success} / 失败 {failed} · 首字等待 P95 {p95} ms（目标 {slo}，{verdict}）",
                    "Viewing: scenario {scenario} · input tier {bucket} · {streams} concurrent streams · {planned} requests / {success} succeeded / {failed} failed · First-Token Wait P95 {p95} ms (target {slo}, {verdict})")
            };
            var uxData = new
            {
                scenarios = uxScenarios.Select(s => new
                {
                    key = s.Scenario.Key,
                    name = ScenarioName(s),
                    bucket = s.BucketName,
                    sloMs = s.TtftSloMs,
                    qualified = s.SloLevelConcurrency,
                    sloMet = s.TtftSloMet,
                    users = s.MaxRegisteredUsers,
                    active = s.MaxActiveUsers,
                    bottleneck = s.Bottleneck,
                    source = s.BottleneckSource,
                    targetTps = s.Scenario.TargetStreamTps,
                    tightest = uxPrimary is not null && string.Equals(s.Scenario.Key, uxPrimary.Scenario.Key, StringComparison.OrdinalIgnoreCase),
                    matched = s.BucketMatched,
                    low = s.LowConfidence,
                    prefill = s.PrefillMatched,
                }).ToList(),
                buckets = a.Buckets.Where(b => b.Snapshots.Count > 0).Select(b => new
                {
                    name = b.Name,
                    key = b.Key,
                    snapshots = b.Snapshots.Select(x => new
                    {
                        concurrency = x.Concurrency,
                        rpm = b.Levels.FirstOrDefault(lv => Math.Abs(lv.Concurrency - x.Concurrency) < 0.001)?.SuccessRpm,
                        tpm = b.Levels.FirstOrDefault(lv => Math.Abs(lv.Concurrency - x.Concurrency) < 0.001)?.Tpm,
                        planned = x.Planned,
                        success = x.Success,
                        throttled = x.Throttled,
                        ttftP50 = x.TtftP50,
                        ttftP90 = x.TtftP90,
                        ttftP95 = x.TtftP95,
                        tpotP50 = x.TpotP50,
                        tpsP50 = x.TpsP50,
                        tpsP95 = x.TpsP95,
                        outputLenP50 = x.OutputLenP50,
                        outputLenP90 = x.OutputLenP90,
                        outputLenP99 = x.OutputLenP99,
                        outputLenMax = x.OutputLenMax,
                        strict = x.Strict,
                    }).ToList(),
                }).ToList(),
                labels = uxLabels,
            };
            uxSection.Append("<script type=\"application/json\" id=\"ux-data\">")
                .Append(JsonSerializer.Serialize(uxData))
                .Append("</script>")
                .Append(UxScript);
        }

        var ladderSection = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("四、逐档原始数据", "4. Raw Per-Tier Data"))
            .Append("</h2>");
        var ladderBuckets = a.Buckets.Where(b => b.Snapshots.Count > 0).ToList();
        if (ladderBuckets.Count > 0)
        {
            var summaryRows = ladderBuckets.Select(b =>
            {
                var orderedLevels = b.Levels.OrderBy(l => l.Concurrency).ToList();
                var levelsText = orderedLevels.Count == 0
                    ? "—"
                    : Loc.F("{0} 档（{1}→{2} 路）", "{0} tiers ({1}→{2} streams)",
                        orderedLevels.Count, Num0(orderedLevels[0].Concurrency), Num0(orderedLevels[^1].Concurrency));
                return new[]
                {
                    $"<td><b>{Esc(b.Name)}</b>" +
                    (b.LowConfidence ? "<br><span class=\"tag-warn\">" + Loc.T("低置信 · 建议复测", "Low confidence · Re-test") + "</span>" : "") + "</td>",
                    $"<td class=\"num\">{Num0(b.InputTokens)}</td>",
                    $"<td>{levelsText}</td>",
                    $"<td class=\"num\">{Loc.F("{0} 路", "{0} streams", Num0(b.LastHealthy?.Concurrency))}</td>",
                    $"<td>{Esc(string.IsNullOrWhiteSpace(b.StopReason) ? "—" : b.StopReason)}" +
                    (b.LowConfidence && !string.IsNullOrWhiteSpace(b.ConfidenceNote)
                        ? "<br><span class=\"tag-warn\">" + Esc(b.ConfidenceNote) + "</span>"
                        : "") + "</td>",
                    $"<td class=\"num\">{Loc.F("{0} 路", "{0} streams", Num0(b.SafeConcurrency))}</td>",
                };
            });
            ladderSection.Append(RawOverviewTableHtml(ladderBuckets));
            ladderSection.Append("<p class=\"note-line\">").Append(Loc.T(
                "最后健康档只按“无 429/错误且成功率 ≥99%”判定；参考安全并发 = 最后健康档 × 0.7，只作吞吐/成功率参考，不代表首字等待体验；场景人数使用各场景自己的体验达标档（见第三章「场景容量与可服务人数」）。点击下方档位可展开完整逐档明细。",
                "Last healthy tier uses “no 429/errors and success rate ≥99%” only; reference safe concurrency = last healthy tier × 0.7 for throughput/success reference only and does not represent first-token wait experience; scenario user counts use each scenario's own experience-qualified tier (see Section 3, Scenario Capacity & Serviceable Users). Expand a tier below for the full ladder."))
                .Append("</p>");
            foreach (var bucket in ladderBuckets)
            {
                ladderSection.Append("<details class=\"fold ladder-fold\">")
                    .Append("<summary><b>").Append(Esc(bucket.Name)).Append("</b><span class=\"fold-sub\">")
                    .Append(Loc.F("{0} 档 · 逐档指标与判定", "{0} tiers · per-tier metrics & verdict", bucket.Levels.Count))
                    .Append("</span></summary>");
                ladderSection.Append(LadderTable(bucket.Snapshots));
                ladderSection.Append("</details>");
            }
            ladderSection.Append("<p class=\"note-line\">").Append(Loc.T(
                "“首字等待达标占比”按统一的 2,000 ms 观察口径展示；判定与阈值说明见附录「口径、边界与公式」。",
                "The “First-Token Wait Within Target Rate” column uses a uniform 2,000 ms observation basis; see the appendix “Methodology, Boundaries & Formulas” for verdict definitions and thresholds."))
                .Append("</p>");
        }
        else if (a.LevelSnapshots.Count > 0)
        {
            ladderSection.Append(LadderTable(a.LevelSnapshots));
            ladderSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("安全并发是规划余量，不是接口的硬性上限。",
                    "Safe concurrency is a planning margin, not a hard API limit."))
                .Append("</p>");
        }
        else
        {
            ladderSection.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次没有可展示的阶梯档位明细。", "No ladder tier details are available for this run."))
                .Append("</p>");
        }
        ladderSection.Append("</div>");


        var experienceSection = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("二、实测体验", "2. Measured Experience"))
            .Append("</h2>")
            .Append(uxSection)
            .Append("</div>");

        // 附录：口径、配额、强度矩阵、指标说明与行业参考（折叠）
        var appendix = new StringBuilder("<div class=\"section\"><h2>")
            .Append(Loc.T("附录", "Appendix"))
            .Append("</h2>");
        appendix.Append("<details class=\"fold\"><summary>")
            .Append(Loc.T("口径、边界与公式", "Methodology, Boundaries & Formulas"))
            .Append("</summary>");
        appendix.Append(ScopeSection(a, scenarios));
        appendix.Append("</details>");
        appendix.Append("<details class=\"fold\"><summary>")
            .Append(Loc.T("配额探测快照（独立探测，仅作参考）", "Quota Probe Snapshot (Separate Probe, Reference Only)"))
            .Append("</summary>");
        appendix.Append(QuotaSnapshotHtml(a));
        appendix.Append("</details>");
        if (a.ScenarioBands.Count > 0 && scenarios.Count > 0)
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
            appendix.Append("<details class=\"fold\"><summary>").Append(Loc.T("使用强度矩阵（轻量 / 日常 / 重度）", "Usage-Intensity Matrix (Light / Daily / Heavy)")).Append("</summary>");
            appendix.Append(Table(
                new[] { Loc.T("场景", "Scenario") }.Concat(bandHeaders).ToArray(),
                matrixRows, "scene-table"));
            appendix.Append("<p class=\"note-line\">")
                .Append(Loc.T("每个场景先取首字等待 P95 达标的体验达标档，再在轻量 0.6× / 日常 1.0× / 重度 2.0× 三档强度下对五项上限取最小值；数值为注册人数，忙时活跃人数 = 注册人数 × α。",
                    "For each scenario, first take the experience-qualified tier (first-token wait P95 within tolerance), then take the minimum of the five limits at Light 0.6× / Daily 1.0× / Heavy 2.0×; values are registered users, and peak-hour active users = registered users × α."))
                .Append("</p></details>");
        }
        if (metrics.Count > 0)
        {
            appendix.Append("<details class=\"fold\"><summary>").Append(Loc.T("指标怎么读", "How to Read the Metrics")).Append("</summary>");
            appendix.Append("<p class=\"note-line\">")
                .Append(Loc.T("逐项列出本次评估涉及的指标、所在层、实测值与高 / 低的解读。数值为本次快照，仅用于理解方向。",
                    "Lists each metric involved in this assessment, its layer, measured value and the meaning of higher / lower. Values are snapshots from this run, for directional understanding only."))
                .Append("</p>");
            appendix.Append(Table(new[]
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
            appendix.Append("</details>");
        }
        else
        {
            appendix.Append("<p class=\"note-line\">")
                .Append(Loc.T("本次评估未提供指标说明明细。",
                    "This assessment did not provide a metric explanation list."))
                .Append("</p>");
        }
        appendix.Append(ResearchAppendixHtml());
        appendix.Append("</div>");

        var body = new StringBuilder()
            .Append(hero)
            .Append(conclusion)
            .Append(experienceSection)
            .Append(SceneCapacitySection(a, scenarios))
            .Append(ladderSection)
            .Append(appendix)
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

        // 一、一页结论
        sb.AppendLine(Loc.T("## 一、一页结论", "## 1. One-Page Summary")).AppendLine();
        sb.AppendLine($"> **{(string.IsNullOrWhiteSpace(a.Headline) ? Loc.T("本次评估未提供结论摘要。", "No summary was provided for this assessment.") : MdText(a.Headline))}**").AppendLine();
        sb.AppendLine(Loc.F("- **首要瓶颈**：{0}", "- **Primary Bottleneck**: {0}",
            MdText(string.IsNullOrWhiteSpace(a.PrimaryBottleneck) ? "—" : a.PrimaryBottleneck)));
        var mdMatched = scenarios.Where(s => s.BucketMatched).OrderBy(s => s.MaxRegisteredUsers).ThenBy(s => s.Scenario.Key, StringComparer.Ordinal).ToList();
        var mdPool = TightestPool(mdMatched)
            .OrderBy(s => s.MaxRegisteredUsers)
            .ThenBy(s => s.Scenario.Key, StringComparer.Ordinal)
            .ToList();
        var mdPositive = mdPool.Where(s => s.MaxRegisteredUsers > 0).ToList();
        var mdWorst = mdPool.FirstOrDefault();
        sb.AppendLine(Loc.F("- **已验证场景**：{0} / {1}", "- **Verified Scenarios**: {0} / {1}", mdMatched.Count, scenarios.Count));
        if (mdPositive.Count > 0)
            sb.AppendLine(Loc.F("- **可服务注册人数**：{0}", "- **Serviceable Registered Users**: {0}",
                $"{Cust(mdPositive[0].MaxRegisteredUsers)}–{Cust(mdPositive[^1].MaxRegisteredUsers)}"));
        if (mdWorst is not null)
            sb.AppendLine(Loc.F("- **最紧场景**：{0}（{1} 注册 / {2} 活跃，{3}，首字等待要求 {4}）",
                "- **Tightest Scenario**: {0} ({1} registered / {2} active, {3}, target {4})",
                MdText(ScenarioName(mdWorst)), Cust(mdWorst.MaxRegisteredUsers), Cust(mdWorst.MaxActiveUsers),
                MdText(mdWorst.Bottleneck), SloText(mdWorst)));
        if (mdPool.Count > 0)
            sb.AppendLine(Loc.T("- **最紧场景**：", "- **Tightest scenarios**: ") +
                string.Join(" · ", mdPool.Take(3).Select(s =>
                    $"{MdText(ScenarioName(s))} {Cust(s.MaxRegisteredUsers)} / {Cust(s.MaxActiveUsers)}（{MdText(s.Bottleneck)}）")));
        sb.AppendLine(Loc.F("- **目标人数**：{0}", "- **Target Users**: {0}",
            a.TargetUsers > 0 ? Loc.F("{0} 人", "{0} users", Num0(a.TargetUsers)) : Loc.T("自动档位（100 / 500 / 1000 / 2000 人）", "auto tiers (100 / 500 / 1000 / 2000 users)")));
        sb.AppendLine(Loc.F("- **口径摘要**：使用强度「{0}」（×{1:0.0}）；缓存口径：{2}；人数按注册用户口径，括号内为忙时活跃人数；完整公式、体验要求与边界见附录。",
            "- **Scope summary**: usage intensity “{0}” (×{1:0.0}); cache mode: {2}; counts use registered users with peak-hour active users in parentheses; see the appendix for formulas, experience requirements and boundaries.",
            MdText(a.UsageIntensity), a.UsageIntensityFactor, MdText(CacheModeDisplay(a.CacheMode)))).AppendLine();
        if (a.ClaimedRpm is not null || a.ClaimedTpm is not null)
        {
            var claimSources = new[] { a.ClaimedRpmSource, a.ClaimedTpmSource }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            sb.Append(Loc.F("- **宣称 RPM / TPM**：{0}", "- **Claimed RPM / TPM**: {0}", ClaimedLimitText(a)));
            if (claimSources.Count > 0)
                sb.Append(Loc.F("（来源：{0}）", " (source: {0})", MdText(string.Join(Loc.T("、", ", "), claimSources))));
            sb.AppendLine(Loc.T("；仅作对照，不参与容量折算。",
                "; shown for comparison only and not used in capacity calculations."));
        }

        // 四、体验与资源
        sb.AppendLine(Loc.T("## 二、实测体验", "## 2. Measured Experience")).AppendLine();
        var uxScenariosMd = scenarios
            .Where(s => s.BucketMatched && a.Buckets.Any(b => b.Name == s.BucketName && b.Snapshots.Count > 0))
            .ToList();
        var uxPrimaryMd = TightestPool(uxScenariosMd)
            .OrderBy(s => s.MaxRegisteredUsers)
            .ThenBy(s => s.Scenario.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        AssessmentLevelSnapshot? UxSnapMd(ScenarioCapacity s)
        {
            var b = a.Buckets.FirstOrDefault(x => x.Name == s.BucketName && x.Snapshots.Count > 0);
            if (b is null) return null;
            var snap = s.SloLevelConcurrency is int qc
                ? b.Snapshots.FirstOrDefault(x => Math.Abs(x.Concurrency - qc) < 0.001)
                : null;
            return snap ?? b.Snapshots.OrderBy(x => x.Concurrency).LastOrDefault();
        }
        sb.AppendLine(Loc.T("### 2.1 实测体验（按场景 × 并发）", "### 2.1 Measured Experience (Scenario × Concurrency)")).AppendLine();
        sb.AppendLine(Loc.T(
            "> 每个场景按自身匹配输入档的体验达标档展示；HTML 报告支持在该节切换场景与并发查看全部档位。",
            "> Each scenario is shown at the experience-qualified tier of its matched input bucket; the HTML report lets you switch scenario and concurrency to inspect every tier.")).AppendLine();
        sb.AppendLine(Loc.T(
            "| 场景 | 输入档 / 体验达标档 | 首字等待 P50 / P95 | 出字间隔 P50 | 单流 TPS P50 / P95 | 输出长度 P50 / P90 / P99 | 错误率 | 429 |",
            "| Scenario | Input Tier / Experience-Qualified Tier | First-Token Wait P50 / P95 | Time per Output Token P50 | Single-Stream TPS P50 / P95 | Output Length P50 / P90 / P99 | Error Rate | 429 |"));
        sb.AppendLine("| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |");
        foreach (var s in uxScenariosMd)
        {
            var snap = UxSnapMd(s);
            if (snap is null) continue;
            var errorRate = snap.Planned > 0 ? 100.0 * Math.Max(0, snap.Planned - snap.Success) / snap.Planned : 0;
            var tierText = Loc.F("{0} · {1} 路", "{0} · {1} streams", s.BucketName, Num0(snap.Concurrency));
            sb.AppendLine($"| {MdText(ScenarioName(s))} | {MdText(tierText)} | {Num(snap.TtftP50)} / {Num(snap.TtftP95)} ms | {Num(snap.TpotP50)} ms | {Num(snap.TpsP50)} / {Num(snap.TpsP95)} tok/s | {Num0(snap.OutputLenP50)} / {Num0(snap.OutputLenP90)} / {Num0(snap.OutputLenP99)} | {Pct(errorRate)} | {Num0(snap.Throttled)} |");
        }
        sb.AppendLine();
        if (uxPrimaryMd is not null && UxSnapMd(uxPrimaryMd) is { } uxSnapMd && uxSnapMd.Strict is { } strict)
        {
            sb.AppendLine(Loc.F(
                "> 以下严格分位以最紧场景「{0}」的体验达标档（{1} 路）为例。",
                "> Strict percentiles below use the tightest scenario \"{0}\" at its experience-qualified tier ({1} streams) as an example.",
                MdText(ScenarioName(uxPrimaryMd)), Num0(uxSnapMd.Concurrency))).AppendLine();
            sb.AppendLine(Loc.T("| 指标 | P50 | P90 | P99 | 说明 |", "| Metric | P50 | P90 | P99 | Note |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | --- |");
            sb.AppendLine(Loc.F("| Time to Second Token | {0} ms | {1} ms | {2} ms | 首 token 到第二 token 的间隔 |", "| Time to Second Token | {0} ms | {1} ms | {2} ms | Interval from first token to second token |", Num(strict.TtstP50), Num(strict.TtstP90), Num(strict.TtstP99)));
            sb.AppendLine(Loc.F("| Time to First Output Token | {0} ms | {1} ms | {2} ms | 首个可见正文 token；与 首字等待 分开 |", "| Time to First Output Token | {0} ms | {1} ms | {2} ms | First visible output token; tracked separately from 首字等待 |", Num(strict.TtfaP50), Num(strict.TtfaP90), Num(strict.TtfaP99)));
            sb.AppendLine(Loc.F("| Request Latency | {0} ms | {1} ms | {2} ms | 端到端请求耗时（含失败请求） |", "| Request Latency | {0} ms | {1} ms | {2} ms | End-to-end request latency (including failed requests) |", Num(strict.LatencyP50), Num(strict.LatencyP90), Num(strict.LatencyP99)));
            sb.AppendLine(Loc.F("| Decode Duration | {0} ms | {1} ms | {2} ms | 总耗时减首字等待；成功请求 |", "| Decode Duration | {0} ms | {1} ms | {2} ms | Total latency minus first-token wait; successful requests |", Num(strict.DecodeDurationP50), Num(strict.DecodeDurationP90), Num(strict.DecodeDurationP99)));
            sb.AppendLine(Loc.F("| Full Decode Duration | {0} ms | {1} ms | {2} ms | 总耗时减首个可见输出 token；成功请求 |", "| Full Decode Duration | {0} ms | {1} ms | {2} ms | Total latency minus first visible output token; successful requests |", Num(strict.FullDecodeDurationP50), Num(strict.FullDecodeDurationP90), Num(strict.FullDecodeDurationP99)));
            sb.AppendLine(Loc.F("| Inter Token Latency | {0} ms | {1} ms | {2} ms | 单请求 token 间隔 |", "| Inter Token Latency | {0} ms | {1} ms | {2} ms | Per-request inter-token interval |", Num(strict.ItlP50), Num(strict.ItlP90), Num(strict.ItlP99)));
            sb.AppendLine(Loc.F("| E2E 单用户输出吞吐 | {0} tok/s | {1} tok/s | {2} tok/s | 输出 token ÷ 总请求耗时 |", "| E2E Single-User Output Throughput | {0} tok/s | {1} tok/s | {2} tok/s | Output tokens ÷ total request latency |", Num(strict.E2eTpsP50), Num(strict.E2eTpsP90), Num(strict.E2eTpsP99)));
            sb.AppendLine(Loc.F("| Full-Response 单用户吞吐 | {0} tok/s | {1} tok/s | {2} tok/s | 输出 token ÷（总耗时 - 首个可见输出 token） |", "| Full-Response Single-User Throughput | {0} tok/s | {1} tok/s | {2} tok/s | Output tokens ÷ (total latency − first visible output token) |", Num(strict.FullResponseTpsP50), Num(strict.FullResponseTpsP90), Num(strict.FullResponseTpsP99)));
            sb.AppendLine(Loc.F("| Error-adjusted Request Latency | {0} ms | {1} ms | {2} ms | 只统计成功请求 |", "| Error-adjusted Request Latency | {0} ms | {1} ms | {2} ms | Successful requests only |", Num(strict.SuccessLatencyP50), Num(strict.SuccessLatencyP90), Num(strict.SuccessLatencyP99)));
            sb.AppendLine();
            sb.AppendLine(Loc.F(
                "> Request Latency min / max / std：{0} / {1} / {2} ms；first-token wait min / max / std：{3} / {4} / {5} ms；输出长度 P50/P90/P99/Max/std：{6} / {7} / {8} / {9} / {10} token。",
                "> Request Latency min / max / std: {0} / {1} / {2} ms; first-token wait min / max / std: {3} / {4} / {5} ms; Output length P50/P90/P99/Max/std: {6} / {7} / {8} / {9} / {10} tokens.",
                Num(strict.LatencyMin), Num(strict.LatencyMax), Num(strict.LatencyStd),
                Num(strict.TtftMin), Num(strict.TtftMax), Num(strict.TtftStd),
                Num0(uxSnapMd.OutputLenP50), Num0(uxSnapMd.OutputLenP90), Num0(uxSnapMd.OutputLenP99),
                Num0(uxSnapMd.OutputLenMax), Num(strict.OutputLenStd))).AppendLine();
        }

        sb.AppendLine($"- {MdText(BottleneckReading(a))}").AppendLine();


        // 三、场景容量与可服务人数
        sb.AppendLine(Loc.T("## 三、场景容量与可服务人数", "## 3. Scenario Capacity & Serviceable Users")).AppendLine();
        if (scenarios.Count > 0)
        {
            string Mdf(string kind, double v) => kind switch
            {
                "conc" => PlainNum(v) + Loc.T(" 路", " streams"),
                "rpm" => PlainNum(v) + Loc.T(" 次/分", " req/min"),
                "tpm" => TpmMT(v),
                "in" or "out" => TargetTps(v),
                _ => Num(v),
            };
            string MdTargets(ScenarioCapacity s)
            {
                if (!s.BucketMatched) return "—";
                var bands = a.TargetBands is { Count: > 0 } ? a.TargetBands : new[] { 100, 500, 1000, 2000 };
                var reqRpm = s.RequiredRpmPerRegistered;
                var reqTpm = s.RequiredTpmPerRegistered;
                var reqConc = s.RequiredConcurrencyPerRegistered;
                var reqIn = reqRpm * s.Scenario.InputTokens / 60.0;
                var reqOut = reqRpm * s.Scenario.OutputTokens / 60.0;
                var metrics = new (string Key, string Name, double? Limit, double Req)[]
                {
                    ("conc", Loc.T("并发", "Concurrency"), s.ConcurrencyLimit, reqConc),
                    ("rpm", "RPM", s.RpmLimit, reqRpm),
                    ("tpm", "TPM", s.TpmLimit, reqTpm),
                    ("in", "prefill", s.PrefillLimit, reqIn),
                    ("out", "decode", s.DecodeLimit, reqOut),
                };
                var lines = new List<string>();
                foreach (var t in bands)
                {
                    var fails = metrics.Where(m => m.Limit is double lim && lim > 0 && m.Req > 0 && t * m.Req / lim > 1.0001).ToList();
                    if (fails.Count == 0) { lines.Add($"{Num0(t)} ✓"); continue; }
                    var groups = new List<string>();
                    if (fails.Any(m => m.Key == "conc")) groups.Add(Loc.T("并发", "Concurrency") + " " + Mdf("conc", t * reqConc));
                    if (fails.Any(m => m.Key == "rpm")) groups.Add("RPM " + Mdf("rpm", t * reqRpm));
                    var sides = new List<string>();
                    if (fails.Any(m => m.Key == "in")) sides.Add($"prefill ≥ {TargetTps(t * reqIn)}");
                    if (fails.Any(m => m.Key == "out")) sides.Add($"decode ≥ {TargetTps(t * reqOut)}");
                    if (fails.Any(m => m.Key == "tpm"))
                    {
                        var txt = "TPM " + TpmMT(t * reqTpm);
                        if (sides.Count > 0) txt += "（" + string.Join("、", sides) + "）";
                        groups.Add(txt);
                    }
                    else if (sides.Count > 0) groups.Add(string.Join("、", sides));
                    lines.Add($"{Num0(t)} " + string.Join("、", groups));
                }
                return string.Join(Loc.T("；", "; "), lines);
            }
            string MdBottleneck(ScenarioCapacity s)
            {
                if (!s.BucketMatched) return Loc.T("数据不足（长输入未测）", "Insufficient data (long input untested)");
                var b = s.Bottleneck ?? "";
                var val = b switch
                {
                    "并发" or "Concurrency" => s.ConcurrencyLimit is double v && v > 0 ? PlainNum(v) + Loc.T(" 路", " streams") : "",
                    "RPM" => s.RpmLimit is double v && v > 0 ? PlainNum(v) + Loc.T(" 次/分", " req/min") : "",
                    "TPM" => s.TpmLimit is double v && v > 0 ? TpmMT(v) : "",
                    "prefill 输入" or "Prefill Input" => s.PrefillLimit is double v && v > 0 ? Num0(v) + " tok/s" : "",
                    "解码 输出" or "Decode Output" => s.DecodeLimit is double v && v > 0 ? Num0(v) + " tok/s" : "",
                    _ => "",
                };
                var label = b switch { "解码 输出" or "Decode Output" => "decode", "prefill 输入" or "Prefill Input" => "prefill", _ => b };
                var txt = string.IsNullOrEmpty(val) ? MdText(label) : $"{MdText(label)} · {MdText(val)}";
                if (!s.PrefillMatched) txt += Loc.T("（长输入未测）", " (long input untested)");
                return txt;
            }
            sb.AppendLine(Loc.T(
                "| 场景 | 匹配档 | 可服务人数（注册 / 活跃） | 当前瓶颈（安全限额） | 达到目标需提升指标 |",
                "| Scenario | Matched Tier | Serviceable Users (Reg / Active) | Current Bottleneck (Safety Limit) | Required Targets |"));
            sb.AppendLine("| --- | --- | ---: | --- | --- |");
            foreach (var s in scenarios)
            {
                var bucket = s.BucketMatched
                    ? $"{MdText(s.BucketName)} · " + (s.TtftSloMet && s.SloLevelConcurrency is int qc
                        ? Loc.F("{0} 路体验达标档", "{0}-stream experience-qualified tier", Num0(qc))
                        : Loc.T("无合格档", "No qualifying tier")) +
                      (s.LowConfidence ? Loc.T(" · 低置信", " · low confidence") : "")
                    : Loc.T("未验证", "Not verified");
                var users = s.BucketMatched ? $"{Cust(s.MaxRegisteredUsers)} / {Cust(s.MaxActiveUsers)}" : "—";
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {bucket} | {users} | {MdText(MdBottleneck(s))} | {MdText(MdTargets(s))} |");
            }
            sb.AppendLine();
            sb.AppendLine(Loc.T(
                "> 可服务人数：先在各场景匹配输入档中取“无 429/错误、成功率 ≥99%、首字等待 P95 ≤ 场景容忍上限、单流 TPS 达标”的最高合格档（×0.7），再对 RPM、TPM、并发、prefill、decode 五项上限取最小。达到目标列保留英文术语：RPM 为每分钟请求数；TPM 为所需总 token/分（输入+输出），括号内标注仍不足的 decode（输出侧）/ prefill（输入侧）；列出的是达到该目标人数所需的最小安全容量（已含 ×0.7 安全系数），同一目标下列出的指标需要同时提升到达标，未列出的指标已满足该目标。完整公式与假设见下方折叠明细及附录。",
                "> Serviceable users: in each scenario's matched input tier, take the highest qualifying tier (no 429/errors, ≥99% success, first-token wait P95 within the scenario tolerance, target single-stream TPS) × 0.7, then take the minimum across the five limits (RPM, TPM, concurrency, prefill, decode). The target requirements keep the English terms: RPM is requests per minute; TPM is required total tokens/min (input + output), with decode (output side) / prefill (input side) in parentheses when still insufficient. Listed values are the minimum safe capacity required to reach that target (including the ×0.7 safety factor); all listed metrics must be raised together, and unlisted metrics already suffice. See the fold below and the appendix for full formulas and assumptions.")).AppendLine();
            sb.AppendLine(Loc.T("> 该结果是偏保守的体验达标规划值，不是纯吞吐极限；各场景体验标准、依据与保守性说明见附录「口径、边界与公式」。",
                "> These results are conservative experience-qualified planning estimates, not a raw throughput ceiling; see the appendix “Methodology, Boundaries & Formulas” for per-scenario standards, sources and conservative assumptions.")).AppendLine();
            var mdSample = scenarios.FirstOrDefault(x => x.Scenario.Key == "chat" && x.BucketMatched) ?? scenarios.FirstOrDefault(x => x.BucketMatched);
            if (mdSample is not null)
            {
                var perActive = mdSample.Scenario.ActiveUserRpm * mdSample.Scenario.PeakFactor * mdSample.Scenario.AvgRequestSeconds / 60.0;
                sb.AppendLine(Loc.F("> **注册 / 活跃 / 并发怎么换算：** 注册用户 × 忙时活跃比例 = 忙时活跃用户；活跃用户 → 并发 = 人均请求频率 × 峰值系数 × 平均请求时长 ÷ 60；并发安全限额 = 体验达标档并发 × 0.7。例：{0} {1} × {2} = {3} 活跃；{4} × {5} × {6} × {7} ÷ 60 ≈ {8} 路；{9} 路达标档 × 0.7 = {10} 路。",
                    "> **How registered, active and concurrency relate:** registered users × peak-hour active ratio = peak-hour active users; active users → concurrency = per-user request rate × peak factor × average request duration ÷ 60; concurrency safety limit = experience-qualified tier concurrency × 0.7. Example: {0} {1} × {2} = {3} active; {4} × {5} × {6} × {7} ÷ 60 ≈ {8} streams; {9}-stream qualified tier × 0.7 = {10} streams.",
                    MdText(ScenarioName(mdSample)), Cust(mdSample.MaxRegisteredUsers), Num(mdSample.Scenario.ActiveRatio), Cust(mdSample.MaxActiveUsers),
                    Cust(mdSample.MaxActiveUsers), Num(mdSample.Scenario.ActiveUserRpm), Num(mdSample.Scenario.PeakFactor), Num(mdSample.Scenario.AvgRequestSeconds),
                    Num(mdSample.MaxActiveUsers * perActive), Num0(mdSample.SloLevelConcurrency ?? 0),
                    Num(mdSample.SloLevelConcurrency is int qcMd ? qcMd * 0.7 : mdSample.ConcurrencyLimit))).AppendLine();
            }

            sb.AppendLine(Loc.T("### 场景假设与折算明细", "### Scenario Assumptions & Conversion Details")).AppendLine();
            sb.AppendLine(Loc.T(
                "| 场景 | 输入 / 输出 | 请求时长 | 活跃 RPM（基准 / 强度后） | α / β | ≈活跃请求/日 | 每注册用户 TPM | 每注册用户并发 | 匹配档实测平均输入 | prefill |",
                "| Scenario | Input / Output | Request Duration | Active RPM (Base / Adjusted) | α / β | ≈Active Requests/Day | TPM per Registered User | Concurrency per Registered User | Measured Avg Input in Matched Tier | prefill |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- |");
            foreach (var s in scenarios)
            {
                var effectiveRpm = s.Scenario.ActiveUserRpm * a.UsageIntensityFactor;
                sb.AppendLine($"| {MdText(ScenarioName(s))} | {Num0(s.Scenario.InputTokens)} / {Num0(s.Scenario.OutputTokens)} | {Num(s.Scenario.AvgRequestSeconds)} s | {Num(s.Scenario.ActiveUserRpm)} / {Num(effectiveRpm)} | {Num(s.Scenario.ActiveRatio)} / {Num(s.Scenario.PeakFactor)} | {Num0(effectiveRpm * 8 * 60)} | {Num0(s.RequiredTpmPerRegistered)} | {Num(s.RequiredConcurrencyPerRegistered)} | {(s.MeasuredAvgInputTokens is double mai ? Num0(mai) : "—")} | {(s.PrefillMatched ? Loc.T("匹配", "Matched") : Loc.T("未匹配", "Not matched"))} |");
            }
            sb.AppendLine();
            sb.AppendLine(Loc.T(
                "> 场景是业务假设，不是逐场景实测；“≈活跃请求/日”按 8 小时工作制折算。prefill 仅在场景输入与匹配档实际平均输入接近时参与折算，未匹配场景只用 RPM、TPM、并发、decode 四项。",
                "> Scenarios are business assumptions, not per-scenario measurements; “≈Active Requests/Day” assumes an 8-hour workday. Prefill is included only when the scenario input is close to the actual average input of the matched tier; unmatched scenarios use only RPM, TPM, concurrency and decode.")).AppendLine();

            if (a.WarmCache && scenarios.Any(s => s.BucketMatched))
            {
                sb.AppendLine(Loc.T("### 热缓存命中率：内置比例与实测对照", "### Warm Cache Hit Rate: Built-in vs. Measured")).AppendLine();
                sb.AppendLine(Loc.T("| 场景 | 内置命中率 | 实测缓存读取占比 | 状态 |",
                    "| Scenario | Built-in Hit Rate | Measured Cache Read Share | Status |"));
                sb.AppendLine("| --- | ---: | ---: | --- |");
                foreach (var s in scenarios.Where(s => s.BucketMatched))
                {
                    sb.AppendLine($"| {MdText(ScenarioName(s))} | {Pct(s.CacheHitRatePreset is double p ? p * 100 : null, 0)} | {Pct(s.CacheHitRateMeasured is double m ? m * 100 : null, 1)} | {MdText(CacheStatusText(s.CacheHitRateMeasured))} |");
                }
                sb.AppendLine();
                sb.AppendLine(Loc.T(
                    "> 命中率为输入 token 中缓存读取的占比；热缓存压测按场景内置命中率构造稳定前缀并预热，实测值取自匹配输入档的体验达标档。",
                    "> Hit rate is the share of input tokens read from cache; warm-cache tests build and warm a stable prefix at each scenario's built-in rate, and measured values come from the experience-qualified tier of the matched input tier."));
                sb.AppendLine(Loc.F(
                    "> 折算时缓存读取按 {0:0.0}× 计入 prefill；渠道未返回缓存字段或实测为 0 时按未命中保守处理。只折算 prefill，若瓶颈是并发、decode 或 RPM，缓存不会增加可服务人数。",
                    "> In conversion, cache reads count as {0:0.0}× prefill; when the channel reports no cache fields or measured reads are 0, cache misses are assumed conservatively. Only prefill is adjusted; if the bottleneck is concurrency, decode or RPM, caching does not increase serviceable users.",
                    a.CacheReadCost)).AppendLine();
            }

            if (a.BottleneckDetail is { } bdm)
            {
                sb.AppendLine(Loc.T("### 最紧场景瓶颈与提升建议", "### Tightest Scenario: Bottleneck & Recommendations")).AppendLine();
                sb.AppendLine(Loc.F("- **瓶颈类型**：{0}（{1}）", "- **Bottleneck Type**: {0} ({1})", MdText(bdm.Kind), MdText(bdm.Source)));
                sb.AppendLine(Loc.F("- **当前**：{0} {1}", "- **Current**: {0} {1}", MdText(bdm.CurrentValue), MdText(bdm.Unit)));
                sb.AppendLine(Loc.F("- **建议目标**：{0}", "- **Suggested Target**: {0}", MdText(bdm.SuggestedTarget)));
                sb.AppendLine(Loc.F("- **提升后预期**：{0}", "- **Expected After Improvement**: {0}", MdText(bdm.ExpectedEffect)));
                sb.AppendLine(Loc.F("- **怎么提升**：{0}", "- **How to Improve**: {0}", MdText(bdm.Action))).AppendLine();
            }
        }
        else
        {
            sb.AppendLine(Loc.T("本次评估未提供人员场景画像，暂无场景容量折算。",
                "This assessment did not provide a user scenario profile, so no scenario capacity estimates are available.")).AppendLine();
        }

        // 三、输入档实测
        sb.AppendLine(Loc.T("## 四、逐档原始数据", "## 4. Raw Per-Tier Data")).AppendLine();
        var mdBuckets = a.Buckets.Where(b => b.Snapshots.Count > 0).ToList();
        if (mdBuckets.Count > 0)
        {
            sb.AppendLine(Loc.T(
                "| 输入档 | 测试输入 | 已测档位 | 最后健康档 | 停止原因 | 参考安全并发 |",
                "| Input Tier | Test Input | Tested Tiers | Last Healthy Tier | Stop Reason | Reference Safe Concurrency |"));
            sb.AppendLine("| --- | ---: | ---: | ---: | --- | ---: |");
            foreach (var b in mdBuckets)
            {
                var ordered = b.Levels.OrderBy(l => l.Concurrency).ToList();
                var levelsText = ordered.Count == 0 ? "—" : Loc.F("{0} 档（{1}→{2} 路）", "{0} tiers ({1}→{2} streams)", ordered.Count, Num0(ordered[0].Concurrency), Num0(ordered[^1].Concurrency));
                sb.AppendLine($"| {MdText(b.Name)}{(b.LowConfidence ? Loc.T("（低置信，建议复测）", " (low confidence, re-test recommended)") : "")} | {Num0(b.InputTokens)} | {levelsText} | {Num0(b.LastHealthy?.Concurrency)} | {MdText(string.IsNullOrWhiteSpace(b.StopReason) ? "—" : b.StopReason)} | {Num0(b.SafeConcurrency)} |");
            }
            sb.AppendLine();
            sb.AppendLine(Loc.T(
                "> 最后健康档只按“无 429/错误且成功率 ≥99%”判定；参考安全并发 = 最后健康档 × 0.7，只作吞吐/成功率参考，不代表首字等待体验；场景人数使用各场景自己的体验达标档（见第三章「场景容量与可服务人数」）。",
                "> Last healthy tier uses “no 429/errors and success rate ≥99%” only; reference safe concurrency = last healthy tier × 0.7 for throughput/success reference only and does not represent first-token wait experience; scenario user counts use each scenario's own experience-qualified tier (see Section 3, Scenario Capacity & Serviceable Users).")).AppendLine();
            foreach (var b in mdBuckets)
            {
                sb.AppendLine(Loc.F("### {0}（{1} 档）", "### {0} ({1} tiers)", MdText(b.Name), b.Snapshots.Count)).AppendLine();
                sb.AppendLine(Loc.T("| 并发 | 请求 / 成功 | 成功率 | 429 | 首字等待 P95 | 首字等待达标占比 | 单流 TPS P50 | 输出长度 P50 / P90 / P99 | 单流速度变化 | 平均在途 | 判定 | 说明 |",
                    "| Concurrency | Requests / Success | Success Rate | 429 | First-Token Wait P95 | First-Token Wait Within Target Rate | Single-Stream TPS P50 | Output Length P50 / P90 / P99 | Single-Stream Speed Change | Avg In-Flight | Verdict | Note |"));
                sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |");
                foreach (var x in b.Snapshots)
                    sb.AppendLine($"| {Num0(x.Concurrency)}{(x.IsSelected ? Loc.T(" · 选用", " · Selected") : "")} | {Num0(x.Planned)} / {Num0(x.Success)} | {Pct(x.SuccessRate, 1)} | {Num0(x.Throttled)} | {Num(x.TtftP95)} ms | {Pct(x.GoodRate, 1)} | {Num(x.TpsP50)} tok/s | {Num(x.OutputLenP50)} / {Num(x.OutputLenP90)} / {Num(x.OutputLenP99)} | {SignedPct(x.TpsChangePct)} | {Num(x.AvgInflight)} | {MdText(x.Health)} | {MdText(PlainVerdict(x.Verdict) + (string.IsNullOrWhiteSpace(x.ErrorSummary) ? "" : Loc.T("；", "; ") + x.ErrorSummary) + (string.IsNullOrWhiteSpace(x.ThrottleDetail) ? "" : "（" + x.ThrottleDetail + "）") + (string.IsNullOrWhiteSpace(x.RetryNote) ? "" : "；" + x.RetryNote))} |");
                sb.AppendLine();
            }
            sb.AppendLine(Loc.T(
                "> “首字等待达标占比”按统一的 2,000 ms 观察口径展示；判定与阈值说明见附录「口径、边界与公式」。",
                "> The “First-Token Wait Within Target Rate” column uses a uniform 2,000 ms observation basis; see the appendix “Methodology, Boundaries & Formulas” for verdict definitions and thresholds.")).AppendLine();
        }
        else if (a.LevelSnapshots.Count > 0)
        {
            sb.AppendLine(Loc.T("| 并发 | 请求 / 成功 | 成功率 | 429 | 首字等待 P95 | 首字等待达标占比 | 单流 TPS P50 | 输出长度 P50 / P90 / P99 | 单流速度变化 | 平均在途 | 判定 | 说明 |",
                "| Concurrency | Requests / Success | Success Rate | 429 | First-Token Wait P95 | First-Token Wait Within Target Rate | Single-Stream TPS P50 | Output Length P50 / P90 / P99 | Single-Stream Speed Change | Avg In-Flight | Verdict | Note |"));
            sb.AppendLine("| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | --- |");
            foreach (var x in a.LevelSnapshots)
                sb.AppendLine($"| {Num0(x.Concurrency)}{(x.IsSelected ? Loc.T(" · 选用", " · Selected") : "")} | {Num0(x.Planned)} / {Num0(x.Success)} | {Pct(x.SuccessRate, 1)} | {Num0(x.Throttled)} | {Num(x.TtftP95)} ms | {Pct(x.GoodRate, 1)} | {Num(x.TpsP50)} tok/s | {Num(x.OutputLenP50)} / {Num(x.OutputLenP90)} / {Num(x.OutputLenP99)} | {SignedPct(x.TpsChangePct)} | {Num(x.AvgInflight)} | {MdText(x.Health)} | {MdText(PlainVerdict(x.Verdict) + (string.IsNullOrWhiteSpace(x.ErrorSummary) ? "" : Loc.T("；", "; ") + x.ErrorSummary))} |");
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine(Loc.T("本次没有可展示的阶梯档位明细。", "No ladder tier details are available for this run.")).AppendLine();
        }

        // 附录
        sb.AppendLine(Loc.T("## 附录", "## Appendix")).AppendLine();
        // 五、口径、边界与公式
        sb.AppendLine(Loc.T("### 口径、边界与公式", "### Methodology, Boundaries & Formulas")).AppendLine();
        sb.AppendLine(Loc.F("- **测试负载**：{0}，约 {1} 输入 / {2} 输出上限；只用于测量服务能力",
            "- **Test Load**: {0}, ≈ {1} input / {2} output cap; used only to measure service capability",
            MdText(string.IsNullOrWhiteSpace(a.TestLoadName) ? Loc.T("未记录", "Not recorded") : a.TestLoadName), Num0(a.TestInputTokens), Num0(a.TestMaxTokens)));
        sb.AppendLine(Loc.F("- **缓存口径**：{0}；实测缓存读取占比（主档）{1}", "- **Cache Mode**: {0}; measured cache-read share (primary tier) {1}", MdText(CacheModeDisplay(a.CacheMode)), a.MeasuredCacheHitRate is double mh ? Pct(mh, 1) : "—"));
        sb.AppendLine(Loc.T("- **使用强度**：自动三档（轻量 0.6× / 日常 1.0× / 重度 2.0×）", "- **Usage Intensity**: auto (3 levels: Light 0.6× / Daily 1.0× / Heavy 2.0×)"));
        var contractRpm = a.ContractRpm > 0 ? Loc.F("{0} 次/分", "{0} req/min", Num0(a.ContractRpm)) : Loc.T("未填", "not set");
        var contractTpm = a.ContractTpm is > 0 ? Loc.F("{0} M token/分", "{0} M token/min", TpmM(a.ContractTpm)) : Loc.T("未填", "not set");
        var contractConc = a.ContractConcurrency is double cc ? Loc.F("{0} 路", "{0} streams", Num0(cc)) : Loc.T("未填", "not set");
        sb.AppendLine(Loc.F("- **合同 RPM / TPM / 并发**：{0} / {1} / {2}", "- **Contracted RPM / TPM / Concurrency**: {0} / {1} / {2}", contractRpm, contractTpm, contractConc)).AppendLine();
        sb.AppendLine(Loc.T("### 5.1 折算公式与体验口径", "### 5.1 Conversion Formulas & Experience Basis")).AppendLine();
        sb.AppendLine(Loc.T("- **每注册用户 RPM** = 活跃人均 RPM × 使用强度倍率（轻量 0.6× / 日常 1.0× / 重度 2.0×）× 忙时活跃比例 α × 峰值系数 β。",
            "- **RPM per Registered User** = active RPM per user × usage intensity factor (Light 0.6× / Daily 1.0× / Heavy 2.0×) × peak-hour active ratio α × peak factor β."));
        sb.AppendLine(Loc.T("- **每注册用户 TPM / 并发**：由该 RPM 与单请求输入/输出 token、平均请求时长推导。",
            "- **TPM / Concurrency per Registered User**: derived from that RPM together with per-request input/output tokens and average request duration."));
        sb.AppendLine(Loc.T("- **体验达标档**：在每个场景匹配的输入档内，取满足“无 429/错误、成功率 ≥99%、首字等待 P95 ≤ 该场景首字等待容忍上限、单流 TPS P50 ≥ 目标速度”的最高档；人数折算使用该档 × 0.7。",
            "- **Experience-Qualified Tier**: within each scenario's matched input tier, take the highest tier meeting no 429/errors, ≥99% success, first-token wait P95 ≤ the scenario's tolerance, and single-stream TPS P50 ≥ target speed; user conversion uses that tier × 0.7."));
        sb.AppendLine(Loc.T("- **可服务人数**：内部按 RPM、TPM、并发、prefill、decode 五项上限取最小；展示时保留 RPM、TPM、prefill、decode 等英文术语，括号中标注仍不足的输出侧 decode / 输入侧 prefill。",
            "- **Serviceable Users**: internally the minimum of the five limits (RPM, TPM, concurrency, prefill, decode); the report keeps the English terms RPM, TPM, prefill and decode and notes insufficient output-side decode / input-side prefill in parentheses."));
        sb.AppendLine(Loc.T("- **约束性质与阶段口径**：RPM、TPM 通常来自供应商配额（配额型）；并发安全值来自体验达标档 × 0.7 的规划值，部分供应商也可能设置显式并发限制；prefill（首 Token 之前处理输入）与 decode（首 Token 之后持续生成输出）均为实测服务能力上限（实测吞吐 × 0.7），不是供应商可直接配置的配额，提升依赖扩容实例/GPU、推理优化、换更快模型或降低输入输出负载。TTFT（首字等待）= 排队 + prefill + 首个输出 token；单流 TPS / 出字速度反映单请求 decode 快慢，decode 输出容量反映整个服务的总输出吞吐。",
            "- **Constraint Types & Stage Basis**: RPM and TPM usually come from provider quotas; the concurrency safety value is a planning value from the experience-qualified tier × 0.7, and some providers may impose an explicit concurrency limit. prefill (processing input before the first token) and decode (generating output after the first token) are measured service capacity limits (measured throughput × 0.7), not quotas a provider can configure directly; improving them depends on adding instances/GPUs, inference optimization, a faster model, or lower input/output load. TTFT (first-token wait) = queuing + prefill + first output token; single-stream TPS / streaming speed reflects per-request decode speed, while decode output capacity reflects aggregate output throughput of the service."));
        sb.AppendLine(Loc.T("- **宣称 RPM / TPM**：手工填写的服务商宣称值优先，留空时取 429 报错中的数值，仍无则显示 —；只与实测值并列展示，不参与容量折算，也不据以判定真伪。429 中的数值可能是分组共享或上游总额度，归属不确定；短时压测折算的速率受测试窗口影响，不能直接当作长期可持续能力。",
            "- **Claimed RPM / TPM**: provider claims entered manually take priority; when blank, numeric hints in 429 responses are used; if still unavailable, — is shown. They are displayed alongside measured values only, are not used in capacity conversion, and are not used to judge truthfulness. Values in 429 messages may reflect a shared-group or upstream quota with uncertain scope; short-window extrapolated rates are not long-term sustainable capacity."));
        sb.AppendLine(Loc.T("- **最紧场景**：自动取日常强度下可服务注册人数最少的已验证场景（匹配输入档因小样本偶发 429 提前终止的低置信场景不参与）；**阶梯观测**：“首字等待达标占比”统一按 2,000 ms 观察口径，“单流速度变化”以该输入档最低可用样本档位为基准，“最后健康档”只按无 429/错误且成功率 ≥99% 判定。",
            "- **Tightest Scenario**: automatically the verified scenario with the fewest serviceable registered users at Daily intensity (scenarios whose matched input tier stopped early on a small-sample sporadic 429 are low-confidence and excluded); **ladder observation**: “First-Token Wait Within Target Rate” uses a uniform 2,000 ms observation basis, “Single-Stream Speed Change” uses the lowest usable sample tier of that input bucket, and “Last Healthy Tier” only checks no 429/errors and ≥99% success."));
        if (!string.IsNullOrWhiteSpace(a.SafeConcurrencyBasis))
            sb.AppendLine(Loc.F("- **主档吞吐安全并发口径**：{0}", "- **Main-tier throughput safe concurrency**: {0}", MdText(a.SafeConcurrencyBasis)));
        sb.AppendLine();
        sb.AppendLine(Loc.T("### 5.2 体验标准与保守性说明", "### 5.2 Experience Standards & Conservative Basis")).AppendLine();
        sb.AppendLine(Loc.T("> 本报告给出的是**偏保守的体验达标规划容量**，不是纯吞吐极限：先用各场景首字等待 P95 体验门槛淘汰不达标档位，再在合格档基础上乘 0.7 安全系数；因此人数可能明显低于只看“不限流/成功率”的乐观口径，但更接近用户实际可感知的可用容量。",
            "> This report provides a **conservative experience-qualified planning capacity**, not a raw throughput ceiling: tiers failing each scenario's first-token wait P95 threshold are excluded first, then the qualified tier is multiplied by a 0.7 safety factor. User counts may therefore be notably lower than an optimistic “no throttling / success rate only” view, but are closer to capacity users can actually experience.")).AppendLine();
        var mdExperienceScenarios = scenarios.GroupBy(x => x.Scenario.Key).Select(g => g.First()).ToList();
        if (mdExperienceScenarios.Count > 0)
        {
            sb.AppendLine(Loc.T("| 场景 | 首字等待 P95 上限 | 目标单流速度 | 设定依据 |", "| Scenario | First-Token Wait P95 Tolerance | Target Single-Stream Speed | Basis |"));
            sb.AppendLine("| --- | ---: | ---: | --- |");
            foreach (var sc in mdExperienceScenarios)
                sb.AppendLine($"| {MdText(ScenarioName(sc))} | {sc.Scenario.TtftSloMs / 1000.0:0.#} s | {Num(sc.Scenario.TargetStreamTps)} tok/s | {MdText(SloStandardBasis(sc.Scenario.Key))} |");
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine(Loc.T("| 场景 | 首字等待 P95 上限 | 目标单流速度 | 设定依据 |", "| Scenario | First-Token Wait P95 Tolerance | Target Single-Stream Speed | Basis |"));
            sb.AppendLine("| --- | ---: | ---: | --- |");
            foreach (var sc in ServiceAssessmentService.DefaultScenarios)
                sb.AppendLine($"| {MdText(sc.Name)} | {sc.TtftSloMs / 1000.0:0.#} s | {Num(sc.TargetStreamTps)} tok/s | {MdText(SloStandardBasis(sc.Key))} |");
            sb.AppendLine();
        }
        sb.AppendLine(Loc.T("> " + SloStandardSource, "> " + SloStandardSource)).AppendLine();
        sb.AppendLine(Loc.T("- **分位而非均值**：采用 首字等待 P95，要求 95% 的成功请求满足体验阈值；均值/中位数达标但尾部严重卡顿的档位会被淘汰。",
            "- **Percentile, Not Average**: First-token wait P95 requires 95% of successful requests to meet the experience threshold; tiers with acceptable means/medians but severe tail latency are excluded."));
        sb.AppendLine(Loc.T("- **多条件同时满足**：无 429/错误、成功率 ≥99%、首字等待 P95 达标、单流 TPS P50 达标，任一不满足即整档不用。",
            "- **All Gates Must Pass**: no 429/errors, success rate ≥99%, first-token wait P95 within tolerance and single-stream TPS P50 at or above target—failing any one disqualifies the entire tier."));
        sb.AppendLine(Loc.T("- **再乘 0.7 安全系数**：合格档的并发、RPM、TPM、prefill、decode 能力均按 70% 折算，为突发、重试与上游抖动留出余量。",
            "- **Additional 0.7 Safety Factor**: the qualified tier's concurrency, RPM, TPM, prefill and decode capacities are scaled to 70%, leaving headroom for bursts, retries and upstream jitter."));
        sb.AppendLine(Loc.T("- **输入档不硬套**：场景只采用同量级输入档；不匹配或落在档位中点时标为“未验证”，不拿小上下文成绩外推大上下文；样本不足也会提示仅供参考。",
            "- **No Forced Input-Tier Substitution**: scenarios use only same-scale input tiers; unmatched scenarios or exact midpoint cases are marked “not verified” instead of extrapolating small-context results; small samples are flagged as reference only."));
        sb.AppendLine(Loc.T("- **缓存只减 prefill**：冷缓存口径不做缓存折算；热缓存口径按实测缓存读取调整 prefill 压力。若瓶颈是 RPM、并发或 decode，缓存不会增加可服务人数。",
            "- **Cache Only Relieves Prefill**: the cold-cache mode applies no cache conversion; the warm-cache mode adjusts prefill pressure by the measured cache reads. If the bottleneck is RPM, concurrency or decode, caching does not increase serviceable users."));
        sb.AppendLine(Loc.T("- **因此**：报告人数是偏保守的规划基线，适合容量评估与预算/扩容决策；极限压测或放宽体验要求后可能服务更多人，但不代表稳定体验承诺。",
            "- **Therefore**: reported user counts are a conservative planning baseline for capacity assessment and budget/scaling decisions; extreme load or a relaxed experience requirement may serve more users, but that is not a stable experience commitment.")).AppendLine();
        sb.AppendLine(Loc.T("### 5.3 测试条件与边界", "### 5.3 Test Conditions & Limitations")).AppendLine();
        sb.AppendLine(MdText(string.IsNullOrWhiteSpace(a.TestConditions) ? "—" : a.TestConditions)).AppendLine();
        if (!string.IsNullOrWhiteSpace(a.Warning))
            sb.AppendLine(Loc.F("> **需要注意**：{0}", "> **Note**: {0}", MdText(a.Warning))).AppendLine();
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

        AppendQuotaSnapshotMd(sb, a);
        if (a.ScenarioBands.Count > 0 && scenarios.Count > 0)
        {
            var bandHeaders = string.Join(" | ", a.ScenarioBands.Select(b => b.Label));
            sb.AppendLine(Loc.T("### 使用强度矩阵（轻量 / 日常 / 重度）", "### Usage-Intensity Matrix (Light / Daily / Heavy)")).AppendLine();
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
            sb.AppendLine(Loc.T("> 每个场景先取首字等待 P95 达标的体验达标档，再在轻量 / 日常 / 重度三档下对 RPM、TPM、并发、prefill、decode 五项上限取最小值；数值为注册人数，忙时活跃人数 = 注册人数 × α。",
                "> For each scenario, first take the experience-qualified tier (first-token wait P95 within tolerance), then take the minimum of the five limits at Light / Daily / Heavy; values are registered users, and peak-hour active users = registered users × α.")).AppendLine();
        }
        sb.AppendLine(Loc.T("### 指标怎么读", "### How to Read the Metrics")).AppendLine();
        if (metrics.Count > 0)
        {
            sb.AppendLine(Loc.T("| 层 | 指标 | 值 | 高了意味着 | 低了意味着 |", "| Layer | Metric | Value | Higher Means | Lower Means |"));
            sb.AppendLine("| --- | --- | ---: | --- | --- |");
            foreach (var m in metrics)
                sb.AppendLine($"| {MdText(string.IsNullOrWhiteSpace(m.Layer) ? "—" : m.Layer)} | {MdText(string.IsNullOrWhiteSpace(m.Name) ? "—" : m.Name)} | {MdText(MetricWithUnit(m.Value, m.Unit))} | {MdText(string.IsNullOrWhiteSpace(m.HighMeans) ? "—" : m.HighMeans)} | {MdText(string.IsNullOrWhiteSpace(m.LowMeans) ? "—" : m.LowMeans)} |");
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine(Loc.T("本次评估未提供指标说明明细。", "This assessment did not provide a metric explanation list.")).AppendLine();
        }

        AppendResearchAppendixMd(sb);

        sb.AppendLine("---").AppendLine();
        sb.AppendLine(Loc.F("由 Token Lens 于 {0} 生成。结果为实测快照，网络与服务波动会影响复测结果；人数折算基于假设，实际受忙时活跃比例与业务分布影响。",
            "Generated by Token Lens at {0}. Results are measured snapshots; network and service fluctuations may affect re-tests. User-capacity estimates are based on assumptions and are affected by peak-hour active ratio and traffic distribution.",
            stamp));

        return sb.ToString();
    }
}
