#!/usr/bin/env python3
import requests
import base64
import json
import sys
import os


def scale_coordinate(value, source_size, target_size):
    """将缩放图上的坐标还原到原图坐标系。"""
    return round(float(value) * float(target_size) / float(source_size))


def restore_coordinates(x, y, model_width, model_height, original_width, original_height):
    """根据模型处理后的图像尺寸，计算缩放率并还原为原图坐标。"""
    scale_x = float(original_width) / float(model_width)
    scale_y = float(original_height) / float(model_height)
    restored_x = round(float(x) * scale_x)
    restored_y = round(float(y) * scale_y)
    return {
        "x": restored_x,
        "y": restored_y,
        "scale_x": scale_x,
        "scale_y": scale_y,
    }

# 从TOOLS.md读取配置
def get_config():
    config = {
        "base_url": "http://127.0.0.1:8989",
        "token": "6E37A288DC844762"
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

def mouse_move(x, y, relative=False, source_width=None, source_height=None, target_width=None, target_height=None):
    """移动鼠标；可将缩放后图像中的坐标还原到原始截图坐标系。"""
    try:
        original_x = x
        original_y = y
        target_x = int(x)
        target_y = int(y)

        if not relative and all(v is not None for v in [source_width, source_height, target_width, target_height]):
            restored = restore_coordinates(x, y, source_width, source_height, target_width, target_height)
            target_x = restored["x"]
            target_y = restored["y"]
            print(
                "ℹ️ 坐标还原："
                f"模型图 {source_width}x{source_height} -> 原图 {target_width}x{target_height}，"
                f"缩放率 x={restored['scale_x']:.4f}, y={restored['scale_y']:.4f}，"
                f"({original_x}, {original_y}) -> ({target_x}, {target_y})"
            )

        resp = requests.post(
            f"{CONFIG['base_url']}/api/mouse/move",
            headers=HEADERS,
            json={"x": target_x, "y": target_y, "relative": relative},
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

def screen_locate(description, monitor=0):
    """根据自然语言描述定位屏幕元素，返回实际像素坐标。
    底层调用 MAI-UI 视觉模型，返回桌面绝对坐标。"""
    try:
        resp = requests.post(
            f"{CONFIG['base_url']}/api/screen/locate",
            headers=HEADERS,
            json={"description": description, "monitor": int(monitor)},
            timeout=200
        )
        data = resp.json()
        if data["code"] == 200:
            d = data["data"]
            print(f"✅ 定位成功：桌面绝对坐标 X={d['x']}, Y={d['y']}  屏幕分辨率：{d['screenWidth']}x{d['screenHeight']}")
            print(json.dumps(d))
        else:
            print(f"❌ 定位失败：{data['msg']}")
    except Exception as e:
        print(f"❌ 定位出错：{str(e)}")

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

3. 屏幕元素定位（必须用此命令获取目标坐标，禁止根据截图目测估算）
   screen locate <描述文本> [显示器索引]
   返回的 X、Y 已是桌面绝对坐标，可直接用于 mouse move，不要再次缩放。
   示例：
   screen locate "蓝色的确认按钮"
   screen locate "屏幕右下角的关闭按钮" 0

4. 鼠标操作
   mouse move <x> <y> [relative]
   mouse move <x> <y> scaled <模型图宽> <模型图高> <原图宽> <原图高>
   mouse click [按钮(left/right/middle)] [double]
   mouse scroll <滚动格数>
   示例：
   mouse move 960 540
   mouse move 480 270 scaled 1280 720 2560 1440
   mouse click right
   mouse scroll -3

5. 键盘操作
   keyboard press <按键名> [修饰键1,修饰键2...]
   keyboard type <文本内容>
   示例：
   keyboard press r win
   keyboard press c ctrl
   keyboard type "你好世界"

6. 剪贴板操作
   clipboard get
   clipboard set <文本内容>
   clipboard paste <文本内容>

6. 坐标换算
   仅用于其他来源的截图坐标，不能对 screen locate 的结果再次换算；副屏还需加桌面偏移。
   coord restore <x> <y> <模型图宽> <模型图高> <原图宽> <原图高>
   示例：coord restore 334 706 1280 720 2560 1440
"""
    print(help_text)

if __name__ == "__main__":
    if len(sys.argv) < 2:
        print_help()
        sys.exit(1)

    cmd = sys.argv[1]

    if cmd == "health":
        health_check()
    elif cmd == "screen":
        if len(sys.argv) < 3:
            print("❌ 请指定screen子命令：locate")
            sys.exit(1)
        subcmd = sys.argv[2]
        if subcmd == "locate":
            if len(sys.argv) < 4:
                print("❌ 请指定目标描述文本")
                sys.exit(1)
            description = sys.argv[3]
            monitor = int(sys.argv[4]) if len(sys.argv) > 4 else 0
            screen_locate(description, monitor)
        else:
            print(f"❌ 未知screen子命令：{subcmd}")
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
            extra_args = sys.argv[5:]
            relative = False
            source_width = None
            source_height = None
            target_width = None
            target_height = None

            if extra_args:
                if extra_args[0] == "relative":
                    relative = True
                elif extra_args[0] == "scaled":
                    if len(extra_args) != 5:
                        print("❌ scaled 模式需要提供：<模型图宽> <模型图高> <原图宽> <原图高>")
                        sys.exit(1)
                    source_width = int(extra_args[1])
                    source_height = int(extra_args[2])
                    target_width = int(extra_args[3])
                    target_height = int(extra_args[4])
                else:
                    print("❌ 未知参数，支持：relative 或 scaled <模型图宽> <模型图高> <原图宽> <原图高>")
                    sys.exit(1)

            mouse_move(x, y, relative, source_width, source_height, target_width, target_height)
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
    elif cmd == "coord":
        if len(sys.argv) < 3:
            print("❌ 请指定坐标子命令：restore")
            sys.exit(1)
        subcmd = sys.argv[2]
        if subcmd == "restore":
            if len(sys.argv) != 9:
                print("❌ 用法：coord restore <x> <y> <模型图宽> <模型图高> <原图宽> <原图高>")
                sys.exit(1)
            restored = restore_coordinates(
                sys.argv[3], sys.argv[4], sys.argv[5], sys.argv[6], sys.argv[7], sys.argv[8]
            )
            print(
                json.dumps(
                    {
                        "input": {
                            "x": int(sys.argv[3]),
                            "y": int(sys.argv[4]),
                            "model_width": int(sys.argv[5]),
                            "model_height": int(sys.argv[6]),
                            "original_width": int(sys.argv[7]),
                            "original_height": int(sys.argv[8]),
                        },
                        "scale_x": restored["scale_x"],
                        "scale_y": restored["scale_y"],
                        "restored_x": restored["x"],
                        "restored_y": restored["y"],
                    },
                    ensure_ascii=False,
                )
            )
        else:
            print(f"❌ 未知坐标子命令：{subcmd}")
    elif cmd == "help" or cmd == "-h" or cmd == "--help":
        print_help()
    else:
        print(f"❌ 未知命令：{cmd}")
        print_help()
        sys.exit(1)
