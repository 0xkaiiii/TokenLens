using System.IO;
using System.Text.Json;

namespace MultimodalTool.Core;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    /// <summary>用户数据目录（配置与默认输出），放在 %LOCALAPPDATA%，保持 exe 目录只有一个文件。</summary>
    public static string DataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TokenLens");

    public static string ConfigPath => Path.Combine(DataDir, "config.json");

    /// <summary>旧版本写在 exe 同目录的配置，用于首次升级时自动迁移。</summary>
    private static string LegacyConfigPath => Path.Combine(AppContext.BaseDirectory, "config.json");

    /// <summary>更名前（GuanlanBench）的数据目录，首次运行时自动接管。</summary>
    private static string PreviousDataConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GuanlanBench", "config.json");

    public static ApiConfig Load()
    {
        try
        {
            var path = File.Exists(ConfigPath) ? ConfigPath
                : File.Exists(LegacyConfigPath) ? LegacyConfigPath
                : File.Exists(PreviousDataConfigPath) ? PreviousDataConfigPath
                : null;
            if (path is null) return new ApiConfig();
            var json = File.ReadAllText(path);
            var config = JsonSerializer.Deserialize<ApiConfig>(json, Options) ?? new ApiConfig();
            if (!string.Equals(path, ConfigPath, StringComparison.OrdinalIgnoreCase))
            {
                // 迁移到新位置后删掉旧文件，让旧目录保持干净
                try { Save(config); File.Delete(path); } catch { /* 迁移失败不影响使用 */ }
            }
            return config;
        }
        catch
        {
            return new ApiConfig();
        }
    }

    public static void Save(ApiConfig config)
    {
        Directory.CreateDirectory(DataDir);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(config, Options));
    }

    public static string DefaultOutputDir => Path.Combine(DataDir, "outputs");
}
