using System.Collections;
using System.Reflection;
using MultimodalTool.Core;

namespace TokenLens.Tests;

/// <summary>
/// 服务能力评估折算核心（ServiceAssessmentService）的回归测试。
/// 零第三方依赖：普通控制台程序 + 简单断言，退出码非 0 表示有失败。
/// 运行：.dotnet\dotnet.exe run --project tests\TokenLens.Tests
/// </summary>
internal static class Program
{
    private static int _pass;
    private static readonly List<string> Failed = new();

    private static int Main()
    {
        Loc.Apply("zh", persist: false);
        try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch { }

        Run("空输入：不崩溃、场景人数为 0、无 NaN/∞", EmptyLevels);
        Run("健康阶梯：安全并发 = 最高健康档 × 安全系数", HealthyLadder);
        Run("限流档位不进入健康档，安全并发回落到上一档", ThrottledLevelExcluded);
        Run("分输入档：按同量级匹配，几何中点判为未验证", BucketMatchingAndMidpoint);
        Run("TTFT SLO 不达标：场景归因首 Token SLO、人数为 0", TtftSloBreach);
        Run("分输入档：SLO 合格档取满足 TTFT P95 的最高并发", SloLevelSelection);
        Run("合同配额覆盖实测；合同并发与实测取小", ContractOverridesMeasured);
        Run("输入 token 上报为 0/1 时按期望输入估算", InputTokenEstimation);
        Run("三档强度下可服务人数单调递减", IntensityBandsMonotonic);
        Run("表格数值解析：千分位、百分号、单位、横杠与空值", ParseNumberCases);
        Run("表格数值排序：升降序、无数据恒在最后、等值稳定", SortNumberCases);
        Run("表格数值排序：数值序与字符串字典序的差异", SortNumberVsStringOrder);

        Console.WriteLine();
        Console.WriteLine($"PASS {_pass}  FAIL {Failed.Count}");
        foreach (var f in Failed) Console.WriteLine("  FAIL: " + f);
        return Failed.Count == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------ 用例

    private static void EmptyLevels()
    {
        var a = Build(Array.Empty<LevelResult>());
        Check(a.SafeConcurrency == 0, $"空数据安全并发应为 0，实际 {a.SafeConcurrency}");
        Check(a.LevelSnapshots.Count == 0, "空数据不应生成快照");
        Check(a.Scenarios.Count == 7, $"应输出 7 个内置场景，实际 {a.Scenarios.Count}");
        Check(a.Scenarios.All(s => s.MaxRegisteredUsers == 0), "空数据下可服务人数应全部为 0");
        AssertAllFinite(a);
    }

    private static void HealthyLadder()
    {
        var levels = new[]
        {
            Level(1, planned: 10, success: 10),
            Level(2, planned: 10, success: 10),
            Level(4, planned: 10, success: 10),
        };
        var a = Build(levels);
        Near(a.HealthyConcurrency, 4, "健康并发应取最高健康档 4");
        Near(a.SafeConcurrency, 4 * 0.7, "安全并发应为 4 × 0.7");
        Near(a.MeasuredConcurrency, 4, "实测并发应为 4");
        Near(a.ErrorRate, 0, "无失败时错误率应为 0");
        Check(a.LevelSnapshots.Count == 3, "应生成 3 个档位快照");
        var selected = a.LevelSnapshots.Single(s => s.IsSelected);
        Near(selected.Concurrency, 4, "被选中的应是最高健康档");
        AssertAllFinite(a);
    }

    private static void ThrottledLevelExcluded()
    {
        var levels = new[]
        {
            Level(1, planned: 10, success: 10),
            Level(2, planned: 10, success: 8, throttled: 2),
        };
        var a = Build(levels);
        Near(a.HealthyConcurrency, 1, "2 路档被限流，健康并发应回落到 1");
        Near(a.SafeConcurrency, 0.7, "安全并发应为 1 × 0.7");
        var throttled = a.LevelSnapshots.Single(s => Math.Abs(s.Concurrency - 2) < 1e-9);
        Check(!throttled.IsSelected, "被限流的档位不应被选中");
        Check(throttled.Health != "健康", $"被限流档位的健康标签不应是「健康」，实际「{throttled.Health}」");
        AssertAllFinite(a);
    }

    private static void BucketMatchingAndMidpoint()
    {
        var buckets = new[]
        {
            Bucket("8K", 8192, Level(8, planned: 10, success: 10, inputPerRequest: 8192)),
            Bucket("32K", 32768, Level(8, planned: 10, success: 10, inputPerRequest: 32768)),
        };
        // 8K/32K 的几何中点是 16384：落在中点上又没有对应档位时应判为未验证
        var scenarios = new[]
        {
            Scenario("mid", 16384, ttftSlo: 10000),
            Scenario("fit8k", 8192, ttftSlo: 10000),
            Scenario("fit32k", 32000, ttftSlo: 10000),
            Scenario("tooBig", 120000, ttftSlo: 10000),
        };
        var a = Build(Array.Empty<LevelResult>(), buckets, scenarios);
        var caps = a.Scenarios.ToDictionary(c => c.Scenario.Key);

        Check(!caps["mid"].BucketMatched, "几何中点场景应判为未验证");
        Check(caps["fit8k"].BucketMatched && caps["fit8k"].BucketName == "8K",
            $"8192 应匹配 8K 档，实际 matched={caps["fit8k"].BucketMatched} name={caps["fit8k"].BucketName}");
        Check(caps["fit32k"].BucketMatched && caps["fit32k"].BucketName == "32K",
            $"32000 应匹配 32K 档，实际 name={caps["fit32k"].BucketName}");
        Check(!caps["tooBig"].BucketMatched, "超出两倍量级的场景不应硬套档位");
        Check(a.PrimaryScenario != "mid", "未验证场景不应成为主场景");
        AssertAllFinite(a);
    }

    private static void TtftSloBreach()
    {
        var slow = Level(8, planned: 10, success: 10, ttftP95: 5000, inputPerRequest: 8192);
        var a = Build(Array.Empty<LevelResult>(),
            new[] { Bucket("8K", 8192, slow) },
            new[] { Scenario("slo", 8192, ttftSlo: 3000) });
        var cap = a.Scenarios.Single();
        Check(cap.BucketMatched, "同量级应匹配到 8K 档");
        Check(!cap.TtftSloMet, "TTFT P95 5000ms 超过 3000ms 上限，不应达标");
        Check(cap.MaxRegisteredUsers == 0, $"SLO 不达标时不应折算人数，实际 {cap.MaxRegisteredUsers}");
        Near(cap.LowestTtftP95Ms ?? -1, 5000, "应记录最低的 TTFT P95");
        Check(cap.Bottleneck == Loc.T("首 Token SLO", "TTFT SLO"), $"瓶颈应归因为首 Token SLO，实际「{cap.Bottleneck}」");
        AssertAllFinite(a);
    }

    private static void SloLevelSelection()
    {
        var bucket = Bucket("8K", 8192,
            Level(1, planned: 10, success: 10, ttftP95: 500, inputPerRequest: 8192),
            Level(2, planned: 10, success: 10, ttftP95: 900, inputPerRequest: 8192),
            Level(4, planned: 10, success: 10, ttftP95: 9000, inputPerRequest: 8192));
        var a = Build(Array.Empty<LevelResult>(), new[] { bucket }, new[] { Scenario("slo", 8192, ttftSlo: 3000) });
        var cap = a.Scenarios.Single();
        Check(cap.TtftSloMet, "存在合格档时应标为达标");
        Near(cap.SloLevelConcurrency ?? -1, 2, "应选满足 TTFT P95 的最高档 2 路");
        Near(cap.SloSafeConcurrency ?? -1, 2 * 0.7, "SLO 安全并发应为 2 × 0.7");
        Check(cap.MaxRegisteredUsers > 0, "达标场景应能折算可服务人数");
        AssertAllFinite(a);
    }

    private static void ContractOverridesMeasured()
    {
        var levels = new[] { Level(4, planned: 10, success: 10, wallMs: 60000) }; // 成功 RPM = 10
        var measured = Build(levels);
        Near(measured.MeasuredRpm, 10, "实测成功 RPM 应为 10");
        Near(measured.RpmLimit, measured.SafeRpm, "无合同时上限应取实测安全 RPM");
        Near(measured.SafeRpm, 7, "安全 RPM 应为 10 × 0.7");

        var contracted = Build(levels, contractRpm: 1000, contractTpm: 50000, contractConcurrency: 100);
        Near(contracted.RpmLimit, 1000, "合同 RPM 应覆盖实测 RPM");
        Near(contracted.TpmLimit ?? -1, 50000, "合同 TPM 应覆盖实测 TPM");
        Near(contracted.ConcurrencyLimit, Math.Min(100, contracted.SafeConcurrency),
            "合同并发与实测安全并发应取小");
        AssertAllFinite(contracted);
    }

    private static void InputTokenEstimation()
    {
        // 网关把 input_tokens 报成 1/次：不应把 prefill/TPM 压成接近 0
        var level = Level(4, planned: 10, success: 10, inputPerRequest: 1, outputPerRequest: 500);
        var a = ServiceAssessmentService.Build("https://api.example.com/v1", "demo-model", "openai",
            DateTime.Now, new[] { level }, expectedInputTokens: 8192);
        Check(a.InputTokensEstimated, "上报输入远小于负载预期时应触发估算");
        Near(a.AvgInputTokens, 8192, "平均输入应按期望输入 8192 估算");
        Near(a.AvgOutputTokens, 500, "平均输出仍按实测值");
        Check(a.Warning is not null && a.Warning.Length > 0, "估算时应给出提示");
        AssertAllFinite(a);
    }

    private static void IntensityBandsMonotonic()
    {
        var bucket = Bucket("8K", 8192, Level(8, planned: 10, success: 10, inputPerRequest: 8192));
        var a = Build(Array.Empty<LevelResult>(), new[] { bucket }, new[] { Scenario("slo", 8192, ttftSlo: 10000) });
        Check(a.ScenarioBands.Count == 3, "应输出三档使用强度");
        for (var i = 0; i < a.ScenarioBands.Count - 1; i++)
        {
            var lighter = a.ScenarioBands[i];
            var heavier = a.ScenarioBands[i + 1];
            Check(lighter.Factor < heavier.Factor, "强度因子应递增");
            for (var s = 0; s < lighter.Capacities.Count; s++)
            {
                var l = lighter.Capacities[s];
                var h = heavier.Capacities[s];
                Check(l.MaxRegisteredUsers >= h.MaxRegisteredUsers - 1e-9,
                    $"{l.Scenario.Key}: 强度 {lighter.Factor} 的可服务人数({l.MaxRegisteredUsers}) 不应低于 {heavier.Factor}({h.MaxRegisteredUsers})");
            }
        }
        AssertAllFinite(a);
    }

    private static void ParseNumberCases()
    {
        Check(GridSortHelper.ParseNumber("1,000") == 1000, "\"1,000\" 应解析为 1000");
        Check(GridSortHelper.ParseNumber("1,234") == 1234, "\"1,234\" 应解析为 1234");
        Near(GridSortHelper.ParseNumber("99.5%") ?? double.NaN, 99.5, "\"99.5%\" 应解析为 99.5");
        Check(GridSortHelper.ParseNumber("—") is null, "\"—\" 应解析为 null");
        Check(GridSortHelper.ParseNumber("-") is null, "\"-\" 应解析为 null");
        Check(GridSortHelper.ParseNumber(null) is null, "null 应解析为 null");
        Check(GridSortHelper.ParseNumber("") is null, "空串应解析为 null");
        Check(GridSortHelper.ParseNumber("   ") is null, "纯空白应解析为 null");
        Check(GridSortHelper.ParseNumber("abc") is null, "\"abc\" 应解析为 null");
        Check(GridSortHelper.ParseNumber("15/15") == 15, "\"15/15\" 应取第一个数字 15");
        Check(GridSortHelper.ParseNumber("120,000 TPM") == 120000, "\"120,000 TPM\" 应解析为 120000");
        Near(GridSortHelper.ParseNumber("0.33") ?? double.NaN, 0.33, "\"0.33\" 应解析为 0.33");
        Near(GridSortHelper.ParseNumber("-2.5") ?? double.NaN, -2.5, "\"-2.5\" 应解析为 -2.5");
        Near(GridSortHelper.ParseNumber("5.2 s") ?? double.NaN, 5.2, "\"5.2 s\" 带单位应解析为 5.2");
    }

    private static void SortNumberCases()
    {
        var items = new[] { "420", "1450", "—", "760", "86" };
        var asc = GridSortHelper.Sort(items, s => s, true);
        var desc = GridSortHelper.Sort(items, s => s, false);
        Check(string.Join(",", asc) == "86,420,760,1450,—", $"升序结果不符：{string.Join(",", asc)}");
        Check(string.Join(",", desc) == "1450,760,420,86,—", $"降序结果不符：{string.Join(",", desc)}");

        // 无数据（null / 空串 / —）在升降序下都排在最后，且彼此之间保持原相对顺序
        var rows = new (string Name, string? Text)[]
        {
            ("n0", null), ("v10a", "10"), ("dash", "—"), ("v2a", "2"),
            ("empty", ""), ("v10b", "10"), ("v2b", "2"), ("n7", null),
        };
        var ascRows = GridSortHelper.Sort(rows, r => r.Text, true);
        var descRows = GridSortHelper.Sort(rows, r => r.Text, false);
        Check(string.Join(",", ascRows.Select(r => r.Name)) == "v2a,v2b,v10a,v10b,n0,dash,empty,n7",
            $"含 null/空值升序稳定排序不符：{string.Join(",", ascRows.Select(r => r.Name))}");
        Check(string.Join(",", descRows.Select(r => r.Name)) == "v10a,v10b,v2a,v2b,n0,dash,empty,n7",
            $"含 null/空值降序稳定排序不符：{string.Join(",", descRows.Select(r => r.Name))}");
    }

    private static void SortNumberVsStringOrder()
    {
        var items = new[] { "100", "20" };
        var numericAsc = GridSortHelper.Sort(items, s => s, true);
        var stringAsc = items.OrderBy(s => s, StringComparer.Ordinal).ToArray();
        Check(string.Join(",", numericAsc) == "20,100", $"数值升序应为 20,100，实际 {string.Join(",", numericAsc)}");
        Check(string.Join(",", stringAsc) == "100,20", "字符串字典序应把 100 排在 20 前面（对照）");
        Check(!numericAsc.SequenceEqual(stringAsc), "数值排序结果应与字符串字典序不同");
    }

    // ------------------------------------------------------------------ 夹具

    private static ServiceAssessment Build(
        IReadOnlyList<LevelResult> levels,
        IReadOnlyList<AssessmentBucket>? buckets = null,
        IReadOnlyList<CustomerScenario>? scenarios = null,
        double contractRpm = 0, double? contractTpm = null, double? contractConcurrency = null)
        => ServiceAssessmentService.Build(
            "https://api.example.com/v1", "demo-model", "openai", DateTime.Now,
            levels, null, scenarios, 0.7, contractRpm, contractTpm, contractConcurrency,
            1000, 1.0, "日常", "rag", "冷缓存（随机 nonce）", 0, 0.1,
            expectedInputTokens: 0, testLoadName: "", testInputTokens: 0, testMaxTokens: 0,
            buckets: buckets, useBuiltInCache: false);

    private static LevelResult Level(int concurrency, int planned, int success,
        int throttled = 0, int failed = 0, double ttftP95 = 800,
        long inputPerRequest = 8192, long outputPerRequest = 500, double wallMs = 60000,
        double tpsP50 = 40)
        => new()
        {
            Model = "demo-model",
            Mode = "fixed",
            Concurrency = concurrency,
            Rounds = 1,
            Planned = planned,
            Success = success,
            Failed = failed,
            Throttled = throttled,
            WallMs = wallMs,
            InputTokens = inputPerRequest * success,
            OutputTokens = outputPerRequest * success,
            UsageSamples = success,
            Samples = success,
            TtftP50 = ttftP95 * 0.6,
            TtftP90 = ttftP95 * 0.9,
            TtftP95 = ttftP95,
            TpsP50 = tpsP50,
            TpsP95 = tpsP50 * 0.8,
            DurationP50 = ttftP95 + 5000,
            DurationP90 = ttftP95 + 7000,
        };

    private static AssessmentBucket Bucket(string name, int inputTokens, params LevelResult[] levels)
        => new(name, name, inputTokens, 1024, levels, levels.LastOrDefault(), null, null, "", 0, 0, null, null, null);

    private static CustomerScenario Scenario(string key, double inputTokens, double ttftSlo)
        => new(key, key, inputTokens, 500, 10, 2.0, 0.9, 1.5, 12, 0.30, ttftSlo);

    // ------------------------------------------------------------------ 断言

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _pass++;
            Console.WriteLine($"ok   {name}");
        }
        catch (Exception ex)
        {
            Failed.Add($"{name}: {ex.Message}");
            Console.WriteLine($"FAIL {name}: {ex.Message}");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Near(double actual, double expected, string message, double eps = 1e-6)
    {
        if (double.IsNaN(actual) || Math.Abs(actual - expected) > eps)
            throw new Exception($"{message}（期望 {expected}，实际 {actual}）");
    }

    /// <summary>结果对象图里所有 double 必须是有限值（不允许 NaN / ∞ 漏进报告）。</summary>
    private static void AssertAllFinite(object? root)
    {
        Walk(root, "assessment", new HashSet<object>(ReferenceEqualityComparer.Instance));
    }

    private static void Walk(object? value, string path, HashSet<object> visited)
    {
        if (value is null || value is string) return;
        switch (value)
        {
            case double d:
                Check(!double.IsNaN(d) && !double.IsInfinity(d), $"{path} 出现非有限值 {d}");
                return;
            case float f:
                Check(!float.IsNaN(f) && !float.IsInfinity(f), $"{path} 出现非有限值 {f}");
                return;
            case IEnumerable list:
                if (!visited.Add(value)) return;
                var i = 0;
                foreach (var item in list) Walk(item, $"{path}[{i++}]", visited);
                return;
        }
        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is DateTime) return;
        if (type.Namespace is null || !type.Namespace.StartsWith("MultimodalTool", StringComparison.Ordinal)) return;
        if (!visited.Add(value)) return;
        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (prop.GetIndexParameters().Length > 0) continue;
            object? child;
            try { child = prop.GetValue(value); }
            catch { continue; }
            Walk(child, $"{path}.{prop.Name}", visited);
        }
    }
}
