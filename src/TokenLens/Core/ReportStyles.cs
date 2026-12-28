namespace MultimodalTool.Core;

/// <summary>
/// 报告共享样式与各报告本地样式、全局规范样式的组合入口。
/// 顺序：BaseCss → 报告本地 Css（保留各报告主题覆盖）→ NormalizeCss（跨报告一致性规范）。
/// </summary>
internal static class ReportStyles
{
    public const string BaseCss = """
    :root{--ink:#111827;--muted:#6b7280;--line:#e5e7eb;--bg:#f5f7fb;--card:#fff;
    --accent:#4f46e5;--accent-soft:#eef2ff;--accent-2:#6366f1;--soft:#eef2ff;--soft-line:#e0e7ff;
    --ok:#15803d;--ok-soft:#ecfdf5;--warn:#b45309;--warn-soft:#fffbeb;--bad:#b91c1c;--bad-soft:#fef2f2}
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
    .section{background:var(--card);border:1px solid var(--line);border-radius:14px;
      padding:26px 28px;margin-top:16px;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .section h2{margin:0 0 16px;font-size:18px;display:flex;align-items:center;gap:9px}
    .section h2::before{content:"";width:4px;height:18px;border-radius:2px;background:var(--accent)}
    .section h3{margin:22px 0 10px;font-size:14.5px;color:#374151}
    .cards{display:grid;grid-template-columns:repeat(4,1fr);gap:14px;margin:20px 0 6px}
    .card{background:#fff;border:1px solid var(--line);border-radius:12px;padding:16px 18px;box-shadow:0 1px 2px rgba(16,24,40,.04)}
    .card .k{font-size:12.5px;color:var(--muted);margin-bottom:6px}
    .card .v{font-size:24px;font-weight:700;font-variant-numeric:tabular-nums}
    .card .v small{font-size:12px;font-weight:500;color:var(--muted);margin-left:3px}
    .card .d{font-size:12px;color:var(--muted);margin-top:5px;line-height:1.55}
    table{width:100%;border-collapse:collapse;font-size:13px}
    th,td{padding:10px 12px;border-bottom:1px solid var(--line);text-align:left;vertical-align:middle}
    th{font-size:12px;letter-spacing:.2px;color:var(--muted);background:#fafbfe;font-weight:600;white-space:nowrap}
    td.num{font-variant-numeric:tabular-nums;white-space:nowrap}
    tbody tr:hover td{background:#f8faff}
    .toc{position:sticky;top:0;z-index:50;display:flex;gap:7px;overflow-x:auto;padding:10px 2px;
      margin:14px 0 0;background:rgba(245,247,251,.92);backdrop-filter:blur(10px);
      border-bottom:1px solid rgba(229,231,235,.75);scrollbar-width:none}
    .toc::-webkit-scrollbar{display:none}
    .toc a{flex:0 0 auto;font-size:12px;line-height:1;color:#475467;text-decoration:none;
      padding:7px 11px;border-radius:999px;border:1px solid var(--line);background:#fff}
    .toc a:hover{border-color:#c7d2fe;color:var(--accent)}
    .toc a.active{color:var(--accent);border-color:#c7d2fe;background:#eef2ff;font-weight:600}
    details.fold{border:1px solid var(--line);border-radius:12px;padding:10px 16px 12px;margin:10px 0;background:#fafbfe}
    details.fold>summary{cursor:pointer;font-size:13px;font-weight:600;color:var(--accent);list-style:none;width:fit-content;max-width:100%}
    details.fold>summary::-webkit-details-marker{display:none}
    details.fold>summary::before{content:"▸";display:inline-block;width:16px;color:var(--accent)}
    details.fold[open]>summary::before{content:"▾"}
    details.fold>summary:hover{color:#1d4ed8}
    details.fold[open]>summary{margin-bottom:8px}
    details.fold table{background:#fff}
    .section h2,details.fold>summary{scroll-margin-top:64px}
    .footer{text-align:center;color:#9ca3af;font-size:11.5px;margin-top:26px;line-height:1.9}

    """;

