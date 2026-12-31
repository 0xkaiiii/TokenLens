namespace MultimodalTool.Core;

/// <summary>服务能力对比表报告的独立样式（紧凑对比表版式）。</summary>
internal static class ServiceAssessmentCompareStyle
{
    public const string Css = """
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
}/* 容器内纵向滚动 + 表头吸顶；长表在卡片内部滚动，不依赖页面滚动 */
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

/* ===== 政企风格对比表 ===== */
body{background:#eef1f5}
.doc-head{background:#fff;border:1px solid var(--line);border-top:3px solid #263140;border-radius:10px;padding:22px 30px 18px;box-shadow:0 1px 2px rgba(16,24,40,.05)}
.dh-top{display:flex;align-items:center;gap:10px;padding-bottom:11px;border-bottom:1px solid var(--line);color:var(--muted);font-size:12px;line-height:1}
.dh-top img{width:24px;height:24px;border-radius:6px;background:#fff;padding:2px;object-fit:contain;border:1px solid var(--line)}
.dh-top b{color:#1b2430;font-size:14px;letter-spacing:.4px}
.dh-kicker{margin-left:auto;font-size:10.5px;letter-spacing:2.4px;color:#9aa5b4}
.dh-title{margin:16px 0 4px;font-size:26px;font-weight:700;letter-spacing:1.5px;color:#18212c}
.dh-sub{margin:0 0 14px;font-size:13px;color:#4b5563;line-height:1.7}
.dh-meta{display:flex;flex-wrap:wrap;gap:6px 28px;font-size:12.5px;color:#4b5563;line-height:1.7}
.dh-meta b{color:#18212c;font-weight:600;margin-right:6px}

.card-body{background:#fff;border:1px solid var(--line);border-radius:10px;padding:16px 16px 14px;margin-top:14px;box-shadow:0 1px 2px rgba(16,24,40,.05)}
.formal{min-width:1180px;table-layout:fixed;width:100%;font-size:12.5px;border-collapse:collapse}
.formal th,.formal td{padding:10px 12px;vertical-align:top;white-space:normal}
.formal thead th{background:#f4f6f9;color:#18212c;border-top:2px solid #263140;border-bottom:1.5px solid #263140;padding:14px 12px 12px;text-align:left}
.formal thead th + th{border-left:1px solid #e1e6ee}
.formal thead th.th-idx{width:182px;background:#f4f6f9;color:#263140;font-size:12.5px;font-weight:700;letter-spacing:1.2px;vertical-align:middle}
.formal .th-rank{display:inline-block;font-size:10.5px;font-weight:700;letter-spacing:.6px;border-radius:4px;background:#fff;border:1px solid #cdd6e2;color:#3e4b5c;padding:1px 7px;margin-bottom:7px}
.formal .th-model{display:block;font-size:13px;font-weight:700;color:#18212c;line-height:1.45;word-break:break-all}
.formal .th-prov{display:inline-block;margin:5px 0 4px;font-size:11px;font-weight:700;border-radius:999px;padding:1px 9px;line-height:1.6;white-space:nowrap}
.formal .th-prov.p1{background:#eef2ff;color:#3730a3}
.formal .th-prov.p2{background:#f5f3ff;color:#5b21b6}
.formal .th-prov.p3{background:#eff6ff;color:#1e40af}
.formal .th-prov.p4{background:#ecfeff;color:#155e75}
.formal .th-prov.p5{background:#ecfdf5;color:#047857}
.formal .th-ep{display:block;font-size:11px;color:#4b5563;line-height:1.55;word-break:break-all;font-weight:400}
.formal .th-time{display:block;font-size:11px;color:#9aa5b4;line-height:1.55;font-weight:400}
.formal tbody td{border-bottom:1px solid #e8ebf0}
.formal tbody tr.cat td{background:#edf0f4;color:#263140;font-weight:700;font-size:12.5px;letter-spacing:.5px;padding:8px 12px;border-bottom:1px solid #d5dce5}
.formal td.metric{background:#fafbfc;font-weight:700;color:#18212c;border-right:1px solid #e8ebf0}
.formal td.metric .code{display:inline-block;min-width:28px;font-size:11px;font-weight:700;color:#5b6675;font-variant-numeric:tabular-nums;letter-spacing:.2px}
.formal td.metric small{display:block;font-size:11px;font-weight:400;color:#6b7280;margin-top:3px;line-height:1.55;padding-left:28px}
.formal td.c{line-height:1.5}
.formal td.c .v{display:block;font-size:13.5px;font-weight:600;color:#18212c;font-variant-numeric:tabular-nums}
.formal td.c .s{display:block;font-size:11px;color:#6b7280;font-weight:400;margin-top:2px;line-height:1.55}
.formal td.c.best{background:#f2f8f4}
.formal td.c.best .v{color:#0f6b45;font-weight:700}
.formal tbody tr:hover td{background:#f8fafc}
.mini-pill{display:inline-block;font-size:12px;font-weight:700;border-radius:999px;padding:2px 11px;border:1px solid transparent;white-space:nowrap}
.mini-pill.g{background:#ecfdf5;color:#15803d;border-color:#bbf7d0}
.mini-pill.o{background:#fffbeb;color:#b45309;border-color:#fde68a}
.mini-pill.r{background:#fef2f2;color:#b91c1c;border-color:#fecaca}
.mini-pill.b{background:#eef2ff;color:#3730a3;border-color:#c7d2fe}
.mini-pill.n{background:#f1f5f9;color:#475569;border-color:#cbd5e1}

.sub-head{display:flex;align-items:baseline;flex-wrap:wrap;gap:4px 10px;margin:0 0 10px;font-size:14.5px;font-weight:700;color:#18212c;letter-spacing:.6px;line-height:1.4}
.sub-head::before{content:"";width:3px;height:15px;border-radius:1px;background:#263140;align-self:center}
.sub-head .sh-note{font-size:11.5px;font-weight:400;color:var(--muted);letter-spacing:0}
.req-table{width:100%;min-width:880px;border-collapse:collapse;font-size:12.5px}
.req-table th,.req-table td{padding:9px 12px;border-bottom:1px solid #e8ebf0;text-align:left;vertical-align:middle;white-space:nowrap}
.req-table th{background:#f4f6f9;color:#263140;font-size:12px;font-weight:700;border-top:2px solid #263140;border-bottom:1.5px solid #263140;letter-spacing:.3px}
.req-table th.num,.req-table td.num{text-align:right;font-variant-numeric:tabular-nums}
.req-table td.scene{font-weight:700;color:#18212c}
.req-table td.txt{white-space:normal;color:#4b5563;line-height:1.6}
.req-table tbody tr:hover td{background:#f8fafc}
.req-tag{display:inline-block;font-size:11px;line-height:16px;border-radius:999px;padding:0 8px;font-weight:600;border:1px solid #d5dce5;background:#f8fafc;color:#4b5563;white-space:nowrap}
.req-tag.warn{background:#fffbeb;border-color:#fde68a;color:#92400e}

.notes-grid{display:grid;grid-template-columns:minmax(0,0.92fr) minmax(0,1.5fr);gap:14px;margin-top:0}
.notes-card{border:1px solid var(--line);border-radius:10px;padding:13px 16px 10px;background:#fbfcfe}
.nc-title{font-size:12.5px;font-weight:700;color:#263140;letter-spacing:.5px;margin-bottom:6px;padding-left:9px;border-left:3px solid #263140;line-height:1.35}
.notes-card ul,.notes-card ol{margin:0;padding-left:19px}
.notes-card li{margin:5px 0;font-size:12px;line-height:1.7;color:#475467}
.notes-card li b{color:#1f2937}
.notes-card li .k{font-weight:700;color:#0f172a}
@media print{.page{padding:0}.card-body,.doc-head{box-shadow:none}.formal{min-width:0;font-size:8pt}.notes-grid{grid-template-columns:minmax(0,0.92fr) minmax(0,1.5fr)}.notes-card{break-inside:avoid}}
@media (max-width:860px){.notes-grid{grid-template-columns:minmax(0,1fr)}.dh-kicker{display:none}}
""";
}
