# Win11 Remote Control Skill

[English](README.en.md) | 中文

一个运行在 Windows 11 上的轻量级 HTTP 代理服务，为 LLM（大语言模型，如 Claude）提供安全、可控的远程桌面操作能力。

## 功能特性

- **截图**：捕获指定显示器画面，支持 JPEG 质量调节，自动渲染鼠标光标
- **鼠标控制**：移动（绝对/相对坐标）、单击/双击（左/右/中键）、滚轮滚动
- **键盘输入**：按键模拟（支持组合键）、文本输入（通过剪贴板注入，完整 Unicode 支持）
- **剪贴板操作**：读取、写入、粘贴
- **系统托盘集成**：最小化到托盘，开机自启，低占用常驻后台
- **Token 鉴权**：SHA256 哈希验证，防止未授权访问
- **请求频率限制**：按 IP 限速，防止滥用
- **请求日志**：自动记录操作审计日志，7 天自动清理

## 系统要求

- Windows 10 (19041+) / Windows 11
- .NET 8.0 Runtime
- Python 3.x（仅 CLI 客户端需要）

## 构建

```bash
cd csproject
dotnet build Win11RemoteControl.sln
```

或使用 Visual Studio 2022 打开 `Win11RemoteControl.sln` 直接构建。

## 使用

### 启动服务

运行 `Win11RemoteControl.exe`，程序默认最小化到系统托盘，HTTP 服务自动在 `127.0.0.1:8989` 启动。

首次启动会在 `%APPDATA%\Win11RemoteControl\config.json` 生成配置文件及默认 Token。

### 配置

通过主界面或直接编辑配置文件修改：

| 参数 | 默认值 | 说明 |
|------|--------|------|
| `Port` | `8989` | HTTP 监听端口 |
| `BindAddress` | `127.0.0.1` | 监听地址（局域网访问改为 `0.0.0.0`） |
| `AuthToken` | 随机生成 | 鉴权 Token |
| `ScreenshotQuality` | `80` | JPEG 截图质量（1-100） |
| `RateLimitPerSecond` | `10` | 每 IP 每秒最大请求数 |
| `AutoStart` | `true` | 启动时自动开启 HTTP 服务 |
| `StartMinimized` | `false` | 启动时最小化到托盘 |
| `EnableLogging` | `true` | 启用请求日志 |
| `AutoStartWithWindows` | `false` | 开机自启 |

## API 端点

所有需要鉴权的接口须在请求头中携带 `X-Auth-Token: <your_token>`。

| 方法 | 路径 | 鉴权 | 说明 |
|------|------|------|------|
| GET | `/api/health` | 否 | 服务健康检查 |
| GET | `/api/screenshot` | 是 | 截取屏幕 |
| POST | `/api/mouse/move` | 是 | 移动鼠标 |
| POST | `/api/mouse/click` | 是 | 鼠标点击 |
| POST | `/api/mouse/scroll` | 是 | 鼠标滚轮 |
| POST | `/api/keyboard/press` | 是 | 按键/组合键 |
| POST | `/api/keyboard/type` | 是 | 输入文本 |
| GET | `/api/clipboard/get` | 是 | 读取剪贴板 |
| POST | `/api/clipboard/set` | 是 | 写入剪贴板 |
| POST | `/api/clipboard/paste` | 是 | 粘贴文本 |

响应格式统一为：
```json
{ "code": 0, "msg": "success", "data": { ... } }
```

详细接口文档参见 [csproject/API文档.md](csproject/API文档.md)。

## Python CLI 客户端

`skill/win11-remote-control/scripts/win11_remote.py` 提供命令行调用接口：

```bash
# 健康检查
python win11_remote.py health

# 截图保存到文件
python win11_remote.py screenshot screen.jpg

# 移动鼠标到绝对坐标
python win11_remote.py mouse move 960 540

# 鼠标左键单击
python win11_remote.py mouse click

# 按下 Ctrl+C
python win11_remote.py keyboard press c ctrl

# 输入文本（支持中文、emoji）
python win11_remote.py keyboard type "Hello World"

# 读取剪贴板
python win11_remote.py clipboard get

# 粘贴文本
python win11_remote.py clipboard paste "需要粘贴的内容"
```

## OpenClaw 集成

本项目为 [OpenClaw](https://github.com/OpenClaw) Agent 平台的标准 Skill，遵循 OpenClaw Skill 规范。

### 工作原理

OpenClaw 通过统一的工具配置文件 `~/.openclaw/workspace/TOOLS.md` 管理所有已注册工具的连接信息。Python 客户端启动时自动读取该文件获取服务地址和 Token，无需手动传参。

### 注册技能

**1. 将 Skill 目录放到 OpenClaw 技能路径下**（或按 OpenClaw 文档配置技能加载路径）：

```
~/.openclaw/skills/win11-remote-control/
    SKILL.md
    scripts/win11_remote.py
    references/api.md
```

**2. 在 `~/.openclaw/workspace/TOOLS.md` 中添加连接信息**，格式如下：

```markdown
## Win11 远程控制代理

- 服务地址: http://127.0.0.1:8989
- 鉴权Token: <your_token>
```

> Token 从程序主界面复制，或查看 `%APPDATA%\Win11RemoteControl\config.json` 中的 `AuthToken` 字段。

**3. OpenClaw Agent 即可通过自然语言指令调用本技能**，例如：

- "截一张当前屏幕"
- "把鼠标移到屏幕中央并点击"
- "按 Win+R 打开运行窗口，输入 notepad 并回车"
- "读取剪贴板内容"

### Skill 元数据

技能定义文件 `skill/win11-remote-control/SKILL.md` 包含技能名称、描述和调用示例，OpenClaw 根据此文件决定何时调用该技能。

## Claude Agent 集成

本项目同时支持作为 Claude Skill 使用，技能定义位于 `skill/win11-remote-control/SKILL.md`。将该技能加载到 Claude 后，Agent 可通过自然语言指令完成截图、操作鼠标键盘等桌面自动化任务。

## 安全说明

- 默认仅监听本机回环地址 `127.0.0.1`，外部无法直接访问
- 若需局域网访问，务必配合防火墙规则限制来源 IP
- Token 应妥善保管，避免泄露
- 所有操作以当前用户权限执行，不需要也不建议以管理员身份运行

## 项目结构

```
RemoteControl-Skill/
├── csproject/                  # C# WPF 主程序
│   ├── Services/               # 核心服务（HTTP、截图、鼠标、键盘、鉴权等）
│   ├── Models/                 # 数据模型
│   ├── Helpers/                # 工具类
│   ├── MainWindow.xaml(.cs)    # WPF 设置界面
│   ├── App.xaml(.cs)           # 应用入口
│   └── API文档.md              # 接口文档
└── skill/
    └── win11-remote-control/
        ├── SKILL.md            # Claude Skill 元数据
        ├── scripts/
        │   └── win11_remote.py # Python CLI 客户端
        └── references/
            └── api.md          # API 参考文档
```

## 技术栈

- **语言**：C# 12 / Python 3
- **UI**：WPF (.NET 8)
- **HTTP 服务**：ASP.NET Core Minimal APIs (Kestrel)
- **输入模拟**：InputSimulator + Windows user32.dll
- **截图**：Windows GDI+ API
- **序列化**：Newtonsoft.Json
