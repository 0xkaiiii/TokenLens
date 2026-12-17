using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MultimodalTool.Core;

public enum ThinkingMode
{
    Unknown,
    None,
    Optional,
    Always,
}

/// <summary>一个要写进请求体的参数（点号表示嵌套，如 thinking.type）。</summary>
public sealed record ModelParamWrite(string Param, string Value);

/// <summary>
/// 单个模型的能力描述：是否思考、能否关闭、强度字段与映射、最小输出预算、依据。
/// 所有推理相关决策都以它为准；名称匹配只是候选判断，测试开始后的实测结果会覆盖它。
/// </summary>
public sealed class ModelCapability
{
    public string Id { get; init; } = "unknown";
    public string Vendor { get; init; } = "通用 OpenAI 兼容";
    public string Display { get; init; } = "未收录模型";
    public ThinkingMode Mode { get; set; } = ThinkingMode.Unknown;
    public ModelParamWrite? Enable { get; set; }
    public ModelParamWrite? Disable { get; set; }
    /// <summary>关不掉思考时，“关闭”档实际下发的最低强度。</summary>
    public string? ForceOffEffort { get; set; }
    public string EffortParam { get; set; } = "";
    public IReadOnlyList<string> EffortValues { get; set; } = Array.Empty<string>();
    public string? DefaultEffort { get; set; }
    public Dictionary<string, string> LevelMap { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool StreamsReasoning { get; set; } = true;
    /// <summary>实测：默认请求（不干预）是否返回思考；null 表示未知/思考被隐藏。</summary>
    public bool? DefaultOn { get; set; }
    public int MinOutput { get; set; } = 1024;
    public string Notes { get; set; } = "";
    /// <summary>registry / probe / probe-stale / default</summary>
    public string Source { get; set; } = "registry";
    public string Evidence { get; set; } = "";

    public bool CanDisable => Mode == ThinkingMode.Optional;
    public bool ForcedThinking => Mode == ThinkingMode.Always;
    public bool SupportsEffort => EffortParam.Length > 0 && LevelMap.Count > 0;

    public string FamilyLabel => Vendor;

    /// <summary>统一档位 → 该模型实际发送的强度值。</summary>
    public string? MapEffort(string? level)
    {
        if (level is null || !SupportsEffort) return null;
        return LevelMap.TryGetValue(level, out var wire) ? wire : null;
    }

    public ModelCapability Clone() => new()
    {
        Id = Id, Vendor = Vendor, Display = Display, Mode = Mode,
        Enable = Enable, Disable = Disable, ForceOffEffort = ForceOffEffort,
        EffortParam = EffortParam, EffortValues = EffortValues,
        DefaultEffort = DefaultEffort, LevelMap = new(LevelMap, StringComparer.OrdinalIgnoreCase),
        StreamsReasoning = StreamsReasoning, DefaultOn = DefaultOn, MinOutput = MinOutput, Notes = Notes,
        Source = Source, Evidence = Evidence,
    };
}

/// <summary>测试开始时实测得到的覆盖结果，缓存在本机配置里（按端点 + 模型 + 协议）。</summary>
public sealed class CapabilityCacheEntry
{
    public string Mode { get; set; } = "unknown";
    public string? EnableParam { get; set; }
    public string? EnableValue { get; set; }
    public string? DisableParam { get; set; }
    public string? DisableValue { get; set; }
    public string? ForceOffEffort { get; set; }
    public bool? StreamsReasoning { get; set; }
    public bool? DefaultOn { get; set; }
    public int? MinOutput { get; set; }
    public string Evidence { get; set; } = "";
    public string VerifiedAt { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string Model { get; set; } = "";
    public string Protocol { get; set; } = "";

    [JsonIgnore]
    public bool IsFresh =>
        DateTimeOffset.TryParse(VerifiedAt, out var at)
        && DateTimeOffset.Now - at < TimeSpan.FromDays(ModelCapabilityRegistry.CacheDays);

    public ThinkingMode ParsedMode => Mode.ToLowerInvariant() switch
    {
        "always" => ThinkingMode.Always,
        "optional" => ThinkingMode.Optional,
        "none" => ThinkingMode.None,
        _ => ThinkingMode.Unknown,
    };

    public static CapabilityCacheEntry FromCapability(ModelCapability capability, string endpoint,
        string model, string protocol, string evidence) => new()
    {
        Mode = capability.Mode.ToString().ToLowerInvariant(),
        EnableParam = capability.Enable?.Param,
        EnableValue = capability.Enable?.Value,
        DisableParam = capability.Disable?.Param,
        DisableValue = capability.Disable?.Value,
        ForceOffEffort = capability.ForceOffEffort,
        StreamsReasoning = capability.StreamsReasoning,
        DefaultOn = capability.DefaultOn,
        MinOutput = capability.MinOutput,
        Evidence = evidence,
        VerifiedAt = DateTimeOffset.Now.ToString("O"),
        Endpoint = endpoint,
        Model = model,
        Protocol = protocol,
    };
}

/// <summary>内置能力库 + 本机实测缓存的统一入口。</summary>
public static class ModelCapabilityRegistry
{
    public const int CacheDays = 7;

