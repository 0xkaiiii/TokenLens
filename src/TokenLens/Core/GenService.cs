using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MultimodalTool.Core;

public static class GenService
{
    /// <summary>按模型名归类：文生图 / 文生视频 / 对话（含多模态理解）。</summary>
    public static ModelKind Classify(string model)
    {
        var m = (model ?? "").ToLowerInvariant();
        if (VideoKeywords.Any(m.Contains)) return ModelKind.Video;
        if (ImageKeywords.Any(m.Contains)) return ModelKind.Image;
        return ModelKind.Chat;
    }

    private static readonly string[] VideoKeywords =
    {
        "video", "seedance", "veo", "sora", "cogvideo", "runway", "pika", "luma",
        "hailuo", "vidu", "keling-video", "kling-video", "wan2", "wanx-video",
        "hunyuanvideo", "lightricks", "ltx-video",
    };

    private static readonly string[] ImageKeywords =
    {
        "image", "dall-e", "gpt-image", "flux", "stable-diffusion", "sdxl", "sd3",
        "seedream", "imagen", "midjourney", "nano-banana", "kolors",
        "kling-image", "recraft", "ideogram", "hidream", "playground-v",
    };

    private static readonly string[] ImagePromptsZh =
    {
        "一只橘猫坐在窗台上看雨，电影感光影，柔和逆光，高清细节。",
        "雨夜的赛博朋克街道，霓虹灯倒映在积水里，远景虚化，35mm 胶片质感。",
        "清晨的高原湖泊，雪山倒影，薄雾，长曝光，冷暖对比。",
        "未来城市天际线日落，玻璃幕墙反射金色光线，超广角，建筑摄影。",
        "手绘水彩风格的江南水乡，乌篷船，粉墙黛瓦，留白构图。",
        "一只柴犬戴着飞行员护目镜站在草地上，逆光，浅景深，杂志封面质感。",
        "极简产品摄影：白色背景上的一杯手冲咖啡，柔和阴影，微距。",
        "深秋银杏大道，落叶铺满路面，暖黄色调，行人剪影，低角度。",
        "宇航员站在月球表面望向地球，硬光，宏大构图，科幻写实。",
        "复古蒸汽朋克机械钟表特写，黄铜质感，暖光，细节丰富。",
        "日式庭院，雨后青苔与石灯笼，湿润质感，安静氛围，自然光。",
        "抽象流体艺术，蓝紫色渐变颜料在水中扩散，高对比，超清纹理。",
    };

    private static readonly string[] ImagePromptsEn =
    {
        "An orange tabby cat sitting on a windowsill watching the rain, cinematic lighting, soft backlight, high detail.",
        "A cyberpunk street on a rainy night, neon lights reflected in puddles, blurred background, 35mm film look.",
        "A highland lake at dawn, snow-capped mountains reflected in the water, light mist, long exposure, warm-cool contrast.",
        "A futuristic city skyline at sunset, glass facades reflecting golden light, ultra-wide angle, architectural photography.",
        "A hand-painted watercolor Jiangnan water town, covered boat, white walls and dark tiles, generous negative space.",
        "A Shiba Inu wearing aviator goggles standing on grass, backlight, shallow depth of field, magazine cover quality.",
        "Minimalist product photography: a cup of pour-over coffee on a white background, soft shadows, macro.",
        "A ginkgo avenue in late autumn, fallen leaves covering the path, warm golden tones, pedestrian silhouettes, low angle.",
        "An astronaut standing on the lunar surface looking toward Earth, hard light, epic composition, sci-fi realism.",
        "Close-up of a vintage steampunk mechanical clock, brass texture, warm light, rich detail.",
        "A Japanese garden after rain, moss and stone lanterns, wet textures, quiet atmosphere, natural light.",
        "Abstract fluid art, blue and purple pigment dispersing in water, high contrast, ultra-sharp texture.",
    };

    private static readonly string[] VideoPromptsZh =
    {
        "一只橘猫走过雨中的窗台，镜头缓慢跟随，雨水滴落，浅景深。",
        "无人机俯拍海岸线，海浪拍打礁石，夕阳金光，缓慢推进。",
        "城市夜景延时：车流光轨从画面划过，霓虹闪烁，镜头固定。",
        "森林小径的主观视角，晨雾流动，阳光透过树叶，缓慢前行。",
        "一杯热咖啡的特写，蒸汽缓缓升起，背景虚化，静物推镜。",
        "未来感隧道中飞驰的列车，蓝色光带飞速掠过，动态模糊。",
        "樱花树下，花瓣随风飘落，少女转身微笑，慢镜头。",
        "雨夜街道的霓虹倒影，行人撑伞走过，积水涟漪扩散。",
        "沙漠中起伏的沙丘，风吹起细沙，长焦压缩，日落侧光。",
        "老式火车穿过山谷，蒸汽与烟雾升腾，镜头横移跟随。",
        "海底世界：珊瑚与鱼群游动，阳光光柱穿透水面，缓慢下潜。",
        "雪夜木屋，窗内暖光，雪花飘落，镜头缓慢拉远。",
    };

