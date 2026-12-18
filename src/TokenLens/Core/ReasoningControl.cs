using System.Text.Json.Nodes;

namespace MultimodalTool.Core;

/// <summary>
/// 推理（思考）开关的请求层适配。真正的能力判断来自 <see cref="ModelCapability"/>：
/// 内置能力库给候选参数，测试开始时的实测结果覆盖它；这里只负责把决定的参数写进请求体。
/// </summary>
public static class ReasoningControl
{
    public enum Family
    {
        Unknown,
        DeepSeek,
        Kimi,
        Glm,
        Qwen,
        OpenAiReasoning,
    }

    /// <summary>一次运行的推理方案（兼容旧调用方）：Family 用于展示，CanDisable/Note 来自能力描述。</summary>
    public sealed record Plan(Family Family, string FamilyLabel, bool CanDisable, string Note,
        ModelCapability? Capability = null);

    /// <summary>按内置能力库解析（未探测），用于聊天等不发探测请求的场景。</summary>
    public static Plan Resolve(string model) =>
        Wrap(ModelCapabilityRegistry.Resolve(model));

    /// <summary>用测试开始时解析好的能力（含实测缓存）生成方案。</summary>
    public static Plan Resolve(string model, ModelCapability capability) => Wrap(capability);

    private static Plan Wrap(ModelCapability capability) => new(
        FamilyOf(capability), capability.FamilyLabel, capability.CanDisable, capability.Notes, capability);

    private static Family FamilyOf(ModelCapability capability)
    {
        var id = (capability.Id + " " + capability.Vendor).ToLowerInvariant();
        if (id.Contains("moonshot") || id.Contains("kimi")) return Family.Kimi;
        if (id.Contains("deepseek")) return Family.DeepSeek;
        if (id.Contains("glm") || id.Contains("zhipu")) return Family.Glm;
        if (id.Contains("qwen") || id.Contains("alibaba")) return Family.Qwen;
        if (id.Contains("openai")) return Family.OpenAiReasoning;
        return Family.Unknown;
    }

    /// <summary>
    /// 测试台统一的思考强度档位（与厂商档位解耦）：
    /// 默认 = 不发送，按官方默认；低 / 中 / 高 / 最高 逐模型映射。
    /// </summary>
    public static string[] EffortOptions => new[]
    {
        Loc.T("强度：默认", "Effort: Default"),
        Loc.T("强度：低", "Effort: Low"),
        Loc.T("强度：中", "Effort: Medium"),
        Loc.T("强度：高", "Effort: High"),
        Loc.T("强度：最高", "Effort: Max"),
    };

    public static string? EffortFromIndex(int index) => index switch
    {
        1 => "low",
        2 => "medium",
        3 => "high",
        4 => "max",
        _ => null,
    };

    public static int EffortOptionIndex(string? level) => level switch
    {
        "low" => 1,
        "medium" => 2,
        "high" => 3,
        "max" => 4,
        _ => 0,
    };

    /// <summary>统一档位 → 该模型实际发送的强度值（按能力库映射，未探测）。</summary>
    public static string? WireEffort(string model, string? level) =>
        ModelCapabilityRegistry.Resolve(model).MapEffort(level);

    /// <summary>统一档位 → 指定能力下的强度值。</summary>
    public static string? WireEffort(ModelCapability capability, string? level) =>
        capability.MapEffort(level);

    /// <summary>把推理开关写进请求体。reasoningOn 为 null 表示不干预，按模型默认行为。</summary>
    /// <param name="effort">统一强度档位；null 表示沿用官方默认。</param>
    /// <param name="capability">已解析的模型能力；null 时回退到内置能力库。</param>
    public static void Apply(JsonObject body, string proto, string model, bool? reasoningOn,
        string? effort = null, ModelCapability? capability = null)
    {
        if (reasoningOn is not bool on) return;

        // Anthropic 原生协议：thinking.type 支持 enabled / disabled
        if (proto == "anthropic")
        {
            body["thinking"] = new JsonObject { ["type"] = on ? "enabled" : "disabled" };
            if (on) body["thinking"]!["budget_tokens"] = AnthropicBudget(effort);
            return;
        }

        var cap = capability ?? ModelCapabilityRegistry.Resolve(model);
        switch (cap.Mode)
        {
            case ThinkingMode.Optional:
                if (on)
                {
                    ApplyEnable(cap, body);
                    WriteEffort(cap, body, effort, fallbackToDefault: true);
                }
                else
                {
                    if (cap.Disable is not null)
                        ModelCapabilityRegistry.WriteParam(body, cap.Disable);
                    else if (cap.ForceOffEffort is { Length: > 0 } off && cap.SupportsEffort)
                        body[cap.EffortParam] = off;
                }
                break;

            case ThinkingMode.Always:
                if (on)
                {
                    ApplyEnable(cap, body);
                    WriteEffort(cap, body, effort, fallbackToDefault: true);
                }
                else if (cap.ForceOffEffort is { Length: > 0 } lowest && cap.SupportsEffort)
                {
                    // 关不掉思考：把强度压到该模型官方最低档，保证结果可复现。
                    body[cap.EffortParam] = lowest;
                    ApplyEnable(cap, body);
                }
                else
                {
                    ApplyEnable(cap, body);
                }
                break;

            case ThinkingMode.None:
                // 明确不支持思考的模型：不发送任何非标准字段。
                break;

            default:
                // 未知能力：内置库没有参数、也还没探测到可用的关闭写法，不冒险发送。
                break;
        }
    }

