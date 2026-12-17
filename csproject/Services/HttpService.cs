using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Win11RemoteControl.Helpers;
using Win11RemoteControl.Models;

namespace Win11RemoteControl.Services;

public class ServiceStats
{
    private long _total;
    private long _success;
    private long _failed;
    public DateTime StartTime { get; set; } = DateTime.Now;

    public long Total => _total;
    public long Success => _success;
    public long Failed => _failed;

    public void Record(bool ok)
    {
        Interlocked.Increment(ref _total);
        if (ok) Interlocked.Increment(ref _success);
        else Interlocked.Increment(ref _failed);
    }

    public void Reset()
    {
        Interlocked.Exchange(ref _total, 0);
        Interlocked.Exchange(ref _success, 0);
        Interlocked.Exchange(ref _failed, 0);
        StartTime = DateTime.Now;
    }
}

public class HttpService
{
    private readonly ConfigService _config;
    private readonly AuthService _auth;
    private readonly LogService _log;
    private readonly ScreenCaptureService _screen;
    private readonly MouseService _mouse;
    private readonly KeyboardService _keyboard;

    private WebApplication? _app;
    private CancellationTokenSource? _cts;
    private UITarsClient? _tars;
    private UITarsClient GetTarsClient() => _tars ??= new UITarsClient();

    public ServiceStats Stats { get; } = new();
    public bool IsRunning { get; private set; }

    // Per-IP rate limiting: ip -> (count, window start)
    private readonly ConcurrentDictionary<string, (int Count, DateTime Window)> _rateLimits = new();

    public event Action<bool>? StatusChanged;

    public HttpService(ConfigService config, AuthService auth, LogService log,
        ScreenCaptureService screen, MouseService mouse, KeyboardService keyboard)
    {
        _config = config;
        _auth = auth;
        _log = log;
        _screen = screen;
        _mouse = mouse;
        _keyboard = keyboard;
    }

    public async Task<bool> StartAsync()
    {
        if (IsRunning) return true;

        try
        {
            _cts = new CancellationTokenSource();
            Stats.Reset();

            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders(); // suppress ASP.NET Core console logging
            builder.WebHost.ConfigureKestrel(options =>
            {
                var ip = IPAddress.TryParse(_config.Current.BindAddress, out var addr)
                    ? addr : IPAddress.Loopback;
                options.Listen(ip, _config.Current.Port);
            });
            builder.Services.AddEndpointsApiExplorer();

            _app = builder.Build();
            RegisterEndpoints(_app);

            await _app.StartAsync(_cts.Token);
            IsRunning = true;
            StatusChanged?.Invoke(true);
            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            IsRunning = false;
            StatusChanged?.Invoke(false);
            return false;
        }
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        try
        {
            _cts?.Cancel();
            if (_app != null)
                await _app.StopAsync();
        }
        catch { }
        finally
        {
            _tars?.Dispose();
            _tars = null;
            IsRunning = false;
            StatusChanged?.Invoke(false);
        }
    }

    public string LastError { get; private set; } = string.Empty;

