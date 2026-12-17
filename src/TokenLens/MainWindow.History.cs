using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class MainWindow
{
    private HistoryEntry? SelectedHistory => HistoryGrid?.SelectedItem as HistoryEntry;

    private void LoadHistory()
    {
        if (HistoryGrid is null || HistoryEmptyState is null || HistoryStatusText is null)
            return;
        var entries = HistoryService.List();
        HistoryGrid.ItemsSource = entries;
        HistoryGrid.SelectedIndex = entries.Count > 0 ? 0 : -1;
        HistoryEmptyState.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryStatusText.Text = entries.Count == 0
            ? "每次测试完成后会自动保存"
            : $"共 {entries.Count} 条历史任务 · 保存在 {HistoryService.Root}";
        UpdateHistoryActions();
    }

    private void UpdateHistoryActions()
    {
        var entry = SelectedHistory;
        var has = entry is not null;
        HistoryOpenButton.IsEnabled = has && entry!.HasHtml;
        HistoryExportHtmlButton.IsEnabled = has && entry!.HasHtml;
        HistoryExportPdfButton.IsEnabled = has && entry!.HasHtml;
        HistoryExportRawButton.IsEnabled = has && entry!.HasRaw;
        HistoryDeleteButton.IsEnabled = has;
    }

    private void HistorySelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateHistoryActions();

    private void HistoryRefresh_Click(object sender, RoutedEventArgs e)
        => LoadHistory();

    private void HistoryOpenFolder_Click(object sender, RoutedEventArgs e)
        => HistoryService.OpenRoot();

    private void HistoryGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        => HistoryOpen_Click(sender, e);

    private void HistoryOpen_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        var path = Path.Combine(entry.Directory, "report.html");
        if (!File.Exists(path))
        {
            MessageBox.Show(this, "这条历史任务没有保存 HTML 报告。", "无法打开",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "打开失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void HistoryExportHtml_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        var source = Path.Combine(entry.Directory, "report.html");
        if (!File.Exists(source))
        {
            MessageBox.Show(this, "这条历史任务没有保存 HTML 报告。", "无法导出",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = "导出历史报告",
            Filter = "HTML 文件|*.html|所有文件|*.*",
            FileName = DefaultHistoryName(entry) + ".html",
            AddExtension = true,
            DefaultExt = ".html",
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.Copy(source, dialog.FileName, overwrite: true);
            HistoryStatusText.Text = $"HTML 已导出：{dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void HistoryExportRaw_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        var source = Path.Combine(entry.Directory, "raw.json");
        if (!File.Exists(source))
        {
            MessageBox.Show(this, "这条历史任务没有保存原始数据。", "无法导出",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = "导出原始数据",
            Filter = "JSON 文件|*.json|所有文件|*.*",
            FileName = DefaultHistoryName(entry) + ".json",
            AddExtension = true,
            DefaultExt = ".json",
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.Copy(source, dialog.FileName, overwrite: true);
            HistoryStatusText.Text = $"原始数据已导出：{dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void HistoryExportPdf_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        var html = HistoryService.ReadHtml(entry.Id);
        if (string.IsNullOrWhiteSpace(html))
        {
            MessageBox.Show(this, "这条历史任务没有保存 HTML 报告。", "无法导出",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        HistoryExportPdfButton.IsEnabled = false;
        HistoryStatusText.Text = "正在导出 PDF…";
        try
        {
            await PdfExporter.ExportAsync(this, html, DefaultHistoryName(entry) + ".pdf",
                msg => HistoryStatusText.Text = msg);
        }
        finally
        {
            HistoryExportPdfButton.IsEnabled = SelectedHistory?.HasHtml == true;
        }
    }

    private void HistoryDelete_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        if (MessageBox.Show(this,
                $"确定删除这条历史任务？\n\n{entry.Module} · {entry.Model}\n{entry.CreatedAt:yyyy-MM-dd HH:mm:ss}\n\n原始数据和报告会一起删除。",
                "删除历史任务", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        if (HistoryService.Delete(entry.Id))
        {
            LoadHistory();
            HistoryStatusText.Text = "已删除历史任务";
        }
        else
        {
            MessageBox.Show(this, "删除失败，文件可能被占用。", "删除失败",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string DefaultHistoryName(HistoryEntry entry)
    {
        var raw = $"{entry.Module}_{entry.Model}_{entry.CreatedAt:yyyyMMdd_HHmmss}";
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(raw.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return safe.Length > 80 ? safe[..80] : safe;
    }
}
