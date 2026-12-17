using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MultimodalTool.Core;

namespace MultimodalTool;

/// <summary>
/// 「模型服务能力评估」页面逻辑：一次点击依次完成单流基线、容量阶梯和可选配额探测，
/// 然后折算可服务人数、目标缺口与场景瓶颈，并自动生成 HTML 报告。
/// </summary>
public partial class MainWindow
{
    private ServiceAssessment? _assessment;
    private DateTime _assessmentTime;
    private string _assessmentBaseUrl = "";
    private string _assessmentModel = "";
    private string _assessmentProtocol = "";
    private CancellationTokenSource? _assessmentCts;
    private double _assessmentLastSeconds;
    private int _assessmentLastPlanned;
    private DateTime _assessmentRunStarted;
    private DateTime _assessmentStartedAt;
    private double _assessmentEstimateSeconds;
    private int _assessmentPlanned;
    private DispatcherTimer? _assessmentTimer;

    /// <summary>评估结果表格的一行（场景维度的容量折算）。</summary>
    public sealed class AssessmentScenarioRow
    {
        public string 场景 { get; set; } = "";
        public string 活跃人均 { get; set; } = "";
        public string 活跃比例 { get; set; } = "";
        public string 输入输出 { get; set; } = "";
        public string 请求时长 { get; set; } = "";
        public string 每注册用户并发 { get; set; } = "";
        public string 可服务注册人数 { get; set; } = "";
        public string 忙时活跃人数 { get; set; } = "";
        public string 瓶颈 { get; set; } = "";
    }

