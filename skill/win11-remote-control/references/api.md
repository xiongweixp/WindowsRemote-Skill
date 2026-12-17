# Win11 Remote Control Agent — 接口文档

## 概述

本服务是运行在 Windows 11 上的轻量级 HTTP 代理服务，为大语言模型提供安全、可控的远程桌面操作能力。

- **默认地址**：`http://127.0.0.1:8989`
- **协议**：HTTP/1.1
- **数据格式**：JSON（`Content-Type: application/json`）
- **鉴权方式**：请求头 `X-Auth-Token: <授权码>`

---

## 统一响应格式

所有接口均返回以下结构：

```json
{
  "code": 200,
  "msg": "success",
  "data": {}
}
```

| 字段   | 类型   | 说明 |
|--------|--------|------|
| `code` | int    | 状态码：`200` 成功 / `400` 参数错误 / `403` 鉴权失败 / `500` 服务内部错误 |
| `msg`  | string | 状态描述 |
| `data` | object | 业务数据，无数据时为 `null` |

---

## 鉴权说明

除 `/api/health` 外，所有接口需在请求头携带授权码：

```
X-Auth-Token: 6E37A288DC844762
```

鉴权失败响应：

```json
{ "code": 403, "msg": "invalid or missing auth token", "data": null }
```

---

## 接口列表

### 1. 健康检查

**GET** `/api/health`

无需鉴权。

**响应示例：**
```json
{
  "code": 200,
  "msg": "success",
  "data": {
    "status": "running",
    "uptime": "01:23:45",
    "totalRequests": 42
  }
}
```

| 字段            | 类型   | 说明 |
|-----------------|--------|------|
| `status`        | string | 服务状态，固定为 `"running"` |
| `uptime`        | string | 服务运行时长，格式 `HH:mm:ss` |
| `totalRequests` | int    | 本次启动后的累计请求数 |

---

### 2. 屏幕截图

**GET** `/api/screenshot`

截取指定显示器的当前屏幕，返回 Base64 编码的 JPEG 图像。

**Query 参数：**

| 参数      | 类型 | 必填 | 默认值 | 说明 |
|-----------|------|------|--------|------|
| `quality` | int  | 否   | 80     | 图像压缩质量，范围 `1~100` |
| `monitor` | int  | 否   | 0      | 显示器索引，0 为主显示器 |

**请求示例：**
```
GET /api/screenshot?quality=80&monitor=0
X-Auth-Token: 6E37A288DC844762
```

**响应示例：**
```json
{
  "code": 200,
  "msg": "success",
  "data": {
    "image": "/9j/4AAQSkZJRgAB...",
    "format": "jpg",
    "width": 2560,
    "height": 1440
  }
}
```

| 字段     | 类型   | 说明 |
|----------|--------|------|
| `image`  | string | Base64 编码的 JPEG 图像数据 |
| `format` | string | 图像格式，固定为 `"jpg"` |
| `width`  | int    | 截图宽度（像素） |
| `height` | int    | 截图高度（像素） |

---

### 3. 屏幕元素定位

**POST** `/api/screen/locate`

截取所选屏幕，调用本地 MAI-UI 模型定位目标。截图保持宽高比缩放，返回可直接用于鼠标移动的虚拟桌面绝对像素坐标；多显示器时坐标可能为负。

> **前置条件**：本机 `127.0.0.1:9931` 的 OpenAI 兼容服务提供 `MAI-UI-8B-GGUF` 模型。

**请求体：**

```json
{
  "description": "蓝色的确认按钮",
  "monitor": 0
}
```

| 字段          | 类型   | 必填 | 默认值 | 说明 |
|---------------|--------|------|--------|------|
| `description` | string | 是   | —      | 屏幕目标的自然语言描述（越具体识别率越高） |
| `monitor`     | int    | 否   | `0`    | 显示器索引，0 为主显示器 |

**描述建议：**

