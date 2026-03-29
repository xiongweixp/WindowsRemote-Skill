#!/usr/bin/env python3
import requests
import base64
import json
import sys
import os

# 从TOOLS.md读取配置
def get_config():
    config = {
        "base_url": "http://192.168.31.46:8989",
        "token": "3F0697788EB54A9E"
    }
    tools_path = os.path.expanduser("~/.openclaw/workspace/TOOLS.md")
    if os.path.exists(tools_path):
        with open(tools_path, 'r', encoding='utf-8') as f:
            content = f.read()
        for line in content.split('\n'):
            if "Win11 远程控制代理" in line:
                break
            if "服务地址" in line and "http" in line:
                config["base_url"] = line.split(":", 1)[1].strip()
            if "鉴权Token" in line:
                config["token"] = line.split(":", 1)[1].strip()
    return config

CONFIG = get_config()
HEADERS = {
    "X-Auth-Token": CONFIG["token"],
    "Content-Type": "application/json"
}

def health_check():
    """检查服务健康状态"""
    try:
        resp = requests.get(f"{CONFIG['base_url']}/api/health", timeout=5)
        data = resp.json()
        if data["code"] == 200:
            print(f"✅ 服务运行正常，运行时长：{data['data']['uptime']}，累计请求：{data['data']['totalRequests']}")
        else:
            print(f"❌ 服务异常：{data['msg']}")
    except Exception as e:
        print(f"❌ 连接失败：{str(e)}")

def screenshot(output_path, quality=80, monitor=0):
    """截图并保存到文件"""
    try:
        resp = requests.get(
            f"{CONFIG['base_url']}/api/screenshot",
            headers=HEADERS,
            params={"quality": quality, "monitor": monitor},
            timeout=10
        )
        data = resp.json()
        if data["code"] == 200:
            img_data = base64.b64decode(data["data"]["image"])
            with open(output_path, "wb") as f:
                f.write(img_data)
            print(f"✅ 截图已保存到 {output_path}，分辨率：{data['data']['width']}x{data['data']['height']}")
        else:
            print(f"❌ 截图失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 截图出错：{str(e)}")

def mouse_move(x, y, relative=False):
    """移动鼠标"""
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/mouse/move",
            headers=HEADERS,
            json={"x": int(x), "y": int(y), "relative": relative},
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            print(f"✅ 鼠标已移动到 ({data['data']['x']}, {data['data']['y']})")
        else:
            print(f"❌ 移动失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 移动出错：{str(e)}")

def mouse_click(button="left", double=False):
    """鼠标点击"""
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/mouse/click",
            headers=HEADERS,
            json={"button": button, "double": double},
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            print(f"✅ 已{double and '双击' or '单击'}鼠标{button}键")
        else:
            print(f"❌ 点击失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 点击出错：{str(e)}")

def mouse_scroll(amount=3):
    """鼠标滚轮滚动"""
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/mouse/scroll",
            headers=HEADERS,
            json={"amount": int(amount)},
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            print(f"✅ 鼠标滚轮已滚动 {amount} 格")
        else:
            print(f"❌ 滚动失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 滚动出错：{str(e)}")

def keyboard_press(key, modifiers=None):
    """模拟按键"""
    if modifiers is None:
        modifiers = []
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/keyboard/press",
            headers=HEADERS,
            json={"key": key, "modifiers": modifiers},
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            mod_str = "+".join(modifiers + [key])
            print(f"✅ 已按下 {mod_str}")
        else:
            print(f"❌ 按键失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 按键出错：{str(e)}")

def keyboard_type(text):
    """输入文本"""
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/keyboard/type",
            headers=HEADERS,
            json={"text": text},
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            print(f"✅ 已输入文本：{text}")
        else:
            print(f"❌ 输入失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 输入出错：{str(e)}")

def clipboard_get():
    """获取剪贴板内容"""
    try:
        resp = requests.get(
            f"{CONFIG['base_url']}/api/clipboard/get",
            headers=HEADERS,
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            text = data["data"]["text"]
            print(f"📋 剪贴板内容：{text if text else '空'}")
        else:
            print(f"❌ 获取剪贴板失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 获取剪贴板出错：{str(e)}")

def clipboard_set(text):
    """设置剪贴板内容"""
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/clipboard/set",
            headers=HEADERS,
            json={"text": text},
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            print(f"✅ 剪贴板已设置为：{text}")
        else:
            print(f"❌ 设置剪贴板失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 设置剪贴板出错：{str(e)}")

def clipboard_paste(text):
    """设置剪贴板并粘贴"""
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/clipboard/paste",
            headers=HEADERS,
            json={"text": text},
            timeout=5
        )
        data = resp.json()
        if data["code"] == 200:
            print(f"✅ 已粘贴文本：{text}")
        else:
            print(f"❌ 粘贴失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 粘贴出错：{str(e)}")

