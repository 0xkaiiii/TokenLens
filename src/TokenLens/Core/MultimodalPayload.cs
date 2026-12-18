using System.IO;
using System.Text.Json.Nodes;

namespace MultimodalTool.Core;

/// <summary>
/// 多模态请求体构造：OpenAI 用 image_url / audio_url / video_url 的 data URI，
/// Anthropic 用 image / audio / video 的 base64 source 块。
/// 多模态对话、压测、测评共用同一实现，避免口径分叉。
/// </summary>
public static class MultimodalPayload
{
    public const long MaxFileBytes = 60L * 1024 * 1024;

    public static (JsonArray Messages, string System) BuildMessages(string prompt, string path, string proto)
    {
        var messages = new JsonArray();
        var system = proto == "anthropic"
            ? Loc.T("你是一名严谨的多模态分析助手，请用简体中文回答。",
                    "You are a rigorous multimodal analysis assistant. Please answer in English.")
            : "";
        messages.Add(new JsonObject
        {
            ["role"] = "user",
            ["content"] = BuildContent(prompt, path, proto),
        });
        return (messages, system);
    }

    public static JsonArray BuildContent(string text, string path, string proto)
    {
        var parts = new JsonArray { new JsonObject { ["type"] = "text", ["text"] = text } };
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return parts;

        var info = new FileInfo(path);
        if (info.Length > MaxFileBytes)
            throw new InvalidOperationException(Loc.F("文件 {0} 超过 60MB，建议压缩后再发送。",
                "File {0} exceeds 60 MB; compress it before sending.", info.Name));

        var mime = MimeOf(path);
        var kind = KindOf(path);
        if (kind == "text")
        {
            var content = File.ReadAllText(path);
            if (content.Length > 200_000) content = content[..200_000];
            parts[0] = new JsonObject
            {
                ["type"] = "text",
                ["text"] = Loc.F("{0}\n\n【文件内容：{1}】\n{2}", "{0}\n\n[File content: {1}]\n{2}",
                    text, Path.GetFileName(path), content),
            };
            return parts;
        }

        var data = Convert.ToBase64String(File.ReadAllBytes(path));
        if (proto == "anthropic")
        {
            if (kind is "image" or "audio" or "video")
            {
                parts.Add(new JsonObject
                {
                    ["type"] = kind,
                    ["source"] = new JsonObject
                    {
                        ["type"] = "base64",
                        ["media_type"] = mime,
                        ["data"] = data,
                    },
                });
            }
            return parts;
        }

        var type = kind switch
        {
            "image" => "image_url",
            "audio" => "audio_url",
            _ => "video_url",
        };
        parts.Add(new JsonObject
        {
            ["type"] = type,
            [type] = new JsonObject { ["url"] = $"data:{mime};base64,{data}" },
        });
        return parts;
    }

    public static string KindOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".webp" => "image",
        ".mp3" or ".wav" or ".m4a" or ".aac" or ".flac" or ".ogg" or ".wma" or ".amr" => "audio",
        ".mp4" or ".mov" or ".avi" or ".mkv" or ".webm" or ".flv" or ".wmv" or ".m4v" => "video",
        _ => "text",
    };

    public static string MimeOf(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" => "image/jpeg",
        ".png" => "image/png",
        ".gif" => "image/gif",
        ".bmp" => "image/bmp",
        ".webp" => "image/webp",
        ".mp4" or ".m4v" => "video/mp4",
        ".mov" => "video/quicktime",
        ".webm" => "video/webm",
        ".mp3" => "audio/mpeg",
        ".wav" => "audio/wav",
        ".m4a" => "audio/mp4",
        ".aac" => "audio/aac",
        ".flac" => "audio/flac",
        ".ogg" => "audio/ogg",
        ".wma" => "audio/x-ms-wma",
        ".amr" => "audio/amr",
        _ => "application/octet-stream",
    };
}
