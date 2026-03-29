namespace Win11RemoteControl.Models;

public class AppConfig
{
    public string AuthToken { get; set; } = string.Empty;
    public string AuthTokenHash { get; set; } = string.Empty;
    public int Port { get; set; } = 8989;
    public string BindAddress { get; set; } = "127.0.0.1";
    public int ScreenshotQuality { get; set; } = 80;
    public int RateLimitPerSecond { get; set; } = 10;
    public bool AutoStart { get; set; } = false;
    public bool EnableLogging { get; set; } = true;
    public bool StartMinimized { get; set; } = false;
    public bool AutoStartWithWindows { get; set; } = false;
}
