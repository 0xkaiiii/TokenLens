namespace MultimodalTool.Core;

/// <summary>
/// 内置的模型适配规则：推理/思考型模型的输出预算与评分档位不应靠人工猜。
/// 规则只调整“怎么测”，不改变测量本身（TTFT / TPOT 仍按实际流计算）。
/// </summary>
public static class ModelPolicy
{
    /// <summary>推理模型的最小输出预算：低于这个值，思考很容易吃光预算导致没有正文。</summary>
    public const int ReasoningMinOutput = 1024;

    /// <summary>
    /// 思考关不掉的模型（GLM / OpenAI 推理系列）思考长度不可控：
    /// 1024 常被思考吃光、正文为空，因此抬到 4096，保证能看到真实正文返回。
    /// </summary>
    public const int ForcedThinkingMinOutput = 4096;

    /// <summary>Kimi K3 官方建议 max_tokens ≥ 16000（思考 + 正文共享预算），否则正文常被挤空。</summary>
    public const int KimiThinkingMinOutput = 16384;

    /// <summary>按模型名先验判断是否大概率开启推理（r1 / thinking / o3 …）。</summary>
    public static bool LooksLikeReasoning(string model) => StressService.IsReasoningName(model);

    /// <summary>该模型若需要推理预算，至少应给多少输出 token。</summary>
    public static int MinOutputFor(string model) =>
        MinOutputFor(ModelCapabilityRegistry.Resolve(model ?? ""));

    /// <summary>按已解析（可能含实测）的模型能力取最小输出预算。</summary>
    public static int MinOutputFor(ModelCapability capability)
        => capability.MinOutput > 0 ? capability.MinOutput : ReasoningMinOutput;

    /// <summary>实际发送的 max_tokens：用户值 → 场景默认值，推理模型再抬到最小预算。</summary>
    public static int EffectiveMaxTokens(int configured, int scenarioDefault, bool reasoning,
        int minOutput = ReasoningMinOutput)
    {
        var budget = configured > 0 ? configured : scenarioDefault;
        return reasoning ? Math.Max(budget, minOutput) : budget;
    }

    /// <summary>这次运行是否触发了“推理模型 → 自动提高输出预算”的规则。</summary>
    public static bool BudgetRaised(int configured, int effective, bool reasoning)
        => reasoning && effective > (configured > 0 ? configured : 0);

    public static string RuleNote(bool reasoning, int effective)
        => reasoning
            ? Loc.F("本次按「推理开启」对比：输出上限提升到 {0} tokens（避免思考占满预算），SLO 口径按推理模式标准。",
                "This run compares with reasoning on: the output limit is raised to {0} tokens (to keep reasoning from exhausting the budget), and the SLO follows the reasoning-mode standard.",
                effective)
            : Loc.T("本次按「推理关闭」对比，SLO 口径按模型所在档位标准；若该模型无法关闭推理，输出预算按推理最小预算执行并另注明。",
                "This run compares with reasoning off, and the SLO follows the model tier standard; if the model cannot disable reasoning, the output budget follows the reasoning minimum budget and is noted separately.");
}
