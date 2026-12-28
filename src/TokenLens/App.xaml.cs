using System.Windows;
using System.Windows.Threading;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class App : Application
{
    private bool _errorDialogShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        // 全局异常兜底：任何漏网的异常先落日志，界面线程的异常尽量保持程序可继续使用。
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var config = ConfigStore.Load();
        Loc.Apply(config.Language);
        // 自检/自动化可用 --lang=zh|en 临时覆盖语言（不写入配置）
        var langArg = e.Args.FirstOrDefault(a => a.StartsWith("--lang=", StringComparison.Ordinal));
        if (langArg is not null) Loc.Apply(langArg["--lang=".Length..], persist: false);
        // 在创建主窗口之前套用主题，避免深色底闪白
        ThemeManager.Apply(config.Theme);
        ThemeManager.StartWatching();
        base.OnStartup(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("UI", "未处理的界面线程异常", e.Exception);
        e.Handled = true;
        if (_errorDialogShown) return;
        _errorDialogShown = true;
        try
        {
            MessageBox.Show(
                Loc.T("程序遇到一个意外错误，已记录到日志，可以继续使用。\n\n",
                    "An unexpected error occurred and was written to the log. You can keep using the app.\n\n")
                + e.Exception.Message
                + "\n\n" + Loc.F("日志：{0}", "Log: {0}", AppLog.LogPath),
                Loc.T("Token Lens 发生错误", "Token Lens Error"),
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch
        {
            // 弹窗失败时不再抛出，避免异常循环
        }
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = e.ExceptionObject as Exception
                 ?? new Exception(e.ExceptionObject?.ToString() ?? "unknown");
        AppLog.Error("Domain", "未处理的后台线程异常", ex);
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        AppLog.Error("Task", "未被观察的后台任务异常", e.Exception);
    }
}
