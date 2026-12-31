using System.Globalization;
using System.Text.Json;

namespace MultimodalTool.Core;

/// <summary>参与对比的一份源报告（来自历史任务中的服务能力评估）。</summary>
public sealed record CompareInput(
    string HistoryId,
    string Channel,
    string Model,
    string Endpoint,
    DateTime At,
    string Summary,
    ServiceAssessment Assessment);

/// <summary>对比分析中的一个已验证/未验证场景。</summary>
public sealed class CompareScenarioPoint
{
    public string Key { get; init; } = "";
    public string StoredName { get; init; } = "";
    public string BucketKey { get; init; } = "";
    public string BucketNameStored { get; init; } = "";
    public double Users { get; init; }
    public bool BucketMatched { get; init; }
    public bool TtftSloMet { get; init; }
    public bool LowConfidence { get; init; }
    public bool PrefillMatched { get; init; }
    public int? QualifiedConcurrency { get; init; }
    public LevelResult? QualifiedLevel { get; init; }
}

/// <summary>某个输入档的极限快照（RPM / TPM 取全部已测档位最大值）。</summary>
public sealed class CompareExtremePoint
{
    public string BucketKey { get; init; } = "";
    public string BucketNameStored { get; init; } = "";
    public LevelResult Level { get; init; } = new();
    public double SuccessRpm { get; init; }
    public double? Tpm { get; init; }
}

/// <summary>某场景在体验达标档上的快照（RPM / TPM 取各场景体验达标档最大值）。</summary>
public sealed class CompareExperiencePoint
{
    public CompareScenarioPoint Scenario { get; init; } = new();
    public LevelResult Level { get; init; } = new();
    public double Rpm { get; init; }
    public double? Tpm { get; init; }
    public int Concurrency { get; init; }
}

/// <summary>单份源报告在对比表中的全部派生指标。</summary>
public sealed class CompareColumnMetrics
{
    public CompareInput Input { get; init; } = null!;
    public int Rank { get; set; }
    public IReadOnlyList<CompareScenarioPoint> All { get; init; } = Array.Empty<CompareScenarioPoint>();
    public IReadOnlyList<CompareScenarioPoint> Verified { get; init; } = Array.Empty<CompareScenarioPoint>();
    public double? MinUsers { get; init; }
    public double? MaxUsers { get; init; }
    public CompareScenarioPoint? Tightest { get; init; }
    public CompareExtremePoint? ExtremeRpm { get; init; }
    public CompareExtremePoint? ExtremeTpm { get; init; }
    public CompareExperiencePoint? ExperienceRpm { get; init; }
    public CompareExperiencePoint? ExperienceTpm { get; init; }
    public int CoveragePass { get; init; }
    public int CoverageTotal { get; init; }
    public string Suggestion { get; set; } = "";
    public string SuggestionClass { get; set; } = "n";
}

/// <summary>
/// 服务能力对比的纯计算与历史读取核心：从历史任务的 raw.json 还原评估结果，
/// 派生对比表所需的指标（可服务用户区间、最紧场景、极限/体验最佳吞吐、目标覆盖与使用建议），
/// 并按“目标覆盖 → 最紧场景人数 → 体验最佳 RPM → 体验最佳 TPM”排序。
/// </summary>
public static class ServiceAssessmentCompare
{
    public const int MinReports = 2;
    public const int MaxReports = 5;
    public const int DefaultTargetUsers = 100;

