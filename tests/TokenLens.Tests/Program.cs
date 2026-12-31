using System.Collections;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Text.Json;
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
        Run("首字等待要求不达标：场景归因、人数为 0", TtftSloBreach);
        Run("分输入档：体验达标档取满足首字等待要求的最高并发", SloLevelSelection);
        Run("合同配额覆盖实测；合同并发与实测取小", ContractOverridesMeasured);
        Run("429 报错数值解析：中文/英文/响应头", ThrottleLimitParserCases);
        Run("宣称 RPM：手工优先、429 回退，仅展示不影响容量", ClaimedRpmFrom429Response);
        Run("宣称 RPM / TPM 不覆盖实测与合同容量", ClaimedRpmDoesNotOverrideCapacity);
        Run("输入 token 上报为 0/1 时按期望输入估算", InputTokenEstimation);
        Run("三档强度下可服务人数单调递减", IntensityBandsMonotonic);
        Run("表格数值解析：千分位、百分号、单位、横杠与空值", ParseNumberCases);
        Run("表格数值排序：升降序、无数据恒在最后、等值稳定", SortNumberCases);
        Run("表格数值排序：数值序与字符串字典序的差异", SortNumberVsStringOrder);
        Run("低置信输入档：不参与最紧场景判定并给出复测提示", LowConfidenceBucketExcludedFromTightest);
        Run("错误分类：区分 429 限流与 402 额度不足", ErrorClassificationDistinguishesThrottleAndQuota);
        Run("限流细节与偶发复测说明透传至档位快照", ThrottleDetailAndRetryNoteFlowToSnapshot);
        Run("偶发 429 确认复测：复测通过后继续爬坡", SporadicThrottleConfirmedRetryRecovers);
        Run("偶发 429 无复测：停止并记录状态码/Retry-After/响应头细节", ThrottleDetailRecordedWithoutRetry);
        Run("评估报告：低置信与限流细节在 HTML/Markdown 正常渲染", ReportRendersLowConfidenceAndThrottleDetail);
        Run("热缓存：按场景内置命中率从实测命中折算容量", WarmCacheAdjustsToScenarioPreset);
        Run("热缓存：渠道未返回缓存字段时按未命中保守处理并提示", WarmCacheUnverifiedFallsBackToCold);
        Run("热缓存：负载构造的稳定前缀占比接近场景命中率", WarmCachePromptBuilder);
        Run("连接历史：API 与 Key 成对合并去重并限制 10 条", ConnectionHistoryPairsMergeAndLimit);
        Run("连接历史：旧版分开的 API/Key 历史迁移为成对连接", ConnectionHistoryLegacyMigration);
        Run("连接历史：展示文案对 Key 脱敏", ConnectionHistoryDisplayMasksKey);
        Run("服务能力对比：渠道名、端点与输入档规范化", CompareHelpers);
        Run("服务能力对比：排名、使用建议与行内最优标注", CompareRankingAndSuggestions);
        Run("服务能力对比：评估结果 JSON 往返可还原用于对比", CompareJsonRoundTrip);
        Run("负载压测：定时持续模式按实际完成统计", LoadDurationMode);
        Run("负载压测：断点续测跳过已完成档位并回调新档", LoadResumeSkipAndCallback);
        Run("场景回归：默认项只保留功能回归与缓存验证", ScenarioDefaultsRefocused);
        Run("配额边界：不再重复探测突发维度；已完成维度可续跑", QuotaNoBurstAndResumeSeed);
        Run("评估断点：断点 JSON 往返保留档位与配额结果", AssessmentCheckpointRoundTrip);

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
        Check(cap.Bottleneck == Loc.T("首字等待要求", "First-Token Wait Requirement"), $"瓶颈应归因为首字等待要求，实际「{cap.Bottleneck}」");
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

    private static void ThrottleLimitParserCases()
    {
        var zh = ThrottleLimitParser.Parse(
            "HTTP 429 · {\"error\":{\"code\":\"\",\"message\":\"分组 common 已达到每分钟请求数上限 1000 " +
            "(request id: 202612281019321547355208268d9d6MRt5tZeh)\",\"type\":\"cdp_api_error\"}}");
        Near(zh.Rpm ?? -1, 1000, "中文 429 文案应解析 RPM=1000");
        Check(zh.Tpm is null, "中文文案未提 token 时不应解析出 TPM");

        var en = ThrottleLimitParser.Parse(
            "Rate limit reached for requests in organization org-1 on requests per min (RPM): Limit 500, Used 500, Requested 1");
        Near(en.Rpm ?? -1, 500, "英文 OpenAI 风格 429 应解析 RPM=500");

        var hdr = ThrottleLimitParser.Parse(
            "HTTP 429 · x-ratelimit-limit-requests: 1000 · x-ratelimit-remaining-requests: 0 · x-ratelimit-limit-tokens: 2000000");
        Near(hdr.Rpm ?? -1, 1000, "响应头应解析 RPM=1000");
        Near(hdr.Tpm ?? -1, 2000000, "响应头应解析 TPM=2000000");

        var zhTpm = ThrottleLimitParser.Parse("每分钟 token 上限 100000，每分钟请求数上限 1,000");
        Near(zhTpm.Rpm ?? -1, 1000, "带千分位的中文上限应解析 RPM=1000");
        Near(zhTpm.Tpm ?? -1, 100000, "中文 429 应解析 TPM=100000");

        var none = ThrottleLimitParser.Parse("HTTP 429 · too many requests");
        Check(none.Rpm is null && none.Tpm is null, "未明示上限的 429 不应猜测 RPM/TPM");
    }

    private static void ClaimedRpmFrom429Response()
    {
        const string detail = "HTTP 429 · {\"error\":{\"code\":\"\",\"message\":\"分组 common 已达到每分钟请求数上限 1000 " +
                              "(request id: 202612281019321547355208268d9d6MRt5tZeh)\",\"type\":\"cdp_api_error\"}}";
        var primary = new[] { Level(162, planned: 162, success: 162, wallMs: 41514) };
        var hot = Level(243, planned: 243, success: 243, ttftP95: 1200, inputPerRequest: 921,
            outputPerRequest: 512, wallMs: 5400, tpsP50: 118)
            with { UsageSamples = 243 };
        var throttled = Level(364, planned: 364, success: 278, throttled: 86, failed: 86, ttftP95: 1300,
            inputPerRequest: 921, outputPerRequest: 512, wallMs: 5500, tpsP50: 116)
            with { UsageSamples = 278, ThrottleDetail = detail, ErrorSummary = "限流（429）×86" };
        var bucket = new AssessmentBucket("1k", "1K 档", 1024, 512,
            new[] { hot, throttled }, hot, throttled, throttled, "", 170.1, 1000, null, null, null);
        var a = Build(primary, new[] { bucket }, new[] { Scenario("chat", 1024, 1500) });

        Near(a.ClaimedRpm ?? -1, 1000, "手工留空时应从 429 消息中解析宣称值 1000");
        Near(a.RpmLimit, a.SafeRpm, "429 提示值不应覆盖实测有效 RPM 上限");
        Near(a.MeasuredRpm, 234.13, "实测 RPM 仍保留主档实测值", 0.5);
        Check(a.ClaimedRpmSource.Contains("1K 档") && a.ClaimedRpmSource.Contains("429"),
            $"应记录来源档位与 429，实际「{a.ClaimedRpmSource}」");
        Check(a.ClaimedLimitEvidence.Contains("每分钟请求数上限 1000"),
            $"应保留 429 原文摘要，实际「{a.ClaimedLimitEvidence}」");

        var cap = a.Scenarios.Single();
        Near(cap.RpmLimit ?? -1, 243.0 * 60000.0 / 5400.0 * 0.7, "场景 RPM 上限应来自实测安全值，不受 429 提示影响", 0.01);
        Check(cap.Bottleneck == Loc.T("并发", "Concurrency"),
            $"原始实测下 1K 场景瓶颈应为并发，实际「{cap.Bottleneck}」");
        Near(cap.MaxRegisteredUsers, 170.1 / 0.45, "可服务人数应按实测安全并发折算", 0.01);

        var html = ServiceAssessmentReport.Html(a);
        var md = ServiceAssessmentReport.Markdown(a);
        Check(html.Contains("宣称 RPM") && html.Contains("1,000 次/分"),
            "HTML 报告应在结论/当前场景卡中展示宣称 RPM 数值 1,000");
        Check(html.Contains("平台宣称/提示值") && html.Contains("仅对照"),
            "HTML 当前场景卡应展示平台宣称/提示值（仅对照）");
        Check(!html.Contains("宣称 RPM / TPM 与实测对照"), "宣称对照不应再作为独立章节重复出现");
        Check(!html.Contains("硬上限参与"), "HTML 报告不应再把 429 提示写成容量硬上限");
        Check(html.Contains("概念解释与行业参考数据"), "HTML 报告应包含调研来源附录");
        Check(html.Contains("<details class=\"fold\"><summary>概念解释与行业参考数据"),
            "调研来源附录在 HTML 中应默认折叠");
        Check(html.Contains("OpenRouter") && html.Contains("Datadog") &&
              html.Contains("Artificial Analysis") && html.Contains("tokenusage.dev"),
            "HTML 调研附录应列出当前公开来源");
        Check(!html.Contains("WorkBuddy") && !md.Contains("WorkBuddy"), "报告应移除 WorkBuddy 无有效信息的调研结果");
        Check(md.Contains("宣称 RPM") && md.Contains("1,000 次/分"),
            "Markdown 报告应展示宣称 RPM 数值 1,000");
        Check(md.Contains("### 概念解释与行业参考数据"), "Markdown 报告末尾应包含概念解释与行业参考数据");
        Check(html.Contains("达到目标需提升指标") && html.Contains("并发 ") &&
              html.Contains("RPM ") && (html.Contains("TPM ") || html.Contains("✓")),
            "场景容量表应直接列出目标所需指标与数值，并保留 RPM/TPM 英文术语");
        Check(html.Contains("注册 / 活跃 / 并发怎么换算"), "场景容量表下方应包含注册/活跃/并发换算提示");
        Check(ServiceAssessmentService.DefaultScenarios.All(sc => Math.Abs(sc.TargetStreamTps - 60) < 0.01),
            "7 个场景出字速度要求应统一为 60 tok/s");

        int Ix(string text, string part) => text.IndexOf(part, StringComparison.Ordinal);
        Check(Ix(html, "一、一页结论") < Ix(html, "二、实测体验")
              && Ix(html, "二、实测体验") < Ix(html, "三、场景容量与可服务人数")
              && Ix(html, "三、场景容量与可服务人数") < Ix(html, "四、逐档原始数据")
              && Ix(html, "四、逐档原始数据") < Ix(html, "<h2>附录")
              && Ix(html, "<h2>附录") < Ix(html, "<summary>口径、边界与公式")
              && Ix(html, "<summary>口径、边界与公式") < Ix(html, "概念解释与行业参考数据"),
            "HTML 报告章节顺序应为：结论 → 实测体验 → 场景容量 → 逐档原始数据 → 附录（口径/调研）");
        Check(Ix(md, "## 一、一页结论") < Ix(md, "## 二、实测体验")
              && Ix(md, "## 二、实测体验") < Ix(md, "## 三、场景容量与可服务人数")
              && Ix(md, "## 三、场景容量与可服务人数") < Ix(md, "## 四、逐档原始数据")
              && Ix(md, "## 四、逐档原始数据") < Ix(md, "## 附录")
              && Ix(md, "## 附录") < Ix(md, "### 口径、边界与公式")
              && Ix(md, "### 口径、边界与公式") < Ix(md, "### 概念解释与行业参考数据"),
            "Markdown 报告章节顺序应与 HTML 一致");
        Check(!html.Contains("SLO") && !md.Contains("SLO"), "报告不应再出现 SLO 术语");
        Check(!html.Contains("虚报") && !md.Contains("虚报"), "报告不应使用“虚报”等定性措辞");
        Check(html.Contains("四、逐档原始数据") && html.Contains("raw-overview-table"),
            "HTML 原始数据应以紧凑输入档概览表展示");
        var sourceIds = ServiceResearchData.Sources.Select(x => x.Id).ToHashSet();
        Check(ServiceAssessmentService.DefaultScenarios.All(sc => ServiceResearchData.NoteFor(sc.Key) is not null),
            "7 个默认场景都应有体验要求调研依据");
        Check(ServiceResearchData.ScenarioNotes.SelectMany(n => n.SourceIds).All(sourceIds.Contains),
            "场景体验要求引用的来源应全部存在");
        Check(ServiceResearchData.Benchmarks.All(b => sourceIds.Contains(b.SourceId)),
            "行业参考数据引用的来源应全部存在");
        Check(ServiceResearchData.Sources.All(x => x.Url.StartsWith("https://", StringComparison.Ordinal)),
            "调研来源应提供可访问的 https 链接");
        AssertAllFinite(a);
    }

    private static void ClaimedRpmDoesNotOverrideCapacity()
    {
        var level = Level(4, planned: 4, success: 3, throttled: 1, failed: 1) with
        {
            ThrottleDetail = "HTTP 429 · \"message\":\"每分钟请求数上限 1000\"",
        };
        var fallback = Build(new[] { level });
        Near(fallback.ClaimedRpm ?? -1, 1000, "未填时应回退到 429 提示 1000");
        Near(fallback.RpmLimit, fallback.SafeRpm, "回退值不应改变有效 RPM 上限");

        var manual = Build(new[] { level }, claimedRpm: 2000, claimedTpm: 500000);
        Near(manual.ClaimedRpm ?? -1, 2000, "手工填写的宣称 RPM 应优先");
        Near(manual.ClaimedTpm ?? -1, 500000, "手工填写的宣称 TPM 应优先");
        Check(manual.ClaimedRpmSource == Loc.T("手工填写", "Manual entry"), $"来源应为手工填写，实际「{manual.ClaimedRpmSource}」");
        Check(manual.ClaimedTpmSource == Loc.T("手工填写", "Manual entry"), $"来源应为手工填写，实际「{manual.ClaimedTpmSource}」");
        Near(manual.RpmLimit, manual.SafeRpm, "手工宣称值不应改变有效 RPM 上限");
        AssertAllFinite(fallback);
        AssertAllFinite(manual);

        var contracted = Build(new[] { level }, contractRpm: 500);
        Near(contracted.RpmLimit, 500, "合同 RPM 仍为有效上限");
        Near(contracted.ClaimedRpm ?? -1, 1000, "合同存在时仍记录宣称值");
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

    private static void LowConfidenceBucketExcludedFromTightest()
    {
        var low = Bucket("8K", 8192, Level(6, planned: 10, success: 10, inputPerRequest: 8192, ttftP95: 500))
            with { LowConfidence = true, ConfidenceNote = "小样本偶发 429" };
        var trusted = Bucket("32K", 32000, Level(4, planned: 10, success: 10, inputPerRequest: 32000, ttftP95: 500));
        var scenarios = new[]
        {
            Scenario("office", 8192, ttftSlo: 2000),
            Scenario("coding", 32000, ttftSlo: 5000),
        };
        var a = Build(Array.Empty<LevelResult>(), new[] { low, trusted }, scenarios);
        var caps = a.Scenarios.ToDictionary(c => c.Scenario.Key);
        Check(caps["office"].LowConfidence, "匹配低置信输入档的场景应标记低置信");
        Check(!caps["coding"].LowConfidence, "匹配可信输入档的场景不应标记低置信");
        Check(a.PrimaryScenario == "coding", $"低置信场景不应成为最紧场景，实际 {a.PrimaryScenario}");
        Check(a.Headline.Contains("低置信"), $"结论摘要应提示低置信场景，实际「{a.Headline}」");
        Check(a.Warning is not null && a.Warning.Contains("低置信"), "警告应包含低置信场景说明与复测建议");
        AssertAllFinite(a);
    }

    private static void ErrorClassificationDistinguishesThrottleAndQuota()
    {
        Check(ApiClient.ClassifyError("HTTP 429: too many requests", 429) == "限流（429）", "429 状态码应归为限流（429）");
        Check(ApiClient.ClassifyError("HTTP 402: insufficient balance", 402) == "额度不足（402）", "402 状态码应归为额度不足（402）");
        Check(ApiClient.ClassifyError("HTTP 429: rate limit exceeded", null) == "限流（429）", "错误文本含 429 应归为限流（429）");
        Check(ApiClient.ClassifyError("HTTP 402: quota exceeded", null) == "额度不足（402）", "错误文本含 402/quota 应归为额度不足（402）");
        Check(ApiClient.ClassifyError("HTTP 401: invalid api key", 401) == "鉴权失败", "401 仍应归为鉴权失败");
        Check(ApiClient.ClassifyError("HTTP 500: server error", 500) == "服务端错误", "5xx 仍应归为服务端错误");
    }

    private static void ThrottleDetailAndRetryNoteFlowToSnapshot()
    {
        var level = Level(9, planned: 9, success: 9) with
        {
            ThrottleDetail = "HTTP 429 · Retry-After 3s · x-ratelimit-remaining-requests=0 · too many requests",
            RetryNote = "首测并发 9 路偶发 429×3，等待 3 秒后复测通过，结果按复测计",
        };
        var a = Build(new[] { level });
        var snap = a.LevelSnapshots.Single();
        Check(snap.ThrottleDetail.Contains("Retry-After 3s"), "限流响应头细节应进入档位快照");
        Check(snap.RetryNote.Contains("复测通过"), "偶发复测说明应进入档位快照");
        AssertAllFinite(a);
    }

    private static void WarmCacheAdjustsToScenarioPreset()
    {
        const long inputPerRequest = 32768;
        const int success = 4;
        var level = Level(4, planned: success, success: success, ttftP95: 800, inputPerRequest: inputPerRequest) with
        {
            CachedTokens = (long)(inputPerRequest * success * 0.80),
            CacheUsageSamples = success,
        };
        var bucket = Bucket("32K", 32768, level);
        var scenario = new CustomerScenario("coding", "coding", 32768, 500, 10, 2.0, 0.9, 1.5, 12, 0.60, 5000);
        var cold = Build(new[] { level }, new[] { bucket }, new[] { scenario });
        var warm = Build(new[] { level }, new[] { bucket }, new[] { scenario }, warmCache: true);
        var coldCap = cold.Scenarios.Single(s => s.Scenario.Key == "coding");
        var warmCap = warm.Scenarios.Single(s => s.Scenario.Key == "coding");
        Near(warmCap.CacheHitRatePreset ?? -1, 0.60, "热缓存场景内置命中率应记录为 60%");
        Near(warmCap.CacheHitRateMeasured ?? -1, 0.80, "实测缓存读取占比应为 80%", 1e-4);
        Check(warm.WarmCache && !cold.WarmCache, "WarmCache 标记应区分两种口径");
        Check(warmCap.PrefillLimit is > 0 && coldCap.PrefillLimit is > 0, "两种口径都应有 prefill 上限");
        var mMeasured = (1 - 0.80) + 0.80 * 0.1;
        var mScenario = (1 - 0.60) + 0.60 * 0.1;
        Near(warmCap.PrefillLimit!.Value, coldCap.PrefillLimit!.Value * mMeasured / mScenario,
            "容量应从实测 80% 命中折算到场景 60% 命中", 5);
        Check(Math.Abs(ServiceAssessmentService.DefaultCacheHitRate("agent") - 0.85) < 1e-9,
            "Agent 内置命中率应为 85%");
        Near(ServiceAssessmentService.WarmCacheHitRateForBucket("32k"), 0.80,
            "32K 档测试命中率应取编码助手 75% 与 Agent 85% 的平均 80%");
    }

    private static void WarmCacheUnverifiedFallsBackToCold()
    {
        const long inputPerRequest = 32768;
        const int success = 4;
        var level = Level(4, planned: success, success: success, ttftP95: 800, inputPerRequest: inputPerRequest);
        var bucket = Bucket("32K", 32768, level);
        var scenario = new CustomerScenario("coding", "coding", 32768, 500, 10, 2.0, 0.9, 1.5, 12, 0.75, 5000);
        var cold = Build(new[] { level }, new[] { bucket }, new[] { scenario });
        var warm = Build(new[] { level }, new[] { bucket }, new[] { scenario }, warmCache: true);
        var warmCap = warm.Scenarios.Single(s => s.Scenario.Key == "coding");
        Check(warmCap.CacheHitRateMeasured is null, "未返回缓存字段时实测占比应为 null");
        Near(warmCap.PrefillLimit ?? -1, cold.Scenarios.Single(s => s.Scenario.Key == "coding").PrefillLimit ?? -2,
            "未返回缓存字段时不应凭空放大 prefill 容量");
        Check(warm.Warning.Contains("未返回缓存"), $"应提示未返回缓存字段，实际「{warm.Warning}」");
        var html = ServiceAssessmentReport.Html(warm);
        var md = ServiceAssessmentReport.Markdown(warm);
        Check(html.Contains("热缓存命中率") && md.Contains("热缓存命中率"), "报告应包含热缓存命中率对照表");
        Check(html.Contains("未返回缓存字段") && md.Contains("未返回缓存字段"), "报告应标注渠道未返回缓存字段");
    }

    private static void WarmCachePromptBuilder()
    {
        var noSystem = StressService.BuildCachedInputPrompt(32000, null, null, 0.80);
        Check(noSystem.Prefix.Length > 0 && noSystem.Tail.Length > 0, "应同时生成稳定前缀与变化尾部");
        Check(noSystem.Tail.Contains("【任务】"), "尾部应包含任务指令");
        var prefixShare = noSystem.Prefix.Length / (double)(noSystem.Prefix.Length + noSystem.Tail.Length);
        Check(prefixShare is > 0.75 and < 0.85, $"无 system 时前缀字符占比应约 80%，实际 {prefixShare:P1}");

        var system = new string('系', 300);
        var withSystem = StressService.BuildCachedInputPrompt(32000, null, system, 0.85);
        var totalChars = system.Length + withSystem.Prefix.Length + withSystem.Tail.Length;
        var cachedShare = (system.Length + withSystem.Prefix.Length) / (double)totalChars;
        Check(cachedShare is > 0.80 and < 0.90, $"含 system 时应计入 system 提示词后约 85%，实际 {cachedShare:P1}");

        var cold = StressService.BuildInputPrompt(32000);
        Check(Math.Abs((noSystem.Prefix.Length + noSystem.Tail.Length) - cold.Length) < 200,
            "热缓存负载总长度应与冷缓存负载保持同一量级");
    }

    private static void ConnectionHistoryPairsMergeAndLimit()
    {
        var history = new List<ConnectionHistoryEntry>
        {
            new() { Gateway = "https://a.example.com/v1", ApiKey = "key-a", Protocol = "anthropic" },
            new() { Gateway = "https://b.example.com/v1", ApiKey = "key-b", Protocol = "openai" },
            new() { Gateway = "https://a.example.com/v1", ApiKey = "key-a-other", Protocol = "" },
        };
        var merged = ConnectionHistoryHelper.Merge(history,
            new ConnectionHistoryEntry { Gateway = " https://B.example.com/v1 ", ApiKey = "key-b", Protocol = "auto" });
        Check(merged.Count == 3, $"相同（网关+Key）应去重，实际 {merged.Count} 条");
        Check(merged[0].Gateway == "https://B.example.com/v1" && merged[0].ApiKey == "key-b" && merged[0].Protocol == "auto",
            "当前连接应排在最前并更新协议");
        Check(merged.Count(e => e.Gateway == "https://a.example.com/v1") == 2,
            "同一网关搭配不同 Key 应各保留一条");
        Check(merged.Any(e => e.Gateway == "https://a.example.com/v1" && e.ApiKey == "key-a-other" && e.Protocol == "openai"),
            "空协议应归一化为 openai");

        Check(ConnectionHistoryHelper.Merge(history, new ConnectionHistoryEntry { Gateway = "x", ApiKey = "" }).Count == 3,
            "缺少 Key 的当前连接不应写入历史");

        var many = Enumerable.Range(0, 15)
            .Select(i => new ConnectionHistoryEntry { Gateway = $"https://e{i}.example.com/v1", ApiKey = $"k{i}" });
        var limited = ConnectionHistoryHelper.Merge(many, null);
        Check(limited.Count == ConnectionHistoryHelper.MaxItems, $"历史最多保留 10 条，实际 {limited.Count}");
        Check(limited[0].ApiKey == "k0", "截断时应保留最前面的 10 条");
    }

    private static void ConnectionHistoryLegacyMigration()
    {
        var migrated = ConnectionHistoryHelper.Migrate(
            new[] { "https://old1.example.com/v1", "https://old2.example.com/v1", "https://old3.example.com/v1" },
            new[] { "legacy-key-1", "legacy-key-2" },
            "https://current.example.com/v1", "current-key", "anthropic");
        Check(migrated.Count == 3, $"应按顺序配对出 3 条（当前 + 2 条旧历史），实际 {migrated.Count}");
        Check(migrated[0].Gateway == "https://current.example.com/v1" && migrated[0].ApiKey == "current-key" &&
              migrated[0].Protocol == "anthropic", "当前连接应置顶并保留协议");
        Check(migrated[1].Gateway == "https://old1.example.com/v1" && migrated[1].ApiKey == "legacy-key-1",
            "旧网关与旧 Key 应按相同顺序配对");
        Check(migrated[2].Gateway == "https://old2.example.com/v1" && migrated[2].ApiKey == "legacy-key-2",
            "第二条旧历史应成对保留");
        Check(migrated.All(e => !string.IsNullOrWhiteSpace(e.ApiKey)), "迁移结果不应出现缺 Key 的半条记录");

        var currentDuplicated = ConnectionHistoryHelper.Migrate(
            new[] { "https://current.example.com/v1" }, new[] { "current-key" },
            "https://current.example.com/v1", "current-key", "openai");
        Check(currentDuplicated.Count == 1, "当前连接与旧历史重复时不应产生两条");
    }

    private static void ConnectionHistoryDisplayMasksKey()
    {
        var longKey = "sk-1234567890abcdef";
        var text = ConnectionHistoryHelper.Display(new ConnectionHistoryEntry
        {
            Gateway = "https://api.example.com/v1", ApiKey = longKey,
        });
        Check(text.Contains("https://api.example.com/v1"), "展示应包含 Base URL");
        Check(text.Contains("sk-1") && text.Contains("cdef"), "展示应保留 Key 首尾 4 位");
        Check(!text.Contains(longKey), "展示不应出现完整 Key");
        var shortText = ConnectionHistoryHelper.MaskKey("abc");
        Check(!shortText.Contains("abc") || shortText.StartsWith("••••"), "短 Key 也应脱敏展示");
    }

    private static void ReportRendersLowConfidenceAndThrottleDetail()
    {
        var bad = Level(9, planned: 9, success: 6, throttled: 3, failed: 3, inputPerRequest: 8192) with
        {
            ErrorSummary = "限流（429）×3",
            ThrottleDetail = "HTTP 429 · Retry-After 2s · x-ratelimit-remaining-requests=0",
        };
        var low = Bucket("8K", 8192, Level(6, planned: 6, success: 6, inputPerRequest: 8192, ttftP95: 500), bad)
            with { LowConfidence = true, ConfidenceNote = "小样本偶发 429，建议复测" };
        var trusted = Bucket("32K", 32000, Level(4, planned: 4, success: 4, inputPerRequest: 32000, ttftP95: 500));
        var a = Build(Array.Empty<LevelResult>(), new[] { low, trusted },
            new[] { Scenario("office", 8192, ttftSlo: 2000), Scenario("coding", 32000, ttftSlo: 5000) });
        var html = ServiceAssessmentReport.Html(a);
        var md = ServiceAssessmentReport.Markdown(a);
        Check(html.Contains("低置信"), "HTML 报告应包含低置信标记");
        Check(html.Contains("Retry-After 2s"), "HTML 报告应展示限流响应头细节");
        Check(html.Contains("x-ratelimit-remaining-requests=0"), "HTML 报告应展示限流响应头");
        Check(md.Contains("低置信"), "Markdown 报告应包含低置信标记");
        Check(md.Contains("Retry-After 2s"), "Markdown 报告应展示限流细节");
    }

    private static void SporadicThrottleConfirmedRetryRecovers()
    {
        var previousRoute = ApiClient.RouteMode;
        ApiClient.RouteMode = "direct";
        try
        {
            // 阶梯 1,2,3,4,6 共 16 个请求全成功；首个 9 路档的前 3 个请求被 429 拒绝，其余成功；
            // 冷却复测的 9 路档应全部成功，并继续跑到 12 路。
            using var server = new MockLlmServer(index => index is >= 16 and <= 18);
            var outcome = RunLadder(server, confirmSporadic: true);
            var level9 = outcome.Levels.Single(l => l.Concurrency == 9);
            Check(outcome.Levels.Any(l => l.Concurrency == 12), "复测通过后应继续跑到 12 路档");
            Check(level9.Success == 9 && level9.Failed == 0 && level9.Throttled == 0,
                $"复测通过后 9 路档应按复测结果记为全成功，实际 {level9.Success}/{level9.Planned} 429={level9.Throttled}");
            Check(level9.RetryNote.Contains("复测通过"), $"应记录复测通过说明，实际「{level9.RetryNote}」");
            Check(outcome.StopReason.Length == 0, $"复测恢复后不应有停止原因，实际「{outcome.StopReason}」");
        }
        finally { ApiClient.RouteMode = previousRoute; }
    }

    private static void ThrottleDetailRecordedWithoutRetry()
    {
        var previousRoute = ApiClient.RouteMode;
        ApiClient.RouteMode = "direct";
        try
        {
            using var server = new MockLlmServer(index => index is >= 16 and <= 18);
            var outcome = RunLadder(server, confirmSporadic: false);
            Check(!outcome.Levels.Any(l => l.Concurrency == 12), "不确认复测时应在 9 路失败后停止，不再测 12 路");
            var level9 = outcome.Levels.Single(l => l.Concurrency == 9);
            Check(level9.Success == 6 && level9.Throttled == 3,
                $"9 路档应为 6 成功 3 个 429，实际 success={level9.Success} throttled={level9.Throttled}");
            Check(level9.ErrorSummary.Contains("限流（429）"), $"错误摘要应区分限流（429），实际「{level9.ErrorSummary}」");
            Check(level9.ThrottleDetail.Contains("HTTP 429") &&
                  level9.ThrottleDetail.Contains("Retry-After 2s") &&
                  level9.ThrottleDetail.Contains("x-ratelimit-remaining-requests=0"),
                $"应记录状态码/Retry-After/限流响应头，实际「{level9.ThrottleDetail}」");
            Check(outcome.StopReason.Contains("429 3 次"), $"停止原因应说明 429 次数，实际「{outcome.StopReason}」");
        }
        finally { ApiClient.RouteMode = previousRoute; }
    }

    private static void LoadDurationMode()
    {
        var previousRoute = ApiClient.RouteMode;
        ApiClient.RouteMode = "direct";
        try
        {
            using var server = new MockLlmServer(_ => false);
            var outcome = ConcurrencyService.RunAsync(
                $"http://127.0.0.1:{server.Port}/v1", "test-key", new[] { "demo-model" }, "openai",
                new LoadOptions
                {
                    Mode = LoadMode.Duration,
                    Concurrency = 2,
                    Rounds = 1,
                    DurationSeconds = 0.8,
                    TimeoutSeconds = 10,
                    RandomizePrompt = false,
                },
                false, "hi", "", 16, null, CancellationToken.None).GetAwaiter().GetResult();
            Check(outcome.Levels.Count == 1, $"定时持续应只生成一个档位，实际 {outcome.Levels.Count}");
            var level = outcome.Levels[0];
            Check(level.Planned > 0 && level.Success == level.Planned,
                $"定时持续应产生成功请求，实际 {level.Success}/{level.Planned}");
            Check(level.WallMs >= 700, $"定时持续 0.8s 的墙钟应接近设定时长，实际 {level.WallMs:0}ms");
            Check(level.Mode.Contains("定时持续", StringComparison.Ordinal), $"模式名应为定时持续，实际「{level.Mode}」");
        }
        finally { ApiClient.RouteMode = previousRoute; }
    }

    private static void LoadResumeSkipAndCallback()
    {
        var previousRoute = ApiClient.RouteMode;
        ApiClient.RouteMode = "direct";
        try
        {
            using var server = new MockLlmServer(_ => false);
            var prior = new LevelResult
            {
                Concurrency = 1, Planned = 1, Success = 1, WallMs = 1000, Samples = 1,
                TtftP50 = 100, TtftP95 = 100, TpsP50 = 50,
            };
            var seen = new List<int>();
            var outcome = ConcurrencyService.RunAsync(
                $"http://127.0.0.1:{server.Port}/v1", "test-key", new[] { "demo-model" }, "openai",
                new LoadOptions
                {
                    Mode = LoadMode.Ladder, Concurrency = 4, Rounds = 1, RampFactor = 1.5,
                    StartConcurrency = 1, AutoStop = false, TimeoutSeconds = 10, RandomizePrompt = false,
                },
                false, "hi", "", 16, null, CancellationToken.None,
                ladderOverride: new[] { 1, 2, 4 }, skipLevels: 1,
                priorLevels: new[] { prior },
                levelCompleted: (_, result) => seen.Add(result.Concurrency)).GetAwaiter().GetResult();
            Check(outcome.Levels.Select(l => l.Concurrency).SequenceEqual(new[] { 2, 4 }),
                $"续测应只运行未完成的 2、4 路，实际 {string.Join(",", outcome.Levels.Select(l => l.Concurrency))}");
            Check(seen.SequenceEqual(new[] { 2, 4 }), $"逐档完成回调应依次为 2、4，实际 {string.Join(",", seen)}");
        }
        finally { ApiClient.RouteMode = previousRoute; }
    }

    private static void ScenarioDefaultsRefocused()
    {
        var keys = StressService.DefaultScenarios().Select(s => s.Key).ToList();
        Check(keys.All(k => !k.StartsWith("l2_", StringComparison.Ordinal)
                            && k != "b1_sustained" && k != "b2_peak"),
            $"场景回归不应再包含 L2 或定时容量 B1/B2，实际 {string.Join(",", keys)}");
        Check(keys.SequenceEqual(new[] { "case_dialog", "case_business_template", "cache_hit_verify" }),
            $"场景回归默认只应保留综合对话流、业务长文本模板与缓存命中验证，实际 {string.Join(",", keys)}");
        var baseScenario = StressService.DefaultScenarios().Single(s => s.Key == "cache_hit_verify");
        var history = StressService.WithCacheMode(baseScenario, CacheMode.SameHistory);
        Check(history.CacheMode == CacheMode.SameHistory && StressService.BuildCacheMessages(history, 0).Count >= 4,
            "缓存命中验证切换到「带历史多轮」后应带多轮消息");
        Check(baseScenario.CacheMode == CacheMode.Identical, "WithCacheMode 不应修改原场景对象");
    }

    private static void QuotaNoBurstAndResumeSeed()
    {
        var dimensions = Enum.GetValues<QuotaDimension>()
            .Count(d => d != QuotaDimension.None && d != QuotaDimension.All && (QuotaDimension.All & d) != 0);
        Check(dimensions == 5, $"配额维度应为 5 个（不再含独立突发维度），实际 {dimensions}");
        var prior = new[]
        {
            new QuotaDimensionResult
            {
                Dimension = QuotaDimension.Rpm, LastSuccessValue = 100, First429Value = 200,
                Behavior = QuotaThrottleBehavior.HardReject,
            },
        };
        var outcome = QuotaService.RunAsync("http://127.0.0.1:1/v1", "k", "m", "openai",
            new QuotaOptions { Dimensions = QuotaDimension.Rpm }, null, default,
            priorResults: prior, priorTotalRequests: 10).GetAwaiter().GetResult();
        Check(outcome.Results.Count == 1 && outcome.TotalRequests == 10,
            $"已完成维度应直接复用、不再发请求：results={outcome.Results.Count} requests={outcome.TotalRequests}");
        Near(outcome.SafeEnvelope.RecommendedRpm ?? -1, 70, "建议安全值应为最后成功 × 0.7");
    }

    private static void AssessmentCheckpointRoundTrip()
    {
        var cp = new AssessmentCheckpoint
        {
            Id = "cp-test", BaseUrl = "https://api.example.com/v1", Model = "demo-model",
            Protocol = "openai", StartedAt = new DateTime(2026, 12, 31, 10, 0, 0),
            TargetUsers = 100, WarmCache = true, MaxConcurrency = 64, RampFactor = 1.5,
            StopPolicy = "Sustained", IncludeQuota = true, ProfileKey = "standard_1k",
            Buckets = new List<AssessmentCheckpointBucket>
            {
                new()
                {
                    Key = "1k", Name = "1K 档", ProfileKey = "standard_1k", Completed = false,
                    Levels = new List<LevelResult>
                    {
                        new() { Concurrency = 1, Planned = 1, Success = 1, WallMs = 1000, Samples = 1, TtftP95 = 100, TpsP50 = 50 },
                    },
                },
            },
            Quota = new AssessmentCheckpointQuota
            {
                TotalRequests = 12,
                CompletedDimensions = new List<QuotaDimensionResult>
                {
                    new() { Dimension = QuotaDimension.Rpm, LastSuccessValue = 10, First429Value = 20 },
                },
            },
        };
        var json = JsonSerializer.Serialize(cp);
        var back = JsonSerializer.Deserialize<AssessmentCheckpoint>(json)!;
        Check(back.Model == cp.Model && back.WarmCache && back.MaxConcurrency == 64,
            "断点基础配置应完整保留");
        Check(back.Buckets.Count == 1 && back.Buckets[0].Levels.Count == 1 && back.Buckets[0].Levels[0].Success == 1,
            "断点应保留已完成并发档结果");
        Check(back.Quota?.CompletedDimensions.Count == 1 && back.Quota.TotalRequests == 12,
            "断点应保留已完成配额维度与累计请求数");
        Check(typeof(AssessmentCheckpoint).GetProperties().All(p => !p.Name.Contains("ApiKey", StringComparison.OrdinalIgnoreCase)),
            "断点模型不应包含 API Key 字段");
    }

    private static LoadOutcome RunLadder(MockLlmServer server, bool confirmSporadic)
        => ConcurrencyService.RunAsync(
            $"http://127.0.0.1:{server.Port}/v1", "test-key", new[] { "demo-model" }, "openai",
            new LoadOptions
            {
                Mode = LoadMode.Ladder,
                Concurrency = 12,
                Rounds = 1,
                RampFactor = 1.5,
                StartConcurrency = 1,
                AutoStop = true,
                StopPolicy = StopPolicy.Sustained,
                TimeoutSeconds = 20,
                RandomizePrompt = false,
                ConfirmSporadicThrottle = confirmSporadic,
                ConfirmRetryDelayMs = 200,
            },
            false, "hi", "", 16, null, CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>本地最小 OpenAI 流式接口：按请求序号决定返回 429 或 SSE 成功响应。</summary>
    private sealed class MockLlmServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly Func<int, bool> _shouldThrottle;
        private int _served;

        public MockLlmServer(Func<int, bool> shouldThrottle)
        {
            _shouldThrottle = shouldThrottle;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            _ = Task.Run(AcceptLoopAsync);
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(_cts.Token); }
                catch { break; }
                _ = Task.Run(() => HandleAsync(client));
            }
        }

        private async Task HandleAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    var stream = client.GetStream();
                    var buffer = new byte[8192];
                    using var received = new MemoryStream();
                    var headerEnd = -1;
                    var contentLength = 0;
                    while (true)
                    {
                        var n = await stream.ReadAsync(buffer, _cts.Token);
                        if (n <= 0) return;
                        received.Write(buffer, 0, n);
                        var raw = received.GetBuffer();
                        var total = (int)received.Length;
                        if (headerEnd < 0)
                        {
                            headerEnd = FindHeaderEnd(raw, total);
                            if (headerEnd >= 0)
                            {
                                var headerText = Encoding.ASCII.GetString(raw, 0, headerEnd);
                                foreach (var line in headerText.Split("\r\n"))
                                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                                        int.TryParse(line[15..].Trim(), out contentLength);
                            }
                        }
                        if (headerEnd >= 0 && total - (headerEnd + 4) >= contentLength) break;
                    }

                    var index = Interlocked.Increment(ref _served) - 1;
                    string response;
                    if (_shouldThrottle(index))
                    {
                        const string body = "{\"error\":{\"message\":\"Rate limit reached\",\"type\":\"rate_limit_error\"}}";
                        response = "HTTP/1.1 429 Too Many Requests\r\nContent-Type: application/json\r\n" +
                                   "Retry-After: 2\r\nx-ratelimit-remaining-requests: 0\r\n" +
                                   $"Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}";
                    }
                    else
                    {
                        const string chunk =
                            "data: {\"choices\":[{\"delta\":{\"content\":\"OK\"},\"finish_reason\":\"stop\"}]," +
                            "\"usage\":{\"prompt_tokens\":900,\"completion_tokens\":1}}\n\n" +
                            "data: [DONE]\n\n";
                        response = "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\n" +
                                   $"Connection: close\r\n\r\n{chunk}";
                    }
                    var bytes = Encoding.UTF8.GetBytes(response);
                    await stream.WriteAsync(bytes, _cts.Token);
                    await stream.FlushAsync();
                }
                catch { /* 测试连接中断忽略 */ }
            }
        }

        private static int FindHeaderEnd(byte[] raw, int length)
        {
            for (var i = 0; i + 3 < length; i++)
                if (raw[i] == '\r' && raw[i + 1] == '\n' && raw[i + 2] == '\r' && raw[i + 3] == '\n')
                    return i;
            return -1;
        }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
            _cts.Dispose();
        }
    }

    // ------------------------------------------------------------------ 夹具

    private static ServiceAssessment Build(
        IReadOnlyList<LevelResult> levels,
        IReadOnlyList<AssessmentBucket>? buckets = null,
        IReadOnlyList<CustomerScenario>? scenarios = null,
        double contractRpm = 0, double? contractTpm = null, double? contractConcurrency = null,
        double claimedRpm = 0, double? claimedTpm = null, bool warmCache = false)
        => ServiceAssessmentService.Build(
            "https://api.example.com/v1", "demo-model", "openai", DateTime.Now,
            levels, null, scenarios, 0.7, contractRpm, contractTpm, contractConcurrency,
            1000, 1.0, "日常", "rag",
            warmCache ? "热缓存（场景内置命中率）" : "冷缓存（不开启缓存）", 0, 0.1,
            expectedInputTokens: 0, testLoadName: "", testInputTokens: 0, testMaxTokens: 0,
            buckets: buckets, useBuiltInCache: false, claimedRpm: claimedRpm, claimedTpm: claimedTpm,
            warmCache: warmCache);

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

    // ------------------------------------------------------------------ 服务能力对比

    private static void CompareHelpers()
    {
        Check(ServiceAssessmentCompare.DefaultChannelName("https://tp-api.chinadatapay.com:8000/v1") == "tp-api.chinadatapay.com",
            "渠道缺省名应取端点主机名");
        Check(ServiceAssessmentCompare.DefaultChannelName("https://gclrouter.com/v1/") == "gclrouter.com",
            "渠道缺省名不应带路径与末尾斜杠");
        Check(ServiceAssessmentCompare.StripEndpointScheme("https://gclrouter.com/v1") == "gclrouter.com/v1",
            "端点展示应去掉协议");
        Check(ServiceAssessmentCompare.TierKeyForInputTokens(1000) == "1k", "1000 token 应匹配 1K 档");
        Check(ServiceAssessmentCompare.TierKeyForInputTokens(64000) == "32k", "64000 token 应匹配 32K 档");
        Check(ServiceAssessmentCompare.TierKeyForInputTokens(128000) == "128k", "128000 token 应匹配 128K 档");
        Check(ServiceAssessmentCompare.ScenarioDisplayName("chat", "Lightweight Support") == "轻量客服",
            "场景名应按 key 取当前语言内置名");
    }

    private static ServiceAssessment CompareAssessment(string model, double baseRpm,
        double chat, double office, double rag, double coding, double agent, double longdoc)
    {
        var baseline = Build(Array.Empty<LevelResult>());
        LevelResult MakeLevel(int inputTokens)
            => Level(10, planned: (int)baseRpm, success: (int)baseRpm, wallMs: 60000,
                ttftP95: 500, inputPerRequest: inputTokens, outputPerRequest: 500, tpsP50: 100);
        var buckets = new[]
        {
            Bucket("1K", 1024, MakeLevel(1024)),
            Bucket("8K", 8192, MakeLevel(8192)),
            Bucket("16K", 16384, MakeLevel(16384)),
            Bucket("32K", 32768, MakeLevel(32768)),
        };
        var users = new Dictionary<string, double>
        {
            ["chat"] = chat, ["office"] = office, ["rag"] = rag,
            ["coding"] = coding, ["agent"] = agent, ["longdoc"] = longdoc,
        };
        var caps = baseline.Scenarios.Select(c =>
        {
            var key = c.Scenario.Key;
            var matched = key != "repo";
            return c with
            {
                MaxRegisteredUsers = users.TryGetValue(key, out var u) ? u : 0,
                MaxActiveUsers = users.TryGetValue(key, out var ua) ? ua * 0.9 : 0,
                BucketMatched = matched,
                TtftSloMet = matched,
                LowConfidence = false,
                BucketName = key switch { "chat" => "1K 档", "office" => "8K 档", "rag" => "16K 档", "repo" => "", _ => "32K 档" },
                BucketInputTokens = key switch { "chat" => 1024, "office" => 8192, "rag" => 16384, "repo" => 0, _ => 32768 },
                SloLevelConcurrency = matched ? 10 : null,
            };
        }).ToList();
        return baseline with
        {
            Model = model,
            Endpoint = "https://api.example.com/v1",
            Scenarios = caps,
            ScenarioBands = new[] { new ScenarioBand("日常 1.0×", 1.0, caps) },
            Buckets = buckets,
        };
    }

    private static void CompareRankingAndSuggestions()
    {
        var at = new DateTime(2026, 12, 30, 10, 0, 0);
        CompareInput Input(string id, string channel, ServiceAssessment a)
            => new(id, channel, a.Model, a.Endpoint, at, "", a);
        var inputs = new[]
        {
            Input("a", "渠道甲", CompareAssessment("model-a", 300, 378, 224, 336, 112, 168, 1260)),
            Input("b", "渠道乙", CompareAssessment("model-b", 200, 378, 224, 336, 112, 168, 840)),
            Input("c", "渠道丙", CompareAssessment("model-c", 150, 378, 224, 336, 56, 49, 200)),
            Input("d", "渠道丁", CompareAssessment("model-d", 100, 30, 30, 30, 30, 30, 120)),
            Input("e", "渠道戊", CompareAssessment("model-e", 50, 10, 10, 10, 10, 10, 10)),
        };

        var metrics = ServiceAssessmentCompare.Analyze(inputs, 100);
        Check(metrics.Select(m => m.Input.Channel).SequenceEqual(new[] { "渠道甲", "渠道乙", "渠道丙", "渠道丁", "渠道戊" }),
            "应按综合性能排成 甲 > 乙 > 丙 > 丁 > 戊");
        Check(metrics.Select(m => m.Rank).SequenceEqual(new[] { 1, 2, 3, 4, 5 }), "排名应为 1..5");
        Check(metrics[0].CoveragePass == 6 && metrics[1].CoveragePass == 6
              && metrics[2].CoveragePass == 4 && metrics[3].CoveragePass == 1 && metrics[4].CoveragePass == 0,
            "达标场景数应为 6/6/4/1/0");
        Check(metrics[0].Suggestion == "主力", $"第 1 名且全部达标应为主力，实际「{metrics[0].Suggestion}」");
        Check(metrics[1].Suggestion == "主力 · 备选", $"第 2 名且全部达标应为主力 · 备选，实际「{metrics[1].Suggestion}」");
        Check(metrics[2].Suggestion == "小规模使用", $"4/6 应为小规模使用，实际「{metrics[2].Suggestion}」");
        Check(metrics[3].Suggestion == "小规模使用（观察）", $"1/6 应为小规模使用（观察），实际「{metrics[3].Suggestion}」");
        Check(metrics[4].Suggestion == "内部测试", $"0/6 应为内部测试，实际「{metrics[4].Suggestion}」");
        Near(metrics[0].ExperienceRpm?.Rpm ?? -1, 300, "体验最佳 RPM 应取体验达标档的最大成功 RPM");
        Near(metrics[0].ExtremeRpm?.SuccessRpm ?? -1, 300, "极限 RPM 应取全部已测档位最大值");

        var html = ServiceAssessmentCompareReport.Html(inputs, 100, new DateTime(2026, 12, 30));
        Check(html.Contains("综合排名 1", StringComparison.Ordinal), "报告应包含综合排名列头");
        Check(html.Contains("渠道甲", StringComparison.Ordinal), "报告应包含渠道名称");
        Check(html.Contains("主力", StringComparison.Ordinal) && html.Contains("小规模使用", StringComparison.Ordinal),
            "报告应包含使用建议标签");
        Check(html.Contains("6 / 6", StringComparison.Ordinal) && html.Contains("仅 长文档审阅 达标", StringComparison.Ordinal),
            "报告应包含达标场景计数与说明");
        Check(html.Contains("c best", StringComparison.Ordinal), "报告应标注行内最高值");
        Check(html.Contains("128K 输入档", StringComparison.Ordinal), "附表应提示仓库级编码缺少 128K 输入档");
    }

    private static void CompareJsonRoundTrip()
    {
        var a = CompareAssessment("model-a", 300, 378, 224, 336, 112, 168, 1260);
        var json = JsonSerializer.Serialize(a);
        var back = JsonSerializer.Deserialize<ServiceAssessment>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Check(back is not null, "评估 raw JSON 应可反序列化");
        Check(back!.Scenarios.Count == a.Scenarios.Count, "反序列化后场景数量应一致");
        Check(back.Buckets.Count == a.Buckets.Count, "反序列化后输入档数量应一致");
        var levels = back.Buckets.First(b => b.Key == "1K").Levels;
        Near(levels[0].SuccessRpm, 300, "反序列化后档位成功 RPM 应保留");
        Check(ServiceAssessmentCompare.TryLoadAssessment(null) is null, "空历史项不应抛异常");
    }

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
