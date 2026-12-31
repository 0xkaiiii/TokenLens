using System.Globalization;
using System.Windows;
using MultimodalTool.Core;

namespace MultimodalTool;

/// <summary>服务能力评估断点续测：卡片展示、参数恢复与丢弃。</summary>
public partial class MainWindow
{
    private AssessmentCheckpoint? _pendingResume;
    private AssessmentCheckpoint? _activeCheckpoint;

    private void RefreshAssessmentCheckpointCard()
    {
        if (AssessmentCheckpointCard is null || AssessmentCheckpointText is null
            || AssessmentResumeButton is null || AssessmentDiscardCheckpointButton is null)
            return;
        if (_assessmentCts is not null)
        {
            AssessmentCheckpointCard.Visibility = Visibility.Collapsed;
            return;
        }
        var cp = AssessmentCheckpointStore.Load();
        if (cp is null || cp.Status == "completed")
        {
            AssessmentCheckpointCard.Visibility = Visibility.Collapsed;
            AssessmentCheckpointText.Text = "";
            return;
        }
        AssessmentCheckpointCard.Visibility = Visibility.Visible;
        AssessmentCheckpointText.Text = FormatAssessmentCheckpointSummary(cp);
        AssessmentResumeButton.IsEnabled = true;
        AssessmentDiscardCheckpointButton.IsEnabled = true;
    }

    private static string FormatAssessmentCheckpointSummary(AssessmentCheckpoint cp)
    {
        var status = cp.Status switch
        {
            "stopped" => Loc.T("已手动停止", "Stopped manually"),
            "failed" => Loc.F("异常中断（{0}）", "Interrupted by error ({0})", cp.ErrorMessage),
            _ => Loc.T("运行中断（程序退出或异常）", "Run interrupted (app exit or crash)"),
        };
        var totalBuckets = Math.Max(1, cp.Buckets.Count);
        var doneBuckets = cp.Buckets.Count(b => b.Completed);
        var bucketText = Loc.F("输入档 {0}/{1} 已完成", "tiers {0}/{1} complete", doneBuckets, totalBuckets);
        var partial = cp.Buckets.FirstOrDefault(b => !b.Completed && b.Levels.Count > 0);
        if (partial is not null)
        {
            var ramp = ConcurrencyService.BuildRamp(1, Math.Clamp(cp.MaxConcurrency, 2, 1024),
                Math.Clamp(cp.RampFactor, 1.01, 4));
            bucketText += Loc.F("（{0} 已完成 {1}/{2} 个并发档）",
                " ({0}: {1}/{2} concurrency levels done)",
                string.IsNullOrWhiteSpace(partial.Name) ? partial.Key : partial.Name,
                Math.Min(partial.Levels.Count, ramp.Length), ramp.Length);
        }
        var dims = Enum.GetValues<QuotaDimension>()
            .Count(d => d != QuotaDimension.None && d != QuotaDimension.All);
        var quotaText = cp.IncludeQuota
            ? Loc.F(" · 配额 {0}/{1} 维度", " · quota {0}/{1} dimensions",
                cp.Quota?.CompletedDimensions.Count ?? 0, dims)
            : "";
        var resumeText = cp.ResumeCount > 0
            ? Loc.F(" · 已续测 {0} 次", " · resumed {0} time(s)", cp.ResumeCount)
            : "";
        var cache = cp.WarmCache ? Loc.T("热缓存", "Warm cache") : Loc.T("冷缓存", "Cold cache");
        return Loc.F("模型 {0} · {1} · {2} · 开始于 {3:yyyy-MM-dd HH:mm:ss} · {4}{5} · {6}{7}",
            "Model {0} · {1} · {2} · started {3:yyyy-MM-dd HH:mm:ss} · {4}{5} · {6}{7}",
            cp.Model, cp.BaseUrl, cache, cp.StartedAt, bucketText, quotaText, status, resumeText);
    }

    private void RestoreAssessmentControlsFromCheckpoint(AssessmentCheckpoint cp)
    {
        AssessmentModelBox.Text = cp.Model;
        var profile = BenchmarkService.Profiles.FirstOrDefault(p => p.Key == cp.ProfileKey);
        if (profile is not null) AssessmentProfileBox.SelectedItem = profile;
        AssessmentMaxConcurrencyBox.Text = Math.Clamp(cp.MaxConcurrency, 2, 1024).ToString();
        AssessmentRampFactorBox.Text = Math.Clamp(cp.RampFactor, 1.01, 4.0)
            .ToString("0.##", CultureInfo.InvariantCulture);
        AssessmentCacheModeBox.SelectedIndex = cp.WarmCache ? 1 : 0;
        AssessmentStopPolicyBox.SelectedIndex = cp.StopPolicy switch
        {
            "FirstError" => 1, "Off" => 2, _ => 0,
        };
        AssessmentTargetUsersBox.Text = cp.TargetUsers > 0 ? cp.TargetUsers.ToString() : "";
        AssessmentClaimedRpmBox.Text = cp.ClaimedRpm > 0
            ? cp.ClaimedRpm.ToString("0.###", CultureInfo.InvariantCulture) : "";
        AssessmentClaimedTpmBox.Text = cp.ClaimedTpm is > 0
            ? cp.ClaimedTpm.Value.ToString("0.###", CultureInfo.InvariantCulture) : "";
        AssessmentQuotaCheck.IsChecked = cp.IncludeQuota;
        var keys = cp.Buckets.Select(b => b.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        AssessmentBucket1kCheck.IsChecked = keys.Contains("1k");
        AssessmentBucket8kCheck.IsChecked = keys.Contains("8k");
        AssessmentBucket16kCheck.IsChecked = keys.Contains("16k");
        AssessmentBucket32kCheck.IsChecked = keys.Contains("32k");
        AssessmentBucket128kCheck.IsChecked = keys.Contains("128k");
    }

    private void AssessmentResumeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_assessmentCts is not null) return;
        var cp = AssessmentCheckpointStore.Load();
        if (cp is null)
        {
            RefreshAssessmentCheckpointCard();
            return;
        }
        _pendingResume = cp;
        RestoreAssessmentControlsFromCheckpoint(cp);
        AssessmentGenerate_Click(this, new RoutedEventArgs());
    }

    private void AssessmentDiscardCheckpointButton_Click(object sender, RoutedEventArgs e)
    {
        var cp = AssessmentCheckpointStore.Load();
        if (cp is null)
        {
            RefreshAssessmentCheckpointCard();
            return;
        }
        var confirm = Loc.F("确定丢弃未完成评估的断点？\n\n{0} · {1}\n{2}\n\n已完成但未生成报告的档位数据将无法恢复。",
            "Discard the unfinished assessment checkpoint?\n\n{0} · {1}\n{2}\n\nCompleted levels that have not produced a report will be lost.",
            cp.Model, cp.BaseUrl, FormatAssessmentCheckpointSummary(cp));
        if (MessageBox.Show(this, confirm, Loc.T("丢弃断点", "Discard Checkpoint"),
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        AssessmentCheckpointStore.Delete();
        RefreshAssessmentCheckpointCard();
        SetAssessmentStatus("断点已丢弃", "Checkpoint discarded");
        SetAssessmentHeadline(() => Loc.T("断点已丢弃，可重新开始评估。", "Checkpoint discarded; you can start a new assessment."));
    }
}