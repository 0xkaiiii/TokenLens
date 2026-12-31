using System.Text.Json.Serialization;

namespace MultimodalTool.Core;

public sealed class ApiConfig
{
    public string Gateway { get; set; } = "https://api.openai.com/v1";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";
    public string Prompt { get; set; } = "";
    public int Timeout { get; set; } = 180;
    public string Protocol { get; set; } = "openai";
    public int BenchConcurrency { get; set; } = 3;
    public int BenchRepeat { get; set; } = 3;
    public int BenchMaxTokens { get; set; } = 1500;
    /// <summary>基础性能测试的并发压测档位（同时对同一模型发起的请求数）。</summary>
    public int BenchLoadConcurrency { get; set; } = 16;
    /// <summary>并发压测每个 worker 的轮次：总请求数 = 并发 × 轮次。</summary>
    public int BenchLoadRounds { get; set; } = 1;
    /// <summary>压测模式：fixed（固定并发）/ rate（固定速率）/ ladder（自动阶梯）。</summary>
    public string BenchLoadMode { get; set; } = "fixed";
    public double BenchLoadRate { get; set; } = 5;
    /// <summary>定时持续模式的总时长（秒）。</summary>
    public double BenchLoadDuration { get; set; } = 600;
    /// <summary>突发/爬升模式：从 0 到目标速率的爬升秒数。</summary>
    public double BenchBurstRamp { get; set; } = 10;
    /// <summary>突发/爬升模式：达到目标速率后的保持秒数。</summary>
    public double BenchBurstHold { get; set; } = 60;
    public int BenchLoadTotal { get; set; } = 64;
    /// <summary>是否为每条请求加随机 nonce 以避开前缀缓存。</summary>
    public bool BenchLoadNonce { get; set; } = true;
    /// <summary>有效吞吐（Goodput）的 TTFT SLO，单位毫秒。</summary>
    public int BenchLoadSlo { get; set; } = 2000;
    /// <summary>压测推理口径：off（默认，尽量关闭推理测真实返回）/ on / auto（探测）。</summary>
    public string StressReasoningMode { get; set; } = "off";
    /// <summary>基础性能测试的推理口径，默认关闭。</summary>
    public string BenchReasoningMode { get; set; } = "off";
    /// <summary>基础性能测试的思考强度：default / low / medium / high / max（按厂商映射）。</summary>
    public string BenchReasoningEffort { get; set; } = "default";
    /// <summary>分位数采集轮次：多轮独立执行后合并样本，尾部更稳定。默认 3 轮。</summary>
    public int StressRounds { get; set; } = 3;
    public string GenMode { get; set; } = "image";
    public string GenSize { get; set; } = "1024x1024";
    public int GenCount { get; set; } = 1;
    public int GenSeconds { get; set; } = 5;
    public string GenOutDir { get; set; } = "";
    /// <summary>界面主题：system（跟随系统）/ light / dark。</summary>
    public string Theme { get; set; } = "system";
    /// <summary>界面与报告语言：system（跟随系统）/ zh / en。</summary>
    public string Language { get; set; } = "system";
    /// <summary>按「端点|模型」保存的压测历史基线，用于回归判断。</summary>
    public Dictionary<string, PerfBaseline> PerfBaselines { get; set; } = new();
    /// <summary>填写过的 Base URL 历史（最近在前，最多 10 条）。保留用于旧版本兼容，由 ConnectionHistory 同步维护。</summary>
    public List<string> GatewayHistory { get; set; } = new();
    /// <summary>填写过的 API Key 历史（最近在前，最多 10 条）。只存本机配置，不随 exe 分发。</summary>
    public List<string> ApiKeyHistory { get; set; } = new();
    /// <summary>成对保存的连接历史（Base URL + API Key + 协议，最近在前，最多 10 条）；选择时一起回填。</summary>
    public List<ConnectionHistoryEntry> ConnectionHistory { get; set; } = new();
    /// <summary>按「端点|模型|协议」缓存的实测能力（是否强制思考、关闭参数等），测试开始时刷新。</summary>
    public Dictionary<string, CapabilityCacheEntry> ModelCapabilityCache { get; set; } = new();
    /// <summary>服务能力对比页为历史评估任务填写过的渠道名称（历史任务 id → 渠道名）。</summary>
    public Dictionary<string, string> CompareLabels { get; set; } = new();
    /// <summary>连接选路：auto（默认，实测直连/系统代理/本地代理）/ direct / proxy。</summary>
    public string RouteMode { get; set; } = "auto";
    /// <summary>旧字段，仅在 route_mode 缺省时用于兼容（false 等价于 proxy）。</summary>
    public bool IntranetDirect { get; set; } = true;
}

