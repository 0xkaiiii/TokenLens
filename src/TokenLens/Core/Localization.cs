using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace MultimodalTool.Core;

/// <summary>
/// 多语言管理：跟随系统 / 简体中文 / English。
/// XAML 根节点加 xmlns:loc="clr-namespace:MultimodalTool.Core" 后用 {loc:T Key}，
/// 语言切换时通过索引器通知实时刷新；代码与报告里用 Loc.T(zh, en) / Loc.F(zhFmt, enFmt, args)。
/// </summary>
public static partial class Loc
{
    public const string ModeSystem = "system";
    public const string ModeChinese = "zh";
    public const string ModeEnglish = "en";

    private static readonly Dictionary<string, (string Zh, string En)> Table = new(StringComparer.Ordinal);
    private static readonly Indexer Index = new();
    private static bool _initialized;

    /// <summary>用户选择的语言模式：system / zh / en。</summary>
    public static string Mode { get; private set; } = ModeSystem;

    /// <summary>写入配置的语言模式（--lang 临时覆盖时不改变已保存的选择）。</summary>
    public static string PersistedMode { get; private set; } = ModeSystem;

    /// <summary>当前实际生效的是否为英文。</summary>
    public static bool IsEnglish { get; private set; }

    public static bool IsChinese => !IsEnglish;

    /// <summary>当前语言是否为中文（便于直接调用 SystemPrefersChinese）。</summary>
    public static bool SystemPrefersChinese()
    {
        try
        {
            var culture = CultureInfo.CurrentUICulture;
            if (string.IsNullOrEmpty(culture.Name) || culture.Name == "iv")
                culture = CultureInfo.InstalledUICulture;
            return culture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }

    /// <summary>文案更新通知源（XAML 绑定使用）。</summary>
    public static object NotificationSource => Index;

    /// <summary>语言实际生效后触发（仅在生效语言变化时）。</summary>
    public static event EventHandler? Changed;

    /// <summary>应用语言模式；system 时按系统语言判断：中文使用简体中文，其余一律英文。</summary>
    public static void Apply(string? mode, bool persist = true)
    {
        EnsureInitialized();
        Mode = mode is ModeChinese or ModeEnglish ? mode : ModeSystem;
        if (persist) PersistedMode = Mode;
        var english = Mode == ModeEnglish || (Mode == ModeSystem && !SystemPrefersChinese());
        if (english == IsEnglish) return;
        IsEnglish = english;
        Index.Raise();
        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>代码内联双语文案：按当前语言取中文或英文。</summary>
    public static string T(string zh, string en) => IsEnglish ? en : zh;

    /// <summary>带占位符的格式化文案，如 Loc.F("已选 {0} 个", "{0} selected", count)。</summary>
    public static string F(string zhFormat, string enFormat, params object?[] args)
        => string.Format(CultureInfo.InvariantCulture, IsEnglish ? enFormat : zhFormat, args);

    /// <summary>按 key 取 XAML 文案。</summary>
    public static string Key(string key)
    {
        EnsureInitialized();
        return Table.TryGetValue(key, out var pair) ? (IsEnglish ? pair.En : pair.Zh) : key;
    }

    internal static void Add(string key, string zh, string en) => Table[key] = (zh, en);

    private static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;
        RegisterUiMain();
        RegisterDialogs();
        RegisterReports();
        RegisterAssessment();
        RegisterQuota();
        RegisterCalculator();
        RegisterGlossary();
        RegisterServices();
        RegisterCore();
    }

    static partial void RegisterUiMain();
    static partial void RegisterDialogs();
    static partial void RegisterReports();
    static partial void RegisterAssessment();
    static partial void RegisterQuota();
    static partial void RegisterCalculator();
    static partial void RegisterGlossary();
    static partial void RegisterServices();
    static partial void RegisterCore();

    private sealed class Indexer : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public string this[string key] => Key(key);

        public void Raise() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }
}

/// <summary>XAML 多语言标记扩展：Text="{loc:T Some_Key}"。</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key) => Key = key;

    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]")
        {
            Source = Loc.NotificationSource,
            Mode = BindingMode.OneWay,
        }.ProvideValue(serviceProvider);
}
