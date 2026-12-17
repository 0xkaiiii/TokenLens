using System.Windows;
using MultimodalTool.Core;

namespace MultimodalTool;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // 在创建主窗口之前套用主题，避免深色底闪白
        ThemeManager.Apply(ConfigStore.Load().Theme);
        ThemeManager.StartWatching();
        base.OnStartup(e);
    }
}