/// <summary>模型速度档位。不同档位的 SLO 不同，避免用同一把尺子量 flash 和 pro。</summary>
public enum ModelTier
{
    Turbo,
    Standard,
    Pro,
    /// <summary>推理模式标准：不是按模型分的档位，而是“开启推理”这一运行状态对应的对比标准。</summary>
    Reasoning,
    /// <summary>客户验收标准（99.9% 成功率 + 首字分档 + 包间延迟）。</summary>
    Acceptance,
}

/// <summary>同类模型的 SLO 参考值（越低越好，OutputTps 越高越好）。</summary>
public sealed class SloProfile
{
    public string Label { get; init; } = "";
    public double ErrorRate { get; init; }
    public double TtftP50 { get; init; }
    public double TtftP99 { get; init; }
    public double TpotP50 { get; init; }
    public double OutputTps { get; init; }

    // 验收标准才启用的分档门槛；为 null 表示该档位不评这一项
    /// <summary>首字（首个正文 token）P75 / P90，毫秒。</summary>
    public double? TtftP75 { get; init; }
    public double? TtftP90 { get; init; }
    /// <summary>TPOT P99（最慢 1% 的输出速度），毫秒。</summary>
    public double? TpotP99 { get; init; }
    /// <summary>单条请求内最大包间隔的 P99，毫秒。</summary>
    public double? ItlMaxP99 { get; init; }
    /// <summary>缓存命中率下限（百分比），null 表示不评。</summary>
    public double? CacheHitMin { get; init; }
}

/// <summary>一次健康压测留下的参考值，用于同一模型/端点的回归对比。</summary>
public sealed class PerfBaseline
{
    public double? TtftP50 { get; set; }
    public double? TtftP99 { get; set; }
    public double? TpotP50 { get; set; }
    public double? OutputTps { get; set; }
    public double ErrorRate { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
}

public sealed class StreamResult
{
    public string Model { get; set; } = "";
    public string Proto { get; set; } = "";
    public double? Ttft { get; set; }
    public double? Tps { get; set; }
    public int? Tokens { get; set; }
    public double? Elapsed { get; set; }
    public string Preview { get; set; } = "";
    public string Output { get; set; } = "";
    public string? Error { get; set; }
    public int? StatusCode { get; set; }
    /// <summary>失败响应里的 Retry-After（秒）；接口未返回时为 null。</summary>
    public double? RetryAfterSeconds { get; set; }
    /// <summary>失败响应里读到的限流配额响应头（x-ratelimit-* 等）摘要，无则为空。</summary>
    public string RateLimitHeaders { get; set; } = "";
    public bool Truncated { get; set; }
    public string? FinishReason { get; set; }
    public int? ReasoningTokens { get; set; }
    public int? CachedTokens { get; set; }
    /// <summary>首字（首个非思考正文 token）时间；思考模型的可见答案延迟。</summary>
    public double? Ttfa { get; set; }
    /// <summary>首 token 到第二 token 的间隔（毫秒）。</summary>
    public double? Ttst { get; set; }
    /// <summary>单条请求内最大的相邻包/包间隔（毫秒）。</summary>
    public double? ItlMax { get; set; }
    public bool Exact { get; set; }
    public double? TpsStream { get; set; }
    public double? TpsDecode { get; set; }
    public double? Tpot { get; set; }
    public double? ItlMedian { get; set; }
    public double? ItlP90 { get; set; }
    public double? ItlP99 { get; set; }
    public double? ItlMean { get; set; }
    /// <summary>端到端单流吞吐：输出 token ÷ 总请求耗时；与 decode 吞吐区分。</summary>
    public double? TpsE2e { get; set; }
    /// <summary>完整响应单流吞吐：输出 token ÷（总耗时 - 首个可见输出 token 时间）。</summary>
    public double? TpsFullResponse { get; set; }
    public int DeltaCount { get; set; }
    public int ChunkCount { get; set; }
    public bool Buffered { get; set; }
    public bool StreamCredible { get; set; }
    public int ReasoningChars { get; set; }
    public int ContentChars { get; set; }
    public int Chars { get; set; }
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public double? HeadersAt { get; set; }
    /// <summary>请求完成时刻（相对本次场景开始，秒），用于滑动窗口 RPM/TPM。</summary>
    public double? CompletedAt { get; set; }
    public double? FirstChunkAt { get; set; }
    public double? FirstSseAt { get; set; }
    public int? MaxTokens { get; set; }
    public int N { get; set; } = 1;
    public int FailRuns { get; set; }
    public double? TtftMin { get; set; }
    public double? TtftMax { get; set; }
    public double? TtftJitter { get; set; }
    public double? TpsMin { get; set; }
    public double? TpsMax { get; set; }
    public double? TpsJitter { get; set; }

