using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MultimodalTool.Core;

namespace MultimodalTool;

/// <summary>
/// 「服务能力对比」页面逻辑：从历史任务中挑选 2–5 个服务能力评估，
/// 派生横向对比指标并生成对比表报告（HTML / PDF）。
/// </summary>
public partial class MainWindow
{
    /// <summary>对比任务列表中的一行（可勾选、可改渠道名称）。</summary>
    public sealed class CompareCandidateRow : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _channel = "";

        public string HistoryId { get; init; } = "";
        public string Model { get; init; } = "";
        public string EndpointDisplay { get; init; } = "";
        public string AtText { get; init; } = "";
        public string Summary { get; init; } = "";
        public DateTime At { get; init; }
        public ServiceAssessment Assessment { get; init; } = null!;

        public string Channel
        {
            get => _channel;
            set
            {
                if (_channel == value) return;
                _channel = value;
                OnPropertyChanged(nameof(Channel));
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged(nameof(IsSelected));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private List<CompareCandidateRow> _compareCandidates = new();
    private Dictionary<string, string> _compareLabels = new();
    private string? _compareLastHtml;
    private string? _compareLastPath;
    private int _compareLastCount;
    private DateTime _compareLastAt;

    private void AssessmentSubView_Changed(object sender, RoutedEventArgs e)
    {
        var view = AssessmentViewCompareButton?.IsChecked == true ? 1
            : AssessmentViewQuotaButton?.IsChecked == true ? 2
            : AssessmentViewRegressionButton?.IsChecked == true ? 3
            : 0;
        ApplyAssessmentSubView(view);
    }

    private void SetAssessmentSubView(string? viewName)
    {
        var view = (viewName ?? "").Trim().ToLowerInvariant() switch
        {
            "compare" => 1,
            "quota" => 2,
            "regression" => 3,
            _ => 0,
        };
        if (AssessmentViewRunButton is null) return;
        var target = view switch
        {
            1 => AssessmentViewCompareButton,
            2 => AssessmentViewQuotaButton,
            3 => AssessmentViewRegressionButton,
            _ => AssessmentViewRunButton,
        };
        if (target is not null && target.IsChecked != true) target.IsChecked = true;
        else ApplyAssessmentSubView(view);
    }

    private void ApplyAssessmentSubView(int view)
    {
        if (AssessmentRunView is null || AssessmentCompareView is null) return;
        AssessmentRunView.Visibility = view == 0 ? Visibility.Visible : Visibility.Collapsed;
        AssessmentCompareView.Visibility = view == 1 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentQuotaView is not null)
            AssessmentQuotaView.Visibility = view == 2 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentRegressionView is not null)
            AssessmentRegressionView.Visibility = view == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentHeaderRunActions is not null)
            AssessmentHeaderRunActions.Visibility = view == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentHeaderCompareActions is not null)
            AssessmentHeaderCompareActions.Visibility = view == 1 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentHeaderQuotaActions is not null)
            AssessmentHeaderQuotaActions.Visibility = view == 2 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentHeaderRegressionActions is not null)
            AssessmentHeaderRegressionActions.Visibility = view == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentRunSubtitle is not null)
            AssessmentRunSubtitle.Visibility = view == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentCompareSubtitle is not null)
            AssessmentCompareSubtitle.Visibility = view == 1 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentQuotaSubtitle is not null)
            AssessmentQuotaSubtitle.Visibility = view == 2 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentRegressionSubtitle is not null)
            AssessmentRegressionSubtitle.Visibility = view == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (AssessmentCheckpointCard is not null)
        {
            if (view == 0) RefreshAssessmentCheckpointCard();
            else AssessmentCheckpointCard.Visibility = Visibility.Collapsed;
        }
        if (view == 1) LoadComparePage(preserveSelection: true);
    }

    private void LoadComparePage(bool preserveSelection = true)
    {
        if (CompareGrid is null || CompareEmptyState is null || CompareStatusText is null) return;
        var selectedIds = preserveSelection
            ? _compareCandidates.Where(r => r.IsSelected).Select(r => r.HistoryId).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

        var rows = new List<CompareCandidateRow>();
        foreach (var entry in HistoryService.List())
        {
            if (!ServiceAssessmentCompare.IsAssessmentHistory(entry)) continue;
            var assessment = ServiceAssessmentCompare.TryLoadAssessment(entry);
            if (assessment is null) continue;
            var at = assessment.At == default ? entry.CreatedAt : assessment.At;
            var channel = _compareLabels.TryGetValue(entry.Id, out var saved) && !string.IsNullOrWhiteSpace(saved)
                ? saved.Trim()
                : ServiceAssessmentCompare.DefaultChannelName(assessment.Endpoint);
            var verifiedCount = ServiceAssessmentCompare.DailyCapacities(assessment).Count(c => c.BucketMatched);
            var summary = Loc.F("已验证 {0} 个场景 · 安全并发 {1:0.#} 路",
                    "Verified {0} scenarios · safe concurrency {1:0.#} streams",
                    verifiedCount, assessment.SafeConcurrency)
                + (assessment.TargetUsers > 0
                    ? Loc.F(" · 目标 {0} 人", " · target {0} users", assessment.TargetUsers)
                    : "");
            rows.Add(new CompareCandidateRow
            {
                HistoryId = entry.Id,
                Model = string.IsNullOrWhiteSpace(assessment.Model) ? entry.Model : assessment.Model,
                EndpointDisplay = ServiceAssessmentCompare.StripEndpointScheme(assessment.Endpoint),
                At = at,
                AtText = at.ToString("yyyy-MM-dd HH:mm:ss"),
                Summary = summary,
                Assessment = assessment,
                Channel = channel,
            });
        }

        rows = rows
            .OrderByDescending(r => r.At)
            .ThenByDescending(r => r.HistoryId, StringComparer.Ordinal)
            .ToList();
        var restored = 0;
        foreach (var row in rows)
        {
            if (!selectedIds.Contains(row.HistoryId) || restored >= ServiceAssessmentCompare.MaxReports) continue;
            row.IsSelected = true;
            restored++;
        }
        _compareCandidates = rows;
        CompareGrid.ItemsSource = _compareCandidates;
        var empty = rows.Count == 0;
        CompareEmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        CompareGrid.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        UpdateCompareSelectionStatus();
        CompareStatusText.Text = !string.IsNullOrWhiteSpace(_compareLastPath) && File.Exists(_compareLastPath)
            ? Loc.F("对比报告已生成：{0}", "Comparison report generated: {0}", _compareLastPath)
            : Loc.T("选择 2–5 个任务后生成横向对比报告；渠道名称可点击修改。",
                "Select 2–5 tasks to generate a side-by-side comparison report; channel names can be edited.");
        CompareOpenButton.IsEnabled = CompareExportButton.IsEnabled =
            !string.IsNullOrWhiteSpace(_compareLastHtml);
    }

    private void RefreshCompareLanguage()
    {
        if (CompareGrid is null) return;
        LoadComparePage(preserveSelection: true);
    }

    private void UpdateCompareSelectionStatus()
    {
        if (CompareCountText is null || CompareGenerateButton is null) return;
        var selected = _compareCandidates.Count(r => r.IsSelected);
        CompareCountText.Text = Loc.F("共 {0} 个可对比任务 · 已选 {1} / {2}",
            "{0} comparable tasks · {1} / {2} selected",
            _compareCandidates.Count, selected, ServiceAssessmentCompare.MaxReports);
        CompareGenerateButton.IsEnabled = selected is >= ServiceAssessmentCompare.MinReports and <= ServiceAssessmentCompare.MaxReports;
    }

    private void CompareRefresh_Click(object sender, RoutedEventArgs e)
        => LoadComparePage(preserveSelection: true);

    private void CompareSelect_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox checkBox || checkBox.DataContext is not CompareCandidateRow row) return;
        var want = checkBox.IsChecked == true;
        var others = _compareCandidates.Count(r => r.IsSelected && !ReferenceEquals(r, row));
        if (want && others >= ServiceAssessmentCompare.MaxReports)
        {
            checkBox.IsChecked = false;
            row.IsSelected = false;
            CompareStatusText.Text = Loc.F("最多选择 {0} 个任务进行对比。",
                "You can select at most {0} tasks for comparison.", ServiceAssessmentCompare.MaxReports);
        }
        else
        {
            row.IsSelected = want;
        }
        UpdateCompareSelectionStatus();
    }

    private void CompareChannel_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { DataContext: CompareCandidateRow row }) return;
        var text = (row.Channel ?? "").Trim();
        if (text.Length == 0)
        {
            _compareLabels.Remove(row.HistoryId);
            row.Channel = ServiceAssessmentCompare.DefaultChannelName(row.Assessment.Endpoint);
        }
        else
        {
            row.Channel = text;
            _compareLabels[row.HistoryId] = text;
        }
        try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响当前页面 */ }
    }

    private void CompareGenerate_Click(object sender, RoutedEventArgs e)
    {
        var selected = _compareCandidates.Where(r => r.IsSelected).ToList();
        if (selected.Count < ServiceAssessmentCompare.MinReports || selected.Count > ServiceAssessmentCompare.MaxReports)
        {
            MessageBox.Show(this,
                Loc.F("请选择 {0}–{1} 个服务能力评估历史任务进行对比。",
                    "Select {0}–{1} service capability assessment history tasks to compare.",
                    ServiceAssessmentCompare.MinReports, ServiceAssessmentCompare.MaxReports),
                Loc.T("选择任务", "Select Tasks"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var targetText = CompareTargetBox?.Text.Trim() ?? "";
        var target = ServiceAssessmentCompare.DefaultTargetUsers;
        if (targetText.Length > 0 && (!int.TryParse(targetText, out target) || target <= 0))
        {
            MessageBox.Show(this, Loc.T("目标人数需为正整数。", "Target users must be a positive integer."),
                Loc.T("参数错误", "Invalid Parameter"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (target <= 0) target = ServiceAssessmentCompare.DefaultTargetUsers;

        CompareGenerateButton.IsEnabled = false;
        CompareStatusText.Text = Loc.T("正在生成对比报告…", "Generating comparison report…");
        try
        {
            var now = DateTime.Now;
            var inputs = new List<CompareInput>();
            foreach (var row in selected)
            {
                var channel = string.IsNullOrWhiteSpace(row.Channel)
                    ? ServiceAssessmentCompare.DefaultChannelName(row.Assessment.Endpoint)
                    : row.Channel.Trim();
                row.Channel = channel;
                _compareLabels[row.HistoryId] = channel;
                inputs.Add(new CompareInput(
                    row.HistoryId, channel, row.Model, row.Assessment.Endpoint, row.At, row.Summary, row.Assessment));
            }

            var html = ServiceAssessmentCompareReport.Html(inputs, target, now);
            Directory.CreateDirectory(ConfigStore.DefaultOutputDir);
            var path = Path.Combine(ConfigStore.DefaultOutputDir, CompareReportBaseName(inputs.Count, now, "html"));
            File.WriteAllText(path, html, Encoding.UTF8);
            _compareLastHtml = html;
            _compareLastPath = path;
            _compareLastCount = inputs.Count;
            _compareLastAt = now;

            SaveHistoryEntry(Loc.T("服务能力对比", "Capability Comparison"),
                Loc.F("{0} 份报告", "{0} reports", inputs.Count),
                string.Join(" / ", inputs.Select(i => i.Channel)),
                Loc.F("{0} 个端点", "{0} endpoints", inputs.Count),
                inputs[0].Assessment.Protocol,
                Loc.T("成功", "Success"),
                Loc.F("对比 {0} 个服务端点 · 目标 {1} 人", "Compared {0} endpoints · target {1} users", inputs.Count, target),
                html,
                new
                {
                    time = now,
                    target_users = target,
                    items = inputs.Select(i => new
                    {
                        history_id = i.HistoryId,
                        channel = i.Channel,
                        model = i.Model,
                        endpoint = i.Endpoint,
                        at = i.At,
                    }),
                });

            CompareStatusText.Text = Loc.F("对比报告已生成：{0}", "Comparison report generated: {0}", path);
            CompareOpenButton.IsEnabled = CompareExportButton.IsEnabled = true;
            StatusBar.Text = Loc.F("服务能力对比报告已保存：{0}", "Comparison report saved: {0}", path);
            try { ConfigStore.Save(CollectConfig()); } catch { /* 保存失败不影响报告 */ }
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { /* 打开失败不影响保存 */ }
        }
        catch (Exception ex)
        {
            CompareStatusText.Text = Loc.T("对比报告生成失败", "Failed to generate comparison report");
            MessageBox.Show(this, ex.Message, Loc.T("生成失败", "Generation Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            UpdateCompareSelectionStatus();
        }
    }

    private static string CompareReportBaseName(int count, DateTime time, string extension)
        => $"{Loc.T("模型服务能力对比", "Model_Service_Capability_Comparison")}_{Loc.F("{0}份报告", "{0}_reports", count)}_{time:yyyyMMdd_HHmmss}.{extension}";

    private void CompareOpen_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_compareLastPath) || !File.Exists(_compareLastPath))
        {
            MessageBox.Show(this, Loc.T("还没有生成可供打开的对比报告。", "No comparison report has been generated yet."),
                Loc.T("提示", "Notice"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(_compareLastPath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("打开失败", "Open Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string? SaveCompareReport(string title, string filter, string extension)
    {
        if (string.IsNullOrWhiteSpace(_compareLastHtml))
        {
            MessageBox.Show(this, Loc.T("还没有生成对比报告，请先选择任务并生成。",
                "No comparison report yet. Select tasks and generate one first."),
                Loc.T("提示", "Notice"), MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }
        var dialog = new SaveFileDialog
        {
            Title = title,
            Filter = filter,
            FileName = CompareReportBaseName(_compareLastCount, _compareLastAt, extension),
            AddExtension = true,
            DefaultExt = "." + extension,
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private void CompareExportHtml_Click(object sender, RoutedEventArgs e)
    {
        var path = SaveCompareReport(
            Loc.T("导出对比报告", "Export Comparison Report"),
            Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"),
            "html");
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(_compareLastHtml)) return;
        try
        {
            File.WriteAllText(path, _compareLastHtml, Encoding.UTF8);
            CompareStatusText.Text = Loc.F("HTML 已导出：{0}", "HTML exported: {0}", path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("导出失败", "Export Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void CompareExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_compareLastHtml))
        {
            CompareOpen_Click(sender, e);
            return;
        }
        CompareExportButton.IsEnabled = false;
        CompareStatusText.Text = Loc.T("正在导出 PDF…", "Exporting PDF…");
        try
        {
            await PdfExporter.ExportAsync(this, _compareLastHtml!,
                CompareReportBaseName(_compareLastCount, _compareLastAt, "pdf"),
                msg => CompareStatusText.Text = msg);
        }
        finally
        {
            CompareExportButton.IsEnabled = !string.IsNullOrWhiteSpace(_compareLastHtml);
        }
    }
}