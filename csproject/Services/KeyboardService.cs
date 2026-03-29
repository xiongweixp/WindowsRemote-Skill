using WindowsInput;
using WindowsInput.Native;

namespace Win11RemoteControl.Services;

public class KeyboardService
{
    private readonly InputSimulator _simulator = new();

    private static readonly Dictionary<string, VirtualKeyCode> KeyMap = BuildKeyMap();

    public bool PressKey(string key, IEnumerable<string> modifiers)
    {
        if (!KeyMap.TryGetValue(key, out var keyCode)) return false;

        var modCodes = modifiers
            .Select(m => KeyMap.TryGetValue(m, out var mc) ? mc : (VirtualKeyCode?)null)
            .Where(c => c.HasValue)
            .Select(c => c!.Value)
            .ToArray();

        if (modCodes.Length > 0)
            _simulator.Keyboard.ModifiedKeyStroke(modCodes, keyCode);
        else
            _simulator.Keyboard.KeyPress(keyCode);

        return true;
    }

    public void TypeText(string text)
    {
        // Use clipboard paste for reliable Unicode input
        // Caller (HttpService) handles clipboard+paste on UI thread
        _simulator.Keyboard.TextEntry(text);
    }

    private static Dictionary<string, VirtualKeyCode> BuildKeyMap()
    {
        var map = new Dictionary<string, VirtualKeyCode>(StringComparer.OrdinalIgnoreCase);

        // Letters a-z
        for (char c = 'a'; c <= 'z'; c++)
            map[c.ToString()] = (VirtualKeyCode)(0x41 + (c - 'a'));

        // Number row 0-9
        for (char c = '0'; c <= '9'; c++)
            map[c.ToString()] = (VirtualKeyCode)(0x30 + (c - '0'));

        // Function keys F1-F12
        map["f1"] = VirtualKeyCode.F1;   map["f2"] = VirtualKeyCode.F2;
        map["f3"] = VirtualKeyCode.F3;   map["f4"] = VirtualKeyCode.F4;
        map["f5"] = VirtualKeyCode.F5;   map["f6"] = VirtualKeyCode.F6;
        map["f7"] = VirtualKeyCode.F7;   map["f8"] = VirtualKeyCode.F8;
        map["f9"] = VirtualKeyCode.F9;   map["f10"] = VirtualKeyCode.F10;
        map["f11"] = VirtualKeyCode.F11; map["f12"] = VirtualKeyCode.F12;
        map["f13"] = VirtualKeyCode.F13; map["f14"] = VirtualKeyCode.F14;
        map["f15"] = VirtualKeyCode.F15; map["f16"] = VirtualKeyCode.F16;
        map["f17"] = VirtualKeyCode.F17; map["f18"] = VirtualKeyCode.F18;
        map["f19"] = VirtualKeyCode.F19; map["f20"] = VirtualKeyCode.F20;
        map["f21"] = VirtualKeyCode.F21; map["f22"] = VirtualKeyCode.F22;
        map["f23"] = VirtualKeyCode.F23; map["f24"] = VirtualKeyCode.F24;

        // Navigation
        map["enter"] = VirtualKeyCode.RETURN;
        map["return"] = VirtualKeyCode.RETURN;
        map["space"] = VirtualKeyCode.SPACE;
        map[" "] = VirtualKeyCode.SPACE;
        map["tab"] = VirtualKeyCode.TAB;
        map["escape"] = VirtualKeyCode.ESCAPE;
        map["esc"] = VirtualKeyCode.ESCAPE;
        map["backspace"] = VirtualKeyCode.BACK;
        map["delete"] = VirtualKeyCode.DELETE;
        map["del"] = VirtualKeyCode.DELETE;
        map["insert"] = VirtualKeyCode.INSERT;
        map["ins"] = VirtualKeyCode.INSERT;
        map["home"] = VirtualKeyCode.HOME;
        map["end"] = VirtualKeyCode.END;
        map["pageup"] = VirtualKeyCode.PRIOR;
        map["pgup"] = VirtualKeyCode.PRIOR;
        map["pagedown"] = VirtualKeyCode.NEXT;
        map["pgdn"] = VirtualKeyCode.NEXT;
        map["left"] = VirtualKeyCode.LEFT;
        map["right"] = VirtualKeyCode.RIGHT;
        map["up"] = VirtualKeyCode.UP;
        map["down"] = VirtualKeyCode.DOWN;

        // Modifier keys
        map["ctrl"] = VirtualKeyCode.CONTROL;
        map["control"] = VirtualKeyCode.CONTROL;
        map["lctrl"] = VirtualKeyCode.LCONTROL;
        map["rctrl"] = VirtualKeyCode.RCONTROL;
        map["alt"] = VirtualKeyCode.MENU;
        map["lalt"] = VirtualKeyCode.LMENU;
        map["ralt"] = VirtualKeyCode.RMENU;
        map["shift"] = VirtualKeyCode.SHIFT;
        map["lshift"] = VirtualKeyCode.LSHIFT;
        map["rshift"] = VirtualKeyCode.RSHIFT;
        map["win"] = VirtualKeyCode.LWIN;
        map["lwin"] = VirtualKeyCode.LWIN;
        map["rwin"] = VirtualKeyCode.RWIN;

        // System keys
        map["printscreen"] = VirtualKeyCode.SNAPSHOT;
        map["print"] = VirtualKeyCode.SNAPSHOT;
        map["scrolllock"] = VirtualKeyCode.SCROLL;
        map["pause"] = VirtualKeyCode.PAUSE;
        map["capslock"] = VirtualKeyCode.CAPITAL;
        map["caps"] = VirtualKeyCode.CAPITAL;
        map["numlock"] = VirtualKeyCode.NUMLOCK;
        map["apps"] = VirtualKeyCode.APPS;
        map["menu"] = VirtualKeyCode.APPS;

        // Numpad
        map["numpad0"] = VirtualKeyCode.NUMPAD0; map["num0"] = VirtualKeyCode.NUMPAD0;
        map["numpad1"] = VirtualKeyCode.NUMPAD1; map["num1"] = VirtualKeyCode.NUMPAD1;
        map["numpad2"] = VirtualKeyCode.NUMPAD2; map["num2"] = VirtualKeyCode.NUMPAD2;
        map["numpad3"] = VirtualKeyCode.NUMPAD3; map["num3"] = VirtualKeyCode.NUMPAD3;
        map["numpad4"] = VirtualKeyCode.NUMPAD4; map["num4"] = VirtualKeyCode.NUMPAD4;
        map["numpad5"] = VirtualKeyCode.NUMPAD5; map["num5"] = VirtualKeyCode.NUMPAD5;
        map["numpad6"] = VirtualKeyCode.NUMPAD6; map["num6"] = VirtualKeyCode.NUMPAD6;
        map["numpad7"] = VirtualKeyCode.NUMPAD7; map["num7"] = VirtualKeyCode.NUMPAD7;
        map["numpad8"] = VirtualKeyCode.NUMPAD8; map["num8"] = VirtualKeyCode.NUMPAD8;
        map["numpad9"] = VirtualKeyCode.NUMPAD9; map["num9"] = VirtualKeyCode.NUMPAD9;
        map["multiply"] = VirtualKeyCode.MULTIPLY;
        map["add"] = VirtualKeyCode.ADD;
        map["subtract"] = VirtualKeyCode.SUBTRACT;
        map["decimal"] = VirtualKeyCode.DECIMAL;
        map["divide"] = VirtualKeyCode.DIVIDE;

        // OEM symbols (US layout)
        map[";"] = VirtualKeyCode.OEM_1;
        map["semicolon"] = VirtualKeyCode.OEM_1;
        map["="] = VirtualKeyCode.OEM_PLUS;
        map[","] = VirtualKeyCode.OEM_COMMA;
        map["-"] = VirtualKeyCode.OEM_MINUS;
        map["."] = VirtualKeyCode.OEM_PERIOD;
        map["/"] = VirtualKeyCode.OEM_2;
        map["`"] = VirtualKeyCode.OEM_3;
        map["["] = VirtualKeyCode.OEM_4;
        map["\\"] = VirtualKeyCode.OEM_5;
        map["]"] = VirtualKeyCode.OEM_6;
        map["'"] = VirtualKeyCode.OEM_7;

        return map;
    }
}
