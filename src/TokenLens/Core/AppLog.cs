using System.IO;
using System.Text;

namespace MultimodalTool.Core;

/// <summary>
/// 极简本机日志：写在 %LOCALAPPDATA%\TokenLens\logs\app.log，
/// 超过 2 MB 轮转为 app.old.log；写入失败一律静默，日志本身绝不能影响程序运行。
/// </summary>
public static class AppLog
{
    private static readonly object Gate = new();
    private const long MaxBytes = 2 * 1024 * 1024;

    public static string LogDir => Path.Combine(ConfigStore.DataDir, "logs");
    public static string LogPath => Path.Combine(LogDir, "app.log");

    public static void Info(string scope, string message) => Write("INFO", scope, message, null);

    public static void Error(string scope, string message, Exception? ex = null) =>
        Write("ERROR", scope, message, ex);

    private static void Write(string level, string scope, string message, Exception? ex)
    {
        try
        {
            var sb = new StringBuilder();
            sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
              .Append(' ').Append(level)
              .Append(" [").Append(scope).Append("] ")
              .Append(message);
            if (ex is not null) sb.AppendLine().Append(ex);
            sb.AppendLine();

            lock (Gate)
            {
                Directory.CreateDirectory(LogDir);
                RotateIfNeeded();
                File.AppendAllText(LogPath, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // 日志失败不能影响程序
        }
    }

    private static void RotateIfNeeded()
    {
        try
        {
            var info = new FileInfo(LogPath);
            if (!info.Exists || info.Length < MaxBytes) return;
            var old = Path.Combine(LogDir, "app.old.log");
            if (File.Exists(old)) File.Delete(old);
            File.Move(LogPath, old);
        }
        catch
        {
            // 轮转失败继续追加到当前文件
        }
    }
}
