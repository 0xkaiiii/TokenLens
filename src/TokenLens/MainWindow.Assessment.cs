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
    private Func<string>? _assessmentStatusProvider;
    private Func<string>? _assessmentHeadlineProvider;
    private bool _assessmentTimingFinished;
    private TimeSpan _assessmentFinishedElapsed;
    private bool _assessmentSummaryDetailsExpanded;

    /// <summary>常规输入档之间的冷却秒数。</summary>
    private const int AssessmentTierCooldownSeconds = 3;
    /// <summary>上一输入档出现 429 后，进入下一档前的冷却秒数（避开限流余波）。</summary>
    private const int AssessmentTierThrottleCooldownSeconds = 30;
    /// <summary>小样本偶发 429 确认复测前的等待毫秒数。</summary>
    private const int AssessmentSporadicRetryDelayMs = 3000;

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

    private void SetAssessmentStatus(Func<string> provider)
    {
        _assessmentStatusProvider = provider;
        AssessmentStatusText.Text = provider();
    }

    private void SetAssessmentStatus(string zh, string en) =>
        SetAssessmentStatus(() => Loc.T(zh, en));

    private void SetAssessmentHeadline(Func<string>? provider)
    {
        _assessmentHeadlineProvider = provider;
        if (provider is not null) AssessmentHeadlineText.Text = provider();
    }

    private void SetAssessmentHeadlineText(string text)
    {
        _assessmentHeadlineProvider = null;
        AssessmentHeadlineText.Text = text;
    }

    private static string AssessmentBucketName(string key) => key switch
    {
        "1k" => Loc.T("1K 档", "1K tier"),
        "8k" => Loc.T("8K 档", "8K tier"),
        "16k" => Loc.T("16K 档", "16K tier"),
        "32k" => Loc.T("32K 档", "32K tier"),
        "128k" => Loc.T("128K 档", "128K tier"),
        _ => key,
    };

    /// <summary>语言切换后刷新代码设置的文案，保留输入、选择与评估结果。</summary>
    private void RefreshAssessmentLanguage()
    {
        if (AssessmentStatusText is null || AssessmentEstimateText is null || AssessmentTimingText is null
            || AssessmentAdvancedCheck is null || AssessmentAdvancedPanel is null
            || AssessmentHeadlineText is null || AssessmentConditionText is null
            || AssessmentSummaryDetailButton is null || AssessmentSummaryDetailPanel is null
            || AssessmentScenarioGrid is null)
            return;
        UpdateAssessmentCacheInfoText();
        AssessmentAdvancedCheck.Content = AssessmentAdvancedPanel.Visibility == Visibility.Visible
            ? Loc.T("收起高级设置 ▴", "Hide advanced settings ▴")
            : Loc.T("高级设置 ▾", "Advanced settings ▾");
        BuildAssessmentScenarioGrid();
        if (_assessmentStatusProvider is not null)
            AssessmentStatusText.Text = _assessmentStatusProvider();
        if (_assessmentHeadlineProvider is not null)
            AssessmentHeadlineText.Text = _assessmentHeadlineProvider();
        if (_assessment is not null)
        {
            AssessmentConditionText.Text = FormatAssessmentCondition(_assessment);
            UpdateAssessmentSummaryDetailUi();
            if (AssessmentScenarioGrid.ItemsSource is not null)
                AssessmentScenarioGrid.ItemsSource = BuildAssessmentRows(_assessment);
        }
        UpdateAssessmentEstimate();
        RefreshAssessmentCheckpointCard();
        if (_assessmentTimingFinished)
            AssessmentTimingText.Text = Loc.F("已结束 · 总用时 {0}", "Finished · Total time {0}",
                FormatDuration(_assessmentFinishedElapsed));
        else if (!string.IsNullOrEmpty(AssessmentTimingText.Text))
            UpdateAssessmentTiming();
    }

    private async void AssessmentGenerate_Click(object sender, RoutedEventArgs e)
    {
        if (_assessmentCts is not null) return;
        var resume = _pendingResume;
        _pendingResume = null;
        if (resume is null)
        {
            var existing = AssessmentCheckpointStore.Load();
            if (existing is not null)
            {
                var summary = FormatAssessmentCheckpointSummary(existing);
                var choice = MessageBox.Show(this,
                    Loc.F("发现未完成的评估：{0} · {1}\n{2}\n\n是：继续上次评估；否：丢弃断点并重新开始；取消：返回。",
                        "Unfinished assessment found: {0} · {1}\n{2}\n\nYes: resume; No: discard checkpoint and start over; Cancel: go back.",
                        existing.Model, existing.BaseUrl, summary),
                    Loc.T("未完成的评估", "Unfinished Assessment"),
                    MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (choice == MessageBoxResult.Cancel) return;
                if (choice == MessageBoxResult.Yes)
                {
                    resume = existing;
                    RestoreAssessmentControlsFromCheckpoint(existing);
                }
                else
                {
                    AssessmentCheckpointStore.Delete();
                    RefreshAssessmentCheckpointCard();
                }
            }
        }
        var model = AssessmentModelBox.SelectedItem is ModelItem selected ? selected.Name : AssessmentModelBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(model) || _models.All(m => m.Name != model))
        {
            model = _models.FirstOrDefault(m => m.IsSelected)?.Name
                    ?? _models.FirstOrDefault()?.Name
                    ?? AssessmentModelBox.Text.Trim();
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
        if (resume is not null)
        {
            var gwNow = Gateway.Trim().TrimEnd('/');
            var gwCp = resume.BaseUrl.Trim().TrimEnd('/');
            if (!string.Equals(gwNow, gwCp, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this,
                    Loc.F("当前连接的 Base URL（{0}）与断点（{1}）不一致。\n请先把 Base URL 恢复为断点地址再继续评估，避免不同端点的数据混在一起。",
                        "The current Base URL ({0}) does not match the checkpoint ({1}).\nRestore the Base URL to the checkpoint address before resuming so results from different endpoints are not mixed.",
                        Gateway, resume.BaseUrl),
                    Loc.T("连接不一致", "Connection Mismatch"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            model = resume.Model;
        }

        var profile = AssessmentProfileBox.SelectedItem as BenchmarkService.BenchProfile
                      ?? BenchmarkService.DefaultProfile;
        var maxConcurrency = Math.Clamp(IntOf(AssessmentMaxConcurrencyBox.Text, 64), 2, 1024);
        var rounds = Math.Clamp(IntOf(AssessmentRoundsBox.Text, 2), 1, 10);
        var singleRounds = Math.Clamp(IntOf(AssessmentSingleRoundsBox.Text, 20), 1, 20);
        var includeQuota = AssessmentQuotaCheck.IsChecked == true;
        var targetUsers = Math.Clamp(IntOf(AssessmentTargetUsersBox.Text, 0), 0, 1_000_000);
        var claimedRpm = Math.Max(0, DoubleOf(AssessmentClaimedRpmBox?.Text, 0));
        var claimedTpmRaw = DoubleOf(AssessmentClaimedTpmBox?.Text, 0);
        double? claimedTpm = claimedTpmRaw > 0 ? claimedTpmRaw : null;
        const double intensity = 1.0;
        var intensityLabel = Loc.T("自动（轻量 / 日常 / 重度）", "Auto (Light / Daily / Heavy)");
        // 缓存口径只有两种：冷缓存基线（不开启缓存）与热缓存（构造稳定前缀并预热，按场景内置命中率实测与折算）。
        var warmCache = AssessmentCacheModeBox.SelectedIndex == 1;
        const bool useBuiltInCache = false;
        var cacheLabel = warmCache
            ? Loc.T("热缓存（场景内置命中率）", "Warm cache (built-in hit rate per scenario)")
            : Loc.T("冷缓存（不开启缓存）", "Cold cache (cache disabled)");
        var rampFactor = Math.Clamp(double.TryParse(AssessmentRampFactorBox.Text.Trim(), out var rf) ? rf : 1.5, 1.01, 4.0);
        var stopPolicy = AssessmentStopPolicyBox.SelectedIndex switch
        {
            1 => StopPolicy.FirstError,
            2 => StopPolicy.Off,
            _ => StopPolicy.Sustained,
        };
        if (resume is not null)
        {
            if (BenchmarkService.Profiles.FirstOrDefault(p => p.Key == resume.ProfileKey) is { } resumedProfile)
                profile = resumedProfile;
            maxConcurrency = Math.Clamp(resume.MaxConcurrency, 2, 1024);
            rampFactor = Math.Clamp(resume.RampFactor, 1.01, 4.0);
            warmCache = resume.WarmCache;
            cacheLabel = warmCache
                ? Loc.T("热缓存（场景内置命中率）", "Warm cache (built-in hit rate per scenario)")
                : Loc.T("冷缓存（不开启缓存）", "Cold cache (cache disabled)");
            stopPolicy = Enum.TryParse<StopPolicy>(resume.StopPolicy, true, out var resumedPolicy)
                ? resumedPolicy : StopPolicy.Sustained;
            targetUsers = Math.Clamp(resume.TargetUsers, 0, 1_000_000);
            claimedRpm = Math.Max(0, resume.ClaimedRpm);
            claimedTpm = resume.ClaimedTpm;
            includeQuota = resume.IncludeQuota;
        }
        var bucketCount = new[]
        {
            AssessmentBucket1kCheck.IsChecked == true,
            AssessmentBucket8kCheck.IsChecked == true,
            AssessmentBucket16kCheck.IsChecked == true,
            AssessmentBucket32kCheck.IsChecked == true,
            AssessmentBucket128kCheck.IsChecked == true,
        }.Count(v => v);
        var plannedLevels = ConcurrencyService.BuildRamp(1, maxConcurrency, rampFactor);
        var planned = Math.Max(1, bucketCount) * plannedLevels.Sum(l => l * 1) + (includeQuota ? 160 : 0);
        _assessmentPlanned = planned;
        _assessmentEstimateSeconds = EstimateAssessmentSeconds(profile, planned, 0,
            1, plannedLevels, includeQuota, out _);
        UpdateAssessmentEstimate();
        if (resume is null && (profile.InputTokens > 8000 || planned > 800))
        {
            var ok = MessageBox.Show(this,
                Loc.F("本次评估将使用「{0}」（{1:0.#}K 输入），并发上限 {2}，预计请求量约 {3} 个，可能产生较高费用和较长时间。\n是否继续？",
                    "This assessment will use \"{0}\" ({1:0.#}K input) with a concurrency cap of {2} and about {3} requests. It may incur higher costs and take a long time.\nContinue?",
                    profile.Name, profile.InputTokens / 1000.0, maxConcurrency, planned),
                Loc.T("确认能力评估", "Confirm Capability Assessment"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
            if (!ok) return;
        }

        _assessmentCts = new CancellationTokenSource();
        _assessmentRunStarted = DateTime.Now;
        _assessmentStartedAt = DateTime.Now;
        _assessmentTimingFinished = false;
        _assessmentFinishedElapsed = TimeSpan.Zero;
        StartAssessmentTimer();
        _assessment = null;
        AssessmentGenerateButton.IsEnabled = false;
        AssessmentStopButton.IsEnabled = true;
        AssessmentHtmlButton.IsEnabled = AssessmentPdfButton.IsEnabled = AssessmentMdButton.IsEnabled = false;
        ResetAssessmentProgressVisual(resume);
        SetAssessmentHeadline(() => resume is null
            ? Loc.T("评估进行中，请勿关闭程序。", "Assessment in progress. Do not close the application.")
            : Loc.T("续测进行中，已完成部分将跳过。", "Resuming assessment; completed levels will be skipped."));
        _assessmentSummaryDetailsExpanded = false;
        AssessmentConditionText.Text = "";
        UpdateAssessmentSummaryDetailUi();
        AssessmentScenarioGrid.ItemsSource = null;
        AssessmentEmptyState.Visibility = Visibility.Visible;
        AssessmentSummaryCard.Visibility = Visibility.Collapsed;

        var runPrompt = BenchmarkService.BuildRunPrompt(profile, profile.Task);
        var system = profile.System ?? "";
        var proto = ResolvedProtocol;
        var gateway = Gateway;
        var key = ApiKeyBox.Password;
        var at = resume?.StartedAt ?? DateTime.Now;

        try
        {
            var bucketSpecs = new (string Key, string Name, string ProfileKey, bool Enabled)[]
            {
                ("1k", AssessmentBucketName("1k"), "standard_1k", AssessmentBucket1kCheck.IsChecked == true),
                ("8k", AssessmentBucketName("8k"), "long_8k", AssessmentBucket8kCheck.IsChecked == true),
                ("16k", AssessmentBucketName("16k"), "long_16k", AssessmentBucket16kCheck.IsChecked == true),
                ("32k", AssessmentBucketName("32k"), "agent_32k_natural", AssessmentBucket32kCheck.IsChecked == true),
                ("128k", AssessmentBucketName("128k"), "agent_128k", AssessmentBucket128kCheck.IsChecked == true),
            };
            List<(string Key, string Name, string ProfileKey, bool Enabled)> selectedBuckets;
            if (resume is not null)
            {
                selectedBuckets = resume.Buckets
                    .Where(b => !string.IsNullOrWhiteSpace(b.Key))
                    .Select(b => (b.Key,
                        string.IsNullOrWhiteSpace(b.Name) ? AssessmentBucketName(b.Key) : b.Name,
                        string.IsNullOrWhiteSpace(b.ProfileKey) ? bucketSpecs.FirstOrDefault(x => x.Key == b.Key).ProfileKey ?? "standard_1k" : b.ProfileKey,
                        true))
                    .ToList();
            }
            else
            {
                selectedBuckets = bucketSpecs.Where(b => b.Enabled).ToList();
            }
            if (selectedBuckets.Count == 0)
            {
                MessageBox.Show(this,
                    Loc.T("请至少选择一个测试输入档（1K / 8K / 16K / 32K / 128K）",
                        "Select at least one input tier (1K / 8K / 16K / 32K / 128K)"),
                    Loc.T("参数错误", "Invalid Parameters"));
                return;
            }

            var cp = resume ?? new AssessmentCheckpoint
            {
                Id = Guid.NewGuid().ToString("N"),
                BaseUrl = gateway,
                Model = model,
                Protocol = proto,
                StartedAt = at,
                TargetUsers = targetUsers,
                WarmCache = warmCache,
                MaxConcurrency = maxConcurrency,
                RampFactor = rampFactor,
                StopPolicy = stopPolicy.ToString(),
                ClaimedRpm = claimedRpm,
                ClaimedTpm = claimedTpm,
                IncludeQuota = includeQuota,
                ProfileKey = profile.Key,
                PlannedRequests = planned,
                Buckets = selectedBuckets.Select(b => new AssessmentCheckpointBucket
                {
                    Key = b.Key, Name = b.Name, ProfileKey = b.ProfileKey,
                }).ToList(),
            };
            if (resume is not null)
            {
                cp.ResumeCount++;
                cp.LastResumedAt = DateTime.Now;
                cp.PlannedRequests = planned;
            }
            cp.Status = "running";
            cp.StopMessage = "";
            cp.ErrorMessage = "";
            _activeCheckpoint = cp;
            AssessmentCheckpointStore.Save(cp);
            AssessmentCheckpointCard.Visibility = Visibility.Collapsed;

            var allLevels = new List<LevelResult>();
            var bucketResults = new List<AssessmentBucket>();
            for (var bi = 0; bi < selectedBuckets.Count; bi++)
            {
                var spec = selectedBuckets[bi];
                var bucketProfile = BenchmarkService.Profiles.FirstOrDefault(p => p.Key == spec.ProfileKey)
                                    ?? BenchmarkService.DefaultProfile;
                var cpBucket = cp.Buckets.FirstOrDefault(b => b.Key == spec.Key);
                if (cpBucket is null)
                {
                    cpBucket = new AssessmentCheckpointBucket { Key = spec.Key, Name = spec.Name, ProfileKey = spec.ProfileKey };
                    cp.Buckets.Add(cpBucket);
                    AssessmentCheckpointStore.Save(cp);
                }
                var ramp = ConcurrencyService.BuildRamp(1, maxConcurrency, rampFactor);
                if (cpBucket.Completed)
                {
                    var savedLevels = cpBucket.Levels.ToList();
                    allLevels.AddRange(savedLevels);
                    bucketResults.Add(BuildBucketResult(spec.Key, spec.Name, bucketProfile, savedLevels, cpBucket.StopReason));
                    MarkAssessmentTierCompleted(bi);
                    continue;
                }
                var priorLevels = cpBucket.Levels.ToList();
                var skip = Math.Min(priorLevels.Count, ramp.Length);
                if (skip >= ramp.Length)
                {
                    cpBucket.Completed = true;
                    AssessmentCheckpointStore.Save(cp);
                    allLevels.AddRange(priorLevels);
                    bucketResults.Add(BuildBucketResult(spec.Key, spec.Name, bucketProfile, priorLevels, cpBucket.StopReason));
                    MarkAssessmentTierCompleted(bi);
                    continue;
                }

                var bucketPrompt = BenchmarkService.BuildRunPrompt(bucketProfile, bucketProfile.Task);
                string? sharedPrefix = null;
                var bucketHitRate = warmCache ? ServiceAssessmentService.WarmCacheHitRateForBucket(spec.Key) : 0;
                if (warmCache)
                {
                    // 共享长前缀（按场景内置命中率）+ 变化尾部：预热后正式请求复用前缀，尾部每请求不同。
                    var split = StressService.BuildCachedInputPrompt(
                        bucketProfile.InputTokens, bucketProfile.Task, bucketProfile.System, bucketHitRate);
                    sharedPrefix = split.Prefix;
                    bucketPrompt = split.Tail;
                }
                SetAssessmentStatus(() => resume is not null && skip > 0 && bi == 0
                    ? Loc.F("② 续测输入档：{0}，从第 {1} 档（共 {2} 档）继续…",
                        "② Resuming tier: {0}, from level {1} of {2}…", AssessmentBucketName(spec.Key), skip + 1, ramp.Length)
                    : Loc.F("② 分输入档爬坡：{0}，1→{1} 路…",
                        "② Per-tier ramp: {0}, 1→{1} streams…", AssessmentBucketName(spec.Key), maxConcurrency));
                UpdateAssessmentTiming();
                var bucketOptions = new LoadOptions
                {
                    Mode = LoadMode.Ladder,
                    Concurrency = maxConcurrency,
                    Rounds = 1,
                    RandomizePrompt = true,
                    CacheControl = warmCache,
                    WarmupRequests = warmCache ? 2 : 0,
                    SharedPrefix = sharedPrefix,
                    AutoStop = true,
                    StopPolicy = stopPolicy,
                    RampFactor = rampFactor,
                    StartConcurrency = 1,
                    TimeoutSeconds = bucketProfile.TimeoutSeconds,
                    ConfirmSporadicThrottle = true,
                    ConfirmRetryDelayMs = AssessmentSporadicRetryDelayMs,
                };
                var bucketIndex = bi;
                var bucketProgress = new Progress<(string Model, int Done, int Total, int ModelIndex, int ModelCount)>(p =>
                {
                    var fraction = bucketIndex + (p.Total > 0 ? (double)p.Done / p.Total : 0);
                    fraction = Math.Min(fraction, selectedBuckets.Count);
                    UpdateAssessmentProgress(20 + 60 * fraction / Math.Max(1, selectedBuckets.Count), animate: true);
                    UpdateAssessmentRampStatus(bucketIndex, ramp, p.Done, p.Total, selectedBuckets.Count);
                });
                Action<string, LevelResult> levelDone = (_, levelResult) =>
                {
                    lock (cpBucket) cpBucket.Levels.Add(levelResult);
                    AssessmentCheckpointStore.Save(cp);
                };
                var outcome = await ConcurrencyService.RunAsync(gateway, key, new[] { model }, proto,
                    bucketOptions, false, bucketPrompt, bucketProfile.System ?? "", bucketProfile.MaxTokens,
                    bucketProgress, _assessmentCts.Token, capabilities: null,
                    ladderOverride: ramp, skipLevels: skip, priorLevels: priorLevels,
                    levelCompleted: levelDone);
                var combinedLevels = cpBucket.Levels.ToList();
                cpBucket.Completed = true;
                cpBucket.StopReason = outcome.StopReason;
                AssessmentCheckpointStore.Save(cp);
                allLevels.AddRange(combinedLevels);
                bucketResults.Add(BuildBucketResult(spec.Key, spec.Name, bucketProfile, combinedLevels, cpBucket.StopReason));
                MarkAssessmentTierCompleted(bi);

                // 档位之间冷却：上一档出现过 429 时多等一会，避免限流余波污染下一档的低并发前几档。
                var hasPendingAfter = false;
                for (var later = bi + 1; later < selectedBuckets.Count; later++)
                    if (cp.Buckets.FirstOrDefault(x => x.Key == selectedBuckets[later].Key) is not { Completed: true })
                        hasPendingAfter = true;
                if (hasPendingAfter)
                {
                    var throttledSeen = combinedLevels.Any(l => l.Throttled > 0);
                    var cooldownSeconds = throttledSeen
                        ? AssessmentTierThrottleCooldownSeconds
                        : AssessmentTierCooldownSeconds;
                    await AssessmentCooldownAsync(cooldownSeconds, throttledSeen, _assessmentCts.Token);
                    UpdateAssessmentTiming();
                }
            }

            QuotaOutcome? quotaOutcome = null;
            var quotaProbeMax = Math.Min(maxConcurrency, 256);
            if (includeQuota)
            {
                SetAssessmentPhase(3);
                SetAssessmentStatus(() => Loc.T("③ 配额探测：RPM / TPM / 并发…",
                    "③ Quota probing: RPM / TPM / concurrency…"));
                UpdateAssessmentTiming();
                cp.Quota ??= new AssessmentCheckpointQuota();
                var priorQuota = cp.Quota.CompletedDimensions.ToList();
                var quotaOptions = new QuotaOptions
                {
                    Dimensions = QuotaDimension.Rpm | QuotaDimension.Tpm | QuotaDimension.InputTpm
                                 | QuotaDimension.OutputTpm | QuotaDimension.Concurrency,
                    MaxRequestsPerProbe = 60,
                    MaxConcurrent = quotaProbeMax,
                    InputTokens = Math.Clamp(profile.InputTokens, 128, 2048),
                    OutputTokens = 32,
                    StartRate = 2,
                    MaxRate = Math.Min(64, Math.Max(8, maxConcurrency)),
                    RampHoldSeconds = 4,
                    CooldownMs = 500,
                    StopOnFirst429 = true,
                    ConfirmSporadicThrottle = true,
                    ConfirmRetryDelayMs = 3000,
                    SettleAfterTripSeconds = 60,
                    InitialSettleSeconds = 60,
                };
                var quotaProgress = new Progress<QuotaProgress>(p =>
                {
                    if (p.IsCooldown)
                    {
                        ShowAssessmentCooldown(p.CooldownTotalSeconds, p.CooldownRemainingSeconds, true);
                        SetAssessmentStatus(() => Loc.F("③ 配额探测：{0} 后开始下一维度…",
                            "③ Quota probing: next dimension in {0}…", FormatDuration(TimeSpan.FromSeconds(Math.Max(0, p.CooldownRemainingSeconds)))));
                    }
                    else
                    {
                        HideAssessmentCooldown();
                        UpdateAssessmentQuotaStatus(p);
                    }
                    var fraction = p.DimensionCount > 0
                        ? ((p.DimensionIndex - 1) + (p.Total > 0 ? (double)p.Done / p.Total : 0)) / p.DimensionCount
                        : 0;
                    UpdateAssessmentProgress(80 + 18 * fraction, animate: true);
                });
                quotaOutcome = await QuotaService.RunAsync(gateway, key, model, proto,
                    quotaOptions, quotaProgress, _assessmentCts.Token,
                    priorResults: priorQuota,
                    priorTotalRequests: cp.Quota.TotalRequests,
                    dimensionCompleted: (dimResult, totalReq) =>
                    {
                        cp.Quota.CompletedDimensions.Add(dimResult);
                        cp.Quota.TotalRequests = totalReq;
                        AssessmentCheckpointStore.Save(cp);
                    });
                HideAssessmentCooldown();
                _quotaOutcome = quotaOutcome;
            }

            SetAssessmentPhase(4);
            SetAssessmentStatus(() => Loc.T("正在生成评估报告…", "Generating assessment report…"));
            UpdateAssessmentTiming();
            // 顶层指标取 32K 档（没有就取第一个输入档）；场景容量由各自对应的输入档决定。
            var primaryBucket = bucketResults.FirstOrDefault(b => b.Key == "32k") ?? bucketResults[0];
            var levels = primaryBucket.Levels.ToList();
            var assessment = ServiceAssessmentService.Build(gateway, model, proto, at, levels,
                BuildAssessmentQuotaSnapshot(quotaOutcome?.SafeEnvelope), null, 0.7,
                0, null, null,
                targetUsers, intensity, intensityLabel, "", cacheLabel, 0, 0.1,
                primaryBucket.InputTokens, primaryBucket.Name, primaryBucket.InputTokens, primaryBucket.MaxTokens,
                bucketResults, useBuiltInCache, claimedRpm, claimedTpm, warmCache);
            assessment = assessment with
            {
                TestConditions = assessment.TestConditions +
                    Loc.F("；分输入档爬坡：{0}", "; per-tier ramp: {0}",
                        string.Join(" / ", bucketResults.Select(b => b.Name))) +
                    Loc.F("；每个输入档停止策略 {0}，爬坡倍率 {1:0.##}",
                        "; stop policy per input tier: {0}; ramp factor {1:0.##}",
                        AssessmentStopPolicyBox.Text, rampFactor) +
                    Loc.F("；档位间冷却：常规 {0} 秒，上一档出现限流后 {1} 秒；小样本偶发 429 冷却 {2:0.#} 秒后复测一次",
                        "; inter-tier cooldown: {0}s normally, {1}s after a throttled tier; small-sample sporadic 429s are re-tested once after {2:0.#}s",
                        AssessmentTierCooldownSeconds, AssessmentTierThrottleCooldownSeconds,
                        AssessmentSporadicRetryDelayMs / 1000.0) +
                    Loc.F("；缓存口径 {0}", "; cache mode: {0}", cacheLabel) +
                    (includeQuota
                        ? Loc.F("；配额并发探测上限 {0} 路（仅参考）",
                            "; quota concurrency probe cap {0} streams (reference only)", quotaProbeMax)
                        : ""),
            };
            _assessment = assessment;
            _assessmentTime = at;
            _assessmentBaseUrl = gateway;
            _assessmentModel = model;
            _assessmentProtocol = proto;

            ApplyAssessment(assessment);
            CompleteAssessmentProgressVisual();
            AssessmentHtmlButton.IsEnabled = AssessmentPdfButton.IsEnabled = AssessmentMdButton.IsEnabled = true;

            Directory.CreateDirectory(ConfigStore.DefaultOutputDir);
            var reportPath = Path.Combine(ConfigStore.DefaultOutputDir,
                AssessmentReportBaseName(model, at, "html"));
            File.WriteAllText(reportPath, ServiceAssessmentReport.Html(assessment), Encoding.UTF8);
            SaveHistoryEntry(Loc.T("服务能力评估", "Service Capability Assessment"),
                model, model, gateway, proto, Loc.T("成功", "Success"),
                Loc.F("已验证 {0} 个场景 · 安全并发 {1:0.#} 路",
                    "Verified {0} scenarios · safe concurrency {1:0.#} streams",
                    assessment.Scenarios?.Count ?? 0, assessment.SafeConcurrency) +
                (assessment.TargetUsers > 0
                    ? Loc.F(" · 目标 {0} 人", " · target {0} users", assessment.TargetUsers)
                    : ""),
                ServiceAssessmentReport.Html(assessment), assessment);
            _assessmentLastSeconds = (DateTime.Now - _assessmentRunStarted).TotalSeconds;
            _assessmentLastPlanned = allLevels.Sum(r => r.Planned)
                                     + (quotaOutcome?.TotalRequests ?? 0);
            AssessmentCheckpointStore.Delete();
            _activeCheckpoint = null;
            StopAssessmentTimer();
            UpdateAssessmentTiming(true);
            UpdateAssessmentEstimate();
            SetAssessmentStatus(() => Loc.F("评估完成，报告已自动保存：{0}",
                "Assessment complete. Report auto-saved: {0}", reportPath));
        }
        catch (OperationCanceledException)
        {
            if (_activeCheckpoint is not null)
            {
                _activeCheckpoint.Status = "stopped";
                _activeCheckpoint.StopMessage = Loc.T("手动停止", "Stopped manually");
                AssessmentCheckpointStore.Save(_activeCheckpoint);
            }
            StopAssessmentAnimations();
            SetAssessmentStatus("评估已停止，断点已保存", "Assessment stopped; checkpoint saved");
            SetAssessmentHeadline(() => Loc.T("已停止，断点已保存；点击上方「继续评估」可从已完成档位继续。",
                "Stopped; checkpoint saved. Click “Resume Assessment” above to continue from the completed levels."));
        }
        catch (Exception ex)
        {
            if (_activeCheckpoint is not null)
            {
                _activeCheckpoint.Status = "failed";
                _activeCheckpoint.ErrorMessage = ex.Message;
                _activeCheckpoint.StopMessage = Loc.T("异常中断", "Interrupted by error");
                AssessmentCheckpointStore.Save(_activeCheckpoint);
            }
            StopAssessmentAnimations();
            SetAssessmentStatus("评估失败，断点已保存", "Assessment failed; checkpoint saved");
            SetAssessmentHeadlineText(ex.Message);
            MessageBox.Show(this, ex.Message, Loc.T("评估失败", "Assessment Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            AssessmentGenerateButton.IsEnabled = true;
            AssessmentStopButton.IsEnabled = false;
            StopAssessmentTimer();
            if (_assessmentStartedAt != default)
            {
                _assessmentTimingFinished = true;
                _assessmentFinishedElapsed = DateTime.Now - _assessmentStartedAt;
                AssessmentTimingText.Text = Loc.F("已结束 · 总用时 {0}", "Finished · Total time {0}",
                    FormatDuration(_assessmentFinishedElapsed));
            }
            _assessmentCts?.Dispose();
            _assessmentCts = null;
            _activeCheckpoint = null;
            RefreshAssessmentCheckpointCard();
        }
    }

    private void AssessmentParams_Changed(object sender, RoutedEventArgs e)
        => UpdateAssessmentEstimate();

    private void AssessmentCacheMode_Changed(object sender, RoutedEventArgs e)
        => UpdateAssessmentEstimate();

    /// <summary>场景内置缓存命中率展示（随语言切换刷新）。</summary>
    private void UpdateAssessmentCacheInfoText()
    {
        if (AssessmentCacheBuiltinInfoText is null) return;
        AssessmentCacheBuiltinInfoText.Text = string.Join(" · ",
            ServiceAssessmentService.DefaultScenarios.Select(sc =>
                $"{sc.Name} {sc.CacheHitRate * 100:0}%"));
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
               + (includeQuota ? 240 : 0);
    }

    private void StartAssessmentTimer()
    {
        StopAssessmentTimer();
        _lastAssessmentTimingTextUpdate = DateTime.MinValue;
        // 100ms 刷新用于平滑冷却倒计时与动效；文字行节流到约 400ms 一次。
        _assessmentTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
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
        UpdateAssessmentCooldownVisual();
        var now = DateTime.Now;
        if (!finished && (now - _lastAssessmentTimingTextUpdate).TotalMilliseconds < 400) return;
        _lastAssessmentTimingTextUpdate = now;
        var elapsed = now - _assessmentStartedAt;
        var progress = Math.Clamp(_assessmentProgressTarget > 0 ? _assessmentProgressTarget : AssessmentProgressBar?.Value ?? 0, 0, 100);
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
        var eta = now.AddSeconds(Math.Max(0, remaining));
        AssessmentTimingText.Text = finished
            ? Loc.F("总用时 {0} · 共 {1} 个请求", "Total time {0} · {1} requests",
                FormatDuration(elapsed), _assessmentPlanned)
            : Loc.F("已用 {0} · 预计剩余 {1} · 预计 {2:HH:mm:ss} 结束",
                "Elapsed {0} · Remaining {1} · ETA {2:HH:mm:ss}",
                FormatDuration(elapsed),
                FormatDuration(TimeSpan.FromSeconds(Math.Max(0, remaining))), eta);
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
            AssessmentBucket16kCheck?.IsChecked == true,
            AssessmentBucket32kCheck?.IsChecked == true,
            AssessmentBucket128kCheck?.IsChecked == true,
        }.Count(v => v);
        var planned = Math.Max(1, bucketCount) * levels.Sum(l => l) + (includeQuota ? 160 : 0);
        var estimateSeconds = EstimateAssessmentSeconds(profile, planned, 0,
            1, levels, includeQuota, out var calibrated);

        var low = estimateSeconds * 0.75;
        var high = estimateSeconds * 1.35;
        string Duration(double seconds)
            => seconds < 90
                ? Loc.F("{0:0} 秒", "{0:0}s", seconds)
                : Loc.F("{0:0.#} 分钟", "{0:0.#} min", seconds / 60.0);
        var warnings = new List<string>();
        var targetUsers = Math.Clamp(IntOf(AssessmentTargetUsersBox?.Text, 0), 0, 1_000_000);
        if (targetUsers > 0)
        {
            var maxTargetConcurrency = ServiceAssessmentService.DefaultScenarios
                .Max(s => targetUsers * s.ActiveUserRpm * s.ActiveRatio * s.PeakFactor *
                          s.AvgRequestSeconds / 60.0);
            if (maxTargetConcurrency > maxConcurrency)
                warnings.Add(Loc.F("目标 {0:N0} 人按最紧场景约需 {1:0} 路并发，高于当前上限 {2} 路",
                    "Target {0:N0} users need ~{1:0} concurrent streams for the tightest scenario, above the current cap of {2} streams",
                    targetUsers, maxTargetConcurrency, maxConcurrency));
        }
        if (AssessmentBucket128kCheck?.IsChecked != true)
            warnings.Add(Loc.T("未勾选 128K 档，长文档/仓库级场景会标记“未验证”",
                "128K tier is unchecked; long-document/repository scenarios will be marked \"Unverified\""));
        if (AssessmentBucket1kCheck?.IsChecked != true || AssessmentBucket8kCheck?.IsChecked != true)
            warnings.Add(Loc.T("1K/8K 档未全选，客服/办公场景可能未验证",
                "Not all of 1K/8K tiers are checked; support/office scenarios may be unverified"));
        if (AssessmentBucket16kCheck?.IsChecked != true)
            warnings.Add(Loc.T("未勾选 16K 档，知识库问答场景可能未验证",
                "16K tier is unchecked; knowledge-base Q&A may be unverified"));

        AssessmentEstimateText.Text =
            Loc.F("预计约 {0} 个请求 · 耗时 {1}–{2}", "About {0} requests expected · est. {1}–{2}",
                planned, Duration(low), Duration(high)) +
            (calibrated
                ? Loc.T("（按上次实测校准）", " (calibrated from last run)")
                : Loc.T("（首次为粗估）", " (initial rough estimate)")) +
            Loc.F(" · {0} 个输入档 × 约 {1} 档", " · {0} input tiers × ~{1} levels",
                bucketCount, levels.Length) +
            (warnings.Count > 0 ? " · " + warnings[0] : "");
        AssessmentEstimateText.ToolTip = warnings.Count > 0
            ? string.Join(Environment.NewLine, warnings)
            : Loc.T("场景、使用强度和目标人数由报告自动推演。",
                "Scenarios, usage intensity, and target user count are derived automatically in the report.");
    }

    private void AssessmentAdvanced_Changed(object sender, RoutedEventArgs e)
    {
        if (AssessmentAdvancedPanel is null) return;
        var show = AssessmentAdvancedCheck.IsChecked == true;
        AssessmentAdvancedPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        AssessmentAdvancedCheck.Content = show
            ? Loc.T("收起高级设置 ▴", "Hide advanced settings ▴")
            : Loc.T("高级设置 ▾", "Advanced settings ▾");
        UpdateAssessmentEstimate();
    }

    private void AssessmentStop_Click(object sender, RoutedEventArgs e)
    {
        _assessmentCts?.Cancel();
        SetAssessmentStatus("正在停止…", "Stopping…");
    }

    private static string FormatAssessmentCondition(ServiceAssessment assessment)
    {
        var text = assessment.TestConditions;
        if (!string.IsNullOrWhiteSpace(assessment.Warning))
            text += Environment.NewLine + Loc.F("提示：{0}", "Note: {0}", assessment.Warning);
        if (assessment.BottleneckDetail is { } detail)
            text += Loc.F(" | 瓶颈：{0}（{1}），当前 {2} {3}，建议提升到 {4}。",
                " | Bottleneck: {0} ({1}); current {2} {3}; recommended target {4}.",
                detail.Kind, detail.Source, detail.CurrentValue, detail.Unit, detail.SuggestedTarget);
        if (assessment.ClaimedRpm is double claimedRpm || assessment.ClaimedTpm is double claimedTpm)
        {
            var parts = new List<string>();
            if (assessment.ClaimedRpm is double rpm)
                parts.Add(Loc.F("RPM {0} 次/分{1}", "RPM {0} req/min{1}", FormatNumber(rpm),
                    string.IsNullOrWhiteSpace(assessment.ClaimedRpmSource) ? "" : Loc.F("（{0}）", " ({0})", assessment.ClaimedRpmSource)));
            if (assessment.ClaimedTpm is double tpm)
                parts.Add(Loc.F("TPM {0} tok/分{1}", "TPM {0} tok/min{1}", FormatNumber(tpm),
                    string.IsNullOrWhiteSpace(assessment.ClaimedTpmSource) ? "" : Loc.F("（{0}）", " ({0})", assessment.ClaimedTpmSource)));
            text += Loc.F(" | 宣称配额：{0}（仅作对照）", " | Claimed quota: {0} (for comparison only)",
                string.Join(" · ", parts));
        }
        return text;
    }

    private static List<AssessmentScenarioRow> BuildAssessmentRows(ServiceAssessment assessment)
        => (assessment.Scenarios ?? Array.Empty<ScenarioCapacity>())
            .Select(s => new AssessmentScenarioRow
            {
                场景 = (s.Scenario?.Name ?? "") +
                       (s.BucketMatched && s.LowConfidence
                           ? Loc.T("（低置信）", " (low confidence)")
                           : ""),
                活跃人均 = FormatNumber(s.Scenario?.ActiveUserRpm),
                活跃比例 = $"{FormatNumber(s.Scenario?.ActiveRatio)} / {FormatNumber(s.Scenario?.PeakFactor)}",
                输入输出 = $"{FormatTokenCount(s.Scenario?.InputTokens)} in / {FormatTokenCount(s.Scenario?.OutputTokens)} out",
                请求时长 = $"{FormatNumber(s.Scenario?.AvgRequestSeconds)} s",
                每注册用户并发 = FormatNumber(s.RequiredConcurrencyPerRegistered),
                可服务注册人数 = FormatCustomers(s.MaxRegisteredUsers),
                忙时活跃人数 = FormatCustomers(s.MaxActiveUsers),
                瓶颈 = string.IsNullOrWhiteSpace(s.BottleneckSource)
                    ? s.Bottleneck ?? ""
                    : Loc.F("{0}（{1}）", "{0} ({1})", s.Bottleneck ?? "", s.BottleneckSource),
            })
            .ToList();

    private void ApplyAssessment(ServiceAssessment assessment)
    {
        _assessmentSummaryDetailsExpanded = false;
        AssessmentHeadlineText.Text = assessment.Headline;
        _assessmentHeadlineProvider = null;
        AssessmentConditionText.Text = FormatAssessmentCondition(assessment);
        UpdateAssessmentSummaryDetailUi();

        BuildAssessmentScenarioGrid();
        AssessmentEmptyState.Visibility = (assessment.Scenarios?.Count ?? 0) == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        AssessmentSummaryCard.Visibility = Visibility.Visible;
        AssessmentScenarioGrid.ItemsSource = BuildAssessmentRows(assessment);
    }

    private void UpdateAssessmentSummaryDetailUi()
    {
        if (AssessmentSummaryDetailButton is null || AssessmentSummaryDetailPanel is null
            || AssessmentConditionText is null)
            return;
        var hasText = !string.IsNullOrWhiteSpace(AssessmentConditionText.Text);
        AssessmentSummaryDetailButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        AssessmentSummaryDetailButton.Content = _assessmentSummaryDetailsExpanded
            ? Loc.T("收起口径与提示 ▴", "Hide basis & notes ▴")
            : Loc.T("展开口径与提示 ▾", "Show basis & notes ▾");
        AssessmentSummaryDetailPanel.Visibility = hasText && _assessmentSummaryDetailsExpanded
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void AssessmentSummaryDetail_Click(object sender, RoutedEventArgs e)
    {
        _assessmentSummaryDetailsExpanded = !_assessmentSummaryDetailsExpanded;
        UpdateAssessmentSummaryDetailUi();
    }

    private static string AssessmentReportBaseName(string model, DateTime time, string extension)
        => $"{Loc.T("模型服务能力评估", "Model_Service_Capability_Assessment")}_{SafeReportName(model)}_{time:yyyyMMdd_HHmmss}.{extension}";

    private void AssessmentExportHtml_Click(object sender, RoutedEventArgs e)
    {
        if (_assessment is null)
        {
            MessageBox.Show(this, Loc.T("请先生成一次能力评估", "Please run an assessment first"),
                Loc.T("暂无评估结果", "No Assessment Results"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var path = Save(this, Loc.T("导出能力评估报告", "Export Capability Assessment Report"),
            Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"),
            AssessmentReportBaseName(_assessmentModel, _assessmentTime, "html"));
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            File.WriteAllText(path, ServiceAssessmentReport.Html(_assessment), Encoding.UTF8);
            SetAssessmentStatus(() => Loc.F("HTML 报告已保存：{0}", "HTML report saved: {0}", path));
        }
        catch (Exception ex)
        {
            SetAssessmentStatus("HTML 报告导出失败", "Failed to export HTML report");
            MessageBox.Show(this, ex.Message, Loc.T("导出失败", "Export Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void AssessmentExportPdf_Click(object sender, RoutedEventArgs e)
    {
        if (_assessment is null)
        {
            MessageBox.Show(this, Loc.T("请先生成一次能力评估", "Please run an assessment first"),
                Loc.T("暂无评估结果", "No Assessment Results"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        AssessmentPdfButton.IsEnabled = false;
        try
        {
            await PdfExporter.ExportAsync(this, ServiceAssessmentReport.Html(_assessment),
                AssessmentReportBaseName(_assessmentModel, _assessmentTime, "pdf"),
                msg => SetAssessmentStatus(() => msg));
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
            MessageBox.Show(this, Loc.T("请先生成一次能力评估", "Please run an assessment first"),
                Loc.T("暂无评估结果", "No Assessment Results"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var path = Save(this, Loc.T("导出能力评估报告", "Export Capability Assessment Report"),
            Loc.T("Markdown 文件|*.md|所有文件|*.*", "Markdown Files|*.md|All Files|*.*"),
            AssessmentReportBaseName(_assessmentModel, _assessmentTime, "md"));
        if (string.IsNullOrWhiteSpace(path)) return;
        try
        {
            File.WriteAllText(path, ServiceAssessmentReport.Markdown(_assessment), Encoding.UTF8);
            SetAssessmentStatus(() => Loc.F("Markdown 报告已保存：{0}", "Markdown report saved: {0}", path));
        }
        catch (Exception ex)
        {
            SetAssessmentStatus("Markdown 报告导出失败", "Failed to export Markdown report");
            MessageBox.Show(this, ex.Message, Loc.T("导出失败", "Export Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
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

    private static IReadOnlyList<(string Header, string Prop, double Width, string Tip)> AssessmentScenarioColumns() => new[]
    {
        (Loc.T("场景", "Scenario"), "场景", 120.0,
            Loc.T("人员业务场景画像。", "Persona for the business scenario.")),
        (Loc.T("活跃人均 RPM", "Active User RPM"), "活跃人均", 105.0,
            Loc.T("活跃用户每分钟发起的请求数；注册用户还要乘以忙时活跃比例。",
                "Requests per minute initiated by an active user; registered users are scaled by the peak-hour active ratio.")),
        ("α / β", "活跃比例", 90.0,
            Loc.T("忙时活跃比例 α / 峰值系数 β；办公人员不会所有时刻同时发请求。",
                "Peak-hour active ratio α / peak factor β; office users do not send requests all at once.")),
        (Loc.T("输入 / 输出", "Input / Output"), "输入输出", 150.0,
            Loc.T("该场景单次请求的平均输入 / 输出 token 数。",
                "Average input / output tokens per request for this scenario.")),
        (Loc.T("请求时长", "Request Duration"), "请求时长", 90.0,
            Loc.T("单次请求平均占用时长。", "Average duration of a single request.")),
        (Loc.T("每注册用户并发", "Concurrency per Registered User"), "每注册用户并发", 120.0,
            Loc.T("每个注册用户在峰值时占用的并发流数量。",
                "Concurrent streams occupied per registered user at peak.")),
        (Loc.T("可服务注册人数", "Supported Registered Users"), "可服务注册人数", 120.0,
            Loc.T("先取首字等待 P95 达标且成功率 ≥99% 的合格档，再按 RPM / TPM / 并发 / prefill / decode 五项上限取最小后的可服务注册人数。",
                "Registered users supported after selecting the tier meeting the first-token wait P95 requirement with ≥99% success, then taking the minimum across the five limits (RPM/TPM/concurrency/prefill/decode).")),
        (Loc.T("忙时活跃人数", "Peak Active Users"), "忙时活跃人数", 110.0,
            Loc.T("可服务注册人数 × 忙时活跃比例 α。",
                "Supported registered users × peak-hour active ratio α.")),
        (Loc.T("瓶颈", "Bottleneck"), "瓶颈", 190.0,
            Loc.T("限制该场景容量的主要资源，以及是合同配额还是实测服务能力。",
                "Primary resource limiting capacity in this scenario, and whether it is a contract quota or measured service capability.")),
    };

    private static readonly HashSet<string> AssessmentNumericProps = new(StringComparer.Ordinal)
    {
        "活跃人均", "请求时长", "每注册用户并发", "可服务注册人数", "忙时活跃人数",
    };

    /// <summary>列由代码创建；若 XAML 已定义列则沿用，避免重复。</summary>
    private void BuildAssessmentScenarioGrid()
    {
        AssessmentScenarioGrid.Columns.Clear();
        var numericColumns = new List<DataGridTextColumn>();
        foreach (var (header, prop, width, tip) in AssessmentScenarioColumns())
        {
            AssessmentScenarioGrid.Columns.Add(CreateGridTextColumn(header, prop, width, tip,
                AssessmentNumericProps.Contains(prop), numericColumns));
        }
        SetupGridSorting(AssessmentScenarioGrid, numericColumns.ToArray());
    }

    /// <summary>把模型名里不能出现在文件名中的字符替换掉，便于报告按模型区分。</summary>
    private static string SafeReportName(string? name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string((name ?? "").Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        if (cleaned.Length > 48) cleaned = cleaned[..48];
        return string.IsNullOrWhiteSpace(cleaned) ? Loc.T("模型", "Model") : cleaned;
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
        var lastLevel = ordered.LastOrDefault();
        // 小样本偶发 429 导致整档提前终止：样本太少、且只是少数请求被拒，不足以证明该输入档的真实容量上限。
        var lowConfidence = lastLevel is not null
                            && ReferenceEquals(lastLevel, firstFailure)
                            && lastLevel.Throttled > 0
                            && lastLevel.Success > 0
                            && lastLevel.Throttled < lastLevel.Success
                            && lastLevel.Planned is > 0 and <= 32;
        var confidenceNote = lowConfidence
            ? Loc.F("并发 {0} 路仅 {1}/{2} 个请求被限流即整档停止（样本少），结果低置信，建议复测",
                "Stopped tier at {0} streams on only {1}/{2} throttled requests (small sample); low confidence, re-test recommended",
                lastLevel!.Concurrency, lastLevel.Throttled, lastLevel.Planned)
            : "";
        var conc = lastHealthy is null ? 0 : Math.Max(0, lastHealthy.Concurrency);
        var safeConc = conc * 0.7;
        var avgIn = lastHealthy is { Success: > 0 } ? lastHealthy.InputTokens / (double)lastHealthy.Success : 0;
        var avgOut = lastHealthy is { Success: > 0 } ? lastHealthy.OutputTokens / (double)lastHealthy.Success : 0;
        var ttft = lastHealthy?.TtftP50 is double t && t > 0 ? t / 1000.0 : 0;
        var dur = lastHealthy?.DurationP50 is double d && d > 0 ? d / 1000.0 : 0;
        double? prefill = safeConc > 0 && avgIn > 0 && ttft > 0 ? safeConc * avgIn / ttft : null;
        double? decode = safeConc > 0 && avgOut > 0 && dur > ttft ? safeConc * avgOut / (dur - ttft) : null;
        return new AssessmentBucket(
            key, name, profile.InputTokens, profile.MaxTokens,
            ordered, lastHealthy, firstFailure, sustained, stopReason,
            safeConc,
            (lastHealthy?.SuccessRpm ?? 0) * 0.7,
            lastHealthy?.Tpm is double tpm ? tpm * 0.7 : null,
            prefill, decode)
        {
            LowConfidence = lowConfidence,
            ConfidenceNote = confidenceNote,
        };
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
