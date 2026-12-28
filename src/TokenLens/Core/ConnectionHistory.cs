namespace MultimodalTool.Core;

/// <summary>一组保存过的连接：Base URL、API Key 与协议成对保存，选择时一起回填。</summary>
public sealed class ConnectionHistoryEntry
{
    public string Gateway { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string Protocol { get; set; } = "openai";
}

/// <summary>连接历史的合并、旧数据迁移与展示格式（最近在前，最多 10 条）。</summary>
public static class ConnectionHistoryHelper
{
    public const int MaxItems = 10;

    /// <summary>把当前连接插到最前面，按“网关（忽略大小写）+ Key（区分大小写）”去重，只保留最近 10 条。</summary>
    public static List<ConnectionHistoryEntry> Merge(
        IEnumerable<ConnectionHistoryEntry>? history, ConnectionHistoryEntry? current, int max = MaxItems)
    {
        var list = new List<ConnectionHistoryEntry>();
        static ConnectionHistoryEntry? Normalize(ConnectionHistoryEntry? entry)
        {
            if (entry is null) return null;
            var gateway = (entry.Gateway ?? "").Trim();
            var key = entry.ApiKey ?? "";
            if (gateway.Length == 0 || key.Length == 0) return null;
            return new ConnectionHistoryEntry
            {
                Gateway = gateway,
                ApiKey = key,
                Protocol = NormalizeProtocol(entry.Protocol),
            };
        }
        static bool Same(ConnectionHistoryEntry a, ConnectionHistoryEntry b)
            => string.Equals(a.Gateway, b.Gateway, StringComparison.OrdinalIgnoreCase)
               && string.Equals(a.ApiKey, b.ApiKey, StringComparison.Ordinal);

        if (history is not null)
            foreach (var raw in history)
            {
                var entry = Normalize(raw);
                if (entry is null) continue;
                list.RemoveAll(e => Same(e, entry));
                list.Add(entry);
            }

        // 当前连接始终排在最前，并以其协议为准
        var currentEntry = Normalize(current);
        if (currentEntry is not null)
        {
            list.RemoveAll(e => Same(e, currentEntry));
            list.Insert(0, currentEntry);
        }
        return list.Take(Math.Max(1, max)).ToList();
    }

    /// <summary>
    /// 旧版本把 Base URL 与 API Key 分开存成两份历史；首次升级时按顺序配对成成对连接。
    /// 当前连接始终放在最前面；两边数量不一致时只保留能配成对的项。
    /// </summary>
    public static List<ConnectionHistoryEntry> Migrate(
        IReadOnlyList<string>? gatewayHistory, IReadOnlyList<string>? keyHistory,
        string? currentGateway, string? currentKey, string? protocol, int max = MaxItems)
    {
        var entries = new List<ConnectionHistoryEntry>();
        var proto = NormalizeProtocol(protocol);
        void Add(string? gateway, string? key)
        {
            if (string.IsNullOrWhiteSpace(gateway) || string.IsNullOrWhiteSpace(key)) return;
            var gw = gateway.Trim();
            if (entries.Any(e => string.Equals(e.Gateway, gw, StringComparison.OrdinalIgnoreCase)
                                 && string.Equals(e.ApiKey, key, StringComparison.Ordinal)))
                return;
            entries.Add(new ConnectionHistoryEntry { Gateway = gw, ApiKey = key, Protocol = proto });
        }

        Add(currentGateway, currentKey);
        var gwList = gatewayHistory ?? Array.Empty<string>();
        var keyList = keyHistory ?? Array.Empty<string>();
        var count = Math.Min(gwList.Count, keyList.Count);
        for (var i = 0; i < count && entries.Count < max; i++)
            Add(gwList[i], keyList[i]);
        return entries.Take(Math.Max(1, max)).ToList();
    }

    public static string NormalizeProtocol(string? protocol) => (protocol ?? "").Trim().ToLowerInvariant() switch
    {
        "anthropic" => "anthropic",
        "auto" => "auto",
        _ => "openai",
    };

    /// <summary>历史里的 Key 只显示首尾 4 位，避免整串密钥出现在屏幕上。</summary>
    public static string MaskKey(string? key)
    {
        key ??= "";
        if (key.Length == 0) return Loc.T("（空）", "(empty)");
        if (key.Length <= 10) return "••••" + key[^Math.Min(4, key.Length)..];
        return key[..4] + "••••••••" + key[^4..];
    }

    /// <summary>下拉列表里的展示文案：Base URL + 脱敏后的 Key。</summary>
    public static string Display(ConnectionHistoryEntry entry)
        => $"{entry.Gateway}  ·  {MaskKey(entry.ApiKey)}";
}