| 写法 | 效果 |
|------|------|
| `"蓝色的'提交'按钮"` | 推荐，颜色+文字双重定位 |
| `"屏幕右下角的关闭按钮"` | 推荐，位置+功能描述 |
| `"按钮"` | 不推荐，过于模糊 |

**响应示例（成功）：**
```json
{
  "code": 200,
  "msg": "success",
  "data": {
    "x": 960,
    "y": 540,
    "normalizedX": 500,
    "normalizedY": 375,
    "screenWidth": 1920,
    "screenHeight": 1440
  }
}
```

| 字段           | 类型 | 说明 |
|----------------|------|------|
| `x`            | int  | 目标元素的实际像素 X 坐标 |
| `y`            | int  | 目标元素的实际像素 Y 坐标 |
| `normalizedX`  | int  | 截图内归一化坐标 X，范围 `0~1000` |
| `normalizedY`  | int  | 截图内归一化坐标 Y，范围 `0~1000` |
| `screenWidth`  | int  | 截图时屏幕宽度（像素） |
| `screenHeight` | int  | 截图时屏幕高度（像素） |

**响应示例（未找到元素）：**
```json
{
  "code": 400,
  "msg": "element not found: <model raw output>",
  "data": null
}
```

**响应示例（模型输出无法解析）：**
```json
{
  "code": 400,
  "msg": "model output parse error: <model raw output>",
  "data": null
}
```

两种失败均使用响应体中的 `code` 区分，HTTP 状态仍为 200。模型连接或超时错误返回响应体 `code` 500。启用服务日志时，原始模型输出会记录在日志中。

---

### 4. 鼠标移动

**POST** `/api/mouse/move`

移动鼠标到指定位置。

**请求体：**

```json
{
  "x": 960,
  "y": 540,
  "relative": false
}
```

| 字段       | 类型    | 必填 | 默认值  | 说明 |
|------------|---------|------|---------|------|
| `x`        | int     | 是   | —       | 目标 X 坐标（像素） |
| `y`        | int     | 是   | —       | 目标 Y 坐标（像素） |
| `relative` | boolean | 否   | `false` | `true` 为相对当前位置移动，`false` 为绝对坐标 |

**响应示例：**
```json
{
  "code": 200,
  "msg": "success",
  "data": { "x": 960, "y": 540 }
}
```

`data.x` / `data.y` 为移动后鼠标的实际坐标。

---

### 5. 鼠标点击

**POST** `/api/mouse/click`

在鼠标当前位置执行点击。通常与 `/api/mouse/move` 配合使用。

**请求体：**

```json
{
  "button": "left",
  "double": false
}
```

| 字段     | 类型    | 必填 | 默认值   | 说明 |
|----------|---------|------|----------|------|
| `button` | string  | 否   | `"left"` | 鼠标键：`left` / `right` / `middle` / `x1`（前进）/ `x2`（后退） |
| `double` | boolean | 否   | `false`  | `true` 为双击，`false` 为单击 |

**请求示例（右键单击）：**
```json
{ "button": "right", "double": false }
```

**请求示例（左键双击）：**
```json
{ "button": "left", "double": true }
```

**响应示例：**
```json
{ "code": 200, "msg": "success", "data": null }
```

---

### 6. 鼠标滚轮

**POST** `/api/mouse/scroll`

在鼠标当前位置滚动滚轮。

**请求体：**

```json
{ "amount": 3 }
```

| 字段     | 类型 | 必填 | 默认值 | 说明 |
|----------|------|------|--------|------|
| `amount` | int  | 否   | `3`    | 滚动格数：正数向上滚，负数向下滚。每格对应系统一个 `WHEEL_DELTA`（120）|

**响应示例：**
```json
{ "code": 200, "msg": "success", "data": null }
```

---

### 7. 键盘按键

**POST** `/api/keyboard/press`

模拟键盘按键，支持单键和组合键。

**请求体：**