    private static readonly string[] VideoPromptsEn =
    {
        "An orange tabby cat walking along a rain-streaked windowsill, slow tracking shot, falling raindrops, shallow depth of field.",
        "Drone shot flying over a coastline, waves crashing against rocks, golden sunset light, slow push-in.",
        "City night timelapse: streaks of traffic light sweep across frame, neon flickers, locked-off camera.",
        "POV walking down a forest path, morning mist drifting, sunlight through leaves, slow forward motion.",
        "Close-up of a hot cup of coffee, steam rising slowly, blurred background, slow dolly-in.",
        "A train speeding through a futuristic tunnel, streaks of blue light racing past, motion blur.",
        "Under a cherry blossom tree, petals drifting in the breeze, a girl turns and smiles, slow motion.",
        "Neon reflections on a rainy night street, pedestrians passing under umbrellas, ripples spreading in puddles.",
        "Rolling desert dunes, wind lifting fine sand, telephoto compression, side light at sunset.",
        "A vintage train crossing a valley, steam and smoke rising, lateral tracking shot.",
        "Underwater: coral and schools of fish, sunbeams piercing the surface, slow descent.",
        "A wooden cabin on a snowy night, warm light in the window, snowflakes falling, slow pull-back.",
    };

    public static string[] ImagePrompts => Loc.IsEnglish ? ImagePromptsEn : ImagePromptsZh;
    public static string[] VideoPrompts => Loc.IsEnglish ? VideoPromptsEn : VideoPromptsZh;

    /// <summary>随机取一条预制提示词（优先避开当前这条）。</summary>
    public static string RandomPrompt(bool video, string? exclude = null)
    {
        var list = video ? VideoPrompts : ImagePrompts;
        if (list.Length == 0) return "";
        var pool = string.IsNullOrWhiteSpace(exclude) ? list : list.Where(p => p != exclude).ToArray();
        if (pool.Length == 0) pool = list;
        return pool[Random.Shared.Next(pool.Length)];
    }

    /// <summary>当前文本是否是预制提示词之一（用于切换类型时判断要不要替换）。</summary>
    public static bool IsPresetPrompt(string? text) =>
        !string.IsNullOrWhiteSpace(text) &&
        (ImagePromptsZh.Contains(text) || ImagePromptsEn.Contains(text) ||
         VideoPromptsZh.Contains(text) || VideoPromptsEn.Contains(text));

    public static readonly string[] ImageSizes = { "1024x1024", "1024x768", "768x1024", "1280x720", "720x1280", "1792x1024" };
    public static readonly string[] VideoSizes = { "1280x720", "720x1280", "1024x576", "576x1024", "1920x1080" };
    public static readonly int[] VideoSeconds = { 3, 5, 10 };

    private static readonly string[] ImagePaths = { "/v1/images/generations" };
    private static readonly string[] VideoPaths = { "/v1/videos/generations", "/v1/video/generations", "/v1/videos" };
    private static readonly string[] MediaKeys = { "url", "video_url", "result_url", "b64_json" };
    private static readonly HashSet<string> DoneStates = new() { "succeeded", "success", "completed", "complete", "done", "finished", "ready" };
    private static readonly HashSet<string> FailStates = new() { "failed", "failure", "error", "cancelled", "canceled", "expired", "rejected" };

