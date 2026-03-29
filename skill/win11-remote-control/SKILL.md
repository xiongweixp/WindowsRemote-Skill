---
name: win11-remote-control
description: 远程控制Windows 11桌面的技能，支持屏幕截图、鼠标操作、键盘输入、剪贴板操作等功能。当需要操作远程Windows电脑、获取桌面内容、模拟键鼠输入时使用此技能。
---

# Win11 远程控制技能

## 配置说明
默认服务地址和鉴权Token已预配置在TOOLS.md中：
- 服务地址：`http://127.0.0.1:8989`
- 鉴权Token：`3F0697788EB54A9E`

## 核心功能
| 功能 | 说明 |
|------|------|
| 健康检查 | 确认远程控制服务是否正常运行 |
| 屏幕截图 | 获取远程桌面的实时截图 |
| 鼠标操作 | 移动鼠标、点击、滚轮滚动 |
| 键盘操作 | 模拟按键、组合键、输入任意文本 |
| 剪贴板操作 | 读取/写入剪贴板内容、直接粘贴文本 |

## 使用流程
1. 首先调用健康检查接口确认服务可用
2. 根据需求调用对应的接口完成操作
3. 复杂操作可结合截图分析后执行后续步骤

## 调用示例
### Python 脚本调用
使用scripts/win11_remote.py脚本完成操作：
```python
# 健康检查
python scripts/win11_remote.py health

# 截图保存到本地
python scripts/win11_remote.py screenshot screen.jpg

# 移动鼠标到(960,540)并左键点击
python scripts/win11_remote.py mouse move 960 540
python scripts/win11_remote.py mouse click left

# 按Win+R打开运行窗口
python scripts/win11_remote.py keyboard press r win

# 输入文本
python scripts/win11_remote.py keyboard type "你好世界"
```

## 参考文档
详细接口说明见 [references/api.md](references/api.md)
