using System.Windows;
using Microsoft.Win32;

namespace MultimodalTool.Core;

/// <summary>
/// 主题管理：跟随系统 / 浅色 / 深色。
/// 只替换 Tokens.Dark.xaml / Tokens.Light.xaml，其余样式全部通过 DynamicResource 自动刷新。
/// </summary>
public static class ThemeManager
{
    public const string ModeSystem = "system";
    public const string ModeLight = "light";
    public const string ModeDark = "dark";

    private static bool _watching;

    /// <summary>用户选择的模式：system / light / dark。</summary>
    public static string Mode { get; private set; } = ModeSystem;

    /// <summary>当前实际生效的是否为深色。</summary>
    public static bool IsDark { get; private set; } = true;

    /// <summary>主题实际生效后触发（跟随系统时系统明暗切换也会触发）。</summary>
    public static event EventHandler? Changed;

    public static bool SystemPrefersDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var value = key?.GetValue("AppsUseLightTheme");
            return value is int i ? i == 0 : true;
        }
        catch
        {
            return true;
        }
    }

    public static void Apply(string mode)
    {
        Mode = mode is ModeLight or ModeDark ? mode : ModeSystem;
        var dark = Mode switch
        {
            ModeDark => true,
            ModeLight => false,
            _ => SystemPrefersDark(),
        };

        var app = Application.Current;
        if (app is null) { IsDark = dark; return; }

        if (!app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.Invoke(() => Apply(Mode));
            return;
        }

        var source = new Uri(dark ? "Themes/Tokens.Dark.xaml" : "Themes/Tokens.Light.xaml", UriKind.Relative);
        var dict = new ResourceDictionary { Source = source };
        var merged = app.Resources.MergedDictionaries;

        var existing = merged.FirstOrDefault(d =>
            d.Source?.OriginalString.Contains("Tokens.", StringComparison.OrdinalIgnoreCase) == true);

        if (existing is null) merged.Insert(0, dict);
        else merged[merged.IndexOf(existing)] = dict;

        IsDark = dark;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>系统明暗变化时，若处于「跟随系统」则重新应用。</summary>
    public static void StartWatching()
    {
        if (_watching) return;
        _watching = true;
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color
                or UserPreferenceCategory.VisualStyle)) return;
            if (Mode == ModeSystem) Apply(ModeSystem);
        };
    }

    public static string ModeLabel => Mode switch
    {
        ModeLight => "浅色",
        ModeDark => "深色",
        _ => $"跟随系统（{(IsDark ? "深色" : "浅色")}）",
    };
}
