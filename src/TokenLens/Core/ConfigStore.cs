using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MultimodalTool.Core;

public static class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
    };

    /// <summary>API Key 密文前缀：dpapi: + Base64(DPAPI 当前用户加密结果)。</summary>
    private const string SecretPrefix = "dpapi:";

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
            UnprotectSecrets(config);
            MigrateConnectionHistory(config);
            if (!string.Equals(path, ConfigPath, StringComparison.OrdinalIgnoreCase))
            {
                // 迁移到新位置后删掉旧文件，让旧目录保持干净
                try { Save(config); File.Delete(path); } catch { /* 迁移失败不影响使用 */ }
            }
            return config;
        }
        catch (Exception ex)
        {
            AppLog.Error("Config", "读取配置失败，使用默认配置", ex);
            // 损坏的配置先留一份副本，避免下次保存时被默认值直接覆盖、无从追溯。
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var backup = Path.Combine(DataDir, "config.corrupt.json");
                    File.Copy(ConfigPath, backup, overwrite: true);
                }
            }
            catch { /* 备份失败也不影响启动 */ }
            return new ApiConfig();
        }
    }

    public static void Save(ApiConfig config)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            // 落盘前把 API Key 用 DPAPI 加密（只在序列化副本上改，内存里的配置保持明文）。
            var node = JsonSerializer.SerializeToNode(config, Options)!.AsObject();
            ProtectNode(node, "api_key");
            if (node["api_key_history"] is JsonArray history)
            {
                for (var i = 0; i < history.Count; i++)
                {
                    if (history[i] is JsonValue value && value.TryGetValue<string>(out var key) &&
                        !string.IsNullOrEmpty(key))
                        history[i] = Protect(key);
                }
            }
            if (node["connection_history"] is JsonArray connections)
            {
                foreach (var item in connections)
                    if (item is JsonObject entry) ProtectNode(entry, "api_key");
            }
            File.WriteAllText(ConfigPath, node.ToJsonString(WriteOptions));
        }
        catch (Exception ex)
        {
            AppLog.Error("Config", "保存配置失败", ex);
            throw;
        }
    }

    public static string DefaultOutputDir => Path.Combine(DataDir, "outputs");

    // ------------------------------------------------------------------ API Key 保护

    private static void ProtectNode(JsonObject node, string property)
    {
        if (node[property] is JsonValue value && value.TryGetValue<string>(out var plain) &&
            !string.IsNullOrEmpty(plain) && !plain.StartsWith(SecretPrefix, StringComparison.Ordinal))
            node[property] = Protect(plain);
    }

    private static void UnprotectSecrets(ApiConfig config)
    {
        config.ApiKey = Unprotect(config.ApiKey);
        config.ApiKeyHistory ??= new();
        for (var i = 0; i < config.ApiKeyHistory.Count; i++)
            config.ApiKeyHistory[i] = Unprotect(config.ApiKeyHistory[i]);
        config.ConnectionHistory ??= new();
        foreach (var entry in config.ConnectionHistory)
            if (entry is not null) entry.ApiKey = Unprotect(entry.ApiKey);
    }

    /// <summary>旧版分开保存的 Base URL / API Key 历史在首次升级时配对为成对连接历史。</summary>
    private static void MigrateConnectionHistory(ApiConfig config)
    {
        config.ConnectionHistory ??= new();
        if (config.ConnectionHistory.Count > 0) return;
        config.ConnectionHistory = ConnectionHistoryHelper.Migrate(
            config.GatewayHistory, config.ApiKeyHistory, config.Gateway, config.ApiKey, config.Protocol);
    }

    /// <summary>当前 Windows 用户范围的 DPAPI 加密。失败时回退明文，保证配置仍可用。</summary>
    private static string Protect(string plain)
    {
        try
        {
            var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
            return SecretPrefix + Convert.ToBase64String(bytes);
        }
        catch (Exception ex)
        {
            AppLog.Error("Config", "API Key 加密失败，按明文保存", ex);
            return plain;
        }
    }

    /// <summary>解密 dpapi: 前缀的值；旧版明文值原样返回；解密失败返回空串。</summary>
    private static string Unprotect(string? stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        if (!stored.StartsWith(SecretPrefix, StringComparison.Ordinal)) return stored;
        try
        {
            var bytes = Convert.FromBase64String(stored[SecretPrefix.Length..]);
            var plain = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception ex)
        {
            AppLog.Error("Config", "API Key 解密失败（可能换了 Windows 用户或复制了配置文件）", ex);
            return "";
        }
    }
}
