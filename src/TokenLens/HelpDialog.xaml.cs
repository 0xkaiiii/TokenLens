using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MultimodalTool.Core;

namespace MultimodalTool;

/// <summary>统一主题的帮助弹窗：按空行分段，以【...】开头的段落渲染为小节标题。</summary>
public sealed partial class HelpDialog : Window
{
    private const double HeadingTopSpacing = 14;
    private const double HeadingFontSize = 12.5;
    private const double BodyFontSize = 11.5;
    private const double BodyLineHeight = 19;
    private readonly string? _title;

    public HelpDialog(string title, string body, Window? owner = null)
    {
        InitializeComponent();
        if (owner is not null)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        _title = title;
        TitleText.Text = title ?? "";
        Title = string.IsNullOrWhiteSpace(title) ? Loc.T("指标说明", "Metric Guide") : title;
        Loc.Changed += OnLanguageChanged;
        BuildBody(body ?? "");
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_title))
            Title = Loc.T("指标说明", "Metric Guide");
    }

    protected override void OnClosed(EventArgs e)
    {
        Loc.Changed -= OnLanguageChanged;
        base.OnClosed(e);
    }

    private void BuildBody(string body)
    {
        var normalized = body.Replace("\r\n", "\n").Replace('\r', '\n');
        var paragraphs = normalized.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        var hasContent = false;

        foreach (var raw in paragraphs)
        {
            var paragraph = raw.Trim();
            if (paragraph.Length == 0) continue;

            if (paragraph.StartsWith("【", StringComparison.Ordinal))
            {
                var newline = paragraph.IndexOf('\n');
                var heading = newline >= 0 ? paragraph[..newline].Trim() : paragraph;
                var rest = newline >= 0 ? paragraph[(newline + 1)..].Trim() : "";
                AddHeading(heading, hasContent ? HeadingTopSpacing : 0);
                hasContent = true;
                if (rest.Length > 0) AddBody(rest);
            }
            else
            {
                AddBody(paragraph);
                hasContent = true;
            }
        }
    }

    private void AddHeading(string text, double topSpacing)
    {
        BodyPanel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = HeadingFontSize,
            FontWeight = FontWeights.SemiBold,
            Foreground = (System.Windows.Media.Brush)FindResource("TextBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, topSpacing, 0, 4),
        });
    }

    private void AddBody(string text)
    {
        BodyPanel.Children.Add(new TextBlock
        {
            Text = text,
            FontSize = BodyFontSize,
            Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            LineHeight = BodyLineHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Margin = new Thickness(0, 0, 0, 8),
        });
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
