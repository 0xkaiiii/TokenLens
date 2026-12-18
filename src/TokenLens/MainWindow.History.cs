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
            ? Loc.T("每次测试完成后会自动保存", "Saved automatically after each test completes")
            : Loc.F("共 {0} 条历史任务 · 保存在 {1}", "{0} history entries · saved in {1}", entries.Count, HistoryService.Root);
        UpdateHistoryActions();
    }

    private void RefreshHistoryLanguage()
    {
        LoadHistory();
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
            MessageBox.Show(this,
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
            MessageBox.Show(this, ex.Message, Loc.T("打开失败", "Open Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void HistoryExportHtml_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        var source = Path.Combine(entry.Directory, "report.html");
        if (!File.Exists(source))
        {
            MessageBox.Show(this,
                Loc.T("这条历史任务没有保存 HTML 报告。", "This history entry has no saved HTML report."),
                Loc.T("无法导出", "Cannot Export"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("导出历史报告", "Export History Report"),
            Filter = Loc.T("HTML 文件|*.html|所有文件|*.*", "HTML Files|*.html|All Files|*.*"),
            FileName = DefaultHistoryName(entry) + ".html",
            AddExtension = true,
            DefaultExt = ".html",
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.Copy(source, dialog.FileName, overwrite: true);
            HistoryStatusText.Text = Loc.F("HTML 已导出：{0}", "HTML exported: {0}", dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("导出失败", "Export Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void HistoryExportRaw_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        var source = Path.Combine(entry.Directory, "raw.json");
        if (!File.Exists(source))
        {
            MessageBox.Show(this,
                Loc.T("这条历史任务没有保存原始数据。", "This history entry has no saved raw data."),
                Loc.T("无法导出", "Cannot Export"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("导出原始数据", "Export Raw Data"),
            Filter = Loc.T("JSON 文件|*.json|所有文件|*.*", "JSON Files|*.json|All Files|*.*"),
            FileName = DefaultHistoryName(entry) + ".json",
            AddExtension = true,
            DefaultExt = ".json",
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.Copy(source, dialog.FileName, overwrite: true);
            HistoryStatusText.Text = Loc.F("原始数据已导出：{0}", "Raw data exported: {0}", dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("导出失败", "Export Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void HistoryExportPdf_Click(object sender, RoutedEventArgs e)
    {
        var entry = SelectedHistory;
        if (entry is null) return;
        var html = HistoryService.ReadHtml(entry.Id);
        if (string.IsNullOrWhiteSpace(html))
        {
            MessageBox.Show(this,
                Loc.T("这条历史任务没有保存 HTML 报告。", "This history entry has no saved HTML report."),
                Loc.T("无法导出", "Cannot Export"),
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        HistoryExportPdfButton.IsEnabled = false;
        HistoryStatusText.Text = Loc.T("正在导出 PDF…", "Exporting PDF…");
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
        var confirm = Loc.F(
            "确定删除这条历史任务？\n\n{0} · {1}\n{2:yyyy-MM-dd HH:mm:ss}\n\n原始数据和报告会一起删除。",
            "Delete this history entry?\n\n{0} · {1}\n{2:yyyy-MM-dd HH:mm:ss}\n\nThe raw data and report will also be deleted.",
            entry.Module, entry.Model, entry.CreatedAt);
        if (MessageBox.Show(this, confirm,
                Loc.T("删除历史任务", "Delete History Entry"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        if (HistoryService.Delete(entry.Id))
        {
            LoadHistory();
            HistoryStatusText.Text = Loc.T("已删除历史任务", "History entry deleted");
        }
        else
        {
            MessageBox.Show(this,
                Loc.T("删除失败，文件可能被占用。", "Delete failed. The file may be in use."),
                Loc.T("删除失败", "Delete Failed"),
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
