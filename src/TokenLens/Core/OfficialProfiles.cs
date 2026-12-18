namespace MultimodalTool.Core;

/// <summary>
/// 各模型厂商公开发布的基准与运行口径。用于“每个模型对标自己的官方标准”，
/// 而不是所有模型共用一把尺子。没有官方公布的项保持 null，报告里会明确写“官方未公布”。
/// </summary>
public sealed class OfficialProfile
{
    private string _vendor = "";
    private string _vendorEn = "";
    private string _displayName = "";
    private string _displayNameEn = "";
    private string _benchmarks = "";
    private string _benchmarksEn = "";
    private string _note = "";
    private string _noteEn = "";

    public string Vendor
    {
        get => Loc.T(_vendor, _vendorEn.Length > 0 ? _vendorEn : _vendor);
        init => _vendor = value;
    }
    public string VendorEn { get => _vendorEn; init => _vendorEn = value; }
    public string DisplayName
    {
        get => Loc.T(_displayName, _displayNameEn.Length > 0 ? _displayNameEn : _displayName);
        init => _displayName = value;
    }
    public string DisplayNameEn { get => _displayNameEn; init => _displayNameEn = value; }
    /// <summary>官方是否默认开启推理：true=开，false=关，null=未公布/不确定。</summary>
    public bool? ReasoningOn { get; init; }
    /// <summary>官方基准是否为多模态输入口径。null=未说明。</summary>
    public bool? Multimodal { get; init; }
    /// <summary>官方公布的解码速度（tok/s）；未公布为 null。</summary>
    public double? DecodeTps { get; init; }
    /// <summary>官方基准摘要，如 “Terminal-Bench 3.0 28.3 · SWE v1.1 66.9”。</summary>
    public string Benchmarks
    {
        get => Loc.T(_benchmarks, _benchmarksEn.Length > 0 ? _benchmarksEn : _benchmarks);
        init => _benchmarks = value;
    }
    public string BenchmarksEn { get => _benchmarksEn; init => _benchmarksEn = value; }
    public string Source { get; init; } = "";
    public string Published { get; init; } = "";
    public string Note
    {
        get => Loc.T(_note, _noteEn.Length > 0 ? _noteEn : _note);
        init => _note = value;
    }
    public string NoteEn { get => _noteEn; init => _noteEn = value; }
}

