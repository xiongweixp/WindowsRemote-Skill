using System.Runtime.InteropServices;
using System.Text;

namespace Win11RemoteControl.Helpers;

/// <summary>
/// 通过 Win32 API 直接操作剪贴板，彻底绕过 OLE/COM 包装层。
/// CLIPBRD_E_CANT_OPEN 原因：OpenClipboard 在其他进程短暂持有剪贴板时返回 false，
/// 解决方案：加重试循环，等待其他进程释放。
/// </summary>
public static class ClipboardHelper
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    public static void SetText(string text)
    {
        const int maxRetries = 10;
        Exception? last = null;

        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                if (TrySet(text)) return;
                last = new Exception($"OpenClipboard 失败，Win32错误: {Marshal.GetLastWin32Error()}");
            }
            catch (Exception ex)
            {
                last = ex;
            }
            Thread.Sleep(100);
        }

        throw last ?? new Exception("设置剪贴板失败");
    }

    private static bool TrySet(string text)
    {
        if (!OpenClipboard(IntPtr.Zero))
            return false;

        try
        {
            EmptyClipboard();

            // CF_UNICODETEXT 需要 UTF-16 LE + null 终止符
            var bytes = Encoding.Unicode.GetBytes(text + '\0');
            var hMem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes.Length);
            if (hMem == IntPtr.Zero)
                throw new OutOfMemoryException("GlobalAlloc 失败");

            var ptr = GlobalLock(hMem);
            if (ptr == IntPtr.Zero)
            {
                GlobalFree(hMem);
                throw new Exception("GlobalLock 失败");
            }

            Marshal.Copy(bytes, 0, ptr, bytes.Length);
            GlobalUnlock(hMem);

            if (SetClipboardData(CF_UNICODETEXT, hMem) == IntPtr.Zero)
            {
                GlobalFree(hMem);
                throw new Exception($"SetClipboardData 失败，Win32错误: {Marshal.GetLastWin32Error()}");
            }

            return true;
        }
        finally
        {
            CloseClipboard();
        }
    }
}
