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

/// <summary>MAI-UI 返回结果</summary>
public record UITarsResult(string RawContent);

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
        "{\"x\": 500, \"y\": 500}, with x and y independently normalized to the image width and height, " +
        "each in the range 0 to 1000. If the element is not visible, return {\"error\": \"not found\"}.";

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

        return new UITarsResult(content);
    }

    // ── 辅助方法 ──────────────────────────────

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