public static class OfficialProfiles
{
    // 顺序很重要：先匹配更具体的名字（如 2.1-lite 先于 2.1）。
    private static readonly (string[] Keys, OfficialProfile Profile)[] Table =
    {
        (new[] { "deepseek-v4.1-flash-1017", "deepseek-v4.1-flash" },
            new OfficialProfile
            {
                Vendor = "DeepSeek", DisplayName = "DeepSeek V4.1 Flash",
                ReasoningOn = true, Multimodal = true, DecodeTps = 507,
                Benchmarks = "GPQA Diamond · HLE · Codeforces · MathArena Apex · Terminal-Bench 2.1/3.0/4.0 · DeepSWE v1.1 · ProgramBench · NL2Repo-Bench · CyberGym · SEC-Bench Pro · ExploitGym · Automation-Bench · Agents' Last Exam · Chartography · BabyVision · ZeroBench-main（HLE 注明 text-only 子集）",
                BenchmarksEn = "GPQA Diamond · HLE · Codeforces · MathArena Apex · Terminal-Bench 2.1/3.0/4.0 · DeepSWE v1.1 · ProgramBench · NL2Repo-Bench · CyberGym · SEC-Bench Pro · ExploitGym · Automation-Bench · Agents' Last Exam · Chartography · BabyVision · ZeroBench-main (HLE noted as text-only subset)",
                Source = "https://api-docs.deepseek.com/zh-cn/news/news260910/",
                Published = "2026-09-10",
                Note = "原生多模态（图像+文本输入、文本输出），默认开启思考；官方称 507 tok/s。基准同时含文本/Agent 与视觉任务，不能当作“关推理纯文本”基准。",
                NoteEn = "Native multimodal (image+text input, text output), reasoning enabled by default; officially stated 507 tok/s. Benchmarks cover both text/agent and vision tasks and cannot be treated as a \"reasoning-off pure text\" baseline.",
            }),
        (new[] { "deepseek-v4-pro-0813", "deepseek-v4-pro" },
            new OfficialProfile
            {
                Vendor = "DeepSeek", DisplayName = "DeepSeek V4-Pro 0813",
                ReasoningOn = true, Multimodal = false,
                Benchmarks = "与 V4.1 Flash 同表对比：GPQA Diamond · HLE · Codeforces · Terminal-Bench 2.1/3.0/4.0 · DeepSWE · CyberGym · Agents' Last Exam",
                BenchmarksEn = "Compared in the same table as V4.1 Flash: GPQA Diamond · HLE · Codeforces · Terminal-Bench 2.1/3.0/4.0 · DeepSWE · CyberGym · Agents' Last Exam",
                Source = "https://api-docs.deepseek.com/zh-cn/news/news260910/",
                Published = "2026-09-10",
                Note = "旗舰文本/Agent 口径，默认开启思考。",
                NoteEn = "Flagship text/agent profile, reasoning enabled by default.",
            }),
        (new[] { "glm-5.3-flash-x", "glm-5.3-flash" },
            new OfficialProfile
            {
                Vendor = "智谱", VendorEn = "Zhipu", DisplayName = "GLM-5.3-Flash",
                ReasoningOn = true, Multimodal = true,
                Benchmarks = "官方主打 Coding/Agent：Terminal-Bench 3.0、Agents' Last Exam (CLI)、SWE v1.1（Flash 单项分数以官方发布页为准）",
                BenchmarksEn = "Official focus on coding/agent tasks: Terminal-Bench 3.0, Agents' Last Exam (CLI), SWE v1.1 (refer to the official release page for Flash per-benchmark scores)",
                Source = "https://z.ai/blog/glm-5.3-flash",
                Published = "2026-08-26",
                Note = "320B MoE / 激活 18B，1M 上下文，原生多模态（图像/视频输入），MIT。思考无法真正关闭（thinking.type 只接受 enabled），官方基准为默认思考口径。" +
                       "官方未单独公布 Flash 吞吐；同底座 Flash X 标称峰值 200 tokens/s，官方称较 Flash 提速 5 倍（折算约 40 tok/s，峰值口径，非单流持续值）。",
                NoteEn = "320B MoE / 18B active, 1M context, native multimodal (image/video input), MIT. Reasoning cannot be truly disabled (thinking.type only accepts enabled); official benchmarks use the default-reasoning profile. " +
                         "Official throughput for Flash is not published separately; the same-base Flash X is rated at a peak of 200 tokens/s, and the official claim is 5x faster than Flash (about 40 tok/s converted, peak basis, not sustained single-stream).",
            }),
        (new[] { "glm-5.3" },
            new OfficialProfile
            {
                Vendor = "智谱", VendorEn = "Zhipu", DisplayName = "GLM-5.3",
                ReasoningOn = true, Multimodal = false,
                Benchmarks = "SWE v1.1 66.9（GLM-5.2 为 46.2）· Terminal-Bench 3.0 28.3（5.2 为 4.6）· CyberGym 84.5",
                BenchmarksEn = "SWE v1.1 66.9 (GLM-5.2: 46.2) · Terminal-Bench 3.0 28.3 (5.2: 4.6) · CyberGym 84.5",
                Source = "https://z.ai/blog/glm-5.3",
                Published = "2026-08-28",
                Note = "官方为强制推理口径；无法关闭思考。",
                NoteEn = "Official profile is forced reasoning; reasoning cannot be disabled.",
            }),
        (new[] { "kimi-k3.1-pro" },
            new OfficialProfile
            {
                Vendor = "月之暗面", VendorEn = "Moonshot AI", DisplayName = "Kimi K3.1 Pro",
                ReasoningOn = true, Multimodal = true,
                Benchmarks = "Artificial Analysis 智能指数 55（全球第 4）· Google Android Bench 长程任务通过率 24.0%（成本 317.4 美元/次）",
                BenchmarksEn = "Artificial Analysis Intelligence Index 55 (4th globally) · Google Android Bench long-horizon task pass rate 24.0% ($317.4 per run)",
                Source = "https://www.moonshot.cn/",
                Published = "2026-10-24",
                Note = "2.8T MoE / 激活 104B，1M 上下文，原生视觉；官方口径为始终推理、不支持 thinking 参数，reasoning_content 必先于 content（docs: platform.kimi.com/docs/guide/use-thinking-models）。",
                NoteEn = "2.8T MoE / 104B active, 1M context, native vision; official profile is always-reasoning, does not support thinking parameters, and reasoning_content always precedes content (docs: platform.kimi.com/docs/guide/use-thinking-models).",
            }),
        (new[] { "kimi-k3" },
            new OfficialProfile
            {
                Vendor = "月之暗面", VendorEn = "Moonshot AI", DisplayName = "Kimi K3",
                ReasoningOn = true, Multimodal = true,
                Benchmarks = "Terminal-Bench 88.3 · BrowseComp 91.2 · GDPval-AA v2 1687 · FrontendCodeArena 1679 · Program Bench / SWE Marathon 第一",
                BenchmarksEn = "Terminal-Bench 88.3 · BrowseComp 91.2 · GDPval-AA v2 1687 · FrontendCodeArena 1679 · #1 on Program Bench / SWE Marathon",
                Source = "https://www.moonshot.cn/",
                Published = "2026-07-16",
                Note = "2.8T 开放权重，1M 上下文，原生多模态输入；官方口径为始终推理、无 thinking 参数，官方建议 max_tokens ≥ 16000（docs: platform.kimi.com/docs/guide/use-thinking-models）。",
                NoteEn = "2.8T open weights, 1M context, native multimodal input; official profile is always-reasoning with no thinking parameters; officially recommended max_tokens ≥ 16000 (docs: platform.kimi.com/docs/guide/use-thinking-models).",
            }),
        (new[] { "kimi-k2.7-code", "kimi-k2.7" },
            new OfficialProfile
            {
                Vendor = "月之暗面", VendorEn = "Moonshot AI", DisplayName = "Kimi K2.7 Code",
                ReasoningOn = true, Multimodal = false,
                Benchmarks = "官方 coding 专项（SWE-Bench 系列 / Terminal-Bench），具体分数以发布页为准",
                BenchmarksEn = "Official coding-focused benchmarks (SWE-Bench series / Terminal-Bench); refer to the release page for exact scores",
                Source = "https://www.moonshot.cn/",
                Published = "2026",
                Note = "Code 专用、仅思考模型（始终推理）；官方未公布吞吐/时延。",
                NoteEn = "Code-dedicated reasoning-only model (always reasoning); official throughput/latency not published.",
            }),
        (new[] { "doubao-seed-2.1-lite" },
            new OfficialProfile
            {
                Vendor = "字节 Seed", VendorEn = "ByteDance Seed", DisplayName = "Doubao-Seed-2.1-Lite",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "随 Seed 2.1 家族发布；官方表格包含 Pro / Turbo / Lite 三档",
                BenchmarksEn = "Released with the Seed 2.1 family; official table covers Pro / Turbo / Lite tiers",
                Source = "https://seed.bytedance.com/zh/blog/seed2-1-officially-released-advancing-ai-productivity",
                Published = "2026-06-23",
                Note = "轻量档，官方未单独给出完整基准表。",
                NoteEn = "Lightweight tier; no separate full benchmark table published officially.",
            }),
        (new[] { "doubao-seed-2.1-turbo" },
            new OfficialProfile
            {
                Vendor = "字节 Seed", VendorEn = "ByteDance Seed", DisplayName = "Doubao-Seed-2.1-Turbo",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "随 Seed 2.1 家族发布；官方称 Turbo 成本约为 Pro 的一半",
                BenchmarksEn = "Released with the Seed 2.1 family; officially stated Turbo cost is about half of Pro",
                Source = "https://seed.bytedance.com/zh/blog/seed2-1-officially-released-advancing-ai-productivity",
                Published = "2026-06-23",
                Note = "官方未单独给出完整基准表。",
                NoteEn = "No separate full benchmark table published officially.",
            }),
        (new[] { "doubao-seed-2.1-pro" },
            new OfficialProfile
            {
                Vendor = "字节 Seed", VendorEn = "ByteDance Seed", DisplayName = "Doubao-Seed-2.1-Pro",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "Terminal-Bench 2.1 71.0（GPT-5.5 73.8）· SciCode 高于 GPT-5.5 的 45.1% · NL2Repo-Bench · Agents' Last Exam（官方称第一梯队）· Workspace Bench · Agent Startup Bench · GDPval",
                BenchmarksEn = "Terminal-Bench 2.1 71.0 (GPT-5.5: 73.8) · SciCode above GPT-5.5's 45.1% · NL2Repo-Bench · Agents' Last Exam (officially claimed top tier) · Workspace Bench · Agent Startup Bench · GDPval",
                Source = "https://seed.bytedance.com/zh/blog/seed2-1-officially-released-advancing-ai-productivity",
                Published = "2026-06-23",
                Note = "官方基准含 Coding/Agent/多模态；推理开关未在发布页逐项标注。",
                NoteEn = "Official benchmarks cover coding/agent/multimodal; the reasoning switch is not itemized on the release page.",
            }),
        (new[] { "doubao-seed-2.0-code" },
            new OfficialProfile
            {
                Vendor = "字节 Seed", VendorEn = "ByteDance Seed", DisplayName = "Doubao-Seed-2.0-Code",
                ReasoningOn = null, Multimodal = false,
                Benchmarks = "Code 专项（官方 2.0 系列发布页）",
                BenchmarksEn = "Coding-focused (official 2.0 series release page)",
                Source = "https://seed.bytedance.com/",
                Published = "2026",
                Note = "官方未公布吞吐/时延。",
                NoteEn = "Official throughput/latency not published.",
            }),
        (new[] { "doubao-seed-2.0-mini" },
            new OfficialProfile
            {
                Vendor = "字节 Seed", VendorEn = "ByteDance Seed", DisplayName = "Doubao-Seed-2.0-Mini",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "随 Seed 2.0 家族发布",
                BenchmarksEn = "Released with the Seed 2.0 family",
                Source = "https://seed.bytedance.com/",
                Published = "2026",
                Note = "轻量档。",
                NoteEn = "Lightweight tier.",
            }),
        (new[] { "doubao-seed-evolving" },
            new OfficialProfile
            {
                Vendor = "字节 Seed", VendorEn = "ByteDance Seed", DisplayName = "Doubao-Seed-Evolving",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "实验/演进版本，官方未公布固定基准表",
                BenchmarksEn = "Experimental/evolving version; no fixed benchmark table published officially",
                Source = "https://seed.bytedance.com/",
                Published = "2026",
                Note = "实验模型，不建议作为验收基线。",
                NoteEn = "Experimental model; not recommended as an acceptance baseline.",
            }),
        (new[] { "minimax-m3" },
            new OfficialProfile
            {
                Vendor = "MiniMax", DisplayName = "MiniMax M3",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "SWE-Bench Pro 59.0%（超 GPT-5.5 / Gemini 3.1 Pro，接近 Opus 4.7）· SVG-Bench 超 Opus 4.7 · 1M 上下文",
                BenchmarksEn = "SWE-Bench Pro 59.0% (above GPT-5.5 / Gemini 3.1 Pro, close to Opus 4.7) · SVG-Bench above Opus 4.7 · 1M context",
                Source = "https://www.minimax.io/news/minimax-m3",
                Published = "2026-06-02",
                Note = "原生多模态，MiniMax Sparse Attention；思考开关官方未在 API 文档明确。",
                NoteEn = "Native multimodal, MiniMax Sparse Attention; the reasoning switch is not specified in the official API docs.",
            }),
        (new[] { "hy4-preview", "tencent/hy4" },
            new OfficialProfile
            {
                Vendor = "腾讯混元", VendorEn = "Tencent Hunyuan", DisplayName = "Hunyuan HY4 Preview",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "官方覆盖代码/办公/科学等生产力任务；770B 总参 / 49B 激活 · 1M 上下文",
                BenchmarksEn = "Official coverage of productivity tasks such as coding/office/science; 770B total / 49B active · 1M context",
                Source = "https://hunyuan.tencent.com/",
                Published = "2026-08-28",
                Note = "开源权重；官方未公布 API 吞吐/时延。",
                NoteEn = "Open weights; official API throughput/latency not published.",
            }),
        (new[] { "tencent/hy3", "hy3" },
            new OfficialProfile
            {
                Vendor = "腾讯混元", VendorEn = "Tencent Hunyuan", DisplayName = "Hunyuan HY3",
                ReasoningOn = null, Multimodal = false,
                Benchmarks = "官方博客/ HuggingFace 放出六大方向（代码、搜索、工作智能体、STEM、推理、上下文学习）得分表",
                BenchmarksEn = "Official blog/HuggingFace published score tables for six areas (coding, search, work agents, STEM, reasoning, in-context learning)",
                Source = "https://hunyuan.tencent.com/",
                Published = "2026-11-15",
                Note = "具体分数以官方博客表格为准。",
                NoteEn = "Refer to the official blog tables for exact scores.",
            }),
        (new[] { "mimo-v2.6-pro" },
            new OfficialProfile
            {
                Vendor = "小米", VendorEn = "Xiaomi", DisplayName = "MiMo-V2.6-Pro",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "Artificial Analysis 综合智能指数 46（官方称最强开源）· 递归自我改进（RSI）训练",
                BenchmarksEn = "Artificial Analysis composite intelligence index 46 (officially claimed strongest open source) · recursive self-improvement (RSI) training",
                Source = "https://github.com/XiaomiMiMo",
                Published = "2026-09-22",
                Note = "万亿参数 / 激活 42B，原生全模态。",
                NoteEn = "Trillion-parameter / 42B active, native omni-modal.",
            }),
        (new[] { "mimo-v2.6-flash" },
            new OfficialProfile
            {
                Vendor = "小米", VendorEn = "Xiaomi", DisplayName = "MiMo-V2.6-Flash",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "随 MiMo-V2.6 系列发布（Pro / Flash 双版本）",
                BenchmarksEn = "Released with the MiMo-V2.6 series (Pro / Flash versions)",
                Source = "https://github.com/XiaomiMiMo",
                Published = "2026-09-22",
                Note = "轻量档，官方未单独给出完整基准表。",
                NoteEn = "Lightweight tier; no separate full benchmark table published officially.",
            }),
        (new[] { "ernie-5.5-flash" },
            new OfficialProfile
            {
                Vendor = "百度", VendorEn = "Baidu", DisplayName = "ERNIE 5.5 Flash Preview",
                ReasoningOn = null, Multimodal = false,
                Benchmarks = "官方称知识/推理/数学/代码/多语言/长上下文同尺寸 SOTA；280B 总参 / 14B 激活 · 1M 上下文；官方强调“极致解码速度”（未给具体 tok/s）",
                BenchmarksEn = "Officially claimed same-size SOTA in knowledge/reasoning/math/code/multilingual/long context; 280B total / 14B active · 1M context; official emphasis on \"extreme decode speed\" (no specific tok/s given)",
                Source = "https://ernie.baidu.com/",
                Published = "2026-11-11",
                Note = "后训练中间版本，权重计划开源。",
                NoteEn = "Intermediate post-training version; weights planned to be open sourced.",
            }),
        (new[] { "custom-gp-61-sol", "gpt-5.6-sol" },
            new OfficialProfile
            {
                Vendor = "OpenAI", DisplayName = "GPT-5.6 Sol",
                ReasoningOn = true, Multimodal = true,
                Benchmarks = "Terminal-Bench 37.3（GLM-5.3 对比表口径）· CyberGym 83.6 · GPQA / SWE-Bench 系列见官方发布页",
                BenchmarksEn = "Terminal-Bench 37.3 (as in the GLM-5.3 comparison table) · CyberGym 83.6 · see the official release page for GPQA / SWE-Bench series",
                Source = "https://openai.com/",
                Published = "2026",
                Note = "网关内名称 Custom-gp-61-sol；官方为推理默认开启口径。",
                NoteEn = "Gateway name Custom-gp-61-sol; official profile has reasoning enabled by default.",
            }),
        // 生成类模型：不参与文本 TTFT/TPOT 对标
        (new[] { "seedance", "kling-", "video", "image" },
            new OfficialProfile
            {
                Vendor = "多模态生成", VendorEn = "Multimodal generation",
                DisplayName = "生成类模型", DisplayNameEn = "Generative models",
                ReasoningOn = null, Multimodal = true,
                Benchmarks = "不适用文本性能基准（图/视频生成）",
                BenchmarksEn = "Text performance benchmarks not applicable (image/video generation)",
                Source = "",
                Published = "",
                Note = "只用于生成任务，不参与文本 TTFT/TPOT/P50-P99 对比。",
                NoteEn = "Used only for generation tasks; excluded from text TTFT/TPOT/P50-P99 comparisons.",
            }),
    };

    public static OfficialProfile? Match(string model)
    {
        var m = (model ?? "").Trim().ToLowerInvariant();
        foreach (var (keys, profile) in Table)
            if (keys.Any(k => m.Contains(k, StringComparison.Ordinal)))
                return profile;
        return null;
    }

    public static string Describe(OfficialProfile? p)
    {
        if (p is null) return Loc.T("官方基准：未收录（报告只展示本次实测数据）",
            "Official baseline: not catalogued (report shows only measured data)");
        var reasoning = p.ReasoningOn switch
        {
            true => Loc.T("开", "on"),
            false => Loc.T("关", "off"),
            _ => Loc.T("未公布", "not published"),
        };
        var mm = p.Multimodal switch
        {
            true => Loc.T("含多模态", "multimodal"),
            false => Loc.T("文本", "text"),
            _ => Loc.T("口径未说明", "profile unspecified"),
        };
        var tps = p.DecodeTps is double t
            ? Loc.F(" · 官方 {0:0} tok/s", " · official {0:0} tok/s", t)
            : "";
        return Loc.F("{0} 官方口径：推理{1} · {2}{3}",
            "{0} official profile: reasoning {1} · {2}{3}",
            p.DisplayName, reasoning, mm, tps);
    }
}