    private static readonly JsonSerializerOptions RawOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>是否为可参与对比的服务能力评估历史任务（排除对比报告自身）。</summary>
    public static bool IsAssessmentHistory(HistoryEntry? entry)
    {
        if (entry is null) return false;
        var module = entry.Module ?? "";
        if (module.Contains("服务能力对比", StringComparison.Ordinal) ||
            module.Contains("Capability Comparison", StringComparison.OrdinalIgnoreCase) ||
            module.Contains("Multimodal Comparison", StringComparison.OrdinalIgnoreCase) ||
            module.Contains("多模态对比", StringComparison.Ordinal))
            return false;
        return module.Contains("服务能力评估", StringComparison.Ordinal)
               || module.Contains("Service Capability Assessment", StringComparison.OrdinalIgnoreCase)
               || module.Contains("Capability Assessment", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>读取历史任务的 raw.json 并还原为 ServiceAssessment；损坏或旧格式不兼容时返回 null。</summary>
    public static ServiceAssessment? TryLoadAssessment(HistoryEntry? entry)
    {
        if (entry is null || !entry.HasRaw) return null;
        try
        {
            var raw = HistoryService.ReadRaw(entry.Id);
            if (string.IsNullOrWhiteSpace(raw)) return null;
            return JsonSerializer.Deserialize<ServiceAssessment>(raw, RawOptions);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>去掉端点协议与末尾斜杠，用于报告列头展示。</summary>
    public static string StripEndpointScheme(string? endpoint)
    {
        var e = (endpoint ?? "").Trim();
        if (e.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) e = e[8..];
        else if (e.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) e = e[7..];
        return e.TrimEnd('/');
    }

    /// <summary>渠道名称缺省值：取端点主机名（不含协议与路径）。</summary>
    public static string DefaultChannelName(string? endpoint)
    {
        var e = (endpoint ?? "").Trim();
        if (e.Length == 0) return Loc.T("未命名渠道", "Unnamed channel");
        var withScheme = e.Contains("://", StringComparison.Ordinal) ? e : "https://" + e;
        try
        {
            if (Uri.TryCreate(withScheme, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host))
                return uri.Host;
        }
        catch
        {
            // 回退到手工截取
        }
        var display = StripEndpointScheme(e);
        var slash = display.IndexOf('/');
        return slash > 0 ? display[..slash] : display;
    }

    /// <summary>输入档键名（标准输入档：1k / 8k / 16k / 32k / 128k）。</summary>
    public static string BucketKeyOf(AssessmentBucket? bucket)
    {
        if (bucket is null) return "";
        var key = (bucket.Key ?? "").Trim().ToLowerInvariant();
        if (key is "1k" or "8k" or "16k" or "32k" or "128k") return key;
        var name = (bucket.Name ?? "").ToUpperInvariant();
        if (name.Contains("128K", StringComparison.Ordinal)) return "128k";
        if (name.Contains("32K", StringComparison.Ordinal)) return "32k";
        if (name.Contains("16K", StringComparison.Ordinal)) return "16k";
        if (name.Contains("8K", StringComparison.Ordinal)) return "8k";
        if (name.Contains("1K", StringComparison.Ordinal)) return "1k";
        var tokens = bucket.InputTokens;
        if (tokens >= 96000) return "128k";
        if (tokens >= 24576) return "32k";
        if (tokens >= 12288) return "16k";
        if (tokens >= 4096) return "8k";
        return "1k";
    }

    /// <summary>场景显示名：按场景 key 取当前语言的内置名称，避免跨语言历史混排。</summary>
    public static string ScenarioDisplayName(string key, string? storedName)
    {
        var builtin = ServiceAssessmentService.DefaultScenarios
            .FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
        if (builtin is not null) return builtin.Name;
        return string.IsNullOrWhiteSpace(storedName) ? key : storedName;
    }

    /// <summary>按当前语言渲染输入档名称。</summary>
    public static string BucketLabel(string key, string? storedName)
        => key.ToLowerInvariant() switch
        {
            "1k" => Loc.T("1K 档", "1K tier"),
            "8k" => Loc.T("8K 档", "8K tier"),
            "16k" => Loc.T("16K 档", "16K tier"),
            "32k" => Loc.T("32K 档", "32K tier"),
            "128k" => Loc.T("128K 档", "128K tier"),
            _ => string.IsNullOrWhiteSpace(storedName) ? "—" : storedName,
        };

    /// <summary>某个输入档对应的场景名（1K→轻量客服、8K→办公助手、16K→知识库问答；32K 取该档内人数最多的已验证场景）。</summary>
    public static string ExtremeBucketScenarioName(CompareColumnMetrics metrics, string bucketKey)
    {
        switch (bucketKey)
        {
            case "1k": return ScenarioDisplayName("chat", "");
            case "8k": return ScenarioDisplayName("office", "");
            case "16k": return ScenarioDisplayName("rag", "");
            case "128k": return ScenarioDisplayName("repo", "");
        }
        var candidates = metrics.Verified
            .Where(p => string.Equals(p.BucketKey, bucketKey, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Users)
            .ThenBy(p => p.Key, StringComparer.Ordinal)
            .ToList();
        if (candidates.Count > 0) return ScenarioDisplayName(candidates[0].Key, candidates[0].StoredName);
        if (bucketKey == "32k") return ScenarioDisplayName("longdoc", "");
        return "";
    }

    /// <summary>按日常（×1.0）强度取场景容量；缺少分强度数据时退回主场景容量。</summary>
    public static IReadOnlyList<ScenarioCapacity> DailyCapacities(ServiceAssessment a)
    {
        var daily = a.ScenarioBands?
            .FirstOrDefault(b => b is not null && Math.Abs(b.Factor - 1.0) < 0.001)?
            .Capacities;
        if (daily is { Count: > 0 }) return daily.Where(c => c?.Scenario is not null).ToList();
        return (a.Scenarios ?? Array.Empty<ScenarioCapacity>())
            .Where(c => c?.Scenario is not null).ToList();
    }

    /// <summary>分析并排序全部对比报告；返回顺序即综合排名顺序。</summary>
    public static IReadOnlyList<CompareColumnMetrics> Analyze(IReadOnlyList<CompareInput> inputs, int targetUsers)
    {
        var target = targetUsers > 0 ? targetUsers : DefaultTargetUsers;
        var list = (inputs ?? Array.Empty<CompareInput>())
            .Where(i => i?.Assessment is not null)
            .Select(i => BuildMetrics(i, target))
            .Select((m, index) => (Metrics: m, Index: index))
            .OrderByDescending(x => x.Metrics.CoveragePass)
            .ThenByDescending(x => x.Metrics.Tightest?.Users ?? double.NegativeInfinity)
            .ThenByDescending(x => x.Metrics.ExperienceRpm?.Rpm ?? double.NegativeInfinity)
            .ThenByDescending(x => x.Metrics.ExperienceTpm?.Tpm ?? double.NegativeInfinity)
            .ThenBy(x => x.Index)
            .ToList();

        for (var i = 0; i < list.Count; i++)
        {
            var m = list[i].Metrics;
            m.Rank = i + 1;
            AssignSuggestion(m);
        }
        return list.Select(x => x.Metrics).ToList();
    }

    private static void AssignSuggestion(CompareColumnMetrics m)
    {
        if (m.CoverageTotal > 0 && m.CoveragePass == m.CoverageTotal)
        {
            if (m.Rank == 1)
            {
                m.Suggestion = Loc.T("主力", "Primary");
                m.SuggestionClass = "g";
            }
            else
            {
                m.Suggestion = Loc.T("主力 · 备选", "Primary · Backup");
                m.SuggestionClass = "b";
            }
            return;
        }
        if (m.CoverageTotal > 0 && m.CoveragePass >= Math.Ceiling(m.CoverageTotal / 2.0))
        {
            m.Suggestion = Loc.T("小规模使用", "Small-scale");
            m.SuggestionClass = "o";
            return;
        }
        if (m.CoveragePass >= 1)
        {
            m.Suggestion = Loc.T("小规模使用（观察）", "Small-scale (Watch)");
            m.SuggestionClass = "o";
            return;
        }
        m.Suggestion = Loc.T("内部测试", "Internal Testing");
        m.SuggestionClass = "n";
    }

    private static CompareColumnMetrics BuildMetrics(CompareInput input, int targetUsers)
    {
        var a = input.Assessment;
        var buckets = (a.Buckets ?? Array.Empty<AssessmentBucket>())
            .Where(b => b is not null).ToList();
        var daily = DailyCapacities(a);

        AssessmentBucket? BucketFor(ScenarioCapacity cap)
        {
            if (buckets.Count == 0) return null;
            if (cap.BucketInputTokens > 0)
            {
                var byTokens = buckets.FirstOrDefault(b => b.InputTokens == cap.BucketInputTokens);
                if (byTokens is not null) return byTokens;
            }
            if (!string.IsNullOrWhiteSpace(cap.BucketName))
                return buckets.FirstOrDefault(b => string.Equals(b.Name, cap.BucketName, StringComparison.Ordinal));
            return null;
        }

        var points = new List<CompareScenarioPoint>();
        foreach (var cap in daily)
        {
            var bucket = BucketFor(cap);
            var bucketKey = bucket is not null
                ? BucketKeyOf(bucket)
                : TierKeyForInputTokens(cap.Scenario.InputTokens);
            var bucketStored = !string.IsNullOrWhiteSpace(cap.BucketName)
                ? cap.BucketName
                : bucket?.Name ?? "";
            var concurrency = cap.BucketMatched && cap.TtftSloMet ? cap.SloLevelConcurrency : null;
            LevelResult? qualifiedLevel = null;
            if (bucket is not null && concurrency is int conc)
                qualifiedLevel = bucket.Levels?.FirstOrDefault(lv => lv is not null && Math.Abs(lv.Concurrency - conc) < 0.01);
            points.Add(new CompareScenarioPoint
            {
                Key = cap.Scenario.Key ?? "",
                StoredName = cap.Scenario.Name ?? "",
                BucketKey = bucketKey,
                BucketNameStored = bucketStored,
                Users = cap.MaxRegisteredUsers,
                BucketMatched = cap.BucketMatched,
                TtftSloMet = cap.TtftSloMet,
                LowConfidence = cap.LowConfidence,
                PrefillMatched = cap.PrefillMatched,
                QualifiedConcurrency = concurrency,
                QualifiedLevel = qualifiedLevel,
            });
        }

        var verified = points.Where(p => p.BucketMatched).ToList();
        var trusted = verified.Where(p => !p.LowConfidence).ToList();
        var tightPool = trusted.Count > 0 ? trusted : verified;
        var tightest = tightPool
            .OrderBy(p => p.Users)
            .ThenBy(p => p.Key, StringComparer.Ordinal)
            .FirstOrDefault();

        // 极限值：全部输入档 × 全部实测档位中的最大成功 RPM / 最大 TPM。
        CompareExtremePoint? extremeRpm = null;
        CompareExtremePoint? extremeTpm = null;
        foreach (var bucket in buckets)
        {
            var bucketKey = BucketKeyOf(bucket);
            foreach (var lv in (bucket.Levels ?? Array.Empty<LevelResult>()).Where(l => l is not null))
            {
                if (extremeRpm is null || lv.SuccessRpm > extremeRpm.SuccessRpm)
                {
                    extremeRpm = new CompareExtremePoint
                    {
                        BucketKey = bucketKey,
                        BucketNameStored = bucket.Name ?? "",
                        Level = lv,
                        SuccessRpm = lv.SuccessRpm,
                        Tpm = lv.Tpm,
                    };
                }
                if (lv.Tpm is double tpm && (extremeTpm is null || tpm > (extremeTpm.Tpm ?? double.NegativeInfinity)))
                {
                    extremeTpm = new CompareExtremePoint
                    {
                        BucketKey = bucketKey,
                        BucketNameStored = bucket.Name ?? "",
                        Level = lv,
                        SuccessRpm = lv.SuccessRpm,
                        Tpm = tpm,
                    };
                }
            }
        }

        // 体验最佳值：各场景体验达标档（同输入档内满足体验要求）中的最大 RPM / TPM。
        CompareExperiencePoint? expRpm = null;
        CompareExperiencePoint? expTpm = null;
        foreach (var p in verified)
        {
            if (!p.TtftSloMet || p.QualifiedConcurrency is not int conc || p.QualifiedLevel is null) continue;
            var lv = p.QualifiedLevel;
            var rpm = lv.SuccessRpm;
            if (expRpm is null || rpm > expRpm.Rpm)
            {
                expRpm = new CompareExperiencePoint
                {
                    Scenario = p,
                    Level = lv,
                    Rpm = rpm,
                    Tpm = lv.Tpm,
                    Concurrency = conc,
                };
            }
            if (lv.Tpm is double tpm && (expTpm is null || tpm > (expTpm.Tpm ?? double.NegativeInfinity)))
            {
                expTpm = new CompareExperiencePoint
                {
                    Scenario = p,
                    Level = lv,
                    Rpm = rpm,
                    Tpm = tpm,
                    Concurrency = conc,
                };
            }
        }

        var coveragePass = verified.Count(p => p.Users >= targetUsers);
        return new CompareColumnMetrics
        {
            Input = input,
            All = points,
            Verified = verified,
            MinUsers = verified.Count > 0 ? verified.Min(p => p.Users) : null,
            MaxUsers = verified.Count > 0 ? verified.Max(p => p.Users) : null,
            Tightest = tightest,
            ExtremeRpm = extremeRpm,
            ExtremeTpm = extremeTpm,
            ExperienceRpm = expRpm,
            ExperienceTpm = expTpm,
            CoveragePass = coveragePass,
            CoverageTotal = verified.Count,
        };
    }

    /// <summary>场景典型输入 token 对应的标准输入档键名（按对数距离取最近档）。</summary>
    public static string TierKeyForInputTokens(double inputTokens)
    {
        var candidates = new (string Key, double Tokens)[]
        {
            ("1k", 1024), ("8k", 8192), ("16k", 16384), ("32k", 32768), ("128k", 131072),
        };
        return candidates
            .OrderBy(c => Math.Abs(Math.Log(Math.Max(1, inputTokens) / c.Tokens)))
            .ThenBy(c => c.Tokens)
            .First().Key;
    }
}