```json
{
  "key": "c",
  "modifiers": ["ctrl"]
}
```

| 字段        | 类型       | 必填 | 默认值 | 说明 |
|-------------|------------|------|--------|------|
| `key`       | string     | 是   | —      | 键名（见下方键名对照表） |
| `modifiers` | string[]   | 否   | `[]`   | 修饰键列表：`ctrl` / `alt` / `shift` / `win` |

**常用键名对照表：**

| 类别     | 键名 |
|----------|------|
| 字母     | `a`~`z` |
| 数字     | `0`~`9` |
| 功能键   | `f1`~`f12` |
| 控制键   | `enter` `space` `tab` `escape`（`esc`） `backspace` `delete`（`del`） `insert` |
| 方向键   | `left` `right` `up` `down` |
| 翻页     | `home` `end` `pageup`（`pgup`） `pagedown`（`pgdn`） |
| 修饰键   | `ctrl` `alt` `shift` `win` `lctrl` `rctrl` `lalt` `ralt` `lshift` `rshift` |
| 系统键   | `printscreen` `scrolllock` `pause` `capslock` `numlock` |
| 小键盘   | `numpad0`~`numpad9` `multiply` `add` `subtract` `decimal` `divide` |
| 符号     | `;` `=` `,` `-` `.` `/` `` ` `` `[` `]` `\` `'` |

**常用组合键示例：**

| 操作         | 请求 |
|--------------|------|
| 复制 Ctrl+C  | `{"key":"c","modifiers":["ctrl"]}` |
| 粘贴 Ctrl+V  | `{"key":"v","modifiers":["ctrl"]}` |
| 全选 Ctrl+A  | `{"key":"a","modifiers":["ctrl"]}` |
| 撤销 Ctrl+Z  | `{"key":"z","modifiers":["ctrl"]}` |
| 切换窗口 Alt+Tab | `{"key":"tab","modifiers":["alt"]}` |
| 显示桌面 Win+D   | `{"key":"d","modifiers":["win"]}` |
| 打开运行 Win+R   | `{"key":"r","modifiers":["win"]}` |
| 任务管理器 Ctrl+Shift+Esc | `{"key":"escape","modifiers":["ctrl","shift"]}` |

**响应示例：**
```json
{ "code": 200, "msg": "success", "data": null }
```

键名不存在时：
```json
{ "code": 400, "msg": "unknown key: INVALIDKEY", "data": null }
```

---

### 8. 文字输入

**POST** `/api/keyboard/type`

输入任意文本，完整支持中文、日文、emoji 等所有 Unicode 字符。
实现方式：写入剪贴板后模拟 `Ctrl+V` 粘贴，与系统输入法、键盘布局无关。

**请求体：**

```json
{ "text": "你好世界 Hello World 🎉" }
```

| 字段   | 类型   | 必填 | 说明 |
|--------|--------|------|------|
| `text` | string | 是   | 要输入的文本，支持所有 Unicode 字符 |

> **注意**：调用前需确保目标输入框已获得焦点（已被点击选中）。

**响应示例：**
```json
{ "code": 200, "msg": "success", "data": null }
```

---

### 9. 获取剪贴板

**GET** `/api/clipboard/get`

读取当前剪贴板中的文本内容。

**请求示例：**
```
GET /api/clipboard/get
X-Auth-Token: 6E37A288DC844762
```

**响应示例：**
```json
{
  "code": 200,
  "msg": "success",
  "data": { "text": "剪贴板中的内容" }
}
```

剪贴板为空或不含文本时 `data.text` 为空字符串 `""`。

---

### 10. 设置剪贴板

**POST** `/api/clipboard/set`

将文本写入剪贴板。传空字符串 `""` 时清空剪贴板。

**请求体：**

```json
{ "text": "要写入的内容" }
```

**响应示例：**
```json
{ "code": 200, "msg": "success", "data": null }
```

---

### 11. 设置剪贴板并粘贴

