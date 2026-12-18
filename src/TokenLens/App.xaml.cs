using System.Windows;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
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
}