    [JsonIgnore] public bool Ok => Error is null;
}

public sealed class LatencyResult
{
    public int Probes { get; set; }
    public bool Success { get; set; }
    public double Avg { get; set; }
    public double Min { get; set; }
    public double Max { get; set; }
    public double Jitter { get; set; }
    public List<double> Samples { get; set; } = new();
}

/// <summary>压测项类型：文本对话 / 图片识别 / 视频识别（多模态输入）。</summary>
public enum ScenarioKind
{
    Chat,
    MultimodalImage,
    MultimodalVideo,
    /// <summary>缓存命中专项：同前缀 / 同历史换尾问 / 换前缀对照。</summary>
    Cache,
}

/// <summary>缓存场景的构造方式。</summary>
public enum CacheMode
{
    None,
    /// <summary>完全相同前缀 + 相同问句，顺序发送。</summary>
    Identical,
    /// <summary>相同多轮历史 + 变化尾问。</summary>
    SameHistory,
    /// <summary>每条换前缀，冷启动对照。</summary>
    ColdPrefix,
}

public sealed class StressScenario
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Group { get; init; } = "";
    public string Description { get; init; } = "";
    public ScenarioKind Kind { get; init; } = ScenarioKind.Chat;
    /// <summary>默认是否勾选。</summary>
    public bool EnabledByDefault { get; init; } = true;
    public int Concurrency { get; init; } = 1;
    public int InputTokens { get; init; }
    public int MaxTokens { get; init; } = 256;
    public string? Prompt { get; init; }
    public List<ChatMessage>? Messages { get; init; }
    public bool Selected { get; set; } = true;

    /// <summary>多模态识别场景使用的素材文件；每个文件发一条请求。</summary>
    public List<string>? MediaFiles { get; init; }

    /// <summary>场景级重复次数覆盖，0 = 用全局值。</summary>
    public int RepeatOverride { get; set; }
    /// <summary>场景级并发覆盖，0 = 用场景默认值。</summary>
    public int ConcurrencyOverride { get; set; }
    /// <summary>场景级输出上限覆盖，0 = 用场景默认值。</summary>
    public int MaxTokensOverride { get; set; }
    /// <summary>定时长压测秒数（B 组容量场景），0 = 按次数执行。</summary>
    public int DurationSeconds { get; set; }

    public CacheMode CacheMode { get; init; } = CacheMode.None;
    /// <summary>缓存场景的共享前缀 token 数，用于计算理论命中率。</summary>
    public int CachePrefixTokens { get; init; }
    /// <summary>缓存场景串行请求之间的间隔（毫秒）；默认 1100，长前缀档可调大以观察更长 TTL。</summary>
    public int CacheSpacingMs { get; init; } = 1100;
}

public sealed class ChatMessage
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
}

