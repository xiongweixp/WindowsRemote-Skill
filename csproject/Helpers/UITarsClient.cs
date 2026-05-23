/*
 * UI-TARS C# 接口
 * 调用本地 LM Studio 部署的 ui-tars-1.5-7b 模型
 * API 兼容 OpenAI Chat Completions 格式
 * 坐标系：模型处理图像空间（需通过 SmartResize 换算为原图像素坐标）
 */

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

/// <summary>模型空间坐标（SmartResize 处理后的图像尺寸下的坐标）</summary>
public record ModelPoint(int X, int Y);

/// <summary>UI-TARS 返回结果</summary>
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

    /// <summary>LM Studio 默认地址；如已修改端口请同步更新</summary>
    public const string DefaultBaseUrl = "http://127.0.0.1:1234/v1";

    /// <summary>模型名称，需与 LM Studio 中加载的模型一致</summary>
    public const string DefaultModel = "Bytedancing/ui-tars-1.5-7B";

    /// <summary>发送给模型前将图像统一缩放到此分辨率，坐标直接对应该空间</summary>
    public const int TargetW = 1920;
    public const int TargetH = 1080;

    private const int ImageFactor = 28;
    private const int MinPixels = 4 * ImageFactor * ImageFactor;
    private const int MaxPixels = 16384 * ImageFactor * ImageFactor;

    public const string SystemPrompt =
        "You are a GUI agent. You are given a task and a screenshot of the current state of the screen. " +
        "You need to perform the task by outputting actions.";

    // ── 字段 ──────────────────────────────────

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _model;

    // 匹配 "bbox_2d": [x, y] 格式
    private static readonly Regex _bboxRegex =
        new(@"""bbox_2d""\s*:\s*\[\s*(\d+)\s*,\s*(\d+)\s*\]",
            RegexOptions.Compiled);

    // 匹配 <|box_start|>(x,y)<|box_end|> 格式
    private static readonly Regex _boxTagRegex =
        new(@"<\|box_start\|>\((\d+),\s*(\d+)\)<\|box_end\|>",
            RegexOptions.Compiled);

    // ── 构造 ──────────────────────────────────

    public UITarsClient(
        string baseUrl = DefaultBaseUrl,
        string model   = DefaultModel)
    {
        _baseUrl = baseUrl.TrimEnd('/');
        _model   = model;
        _http    = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "lm-studio");
    }

    // ── 主方法 ────────────────────────────────

    public async Task<UITarsResult> AskAsync(byte[] screenshotBytes, string task)
    {
        byte[] resized = ResizeTo(screenshotBytes, TargetW, TargetH);
        string base64 = Convert.ToBase64String(resized);
        string mimeType = "image/png";

        var body = new JsonObject
        {
            ["model"] = _model,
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
    /// 从模型输出中提取坐标，支持 bbox_2d 和 box_start/box_end 两种格式。
    /// </summary>
    public static ModelPoint? ParseBboxCoordinate(string content)
    {
        var m = _bboxRegex.Match(content);
        if (!m.Success) m = _boxTagRegex.Match(content);
        if (!m.Success) return null;
        return new ModelPoint(int.Parse(m.Groups[1].Value),
                              int.Parse(m.Groups[2].Value));
    }

    /// <summary>
    /// 将 1920×1080 空间坐标换算为实际屏幕像素坐标。
    /// </summary>
    public static PixelPoint ToPixel(ModelPoint p, int screenW, int screenH)
    {
        int px = (int)Math.Round((double)p.X / TargetW * screenW);
        int py = (int)Math.Round((double)p.Y / TargetH * screenH);
        return new PixelPoint(px, py);
    }

    /// <summary>
    /// Qwen2.5-VL / UI-TARS 1.5 的图像预处理缩放逻辑，返回 (modelH, modelW)。
    /// </summary>
    public static (int H, int W) SmartResize(int height, int width)
    {
        int hBar = Math.Max(ImageFactor, RoundByFactor(height, ImageFactor));
        int wBar = Math.Max(ImageFactor, RoundByFactor(width,  ImageFactor));

        if ((long)hBar * wBar > MaxPixels)
        {
            double beta = Math.Sqrt((double)height * width / MaxPixels);
            hBar = FloorByFactor((int)(height / beta), ImageFactor);
            wBar = FloorByFactor((int)(width  / beta), ImageFactor);
        }
        else if ((long)hBar * wBar < MinPixels)
        {
            double beta = Math.Sqrt((double)MinPixels / (height * width));
            hBar = CeilByFactor((int)(height * beta), ImageFactor);
            wBar = CeilByFactor((int)(width  * beta), ImageFactor);
        }

        return (hBar, wBar);
    }

    private static int RoundByFactor(int n, int factor) =>
        (int)Math.Round((double)n / factor) * factor;

    private static int CeilByFactor(int n, int factor) =>
        (int)Math.Ceiling((double)n / factor) * factor;

    private static int FloorByFactor(int n, int factor) =>
        (int)Math.Floor((double)n / factor) * factor;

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

// ─────────────────────────────────────────────
// 调用示例（可复制到 Program.cs / 任意入口）
// ─────────────────────────────────────────────
//
// 【示例 1】从文件读取截图，找到目标元素坐标
//
//   using var tars = new UITarsClient();
//
//   byte[] screenshot = await File.ReadAllBytesAsync("screen.png");
//   var result = await tars.AskAsync(screenshot, "请找出开始菜单按钮的中心坐标");
//
//   if (result.Point is { } p)
//   {
//       // 需传入原始截图尺寸
//       var pixel = UITarsClient.ToPixel(p, origW: 2560, origH: 1440);
//       Console.WriteLine($"模型空间: ({p.X}, {p.Y})");
//       Console.WriteLine($"像素坐标: ({pixel.X}, {pixel.Y})");
//   }
//   else
//   {
//       Console.WriteLine("未识别到坐标，原始回答: " + result.RawContent);
//   }
//
// ─────────────────────────────────────────────
// 【前置条件】
//   1. 启动 LM Studio，加载 Bytedancing/ui-tars-1.5-7B 模型
//   2. 确认 Local Server 已运行，默认端口 1234
//   3. 项目添加 System.Net.Http 和 System.Text.Json（.NET 6+ 内置）
// ─────────────────────────────────────────────