    /// <summary>仅用于下载生成结果里的媒体文件（签名 URL，不经过网关选路）；接口调用统一走 ApiClient。</summary>
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    private static HttpRequestMessage Build(string method, string url, JsonNode? payload, string apiKey)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (payload is not null)
            request.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");
        if (!string.IsNullOrWhiteSpace(apiKey))
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {apiKey}");
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        return request;
    }

    /// <summary>多模态接口调用统一走 ApiClient 的选路 / 重试 / 诊断，和对话、压测保持同一套网络行为。</summary>
    private static async Task<(int? Status, string Body)> SendAsync(string method, string url, JsonNode? payload,
        string apiKey, int timeout, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(timeout));
        try
        {
            var uri = new Uri(url);
            using var response = await ApiClient.SendAsync(
                () => Build(method, url, payload, apiKey), uri,
                HttpCompletionOption.ResponseContentRead, cts.Token);
            var body = await response.Content.ReadAsStringAsync(cts.Token);
            return ((int)response.StatusCode, body);
        }
        catch (OperationCanceledException)
        {
            return (null, Loc.T("请求超时", "Request timed out"));
        }
        catch (Exception ex)
        {
            return (null, Loc.F("网络请求失败：{0}", "Network request failed: {0}", ex.Message));
        }
    }

    public static async Task<GenResult> GenerateImageAsync(string baseUrl, string apiKey, string model,
        string prompt, string size, int count, string outDir, CancellationToken ct)
    {
        var result = new GenResult { Kind = "image", Model = model, Prompt = prompt, Size = size };
        var sw = Stopwatch.StartNew();
        Directory.CreateDirectory(outDir);
        var stem = $"image_{DateTime.Now:yyyyMMdd_HHmmss}_{SafeName(model)}";
        var url = ApiClient.Endpoint(baseUrl, ImagePaths[0]);

        JsonNode? data = null;
        string? lastError = null;
        foreach (var withFormat in new[] { true, false })
        {
            var payload = new JsonObject
            {
                ["model"] = model,
                ["prompt"] = prompt,
                ["n"] = Math.Max(1, count),
            };
            if (!string.IsNullOrWhiteSpace(size)) payload["size"] = size;
            if (withFormat) payload["response_format"] = "b64_json";
            var (status, body) = await SendAsync("POST", url, payload, apiKey, 300, ct);
            result.StatusCode = status;
            if (status is >= 200 and < 300)
            {
                try
                {
                    data = JsonNode.Parse(body);
                    if (data is not null) break;
                }
                catch { }
            }
            lastError = ErrorText(status, body);
            if (status is not (400 or 422)) break;
        }
        if (data is null)
        {
            result.Error = lastError ?? Loc.T("接口没有返回可解析的 JSON", "The API did not return parseable JSON");
            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        var items = ExtractItems(data);
        for (var i = 0; i < Math.Min(items.Count, Math.Max(1, count)); i++)
        {
            ct.ThrowIfCancellationRequested();
            await SavePayloadAsync(items[i], "image", outDir, $"{stem}_{i + 1}", result, ct);
        }
        result.Ok = result.Files.Count > 0 || result.Urls.Count > 0;
        if (!result.Ok)
            result.Error = lastError ?? Loc.T("返回中没有图片数据（b64_json / url）", "No image data in response (b64_json / url)");
        result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
        return result;
    }

    public static async Task<GenResult> GenerateVideoAsync(string baseUrl, string apiKey, string model,
        string prompt, string size, int seconds, string outDir, CancellationToken ct)
    {
        var result = new GenResult { Kind = "video", Model = model, Prompt = prompt, Size = size, Seconds = seconds };
        var sw = Stopwatch.StartNew();
        Directory.CreateDirectory(outDir);
        var stem = $"video_{DateTime.Now:yyyyMMdd_HHmmss}_{SafeName(model)}";

        // 1) 火山方舟风格（Doubao-Seedance 等）：/ark-video/api/v3/contents/generations/tasks
        var ark = await TryArkVideoAsync(baseUrl, apiKey, model, prompt, size, seconds, outDir, stem, result, ct);
        if (ark is not null)
        {
            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        // 2) OpenAI 兼容风格（混元 Hy-Video 等）：/v1/video/generations
        var payload = new JsonObject
        {
            ["model"] = model,
            ["prompt"] = prompt,
            // duration 走数字、seconds 走字符串：不同网关对两者类型要求不一致
            ["duration"] = seconds,
            ["seconds"] = seconds.ToString(),
        };
        if (!string.IsNullOrWhiteSpace(size)) payload["size"] = size;

        JsonNode? data = null;
        string? lastError = null;
        foreach (var path in VideoPaths)
        {
            var (status, body) = await SendAsync("POST", ApiClient.Endpoint(baseUrl, path), payload, apiKey, 120, ct);
            result.StatusCode = status;
            if (status is >= 200 and < 300)
            {
                try
                {
                    data = JsonNode.Parse(body);
                    if (data is not null) break;
                }
                catch { }
            }
            else if (status is 404 or 405)
            {
                continue;
            }
            else
            {
                lastError = ErrorText(status, body);
                break;
            }
        }
        if (data is null)
        {
            result.Error = lastError ?? Loc.T("视频接口没有返回可解析的 JSON", "The video API did not return parseable JSON");
            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        var taskId = TaskId(data);
        result.TaskId = taskId;
        var state = TaskState(data);
        var hasMedia = FindStrings(data, MediaKeys).Count > 0;

        if (FailStates.Contains(state))
        {
            result.Error = Loc.F("任务失败：{0}", "Task failed: {0}", state);
            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }
        if (!string.IsNullOrEmpty(taskId) && !hasMedia)
        {
            var done = await PollAsync(baseUrl, taskId, apiKey, 600, result, ct);
            if (done is null)
            {
                result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return result;
            }
            data = done;
        }

        var items = ExtractItems(data);
        foreach (var item in items)
        {
            await SavePayloadAsync(item, "video", outDir, $"{stem}_1", result, ct);
            if (result.Files.Count > 0 || result.Urls.Count > 0) break;
        }
        result.Ok = result.Files.Count > 0 || result.Urls.Count > 0;
        if (!result.Ok)
            result.Error = lastError ?? Loc.T("返回中没有视频数据（url / b64_json）", "No video data in response (url / b64_json)");
        result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
        return result;
    }

    /// <summary>火山方舟视频接口。返回 null 表示该网关不支持此接口，调用方应回退到 OpenAI 兼容流程。</summary>
    private static async Task<GenResult?> TryArkVideoAsync(string baseUrl, string apiKey, string model,
        string prompt, string size, int seconds, string outDir, string stem, GenResult result,
        CancellationToken ct)
    {
        if (!Uri.TryCreate(ApiClient.NormalizeBase(baseUrl), UriKind.Absolute, out var origin)) return null;
        var arkBase = $"{origin.Scheme}://{origin.Authority}/ark-video/api/v3";
        var (resolution, ratio) = ArkFormat(size);
        var payload = new JsonObject
        {
            ["model"] = model,
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = prompt }),
            ["resolution"] = resolution,
            ["ratio"] = ratio,
            ["duration"] = Math.Clamp(seconds > 0 ? seconds : 5, 4, 30),
        };
        var (status, body) = await SendAsync("POST", $"{arkBase}/contents/generations/tasks", payload, apiKey, 120, ct);
        if (status is null) return null;
        result.StatusCode = status;
        if (status is not (>= 200 and < 300))
        {
            if (status is 404 or 405) return null;
            if (status is 400 or 422 && body.Contains("Invalid URL", StringComparison.OrdinalIgnoreCase)) return null;
            result.Error = ErrorText(status, body);
            return result;
        }

        JsonNode? data;
        try { data = JsonNode.Parse(body); }
        catch { return null; }
        if (data is null) return null;
        var id = TaskId(data);
        if (string.IsNullOrEmpty(id)) return null; // 不是任务式接口

        result.TaskId = id;
        var done = await PollArkAsync(arkBase, id, apiKey, 900, result, ct);
        if (done is null)
        {
            result.Error = string.IsNullOrEmpty(result.Error)
                ? Loc.T("视频生成超时", "Video generation timed out")
                : result.Error;
            return result;
        }

        foreach (var item in ExtractItems(done))
        {
            await SavePayloadAsync(item, "video", outDir, $"{stem}_1", result, ct);
            if (result.Files.Count > 0 || result.Urls.Count > 0) break;
        }
        result.Ok = result.Files.Count > 0 || result.Urls.Count > 0;
        if (!result.Ok)
            result.Error = Loc.T("返回中没有视频数据（content.video_url）", "No video data in response (content.video_url)");
        return result;
    }

    private static async Task<JsonNode?> PollArkAsync(string arkBase, string taskId, string apiKey,
        int timeoutSeconds, GenResult result, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        var url = $"{arkBase}/contents/generations/tasks/{Uri.EscapeDataString(taskId)}";
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            var (status, body) = await SendAsync("GET", url, null, apiKey, 60, ct);
            if (status is >= 200 and < 300)
            {
                JsonNode? node = null;
                try { node = JsonNode.Parse(body); } catch { }
                if (node is not null)
                {
                    var state = (node["status"]?.GetValue<string>() ?? "").ToLowerInvariant();
                    if (state is "succeeded" or "success") return node;
                    if (state is "failed" or "cancelled" or "canceled" or "expired")
                    {
                        var detail = node["error"]?["message"]?.GetValue<string>()
                                     ?? node["failure_reason"]?.GetValue<string>() ?? "";
                        result.Error = Loc.F("任务失败：{0}{1}", "Task failed: {0}{1}", state,
                            detail.Length > 0 ? " · " + detail : "");
                        return null;
                    }
                }
            }
            else if (status is not (404 or 405))
            {
                result.Error = ErrorText(status, body);
                return null;
            }
            await Task.Delay(8000, ct);
        }
        return null;
    }

    /// <summary>把界面上的「宽x高」映射成火山方舟的 resolution + ratio。</summary>
    private static (string Resolution, string Ratio) ArkFormat(string size)
    {
        var text = (size ?? "").ToLowerInvariant().Replace("*", "x").Trim();
        var parts = text.Split('x');
        if (parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h) && w > 0 && h > 0)
        {
            var shortSide = Math.Min(w, h);
            var resolution = shortSide >= 1000 ? "1080p" : shortSide >= 640 ? "720p" : "480p";
            var g = Gcd(w, h);
            var ratio = (w / g, h / g) switch
            {
                (16, 9) => "16:9",
                (4, 3) => "4:3",
                (1, 1) => "1:1",
                (3, 4) => "3:4",
                (9, 16) => "9:16",
                (21, 9) => "21:9",
                _ => w > h ? "16:9" : "9:16",
            };
            return (resolution, ratio);
        }
        return ("720p", "16:9");
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);

    private static async Task<JsonNode?> PollAsync(string baseUrl, string taskId, string apiKey,
        int timeoutSeconds, GenResult result, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        var paths = new[]
        {
            $"/v1/videos/{taskId}",
            $"/v1/video/generations/{taskId}",
            $"/v1/videos/generations/{taskId}",
        };
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            foreach (var path in paths)
            {
                var (status, body) = await SendAsync("GET", ApiClient.Endpoint(baseUrl, path), null, apiKey, 60, ct);
                if (status is >= 200 and < 300)
                {
                    JsonNode? node;
                    try { node = JsonNode.Parse(body); }
                    catch { continue; }
                    if (node is null) continue;
                    var state = TaskState(node);
                    if (FailStates.Contains(state))
                    {
                        var detail = node["error"]?["message"]?.GetValue<string>()
                                     ?? node["fail_reason"]?.GetValue<string>() ?? "";
                        result.Error = Loc.F("任务失败：{0}{1}", "Task failed: {0}{1}", state,
                            detail.Length > 0 ? " · " + detail : "");
                        return null;
                    }
                    var hasMedia = FindStrings(node, MediaKeys).Count > 0;
                    // 某些网关的 /videos/{id} 只给状态、不给结果链接，需换路径再查一次
                    if (DoneStates.Contains(state) && !hasMedia) continue;
                    if (DoneStates.Contains(state) || string.IsNullOrEmpty(state) && hasMedia)
                        return node;
                    break;
                }
                if (status is not (404 or 405))
                {
                    result.Error = ErrorText(status, body);
                    return null;
                }
            }
            await Task.Delay(3000, ct);
        }
        result.Error = Loc.T("视频生成超时", "Video generation timed out");
        return null;
    }

    private static async Task SavePayloadAsync(JsonNode item, string kind, string outDir,
        string stem, GenResult result, CancellationToken ct)
    {
        if (item is not JsonObject obj) return;

        string? b64 = null;
        foreach (var key in new[] { "b64_json", "base64", "image_base64", "video_base64", "data" })
        {
            if (obj[key] is JsonValue value && value.TryGetValue<string>(out var text) &&
                !string.IsNullOrWhiteSpace(text))
            {
                if (key != "data" || text.Length > 200)
                {
                    b64 = text;
                    break;
                }
            }
        }
        if (b64 is not null)
        {
            if (b64.StartsWith("data:") && b64.Contains(','))
                b64 = b64[(b64.IndexOf(',') + 1)..];
            byte[] bytes;
            try { bytes = Convert.FromBase64String(b64); }
            catch { bytes = Array.Empty<byte>(); }
            if (bytes.Length > 0)
            {
                var path = UniquePath(outDir, stem, Suffix(bytes, kind == "image" ? ".png" : ".mp4"));
                await File.WriteAllBytesAsync(path, bytes, ct);
                result.Files.Add(path);
                return;
            }
        }

        var url = FindStrings(obj, new[] { "url", "video_url", "image_url", "file_url", "download_url", "output_url", "result_url" })
            .FirstOrDefault(u => u.StartsWith("http://") || u.StartsWith("https://"));
        if (url is null) return;
        result.Urls.Add(url);
        try
        {
            using var response = await Http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) return;
            var bytes = await response.Content.ReadAsByteArrayAsync(ct);
            var path = UniquePath(outDir, stem, Suffix(bytes, kind == "image" ? ".png" : ".mp4"));
            await File.WriteAllBytesAsync(path, bytes, ct);
            result.Files.Add(path);
        }
        catch
        {
            // 保留 URL 供手工取回
        }
    }

    private static List<JsonNode> ExtractItems(JsonNode data)
    {
        if (data is JsonArray array)
            return array.OfType<JsonNode>().Where(n => n is JsonObject).ToList();
        if (data is not JsonObject obj) return new List<JsonNode>();
        foreach (var key in new[] { "data", "images", "results", "output", "videos", "artifacts" })
        {
            if (obj[key] is JsonArray items && items.Count > 0)
                return items.OfType<JsonNode>().Where(n => n is JsonObject).ToList();
            if (obj[key] is JsonObject single)
                return new List<JsonNode> { single };
        }
        return new List<JsonNode> { obj };
    }

    private static string TaskId(JsonNode data)
    {
        foreach (var key in new[] { "id", "task_id", "taskId", "job_id", "jobId", "request_id" })
        {
            if (data[key] is JsonValue v && v.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text))
                return text;
            if (data["data"] is JsonNode nested)
            {
                if (nested[key] is JsonValue nv && nv.TryGetValue<string>(out var ntext) && !string.IsNullOrWhiteSpace(ntext))
                    return ntext;
            }
        }
        return "";
    }

    private static string TaskState(JsonNode data)
    {
        foreach (var key in new[] { "status", "state", "task_status", "taskStatus" })
        {
            var value = FindValue(data, key);
            if (value is JsonValue v && v.TryGetValue<string>(out var text))
                return text.ToLowerInvariant();
        }
        return "";
    }

    private static JsonNode? FindValue(JsonNode? node, string key)
    {
        if (node is JsonObject obj)
        {
            if (obj.TryGetPropertyValue(key, out var direct)) return direct;
            foreach (var (_, value) in obj)
            {
                var found = FindValue(value, key);
                if (found is not null) return found;
            }
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
            {
                var found = FindValue(item, key);
                if (found is not null) return found;
            }
        }
        return null;
    }

    private static List<string> FindStrings(JsonNode node, string[] keys)
    {
        var output = new List<string>();
        void Walk(JsonNode? current)
        {
            if (current is JsonObject obj)
            {
                foreach (var (key, value) in obj)
                {
                    if (keys.Contains(key) && value is JsonValue v &&
                        v.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text))
                        output.Add(text);
                    Walk(value);
                }
            }
            else if (current is JsonArray array)
            {
                foreach (var item in array) Walk(item);
            }
        }
        Walk(node);
        return output;
    }

    private static string ErrorText(int? status, string body)
    {
        var text = body;
        try
        {
            if (JsonNode.Parse(body) is JsonObject obj)
            {
                if (obj["error"] is JsonObject error)
                    text = error["message"]?.ToString() ?? error["msg"]?.ToString() ?? body;
                else if (obj["error"] is JsonValue errorValue)
                    text = errorValue.ToString();
                else if (obj["message"] is JsonValue message)
                    text = message.ToString();
            }
        }
        catch { }
        text = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > 500) text = text[..500] + "…";
        return status is not null ? $"HTTP {status}: {text}" : text;
    }

    private static string SafeName(string text)
    {
        var chars = (text ?? "output").Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_').ToArray();
        var name = new string(chars).Trim('.', '_');
        return name.Length == 0 ? "output" : name[..Math.Min(60, name.Length)];
    }

    private static string UniquePath(string dir, string stem, string suffix)
    {
        var path = Path.Combine(dir, stem + suffix);
        var index = 1;
        while (File.Exists(path))
            path = Path.Combine(dir, $"{stem}_{index++}{suffix}");
        return path;
    }

    private static string Suffix(byte[] bytes, string fallback)
    {
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50) return ".png";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8) return ".jpg";
        if (bytes.Length >= 4 && bytes[0] == (byte)'G' && bytes[1] == (byte)'I') return ".gif";
        if (bytes.Length >= 12 && bytes[8] == (byte)'W' && bytes[9] == (byte)'E') return ".webp";
        if (bytes.Length >= 12 && Encoding.ASCII.GetString(bytes, 4, 4) == "ftyp") return ".mp4";
        return fallback;
    }
}
