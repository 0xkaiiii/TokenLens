using System;
using System.IO;
using System.Windows;
using System.Windows.Resources;

namespace MultimodalTool.Core;

/// <summary>报告页头 / 页脚使用的产品信息与内嵌 Logo。</summary>
internal static class ReportBrand
{
    public const string Name = "Token Lens";
    public static string Tagline => Loc.T("大模型 API 测试与测评台", "LLM API Testing & Evaluation Workbench");

    private static readonly Lazy<string> LogoDataUri = new(LoadLogo, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>内嵌 Logo 的 data URI（报告自定义页头使用）。</summary>
    public static string LogoUri => LogoDataUri.Value;

    public static string Version
    {
        get
        {
            var v = typeof(ReportBrand).Assembly.GetName().Version;
            return v is null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public static string HeroHtml
    {
        get
        {
            var logo = LogoDataUri.Value;
            var img = logo.Length > 0
                ? $"<img src=\"{logo}\" alt=\"{Name}\">"
                : "";
            return $"<div class=\"brand\">{img}<span class=\"wordmark\">{Name}</span>" +
                   $"<span class=\"tagline\">{Tagline}</span>" +
                   (Version.Length > 0 ? $"<span class=\"ver\">v{Version}</span>" : "") +
                   "</div>";
        }
    }

    public static string FooterLine => $"{Name} · {Tagline}";

    private static string LoadLogo()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/assets/tokenlens-128.png", UriKind.Absolute);
            StreamResourceInfo? info = Application.GetResourceStream(uri);
            if (info?.Stream is null) return "";
            using var ms = new MemoryStream();
            info.Stream.CopyTo(ms);
            return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch
        {
            return "";
        }
    }
}
