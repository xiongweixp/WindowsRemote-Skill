# UI-TARS C# 调用说明

基于 [ui-tars-7b-dpo](https://huggingface.co/ByteDance-Seed/UI-TARS-7B-DPO) 模型，通过 LM Studio 本地部署，提供截图坐标识别能力。

---

## 前置条件

1. 安装并启动 **LM Studio**
2. 下载并加载模型 `ui-tars-7b-dpo`
3. 启动 Local Server（默认端口 `1234`）
4. C# 项目目标框架：**.NET 6+**（`System.Text.Json`、`System.Net.Http` 已内置，无需额外 NuGet 包）

---

## 文件说明

| 文件 | 说明 |
|------|------|
| `UITarsClient.cs` | 接口 + 实现 + 数据模型，复制进项目即可使用 |
| `screen.png` | 测试用截图 |
| `test_vision.py` | Python 原始测试脚本（参考用） |

---

## 快速开始

### 1. 引入文件

将 `UITarsClient.cs` 复制到你的 C# 项目中。

### 2. 最简调用

```csharp
using var tars = new UITarsClient();

byte[] screenshot = await File.ReadAllBytesAsync("screen.png");
var result = await tars.AskAsync(screenshot, "点击开始游戏按钮");

if (result.Point is { } p)
{
    // 归一化坐标（0~1000）
    Console.WriteLine($"归一化坐标: ({p.X}, {p.Y})");

    // 换算为实际像素坐标（传入你的屏幕分辨率）
    var pixel = UITarsClient.ToPixel(p, screenW: 2560, screenH: 1440);
    Console.WriteLine($"像素坐标: ({pixel.X}, {pixel.Y})");
}
else
{
    Console.WriteLine("未识别到坐标，原始回答: " + result.RawContent);
}
```

### 3. 自定义服务地址 / 模型名

```csharp
// 修改 LM Studio 端口或使用其他兼容服务
var tars = new UITarsClient(
    baseUrl: "http://127.0.0.1:5000/v1",
    model:   "ui-tars-7b-dpo"
);
```

### 4. 截取当前屏幕后直接调用

```csharp
// 需引用 System.Drawing.Common（NuGet: System.Drawing.Common）
using var bmp = new System.Drawing.Bitmap(
    Screen.PrimaryScreen.Bounds.Width,
    Screen.PrimaryScreen.Bounds.Height);
using var g = System.Drawing.Graphics.FromImage(bmp);
g.CopyFromScreen(0, 0, 0, 0, bmp.Size);

using var ms = new MemoryStream();
bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);

using var tars = new UITarsClient();
var result = await tars.AskAsync(ms.ToArray(), "找到"确认"按钮并返回坐标");
```

---

## 返回值结构

```
UITarsResult
├── Point : NormalizedPoint?   归一化坐标，识别失败时为 null
│   ├── X : int                范围 0~1000
│   └── Y : int                范围 0~1000
└── RawContent : string        模型原始回答（用于调试）
```

换算像素坐标：

```csharp
PixelPoint pixel = UITarsClient.ToPixel(result.Point, screenW, screenH);
// pixel.X, pixel.Y — 实际像素坐标
```

---

## System Prompt

模型初始化时使用以下 Prompt（定义在 `UITarsClient.SystemPrompt` 常量中）：

```
You are a GUI agent. You are given a task and a screenshot of the current state of the screen.
You need to perform the task by outputting actions.
The coordinate system is normalized to [0, 1000] for both x and y axes.
When asked to locate an element, respond ONLY with <|box_start|>(x,y)<|box_end|>.
Do not output any other text.
```

如需修改行为（例如同时返回多个坐标），直接修改该常量或在构造时传入自定义 Prompt。

---

## 坐标格式说明

模型返回格式：

```
<|box_start|>(423, 671)<|box_end|>
```

| 字段 | 说明 |
|------|------|
| `423` | X 轴归一化值，范围 0~1000，对应屏幕从左到右 |
| `671` | Y 轴归一化值，范围 0~1000，对应屏幕从上到下 |

换算公式：

```
像素X = round(归一化X / 1000 × 屏幕宽度)
像素Y = round(归一化Y / 1000 × 屏幕高度)
```

---

## Prompt 编写建议

| 写法 | 效果 |
|------|------|
| `"找到蓝色的'提交'按钮，返回其中心坐标"` | ✅ 明确，识别率高 |
| `"请找出扫雷棋盘第2行第3列格子的中心坐标"` | ✅ 位置描述具体 |
| `"在哪里点击？"` | ❌ 过于模糊 |
| `"点击按钮"` | ❌ 未指定哪个按钮 |

---

## 错误排查

| 现象 | 原因 | 解决 |
|------|------|------|
| `HttpRequestException` | LM Studio Server 未启动 | 检查端口 1234 是否监听 |
| `Point` 为 null | 模型未按格式输出 | 查看 `RawContent`，优化 Prompt |
| 坐标明显偏移 | `ToPixel` 传入分辨率有误 | 确认 `screenW/screenH` 与截图实际尺寸一致 |
| 响应超时 | 模型推理慢 | `UITarsClient` 默认超时 120s，可在构造后修改 `_http.Timeout` |
