using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MultimodalTool.Core;

namespace MultimodalTool;

/// <summary>服务能力评估运行进度：阶段胶囊、输入档标记、平滑进度条、流光与冷却倒计时。</summary>
public partial class MainWindow
{
    private int _assessmentPhase;
    private double _assessmentProgressTarget;
    private double _assessmentProgressShown;
    private readonly List<(Border Chip, TextBlock Text, string Key)> _assessmentTierChips = new();
    private Border? _pulsingPhaseChip;
    private DateTime _assessmentCooldownUntil = DateTime.MinValue;
    private double _assessmentCooldownTotal;
    private bool _assessmentCooldownThrottled;
    private DateTime _lastAssessmentTimingTextUpdate = DateTime.MinValue;
    private bool _assessmentShimmerRunning;

    private static readonly string[] AssessmentTierOrder = { "1k", "8k", "16k", "32k", "128k" };

    private void ResetAssessmentProgressVisual(AssessmentCheckpoint? resume)
    {
        if (AssessmentProgressBar is null || AssessmentTierPanel is null) return;
        StopAssessmentShimmer();
        HideAssessmentCooldown();
        _assessmentProgressShown = 0;
        _assessmentProgressTarget = 0;
        _assessmentPhase = 0;
        AssessmentTierPanel.Children.Clear();
        _assessmentTierChips.Clear();

        var keys = resume is not null
            ? resume.Buckets.Select(b => b.Key).ToList()
            : new List<string>();
        if (keys.Count == 0)
        {
            if (AssessmentBucket1kCheck?.IsChecked == true) keys.Add("1k");
            if (AssessmentBucket8kCheck?.IsChecked == true) keys.Add("8k");
            if (AssessmentBucket16kCheck?.IsChecked == true) keys.Add("16k");
            if (AssessmentBucket32kCheck?.IsChecked == true) keys.Add("32k");
            if (AssessmentBucket128kCheck?.IsChecked == true) keys.Add("128k");
        }
        foreach (var key in keys)
        {
            var chip = new Border { Style = (Style)FindResource("StepChip"), Margin = new Thickness(0, 0, 5, 4) };
            var text = new TextBlock { Style = (Style)FindResource("StepChipText"), Text = TierShort(key) };
            chip.Child = text;
            ApplyStepChip(chip, text, "idle", TierShort(key));
            AssessmentTierPanel.Children.Add(chip);
            _assessmentTierChips.Add((chip, text, key));
        }
        AssessmentTierPanel.Visibility = _assessmentTierChips.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var initial = 0.0;
        if (resume is not null)
        {
            var ramp = ConcurrencyService.BuildRamp(1, Math.Clamp(resume.MaxConcurrency, 2, 1024),
                Math.Clamp(resume.RampFactor, 1.01, 4));
            var rampTotal = Math.Max(1, ramp.Sum());
            var doneWeight = 0.0;
            for (var i = 0; i < resume.Buckets.Count; i++)
            {
                var b = resume.Buckets[i];
                if (b.Completed) doneWeight += 1;
                else
                    doneWeight += Math.Min(0.99, Math.Min(rampTotal, b.Levels.Sum(l => l.Planned)) / (double)rampTotal);
                var state = b.Completed ? "done" : "idle";
                if (i < _assessmentTierChips.Count) MarkTierChip(i, state, null);
            }
            var fraction = resume.Buckets.Count > 0 ? doneWeight / resume.Buckets.Count : 0;
            initial = 20 + 60 * Math.Min(1, fraction);
            if (fraction >= 0.999)
            {
                initial = 80;
                if (resume.IncludeQuota)
                {
                    var dims = Math.Max(1, Enum.GetValues<QuotaDimension>()
                        .Count(d => d != QuotaDimension.None && d != QuotaDimension.All));
                    var doneDim = resume.Quota?.CompletedDimensions.Count ?? 0;
                    initial = 80 + 18 * Math.Min(1, doneDim / (double)dims);
                }
            }
        }
        _assessmentProgressShown = initial;
        _assessmentProgressTarget = initial;
        AssessmentProgressBar.BeginAnimation(ProgressBar.ValueProperty, null);
        AssessmentProgressBar.Minimum = 0;
        AssessmentProgressBar.Maximum = 100;
        AssessmentProgressBar.Value = initial;
        SetAssessmentPhase(1);
        StartAssessmentShimmer();
    }