/// <summary>压测实时进度：按“请求”而不是“场景”计数，便于估算剩余时间。</summary>
public sealed record StressProgress(int Done, int Total, string Scenario, int ScenarioIndex, int ScenarioCount);

public sealed class StressScenarioResult
{
    public StressScenario Scenario { get; set; } = new();
    /// <summary>该场景属于第几轮（从 1 开始）。</summary>
    public int Round { get; set; } = 1;
    public List<StreamResult> Results { get; set; } = new();
    public int Total { get; set; }
    public int Success { get; set; }
    public int Failed { get; set; }
    public double ErrorRate { get; set; }
    public double? AvgLatency { get; set; }
    public double? P95 { get; set; }
    public double? TtftP50 { get; set; }
    public double? TtftP99 { get; set; }
    public double? DecodeTps { get; set; }
    public double Duration { get; set; }
    /// <summary>缓存命中率（cached_tokens ÷ prompt_tokens，百分比）。</summary>
    public double? CacheHitRate { get; set; }
    /// <summary>按共享前缀估算的理论命中率（百分比），仅缓存场景有值。</summary>
    public double? CacheTheoretical { get; set; }
    /// <summary>接口是否返回了 cached_tokens 字段；未返回时不能把命中率当作 0。</summary>
    public bool CacheUsageReported { get; set; }
    /// <summary>吞吐（tokens/min），定时长容量场景使用；仅成功请求、输入 + 输出。</summary>
    public double? TokensPerMinute { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    /// <summary>返回了 prompt_tokens 的成功请求数；为 0 时 TPM 不可用。</summary>
    public int UsageSamples { get; set; }
    public double Rpm => Duration > 0 ? Total * 60.0 / Duration : 0;
    public double SuccessRpm => Duration > 0 ? Success * 60.0 / Duration : 0;
    public double? Tpm => UsageSamples > 0 && Duration > 0
        ? (InputTokens + OutputTokens) * 60.0 / Duration : null;
    public double? OutputTpm => UsageSamples > 0 && Duration > 0
        ? OutputTokens * 60.0 / Duration : null;
    /// <summary>60 秒滑动窗口峰值（定时长场景）。</summary>
    public double? PeakRpm { get; set; }
    public double? PeakTpm { get; set; }
    public double? PeakOutputTpm { get; set; }
    public Dictionary<string, int> HttpCounts { get; set; } = new();
    public Dictionary<string, int> ErrorKinds { get; set; } = new();
}

public sealed class StressSummary
{
    public int Total { get; set; }
    public int Success { get; set; }
    public int Failed { get; set; }
    public double ErrorRate { get; set; }
    public double? LatencyP50 { get; set; }
    public double? LatencyP75 { get; set; }
    public double? LatencyP90 { get; set; }
    public double? LatencyP95 { get; set; }
    public double? LatencyP99 { get; set; }
    public double? LatencyP999 { get; set; }
    public double? TtftP50 { get; set; }
    public double? TtftP99 { get; set; }
    public double? TtftP75 { get; set; }
    public double? TtftP90 { get; set; }
    /// <summary>首字（首个可见正文 token，不含思考）分位数。</summary>
    public double? TtfaP50 { get; set; }
    public double? TtfaP75 { get; set; }
    public double? TtfaP90 { get; set; }
    public double? TtfaP99 { get; set; }
    /// <summary>每个输出 token 的平均间隔（ms），中位数。</summary>
    public double? TpotP50 { get; set; }
    public double? TpotP95 { get; set; }
    public double? TpotP99 { get; set; }
    /// <summary>单条请求内最大包间隔的 P99。</summary>
    public double? ItlMaxP99 { get; set; }
    /// <summary>缓存命中率（cached_tokens ÷ prompt_tokens，百分比）。</summary>
    public double? CacheHitRate { get; set; }
    public int CachedTokens { get; set; }
    /// <summary>HTTP 级成功数（2xx），用于“接口成功率”验收口径。</summary>
    public int HttpSuccess { get; set; }
    public int HttpFailed { get; set; }
    /// <summary>接口错误率（非 2xx / 超时 / 连接失败）。</summary>
    public double ApiErrorRate { get; set; }
    /// <summary>解码速度中位数（tok/s，不含首 token）。</summary>
    public double? OutputTps { get; set; }
    public int PrefillTokens { get; set; }
    public int DecodeTokens { get; set; }
    /// <summary>思考（reasoning）token 总量，用于识别推理模型与输出预算是否被思考占满。</summary>
    public int ReasoningTokens { get; set; }
    /// <summary>只返回了思考、没有正文的成功请求数。</summary>
    public int ReasoningOnly { get; set; }
    public int Truncated { get; set; }
    /// <summary>文本请求的接口成功率（验收按文本单列）。</summary>
    public int ChatTotal { get; set; }
    public int ChatSuccess { get; set; }
    public double ChatApiErrorRate { get; set; }
    /// <summary>文本请求的有效输出失败率（含 HTTP 200 但无可见输出）。</summary>
    public double ChatErrorRate { get; set; }
    /// <summary>多模态识别（图片/视频输入）请求统计。多模态与文本从不相加、不混算分位数。</summary>
    public int MmTotal { get; set; }
    public int MmSuccess { get; set; }
    public double MmErrorRate { get; set; }
    public double MmApiErrorRate { get; set; }
    public double? MmTtftP50 { get; set; }
    public double? MmTtftP75 { get; set; }
    public double? MmTtftP90 { get; set; }
    public double? MmTtftP99 { get; set; }
    public double? MmTtfaP50 { get; set; }
    public double? MmTtfaP99 { get; set; }
    public double? MmTpotP50 { get; set; }
    public double? MmTpotP99 { get; set; }
    public double? MmItlMaxP99 { get; set; }
    public double? MmOutputTps { get; set; }
    public double? MmLatencyP50 { get; set; }
    public double? MmLatencyP95 { get; set; }
    public double? MmLatencyP99 { get; set; }
    public double? MmCacheHitRate { get; set; }
    public int MmPrefillTokens { get; set; }
    public int MmDecodeTokens { get; set; }
    public int MmReasoningTokens { get; set; }
    public int MmTruncated { get; set; }
    public Dictionary<string, int> HttpCounts { get; set; } = new();
    public Dictionary<string, int> ErrorKinds { get; set; } = new();
    public double Duration { get; set; }
    /// <summary>与 DecodeTokens 同口径的文本场景墙钟总时长（只含按次数的文本场景）。</summary>
    public double TextDuration { get; set; }
    /// <summary>按轮次拆分的文本指标，用于观察轮间稳定性。</summary>
    public List<RoundSummary> Rounds { get; set; } = new();
}

public sealed class RoundSummary
{
    public int Round { get; set; }
    public int TextTotal { get; set; }
    public int TextSuccess { get; set; }
    public double? TtftP50 { get; set; }
    public double? TtftP75 { get; set; }
    public double? TtftP90 { get; set; }
    public double? TtftP99 { get; set; }
    public double? TpotP50 { get; set; }
    public double? TpotP99 { get; set; }
    public double? ItlMaxP99 { get; set; }
    public double? OutputTps { get; set; }
}

public sealed class PerfRow
{
    public string Item { get; set; } = "";
    public double? Value { get; set; }
    public double Standard { get; set; }
    public int Score { get; set; }
    public string Grade { get; set; } = "";
    public string Note { get; set; } = "";
}

public enum ModelKind
{
    Chat,
    Image,
    Video,
}

public sealed class GenResult
{
    public string Kind { get; set; } = "image";
    public string Model { get; set; } = "";
    public bool Ok { get; set; }
    public string Error { get; set; } = "";
    public int? StatusCode { get; set; }
    public double ElapsedMs { get; set; }
    public List<string> Files { get; set; } = new();
    public List<string> Urls { get; set; } = new();
    public string TaskId { get; set; } = "";
    public string Prompt { get; set; } = "";
    public string Size { get; set; } = "";
    public int? Seconds { get; set; }
    public DateTime At { get; set; } = DateTime.Now;
}
