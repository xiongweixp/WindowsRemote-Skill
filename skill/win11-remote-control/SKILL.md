---
name: win11-remote-control
description: 远程控制Windows 11桌面的技能，支持屏幕截图、鼠标操作、键盘输入、剪贴板操作等功能。当需要操作远程Windows电脑、获取桌面内容、模拟键鼠输入时使用此技能。
---

# Win11 远程控制技能

## 配置说明
默认服务地址和鉴权Token已预配置在TOOLS.md中：
- 服务地址：`http://127.0.0.1:8989`
- 鉴权Token：`6E37A288DC844762`

## 核心功能
| 功能 | 说明 |
|------|------|
| 健康检查 | 确认远程控制服务是否正常运行 |
| 屏幕截图 | 获取远程桌面的实时截图 |
| **屏幕元素定位** | **根据自然语言描述定位屏幕元素坐标（调用 MAI-UI 视觉模型）** |
| 鼠标操作 | 移动鼠标、点击、滚轮滚动 |
| 键盘操作 | 模拟按键、组合键、输入任意文本 |
| 剪贴板操作 | 读取/写入剪贴板内容、直接粘贴文本 |

## ⚠️ 重要规则：获取屏幕坐标必须使用元素定位接口

**任何情况下，需要获取屏幕上某个目标元素的像素坐标时，必须调用 `screen locate` 命令，严禁根据截图目测估算坐标。**

原因：
- 大模型对截图的坐标估算存在显著误差，尤其是高分辨率或多显示器环境下
- `screen locate` 底层调用 MAI-UI 视觉模型，返回桌面绝对像素坐标
- 返回的 `x`、`y` 已还原到桌面坐标，可直接用于 `mouse move`，不要再次缩放；副屏坐标可能为负
- 模型可能定位不准，操作后检查界面状态，必要时重新定位
- 定位失败时，`element not found` 表示未找到目标；`model output parse error` 表示模型输出无法解析，不要将其当作目标不存在
- 估算坐标会导致鼠标点击位置偏差，操作失败

**正确流程：**
```
截图（了解界面状态） → screen locate（定位目标） → mouse move + click（执行操作） → 检查结果
```

**错误做法（禁止）：**
```
截图 → 目测估算坐标 → mouse move（❌ 坐标不准确，操作会失败）
```

## 使用流程
1. 首先调用健康检查接口确认服务可用
2. 截图了解当前界面状态
3. 需要点击某元素时，**必须**先调用 `screen locate` 获取坐标
4. 使用返回的桌面绝对坐标执行鼠标操作，并检查结果
5. 向用户报告定位结果时，明确给出实际的 X、Y 坐标

## 调用示例
### Python 脚本调用
使用scripts/win11_remote.py脚本完成操作：
```python
# 健康检查
python scripts/win11_remote.py health

# 截图保存到本地
python scripts/win11_remote.py screenshot screen.jpg

# 定位屏幕元素，获取桌面绝对坐标（必须用此方式，禁止目测估算）
python scripts/win11_remote.py screen locate "蓝色的确认按钮"
python scripts/win11_remote.py screen locate "屏幕右下角的关闭按钮" 0

# 将以下示例坐标替换成 screen locate 实际返回的 x、y，再点击
python scripts/win11_remote.py mouse move 960 540
python scripts/win11_remote.py mouse click left

# 按Win+R打开运行窗口
python scripts/win11_remote.py keyboard press r win

# 输入文本
python scripts/win11_remote.py keyboard type "你好世界"
```

## 参考文档
详细接口说明见 [references/api.md](references/api.md)
