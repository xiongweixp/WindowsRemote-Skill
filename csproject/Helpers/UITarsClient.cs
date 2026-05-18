/*
 * UI-TARS C# 接口
 * 调用本地 LM Studio 部署的 ui-tars-7b-dpo 模型
 * API 兼容 OpenAI Chat Completions 格式
 * 坐标系：归一化 [0, 1000] x [0, 1000]
 */

using System;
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

/// <summary>归一化坐标（0-1000 坐标系）</summary>
public record NormalizedPoint(int X, int Y);

/// <summary>UI-TARS 返回结果</summary>
public record UITarsResult(
    NormalizedPoint? Point,   // 归一化坐标，解析失败时为 null
    string RawContent         // 模型原始回答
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
    public const string DefaultModel = "ui-tars-7b-dpo";

    /// <summary>
    /// System Prompt —— 告知模型角色与坐标规范。
    /// 核心约束：坐标必须归一化到 [0, 1000]，用
    ///   <|box_start|>(x,y)<|box_end|>
    /// 格式返回。
    /// </summary>
    public const string SystemPrompt =
        "You are a GUI agent. You are given a task and a screenshot of the current state of the screen. " +
        "You need to perform the task by outputting actions. " +
        "The coordinate system is normalized to [0, 1000] for both x and y axes. " +
        "When asked to locate an element, respond ONLY with <|box_start|>(x,y)<|box_end|>. " +
        "Do not output any other text.";

    // ── 字段 ──────────────────────────────────

    private readonly HttpClient _http;
    private readonly string _baseUrl;
    private readonly string _model;

    private static readonly Regex _boxRegex =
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
        string base64 = Convert.ToBase64String(screenshotBytes);
        string mimeType = DetectMimeType(screenshotBytes);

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

        NormalizedPoint? point = ParseBoxCoordinate(content);
        return new UITarsResult(point, content);
    }

    // ── 辅助方法 ──────────────────────────────

    /// <summary>
    /// 从模型输出中提取 <|box_start|>(x,y)<|box_end|> 格式坐标。
    /// </summary>
    public static NormalizedPoint? ParseBoxCoordinate(string content)
    {
        var m = _boxRegex.Match(content);
        if (!m.Success) return null;
        return new NormalizedPoint(int.Parse(m.Groups[1].Value),
                                   int.Parse(m.Groups[2].Value));
    }

    /// <summary>
    /// 将归一化坐标换算为实际像素坐标。
    /// </summary>
    public static PixelPoint ToPixel(NormalizedPoint p, int screenW, int screenH)
        => new(
            (int)Math.Round(p.X / 1000.0 * screenW),
            (int)Math.Round(p.Y / 1000.0 * screenH));

    private static string DetectMimeType(byte[] data)
    {
        if (data.Length >= 4 &&
            data[0] == 0x89 && data[1] == 0x50 &&
            data[2] == 0x4E && data[3] == 0x47)
            return "image/png";
        if (data.Length >= 2 &&
            data[0] == 0xFF && data[1] == 0xD8)
            return "image/jpeg";
        return "image/png";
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
//   var result = await tars.AskAsync(screenshot, "点击开始游戏按钮");
//
//   if (result.Point is { } p)
//   {
//       var pixel = UITarsClient.ToPixel(p, screenW: 2560, screenH: 1440);
//       Console.WriteLine($"归一化: ({p.X}, {p.Y})");
//       Console.WriteLine($"像素坐标: ({pixel.X}, {pixel.Y})");
//   }
//   else
//   {
//       Console.WriteLine("未识别到坐标，原始回答: " + result.RawContent);
//   }
//
// ─────────────────────────────────────────────
// 【示例 2】截取当前屏幕再发送（需 System.Drawing / ScreenCapture 库）
//
//   // 1. 截图到内存流
//   using var bmp = new System.Drawing.Bitmap(
//       Screen.PrimaryScreen.Bounds.Width,
//       Screen.PrimaryScreen.Bounds.Height);
//   using var g = System.Drawing.Graphics.FromImage(bmp);
//   g.CopyFromScreen(0, 0, 0, 0, bmp.Size);
//   using var ms = new MemoryStream();
//   bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
//
//   // 2. 调用 UI-TARS
//   using var tars = new UITarsClient();
//   var result = await tars.AskAsync(ms.ToArray(), "找到"确认"按钮并返回坐标");
//
// ─────────────────────────────────────────────
// 【Prompt 编写建议】
//
//   好：  "找到屏幕上蓝色的'提交'按钮，返回其中心坐标"
//   好：  "请找出扫雷棋盘第2行第3列格子的中心坐标"
//   差：  "在哪里点击？"（描述不清，坐标可能不准）
//
//   若要让模型同时返回多个坐标，将 SystemPrompt 末尾改为：
//     "Return each element as <|box_start|>(x,y)<|box_end|> on a separate line."
//   再用 Regex.Matches 提取所有匹配项。
//
// ─────────────────────────────────────────────
// 【前置条件】
//   1. 启动 LM Studio，加载 ui-tars-7b-dpo 模型
//   2. 确认 Local Server 已运行，默认端口 1234
//   3. 项目添加 System.Net.Http 和 System.Text.Json（.NET 6+ 内置）
// ─────────────────────────────────────────────
