namespace MultimodalTool.Core;

/// <summary>
/// 推理能力实测：在用户发起测试时，对能力库未验证的模型发 1–3 个最小请求，
/// 判断「默认是否思考 / 能否关闭 / 关闭参数是什么」，结果缓存到本机。
/// 名称匹配只用于挑候选参数，结论以实测为准。
/// </summary>
public static class CapabilityProbe
{
    private sealed record DisableCandidate(ModelParamWrite Disable, ModelParamWrite Enable, string Label);

    private static readonly DisableCandidate[] CommonCandidates =
    {
        new(new ModelParamWrite("thinking.type", "disabled"),
            new ModelParamWrite("thinking.type", "enabled"), "thinking.type"),
        new(new ModelParamWrite("enable_thinking", "false"),
            new ModelParamWrite("enable_thinking", "true"), "enable_thinking"),
    };

    /// <summary>探测并返回可缓存的覆盖结果；探测失败（网络/鉴权）时返回 null，调用方沿用能力库。</summary>
    public static async Task<CapabilityCacheEntry?> ProbeAsync(string baseUrl, string apiKey, string model,
        string proto, ModelCapability hypothesis, CancellationToken ct)
    {
        var evidence = new List<string>();

        // A：不带任何思考参数，看默认行为。
        var baseline = await ApiClient.ProbeOnceAsync(baseUrl, apiKey, model, proto,
            Array.Empty<ModelParamWrite>(), ct: ct);
        if (!baseline.Ok)
        {
            // 鉴权/网络问题不应被当成能力结论缓存，交给调用方沿用能力库。
            return null;
        }
        var baselineReasons = HasReasoning(baseline);
        evidence.Add(baselineReasons
            ? Loc.T("默认请求返回思考内容", "Default request returned reasoning content")
            : Loc.T("默认请求未返回思考内容", "Default request returned no reasoning content"));

        var capability = hypothesis.Clone();
        capability.Source = "probe";
        // 思考内容被隐藏的模型（如 OpenAI 推理系列）无法用 A 探测判断默认状态，保留 null。
        capability.DefaultOn = baselineReasons ? true : (capability.StreamsReasoning ? false : null);

        // 尝试关闭：先试能力库给出的参数，再补两个通用候选。
        var candidates = new List<DisableCandidate>();
        if (capability.Disable is not null)
            candidates.Add(new DisableCandidate(capability.Disable,
                capability.Enable ?? new ModelParamWrite(capability.Disable.Param, "true"),
                capability.Disable.Param));
        foreach (var candidate in CommonCandidates)
        {
            if (candidates.All(c => c.Disable.Param != candidate.Disable.Param))
                candidates.Add(candidate);
        }

        // 能力库已声明“强制思考且没有关闭参数”（如 Kimi K3）：A 探测确认思考存在即可，
        // 不再用无效参数骚扰接口。
        if (hypothesis.Mode == ThinkingMode.Always && hypothesis.Disable is null)
        {
            capability.Mode = ThinkingMode.Always;
            if (baselineReasons)
            {
                capability.ForceOffEffort ??= LowestEffort(capability);
                capability.MinOutput = Math.Max(capability.MinOutput, 4096);
                evidence.Add(Loc.T("实测确认默认思考，且能力库声明无关闭参数 → 强制思考",
                    "Measured default reasoning and capability registry declares no disable parameter → forced reasoning"));
            }
            else
            {
                evidence.Add(Loc.T("未观察到思考（可能隐藏或未触发），沿用能力库的强制思考判断",
                    "No reasoning observed (may be hidden or not triggered); keeping the capability registry's forced-reasoning assessment"));
            }
            return Finish(capability, baseUrl, model, proto, evidence);
        }

        // 明显不支持思考、且实测也没有思考：直接按 None 记录。
        if (hypothesis.Mode == ThinkingMode.None && !baselineReasons)
        {
            capability.Mode = ThinkingMode.None;
            capability.Disable = null;
            evidence.Add(Loc.T("实测无思考输出，按不支持思考处理",
                "No reasoning output measured; treating as reasoning unsupported"));
            return Finish(capability, baseUrl, model, proto, evidence);
        }

        var acceptedDisable = false;
        var disabled = false;
        DisableCandidate? confirmed = null;
        foreach (var candidate in candidates)
        {
            ct.ThrowIfCancellationRequested();
            var attempt = await ApiClient.ProbeOnceAsync(baseUrl, apiKey, model, proto,
                new[] { candidate.Disable }, ct: ct);
            if (!attempt.Ok)
            {
                // 400/422 表示参数不被接受；其它错误（鉴权/网络）不再继续试。
                if (attempt.StatusCode is 400 or 404 or 405 or 415 or 422)
                {
                    evidence.Add(Loc.F("{0} 不被接口接受", "{0} is not accepted by the API", candidate.Label));
                    continue;
                }
                return null;
            }

            acceptedDisable = true;
            if (!HasReasoning(attempt))
            {
                disabled = true;
                confirmed = candidate;
                evidence.Add(Loc.F("{0} 被接受且思考消失", "{0} accepted and reasoning disappeared", candidate.Label));
                break;
            }
            evidence.Add(Loc.F("{0} 被接受但仍在思考", "{0} accepted but reasoning is still present", candidate.Label));
        }

        if (disabled && confirmed is not null)
        {
            capability.Mode = ThinkingMode.Optional;
            capability.Disable = confirmed.Disable;
            capability.Enable = confirmed.Enable;
            capability.StreamsReasoning = true;
        }
        else if (baselineReasons)
        {
            // 有思考、但没有任何关闭参数生效（或被明确拒绝）：强制思考。
            capability.Mode = ThinkingMode.Always;
            capability.Disable = null;
            capability.ForceOffEffort ??= LowestEffort(capability);
            capability.MinOutput = Math.Max(capability.MinOutput, 4096);
            evidence.Add(acceptedDisable
                ? Loc.T("关闭参数无效，判定为强制思考", "Disable parameter ineffective; classified as forced reasoning")
                : Loc.T("无可用的关闭参数，判定为强制思考", "No working disable parameter; classified as forced reasoning"));
        }
        else if (hypothesis.Mode is ThinkingMode.Optional or ThinkingMode.Unknown)
        {
            // 默认不思考，且接口不接受关闭参数：按“可不思考”记录，但仍保留能力库强度信息。
            capability.Mode = ThinkingMode.Optional;
            capability.Disable = null;
            evidence.Add(Loc.T("默认不思考；接口不接受关闭参数", "Reasoning off by default; API rejects the disable parameter"));
        }
        else
        {
            capability.Mode = hypothesis.Mode;
            evidence.Add(Loc.T("未观察到思考，沿用能力库判断", "No reasoning observed; keeping the capability registry assessment"));
        }

        return Finish(capability, baseUrl, model, proto, evidence);
    }

    private static CapabilityCacheEntry Finish(ModelCapability capability, string baseUrl, string model,
        string proto, List<string> evidence)
        => CapabilityCacheEntry.FromCapability(capability, ApiClient.NormalizeBase(baseUrl),
            model, proto, string.Join(Loc.T("；", "; "), evidence));

    private static bool HasReasoning(StreamResult result)
        => result.ReasoningChars > 0 || result.ReasoningTokens is > 0;

    private static string? LowestEffort(ModelCapability capability)
        => capability.EffortValues.Count > 0
            ? capability.EffortValues[0]
            : capability.ForceOffEffort;
}