    public const string NormalizeCss = """
    /* 容器内纵向滚动 + 表头吸顶；长表在卡片内部滚动，不依赖页面滚动 */
    .table-scroll{overflow-x:auto;overflow-y:auto;max-height:72vh}
    .table-scroll th,.table-scroll thead th{position:sticky;top:0;z-index:3;background:#fafbfe;box-shadow:inset 0 -1px 0 var(--line)}
    .table-scroll th:first-child,.table-scroll.tall th:first-child{z-index:4;background:#fafbfe}
    /* 数值列统一右对齐与等宽数字 */
    .num{font-variant-numeric:tabular-nums}
    th.num,td.num,.num{text-align:right}
    /* 原生 pre 与长内联内容默认不撑破卡片 */
    pre{max-width:100%;white-space:pre-wrap;word-break:break-word;overflow-wrap:anywhere}
    details.fold>summary{max-width:100%}
    @media print{
      .table-scroll,.table-scroll.tall{max-height:none!important;overflow:visible!important}
      th,.table-scroll th,.table-scroll thead th,.table-scroll.tall thead th,
      .table-scroll th:first-child,.table-scroll.tall th:first-child{position:static!important;top:auto!important}
    }
    @media (max-width:720px){
      body,.page,.section,.card,details.fold{min-width:0}
      .hero{padding:20px}
      .hero .brand{flex-wrap:wrap;row-gap:6px}
      .hero .brand img{flex:none}
      .hero .brand .wordmark{white-space:nowrap;flex:none}
      .hero .brand .ver{order:3;margin-left:auto;flex:none}
      .hero .brand .tagline{order:4;flex-basis:100%;margin-left:0;padding-left:0;border-left:0;white-space:nowrap}
      .hero .sub,.hero .meta span{max-width:100%;overflow-wrap:anywhere}
      .cards,.cards.cards-primary,.cards.cards-5,.cards.cards-4,.cards.cards-3,.cards.cards-2{grid-template-columns:repeat(2,minmax(0,1fr))}
      .stat-grid{grid-template-columns:repeat(2,minmax(0,1fr))}
      .advice,.media-grid{grid-template-columns:minmax(0,1fr)}
      .conds,.envelope{grid-template-columns:repeat(2,minmax(0,1fr))}
      .card,.stat,.shot,.env,.cond{min-width:0}
      .verdict{flex-wrap:wrap}
      .verdict .desc{min-width:0}
      details.fold>summary{overflow-wrap:break-word}
    }

    /* 首屏结论区（conc- 前缀，避免与报告原有类冲突） */
    .conc-lead{background:var(--accent-soft,#eef2ff);color:#1e293b;border-left:3px solid var(--accent);
      border-radius:8px;padding:12px 14px;font-weight:600;margin:0 0 12px;font-size:14px;line-height:1.65;overflow-wrap:anywhere}
    .conc-cards{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:12px;margin-bottom:12px}
    .conc-cards-single{grid-template-columns:minmax(0,1fr)}
    .conc-card{background:var(--card,#fff);border:1px solid var(--line);border-radius:12px;padding:14px 16px;
      box-shadow:0 1px 2px rgba(16,24,40,.04);min-width:0;overflow-wrap:anywhere}
    .conc-risk-single{box-shadow:none}
    .conc-k{font-size:12px;color:var(--muted);display:flex;flex-wrap:wrap;justify-content:space-between;align-items:center;gap:6px;line-height:1.4}
    .conc-big{font-size:18px;font-weight:700;margin:8px 0 5px;color:var(--ink);line-height:1.4;overflow-wrap:anywhere;word-break:break-word}
    .conc-sub{font-size:12px;color:#334155;line-height:1.55;overflow-wrap:anywhere}
    .conc-badge{display:inline-block;border-radius:999px;padding:1px 8px;font-size:11px;font-weight:600;line-height:1.5;white-space:nowrap;flex:none}
    .conc-badge-g{background:var(--ok-soft,#ecfdf5);color:var(--ok,#15803d)}
    .conc-badge-b{background:var(--accent-soft,#eef2ff);color:var(--accent,#4f46e5)}
    .conc-badge-o{background:var(--warn-soft,#fffbeb);color:var(--warn,#b45309)}
    .conc-badge-r{background:var(--bad-soft,#fef2f2);color:var(--bad,#b91c1c)}
    .conc-badge-n{background:#f8fafc;border:1px solid var(--line)}
    .conc-table{width:100%;border-collapse:collapse;font-size:12.5px;background:var(--card,#fff)}
    .conc-table th,.conc-table td{padding:9px 12px;border-bottom:1px solid var(--line);vertical-align:middle}
    .conc-table th{font-size:12px;font-weight:600;color:var(--muted);background:#fafbfe;white-space:nowrap;text-align:left}
    .conc-table th.num,.conc-table td.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}
    .conc-table th:first-child,.conc-table td:first-child{text-align:left}
    .conc-table th:last-child,.conc-table td:last-child{padding-left:18px}
    .conc-table td:first-child{min-width:130px;white-space:normal;overflow-wrap:anywhere;word-break:break-word;max-width:260px;font-weight:600;color:var(--ink)}
    .conc-table td.conc-use{white-space:normal;overflow-wrap:anywhere;min-width:170px;color:#334155;font-weight:400}
    .conc-note{font-size:11.5px;color:var(--muted);line-height:1.55;margin:2px 0 8px;overflow-wrap:anywhere}
    .conc-suggestion{font-size:12.5px;color:#334155;line-height:1.65;margin:0 0 4px;overflow-wrap:anywhere}
    .conc-suggestion b{color:var(--ink)}
    .conc-fold-p{margin:6px 0;font-size:12.5px;line-height:1.65;color:#334155;overflow-wrap:anywhere}
    @media (max-width:900px){
      .conc-cards{grid-template-columns:repeat(auto-fit,minmax(220px,1fr))}
    }
    @media (max-width:560px){
      .conc-cards,.conc-cards-single{grid-template-columns:minmax(0,1fr)}
      .conc-table th,.conc-table td{padding:8px 9px}
      .conc-table th:last-child,.conc-table td:last-child{padding-left:10px}
      .conc-table td.conc-use{min-width:140px}
    }
    @media print{
      .conc-lead{background:var(--accent-soft,#eef2ff)!important;color:#1e293b!important;print-color-adjust:exact;-webkit-print-color-adjust:exact;
        font-size:9.5pt;padding:8px 10px;margin:0 0 8px}
      .conc-cards,.conc-cards-single{grid-template-columns:repeat(3,minmax(0,1fr))!important;gap:8px;margin-bottom:8px}
      .conc-card,.conc-table tr{break-inside:avoid;box-shadow:none}
      .conc-card{padding:8px 10px;border-radius:8px}
      .conc-big{font-size:11pt;margin:4px 0 3px}
      .conc-sub{font-size:8pt;line-height:1.45}
      .conc-k{font-size:8.5pt}
      .conc-badge{print-color-adjust:exact;-webkit-print-color-adjust:exact;font-size:7.5pt;padding:0 5px}
      .conc-table{font-size:8.5pt}
      .conc-table th,.conc-table td{padding:3px 5px}
      .conc-table td:first-child{max-width:none}
      .conc-table td.conc-use{min-width:0}
      .conc-note{font-size:8pt;margin:0 0 2mm}
      .conc-suggestion{font-size:8.5pt;margin:0 0 2mm}
      .conc-fold-p{font-size:8.5pt;line-height:1.5;margin:3px 0}
    }

    """;

    public static string Compose(string localCss) => BaseCss + localCss + NormalizeCss;
}
