using System.Globalization;
using System.Text;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;

internal sealed class AppLogger
{
    private readonly object syncRoot = new();
    private readonly string logDirectory;

    public AppLogger(string logDirectory)
    {
        this.logDirectory = logDirectory;
        Directory.CreateDirectory(logDirectory);
        RemoveExpiredLogs();
    }

    public string LogDirectory => logDirectory;

    public void Information(string message) => Write("INF", message);

    public void Warning(string message) => Write("WRN", message);

    public void Error(string message, Exception? exception = null)
    {
        var details = exception is null
            ? message
            : $"{message} {exception.GetType().Name}: {exception.Message}";

        Write("ERR", details);
    }

    private void Write(string level, string message)
    {
        var now = DateTimeOffset.Now;
        var filePath = Path.Combine(
            logDirectory,
            $"win-audio-switcher-{now:yyyyMMdd}.log");

        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{now:O} [{level}] {message}{Environment.NewLine}");

        lock (syncRoot)
        {
            File.AppendAllText(filePath, line, new UTF8Encoding(false));
        }
    }

    private void RemoveExpiredLogs()
    {
        var cutoff = DateTime.UtcNow.AddDays(-7);

        foreach (var filePath in Directory.EnumerateFiles(
                     logDirectory,
                     "win-audio-switcher-*.log"))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(filePath) < cutoff)
                {
                    File.Delete(filePath);
                }
            }
            catch (IOException)
            {
                // 日志清理失败不应阻止应用启动。
            }
            catch (UnauthorizedAccessException)
            {
                // 日志清理失败不应阻止应用启动。
            }
        }
    }
}
