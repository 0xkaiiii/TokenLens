using System.IO;
using System.Text;
using System.Text.Json;

namespace MultimodalTool.Core;

/// <summary>单个输入档的断点进度：已完成并发档结果与是否完成整个输入档。</summary>
public sealed class AssessmentCheckpointBucket
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string ProfileKey { get; set; } = "";
    public bool Completed { get; set; }
    public string StopReason { get; set; } = "";
    public List<LevelResult> Levels { get; set; } = new();
}

/// <summary>配额探测阶段的断点：已完成的维度结果与累计请求数。</summary>
public sealed class AssessmentCheckpointQuota
{
    public List<QuotaDimensionResult> CompletedDimensions { get; set; } = new();
    public int TotalRequests { get; set; }
}

/// <summary>
/// 服务能力评估断点：手动停止、异常或闪退后可从已完成位置续测。
/// 不保存 API Key、不保存未完成的半截响应；只保存逐档完成的 LevelResult 与配额维度结果。
/// </summary>
public sealed class AssessmentCheckpoint
{
    public int Version { get; set; } = 1;
    public string Id { get; set; } = "";
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public string Protocol { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    /// <summary>running / stopped / failed。</summary>
    public string Status { get; set; } = "running";
    public string StopMessage { get; set; } = "";
    public string ErrorMessage { get; set; } = "";
    public int TargetUsers { get; set; }
    public bool WarmCache { get; set; }
    public int MaxConcurrency { get; set; } = 64;
    public double RampFactor { get; set; } = 1.5;
    public string StopPolicy { get; set; } = "Sustained";
    public double ClaimedRpm { get; set; }
    public double? ClaimedTpm { get; set; }
    public bool IncludeQuota { get; set; }
    public string ProfileKey { get; set; } = "standard_1k";
    public int PlannedRequests { get; set; }
    public List<AssessmentCheckpointBucket> Buckets { get; set; } = new();
    public AssessmentCheckpointQuota? Quota { get; set; }
    public int ResumeCount { get; set; }
    public DateTime? LastResumedAt { get; set; }

    public bool HasProgress => Buckets.Any(b => b.Levels.Count > 0 || b.Completed)
                              || (Quota?.CompletedDimensions.Count ?? 0) > 0;
}

/// <summary>断点文件读写：%LOCALAPPDATA%\TokenLens\checkpoints\assessment.json，原子替换写入。</summary>
public static class AssessmentCheckpointStore
{
    private static readonly object Gate = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static string Dir => Path.Combine(ConfigStore.DataDir, "checkpoints");

    public static string FilePath => Path.Combine(Dir, "assessment.json");

    public static bool Exists
    {
        get
        {
            try { return File.Exists(FilePath); } catch { return false; }
        }
    }

    public static AssessmentCheckpoint? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var json = File.ReadAllText(FilePath, Encoding.UTF8);
            var cp = JsonSerializer.Deserialize<AssessmentCheckpoint>(json, JsonOptions);
            if (cp is null || string.IsNullOrWhiteSpace(cp.Model) || string.IsNullOrWhiteSpace(cp.BaseUrl))
                return null;
            cp.Buckets ??= new();
            cp.Buckets.RemoveAll(b => b is null);
            cp.Quota?.CompletedDimensions?.RemoveAll(r => r is null);
            return cp;
        }
        catch
        {
            return null;
        }
    }

    public static void Save(AssessmentCheckpoint cp)
    {
        if (cp is null) return;
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                cp.UpdatedAt = DateTime.Now;
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(cp, JsonOptions), new UTF8Encoding(false));
                File.Move(tmp, FilePath, overwrite: true);
            }
            catch
            {
                // 断点保存失败不能打断评估本身
            }
        }
    }

    public static void Delete()
    {
        lock (Gate)
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
                var tmp = FilePath + ".tmp";
                if (File.Exists(tmp)) File.Delete(tmp);
            }
            catch
            {
                // 忽略清理失败
            }
        }
    }
}