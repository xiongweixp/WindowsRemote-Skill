# Win11 Remote Control Skill

English | [中文](README.md)

A lightweight HTTP proxy service running on Windows 11 that gives LLMs (e.g. Claude) safe and controlled remote desktop operation capabilities.

## Features

- **Screenshot**: Capture any monitor with configurable JPEG quality, cursor overlay included
- **Mouse Control**: Move (absolute/relative), single/double click (left/right/middle), scroll wheel
- **Keyboard Input**: Key press simulation with modifier combos, text input via clipboard injection (full Unicode support)
- **Clipboard**: Read, write, and paste
- **System Tray**: Minimize to tray, optional auto-start with Windows, low-footprint background process
- **Token Auth**: SHA256 hash verification to block unauthorized access
- **Rate Limiting**: Per-IP throttling to prevent abuse
- **Request Logging**: Audit log with 7-day auto-rotation

## Requirements

- Windows 10 (19041+) / Windows 11
- .NET 8.0 Runtime
- Python 3.x (only required for the CLI client)

## Build

```bash
cd csproject
dotnet build Win11RemoteControl.sln
```

Or open `Win11RemoteControl.sln` in Visual Studio 2022 and build from there.

## Usage

### Starting the Service

Run `Win11RemoteControl.exe`. The app minimizes to the system tray and starts the HTTP server on `127.0.0.1:8989` automatically.

On first launch, a config file and default token are generated at `%APPDATA%\Win11RemoteControl\config.json`.

### Configuration

Adjust via the main UI or by editing the config file directly:

| Parameter | Default | Description |
|-----------|---------|-------------|
| `Port` | `8989` | HTTP listen port |
| `BindAddress` | `127.0.0.1` | Listen address (use `0.0.0.0` for LAN access) |
| `AuthToken` | Auto-generated | Authentication token |
| `ScreenshotQuality` | `80` | JPEG screenshot quality (1–100) |
| `RateLimitPerSecond` | `10` | Max requests per IP per second |
| `AutoStart` | `true` | Start HTTP server on app launch |
| `StartMinimized` | `false` | Minimize to tray on startup |
| `EnableLogging` | `true` | Enable request logging |
| `AutoStartWithWindows` | `false` | Launch on Windows startup |

## API Endpoints

All authenticated endpoints require the header `X-Auth-Token: <your_token>`.

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/api/health` | No | Service health check |
| GET | `/api/screenshot` | Yes | Capture screen |
| POST | `/api/mouse/move` | Yes | Move cursor |
| POST | `/api/mouse/click` | Yes | Mouse click |
| POST | `/api/mouse/scroll` | Yes | Scroll wheel |
| POST | `/api/keyboard/press` | Yes | Press key / key combo |
| POST | `/api/keyboard/type` | Yes | Type text |
| GET | `/api/clipboard/get` | Yes | Read clipboard |
| POST | `/api/clipboard/set` | Yes | Write clipboard |
| POST | `/api/clipboard/paste` | Yes | Paste text |

All responses share a unified format:
```json
{ "code": 0, "msg": "success", "data": { ... } }
```

See [csproject/API文档.md](csproject/API文档.md) for full endpoint reference.

## Python CLI Client

`skill/win11-remote-control/scripts/win11_remote.py` provides a command-line interface:

```bash
# Health check
python win11_remote.py health

# Take a screenshot and save to file
python win11_remote.py screenshot screen.jpg

# Move mouse to absolute coordinates
python win11_remote.py mouse move 960 540

# Left-click
python win11_remote.py mouse click

# Press Ctrl+C
python win11_remote.py keyboard press c ctrl

# Type text (Unicode, emoji supported)
python win11_remote.py keyboard type "Hello World"

# Read clipboard
python win11_remote.py clipboard get

# Paste text
python win11_remote.py clipboard paste "text to paste"
```

## OpenClaw Integration

This project is a standard Skill for the [OpenClaw](https://github.com/OpenClaw) agent platform, conforming to the OpenClaw Skill specification.

### How It Works

OpenClaw uses a central tool configuration file at `~/.openclaw/workspace/TOOLS.md` to store connection details for all registered tools. The Python client reads this file automatically on startup to obtain the server URL and token — no manual argument passing required.

### Registering the Skill

**1. Place the skill directory under your OpenClaw skills path** (or configure the skill load path per the OpenClaw docs):

```
~/.openclaw/skills/win11-remote-control/
    SKILL.md
    scripts/win11_remote.py
    references/api.md
```

**2. Add the connection info to `~/.openclaw/workspace/TOOLS.md`:**

```markdown
## Win11 远程控制代理

- 服务地址: http://127.0.0.1:8989
- 鉴权Token: <your_token>
```

> Copy the token from the main UI, or look up `AuthToken` in `%APPDATA%\Win11RemoteControl\config.json`.

**3. The OpenClaw agent can now invoke this skill via natural language**, for example:

- "Take a screenshot of the current screen"
- "Move the mouse to the center of the screen and click"
- "Press Win+R, type notepad, and hit Enter"
- "Read the clipboard contents"

### Skill Metadata

The skill definition file `skill/win11-remote-control/SKILL.md` contains the skill name, description, and usage examples. OpenClaw uses this file to determine when to invoke the skill.

## Claude Agent Integration

This project also works as a Claude Skill. The skill definition is at `skill/win11-remote-control/SKILL.md`. Once loaded into Claude, the agent can complete desktop automation tasks — screenshots, mouse/keyboard control — via natural language instructions.

## Security

- Binds to `127.0.0.1` by default; not reachable from outside the machine
- For LAN access, restrict incoming connections with firewall rules
- Keep your token secret; rotate it via the UI if compromised
- All operations run under the current user — do not run as Administrator

## Project Structure

```
RemoteControl-Skill/
├── csproject/                  # C# WPF application
│   ├── Services/               # Core services (HTTP, screenshot, mouse, keyboard, auth, etc.)
│   ├── Models/                 # Data models
│   ├── Helpers/                # Utility classes
│   ├── MainWindow.xaml(.cs)    # WPF settings UI
│   ├── App.xaml(.cs)           # Application entry point
│   └── API文档.md              # API documentation
└── skill/
    └── win11-remote-control/
        ├── SKILL.md            # OpenClaw / Claude skill metadata
        ├── scripts/
        │   └── win11_remote.py # Python CLI client
        └── references/
            └── api.md          # API reference
```

## Tech Stack

- **Languages**: C# 12 / Python 3
- **UI**: WPF (.NET 8)
- **HTTP Server**: ASP.NET Core Minimal APIs (Kestrel)
- **Input Simulation**: InputSimulator + Windows user32.dll
- **Screenshot**: Windows GDI+ API
- **Serialization**: Newtonsoft.Json
