using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MultimodalTool.Core;

public enum AuthCheckStatus
{
    Pass,
    Warn,
    Fail,
    Skip,
    Error,
}

public sealed class AuthCheckResult
{
    public string Name { get; init; } = "";
    public AuthCheckStatus Status { get; init; }
    public string Summary { get; init; } = "";
    public string Detail { get; init; } = "";
    public string Raw { get; init; } = "";

    public string StatusText => Status switch
    {
        AuthCheckStatus.Pass => "通过",
        AuthCheckStatus.Warn => "警告",
        AuthCheckStatus.Fail => "未通过",
        AuthCheckStatus.Skip => "跳过",
        _ => "出错",
    };

    public string StatusGlyph => Status switch
    {
        AuthCheckStatus.Pass => "✓",
        AuthCheckStatus.Warn => "!",
        AuthCheckStatus.Fail => "✕",
        AuthCheckStatus.Skip => "–",
        _ => "×",
    };
}

public sealed class AuthenticityReport
{
    public string Model { get; init; } = "";
    public string BaseUrl { get; init; } = "";
    public string Protocol { get; init; } = "";
    public string ReturnedModel { get; set; } = "";
    public DateTime At { get; init; } = DateTime.Now;
    public List<AuthCheckResult> Checks { get; init; } = new();
    public long ElapsedMs { get; set; }
}

/// <summary>
/// 海外模型“掺水”检测：按 CoreCode《怎么检测 Claude 中转有没有掺水》的方法，
/// 验证响应格式 / 提示缓存读写 / 思考签名校验三项行为，而不是问模型“你是谁”。
/// 结论只证明上游是否为 Anthropic 官方，不证明具体档位。
/// </summary>
public static class AuthenticityTest
{
    private sealed record HttpResult(int Status, string Body, string? Error, long Ms)
    {
        public bool Ok => Error is null && Status is >= 200 and < 300;
    }

    public static async Task<AuthenticityReport> RunAsync(string baseUrl, string apiKey, string model,
        string proto, IProgress<string>? progress, CancellationToken ct)
    {
        var report = new AuthenticityReport
        {
            Model = model,
            BaseUrl = baseUrl,
            Protocol = proto,
        };
        var sw = Stopwatch.StartNew();
        var isAnthropic = proto == "anthropic";

        // 一、响应格式与用量字段
        progress?.Report("1/3 检查响应格式与用量字段…");
        var format = await CheckFormatAsync(baseUrl, apiKey, model, proto, report, ct);
        report.Checks.Add(format);

        if (!isAnthropic)
        {
            report.Checks.Add(new AuthCheckResult
            {
                Name = "二、提示缓存读写",
                Status = AuthCheckStatus.Skip,
                Summary = "仅 Anthropic Messages 协议可做缓存字段验证",
                Detail = "当前协议为 OpenAI 兼容。Claude 中转需把「协议」切换为 Anthropic 后重测；" +
                         "OpenAI 系模型的缓存字段（cached_tokens）格式不同，不能作为掺水判据。",
            });
            report.Checks.Add(new AuthCheckResult
            {
                Name = "三、思考签名校验",
                Status = AuthCheckStatus.Skip,
                Summary = "仅 Anthropic Messages 协议提供思考块签名",
                Detail = "思考签名是 Anthropic 官方 API 特有的字段，其他协议没有等价物。",
            });
            report.ElapsedMs = sw.ElapsedMilliseconds;
            return report;
        }

        // 二、提示缓存：写入后能读回
        progress?.Report("2/3 检查提示缓存读写（约 2 万 token，发两次）…");
        var cache = await CheckCacheAsync(baseUrl, apiKey, model, report, ct);
        report.Checks.Add(cache);

        // 三、思考签名：改一个字符应被 400 拒绝
        progress?.Report("3/3 检查思考块签名校验…");
        var signature = await CheckSignatureAsync(baseUrl, apiKey, model, report, ct);
        report.Checks.Add(signature);

        report.ElapsedMs = sw.ElapsedMilliseconds;
        return report;
    }

    // ── 一、响应格式 ──────────────────────────────────────────────

