using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Windows.UI;
using Windows.UI.Composition;
using ICompositionSupportsSystemBackdrop = Microsoft.UI.Composition.ICompositionSupportsSystemBackdrop;
using WinRT;

namespace LittleTips.Services;

/// <summary>
/// 透明窗口状态：用全透明 CompositionColorBrush 移除 DesktopWindowXamlSource 的默认底色，
/// 让内容层（含纯色底与文字）按不透明度淡出后真正透出底层窗口。
/// 生命周期由 BackdropService 管理，不占用 Window.SystemBackdrop 属性，避免与 Mica/亚克力控制器互相覆盖。
/// </summary>
internal sealed class TransparentBackdrop : IDisposable
{
    // WinUI 3 的 SystemBackdrop 桥接使用旧版 Windows.UI.Composition 画刷类型；
    // Compositor 需要线程上有 Windows.System.DispatcherQueue，缺失时按 WinUIEx 的方式补建一个。
    private static readonly Lazy<Compositor> SharedCompositor = new(CreateCompositor, LazyThreadSafetyMode.ExecutionAndPublication);
    private static IntPtr _dispatcherQueueController;

    private readonly ICompositionSupportsSystemBackdrop _target;
    private CompositionColorBrush? _brush;
    private bool _attached;
    private bool _disposed;

    public TransparentBackdrop(Window window)
    {
        _target = window.As<ICompositionSupportsSystemBackdrop>();
    }

    public void Attach()
    {
        if (_attached || _disposed) return;

        _brush = SharedCompositor.Value.CreateColorBrush(Color.FromArgb(0, 0, 0, 0));
        _target.SystemBackdrop = _brush;
        _attached = true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_attached)
        {
            _target.SystemBackdrop = null;
            _attached = false;
        }

        _brush?.Dispose();
        _brush = null;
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
