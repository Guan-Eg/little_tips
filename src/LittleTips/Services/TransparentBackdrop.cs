using System.Runtime.InteropServices;
using LittleTips.Interop;
using Microsoft.UI.Xaml;
using Windows.UI;
using Windows.UI.Composition;
using ICompositionSupportsSystemBackdrop = Microsoft.UI.Composition.ICompositionSupportsSystemBackdrop;
using WinRT;

namespace LittleTips.Services;

/// <summary>
/// 透明窗口状态：
/// 1) 全透明 CompositionColorBrush 移除 DesktopWindowXamlSource 的默认底色；
/// 2) DWM 玻璃帧 + WM_ERASEBKGND 清除 Win32 窗口层底色，让底层窗口真正透出。
/// 生命周期由 BackdropService 管理，不占用 Window.SystemBackdrop 属性，避免与 Mica/亚克力控制器互相覆盖。
/// </summary>
internal sealed class TransparentBackdrop : IDisposable
{
    private const int SubclassId = 1;

    // WinUI 3 的 SystemBackdrop 桥接使用旧版 Windows.UI.Composition 画刷类型；
    // Compositor 需要线程上有 Windows.System.DispatcherQueue，缺失时按 WinUIEx 的方式补建一个。
    private static readonly Lazy<Compositor> SharedCompositor = new(CreateCompositor, LazyThreadSafetyMode.ExecutionAndPublication);
    private static IntPtr _dispatcherQueueController;

    private readonly ICompositionSupportsSystemBackdrop _target;
    private readonly IntPtr _hwnd;
    private readonly NativeMethods.SubclassProc _subclassProc;
    private CompositionColorBrush? _brush;
    private IntPtr _eraseBrush;
    private bool _attached;
    private bool _subclassed;
    private bool _disposed;

    public TransparentBackdrop(Window window, IntPtr hwnd)
    {
        _target = window.As<ICompositionSupportsSystemBackdrop>();
        _hwnd = hwnd;
        _subclassProc = OnWindowMessage;
    }

    public void Attach()
    {
        if (_attached || _disposed) return;

        _brush = SharedCompositor.Value.CreateColorBrush(Color.FromArgb(0, 0, 0, 0));
        _target.SystemBackdrop = _brush;

        NativeMethods.ConfigureTransparentGlass(_hwnd);
        _subclassed = NativeMethods.SetWindowSubclass(_hwnd, _subclassProc, (UIntPtr)SubclassId, IntPtr.Zero);
        _attached = true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_attached)
        {
            if (_subclassed)
            {
                NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, (UIntPtr)SubclassId);
                _subclassed = false;
            }

            _target.SystemBackdrop = null;
            NativeMethods.DisableTransparentGlass(_hwnd);
            _attached = false;
        }

        if (_eraseBrush != IntPtr.Zero)
        {
            NativeMethods.DeleteGdiObject(_eraseBrush);
            _eraseBrush = IntPtr.Zero;
        }

        _brush?.Dispose();
        _brush = null;
    }

    private IntPtr OnWindowMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, IntPtr refData)
    {
        switch (msg)
        {
            case NativeMethods.WM_ERASEBKGND:
                if (NativeMethods.EraseClientToBlack(hwnd, wParam, ref _eraseBrush)) return (IntPtr)1;
                break;

            case NativeMethods.WM_DWMCOMPOSITIONCHANGED:
                NativeMethods.ConfigureTransparentGlass(hwnd);
                return IntPtr.Zero;
        }

        return NativeMethods.DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    private static Compositor CreateCompositor()
    {
        EnsureDispatcherQueueController();
        return new Compositor();
    }

    private static void EnsureDispatcherQueueController()
    {
        if (Windows.System.DispatcherQueue.GetForCurrentThread() is not null || _dispatcherQueueController != IntPtr.Zero) return;

        var options = new DispatcherQueueOptions
        {
            Size = Marshal.SizeOf<DispatcherQueueOptions>(),
            ThreadType = 2,     // DQTYPE_THREAD_CURRENT
            ApartmentType = 2   // DQTAT_COM_STA
        };

        if (CreateDispatcherQueueController(options, out var controller) == 0)
        {
            _dispatcherQueueController = controller;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions
    {
        public int Size;
        public int ThreadType;
        public int ApartmentType;
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(DispatcherQueueOptions options, out IntPtr dispatcherQueueController);
}
