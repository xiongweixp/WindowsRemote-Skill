using System.IO;
using Win11RemoteControl.Models;

namespace Win11RemoteControl.Services;

public class LogEntry
{
    public DateTime Time { get; set; }
    public string ClientIp { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public bool AuthOk { get; set; }
    public int StatusCode { get; set; }
}

public class LogService
{
    private readonly ConfigService _config;
    private static readonly string LogDir = Path.Combine(ConfigService.ConfigDirectory, "logs");
    private readonly object _lock = new();

    public LogService(ConfigService config)
    {
        _config = config;
        Directory.CreateDirectory(LogDir);
        CleanOldLogs();
    }

    public void Log(string clientIp, string endpoint, bool authOk, int statusCode)
    {
        if (!_config.Current.EnableLogging) return;
        var entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{clientIp}] [{endpoint}] [Auth:{(authOk ? "OK" : "FAIL")}] [{statusCode}]";
        var logFile = Path.Combine(LogDir, $"{DateTime.Now:yyyyMMdd}.log");
        lock (_lock)
        {
            try { File.AppendAllText(logFile, entry + Environment.NewLine); }
            catch { }
        }
    }

    public void LogLocateOutput(string clientIp, string rawContent)
    {
        if (!_config.Current.EnableLogging) return;
        var entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [WARN] [{clientIp}] [POST /api/screen/locate] model output: {rawContent}";
        var logFile = Path.Combine(LogDir, $"{DateTime.Now:yyyyMMdd}.log");
        lock (_lock)
        {
            try { File.AppendAllText(logFile, entry + Environment.NewLine); }
            catch { }
        }
    }

    private void CleanOldLogs()
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-7);
            foreach (var f in Directory.GetFiles(LogDir, "*.log"))
            {
                if (File.GetCreationTime(f) < cutoff)
                    File.Delete(f);
            }
        }
        catch { }
    }
}
