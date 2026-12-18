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
        AuthCheckStatus.Pass => Loc.T("通过", "Pass"),
        AuthCheckStatus.Warn => Loc.T("警告", "Warning"),
        AuthCheckStatus.Fail => Loc.T("未通过", "Fail"),
        AuthCheckStatus.Skip => Loc.T("跳过", "Skipped"),
        _ => Loc.T("出错", "Error"),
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
        progress?.Report(Loc.T("1/3 检查响应格式与用量字段…", "1/3 Checking response format and usage fields…"));
        var format = await CheckFormatAsync(baseUrl, apiKey, model, proto, report, ct);
        report.Checks.Add(format);

        if (!isAnthropic)
        {
            report.Checks.Add(new AuthCheckResult
            {
                Name = Loc.T("二、提示缓存读写", "2. Prompt Cache Read/Write"),
                Status = AuthCheckStatus.Skip,
                Summary = Loc.T("仅 Anthropic Messages 协议可做缓存字段验证",
                    "Cache field verification is only available for the Anthropic Messages protocol"),
                Detail = Loc.T(
                    "当前协议为 OpenAI 兼容。Claude 中转需把「协议」切换为 Anthropic 后重测；" +
                    "OpenAI 系模型的缓存字段（cached_tokens）格式不同，不能作为掺水判据。",
                    "The current protocol is OpenAI-compatible. To test a Claude relay, switch Protocol to " +
                    "Anthropic and run the check again; OpenAI-style models use a different cache field " +
                    "(cached_tokens), so it cannot serve as an authenticity criterion."),
            });
            report.Checks.Add(new AuthCheckResult
            {
                Name = Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
                Status = AuthCheckStatus.Skip,
                Summary = Loc.T("仅 Anthropic Messages 协议提供思考块签名",
                    "Thinking block signatures are only provided by the Anthropic Messages protocol"),
                Detail = Loc.T("思考签名是 Anthropic 官方 API 特有的字段，其他协议没有等价物。",
                    "The thinking signature is specific to the official Anthropic API; other protocols have no equivalent."),
            });
            report.ElapsedMs = sw.ElapsedMilliseconds;
            return report;
        }

        // 二、提示缓存：写入后能读回
        progress?.Report(Loc.T("2/3 检查提示缓存读写（约 2 万 token，发两次）…",
            "2/3 Checking prompt cache read/write (~20K tokens, two requests)…"));
        var cache = await CheckCacheAsync(baseUrl, apiKey, model, report, ct);
        report.Checks.Add(cache);

        // 三、思考签名：改一个字符应被 400 拒绝
        progress?.Report(Loc.T("3/3 检查思考块签名校验…", "3/3 Checking thinking block signature verification…"));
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
            return Error(Loc.T("一、响应格式与用量字段", "1. Response Format & Usage Fields"), response);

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
            var usageKeys = hasUsage
                ? string.Join(",", usage.EnumerateObject().Select(p => p.Name))
                : Loc.T("(无)", "(none)");

            var problems = new List<string>();
            if (proto == "anthropic")
            {
                if (type != "message")
                    problems.Add(Loc.F("type={0}（官方应为 message）", "type={0} (expected message)", type));
                if (!id.StartsWith("msg_", StringComparison.Ordinal))
                    problems.Add(Loc.T("id 不以 msg_ 开头", "id does not start with msg_"));
                if (!hasUsage || !usage.TryGetProperty("input_tokens", out _)
                    || !usage.TryGetProperty("output_tokens", out _))
                    problems.Add(Loc.T("usage 缺少 input_tokens / output_tokens", "usage is missing input_tokens / output_tokens"));
            }
            else
            {
                var obj = root.TryGetProperty("object", out var objEl) ? objEl.GetString() ?? "" : "";
                if (obj != "chat.completion")
                    problems.Add(Loc.F("object={0}（官方应为 chat.completion）", "object={0} (expected chat.completion)", obj));
                if (hasUsage
                    && (!usage.TryGetProperty("prompt_tokens", out _) || !usage.TryGetProperty("completion_tokens", out _)))
                    problems.Add(Loc.T("usage 缺少 prompt_tokens / completion_tokens", "usage is missing prompt_tokens / completion_tokens"));
            }

            var modelMismatch = returnedModel.Length > 0
                                && !returnedModel.Equals(model, StringComparison.OrdinalIgnoreCase);
            var detail = Loc.F(
                "请求模型：{0}\n返回模型：{1}\n响应 id：{2}\nusage 字段：{3}",
                "Requested model: {0}\nReturned model: {1}\nResponse id: {2}\nusage fields: {3}",
                model,
                returnedModel.Length > 0 ? returnedModel : Loc.T("(未返回)", "(none returned)"),
                id.Length > 0 ? id : Loc.T("(无)", "(none)"),
                usageKeys) +
                (modelMismatch
                    ? Loc.T("\n注意：返回模型与请求不一致。官方安全回退也会出现，但需要结合账单与档位判断。",
                        "\nNote: the returned model does not match the requested model. Official safety fallback can also cause this; confirm against billing and tier.")
                    : "");
            return new AuthCheckResult
            {
                Name = Loc.T("一、响应格式与用量字段", "1. Response Format & Usage Fields"),
                Status = problems.Count == 0 ? AuthCheckStatus.Pass : AuthCheckStatus.Fail,
                Summary = problems.Count == 0
                    ? Loc.T("响应结构符合官方 Messages 接口", "Response structure matches the official Messages API")
                    : Loc.T("响应结构不符合官方接口", "Response structure does not match the official API"),
                Detail = string.Join("\n", problems.Concat(new[] { detail })),
                Raw = Truncate(response.Body, 1500),
            };
        }
        catch (JsonException)
        {
            return new AuthCheckResult
            {
                Name = Loc.T("一、响应格式与用量字段", "1. Response Format & Usage Fields"),
                Status = AuthCheckStatus.Fail,
                Summary = Loc.T("响应不是合法 JSON", "Response is not valid JSON"),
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
        if (!first.Ok) return Error(Loc.T("二、提示缓存读写", "2. Prompt Cache Read/Write"), first);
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
        if (!second.Ok) return Error(Loc.T("二、提示缓存读写", "2. Prompt Cache Read/Write"), second);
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

        var detail = Loc.F(
            "第一次：cache_creation={0}, cache_read={1}\n第二次：cache_creation={2}, cache_read={3}, input_tokens={4}",
            "First call: cache_creation={0}, cache_read={1}\nSecond call: cache_creation={2}, cache_read={3}, input_tokens={4}",
            creation1, read1, creation2, read2, input2);
        if (creation1 == 0 && read1 == 0 && read2 == 0)
        {
            return new AuthCheckResult
            {
                Name = Loc.T("二、提示缓存读写", "2. Prompt Cache Read/Write"),
                Status = AuthCheckStatus.Fail,
                Summary = Loc.T("两次都没有缓存字段：上游不支持 Anthropic 缓存，或用量由中转自算",
                    "No cache fields in either call: upstream does not support Anthropic caching, or usage is calculated by the relay"),
                Detail = detail,
                Raw = Truncate(first.Body + "\n---\n" + second.Body, 2000),
            };
        }
        if (creation1 > 0 && read2 == 0)
        {
            return new AuthCheckResult
            {
                Name = Loc.T("二、提示缓存读写", "2. Prompt Cache Read/Write"),
                Status = AuthCheckStatus.Fail,
                Summary = Loc.T("缓存写入了却读不回：请求可能落到不同账号",
                    "Cache was written but could not be read back: requests may be hitting different accounts"),
                Detail = detail,
                Raw = Truncate(second.Body, 1500),
            };
        }
        var close = creation1 > 0 && read2 > 0
                    && Math.Abs(read2 - creation1) <= Math.Max(64, creation1 * 0.25);
        return new AuthCheckResult
        {
            Name = Loc.T("二、提示缓存读写", "2. Prompt Cache Read/Write"),
            Status = close ? AuthCheckStatus.Pass : AuthCheckStatus.Warn,
            Summary = close
                ? Loc.T("缓存可写入、可读回，字段量级一致", "Cache can be written and read back, and token counts are consistent")
                : Loc.T("缓存字段存在，但读回量与写入量差距较大",
                    "Cache fields are present, but the read-back count differs significantly from the written count"),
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
        if (!first.Ok)
            return Error(Loc.T("三、思考签名校验", "3. Thinking Signature Verification"), first);

        JsonArray content;
        string? signature = null, toolUseId = null;
        try
        {
            using var doc = JsonDocument.Parse(first.Body);
            if (!doc.RootElement.TryGetProperty("content", out var contentEl)
                || contentEl.ValueKind != JsonValueKind.Array)
                return Skip(Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
                    Loc.T("响应中没有 content 数组", "Response does not contain a content array"));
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
            return Skip(Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
                Loc.F("无法解析响应：{0}", "Failed to parse response: {0}", ex.Message));
        }

        if (signature is null || toolUseId is null)
        {
            return new AuthCheckResult
            {
                Name = Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
                Status = AuthCheckStatus.Skip,
                Summary = Loc.T("没有拿到带签名的思考块与工具调用",
                    "No signed thinking block or tool call was returned"),
                Detail = Loc.T(
                    "可能原因：模型不支持扩展思考、上游隐藏思考内容，或转换层丢弃了 thinking/tool_use 块。\n" +
                    "没有签名就无法验证上游是否校验它。",
                    "Possible causes: the model does not support extended thinking, upstream hides thinking " +
                    "content, or the conversion layer drops thinking/tool_use blocks.\n" +
                    "Without a signature, we cannot verify whether upstream validates it."),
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

        var detail = Loc.F(
            "原样回传：HTTP {0}\n篡改签名：HTTP {1}\n篡改后响应：{2}",
            "Replayed as-is: HTTP {0}\nTampered signature: HTTP {1}\nResponse after tampering: {2}",
            original.Status, tampered.Status, Truncate(tampered.Body, 500));
        if (original.Ok && tampered.Status == 400)
        {
            return new AuthCheckResult
            {
                Name = Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
                Status = AuthCheckStatus.Pass,
                Summary = Loc.T("原样通过、篡改签名被 400 拒绝：上游在按 Anthropic 规则校验签名",
                    "Replay succeeded and tampered signature was rejected with 400: upstream validates signatures per Anthropic rules"),
                Detail = detail,
                Raw = Truncate(tampered.Body, 1200),
            };
        }
        if (tampered.Ok)
        {
            return new AuthCheckResult
            {
                Name = Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
                Status = AuthCheckStatus.Fail,
                Summary = Loc.T("篡改后的签名仍被接受：上游没有校验思考签名，很可能不是 Anthropic 官方",
                    "Tampered signature was still accepted: upstream does not validate thinking signatures and is likely not official Anthropic"),
                Detail = detail,
                Raw = Truncate(tampered.Body, 1200),
            };
        }
        if (!original.Ok)
        {
            return new AuthCheckResult
            {
                Name = Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
                Status = AuthCheckStatus.Warn,
                Summary = Loc.T("原样回传也被拒绝，无法完成对照",
                    "Even the unmodified replay was rejected; comparison could not be completed"),
                Detail = detail + Loc.T("\n可能是请求构造、账号权限或协议转换问题。",
                    "\nThis may be a request format, account permission, or protocol conversion issue."),
                Raw = Truncate(original.Body, 1200),
            };
        }
        return new AuthCheckResult
        {
            Name = Loc.T("三、思考签名校验", "3. Thinking Signature Verification"),
            Status = AuthCheckStatus.Warn,
            Summary = Loc.F("篡改签名返回 HTTP {0}（非预期的 400）",
                "Tampered signature returned HTTP {0} (expected 400)", tampered.Status),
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
            return new HttpResult(0, "", Loc.F("请求超时（{0}s）", "Request timed out ({0}s)", timeoutSeconds), sw.ElapsedMilliseconds);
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
            ? Loc.T("网络层失败，未取得上游响应。", "Network failure; no response received from upstream.")
            : Loc.T("上游返回错误：", "Upstream returned an error: ") + Truncate(response.Body, 800),
        Raw = Truncate(response.Body, 1500),
    };

    private static AuthCheckResult Skip(string name, string detail) => new()
    {
        Name = name,
        Status = AuthCheckStatus.Skip,
        Summary = Loc.T("无法完成该项检测", "This check could not be completed"),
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
