using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Win11RemoteControl.Services;

public class ScreenCaptureService
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindowDC(IntPtr hWnd);

    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(IntPtr hdc, int nXDest, int nYDest, int nWidth, int nHeight,
        IntPtr hdcSrc, int nXSrc, int nYSrc, uint dwRop);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("user32.dll")]
    private static extern bool GetCursorInfo(out CURSORINFO pci);

    [DllImport("user32.dll")]
    private static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon,
        int cxWidth, int cyHeight, uint istepIfAniCur, IntPtr hbrFlickerFreeDraw, uint diFlags);

    private const uint SRCCOPY = 0x00CC0020;
    private const uint DI_NORMAL = 0x3;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct CURSORINFO
    {
        public int cbSize;
        public int flags;
        public IntPtr hCursor;
        public POINT ptScreenPos;
    }

    public (byte[] imageBytes, int width, int height) Capture(int monitorIndex, int quality)
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        if (monitorIndex < 0 || monitorIndex >= screens.Length)
            monitorIndex = 0;

        var screen = screens[monitorIndex];
        var bounds = screen.Bounds;

        using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            var desktopWnd = GetDesktopWindow();
            var desktopDC = GetWindowDC(desktopWnd);
            var bitmapDC = g.GetHdc();

            BitBlt(bitmapDC, 0, 0, bounds.Width, bounds.Height,
                desktopDC, bounds.X, bounds.Y, SRCCOPY);

            g.ReleaseHdc(bitmapDC);
            ReleaseDC(desktopWnd, desktopDC);

            // Draw cursor
            try
            {
                var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
                if (GetCursorInfo(out ci) && ci.flags == 1)
                {
                    var cx = ci.ptScreenPos.X - bounds.X;
                    var cy = ci.ptScreenPos.Y - bounds.Y;
                    DrawIconEx(bitmapDC, cx, cy, ci.hCursor, 0, 0, 0, IntPtr.Zero, DI_NORMAL);
                }
            }
            catch { }
        }

        var clampedQuality = Math.Clamp(quality, 1, 100);
        using var ms = new MemoryStream();
        var jpegCodec = GetJpegCodec();
        if (jpegCodec != null)
        {
            var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, (long)clampedQuality);
            bitmap.Save(ms, jpegCodec, encoderParams);
        }
        else
        {
            bitmap.Save(ms, ImageFormat.Jpeg);
        }

        return (ms.ToArray(), bounds.Width, bounds.Height);
    }

    private static ImageCodecInfo? GetJpegCodec()
    {
        return ImageCodecInfo.GetImageEncoders()
            .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
    }

    public IEnumerable<string> GetMonitorNames()
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
            yield return $"Monitor {i}: {screens[i].DeviceName} ({screens[i].Bounds.Width}x{screens[i].Bounds.Height})";
    }
}
