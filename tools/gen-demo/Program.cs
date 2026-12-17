using System.Text.Json;
using MultimodalTool.Core;

// 用网关真实生成一组行业提示词风格的图片/视频 demo，产物写入 assets/demo-gen。
// 用法：gen-demo <图片模型> <视频模型> [输出目录]
var imageModel = args.Length > 0 ? args[0] : "kling/kling-image-v3-omni";
var videoModel = args.Length > 1 ? args[1] : "doubao-seedance-2-5-260628";
var outDir = args.Length > 2
    ? args[2]
    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "assets", "demo-gen"));

var configPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TokenLens", "config.json");
using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
var root = doc.RootElement;
var gateway = root.GetProperty("gateway").GetString()!;
var apiKey = root.GetProperty("api_key").GetString()!;

Directory.CreateDirectory(outDir);
Console.WriteLine($"gateway = {gateway}");
Console.WriteLine($"out = {outDir}");

// 图片提示词：参考 PartiPrompts 的类别划分（Animals / Outdoor / Artifacts / Food）
var imagePrompts = new[]
{
    "一只橘猫坐在雨后的窗台上，毛发被夕阳光照亮，浅景深，高清摄影。",
    "雪山脚下的高原湖泊，清晨薄雾与倒影，长曝光，冷暖对比，广角。",
    "复古黄铜机械钟表特写，齿轮与指针细节清晰，暖光，微距摄影。",
    "白色背景上的一杯手冲咖啡，蒸汽升起，柔和阴影，极简产品摄影。",
};

// 视频提示词：参考 VBench 的动态场景 / 主体运动 / 镜头运动类别
var videoPrompts = new[]
{
    "镜头缓慢推进：高原湖泊的晨雾流动，雪山倒影随水波轻轻晃动，光线逐渐变暖。",
    "一只柴犬在草地上奔跑，镜头低角度跟随，毛发和草地随风摆动，自然光。",
};

var index = 0;
foreach (var prompt in imagePrompts)
{
    index++;
    Console.WriteLine($"\n[image {index}/{imagePrompts.Length}] {imageModel}");
    var result = await GenService.GenerateImageAsync(gateway, apiKey, imageModel, prompt,
        "1024x1024", 1, outDir, CancellationToken.None);
    Console.WriteLine($"  ok={result.Ok} status={result.StatusCode} elapsed={result.ElapsedMs / 1000:F1}s " +
                      $"files={string.Join(" | ", result.Files)} error={result.Error}");
}

index = 0;
foreach (var prompt in videoPrompts)
{
    index++;
    Console.WriteLine($"\n[video {index}/{videoPrompts.Length}] {videoModel}");
    var result = await GenService.GenerateVideoAsync(gateway, apiKey, videoModel, prompt,
        "720p", 5, outDir, CancellationToken.None);
    Console.WriteLine($"  ok={result.Ok} status={result.StatusCode} elapsed={result.ElapsedMs / 1000:F1}s " +
                      $"task={result.TaskId} files={string.Join(" | ", result.Files)} error={result.Error}");
}

Console.WriteLine("\n完成。");