    private static async Task<AuthCheckResult> CheckFormatAsync(string baseUrl, string apiKey,
        string model, string proto, AuthenticityReport report, CancellationToken ct)
    {
        var path = proto == "anthropic" ? "/v1/messages" : "/v1/chat/completions";
        var body = proto == "anthropic"
            ? new JsonObject
            {
                ["model"] = model,
                ["max_tokens"] = 16,
                ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = "只回复：OK" }),
            }
            : new JsonObject
            {
                ["model"] = model,
                ["max_tokens"] = 16,
                ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = "只回复：OK" }),
            };
        var response = await PostAsync(baseUrl, apiKey, proto, path, body.ToJsonString(), 120, ct);
        if (!response.Ok)
            return Error("一、响应格式与用量字段", response);

        try
        {
            using var doc = JsonDocument.Parse(response.Body);
            var root = doc.RootElement;
            var returnedModel = root.TryGetProperty("model", out var m) ? m.GetString() ?? "" : "";
            report.ReturnedModel = returnedModel;
            var id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
            var type = root.TryGetProperty("type", out var typeEl) ? typeEl.GetString() ?? "" : "";
            var usage = root.TryGetProperty("usage", out var usageEl) ? usageEl : default;
            var hasUsage = usage.ValueKind == JsonValueKind.Object;
            var usageKeys = hasUsage ? string.Join(",", usage.EnumerateObject().Select(p => p.Name)) : "(无)";

            var problems = new List<string>();
            if (proto == "anthropic")
            {
                if (type != "message") problems.Add($"type={type}（官方应为 message）");
                if (!id.StartsWith("msg_", StringComparison.Ordinal)) problems.Add($"id 不以 msg_ 开头");
                if (!hasUsage || !usage.TryGetProperty("input_tokens", out _)
                    || !usage.TryGetProperty("output_tokens", out _))
                    problems.Add("usage 缺少 input_tokens / output_tokens");
            }
            else
            {
                var obj = root.TryGetProperty("object", out var objEl) ? objEl.GetString() ?? "" : "";
                if (obj != "chat.completion") problems.Add($"object={obj}（官方应为 chat.completion）");
                if (hasUsage
                    && (!usage.TryGetProperty("prompt_tokens", out _) || !usage.TryGetProperty("completion_tokens", out _)))
                    problems.Add("usage 缺少 prompt_tokens / completion_tokens");
            }

            var modelMismatch = returnedModel.Length > 0
                                && !returnedModel.Equals(model, StringComparison.OrdinalIgnoreCase);
            var detail = $"请求模型：{model}\n返回模型：{(returnedModel.Length > 0 ? returnedModel : "(未返回)")}\n" +
                         $"响应 id：{(id.Length > 0 ? id : "(无)")}\nusage 字段：{usageKeys}" +
                         (modelMismatch
                             ? "\n注意：返回模型与请求不一致。官方安全回退也会出现，但需要结合账单与档位判断。"
                             : "");
            return new AuthCheckResult
            {
                Name = "一、响应格式与用量字段",
                Status = problems.Count == 0 ? AuthCheckStatus.Pass : AuthCheckStatus.Fail,
                Summary = problems.Count == 0
                    ? "响应结构符合官方 Messages 接口"
                    : "响应结构不符合官方接口",
                Detail = string.Join("\n", problems.Concat(new[] { detail })),
                Raw = Truncate(response.Body, 1500),
            };
        }
        catch (JsonException)
        {
            return new AuthCheckResult
            {
                Name = "一、响应格式与用量字段",
                Status = AuthCheckStatus.Fail,
                Summary = "响应不是合法 JSON",
                Detail = Truncate(response.Body, 800),
                Raw = Truncate(response.Body, 1500),
            };
        }
    }

    // ── 二、提示缓存 ──────────────────────────────────────────────

    private static async Task<AuthCheckResult> CheckCacheAsync(string baseUrl, string apiKey,
        string model, AuthenticityReport report, CancellationToken ct)
    {
        var corpus = CacheCorpus();
        JsonObject Body() => new()
        {
            ["model"] = model,
            ["max_tokens"] = 8,
            ["system"] = new JsonArray(new JsonObject
            {
                ["type"] = "text",
                ["text"] = corpus,
                ["cache_control"] = new JsonObject { ["type"] = "ephemeral" },
            }),
            ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = "只回复：OK" }),
        };

        var first = await PostAsync(baseUrl, apiKey, "anthropic", "/v1/messages", Body().ToJsonString(), 180, ct);
        if (!first.Ok) return Error("二、提示缓存读写", first);
        long creation1 = 0, read1 = 0;
        try
        {
            using var doc = JsonDocument.Parse(first.Body);
            if (doc.RootElement.TryGetProperty("usage", out var usage))
            {
                creation1 = Num(usage, "cache_creation_input_tokens");
                read1 = Num(usage, "cache_read_input_tokens");
            }
        }
        catch (JsonException) { /* 交给下面统一判定 */ }

        await Task.Delay(400, ct);
        var second = await PostAsync(baseUrl, apiKey, "anthropic", "/v1/messages", Body().ToJsonString(), 180, ct);
        if (!second.Ok) return Error("二、提示缓存读写", second);
        long creation2 = 0, read2 = 0, input2 = 0;
        try
        {
            using var doc = JsonDocument.Parse(second.Body);
            if (doc.RootElement.TryGetProperty("usage", out var usage))
            {
                creation2 = Num(usage, "cache_creation_input_tokens");
                read2 = Num(usage, "cache_read_input_tokens");
                input2 = Num(usage, "input_tokens");
            }
        }
        catch (JsonException) { }

        var detail = $"第一次：cache_creation={creation1}, cache_read={read1}\n" +
                     $"第二次：cache_creation={creation2}, cache_read={read2}, input_tokens={input2}";
        if (creation1 == 0 && read1 == 0 && read2 == 0)
        {
            return new AuthCheckResult
            {
                Name = "二、提示缓存读写",
                Status = AuthCheckStatus.Fail,
                Summary = "两次都没有缓存字段：上游不支持 Anthropic 缓存，或用量由中转自算",
                Detail = detail,
                Raw = Truncate(first.Body + "\n---\n" + second.Body, 2000),
            };
        }
        if (creation1 > 0 && read2 == 0)
        {
            return new AuthCheckResult
            {
                Name = "二、提示缓存读写",
                Status = AuthCheckStatus.Fail,
                Summary = "缓存写入了却读不回：请求可能落到不同账号",
                Detail = detail,
                Raw = Truncate(second.Body, 1500),
            };
        }
        var close = creation1 > 0 && read2 > 0
                    && Math.Abs(read2 - creation1) <= Math.Max(64, creation1 * 0.25);
        return new AuthCheckResult
        {
            Name = "二、提示缓存读写",
            Status = close ? AuthCheckStatus.Pass : AuthCheckStatus.Warn,
            Summary = close
                ? "缓存可写入、可读回，字段量级一致"
                : "缓存字段存在，但读回量与写入量差距较大",
            Detail = detail,
            Raw = Truncate(second.Body, 1500),
        };
    }

    // ── 三、思考签名 ──────────────────────────────────────────────

    private static async Task<AuthCheckResult> CheckSignatureAsync(string baseUrl, string apiKey,
        string model, AuthenticityReport report, CancellationToken ct)
    {
        var adaptive = IsAdaptiveThinkingModel(model);
        var firstBody = new JsonObject
        {
            ["model"] = model,
            ["max_tokens"] = 2048,
            ["thinking"] = adaptive
                ? new JsonObject { ["type"] = "adaptive" }
                : new JsonObject { ["type"] = "enabled", ["budget_tokens"] = 1024 },
            ["tools"] = new JsonArray(new JsonObject
            {
                ["name"] = "get_time",
                ["description"] = "返回当前时间",
                ["input_schema"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() },
            }),
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = "先思考，然后调用 get_time 工具，不要直接回答。",
            }),
        };
        var first = await PostAsync(baseUrl, apiKey, "anthropic", "/v1/messages",
            firstBody.ToJsonString(), 180, ct);
        if (!first.Ok) return Error("三、思考签名校验", first);

        JsonArray content;
        string? signature = null, toolUseId = null;
        try
        {
            using var doc = JsonDocument.Parse(first.Body);
            if (!doc.RootElement.TryGetProperty("content", out var contentEl)
                || contentEl.ValueKind != JsonValueKind.Array)
                return Skip("三、思考签名校验", "响应中没有 content 数组");
            content = (JsonArray)JsonNode.Parse(contentEl.GetRawText())!;
            foreach (var block in content)
            {
                var type = block?["type"]?.GetValue<string>();
                if (type == "thinking" && block?["signature"] is { } signatureNode)
                    signature = signatureNode.GetValue<string>();
                if (type == "tool_use")
                    toolUseId = block?["id"]?.GetValue<string>();
            }
        }
        catch (Exception ex)
        {
            return Skip("三、思考签名校验", "无法解析响应：" + ex.Message);
        }

        if (signature is null || toolUseId is null)
        {
            return new AuthCheckResult
            {
                Name = "三、思考签名校验",
                Status = AuthCheckStatus.Skip,
                Summary = "没有拿到带签名的思考块与工具调用",
                Detail = "可能原因：模型不支持扩展思考、上游隐藏思考内容，或转换层丢弃了 thinking/tool_use 块。\n" +
                         "没有签名就无法验证上游是否校验它。",
                Raw = Truncate(first.Body, 2000),
            };
        }

        JsonObject Round2(JsonArray assistantContent) => new()
        {
            ["model"] = model,
            ["max_tokens"] = 2048,
            ["thinking"] = adaptive
                ? new JsonObject { ["type"] = "adaptive" }
                : new JsonObject { ["type"] = "enabled", ["budget_tokens"] = 1024 },
            ["tools"] = new JsonArray(new JsonObject
            {
                ["name"] = "get_time",
                ["description"] = "返回当前时间",
                ["input_schema"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() },
            }),
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "user", ["content"] = "先思考，然后调用 get_time 工具，不要直接回答。" },
                new JsonObject { ["role"] = "assistant", ["content"] = assistantContent.DeepClone() },
                new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = new JsonArray(new JsonObject
                    {
                        ["type"] = "tool_result",
                        ["tool_use_id"] = toolUseId,
                        ["content"] = "2026-11-26T00:00:00Z",
                    }),
                }),
        };

        var original = await PostAsync(baseUrl, apiKey, "anthropic", "/v1/messages",
            Round2(content).ToJsonString(), 120, ct);
        var tamperedContent = (JsonArray)content.DeepClone();
        foreach (var block in tamperedContent)
        {
            if (block?["type"]?.GetValue<string>() != "thinking") continue;
            var sig = block["signature"]?.GetValue<string>();
            if (string.IsNullOrEmpty(sig)) continue;
            block["signature"] = Tamper(sig);
            break;
        }
        var tampered = await PostAsync(baseUrl, apiKey, "anthropic", "/v1/messages",
            Round2(tamperedContent).ToJsonString(), 120, ct);

        var detail = $"原样回传：HTTP {original.Status}\n篡改签名：HTTP {tampered.Status}\n" +
                     $"篡改后响应：{Truncate(tampered.Body, 500)}";
        if (original.Ok && tampered.Status == 400)
        {
            return new AuthCheckResult
            {
                Name = "三、思考签名校验",
                Status = AuthCheckStatus.Pass,
                Summary = "原样通过、篡改签名被 400 拒绝：上游在按 Anthropic 规则校验签名",
                Detail = detail,
                Raw = Truncate(tampered.Body, 1200),
            };
        }
        if (tampered.Ok)
        {
            return new AuthCheckResult
            {
                Name = "三、思考签名校验",
                Status = AuthCheckStatus.Fail,
                Summary = "篡改后的签名仍被接受：上游没有校验思考签名，很可能不是 Anthropic 官方",
                Detail = detail,
                Raw = Truncate(tampered.Body, 1200),
            };
        }
        if (!original.Ok)
        {
            return new AuthCheckResult
            {
                Name = "三、思考签名校验",
                Status = AuthCheckStatus.Warn,
                Summary = "原样回传也被拒绝，无法完成对照",
                Detail = detail + "\n可能是请求构造、账号权限或协议转换问题。",
                Raw = Truncate(original.Body, 1200),
            };
        }
        return new AuthCheckResult
        {
            Name = "三、思考签名校验",
            Status = AuthCheckStatus.Warn,
            Summary = $"篡改签名返回 HTTP {tampered.Status}（非预期的 400）",
            Detail = detail,
            Raw = Truncate(tampered.Body, 1200),
        };
    }

    // ── HTTP / 工具 ──────────────────────────────────────────────

    private static async Task<HttpResult> PostAsync(string baseUrl, string apiKey, string proto,
        string path, string json, int timeoutSeconds, CancellationToken ct)
    {
        var url = ApiClient.Endpoint(baseUrl, path);
        var uri = new Uri(url);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        var sw = Stopwatch.StartNew();
        try
        {
            using var response = await ApiClient.SendForTestAsync(() =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                };
                foreach (var (key, value) in ApiClient.Headers(proto, apiKey))
                    if (key is not ("Content-Type" or "Accept"))
                        request.Headers.TryAddWithoutValidation(key, value);
                // 部分中转要求 Bearer；x-api-key 与 Authorization 同时带上，官方会取后者。
                if (!request.Headers.Contains("Authorization") && !string.IsNullOrWhiteSpace(apiKey))
                    request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + apiKey);
                return request;
            }, uri, cts.Token);
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            sw.Stop();
            return new HttpResult((int)response.StatusCode, body, null, sw.ElapsedMilliseconds);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new HttpResult(0, "", $"请求超时（{timeoutSeconds}s）", sw.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            return new HttpResult(0, "", ex.Message, sw.ElapsedMilliseconds);
        }
    }

    private static AuthCheckResult Error(string name, HttpResult response) => new()
    {
        Name = name,
        Status = AuthCheckStatus.Error,
        Summary = response.Error ?? $"HTTP {response.Status}",
        Detail = response.Error is not null
            ? "网络层失败，未取得上游响应。"
            : "上游返回错误：" + Truncate(response.Body, 800),
        Raw = Truncate(response.Body, 1500),
    };

    private static AuthCheckResult Skip(string name, string detail) => new()
    {
        Name = name,
        Status = AuthCheckStatus.Skip,
        Summary = "无法完成该项检测",
        Detail = detail,
    };

    private static long Num(JsonElement usage, string key)
        => usage.TryGetProperty(key, out var value) && value.TryGetInt64(out var number) ? number : 0;

    private static bool IsAdaptiveThinkingModel(string model)
    {
        var m = (model ?? "").ToLowerInvariant();
        return m.Contains("4-6") || m.Contains("4.6") || m.Contains("4-7") || m.Contains("4.7")
               || m.Contains("opus-5") || m.Contains("sonnet-5") || m.Contains("haiku-5")
               || m.Contains("fable");
    }

    private static string Tamper(string signature)
        => signature.Length < 2
            ? signature + "x"
            : signature[..^1] + (signature[^1] == 'A' ? 'B' : 'A');

    private static string Truncate(string text, int max)
        => string.IsNullOrEmpty(text) ? "" : text.Length <= max ? text : text[..max] + "…";

    /// <summary>约 2 万 token 的可缓存文本，每次带随机 nonce，避免命中上一次的缓存。</summary>
    private static string CacheCorpus()
    {
        var nonce = Guid.NewGuid().ToString("N");
        var sb = new StringBuilder(40000);
        sb.Append("缓存探测文档，会话标识 ").Append(nonce)
          .Append("。以下内容用于验证提示缓存是否真实生效，请勿摘要。\n");
        var subjects = new[]
        {
            "网关", "缓存", "限流", "计量", "重试", "审计", "灰度", "回滚", "预热", "路由",
            "证书", "连接池", "超时", "队列", "降级", "熔断", "采样", "归档", "密钥", "配额",
        };
        var verbs = new[]
        {
            "需要", "应当", "必须", "建议", "可以", "不得", "优先", "逐步", "统一", "分别",
        };
        var objects = new[]
        {
            "按端点记录调用量与错误码", "在高峰期保留足够的连接余量", "对失败请求执行指数退避",
            "把配置变更纳入审计日志", "按租户隔离密钥与配额", "在发布前完成容量压测",
            "对慢请求打点并定期复核", "将缓存命中率纳入日报", "对异常流量设置告警阈值",
            "保留最近三十天的调用明细",
        };
        var i = 0;
        while (sb.Length < 36000)
        {
            i++;
            sb.Append(i.ToString("D4")).Append("．")
              .Append(subjects[i % subjects.Length]).Append(verbs[(i / 3) % verbs.Length]).Append("，")
              .Append(objects[(i / 7) % objects.Length]).Append("；对应批次 ")
              .Append(nonce[..8]).Append('-').Append(i % 97)
              .Append(" 的验收口径以监控面板与账单为准。\n");
        }
        return sb.ToString();
    }
}
