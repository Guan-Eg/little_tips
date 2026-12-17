using System.Runtime.InteropServices;

namespace LittleTips.Interop;

internal static class NativeMethods
{
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOACTIVATE = 0x0010;

    public const uint WM_ERASEBKGND = 0x0014;
    public const uint WM_DWMCOMPOSITIONCHANGED = 0x031E;
    public const uint WM_HOTKEY = 0x0312;

    private const uint DWM_BB_ENABLE = 0x00000001;
    private const uint DWM_BB_BLURREGION = 0x00000002;

    public delegate IntPtr SubclassProc(
        IntPtr hWnd,
        uint uMsg,
        IntPtr wParam,
        IntPtr lParam,
        UIntPtr uIdSubclass,
        IntPtr dwRefData);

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

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DwmBlurBehind
    {
        public uint Flags;
        public int Enable;
        public IntPtr BlurRegion;
        public int TransitionOnMaximized;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref Margins margins);

    [DllImport("dwmapi.dll")]
    private static extern int DwmEnableBlurBehindWindow(IntPtr hWnd, ref DwmBlurBehind blurBehind);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateSolidBrush(uint crColor);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern int FillRect(IntPtr hDC, ref NativeRect lprc, IntPtr hbr);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out NativeRect lpRect);

    [DllImport("comctl32.dll", SetLastError = true)]
    public static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    public static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    public static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    /// <summary>
    /// 让 Win32 窗口层真正透明（透出底层窗口）：扩展玻璃帧并启用空区域 blur-behind。
    /// 参数与 WinUIEx TransparentTintBackdrop 一致，配合 WM_ERASEBKGND 清除默认底色。
    /// </summary>
    public static void ConfigureTransparentGlass(IntPtr hwnd)
    {
        var margins = new Margins();
        DwmExtendFrameIntoClientArea(hwnd, ref margins);

        var region = CreateRectRgn(-2, -2, -1, -1);
        var blur = new DwmBlurBehind
        {
            Flags = DWM_BB_ENABLE | DWM_BB_BLURREGION,
            Enable = 1,
            BlurRegion = region
        };
        DwmEnableBlurBehindWindow(hwnd, ref blur);

        if (region != IntPtr.Zero) DeleteObject(region);
    }

    /// <summary>撤掉透明玻璃配置，恢复窗口默认状态，便于重新应用 Mica / 亚克力材质。</summary>
    public static void DisableTransparentGlass(IntPtr hwnd)
    {
        var margins = new Margins();
        DwmExtendFrameIntoClientArea(hwnd, ref margins);

        var blur = new DwmBlurBehind { Flags = DWM_BB_ENABLE, Enable = 0 };
        DwmEnableBlurBehindWindow(hwnd, ref blur);
    }

    /// <summary>响应 WM_ERASEBKGND：用黑色填充客户区（DWM 玻璃下令其透明），避免白底/黑底闪烁。</summary>
    public static bool EraseClientToBlack(IntPtr hwnd, IntPtr hdc, ref IntPtr brush)
    {
        if (brush == IntPtr.Zero) brush = CreateSolidBrush(0);
        if (brush == IntPtr.Zero || hdc == IntPtr.Zero) return false;
        if (!GetClientRect(hwnd, out var rect)) return false;

        FillRect(hdc, ref rect, brush);
        return true;
    }

    public static void DeleteGdiObject(IntPtr handle)
    {
        if (handle != IntPtr.Zero) DeleteObject(handle);
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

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
