using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace MultimodalTool.Core;

/// <summary>一次测试运行的历史记录。目录内保存 meta / report.html / raw.json。</summary>
public sealed record HistoryEntry(
    string Id,
    string Module,
    string Title,
    string Model,
    string BaseUrl,
    string Protocol,
    DateTime CreatedAt,
    string Status,
    string Summary,
    string Directory,
    bool HasHtml,
    bool HasRaw);

/// <summary>
/// 测试原始数据与报告的历史仓库。放在 %LOCALAPPDATA%\TokenLens\history，
/// 不依赖 exe 目录，删除某个任务时只删对应子目录。
/// </summary>
public static class HistoryService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };

    private static readonly object Gate = new();

    public static string Root => Path.Combine(ConfigStore.DataDir, "history");

    public static HistoryEntry? Save(
        string module,
        string title,
        string model,
        string baseUrl,
        string protocol,
        string status,
        string summary,
        string? html,
        string? rawJson)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Root);
                var now = DateTime.Now;
                var id = $"{now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}";
                var dir = Path.Combine(Root, id);
                Directory.CreateDirectory(dir);

                if (!string.IsNullOrWhiteSpace(html))
                    File.WriteAllText(Path.Combine(dir, "report.html"), html, new UTF8Encoding(false));
                if (!string.IsNullOrWhiteSpace(rawJson))
                    File.WriteAllText(Path.Combine(dir, "raw.json"), rawJson, new UTF8Encoding(false));

                var entry = new HistoryEntry(
                    id, module, title, model, baseUrl, protocol, now, status, summary, dir,
                    !string.IsNullOrWhiteSpace(html), !string.IsNullOrWhiteSpace(rawJson));
                File.WriteAllText(Path.Combine(dir, "meta.json"),
                    JsonSerializer.Serialize(entry, JsonOptions), new UTF8Encoding(false));
                return entry;
            }
        }
        catch
        {
            // 历史保存失败不能影响测试本身
            return null;
        }
    }

    public static IReadOnlyList<HistoryEntry> List()
    {
        var result = new List<HistoryEntry>();
        try
        {
            if (!Directory.Exists(Root)) return result;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var meta = Path.Combine(dir, "meta.json");
                if (!File.Exists(meta)) continue;
                try
                {
                    var entry = JsonSerializer.Deserialize<HistoryEntry>(
                        File.ReadAllText(meta, Encoding.UTF8), JsonOptions);
                    if (entry is not null) result.Add(entry);
                }
                catch
                {
                    // 跳过损坏的单条记录
                }
            }
        }
        catch
        {
            return result;
        }
        return result.OrderByDescending(e => e.CreatedAt).ToList();
    }

    public static bool Delete(string id)
    {
        try
        {
            var entry = List().FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal));
            if (entry is null) return false;
            var full = Path.GetFullPath(entry.Directory);
            var root = Path.GetFullPath(Root) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
            if (Directory.Exists(full)) Directory.Delete(full, recursive: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string? ReadHtml(string id)
        => ReadFile(id, "report.html");

    public static string? ReadRaw(string id)
        => ReadFile(id, "raw.json");

    public static HistoryEntry? Get(string id)
        => List().FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal));

    public static void OpenRoot()
    {
        Directory.CreateDirectory(Root);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Root)
        {
            UseShellExecute = true,
        });
    }

    private static string? ReadFile(string id, string fileName)
    {
        try
        {
            var entry = Get(id);
            if (entry is null) return null;
            var path = Path.Combine(entry.Directory, fileName);
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }
        catch
        {
            return null;
        }
    }
}