    private static readonly Lazy<IReadOnlyList<RegistryEntry>> Entries = new(LoadEntries);
    private static readonly IReadOnlyList<RegistryEntry> Fallback = Array.Empty<RegistryEntry>();

    private sealed class RegistryEntry
    {
        public string Id { get; init; } = "";
        public string Vendor { get; init; } = "";
        public string Display { get; init; } = "";
        public string Regex { get; init; } = "";
        public ThinkingDef Thinking { get; init; } = new();
        public string[] Sources { get; init; } = Array.Empty<string>();
        public string VerifiedAt { get; init; } = "";
    }

    private sealed class ThinkingDef
    {
        public string Mode { get; init; } = "unknown";
        public ParamDef? Enable { get; init; }
        public ParamDef? Disable { get; init; }
        public string? ForceOffEffort { get; init; }
        public string EffortParam { get; init; } = "";
        public string[] EffortValues { get; init; } = Array.Empty<string>();
        public string? DefaultEffort { get; init; }
        public Dictionary<string, string> LevelMap { get; init; } = new();
        public bool StreamsReasoning { get; init; } = true;
        public bool? DefaultOn { get; init; }
        public int MinOutput { get; init; } = 1024;
        public string Notes { get; init; } = "";
    }

    private sealed class ParamDef
    {
        public string Param { get; init; } = "";
        public string Value { get; init; } = "";
    }

