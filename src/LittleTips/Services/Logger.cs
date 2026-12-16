using System.Text;

namespace LittleTips.Services;

/// <summary>滚动文件日志：app.log 单文件 1 MB，最多保留 3 个历史文件。</summary>
public sealed class Logger
{
    private const long MaxFileSize = 1024 * 1024;
    private const int MaxHistoryFiles = 3;

    private readonly object _gate = new();
    private readonly string _logFile;

    public Logger(PathService paths)
    {
        _logFile = Path.Combine(paths.LogsDirectory, "app.log");
    }

    public void Info(string module, string message) => Write("INFO", module, message, null);

    public void Warn(string module, string message) => Write("WARN", module, message, null);

    public void Error(string module, string message, Exception? exception = null) =>
        Write("ERROR", module, message, exception);

    public void HookGlobalExceptions()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Error("App", "未捕获异常", e.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Error("Task", "未观察到的任务异常", e.Exception);
            e.SetObserved();
        };
    }

    private void Write(string level, string module, string message, Exception? exception)
    {
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_logFile)!);
                RollIfNeeded();

                var builder = new StringBuilder();
                builder.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                builder.Append(" [").Append(level.PadRight(5)).Append("] ");
                builder.Append(module.PadRight(10)).Append(' ').Append(message);
                if (exception is not null)
                {
                    builder.AppendLine();
                    builder.Append(exception);
                }

                File.AppendAllText(_logFile, builder.ToString() + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception)
        {
            // 日志失败不能影响主流程
        }
    }

    private void RollIfNeeded()
    {
        var info = new FileInfo(_logFile);
        if (!info.Exists || info.Length < MaxFileSize) return;

        for (var i = MaxHistoryFiles - 1; i >= 1; i--)
        {
            var source = _logFile + "." + i;
            if (File.Exists(source)) File.Move(source, _logFile + "." + (i + 1), overwrite: true);
        }

        File.Move(_logFile, _logFile + ".1", overwrite: true);
    }
}
