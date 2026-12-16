using LittleTips.Interop;
using LittleTips.Models;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace LittleTips.Services;

/// <summary>窗口位置尺寸持久化、置顶与显示区域校验。</summary>
public sealed class AppWindowService
{
    private const int DefaultMargin = 24;

    private readonly AppWindow _appWindow;
    private readonly WindowId _windowId;
    private readonly IntPtr _hwnd;

    public AppWindowService(AppWindow appWindow, WindowId windowId, IntPtr hwnd)
    {
        _appWindow = appWindow;
        _windowId = windowId;
        _hwnd = hwnd;
    }

    public void ConfigurePresenter(WindowSettings settings)
    {
        if (_appWindow.Presenter is not OverlappedPresenter presenter) return;

        presenter.IsResizable = true;
        presenter.SetBorderAndTitleBar(true, false);
        presenter.IsAlwaysOnTop = settings.AlwaysOnTop;
    }

    /// <summary>缩放时把窗口尺寸夹到最小尺寸以上；已满足时返回 false。</summary>
    public bool EnsureMinimumSize(WindowSettings settings)
    {
        var size = _appWindow.Size;
        var minWidth = NativeMethods.DipToPixels(_hwnd, settings.MinWidth);
        var minHeight = NativeMethods.DipToPixels(_hwnd, settings.MinHeight);

        if (size.Width >= minWidth && size.Height >= minHeight) return false;

        _appWindow.Resize(new SizeInt32(Math.Max(size.Width, minWidth), Math.Max(size.Height, minHeight)));
        return true;
    }

    /// <summary>恢复上次位置尺寸；越界（落在所有显示器之外）时回退到主屏右侧居中。</summary>
    public void ApplyPlacement(WindowSettings settings)
    {
        if (!IsRectVisible(settings.X, settings.Y, settings.Width, settings.Height))
        {
            (settings.X, settings.Y) = GetDefaultPosition(settings.Width, settings.Height);
        }

        _appWindow.MoveAndResize(new RectInt32(settings.X, settings.Y, settings.Width, settings.Height));

        if (settings.IsMaximized && _appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Maximize();
        }
    }

    public void CapturePlacement(WindowSettings settings)
    {
        var position = _appWindow.Position;
        var size = _appWindow.Size;

        settings.X = position.X;
        settings.Y = position.Y;
        settings.Width = size.Width;
        settings.Height = size.Height;
        settings.IsMaximized = _appWindow.Presenter is OverlappedPresenter
        {
            State: OverlappedPresenterState.Maximized
        };
    }

    public void SetAlwaysOnTop(bool value)
    {
        if (_appWindow.Presenter is OverlappedPresenter presenter) presenter.IsAlwaysOnTop = value;
        if (value) NativeMethods.ReassertTopmost(_hwnd);
    }

    /// <summary>只取窗口所在显示器与主显示器，不枚举 DisplayArea.FindAll()（该接口在部分环境下无法投影为可枚举集合）。</summary>
    private bool IsRectVisible(int x, int y, int width, int height)
    {
        if (x == int.MinValue || y == int.MinValue) return false;

        var areas = new[]
        {
            DisplayArea.GetFromWindowId(_windowId, DisplayAreaFallback.Nearest),
            DisplayArea.Primary
        };

        foreach (var area in areas)
        {
            if (area is null) continue;

            var work = area.WorkArea;
            var visibleWidth = Math.Min(x + width, work.X + work.Width) - Math.Max(x, work.X);
            var visibleHeight = Math.Min(y + height, work.Y + work.Height) - Math.Max(y, work.Y);
            if (visibleWidth >= 80 && visibleHeight >= 48) return true;
        }

        return false;
    }

    private static (int X, int Y) GetDefaultPosition(int width, int height)
    {
        var work = DisplayArea.Primary.WorkArea;
        var x = Math.Max(work.X, work.X + work.Width - width - DefaultMargin);
        var y = work.Y + Math.Max(0, (work.Height - height) / 2);
        return (x, y);
    }
}
