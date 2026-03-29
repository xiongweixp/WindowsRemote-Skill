using System.Runtime.InteropServices;

namespace Win11RemoteControl.Services;

public class MouseService
{
    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int X, int Y);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    // mouse_event 比 SendInput 简单，无 64 位结构体对齐问题
    [DllImport("user32.dll")]
    private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, IntPtr dwExtraInfo);

    private const uint MOUSEEVENTF_LEFTDOWN   = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP     = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN  = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP    = 0x0010;
    private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
    private const uint MOUSEEVENTF_MIDDLEUP   = 0x0040;
    private const uint MOUSEEVENTF_XDOWN      = 0x0080;
    private const uint MOUSEEVENTF_XUP        = 0x0100;
    private const uint MOUSEEVENTF_WHEEL      = 0x0800;
    private const uint XBUTTON1 = 0x0001;
    private const uint XBUTTON2 = 0x0002;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    public void MoveTo(int x, int y)
    {
        SetCursorPos(x, y);
    }

    public void MoveRelative(int dx, int dy)
    {
        GetCursorPos(out var pt);
        SetCursorPos(pt.X + dx, pt.Y + dy);
    }

    public void Click(string button, bool doubleClick)
    {
        var (downFlag, upFlag, data) = button.ToLowerInvariant() switch
        {
            "right"  => (MOUSEEVENTF_RIGHTDOWN,  MOUSEEVENTF_RIGHTUP,  0u),
            "middle" => (MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP, 0u),
            "x1"     => (MOUSEEVENTF_XDOWN,      MOUSEEVENTF_XUP,      XBUTTON1),
            "x2"     => (MOUSEEVENTF_XDOWN,      MOUSEEVENTF_XUP,      XBUTTON2),
            _        => (MOUSEEVENTF_LEFTDOWN,   MOUSEEVENTF_LEFTUP,   0u),
        };

        mouse_event(downFlag, 0, 0, data, IntPtr.Zero);
        mouse_event(upFlag,   0, 0, data, IntPtr.Zero);

        if (doubleClick)
        {
            Thread.Sleep(50);
            mouse_event(downFlag, 0, 0, data, IntPtr.Zero);
            mouse_event(upFlag,   0, 0, data, IntPtr.Zero);
        }
    }

    public void Scroll(int amount)
    {
        // WHEEL_DELTA = 120 per notch；正数向上，负数向下
        mouse_event(MOUSEEVENTF_WHEEL, 0, 0, (uint)(amount * 120), IntPtr.Zero);
    }

    public (int X, int Y) GetPosition()
    {
        GetCursorPos(out var pt);
        return (pt.X, pt.Y);
    }
}