    private static string TierShort(string key) => key.ToLowerInvariant() switch
    {
        "1k" => "1K", "8k" => "8K", "16k" => "16K", "32k" => "32K", "128k" => "128K", _ => key,
    };

    private void ApplyStepChip(Border chip, TextBlock text, string state, string label)
    {
        if (chip is null || text is null) return;
        text.Text = label;
        switch (state)
        {
            case "active":
                chip.SetResourceReference(Border.BackgroundProperty, "AccentSoftBrush");
                chip.SetResourceReference(Border.BorderBrushProperty, "AccentLineBrush");
                text.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
                text.FontWeight = FontWeights.SemiBold;
                break;
            case "done":
                chip.SetResourceReference(Border.BackgroundProperty, "OkSoftBrush");
                chip.SetResourceReference(Border.BorderBrushProperty, "OkBrush");
                text.SetResourceReference(TextBlock.ForegroundProperty, "OkBrush");
                text.FontWeight = FontWeights.SemiBold;
                break;
            default:
                chip.SetResourceReference(Border.BackgroundProperty, "ControlFillBrush");
                chip.SetResourceReference(Border.BorderBrushProperty, "StrokeBrush");
                text.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
                text.FontWeight = FontWeights.Normal;
                break;
        }
    }

    private void MarkTierChip(int index, string state, string? label)
    {
        if (index < 0 || index >= _assessmentTierChips.Count) return;
        var (chip, text, key) = _assessmentTierChips[index];
        ApplyStepChip(chip, text, state, label ?? TierShort(key));
    }

    private void MarkAssessmentTierCompleted(int index)
    {
        if (index < 0 || index >= _assessmentTierChips.Count) return;
        MarkTierChip(index, "done", "✓ " + TierShort(_assessmentTierChips[index].Key));
        UpdateAssessmentProgress(20 + 60 * Math.Min(1, (index + 1) / (double)Math.Max(1, _assessmentTierChips.Count)), true);
    }

    private void SetAssessmentPhase(int phase)
    {
        if (_assessmentPhase == phase && phase != 5) return;
        _assessmentPhase = phase;
        if (AssessmentPhasePrepareChip is null) return;
        StopPhasePulse();
        var names = new[]
        {
            Loc.T("准备与探测", "Prepare & probe"),
            Loc.T("输入档爬坡", "Input tiers"),
            Loc.T("配额探测", "Quota probe"),
            Loc.T("生成报告", "Report"),
        };
        var chips = new[] { AssessmentPhasePrepareChip, AssessmentPhaseRampChip, AssessmentPhaseQuotaChip, AssessmentPhaseReportChip };
        var texts = new[] { AssessmentPhasePrepareText, AssessmentPhaseRampText, AssessmentPhaseQuotaText, AssessmentPhaseReportText };
        for (var i = 0; i < 4; i++)
        {
            var idx = i + 1;
            if (phase > idx) ApplyStepChip(chips[i], texts[i], "done", "✓ " + names[i]);
            else if (phase == idx)
            {
                ApplyStepChip(chips[i], texts[i], "active", "● " + names[i]);
                StartPhasePulse(chips[i]);
            }
            else ApplyStepChip(chips[i], texts[i], "idle", names[i]);
        }
    }

