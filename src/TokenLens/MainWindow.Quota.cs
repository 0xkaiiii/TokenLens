using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class MainWindow
{
    public sealed class QuotaRow
    {
        public string 维度 { get; set; } = "";
        public string 最后成功 { get; set; } = "";
        public string 首个429 { get; set; } = "";
        public string 限流次数 { get; set; } = "";
        public string 超时 { get; set; } = "";
        public string 行为 { get; set; } = "";
        public string 建议安全值 { get; set; } = "";
        public string 单流TPS { get; set; } = "";
        public string 置信度 { get; set; } = "";
        public string 备注 { get; set; } = "";
    }

    private CancellationTokenSource? _quotaCts;
    private QuotaOutcome? _quotaOutcome;
    private DateTime _quotaTime;
    private string _quotaBaseUrl = "";
    private string _quotaModel = "";
    private string _quotaProtocol = "";
    private bool _quotaScenarioApplying;
    private Func<string>? _quotaStatusProvider;
    private Func<string>? _quotaSummaryProvider;

    private static string QuotaScenarioName(int scenarioIndex) => scenarioIndex switch
    {
        0 => Loc.T("轻量客服", "Lightweight Support"),
        1 => Loc.T("知识库问答", "Knowledge Base Q&A"),
        2 => Loc.T("长文写作", "Long-form Writing"),
        3 => Loc.T("编码/Agent", "Coding / Agent"),
        4 => Loc.T("全量边界", "Full Boundary"),
        _ => Loc.T("自定义", "Custom"),
    };

    private static string QuotaReportBaseName(DateTime time, string extension)
        => $"{Loc.T("配额与限流画像", "Quota_Rate_Limit_Profile")}_{time:yyyyMMdd_HHmmss}.{extension}";

    private void SetQuotaStatus(Func<string> provider)
    {
        _quotaStatusProvider = provider;
        QuotaStatusText.Text = provider();
    }

    private void SetQuotaStatus(string zh, string en) =>
        SetQuotaStatus(() => Loc.T(zh, en));

    private void SetQuotaSummary(Func<string>? provider)
    {
        _quotaSummaryProvider = provider;
        if (provider is not null) QuotaSummaryText.Text = provider();
    }

    /// <summary>语言切换后刷新代码设置的文案，保留输入、选择与探测结果。</summary>
    private void RefreshQuotaLanguage()
    {
        if (QuotaStatusText is null || QuotaSummaryText is null || QuotaGrid is null) return;
        BuildQuotaGrid();
        if (_quotaStatusProvider is not null)
            QuotaStatusText.Text = _quotaStatusProvider();
        if (_quotaSummaryProvider is not null)
            QuotaSummaryText.Text = _quotaSummaryProvider();
        if (_quotaOutcome is not null && QuotaGrid.ItemsSource is not null)
            QuotaGrid.ItemsSource = BuildQuotaRows(_quotaOutcome);
    }

    /// <summary>场景 → 维度映射：0 轻量客服、1 知识库问答、2 长文写作、3 编码/Agent、4 全量边界、5 自定义。</summary>
    private void ApplyQuotaScenario(int scenarioIndex)
    {
        if (QuotaScenarioBox is null) return;
        QuotaDimension dimensions;
        switch (scenarioIndex)
        {
            case 0:
                dimensions = QuotaDimension.Rpm | QuotaDimension.Concurrency;
                break;
            case 1:
                dimensions = QuotaDimension.Tpm | QuotaDimension.Concurrency;
                break;
            case 2:
                dimensions = QuotaDimension.Tpm | QuotaDimension.Concurrency;
                break;
            case 3:
                dimensions = QuotaDimension.Rpm | QuotaDimension.Tpm | QuotaDimension.Concurrency;
                break;
            case 4:
                dimensions = QuotaDimension.All;
                break;
            default:
                return;
        }

        _quotaScenarioApplying = true;
        try
        {
            if (QuotaRpmCheck is not null) QuotaRpmCheck.IsChecked = (dimensions & QuotaDimension.Rpm) != 0;
            if (QuotaTpmCheck is not null) QuotaTpmCheck.IsChecked = (dimensions & QuotaDimension.Tpm) != 0;
            if (QuotaInputTpmCheck is not null) QuotaInputTpmCheck.IsChecked = (dimensions & QuotaDimension.InputTpm) != 0;
            if (QuotaOutputTpmCheck is not null) QuotaOutputTpmCheck.IsChecked = (dimensions & QuotaDimension.OutputTpm) != 0;
            if (QuotaConcurrencyCheck is not null) QuotaConcurrencyCheck.IsChecked = (dimensions & QuotaDimension.Concurrency) != 0;
            if (QuotaAdvancedExpander is not null && (dimensions & (QuotaDimension.InputTpm | QuotaDimension.OutputTpm)) != 0)
                QuotaAdvancedExpander.IsExpanded = true;
        }
        finally
        {
            _quotaScenarioApplying = false;
        }
    }

    internal void ApplyDefaultQuotaScenario()
    {
        if (QuotaScenarioBox is null) return;
        // XAML 初始化时 CheckBox 的 Checked 事件可能先把场景推到「自定义」，
        // 启动时统一回到默认的「轻量客服」，保证场景与维度一致。
        _quotaScenarioApplying = true;
        try
        {
            QuotaScenarioBox.SelectedIndex = 0;
        }
        finally
        {
            _quotaScenarioApplying = false;
        }
        ApplyQuotaScenario(0);
    }

    private void QuotaScenario_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (QuotaScenarioBox is null || _quotaScenarioApplying || QuotaScenarioBox.SelectedIndex < 0) return;
        ApplyQuotaScenario(QuotaScenarioBox.SelectedIndex);
    }

    private void QuotaDimension_Changed(object sender, RoutedEventArgs e)
    {
        if (_quotaScenarioApplying) return;
        if (QuotaScenarioBox is null || QuotaScenarioBox.SelectedIndex == 5) return;
        _quotaScenarioApplying = true;
        try
        {
            QuotaScenarioBox.SelectedIndex = 5;
        }
        finally
        {
            _quotaScenarioApplying = false;
        }
    }

    private string CurrentQuotaScenarioName()
    {
        if (QuotaScenarioBox?.SelectedItem is ComboBoxItem item)
        {
            var content = item.Content?.ToString();
            if (!string.IsNullOrWhiteSpace(content)) return content;
            if (!string.IsNullOrWhiteSpace(item.Tag?.ToString())) return item.Tag.ToString()!;
        }
        var index = QuotaScenarioBox?.SelectedIndex ?? -1;
        return QuotaScenarioName(index is >= 0 and <= 5 ? index : 5);
    }

    private static IReadOnlyList<(string Header, string Prop, double Width, string Tip)> QuotaColumns() => new[]
    {
        (Loc.T("维度", "Dimension"), "维度", 150.0, ""),
        (Loc.T("最后成功", "Last Success"), "最后成功", 120.0,
            Loc.T("未触发限流的最高档，单位见维度",
                "Highest level without throttling; see Dimension for units")),
        (Loc.T("首个 429", "First 429"), "首个429", 110.0,
            Loc.T("第一次触发限流的档位", "Level where throttling first occurred")),
        (Loc.T("429", "Rate-limit Count"), "限流次数", 70.0,
            Loc.T("本次探测中收到的 429 次数", "Number of HTTP 429 responses received in this probe")),
        (Loc.T("超时", "Timeout"), "超时", 65.0,
            Loc.T("被客户端判为超时的请求数", "Number of requests timed out by the client")),
        (Loc.T("行为", "Behavior"), "行为", 110.0,
            Loc.T("硬拒绝 / 排队 / 超时", "Hard reject / queue / timeout")),
        (Loc.T("建议安全值", "Suggested Safe Value"), "建议安全值", 120.0,
            Loc.T("最后成功值 × 0.7", "Last Success value × 0.7")),
        (Loc.T("单流 tok/s", "Single-stream tok/s"), "单流TPS", 100.0,
            Loc.T("每一路请求平均每秒生成多少 token",
                "Average generated tokens per second per stream")),
        (Loc.T("置信度", "Confidence"), "置信度", 80.0,
            Loc.T("低：样本/预算不足或档位受限；备注列给出具体原因与建议。",
                "Low: insufficient samples/budget or a truncated level; see Notes for details and advice.")),
        (Loc.T("备注", "Notes"), "备注", 320.0,
            Loc.T("探测说明、上限区间、置信度与 Retry-After", "Probe notes, upper-bound range, confidence, and Retry-After")),
    };

    private static readonly HashSet<string> QuotaNumericProps = new(StringComparer.Ordinal)
    {
        "最后成功", "首个429", "限流次数", "超时", "建议安全值", "单流TPS",
    };

    private void BuildQuotaGrid()
    {
        QuotaGrid.Columns.Clear();
        var numericColumns = new List<DataGridTextColumn>();
        foreach (var (header, prop, width, tip) in QuotaColumns())
        {
            QuotaGrid.Columns.Add(CreateGridTextColumn(header, prop, width, tip,
                QuotaNumericProps.Contains(prop), numericColumns));
        }
        SetupGridSorting(QuotaGrid, numericColumns.ToArray());
    }

    private static string FormatQuotaSummary(QuotaOutcome outcome)
    {
        var env = outcome.SafeEnvelope;
        return Loc.F("完成 {0} 个请求，用时 {1:F0}s。", "Completed {0} requests in {1:F0}s.",
                   outcome.TotalRequests, (outcome.FinishedAt - outcome.StartedAt).TotalSeconds) +
               Loc.T("建议安全值（保守下限，各维度独立探测、不可直接叠加，规划取最小）：", "Suggested safe values (conservative lower bounds; dimensions probed independently and cannot be stacked — use the minimum for planning): ") +
               Loc.F("RPM {0} · TPM {1} · ITPM {2} · OTPM {3} · 并发 {4}。",
                   "RPM {0} · TPM {1} · ITPM {2} · OTPM {3} · Concurrency {4}.",
                   FormatQuotaValue(env.RecommendedRpm, ""),
                   FormatQuotaValue(env.RecommendedTpm, ""),
                   FormatQuotaValue(env.RecommendedInputTpm, ""),
                   FormatQuotaValue(env.RecommendedOutputTpm, ""),
                   FormatQuotaValue(env.RecommendedConcurrency, "")) +
               (outcome.Cancelled ? Loc.T("（已手动停止）", " (stopped manually)") : "");
    }

    private static List<QuotaRow> BuildQuotaRows(QuotaOutcome outcome)
        => outcome.Results.Select(r => new QuotaRow
        {
            维度 = r.Name,
            最后成功 = FormatQuotaValue(r.LastSuccessValue, r.Unit),
            首个429 = FormatQuotaValue(r.First429Value, r.Unit),
            限流次数 = r.Count429.ToString(),
            超时 = r.CountTimeout.ToString(),
            行为 = r.BehaviorName,
            建议安全值 = FormatQuotaValue(r.SuggestedSafeValue, r.Unit),
            单流TPS = r.AvgStreamTps is double tps ? tps.ToString("F1") : "—",
            置信度 = r.LowConfidence ? Loc.T("低", "Low") : Loc.T("正常", "OK"),
            备注 = string.IsNullOrWhiteSpace(r.RetryAfter)
                ? r.Note
                : Loc.F("{0}；Retry-After {1}", "{0}; Retry-After {1}", r.Note, r.RetryAfter),
        }).ToList();

    private async void QuotaStart_Click(object sender, RoutedEventArgs e)
    {
        if (_quotaCts is not null) return;
        var model = QuotaModelBox.SelectedItem is ModelItem selected ? selected.Name : QuotaModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model) || _models.All(m => m.Name != model))
        {
            model = _models.FirstOrDefault(m => m.IsSelected)?.Name
                    ?? _models.FirstOrDefault()?.Name
                    ?? QuotaModelBox.Text.Trim();
            if (!string.IsNullOrWhiteSpace(model))
                QuotaModelBox.SelectedItem = _models.FirstOrDefault(m => m.Name == model);
        }
        if (string.IsNullOrWhiteSpace(model))
        {
            MessageBox.Show(this, Loc.T("请先拉取并选择模型", "Please fetch and select a model first"),
                Loc.T("参数错误", "Invalid Parameters"));
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, Loc.T("请填写 Base URL", "Please enter the Base URL"),
                Loc.T("参数错误", "Invalid Parameters"));
            return;
        }

        var dimensions = QuotaDimension.None;
        if (QuotaRpmCheck.IsChecked == true) dimensions |= QuotaDimension.Rpm;
        if (QuotaTpmCheck.IsChecked == true) dimensions |= QuotaDimension.Tpm;
        if (QuotaInputTpmCheck.IsChecked == true) dimensions |= QuotaDimension.InputTpm;
        if (QuotaOutputTpmCheck.IsChecked == true) dimensions |= QuotaDimension.OutputTpm;
        if (QuotaConcurrencyCheck.IsChecked == true) dimensions |= QuotaDimension.Concurrency;
        if (dimensions == QuotaDimension.None)
        {
            MessageBox.Show(this, Loc.T("请至少选择一个探测维度", "Select at least one dimension to probe"),
                Loc.T("参数错误", "Invalid Parameters"));
            return;
        }

        var options = new QuotaOptions
        {
            Dimensions = dimensions,
            InputTokens = Math.Clamp(IntOf(QuotaInputTokensBox.Text, 800), 16, 200000),
            OutputTokens = Math.Clamp(IntOf(QuotaOutputTokensBox.Text, 16), 1, 4096),
            StartRate = Math.Clamp(DoubleOf(QuotaStartRateBox.Text, 2), 0.1, 1000),
            MaxRequestsPerProbe = Math.Clamp(IntOf(QuotaMaxRequestsBox.Text, 60), 1, 1000),
            MaxConcurrent = Math.Clamp(IntOf(QuotaMaxConcurrentBox.Text, 8), 1, 128),
            StopOnFirst429 = QuotaStop429Check.IsChecked == true,
        };
        var dimCount = CountDimensions(dimensions);
        var estimate = dimCount * options.MaxRequestsPerProbe;
        var scenarioName = CurrentQuotaScenarioName();
        var ok = MessageBox.Show(this,
            Loc.F("场景：{0}\n将对 {1} 探测 {2} 个维度，预计最多发出约 {3} 个请求。\n探测会主动制造 429，可能触发上游风控或产生费用；是否继续？",
                "Scenario: {0}\nProbing {2} dimensions on {1}; up to about {3} requests may be sent.\nThis probe deliberately causes 429 responses and may trigger upstream risk controls or incur costs. Continue?",
                scenarioName, model, dimCount, estimate),
            Loc.T("确认配额探测", "Confirm Quota Probe"), MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
        if (!ok) return;

        _quotaCts = new CancellationTokenSource();
        _quotaTime = DateTime.Now;
        _quotaBaseUrl = Gateway;
        _quotaModel = model;
        _quotaProtocol = ProtocolLabel;
        _quotaOutcome = null;
        QuotaStartButton.IsEnabled = false;
        QuotaStopButton.IsEnabled = true;
        QuotaHtmlButton.IsEnabled = QuotaPdfButton.IsEnabled = QuotaMdButton.IsEnabled = false;
        QuotaGrid.ItemsSource = null;
        QuotaEmptyState.Visibility = Visibility.Visible;
        QuotaProgressBar.IsIndeterminate = true;
        QuotaProgressBar.Value = 0;
        SetQuotaStatus("正在预检端点…", "Pre-checking endpoint…");
        SetQuotaSummary(() => Loc.T("探测中，请勿关闭程序。",
            "Probing in progress. Do not close the application."));

        var progress = new Progress<QuotaProgress>(p =>
        {
            var fraction = p.DimensionCount > 0
                ? ((p.DimensionIndex - 1) + (p.Total > 0 ? (double)p.Done / p.Total : 0)) / p.DimensionCount
                : 0;
            QuotaProgressBar.IsIndeterminate = false;
            QuotaProgressBar.Value = Math.Clamp(fraction * 100, 0, 100);
            if (p.IsCooldown)
            {
                SetQuotaStatus(() => Loc.F("{0}（{1}/{2}）· 窗口冷却 {3:0}s，减少上一维度限流余波",
                    "{0} ({1}/{2}) · rate-window cooldown {3:0}s to clear residual throttling",
                    QuotaService.DimensionName(p.Dimension), p.DimensionIndex, p.DimensionCount,
                    p.CooldownRemainingSeconds));
                return;
            }
            var current = p;
            SetQuotaStatus(() => Loc.F("{0}（{1}/{2}）· {3} {4}/{5}",
                "{0} ({1}/{2}) · {3} {4}/{5}",
                QuotaService.DimensionName(current.Dimension), current.DimensionIndex,
                current.DimensionCount, current.Phase, current.Done, current.Total));
        });

        try
        {
            var outcome = await QuotaService.RunAsync(Gateway, ApiKeyBox.Password, model,
                ResolvedProtocol, options, progress, _quotaCts.Token);
            _quotaOutcome = outcome;
            if (outcome.Error is { Length: > 0 } error)
            {
                SetQuotaStatus("探测中止", "Probe aborted");
                SetQuotaSummary(() => error);
                return;
            }

            QuotaEmptyState.Visibility = outcome.Results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            QuotaGrid.ItemsSource = BuildQuotaRows(outcome);

            SetQuotaSummary(() => FormatQuotaSummary(outcome));
            SetQuotaStatus(() => outcome.Cancelled
                ? Loc.T("已停止", "Stopped")
                : Loc.T("探测完成", "Probe complete"));
            QuotaHtmlButton.IsEnabled = QuotaPdfButton.IsEnabled = QuotaMdButton.IsEnabled = true;

            var historySummary = outcome.Results.Count == 0
                ? Loc.T("本次未返回维度结果", "No dimension results returned")
                : Loc.F("{0} · 维度 {1} 项 · ", "{0} · {1} dimensions · ", scenarioName, outcome.Results.Count) +
                  string.Join(" · ", outcome.Results.Take(3).Select(r =>
                      Loc.F("{0} 首个429 {1}", "{0} first 429 {1}",
                          r.Name, FormatQuotaValue(r.First429Value, r.Unit))));
            SaveHistoryEntry(Loc.T("配额边界", "Quota Limits"), model, model, _quotaBaseUrl, _quotaProtocol,
                outcome.Cancelled ? Loc.T("已停止", "Stopped") : Loc.T("成功", "Success"), historySummary,
                QuotaReport.Html(outcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime), outcome);
        }
        catch (OperationCanceledException)
        {
            SetQuotaStatus("已停止", "Stopped");
            SetQuotaSummary(() => Loc.T("已手动停止；已完成部分不生成报告。",
                "Stopped manually; partial results are not saved to a report."));
        }
        catch (Exception ex)
        {
            SetQuotaStatus("探测失败", "Probe failed");
            SetQuotaSummary(() => ex.Message);
        }
        finally
        {
            QuotaStartButton.IsEnabled = true;
            QuotaStopButton.IsEnabled = false;
            QuotaProgressBar.IsIndeterminate = false;
            _quotaCts?.Dispose();
            _quotaCts = null;
        }
    }

    private void QuotaStop_Click(object sender, RoutedEventArgs e)
    {
        _quotaCts?.Cancel();
        SetQuotaStatus("正在停止…", "Stopping…");
    }

    private void QuotaExportHtml_Click(object sender, RoutedEventArgs e)
    {
        if (_quotaOutcome is null) return;
        var path = Save(this, Loc.T("导出配额报告", "Export Quota Report"),
            Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"),
            QuotaReportBaseName(_quotaTime, "html"));
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, QuotaReport.Html(_quotaOutcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime),
            Encoding.UTF8);
        SetQuotaStatus(() => Loc.F("HTML 已保存：{0}", "HTML saved: {0}", path));
    }

    private async void QuotaExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_quotaOutcome is null) return;
        QuotaPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this,
                QuotaReport.Html(_quotaOutcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime),
                QuotaReportBaseName(_quotaTime, "pdf"),
                msg => SetQuotaStatus(() => msg));
        }
        finally
        {
            QuotaPdfButton.IsEnabled = true;
        }
    }

    private void QuotaExportMd_Click(object sender, RoutedEventArgs e)
    {
        if (_quotaOutcome is null) return;
        var path = Save(this, Loc.T("导出配额报告", "Export Quota Report"),
            Loc.T("Markdown 文件|*.md|所有文件|*.*", "Markdown Files|*.md|All Files|*.*"),
            QuotaReportBaseName(_quotaTime, "md"));
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, QuotaReport.Markdown(_quotaOutcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime),
            Encoding.UTF8);
        SetQuotaStatus(() => Loc.F("Markdown 已保存：{0}", "Markdown saved: {0}", path));
    }

    private static int CountDimensions(QuotaDimension dimensions)
    {
        var count = 0;
        foreach (QuotaDimension d in Enum.GetValues<QuotaDimension>())
            if (d != QuotaDimension.None && d != QuotaDimension.All && (dimensions & d) != 0)
                count++;
        return count;
    }

    private static string FormatQuotaValue(double? value, string unit)
        => value is null ? "—" : $"{value.Value:0.#}{(unit.Length > 0 ? " " + unit : "")}";

    private static double DoubleOf(string? text, double fallback)
        => double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
            ? value : fallback;
}