    private static void ApplyEnable(ModelCapability capability, JsonObject body)
    {
        if (capability.Enable is not null)
            ModelCapabilityRegistry.WriteParam(body, capability.Enable);
    }

    private static void WriteEffort(ModelCapability capability, JsonObject body, string? effort,
        bool fallbackToDefault)
    {
        if (!capability.SupportsEffort) return;
        var wire = capability.MapEffort(effort) ?? (fallbackToDefault ? capability.DefaultEffort : null);
        if (!string.IsNullOrEmpty(wire)) body[capability.EffortParam] = wire;
    }

    private static int AnthropicBudget(string? effort) => effort switch
    {
        "low" => 1024,
        "medium" => 2048,
        "high" => 4096,
        "max" => 8192,
        _ => 2048,
    };

    /// <summary>该方案下是否必须保留推理预算（关不掉推理时，避免思考吃光 max_tokens）。</summary>
    public static bool NeedsReasoningBudget(Plan plan, bool? reasoningOn)
    {
        var capability = plan.Capability;
        if (capability is null) return reasoningOn == false && !plan.CanDisable;
        return reasoningOn == false && (capability.ForcedThinking || capability.Mode == ThinkingMode.Unknown)
               || reasoningOn == true && capability.ForcedThinking;
    }

    public static string ModeLabel(bool? reasoningOn) => reasoningOn switch
    {
        true => Loc.T("开启", "On"),
        false => Loc.T("关闭", "Off"),
        _ => Loc.T("按模型默认", "Model default"),
    };

    /// <summary>本次实际发送的思考强度（写入报告，保证可复现）。</summary>
    public static string EffortLabel(string model, bool? reasoningOn, string? effort = null) =>
        EffortLabel(ModelCapabilityRegistry.Resolve(model), reasoningOn, effort);

    public static string EffortLabel(ModelCapability capability, bool? reasoningOn, string? effort = null)
    {
        if (reasoningOn is not bool on) return Loc.T("未干预（按模型默认）", "Not overridden (model default)");
        var wire = capability.MapEffort(effort);
        var explicitText = effort is null ? Loc.T("官方默认", "Official default") : Loc.T("显式", "Explicit");
        if (!on)
        {
            return capability.Mode switch
            {
                ThinkingMode.Optional when capability.Disable is not null =>
                    $"{capability.Disable.Param}={capability.Disable.Value}",
                ThinkingMode.Optional => Loc.T("按模型默认", "Model default"),
                ThinkingMode.Always when capability.SupportsEffort =>
                    Loc.F("{0}={1}（强制思考，已压到最低档）",
                        "{0}={1} (forced reasoning, clamped to lowest effort)",
                        capability.EffortParam,
                        capability.ForceOffEffort ?? wire ?? Loc.T("最低档", "lowest")),
                ThinkingMode.Always => Loc.T("强制思考（无法关闭）", "Forced reasoning (cannot disable)"),
                ThinkingMode.None => Loc.T("该模型不支持思考", "This model does not support reasoning"),
                _ => Loc.T("能力未识别，未发送思考参数", "Capability unknown; no reasoning parameters sent"),
            };
        }

        if (capability.SupportsEffort)
            return Loc.F("{0}={1}（{2}）", "{0}={1} ({2})",
                capability.EffortParam,
                wire ?? capability.DefaultEffort ?? Loc.T("默认", "default"),
                explicitText);
        if (capability.Enable is not null)
            return $"{capability.Enable.Param}={capability.Enable.Value}";
        return capability.Mode == ThinkingMode.Unknown
            ? Loc.T("能力未识别，未发送思考参数", "Capability unknown; no reasoning parameters sent")
            : Loc.T("未发送思考强度参数", "No reasoning effort parameter sent");
    }
}
