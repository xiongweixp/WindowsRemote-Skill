namespace Win11RemoteControl.Models;

public class MouseMoveRequest
{
    public int X { get; set; }
    public int Y { get; set; }
    public bool Relative { get; set; } = false;
}

public class MouseClickRequest
{
    /// <summary>left, right, middle, x1, x2</summary>
    public string Button { get; set; } = "left";
    public bool Double { get; set; } = false;
}

public class MouseScrollRequest
{
    /// <summary>positive = scroll up, negative = scroll down</summary>
    public int Amount { get; set; } = 3;
}

public class KeyPressRequest
{
    public string Key { get; set; } = string.Empty;
    public List<string> Modifiers { get; set; } = new();
}

public class KeyTypeRequest
{
    public string Text { get; set; } = string.Empty;
}

public class ClipboardSetRequest
{
    public string Text { get; set; } = string.Empty;
}

public class ScreenshotData
{
    public string Image { get; set; } = string.Empty;
    public string Format { get; set; } = "jpg";
    public int Width { get; set; }
    public int Height { get; set; }
}

public class HealthData
{
    public string Status { get; set; } = "running";
    public string Uptime { get; set; } = string.Empty;
    public long TotalRequests { get; set; }
}

public class LocateElementRequest
{
    /// <summary>屏幕目标描述，例如"蓝色的确认按钮"</summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>显示器索引，默认 0（主显示器）</summary>
    public int Monitor { get; set; } = 0;
}

public class LocateElementData
{
    /// <summary>实际像素坐标 X</summary>
    public int X { get; set; }
    /// <summary>实际像素坐标 Y</summary>
    public int Y { get; set; }
    /// <summary>UI-TARS 归一化坐标 X（0~1000）</summary>
    public int NormalizedX { get; set; }
    /// <summary>UI-TARS 归一化坐标 Y（0~1000）</summary>
    public int NormalizedY { get; set; }
    public int ScreenWidth { get; set; }
    public int ScreenHeight { get; set; }
}
