using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using MultimodalTool.Core;

namespace MultimodalTool;

/// <summary>
/// 结果页空状态下的「最近运行」入口：直接读本机已有的历史记录，展示最近 1 条带 HTML 报告的记录（高度适配空状态卡片）。
/// 没有历史记录时整块隐藏，退回原来的纯空状态；不新增任何功能或存储。
/// </summary>
public partial class EmptyRecentPanel : UserControl
{
    public EmptyRecentPanel()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Loc.Changed -= OnLocChanged;
            Loc.Changed += OnLocChanged;
            Reload();
        };
        Unloaded += (_, _) => Loc.Changed -= OnLocChanged;
    }

    private void OnLocChanged(object? sender, EventArgs e) => Reload();

    /// <summary>重新读取最近历史并刷新列表；在测试完成保存历史后由主窗口统一调用。</summary>
    public void Reload()
    {
        if (ItemsHost is null || HeaderText is null || AllHistoryButton is null) return;

        IReadOnlyList<HistoryEntry> items;
        try
        {
            items = HistoryService.List().Where(e => e.HasHtml).Take(1).ToList();
        }
        catch
        {
            items = Array.Empty<HistoryEntry>();
        }

        if (items.Count == 0)
        {
            Visibility = Visibility.Collapsed;
            return;
        }

        Visibility = Visibility.Visible;
        HeaderText.Text = Loc.T("最近运行", "Recent runs");
        AllHistoryButton.Content = Loc.T("全部历史 →", "All history →");
        AllHistoryButton.ToolTip = Loc.T("打开历史任务页查看全部报告", "Open the History page for all reports");

        ItemsHost.Children.Clear();
        foreach (var entry in items)
            ItemsHost.Children.Add(BuildRow(entry));
    }

    private Border BuildRow(HistoryEntry entry)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var line1 = entry.Model.Length > 0 ? $"{entry.Module} · {entry.Model}" : $"{entry.Module} · {entry.Title}";
        var title = new TextBlock
        {
            Text = line1,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

        var sub = new TextBlock
        {
            Text = $"{entry.CreatedAt:MM-dd HH:mm} · {entry.Summary}",
            FontSize = 11,
            Margin = new Thickness(0, 2, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 360,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiaryBrush");
        texts.Children.Add(title);
        texts.Children.Add(sub);
        Grid.SetColumn(texts, 0);
        row.Children.Add(texts);

        var openButton = new Button
        {
            Content = Loc.T("打开报告", "Open Report"),
            Tag = entry,
            Height = 28,
            MinWidth = 78,
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsEnabled = File.Exists(Path.Combine(entry.Directory, "report.html")),
        };
        openButton.Click += OpenReport_Click;
        Grid.SetColumn(openButton, 1);
        row.Children.Add(openButton);

        return new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(0, 6, 0, 6),
            Child = row,
        }.WithTopBorderBrush();
    }

    private void OpenReport_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not HistoryEntry entry) return;
        var path = Path.Combine(entry.Directory, "report.html");
        if (!File.Exists(path))
        {
            MessageBox.Show(Window.GetWindow(this),
                Loc.T("这条历史任务没有保存 HTML 报告。", "This history entry has no saved HTML report."),
                Loc.T("无法打开", "Cannot Open"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Error("History", "从空状态打开历史报告失败", ex);
            MessageBox.Show(Window.GetWindow(this), ex.Message,
                Loc.T("打开失败", "Open Failed"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AllHistory_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow window)
            window.ShowHistoryTab();
    }
}

internal static class EmptyRecentBorderExtensions
{
    /// <summary>给行分隔线绑定主题边框画刷（避免写死颜色）。</summary>
    public static Border WithTopBorderBrush(this Border border)
    {
        border.SetResourceReference(Border.BorderBrushProperty, "StrokeBrush");
        return border;
    }
}
