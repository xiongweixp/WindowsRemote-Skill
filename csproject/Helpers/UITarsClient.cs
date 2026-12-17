// MAI-UI local vision client.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// ─────────────────────────────────────────────
// 数据模型
// ─────────────────────────────────────────────

/// <summary>截图内归一化坐标（0 到 1）</summary>
public record ModelPoint(double X, double Y);

/// <summary>MAI-UI 返回结果</summary>
public record UITarsResult(
    ModelPoint? Point,    // 模型空间坐标，解析失败时为 null
    string RawContent     // 模型原始回答
);

/// <summary>像素坐标（换算后）</summary>
public record PixelPoint(int X, int Y);

// ─────────────────────────────────────────────
// 接口
// ─────────────────────────────────────────────

public interface IUITarsClient
{
    /// <summary>
    /// 发送截图和任务描述，获取目标坐标。
    /// </summary>
    /// <param name="screenshotBytes">截图的原始字节（PNG/JPG）</param>
    /// <param name="task">任务描述，例如"点击开始按钮"</param>
    Task<UITarsResult> AskAsync(byte[] screenshotBytes, string task);
}

// ─────────────────────────────────────────────
// 实现
// ─────────────────────────────────────────────

public class UITarsClient : IUITarsClient, IDisposable
{
    // ── 常量 ──────────────────────────────────

    /// <summary>本地 OpenAI 兼容服务地址</summary>
    public const string DefaultBaseUrl = "http://127.0.0.1:9931/v1";

    /// <summary>模型名称，需与服务中加载的模型一致</summary>
    public const string DefaultModel = "MAI-UI-8B-GGUF";

    public const string SystemPrompt =
        "Locate the center of the requested GUI element. Return only JSON in the form " +
        "{\"x\": 0.5, \"y\": 0.5}, with x and y independently normalized to the image width and height, " +
        "each in the range 0 to 1. If the element is not visible, return {\"error\": \"not found\"}.";

    // ── 字段 ──────────────────────────────────

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _model;

    // ── 构造 ──────────────────────────────────

    public UITarsClient(
        string baseUrl = DefaultBaseUrl,
        string model   = DefaultModel)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _model   = model;
        _http    = new HttpClient { Timeout = TimeSpan.FromSeconds(180) };
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "lm-studio");
    }

    // ── 主方法 ────────────────────────────────

    public async Task<UITarsResult> AskAsync(byte[] screenshotBytes, string task)
    {
        using var imageStream = new MemoryStream(screenshotBytes);
        using var image = new Bitmap(imageStream);
        double scale = Math.Min(1.0, 1280.0 / Math.Max(image.Width, image.Height));
        byte[] resized = ResizeTo(screenshotBytes, Math.Max(1, (int)Math.Round(image.Width * scale)),
            Math.Max(1, (int)Math.Round(image.Height * scale)));
        string base64 = Convert.ToBase64String(resized);
        string mimeType = "image/png";

        var body = new JsonObject
        {
            ["model"] = _model,
            ["temperature"] = 0,
            ["max_tokens"] = 512,
            ["messages"] = new JsonArray
            {
                new JsonObject
                {
                    ["role"]    = "system",
                    ["content"] = SystemPrompt
                },
                new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["type"] = "image_url",
                            ["image_url"] = new JsonObject
                            {
                                ["url"] = $"data:{mimeType};base64,{base64}"
                            }
                        },
                        new JsonObject
                        {
                            ["type"] = "text",
                            ["text"] = task
                        }
                    }
                }
            }
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_baseUrl}/chat/completions")
        {
            Content = new StringContent(
                body.ToJsonString(),
                Encoding.UTF8,
                "application/json")
        };

        using var response = await _http.SendAsync(request);
        response.EnsureSuccessStatusCode();

        string json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        string content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;

        ModelPoint? point = ParseBboxCoordinate(content);
        return new UITarsResult(point, content);
    }

    // ── 辅助方法 ──────────────────────────────

    /// <summary>
    /// 从模型输出中提取 0 到 1 范围的归一化坐标。
    /// </summary>
    public static ModelPoint? ParseBboxCoordinate(string content)
    {
        var m = Regex.Match(content, @"[""']x[""']\s*:\s*(?<x>0(?:\.\d+)?|1(?:\.0+)?)\s*,\s*[""']y[""']\s*:\s*(?<y>0(?:\.\d+)?|1(?:\.0+)?)(?=\s*[,}])", RegexOptions.IgnoreCase);
        if (!m.Success) m = Regex.Match(content, @"(?:click|left_click)\s*\(\s*x\s*=\s*(?<x>0(?:\.\d+)?|1(?:\.0+)?)\s*,\s*y\s*=\s*(?<y>0(?:\.\d+)?|1(?:\.0+)?)\s*\)", RegexOptions.IgnoreCase);
        if (!m.Success) m = Regex.Match(content, @"[""'](?:coordinate|coordinates|position)[""']\s*:\s*\[\s*(?<x>0(?:\.\d+)?|1(?:\.0+)?)\s*,\s*(?<y>0(?:\.\d+)?|1(?:\.0+)?)\s*\]", RegexOptions.IgnoreCase);
        if (!m.Success) return null;
        return new ModelPoint(double.Parse(m.Groups["x"].Value, System.Globalization.CultureInfo.InvariantCulture),
                              double.Parse(m.Groups["y"].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 将归一化坐标换算为截图内像素坐标。
    /// </summary>
    public static PixelPoint ToPixel(ModelPoint p, int screenW, int screenH)
    {
        int px = Math.Clamp((int)Math.Round(p.X * screenW), 0, screenW - 1);
        int py = Math.Clamp((int)Math.Round(p.Y * screenH), 0, screenH - 1);
        return new PixelPoint(px, py);
    }

    private static byte[] ResizeTo(byte[] data, int w, int h)
    {
        using var src = new Bitmap(new MemoryStream(data));
        using var dst = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(dst);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(src, 0, 0, w, h);
        using var ms = new MemoryStream();
        dst.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    public void Dispose() => _http.Dispose();
}