    private static IReadOnlyList<RegistryEntry> LoadEntries()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("model-capabilities.json");
            if (stream is null) return Fallback;
            var doc = JsonSerializer.Deserialize<RegistryFile>(stream, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            });
            return doc?.Models ?? Fallback;
        }
        catch
        {
            return Fallback;
        }
    }

    private sealed class RegistryFile
    {
        public List<RegistryEntry> Models { get; init; } = new();
    }

    /// <summary>按内置库解析（不读缓存），用于聊天/生图等不探测的场景。</summary>
    public static ModelCapability Resolve(string model) => Resolve(model, null);

    /// <summary>内置库 + 实测缓存。缓存优先，但保留基础库的强度映射与预算。</summary>
    public static ModelCapability Resolve(string model, CapabilityCacheEntry? cache)
    {
        var capability = MatchRegistry(model);
        if (cache is not null && cache.IsFresh)
        {
            capability.Mode = cache.ParsedMode;
            capability.Enable = cache.EnableParam is { Length: > 0 }
                ? new ModelParamWrite(cache.EnableParam, cache.EnableValue ?? "")
                : null;
            capability.Disable = cache.DisableParam is { Length: > 0 }
                ? new ModelParamWrite(cache.DisableParam, cache.DisableValue ?? "")
                : null;
            capability.ForceOffEffort = cache.ForceOffEffort;
            if (cache.StreamsReasoning is bool streams) capability.StreamsReasoning = streams;
            capability.DefaultOn = cache.DefaultOn ?? capability.DefaultOn;
            if (cache.MinOutput is int min && min > capability.MinOutput) capability.MinOutput = min;
            capability.Source = "probe";
            capability.Evidence = cache.Evidence;
        }
        else if (cache is not null)
        {
            // 过期缓存仍可参考，但标记出来，测试开始时会重新探测。
            capability.Source = "probe-stale";
            capability.Evidence = cache.Evidence;
        }
        return capability;
    }

    private static ModelCapability MatchRegistry(string model)
    {
        var name = (model ?? "").Trim().ToLowerInvariant();
        foreach (var entry in Entries.Value)
        {
            if (entry.Regex.Length == 0) continue;
            try
            {
                if (!Regex.IsMatch(name, entry.Regex, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(50)))
                    continue;
            }
            catch (RegexMatchTimeoutException)
            {
                continue;
            }
            var t = entry.Thinking;
            return new ModelCapability
            {
                Id = entry.Id,
                Vendor = entry.Vendor,
                Display = entry.Display,
                Mode = t.Mode.ToLowerInvariant() switch
                {
                    "always" => ThinkingMode.Always,
                    "optional" => ThinkingMode.Optional,
                    "none" => ThinkingMode.None,
                    _ => ThinkingMode.Unknown,
                },
                Enable = t.Enable is null ? null : new ModelParamWrite(t.Enable.Param, t.Enable.Value),
                Disable = t.Disable is null ? null : new ModelParamWrite(t.Disable.Param, t.Disable.Value),
                ForceOffEffort = t.ForceOffEffort,
                EffortParam = t.EffortParam,
                EffortValues = t.EffortValues,
                DefaultEffort = t.DefaultEffort,
                LevelMap = new Dictionary<string, string>(t.LevelMap, StringComparer.OrdinalIgnoreCase),
                StreamsReasoning = t.StreamsReasoning,
                DefaultOn = t.DefaultOn ?? (t.Mode.Equals("always", StringComparison.OrdinalIgnoreCase) ? true : null),
                MinOutput = t.MinOutput,
                Notes = t.Notes,
                Source = "registry",
                Evidence = string.Join("；", new[] { entry.Display, entry.VerifiedAt.Length > 0 ? $"资料更新 {entry.VerifiedAt}" : "" }
                    .Where(s => s.Length > 0)),
            };
        }
        return new ModelCapability
        {
            Id = "unknown",
            Vendor = "通用 OpenAI 兼容",
            Display = "未收录模型",
            Mode = ThinkingMode.Unknown,
            MinOutput = 1024,
            Notes = "能力库未收录该模型；测试开始时会用最小请求实测能否关闭思考，结果缓存在本机。",
            Source = "default",
        };
    }

    public static string CacheKey(string baseUrl, string model, string proto)
        => $"{ApiClient.NormalizeBase(baseUrl).TrimEnd('/').ToLowerInvariant()}|{model.Trim()}|{proto}";

    /// <summary>把参数以点号路径写入请求体（a.b = v → {"a":{"b":v}}）。</summary>
    public static void WriteParam(JsonObject body, ModelParamWrite write)
    {
        var parts = write.Param.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;
        JsonObject target = body;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (target[parts[i]] is not JsonObject child)
            {
                child = new JsonObject();
                target[parts[i]] = child;
            }
            target = child;
        }
        // enable_thinking 这类字段需要布尔值；数字字段同理，其余按字符串发送。
        target[parts[^1]] = write.Value switch
        {
            "true" => JsonValue.Create(true),
            "false" => JsonValue.Create(false),
            _ when int.TryParse(write.Value, out var number) => JsonValue.Create(number),
            _ => JsonValue.Create(write.Value),
        };
    }
}
