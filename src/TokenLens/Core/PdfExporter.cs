using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;

namespace MultimodalTool.Core;

/// <summary>
/// 用本机 Edge / Chrome 的 headless 打印把 HTML 报告导出为 A4 PDF。
/// 不引入 WebView2 或 PDF 库，排版仍由报告自身的 @media print 控制。
/// </summary>
internal static class PdfExporter
{
    public static async Task ExportAsync(Window owner, string html, string defaultName, Action<string> status)
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc.T("导出 PDF 报告", "Export PDF Report"),
            Filter = Loc.T("PDF 文件|*.pdf|所有文件|*.*", "PDF Files|*.pdf|All Files|*.*"),
            FileName = Path.ChangeExtension(defaultName, ".pdf"),
            DefaultExt = ".pdf",
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dialog.ShowDialog(owner) != true) return;

        var pdfPath = dialog.FileName;
        var tempHtml = Path.Combine(Path.GetTempPath(), $"tokenlens-report-{Guid.NewGuid():N}.html");
        var profileDir = Path.Combine(Path.GetTempPath(), $"tokenlens-pdf-{Guid.NewGuid():N}");
        var browser = FindBrowser();
        if (browser is null)
        {
            MessageBox.Show(owner,
                Loc.T("未找到 Microsoft Edge 或 Chrome，无法导出 PDF。\n请安装 Edge 后重试，或使用「导出 HTML」后在浏览器中打印。",
                    "Microsoft Edge or Chrome was not found, so the PDF cannot be exported.\nInstall Edge and retry, or use \"Export HTML\" and print from a browser."),
                Loc.T("无法导出 PDF", "Unable to Export PDF"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            // 打印时折叠区必须展开，否则 headless 浏览器不会渲染内部表格。
            var printable = Regex.Replace(html,
                "<details(?![^>]*\\bopen\\b)([^>]*)>",
                "<details open$1>", RegexOptions.IgnoreCase);
            await File.WriteAllTextAsync(tempHtml, printable, new UTF8Encoding(false));
            Directory.CreateDirectory(profileDir);
            // 覆盖保存时先删掉旧文件，后续只认本次新生成的有效 PDF。
            if (File.Exists(pdfPath)) File.Delete(pdfPath);

            var psi = new ProcessStartInfo(browser)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };
            psi.ArgumentList.Add("--headless=new");
            psi.ArgumentList.Add("--disable-gpu");
            psi.ArgumentList.Add("--no-first-run");
            psi.ArgumentList.Add("--no-default-browser-check");
            psi.ArgumentList.Add("--no-pdf-header-footer");
            psi.ArgumentList.Add("--run-all-compositor-stages-before-draw");
            psi.ArgumentList.Add("--virtual-time-budget=3000");
            psi.ArgumentList.Add($"--user-data-dir={profileDir}");
            psi.ArgumentList.Add($"--print-to-pdf={pdfPath}");
            psi.ArgumentList.Add(new Uri(tempHtml).AbsoluteUri);

            using var process = Process.Start(psi);
            if (process is null) throw new InvalidOperationException(
                Loc.T("无法启动 Edge 打印进程。", "Unable to start the Edge printing process."));
            var stderrTask = process.StandardError.ReadToEndAsync();
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            try
            {
                await process.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException(
                    Loc.T("PDF 生成超时（90 秒），请重试。", "PDF generation timed out (90 seconds); please retry."));
            }

            var err = await stderrTask;
            var stdout = await stdoutTask;
            // Edge 的启动器进程可能先以退出码 0 返回，PDF 由后台子进程稍后写完；
            // 因此不把退出码当唯一依据，而在超时窗口内等待文件落地并稳定下来。
            if (!await WaitForPdfAsync(pdfPath, TimeSpan.FromSeconds(20)))
            {
                var detail = string.IsNullOrWhiteSpace(err)
                    ? (string.IsNullOrWhiteSpace(stdout)
                        ? Loc.F("退出码 {0}", "Exit code {0}", process.ExitCode)
                        : stdout.Trim())
                    : err.Trim();
                if (process.ExitCode != 0 && !detail.Contains(process.ExitCode.ToString(), StringComparison.Ordinal))
                    detail = Loc.F("退出码 {0}：{1}", "Exit code {0}: {1}", process.ExitCode, detail);
                throw new InvalidOperationException(
                    Loc.F("Edge 未能生成 PDF：{0}", "Edge failed to generate the PDF: {0}", detail));
            }

            status(Loc.F("PDF 已保存：{0}", "PDF saved: {0}", pdfPath));
        }
        catch (Exception ex)
        {
            status(Loc.T("PDF 导出失败", "PDF export failed"));
            MessageBox.Show(owner, ex.Message, Loc.T("导出 PDF 失败", "PDF Export Failed"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            try { File.Delete(tempHtml); } catch { }
            try { Directory.Delete(profileDir, recursive: true); } catch { }
        }
    }

    /// <summary>等待 PDF 文件生成完毕：文件存在、非空、以 %PDF 开头且大小连续两次采样一致。</summary>
    private static async Task<bool> WaitForPdfAsync(string path, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        long lastLength = -1;
        var stableCount = 0;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (File.Exists(path))
                {
                    var length = new FileInfo(path).Length;
                    if (length > 0 && length == lastLength) stableCount++;
                    else
                    {
                        lastLength = length;
                        stableCount = 0;
                    }
                    if (length >= 5 && stableCount >= 2)
                    {
                        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        var head = new byte[5];
                        if (fs.Read(head, 0, 5) == 5
                            && head[0] == (byte)'%' && head[1] == (byte)'P'
                            && head[2] == (byte)'D' && head[3] == (byte)'F')
                            return true;
                    }
                }
            }
            catch (IOException)
            {
                // 文件仍被浏览器写入，稍后重试。
            }
            await Task.Delay(250);
        }
        return false;
    }

    private static string? FindBrowser()
    {
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidates = new[]
        {
            Path.Combine(pf86, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(local, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(pf86, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(pf, "Google", "Chrome", "Application", "chrome.exe"),
            Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe"),
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
