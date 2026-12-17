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
        public string 备注 { get; set; } = "";
    }

    private CancellationTokenSource? _quotaCts;
    private QuotaOutcome? _quotaOutcome;
    private DateTime _quotaTime;
    private string _quotaBaseUrl = "";
    private string _quotaModel = "";
    private string _quotaProtocol = "";
    private bool _quotaScenarioApplying;

    /// <summary>场景 → 维度映射：0 轻量客服、1 知识库问答、2 长文写作、3 编码/Agent、4 全量边界、5 自定义。</summary>
    private void ApplyQuotaScenario(int scenarioIndex)
    {
        if (QuotaScenarioBox is null) return;
        QuotaDimension dimensions;
        switch (scenarioIndex)
        {
            case 0:
                dimensions = QuotaDimension.Rpm | QuotaDimension.Concurrency | QuotaDimension.Burst;
                break;
            case 1:
                dimensions = QuotaDimension.Tpm | QuotaDimension.InputTpm | QuotaDimension.Concurrency;
                break;
            case 2:
                dimensions = QuotaDimension.Tpm | QuotaDimension.OutputTpm | QuotaDimension.Concurrency;
                break;
            case 3:
                dimensions = QuotaDimension.Rpm | QuotaDimension.InputTpm | QuotaDimension.OutputTpm | QuotaDimension.Concurrency;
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
            if (QuotaBurstCheck is not null) QuotaBurstCheck.IsChecked = (dimensions & QuotaDimension.Burst) != 0;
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
        return QuotaScenarioBox?.SelectedIndex switch
        {
            0 => "轻量客服",
            1 => "知识库问答",
            2 => "长文写作",
            3 => "编码/Agent",
            4 => "全量边界",
            5 => "自定义",
            _ => "自定义",
        };
    }

    private void BuildQuotaGrid()
    {
        QuotaGrid.Columns.Clear();
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            ("维度", "维度", 150, ""),
            ("最后成功", "最后成功", 120, "未触发限流的最高档，单位见维度"),
            ("首个 429", "首个429", 110, "第一次触发限流的档位"),
            ("429", "限流次数", 70, "本次探测中收到的 429 次数"),
            ("超时", "超时", 65, "被客户端判为超时的请求数"),
            ("行为", "行为", 110, "硬拒绝 / 排队 / 超时"),
            ("建议安全值", "建议安全值", 120, "最后成功值 × 0.7"),
            ("单流 tok/s", "单流TPS", 100, "每一路请求平均每秒生成多少 token"),
            ("备注", "备注", 320, "探测说明与 Retry-After"),
        })
        {
            QuotaGrid.Columns.Add(new DataGridTextColumn
            {
                Header = HeaderWithTip(header, tip),
                Binding = new System.Windows.Data.Binding(prop),
                Width = width,
                ElementStyle = GridCellTextStyle,
            });
        }
    }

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
            MessageBox.Show(this, "请先拉取并选择模型", "参数错误");
            return;
        }
        if (string.IsNullOrWhiteSpace(Gateway))
        {
            MessageBox.Show(this, "请填写 Base URL", "参数错误");
            return;
        }

        var dimensions = QuotaDimension.None;
        if (QuotaRpmCheck.IsChecked == true) dimensions |= QuotaDimension.Rpm;
        if (QuotaTpmCheck.IsChecked == true) dimensions |= QuotaDimension.Tpm;
        if (QuotaInputTpmCheck.IsChecked == true) dimensions |= QuotaDimension.InputTpm;
        if (QuotaOutputTpmCheck.IsChecked == true) dimensions |= QuotaDimension.OutputTpm;
        if (QuotaConcurrencyCheck.IsChecked == true) dimensions |= QuotaDimension.Concurrency;
        if (QuotaBurstCheck.IsChecked == true) dimensions |= QuotaDimension.Burst;
        if (dimensions == QuotaDimension.None)
        {
            MessageBox.Show(this, "请至少选择一个探测维度", "参数错误");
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
            $"场景：{scenarioName}\n" +
            $"将对 {model} 探测 {dimCount} 个维度，预计最多发出约 {estimate} 个请求。\n" +
            "探测会主动制造 429，可能触发上游风控或产生费用；是否继续？",
            "确认配额探测", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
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
        QuotaStatusText.Text = "正在预检端点…";
        QuotaSummaryText.Text = "探测中，请勿关闭程序。";

        var progress = new Progress<QuotaProgress>(p =>
        {
            var fraction = p.DimensionCount > 0
                ? ((p.DimensionIndex - 1) + (p.Total > 0 ? (double)p.Done / p.Total : 0)) / p.DimensionCount
                : 0;
            QuotaProgressBar.IsIndeterminate = false;
            QuotaProgressBar.Value = Math.Clamp(fraction * 100, 0, 100);
            QuotaStatusText.Text = $"{QuotaService.DimensionName(p.Dimension)}（{p.DimensionIndex}/{p.DimensionCount}）· " +
                                   $"{p.Phase} {p.Done}/{p.Total}";
        });

        try
        {
            var outcome = await QuotaService.RunAsync(Gateway, ApiKeyBox.Password, model,
                ResolvedProtocol, options, progress, _quotaCts.Token);
            _quotaOutcome = outcome;
            if (outcome.Error is { Length: > 0 } error)
            {
                QuotaStatusText.Text = "探测中止";
                QuotaSummaryText.Text = error;
                return;
            }

            QuotaEmptyState.Visibility = outcome.Results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            QuotaGrid.ItemsSource = outcome.Results.Select(r => new QuotaRow
            {
                维度 = r.Name,
                最后成功 = FormatQuotaValue(r.LastSuccessValue, r.Unit),
                首个429 = FormatQuotaValue(r.First429Value, r.Unit),
                限流次数 = r.Count429.ToString(),
                超时 = r.CountTimeout.ToString(),
                行为 = r.BehaviorName,
                建议安全值 = FormatQuotaValue(r.SuggestedSafeValue, r.Unit),
                单流TPS = r.AvgStreamTps is double tps ? tps.ToString("F1") : "—",
                备注 = string.IsNullOrWhiteSpace(r.RetryAfter) ? r.Note : $"{r.Note}；Retry-After {r.RetryAfter}",
            }).ToList();

            var env = outcome.SafeEnvelope;
            QuotaSummaryText.Text =
                $"完成 {outcome.TotalRequests} 个请求，用时 {(outcome.FinishedAt - outcome.StartedAt).TotalSeconds:F0}s。" +
                $"建议安全包线：RPM {FormatQuotaValue(env.RecommendedRpm, "")} · " +
                $"TPM {FormatQuotaValue(env.RecommendedTpm, "")} · " +
                $"ITPM {FormatQuotaValue(env.RecommendedInputTpm, "")} · " +
                $"OTPM {FormatQuotaValue(env.RecommendedOutputTpm, "")} · " +
                $"并发 {FormatQuotaValue(env.RecommendedConcurrency, "")}。" +
                (outcome.Cancelled ? "（已手动停止）" : "");
            QuotaStatusText.Text = outcome.Cancelled ? "已停止" : "探测完成";
            QuotaHtmlButton.IsEnabled = QuotaPdfButton.IsEnabled = QuotaMdButton.IsEnabled = true;

            var historySummary = outcome.Results.Count == 0
                ? "本次未返回维度结果"
                : $"{scenarioName} · 维度 {outcome.Results.Count} 项 · " + string.Join(" · ",
                    outcome.Results.Take(3).Select(r => $"{r.Name} 首个429 {FormatQuotaValue(r.First429Value, r.Unit)}"));
            SaveHistoryEntry("配额边界", model, model, _quotaBaseUrl, _quotaProtocol,
                outcome.Cancelled ? "已停止" : "成功", historySummary,
                QuotaReport.Html(outcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime), outcome);
        }
        catch (OperationCanceledException)
        {
            QuotaStatusText.Text = "已停止";
            QuotaSummaryText.Text = "已手动停止；已完成部分不生成报告。";
        }
        catch (Exception ex)
        {
            QuotaStatusText.Text = "探测失败";
            QuotaSummaryText.Text = ex.Message;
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
        QuotaStatusText.Text = "正在停止…";
    }

    private void QuotaExportHtml_Click(object sender, RoutedEventArgs e)
    {
        if (_quotaOutcome is null) return;
        var path = Save(this, "导出配额报告", "HTML 文件|*.html|所有文件|*.*",
            $"配额与限流画像_{_quotaTime:yyyyMMdd_HHmmss}.html");
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, QuotaReport.Html(_quotaOutcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime),
            Encoding.UTF8);
        QuotaStatusText.Text = $"HTML 已保存：{path}";
    }

    private async void QuotaExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_quotaOutcome is null) return;
        QuotaPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this,
                QuotaReport.Html(_quotaOutcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime),
                $"配额与限流画像_{_quotaTime:yyyyMMdd_HHmmss}.pdf", msg => QuotaStatusText.Text = msg);
        }
        finally
        {
            QuotaPdfButton.IsEnabled = true;
        }
    }

    private void QuotaExportMd_Click(object sender, RoutedEventArgs e)
    {
        if (_quotaOutcome is null) return;
        var path = Save(this, "导出配额报告", "Markdown 文件|*.md|所有文件|*.*",
            $"配额与限流画像_{_quotaTime:yyyyMMdd_HHmmss}.md");
        if (string.IsNullOrWhiteSpace(path)) return;
        File.WriteAllText(path, QuotaReport.Markdown(_quotaOutcome, _quotaBaseUrl, _quotaModel, _quotaProtocol, _quotaTime),
            Encoding.UTF8);
        QuotaStatusText.Text = $"Markdown 已保存：{path}";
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
