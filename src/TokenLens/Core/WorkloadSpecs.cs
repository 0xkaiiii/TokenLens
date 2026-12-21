namespace MultimodalTool.Core;

/// <summary>
/// 各模块共用的负载规格（输入 / 输出 token 目标）。
/// 基础测评、并发压测、深度压测都从这里取值，避免同一类场景在不同入口下预算不一致。
/// 参考行业基准的常用口径：vLLM bench 默认 1024 输入；LLMPerf 约 550 输入 / 150 输出；
/// Agent / 编码场景按真实工具上下文与代码输出量单独放大。
/// </summary>
public static class WorkloadSpecs
{
    /// <summary>规格版本：负载尺寸调整后写入基线键，避免与旧口径的历史基线错配。</summary>
    public const string SpecVersion = "2";

    /// <summary>轻量对话：短上下文交互，接近 LLMPerf 短请求口径。</summary>
    public const int ChatInput = 512;
    public const int ChatOutput = 256;

    /// <summary>标准负载：约 1K 输入 + 结构化输出，与 vLLM bench 的默认输入规模一致。</summary>
    public const int StandardInput = 1024;
    public const int StandardOutput = 512;

    /// <summary>长上下文：以 prefill 能力为主，输出只求可判定，不拉长解码时间。</summary>
    public const int LongInput = 8000;
    public const int LongOutput = 256;
    /// <summary>中长上下文：补足 8K 与 32K 之间的 16K 档，覆盖知识库问答等场景。</summary>
    public const int MidInput = 16000;
    public const int MidOutput = 512;
    public const int ExtraLongInput = 32000;
    public const int ExtraLongOutput = 256;

    /// <summary>Agent：系统提示 + 工具定义 + 多轮约束，贴近真实 Agent 的 4K 级上下文。</summary>
    public const int AgentInput = 4096;
    public const int AgentOutput = 1024;

    /// <summary>长上下文 Agent：阅读长材料、分阶段计划与 JSON 摘要，按 32K / 128K / 200K 三档放大上下文。</summary>
    public const int AgentLongInput32K = 32000;
    public const int AgentLongInput128K = 128000;
    public const int AgentLongInput200K = 200000;
    public const int AgentLongOutput32K = 1024;
    /// <summary>32K 自然输出档：不限定篇幅，观察真实输出长度分布与长尾。</summary>
    public const int AgentNaturalOutput32K = 4096;
    public const int AgentLongOutput128K = 2048;
    public const int AgentLongOutput200K = 2048;

    /// <summary>编码：仓库级上下文 + 代码与测试输出，需要比对话更大的输出预算。</summary>
    public const int CodingInput = 4096;
    public const int CodingOutput = 2048;

    /// <summary>数学与推理：题面短，输出留给推理链；推理模型会由 ModelPolicy 再抬到最小预算。</summary>
    public const int MathOutput = 512;

    /// <summary>容量压测沿用标准负载，保证与基础测评的 QPS 口径可比。</summary>
    public const int CapacityInput = StandardInput;
    public const int CapacityOutput = StandardOutput;

    /// <summary>缓存专项：长共享前缀 + 短答复，只看缓存命中与首字。</summary>
    public const int CachePrefixInput = 2048;
    /// <summary>缓存专项的长前缀档：16K / 64K，观察大前缀下的缓存命中与 TTL。</summary>
    public const int CacheLongPrefixInput = 16000;
    public const int CacheExtraLongPrefixInput = 64000;
    public const int CacheOutput = 128;

    /// <summary>多模态识别：输出为图片/视频描述，不参与文本分位数混算。</summary>
    public const int MultimodalOutput = 512;
}