    private async void AssessmentGenerate_Click(object sender, RoutedEventArgs e)
    {
        if (_assessmentCts is not null) return;
        var model = AssessmentModelBox.SelectedItem is ModelItem selected ? selected.Name : AssessmentModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model) || _models.All(m => m.Name != model))
        {
            model = _models.FirstOrDefault(m => m.IsSelected)?.Name
                    ?? _models.FirstOrDefault()?.Name
                    ?? AssessmentModelBox.Text.Trim();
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

        var profile = AssessmentProfileBox.SelectedItem as BenchmarkService.BenchProfile
                      ?? BenchmarkService.DefaultProfile;
        var maxConcurrency = Math.Clamp(IntOf(AssessmentMaxConcurrencyBox.Text, 64), 2, 1024);
        var rounds = Math.Clamp(IntOf(AssessmentRoundsBox.Text, 2), 1, 10);
        var singleRounds = Math.Clamp(IntOf(AssessmentSingleRoundsBox.Text, 20), 1, 20);
        var includeQuota = AssessmentQuotaCheck.IsChecked == true;
        var targetUsers = Math.Clamp(IntOf(AssessmentTargetUsersBox.Text, 0), 0, 1_000_000);
        const double intensity = 1.0;
        const string intensityLabel = "自动（轻量 / 日常 / 重度）";
        var cacheModeIndex = AssessmentCacheModeBox.SelectedIndex;
        var cacheHitRatePct = Math.Clamp(IntOf(AssessmentCacheHitRateBox.Text, 60), 0, 100);
        var cacheHitRate = cacheModeIndex == 2 ? cacheHitRatePct / 100.0 : 0;
        var warmCache = cacheModeIndex == 2;
        var useBuiltInCache = cacheModeIndex == 0;
        var cacheLabel = cacheModeIndex switch
        {
            1 => "关闭缓存（冷缓存）",
            2 => "实测热缓存",
            _ => "内置场景命中率（默认）",
        };
        var rampFactor = Math.Clamp(double.TryParse(AssessmentRampFactorBox.Text.Trim(), out var rf) ? rf : 1.5, 1.01, 4.0);
        var stopPolicy = AssessmentStopPolicyBox.SelectedIndex switch
        {
            1 => StopPolicy.FirstError,
            2 => StopPolicy.Off,
            _ => StopPolicy.Sustained,
        };
        var bucketCount = new[]
        {
            AssessmentBucket1kCheck.IsChecked == true,
            AssessmentBucket8kCheck.IsChecked == true,
            AssessmentBucket32kCheck.IsChecked == true,
            AssessmentBucket128kCheck.IsChecked == true,
        }.Count(v => v);
        var plannedLevels = ConcurrencyService.BuildRamp(1, maxConcurrency, rampFactor);
        var planned = Math.Max(1, bucketCount) * plannedLevels.Sum(l => l * 1) + (includeQuota ? 160 : 0);
        _assessmentPlanned = planned;
        _assessmentEstimateSeconds = EstimateAssessmentSeconds(profile, planned, 0,
            1, plannedLevels, includeQuota, out _);
        UpdateAssessmentEstimate();
        if (profile.InputTokens > 8000 || planned > 800)
        {
            var ok = MessageBox.Show(this,
                $"本次评估将使用「{profile.Name}」（{profile.InputTokens / 1000.0:0.#}K 输入），" +
                $"并发上限 {maxConcurrency}，预计请求量约 {planned} 个，可能产生较高费用和较长时间。\n是否继续？",
                "确认能力评估", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
            if (!ok) return;
        }

        _assessmentCts = new CancellationTokenSource();
        _assessmentRunStarted = DateTime.Now;
        _assessmentStartedAt = DateTime.Now;
        StartAssessmentTimer();
        _assessment = null;
        AssessmentGenerateButton.IsEnabled = false;
        AssessmentStopButton.IsEnabled = true;
        AssessmentHtmlButton.IsEnabled = AssessmentPdfButton.IsEnabled = AssessmentMdButton.IsEnabled = false;
        AssessmentProgressBar.Value = 0;
        AssessmentHeadlineText.Text = "评估进行中，请勿关闭程序。";
        AssessmentConditionText.Text = "";
        AssessmentScenarioGrid.ItemsSource = null;
        AssessmentEmptyState.Visibility = Visibility.Visible;
        AssessmentSummaryCard.Visibility = Visibility.Collapsed;

        var runPrompt = BenchmarkService.BuildRunPrompt(profile, profile.Task);
        var system = profile.System ?? "";
        var proto = ResolvedProtocol;
        var gateway = Gateway;
        var key = ApiKeyBox.Password;
        var at = DateTime.Now;

        try
        {
            var bucketSpecs = new (string Key, string Name, string ProfileKey, bool Enabled)[]
            {
                ("1k", "1K 档", "standard_1k", AssessmentBucket1kCheck.IsChecked == true),
                ("8k", "8K 档", "long_8k", AssessmentBucket8kCheck.IsChecked == true),
                ("32k", "32K 档", "agent_32k_natural", AssessmentBucket32kCheck.IsChecked == true),
                ("128k", "128K 档", "agent_128k", AssessmentBucket128kCheck.IsChecked == true),
            };
            var selectedBuckets = bucketSpecs.Where(b => b.Enabled).ToList();
            if (selectedBuckets.Count == 0)
            {
                MessageBox.Show(this, "请至少选择一个测试输入档（1K / 8K / 32K / 128K）", "参数错误");
                return;
            }

            var allLevels = new List<LevelResult>();
            var bucketResults = new List<AssessmentBucket>();
            for (var bi = 0; bi < selectedBuckets.Count; bi++)
            {
                var spec = selectedBuckets[bi];
                var bucketProfile = BenchmarkService.Profiles.FirstOrDefault(p => p.Key == spec.ProfileKey)
                                    ?? BenchmarkService.DefaultProfile;
                var bucketPrompt = BenchmarkService.BuildRunPrompt(bucketProfile, bucketProfile.Task);
                AssessmentStatusText.Text = $"② 分输入档爬坡：{spec.Name}，1→{maxConcurrency} 路…";
                UpdateAssessmentTiming();
                var bucketOptions = new LoadOptions
                {
                    Mode = LoadMode.Ladder,
                    Concurrency = maxConcurrency,
                    Rounds = 1,
                    RandomizePrompt = !warmCache,
                    CacheControl = warmCache,
                    WarmupRequests = warmCache ? 2 : 0,
                    AutoStop = true,
                    StopPolicy = stopPolicy,
                    RampFactor = rampFactor,
                    StartConcurrency = 1,
                    TimeoutSeconds = bucketProfile.TimeoutSeconds,
                };
                var bucketIndex = bi;
                var bucketProgress = new Progress<(string Model, int Done, int Total, int ModelIndex, int ModelCount)>(p =>
                {
                    var fraction = bucketIndex + (p.Total > 0 ? (double)p.Done / p.Total : 0);
                    AssessmentProgressBar.Value = 20 + 60 * fraction / Math.Max(1, selectedBuckets.Count);
                });
                var outcome = await ConcurrencyService.RunAsync(gateway, key, new[] { model }, proto,
                    bucketOptions, false, bucketPrompt, bucketProfile.System ?? "", bucketProfile.MaxTokens,
                    bucketProgress, _assessmentCts.Token);
                allLevels.AddRange(outcome.Levels);
                bucketResults.Add(BuildBucketResult(spec.Key, spec.Name, bucketProfile, outcome.Levels, outcome.StopReason));
            }

            QuotaOutcome? quotaOutcome = null;
            var quotaProbeMax = Math.Min(maxConcurrency, 256);
            if (includeQuota)
            {
                AssessmentStatusText.Text = "③ 配额探测：RPM / TPM / 并发…";
                UpdateAssessmentTiming();
                var quotaOptions = new QuotaOptions
                {
                    Dimensions = QuotaDimension.Rpm | QuotaDimension.Tpm | QuotaDimension.InputTpm
                                 | QuotaDimension.OutputTpm | QuotaDimension.Concurrency,
                    MaxRequestsPerProbe = 32,
                    MaxConcurrent = quotaProbeMax,
                    InputTokens = Math.Clamp(profile.InputTokens, 128, 2048),
                    OutputTokens = 32,
                    StartRate = 2,
                    MaxRate = Math.Min(64, Math.Max(8, maxConcurrency)),
                    RampHoldSeconds = 5,
                    CooldownMs = 500,
                    StopOnFirst429 = true,
                };
                var quotaProgress = new Progress<QuotaProgress>(p =>
                {
                    var fraction = p.DimensionCount > 0
                        ? ((p.DimensionIndex - 1) + (p.Total > 0 ? (double)p.Done / p.Total : 0)) / p.DimensionCount
                        : 0;
                    AssessmentProgressBar.Value = 80 + 18 * fraction;
                });
                quotaOutcome = await QuotaService.RunAsync(gateway, key, model, proto,
                    quotaOptions, quotaProgress, _assessmentCts.Token);
                _quotaOutcome = quotaOutcome;
            }

            AssessmentStatusText.Text = "正在生成评估报告…";
            UpdateAssessmentTiming();
            // 顶层指标取 32K 档（没有就取第一个输入档）；场景容量由各自对应的输入档决定。
            var primaryBucket = bucketResults.FirstOrDefault(b => b.Key == "32k") ?? bucketResults[0];
            var levels = primaryBucket.Levels.ToList();
            var assessment = ServiceAssessmentService.Build(gateway, model, proto, at, levels,
                BuildAssessmentQuotaSnapshot(quotaOutcome?.SafeEnvelope), null, 0.7,
                0, null, null,
                targetUsers, intensity, intensityLabel, "", cacheLabel, cacheHitRate, 0.1,
                primaryBucket.InputTokens, primaryBucket.Name, primaryBucket.InputTokens, primaryBucket.MaxTokens,
                bucketResults, useBuiltInCache);
            assessment = assessment with
            {
                TestConditions = assessment.TestConditions +
                    $"；分输入档爬坡：{string.Join(" / ", bucketResults.Select(b => b.Name))}" +
                    $"；每个输入档停止策略 {AssessmentStopPolicyBox.Text}，爬坡倍率 {rampFactor:0.##}" +
                    $"；缓存口径 {cacheLabel}" +
                    (includeQuota ? $"；配额并发探测上限 {quotaProbeMax} 路（仅参考）" : ""),
            };
            _assessment = assessment;
            _assessmentTime = at;
            _assessmentBaseUrl = gateway;
            _assessmentModel = model;
            _assessmentProtocol = proto;

            ApplyAssessment(assessment);
            AssessmentProgressBar.Value = 100;
            AssessmentHtmlButton.IsEnabled = AssessmentPdfButton.IsEnabled = AssessmentMdButton.IsEnabled = true;

            Directory.CreateDirectory(ConfigStore.DefaultOutputDir);
            var reportPath = Path.Combine(ConfigStore.DefaultOutputDir,
                $"模型服务能力评估_{SafeReportName(model)}_{at:yyyyMMdd_HHmmss}.html");
            File.WriteAllText(reportPath, ServiceAssessmentReport.Html(assessment), Encoding.UTF8);
            SaveHistoryEntry("服务能力评估", model, model, gateway, proto, "成功",
                $"已验证 {assessment.Scenarios?.Count ?? 0} 个场景 · 安全并发 {assessment.SafeConcurrency:0.#} 路" +
                (assessment.TargetUsers > 0 ? $" · 目标 {assessment.TargetUsers} 人" : ""),
                ServiceAssessmentReport.Html(assessment), assessment);
            _assessmentLastSeconds = (DateTime.Now - _assessmentRunStarted).TotalSeconds;
            _assessmentLastPlanned = allLevels.Sum(r => r.Planned)
                                     + (quotaOutcome?.TotalRequests ?? 0);
            StopAssessmentTimer();
            UpdateAssessmentTiming(true);
            UpdateAssessmentEstimate();
            AssessmentStatusText.Text = $"评估完成，报告已自动保存：{reportPath}";
        }
        catch (OperationCanceledException)
        {
            AssessmentStatusText.Text = "评估已停止";
            AssessmentHeadlineText.Text = "已停止，未生成报告。";
        }
        catch (Exception ex)
        {
            AssessmentStatusText.Text = "评估失败";
            AssessmentHeadlineText.Text = ex.Message;
            MessageBox.Show(this, ex.Message, "评估失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            AssessmentGenerateButton.IsEnabled = true;
            AssessmentStopButton.IsEnabled = false;
            StopAssessmentTimer();
            if (_assessmentStartedAt != default)
                AssessmentTimingText.Text = $"已结束 · 总用时 {FormatDuration(DateTime.Now - _assessmentStartedAt)}";
            _assessmentCts?.Dispose();
            _assessmentCts = null;
        }
    }

    private void AssessmentParams_Changed(object sender, RoutedEventArgs e)
        => UpdateAssessmentEstimate();

    private void AssessmentCacheMode_Changed(object sender, RoutedEventArgs e)
    {
        if (AssessmentCacheHitRateBox is null) return;
        AssessmentCacheHitRateBox.IsEnabled = AssessmentCacheModeBox.SelectedIndex == 2;
        UpdateAssessmentEstimate();
    }

    private double EstimateAssessmentSeconds(BenchmarkService.BenchProfile profile, int planned,
        int singleRounds, int rounds, IReadOnlyList<int> levels, bool includeQuota, out bool calibrated)
    {
        calibrated = false;
        if (_assessmentLastSeconds > 0 && _assessmentLastPlanned > 0)
        {
            calibrated = true;
            return _assessmentLastSeconds * planned / _assessmentLastPlanned;
        }
        if (_loadResults is { Count: > 0 })
        {
            var requests = _loadResults.Sum(r => r.Planned);
            var wall = _loadResults.Sum(r => r.WallMs) / 1000.0;
            if (requests > 0 && wall > 0)
            {
                calibrated = true;
                return wall / requests * planned;
            }
        }
        // 首次评估的粗估：按 40 tok/s 解码、2 秒固定开销
        var fullRequest = 2 + profile.MaxTokens / 40.0;
        var singleRequest = 2 + Math.Min(profile.MaxTokens, 64) / 40.0;
        return singleRounds * singleRequest
               + levels.Count * Math.Max(1, rounds) * fullRequest * 0.8
               + (includeQuota ? 90 : 0);
    }

    private void StartAssessmentTimer()
    {
        StopAssessmentTimer();
        _assessmentTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _assessmentTimer.Tick += (_, _) => UpdateAssessmentTiming();
        _assessmentTimer.Start();
    }

    private void StopAssessmentTimer()
    {
        if (_assessmentTimer is null) return;
        _assessmentTimer.Stop();
        _assessmentTimer = null;
    }

    private void UpdateAssessmentTiming(bool finished = false)
    {
        if (AssessmentTimingText is null || _assessmentStartedAt == default) return;
        var elapsed = DateTime.Now - _assessmentStartedAt;
        var progress = Math.Clamp(AssessmentProgressBar?.Value ?? 0, 0, 100);
        double remaining;
        if (finished)
        {
            remaining = 0;
            progress = 100;
        }
        else if (progress >= 2)
        {
            remaining = elapsed.TotalSeconds * (100 - progress) / progress;
        }
        else
        {
            remaining = Math.Max(0, _assessmentEstimateSeconds - elapsed.TotalSeconds);
        }
        var eta = DateTime.Now.AddSeconds(Math.Max(0, remaining));
        AssessmentTimingText.Text = finished
            ? $"总用时 {FormatDuration(elapsed)} · 共 {_assessmentPlanned} 个请求"
            : $"已用 {FormatDuration(elapsed)} · 进度 {progress:0}% · 预计剩余 {FormatDuration(TimeSpan.FromSeconds(Math.Max(0, remaining)))} · 预计 {eta:HH:mm:ss} 结束";
    }

    private void UpdateAssessmentEstimate()
    {
        if (AssessmentEstimateText is null || AssessmentMaxConcurrencyBox is null) return;
        var profile = AssessmentProfileBox?.SelectedItem as BenchmarkService.BenchProfile
                      ?? BenchmarkService.DefaultProfile;
        var maxConcurrency = Math.Clamp(IntOf(AssessmentMaxConcurrencyBox.Text, 64), 2, 1024);
        var rampFactor = Math.Clamp(double.TryParse(AssessmentRampFactorBox?.Text?.Trim(), out var rf) ? rf : 1.5, 1.01, 4.0);
        var includeQuota = AssessmentQuotaCheck?.IsChecked == true;
        var levels = ConcurrencyService.BuildRamp(1, maxConcurrency, rampFactor);
        var bucketCount = new[]
        {
            AssessmentBucket1kCheck?.IsChecked == true,
            AssessmentBucket8kCheck?.IsChecked == true,
            AssessmentBucket32kCheck?.IsChecked == true,
            AssessmentBucket128kCheck?.IsChecked == true,
        }.Count(v => v);
        var planned = Math.Max(1, bucketCount) * levels.Sum(l => l) + (includeQuota ? 160 : 0);
        var estimateSeconds = EstimateAssessmentSeconds(profile, planned, 0,
            1, levels, includeQuota, out var calibrated);

        var low = estimateSeconds * 0.75;
        var high = estimateSeconds * 1.35;
        static string Duration(double seconds)
            => seconds < 90 ? $"{seconds:0} 秒" : $"{seconds / 60.0:0.#} 分钟";
        var warnings = new List<string>();
        var targetUsers = Math.Clamp(IntOf(AssessmentTargetUsersBox?.Text, 0), 0, 1_000_000);
        if (targetUsers > 0)
        {
            var maxTargetConcurrency = ServiceAssessmentService.DefaultScenarios
                .Max(s => targetUsers * s.ActiveUserRpm * s.ActiveRatio * s.PeakFactor *
                          s.AvgRequestSeconds / 60.0);
            if (maxTargetConcurrency > maxConcurrency)
                warnings.Add($"目标 {targetUsers:N0} 人按最紧场景约需 {maxTargetConcurrency:0} 路并发，高于当前上限 {maxConcurrency} 路");
        }
        if (AssessmentBucket128kCheck?.IsChecked != true)
            warnings.Add("未勾选 128K 档，长文档/仓库级场景会标记“未验证”");
        if (AssessmentBucket1kCheck?.IsChecked != true || AssessmentBucket8kCheck?.IsChecked != true)
            warnings.Add("1K/8K 档未全选，客服/办公/知识库场景可能未验证");

        AssessmentEstimateText.Text =
            $"预计约 {planned} 个请求 · 耗时 {Duration(low)}–{Duration(high)}" +
            (calibrated ? "（按上次实测校准）" : "（首次为粗估）") +
            $" · {bucketCount} 个输入档 × 约 {levels.Length} 档" +
            (warnings.Count > 0 ? " · " + warnings[0] : "");
        AssessmentEstimateText.ToolTip = warnings.Count > 0
            ? string.Join(Environment.NewLine, warnings)
            : "场景、使用强度和目标人数由报告自动推演。";
    }

    private void AssessmentAdvanced_Changed(object sender, RoutedEventArgs e)
    {
        if (AssessmentAdvancedPanel is null) return;
        var show = AssessmentAdvancedCheck.IsChecked == true;
        AssessmentAdvancedPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        AssessmentAdvancedCheck.Content = show ? "收起高级设置 ▴" : "高级设置 ▾";
        UpdateAssessmentEstimate();
    }

    private void AssessmentStop_Click(object sender, RoutedEventArgs e)
    {
        _assessmentCts?.Cancel();
        AssessmentStatusText.Text = "正在停止…";
    }

    private void ApplyAssessment(ServiceAssessment assessment)
    {
        AssessmentHeadlineText.Text = assessment.Headline;
        var warning = string.IsNullOrWhiteSpace(assessment.Warning)
            ? ""
            : $"{Environment.NewLine}提示：{assessment.Warning}";
        AssessmentConditionText.Text = assessment.TestConditions + warning;
        if (assessment.BottleneckDetail is { } detail)
            AssessmentConditionText.Text += $" | 瓶颈：{detail.Kind}（{detail.Source}），当前 {detail.CurrentValue} {detail.Unit}，" +
                                            $"建议提升到 {detail.SuggestedTarget}。";

        BuildAssessmentScenarioGrid();
        AssessmentEmptyState.Visibility = (assessment.Scenarios?.Count ?? 0) == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        AssessmentSummaryCard.Visibility = Visibility.Visible;
        AssessmentScenarioGrid.ItemsSource = (assessment.Scenarios ?? Array.Empty<ScenarioCapacity>())
            .Select(s => new AssessmentScenarioRow
            {
                场景 = s.Scenario?.Name ?? "",
                活跃人均 = FormatNumber(s.Scenario?.ActiveUserRpm),
                活跃比例 = $"{FormatNumber(s.Scenario?.ActiveRatio)} / {FormatNumber(s.Scenario?.PeakFactor)}",
                输入输出 = $"{FormatTokenCount(s.Scenario?.InputTokens)} in / {FormatTokenCount(s.Scenario?.OutputTokens)} out",
                请求时长 = $"{FormatNumber(s.Scenario?.AvgRequestSeconds)} s",
                每注册用户并发 = FormatNumber(s.RequiredConcurrencyPerRegistered),
                可服务注册人数 = FormatCustomers(s.MaxRegisteredUsers),
                忙时活跃人数 = FormatCustomers(s.MaxActiveUsers),
                瓶颈 = string.IsNullOrWhiteSpace(s.BottleneckSource)
                    ? s.Bottleneck ?? ""
                    : $"{s.Bottleneck}（{s.BottleneckSource}）",
            })
            .ToList();
    }

    private void AssessmentExportHtml_Click(object sender, RoutedEventArgs e)
    {
        if (_assessment is null)
        {
            MessageBox.Show(this, "请先生成一次能力评估", "暂无评估结果",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var path = Save(this, "导出能力评估报告", "HTML 文件|*.html|所有文件|*.*",
            $"模型服务能力评估_{SafeReportName(_assessmentModel)}_{_assessmentTime:yyyyMMdd_HHmmss}.html");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            File.WriteAllText(path, ServiceAssessmentReport.Html(_assessment), Encoding.UTF8);
            AssessmentStatusText.Text = $"HTML 报告已保存：{path}";
        }
        catch (Exception ex)
        {
            AssessmentStatusText.Text = "HTML 报告导出失败";
            MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void AssessmentExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_assessment is null)
        {
            MessageBox.Show(this, "请先生成一次能力评估", "暂无评估结果",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        AssessmentPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this, ServiceAssessmentReport.Html(_assessment),
                $"模型服务能力评估_{SafeReportName(_assessmentModel)}_{_assessmentTime:yyyyMMdd_HHmmss}.pdf",
                msg => AssessmentStatusText.Text = msg);
        }
        finally
        {
            AssessmentPdfButton.IsEnabled = true;
        }
    }

    private void AssessmentExportMd_Click(object sender, RoutedEventArgs e)
    {
        if (_assessment is null)
        {
            MessageBox.Show(this, "请先生成一次能力评估", "暂无评估结果",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var path = Save(this, "导出能力评估报告", "Markdown 文件|*.md|所有文件|*.*",
            $"模型服务能力评估_{SafeReportName(_assessmentModel)}_{_assessmentTime:yyyyMMdd_HHmmss}.md");
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            File.WriteAllText(path, ServiceAssessmentReport.Markdown(_assessment), Encoding.UTF8);
            AssessmentStatusText.Text = $"Markdown 报告已保存：{path}";
        }
        catch (Exception ex)
        {
            AssessmentStatusText.Text = "Markdown 报告导出失败";
            MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    /// <summary>配额画像的安全包线 → 评估用的配额快照；没有有效值时不关联配额。</summary>
    private static AssessmentQuotaSnapshot? BuildAssessmentQuotaSnapshot(QuotaSafeEnvelope? envelope)
    {
        if (envelope is null) return null;
        if (envelope.RecommendedRpm is null && envelope.RecommendedTpm is null
            && envelope.RecommendedInputTpm is null && envelope.RecommendedOutputTpm is null
            && envelope.RecommendedConcurrency is null)
            return null;
        return new AssessmentQuotaSnapshot(
            envelope.RecommendedRpm,
            envelope.RecommendedTpm,
            envelope.RecommendedInputTpm,
            envelope.RecommendedOutputTpm,
            envelope.RecommendedConcurrency);
    }

    /// <summary>列由代码创建；若 XAML 已定义列则沿用，避免重复。</summary>
    private void BuildAssessmentScenarioGrid()
    {
        if (AssessmentScenarioGrid.Columns.Count > 0) return;
        foreach (var (header, prop, width, tip) in new (string, string, double, string)[]
        {
            ("场景", "场景", 120, "人员业务场景画像。"),
            ("活跃人均 RPM", "活跃人均", 105, "活跃用户每分钟发起的请求数；注册用户还要乘以忙时活跃比例。"),
            ("α / β", "活跃比例", 90, "忙时活跃比例 α / 峰值系数 β；办公人员不会所有时刻同时发请求。"),
            ("输入 / 输出", "输入输出", 150, "该场景单次请求的平均输入 / 输出 token 数。"),
            ("请求时长", "请求时长", 90, "单次请求平均占用时长。"),
            ("每注册用户并发", "每注册用户并发", 120, "每个注册用户在峰值时占用的并发流数量。"),
            ("可服务注册人数", "可服务注册人数", 120, "按五项上限（RPM/TPM/并发/prefill/decode）取最小后，可服务的注册人数。"),
            ("忙时活跃人数", "忙时活跃人数", 110, "可服务注册人数 × 忙时活跃比例 α。"),
            ("瓶颈", "瓶颈", 190, "限制该场景容量的主要资源，以及是合同配额还是实测服务能力。"),
        })
        {
            AssessmentScenarioGrid.Columns.Add(new DataGridTextColumn
            {
                Header = HeaderWithTip(header, tip),
                Binding = new System.Windows.Data.Binding(prop),
                Width = width,
                ElementStyle = GridCellTextStyle,
            });
        }
    }

    /// <summary>把模型名里不能出现在文件名中的字符替换掉，便于报告按模型区分。</summary>
    private static string SafeReportName(string? name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string((name ?? "").Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        if (cleaned.Length > 48) cleaned = cleaned[..48];
        return string.IsNullOrWhiteSpace(cleaned) ? "模型" : cleaned;
    }

    private static AssessmentBucket BuildBucketResult(
        string key, string name, BenchmarkService.BenchProfile profile,
        IReadOnlyList<LevelResult> levels, string stopReason)
    {
        var ordered = levels.OrderBy(l => l.Concurrency).ToList();
        var lastHealthy = ordered.LastOrDefault(l =>
            l.Throttled == 0 && l.Failed == 0 && l.SuccessRate >= 99);
        var firstFailure = ordered.FirstOrDefault(l => l.Throttled > 0 || l.Failed > 0);
        var sustained = ordered.FirstOrDefault(l =>
            l.Planned > 0 &&
            (100.0 * Math.Max(0, l.Planned - l.Success) / l.Planned >= 1.0 || l.SuccessRate < 99));
        var conc = lastHealthy is null ? 0 : Math.Max(0, lastHealthy.Concurrency);
        var avgIn = lastHealthy is { Success: > 0 } ? lastHealthy.InputTokens / (double)lastHealthy.Success : 0;
        var avgOut = lastHealthy is { Success: > 0 } ? lastHealthy.OutputTokens / (double)lastHealthy.Success : 0;
        var ttft = lastHealthy?.TtftP50 is double t && t > 0 ? t / 1000.0 : 0;
        var dur = lastHealthy?.DurationP50 is double d && d > 0 ? d / 1000.0 : 0;
        double? prefill = conc > 0 && avgIn > 0 && ttft > 0 ? conc * avgIn / ttft : null;
        double? decode = conc > 0 && avgOut > 0 && dur > ttft ? conc * avgOut / (dur - ttft) : null;
        return new AssessmentBucket(
            key, name, profile.InputTokens, profile.MaxTokens,
            ordered, lastHealthy, firstFailure, sustained, stopReason,
            conc * 0.7,
            (lastHealthy?.SuccessRpm ?? 0) * 0.7,
            lastHealthy?.Tpm is double tpm ? tpm * 0.7 : null,
            prefill, decode);
    }

    private static string FormatNumber(double? value)
        => value is null ? "—" : value.Value.ToString("0.##");

    private static string FormatCustomers(double? value)
        => value is null ? "—"
            : value.Value > 0 && value.Value < 1 ? "<1"
            : Math.Floor(value.Value).ToString("N0");

    private static string FormatTokenCount(double? value)
        => value is null ? "—" : value.Value >= 1000 ? $"{value.Value / 1000:0.#}K" : value.Value.ToString("0.#");
}