**POST** `/api/clipboard/paste`

写入剪贴板后立即模拟 `Ctrl+V` 粘贴到当前焦点位置。等效于先调 `/clipboard/set` 再调 `/keyboard/press`（Ctrl+V）。

**请求体：**

```json
{ "text": "直接粘贴这段文字" }
```

**响应示例：**
```json
{ "code": 200, "msg": "success", "data": null }
```

---

## 错误响应一览

| code | 场景 |
|------|------|
| `400` | 请求体格式错误、缺少必填参数、键名不存在、元素未找到、超出速率限制 |
| `403` | 未携带 `X-Auth-Token` 或授权码错误 |
| `500` | 服务内部错误（截图失败、操作系统拒绝、MAI-UI 连接失败等） |

速率限制错误示例（默认每 IP 每秒最多 10 次）：
```json
{ "code": 400, "msg": "rate limit exceeded", "data": null }
```

---

## 完整调用示例

### cURL

```bash
BASE=http://127.0.0.1:8989
TOKEN=3F0697788EB54A9E

# 健康检查
curl $BASE/api/health

# 截图（保存到本地）
curl "$BASE/api/screenshot?quality=80" -H "X-Auth-Token: $TOKEN" \
  | python3 -c "import sys,json,base64; d=json.load(sys.stdin); open('screen.jpg','wb').write(base64.b64decode(d['data']['image']))"

# 定位屏幕元素，获取像素坐标
curl -X POST $BASE/api/screen/locate -H "X-Auth-Token: $TOKEN" -H "Content-Type: application/json" \
  -d '{"description":"蓝色的确认按钮"}'

# 移动鼠标并左键点击
curl -X POST $BASE/api/mouse/move  -H "X-Auth-Token: $TOKEN" -H "Content-Type: application/json" -d '{"x":960,"y":540}'
curl -X POST $BASE/api/mouse/click -H "X-Auth-Token: $TOKEN" -H "Content-Type: application/json" -d '{"button":"left"}'

# 按 Win+R 打开运行对话框，输入 notepad 并回车
curl -X POST $BASE/api/keyboard/press -H "X-Auth-Token: $TOKEN" -H "Content-Type: application/json" -d '{"key":"r","modifiers":["win"]}'
curl -X POST $BASE/api/keyboard/type  -H "X-Auth-Token: $TOKEN" -H "Content-Type: application/json" -d '{"text":"notepad"}'
curl -X POST $BASE/api/keyboard/press -H "X-Auth-Token: $TOKEN" -H "Content-Type: application/json" -d '{"key":"enter"}'
```

### Python

```python
import requests, base64

BASE    = "http://127.0.0.1:8989"
HEADERS = {"X-Auth-Token": "3F0697788EB54A9E", "Content-Type": "application/json"}

def get(path, **params):
    return requests.get(BASE + path, headers=HEADERS, params=params).json()

def post(path, **body):
    return requests.post(BASE + path, headers=HEADERS, json=body).json()

# 截图并保存
data = get("/api/screenshot", quality=80)
with open("screen.jpg", "wb") as f:
    f.write(base64.b64decode(data["data"]["image"]))

# 定位元素并点击
result = post("/api/screen/locate", description="蓝色的确认按钮")
if result["code"] == 200:
    x, y = result["data"]["x"], result["data"]["y"]
    post("/api/mouse/move", x=x, y=y)
    post("/api/mouse/click", button="left")

# 输入中文
post("/api/keyboard/type", text="你好世界")
```

---

## LLM Agent 集成

项目 `skills/` 目录提供了开箱即用的 Claude Agent 集成：

```bash
pip install anthropic requests

# 单次任务
python skills/agent.py "帮我打开记事本并输入 Hello World"

# 交互模式
python skills/agent.py
```

工具定义文件 `skills/tools.json` 遵循 Anthropic tool_use 格式，可直接用于其他兼容 OpenAI function calling 格式的框架。
