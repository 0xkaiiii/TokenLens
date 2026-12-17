using System.IO;
using System.Reflection;

namespace MultimodalTool.Core;

/// <summary>
/// 编进 exe 的文生图 / 文生视频示例素材。保持单文件分发，需要时再导出到本地目录。
/// </summary>
public static class SampleAssets
{
    public static string DefaultDir => Path.Combine(ConfigStore.DataDir, "samples");

    /// <summary>和 exe 同目录的素材文件夹，供多模态对话/压测直接选文件。</summary>
    public static string ExeSamplesDir => Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>每次启动时确保 exe 目录下有素材；写不进去（如只读目录）则静默忽略。</summary>
    public static void EnsureAtExeDir()
    {
        try { Export(ExeSamplesDir); } catch { /* 只读目录或权限不足时不影响启动 */ }
    }

    /// <summary>把内置示例导出到指定目录（默认 %LOCALAPPDATA%\TokenLens\samples），返回导出的文件列表。</summary>
    public static List<string> Export(string? dir = null)
    {
        dir ??= DefaultDir;
        Directory.CreateDirectory(dir);
        var assembly = Assembly.GetExecutingAssembly();
        var files = new List<string>();
        foreach (var name in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith("samples.", StringComparison.Ordinal))
                     .OrderBy(n => n))
        {
            var fileName = name["samples.".Length..];
            var target = Path.Combine(dir, fileName);
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null) continue;
            using var file = File.Create(target);
            stream.CopyTo(file);
            files.Add(target);
        }
        return files;
    }
}