    private void RegisterEndpoints(WebApplication app)
    {
        // Health check - no auth
        app.MapGet("/api/health", (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            _log.Log(ip, "GET /api/health", true, 200);
            Stats.Record(true);
            var uptime = DateTime.Now - Stats.StartTime;
            return Results.Json(ApiResponse.Success(new HealthData
            {
                Status = "running",
                Uptime = $"{(int)uptime.TotalHours:D2}:{uptime.Minutes:D2}:{uptime.Seconds:D2}",
                TotalRequests = Stats.Total
            }));
        });

        // Screenshot
        app.MapGet("/api/screenshot", async (HttpContext ctx, int quality = 0) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "GET /api/screenshot", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            int monitor = 0;
            if (ctx.Request.Query.TryGetValue("monitor", out var mv) && int.TryParse(mv, out var mi))
                monitor = mi;
            int q = quality > 0 ? quality : _config.Current.ScreenshotQuality;
            try
            {
                var (bytes, w, h) = await Task.Run(() => _screen.Capture(monitor, q));
                var b64 = Convert.ToBase64String(bytes);
                _log.Log(ip, "GET /api/screenshot", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success(new ScreenshotData
                {
                    Image = b64, Format = "jpg", Width = w, Height = h
                }));
            }
            catch (Exception ex)
            {
                _log.Log(ip, "GET /api/screenshot", true, 500);
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Mouse move
        app.MapPost("/api/mouse/move", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/mouse/move", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<MouseMoveRequest>();
            if (req == null) return Results.Json(ApiResponse.BadRequest("invalid request body"));
            try
            {
                await Task.Run(() =>
                {
                    if (req.Relative) _mouse.MoveRelative(req.X, req.Y);
                    else _mouse.MoveTo(req.X, req.Y);
                });
                var pos = _mouse.GetPosition();
                _log.Log(ip, "POST /api/mouse/move", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success(new { x = pos.X, y = pos.Y }));
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Mouse click
        app.MapPost("/api/mouse/click", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/mouse/click", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<MouseClickRequest>();
            if (req == null) return Results.Json(ApiResponse.BadRequest("invalid request body"));
            try
            {
                await Task.Run(() => _mouse.Click(req.Button, req.Double));
                _log.Log(ip, "POST /api/mouse/click", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success());
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Mouse scroll
        app.MapPost("/api/mouse/scroll", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/mouse/scroll", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<MouseScrollRequest>();
            if (req == null) return Results.Json(ApiResponse.BadRequest("invalid request body"));
            try
            {
                await Task.Run(() => _mouse.Scroll(req.Amount));
                _log.Log(ip, "POST /api/mouse/scroll", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success());
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Keyboard press
        app.MapPost("/api/keyboard/press", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/keyboard/press", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<KeyPressRequest>();
            if (req == null || string.IsNullOrEmpty(req.Key))
                return Results.Json(ApiResponse.BadRequest("key is required"));
            try
            {
                bool ok = await Task.Run(() => _keyboard.PressKey(req.Key, req.Modifiers));
                if (!ok) return Results.Json(ApiResponse.BadRequest($"unknown key: {req.Key}"));
                _log.Log(ip, "POST /api/keyboard/press", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success());
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Keyboard type (via clipboard paste to handle all input methods)
        app.MapPost("/api/keyboard/type", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/keyboard/type", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<KeyTypeRequest>();
            if (req == null || req.Text == null)
                return Results.Json(ApiResponse.BadRequest("text is required"));
            try
            {
                // Must run clipboard on UI thread
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    SetClipboardWithRetry(req.Text));
                // Small delay to ensure clipboard is ready
                await Task.Delay(50);
                // Simulate Ctrl+V
                _keyboard.PressKey("v", new[] { "ctrl" });
                _log.Log(ip, "POST /api/keyboard/type", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success());
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Clipboard get
        app.MapGet("/api/clipboard/get", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "GET /api/clipboard/get", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            try
            {
                string text = await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    System.Windows.Clipboard.ContainsText() ? System.Windows.Clipboard.GetText() : string.Empty);
                _log.Log(ip, "GET /api/clipboard/get", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success(new { text }));
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Clipboard set
        app.MapPost("/api/clipboard/set", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/clipboard/set", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<ClipboardSetRequest>();
            if (req == null) return Results.Json(ApiResponse.BadRequest("invalid request body"));
            try
            {
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    if (string.IsNullOrEmpty(req.Text))
                        System.Windows.Clipboard.Clear();
                    else
                        SetClipboardWithRetry(req.Text);
                });
                _log.Log(ip, "POST /api/clipboard/set", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success());
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Locate element via MAI-UI
        app.MapPost("/api/screen/locate", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/screen/locate", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<LocateElementRequest>();
            if (req == null || string.IsNullOrWhiteSpace(req.Description))
                return Results.Json(ApiResponse.BadRequest("description is required"));
            try
            {
                var (bytes, w, h) = await Task.Run(() => _screen.Capture(req.Monitor, _config.Current.ScreenshotQuality));
                var tarsResult = await GetTarsClient().AskAsync(bytes, req.Description);
                if (tarsResult.Point is null)
                {
                    _log.Log(ip, "POST /api/screen/locate", false, 200);
                    Stats.Record(false);
                    return Results.Json(ApiResponse.BadRequest($"element not found: {tarsResult.RawContent}"));
                }
                var pixel = UITarsClient.ToPixel(tarsResult.Point, w, h);
                var screens = System.Windows.Forms.Screen.AllScreens;
                var bounds = screens[req.Monitor >= 0 && req.Monitor < screens.Length ? req.Monitor : 0].Bounds;
                _log.Log(ip, "POST /api/screen/locate", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success(new LocateElementData
                {
                    X = pixel.X + bounds.X,
                    Y = pixel.Y + bounds.Y,
                    NormalizedX = (int)Math.Round(tarsResult.Point.X * 1000),
                    NormalizedY = (int)Math.Round(tarsResult.Point.Y * 1000),
                    ScreenWidth = w,
                    ScreenHeight = h
                }));
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });

        // Clipboard paste (set + Ctrl+V)
        app.MapPost("/api/clipboard/paste", async (HttpContext ctx) =>
        {
            var ip = GetClientIp(ctx);
            if (!CheckAuth(ctx)) { _log.Log(ip, "POST /api/clipboard/paste", false, 403); Stats.Record(false); return Results.Json(ApiResponse.Forbidden()); }
            if (!CheckRateLimit(ip)) return Results.Json(ApiResponse.BadRequest("rate limit exceeded"));
            var req = await ctx.Request.ReadFromJsonAsync<ClipboardSetRequest>();
            if (req == null) return Results.Json(ApiResponse.BadRequest("invalid request body"));
            try
            {
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    SetClipboardWithRetry(req.Text));
                await Task.Delay(50);
                _keyboard.PressKey("v", new[] { "ctrl" });
                _log.Log(ip, "POST /api/clipboard/paste", true, 200);
                Stats.Record(true);
                return Results.Json(ApiResponse.Success());
            }
            catch (Exception ex)
            {
                Stats.Record(false);
                return Results.Json(ApiResponse.ServerError(ex.Message));
            }
        });
    }

    /// <summary>
    /// 剪贴板写入重试，解决 CLIPBRD_E_CANT_OPEN（其他进程短暂持有剪贴板）。
    /// 必须在 UI/STA 线程上调用。
    /// </summary>
    private static void SetClipboardWithRetry(string text)
    {
        ClipboardHelper.SetText(text);
    }

    private bool CheckAuth(HttpContext ctx)
    {
        var token = ctx.Request.Headers["X-Auth-Token"].FirstOrDefault();
        return _auth.Verify(token);
    }

    private static string GetClientIp(HttpContext ctx) =>
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private bool CheckRateLimit(string ip)
    {
        var now = DateTime.UtcNow;
        var limit = _config.Current.RateLimitPerSecond;

        var result = _rateLimits.AddOrUpdate(ip,
            _ => (1, now),
            (_, old) =>
            {
                if ((now - old.Window).TotalSeconds >= 1)
                    return (1, now);
                return (old.Count + 1, old.Window);
            });

        return result.Count <= limit;
    }
}
