using System.Runtime.InteropServices;

namespace LittleTips.Interop;

internal static class NativeMethods
{
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

    /// <summary>把整个客户区交给 DWM 玻璃：窗口未绘制内容的区域即为透明，可透出底层窗口。</summary>
    public static void EnableTransparentClientArea(IntPtr hwnd)
    {
        var margins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);
    }

    /// <summary>再次声明置顶，用于被其他置顶窗口抢占后兜底。</summary>
    public static void ReassertTopmost(IntPtr hwnd) =>
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    /// <summary>把 DIP 换算为当前窗口的物理像素。</summary>
    public static int DipToPixels(IntPtr hwnd, int dip)
    {
        var dpi = GetDpiForWindow(hwnd);
        return dpi == 0 ? dip : (int)Math.Round(dip * dpi / 96.0);
    }
}