def print_help():
    """打印帮助信息"""
    help_text = """
Win11 远程控制工具 使用说明：

命令格式：
python win11_remote.py <命令> [参数]

命令列表：
1. 健康检查
   health

2. 屏幕截图
   screenshot <保存路径> [质量(1-100)] [显示器索引]
   示例：screenshot screen.jpg 80 0

3. 鼠标操作
   mouse move <x> <y> [relative]
   mouse click [按钮(left/right/middle)] [double]
   mouse scroll <滚动格数>
   示例：
   mouse move 960 540
   mouse click right
   mouse scroll -3

4. 键盘操作
   keyboard press <按键名> [修饰键1,修饰键2...]
   keyboard type <文本内容>
   示例：
   keyboard press r win
   keyboard press c ctrl
   keyboard type "你好世界"

5. 剪贴板操作
   clipboard get
   clipboard set <文本内容>
   clipboard paste <文本内容>
"""
    print(help_text)

if __name__ == "__main__":
    if len(sys.argv) < 2:
        print_help()
        sys.exit(1)

    cmd = sys.argv[1]

    if cmd == "health":
        health_check()
    elif cmd == "screenshot":
        if len(sys.argv) < 3:
            print("❌ 请指定截图保存路径")
            sys.exit(1)
        path = sys.argv[2]
        quality = int(sys.argv[3]) if len(sys.argv) > 3 else 80
        monitor = int(sys.argv[4]) if len(sys.argv) > 4 else 0
        screenshot(path, quality, monitor)
    elif cmd == "mouse":
        if len(sys.argv) < 3:
            print("❌ 请指定鼠标子命令：move/click/scroll")
            sys.exit(1)
        subcmd = sys.argv[2]
        if subcmd == "move":
            if len(sys.argv) < 5:
                print("❌ 请指定x和y坐标")
                sys.exit(1)
            x = sys.argv[3]
            y = sys.argv[4]
            relative = len(sys.argv) > 5 and sys.argv[5] == "relative"
            mouse_move(x, y, relative)
        elif subcmd == "click":
            button = sys.argv[3] if len(sys.argv) > 3 else "left"
            double = len(sys.argv) > 4 and sys.argv[4] == "double"
            mouse_click(button, double)
        elif subcmd == "scroll":
            if len(sys.argv) < 4:
                print("❌ 请指定滚动格数")
                sys.exit(1)
            amount = sys.argv[3]
            mouse_scroll(amount)
        else:
            print(f"❌ 未知鼠标子命令：{subcmd}")
    elif cmd == "keyboard":
        if len(sys.argv) < 3:
            print("❌ 请指定键盘子命令：press/type")
            sys.exit(1)
        subcmd = sys.argv[2]
        if subcmd == "press":
            if len(sys.argv) < 4:
                print("❌ 请指定按键名")
                sys.exit(1)
            key = sys.argv[3]
            modifiers = sys.argv[4:] if len(sys.argv) > 4 else []
            keyboard_press(key, modifiers)
        elif subcmd == "type":
            if len(sys.argv) < 4:
                print("❌ 请指定要输入的文本")
                sys.exit(1)
            text = " ".join(sys.argv[3:])
            keyboard_type(text)
        else:
            print(f"❌ 未知键盘子命令：{subcmd}")
    elif cmd == "clipboard":
        if len(sys.argv) < 3:
            print("❌ 请指定剪贴板子命令：get/set/paste")
            sys.exit(1)
        subcmd = sys.argv[2]
        if subcmd == "get":
            clipboard_get()
        elif subcmd == "set":
            if len(sys.argv) < 4:
                print("❌ 请指定要设置的文本")
                sys.exit(1)
            text = " ".join(sys.argv[3:])
            clipboard_set(text)
        elif subcmd == "paste":
            if len(sys.argv) < 4:
                print("❌ 请指定要粘贴的文本")
                sys.exit(1)
            text = " ".join(sys.argv[3:])
            clipboard_paste(text)
        else:
            print(f"❌ 未知剪贴板子命令：{subcmd}")
    elif cmd == "help" or cmd == "-h" or cmd == "--help":
        print_help()
    else:
        print(f"❌ 未知命令：{cmd}")
        print_help()
        sys.exit(1)