    private void StartPhasePulse(Border chip)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        _pulsingPhaseChip = chip;
        var anim = new DoubleAnimation(1.0, 0.62, TimeSpan.FromMilliseconds(850))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
        };
        chip.BeginAnimation(UIElement.OpacityProperty, anim);
    }

    private void StopPhasePulse()
    {
        if (_pulsingPhaseChip is null) return;
        _pulsingPhaseChip.BeginAnimation(UIElement.OpacityProperty, null);
        _pulsingPhaseChip.Opacity = 1;
        _pulsingPhaseChip = null;
    }

    private void UpdateAssessmentRampStatus(int bucketIndex, int[] ramp, int done, int total, int selectedCount)
    {
        if (AssessmentProgressBar is null) return;
        SetAssessmentPhase(2);
        var current = 0;
        if (ramp.Length > 0)
        {
            var cumulative = 0;
            current = ramp.Length - 1;
            for (var i = 0; i < ramp.Length; i++)
            {
                var plan = ramp[i];
                if (done < cumulative + plan)
                {
                    current = i;
                    break;
                }
                cumulative += plan;
            }
        }
        var concurrency = ramp.Length > 0 ? ramp[Math.Clamp(current, 0, ramp.Length - 1)] : 0;
        for (var i = 0; i < _assessmentTierChips.Count; i++)
        {
            if (i < bucketIndex) MarkTierChip(i, "done", "✓ " + TierShort(_assessmentTierChips[i].Key));
            else if (i == bucketIndex) MarkTierChip(i, "active", "● " + TierShort(_assessmentTierChips[i].Key));
            else MarkTierChip(i, "idle", null);
        }
        var tierKey = bucketIndex >= 0 && bucketIndex < _assessmentTierChips.Count
            ? _assessmentTierChips[bucketIndex].Key : "";
        var tierName = AssessmentBucketName(tierKey);
        var shownDone = total > 0 ? Math.Min(done, total) : done;
        SetAssessmentStatus(() => Loc.F("② {0} · 并发 {1} 路（第 {2}/{3} 档）· 已完成 {4}/{5} 请求",
            "② {0} · {1} streams (level {2}/{3}) · {4}/{5} requests done",
            tierName, concurrency, current + 1, Math.Max(1, ramp.Length), shownDone, Math.Max(1, total)));
    }

    private void UpdateAssessmentQuotaStatus(QuotaProgress p)
    {
        if (AssessmentPhaseQuotaText is null) return;
        SetAssessmentPhase(3);
        AssessmentPhaseQuotaText.Text = Loc.F("● 配额探测 {0}/{1}", "● Quota probe {0}/{1}",
            p.DimensionIndex, p.DimensionCount);
        SetAssessmentStatus(() => Loc.F("③ 配额探测：{0}（{1}/{2}）",
            "③ Quota probing: {0} ({1}/{2})", p.Phase, p.DimensionIndex, p.DimensionCount));
    }

    private void UpdateAssessmentProgress(double percent, bool animate)
    {
        if (AssessmentProgressBar is null) return;
        percent = Math.Clamp(percent, 0, 100);
        if (percent < 100 && Math.Abs(percent - _assessmentProgressTarget) < 0.05) return;
        _assessmentProgressTarget = percent;
        if (!animate || !SystemParameters.ClientAreaAnimation)
        {
            AssessmentProgressBar.BeginAnimation(ProgressBar.ValueProperty, null);
            AssessmentProgressBar.Value = percent;
            _assessmentProgressShown = percent;
            return;
        }
        var from = _assessmentProgressShown;
        _assessmentProgressShown = percent;
        AssessmentProgressBar.BeginAnimation(ProgressBar.ValueProperty, null);
        AssessmentProgressBar.Value = from;
        var anim = new DoubleAnimation(from, percent, TimeSpan.FromMilliseconds(280))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        AssessmentProgressBar.BeginAnimation(ProgressBar.ValueProperty, anim);
    }

    private void CompleteAssessmentProgressVisual()
    {
        UpdateAssessmentProgress(100, true);
        StopAssessmentShimmer();
        HideAssessmentCooldown();
        for (var i = 0; i < _assessmentTierChips.Count; i++)
            MarkTierChip(i, "done", "✓ " + TierShort(_assessmentTierChips[i].Key));
        SetAssessmentPhase(5);
    }

    private void StopAssessmentAnimations()
    {
        StopAssessmentShimmer();
        HideAssessmentCooldown();
        StopPhasePulse();
        if (AssessmentProgressBar is not null)
        {
            AssessmentProgressBar.BeginAnimation(ProgressBar.ValueProperty, null);
            AssessmentProgressBar.Value = _assessmentProgressShown;
        }
    }

    private void StartAssessmentShimmer()
    {
        if (AssessmentShimmer is null || AssessmentShimmerTransform is null
            || AssessmentProgressBar is null || !SystemParameters.ClientAreaAnimation)
            return;
        if (_assessmentShimmerRunning) StopAssessmentShimmer();
        AssessmentShimmer.Visibility = Visibility.Visible;
        var width = Math.Max(320, AssessmentProgressBar.ActualWidth > 0 ? AssessmentProgressBar.ActualWidth : 420);
        var anim = new DoubleAnimation(-100, width + 20, TimeSpan.FromSeconds(1.25))
        {
            RepeatBehavior = RepeatBehavior.Forever,
        };
        AssessmentShimmerTransform.BeginAnimation(TranslateTransform.XProperty, anim);
        _assessmentShimmerRunning = true;
    }

    private void StopAssessmentShimmer()
    {
        if (AssessmentShimmer is null) return;
        AssessmentShimmerTransform?.BeginAnimation(TranslateTransform.XProperty, null);
        AssessmentShimmer.Visibility = Visibility.Collapsed;
        _assessmentShimmerRunning = false;
    }

    private void ShowAssessmentCooldown(double totalSeconds, double remainingSeconds, bool throttled)
    {
        if (AssessmentCooldownPill is null || AssessmentCooldownBar is null || AssessmentCooldownLabel is null) return;
        _assessmentCooldownTotal = Math.Max(0.1, totalSeconds);
        _assessmentCooldownUntil = DateTime.Now.AddSeconds(Math.Max(0, remainingSeconds));
        _assessmentCooldownThrottled = throttled;
        AssessmentCooldownPill.Visibility = Visibility.Visible;
        AssessmentCooldownBar.SetResourceReference(ProgressBar.ForegroundProperty, throttled ? "WarnBrush" : "AccentBrush");
        UpdateAssessmentCooldownVisual();
    }

    private void UpdateAssessmentCooldownVisual()
    {
        if (AssessmentCooldownPill is null || AssessmentCooldownBar is null
            || AssessmentCooldownLabel is null || AssessmentCooldownPill.Visibility != Visibility.Visible)
            return;
        var remaining = Math.Max(0, (_assessmentCooldownUntil - DateTime.Now).TotalSeconds);
        if (remaining <= 0.02 && _assessmentCooldownUntil != DateTime.MinValue)
        {
            HideAssessmentCooldown();
            return;
        }
        AssessmentCooldownBar.Value = _assessmentCooldownTotal > 0
            ? Math.Clamp(remaining / _assessmentCooldownTotal, 0, 1) : 0;
        AssessmentCooldownLabel.Text = _assessmentCooldownThrottled
            ? Loc.F("限流后冷却 {0:0.0}s", "Cooling after throttle {0:0.0}s", remaining)
            : Loc.F("档位间冷却 {0:0.0}s", "Inter-tier cooldown {0:0.0}s", remaining);
    }

    private void HideAssessmentCooldown()
    {
        if (AssessmentCooldownPill is not null) AssessmentCooldownPill.Visibility = Visibility.Collapsed;
        _assessmentCooldownUntil = DateTime.MinValue;
    }

    private async Task AssessmentCooldownAsync(int seconds, bool throttled, CancellationToken ct)
    {
        if (seconds <= 0) return;
        ShowAssessmentCooldown(seconds, seconds, throttled);
        SetAssessmentStatus(() => throttled
            ? Loc.T("上一档出现限流，等待窗口冷却后进入下一档…",
                "Throttling seen in the previous tier; cooling down before the next tier…")
            : Loc.T("档位间冷却，准备进入下一档…", "Inter-tier cooldown before the next tier…"));
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds), ct);
        }
        finally
        {
            HideAssessmentCooldown();
        }
    }
}