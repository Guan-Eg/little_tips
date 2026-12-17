using System.Drawing;
using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using Microsoft.UI.Xaml.Controls;

namespace LittleTips.Services;

/// <summary>托盘图标：常驻通知区域，提供「显示/隐藏」「设置」「退出」菜单与双击唤出。</summary>
public sealed class TrayService : IDisposable
{
    private readonly Logger _logger;
    private readonly TaskbarIcon _icon;
    private bool _minimizedTipShown;

    public TrayService(Logger logger, Action toggleWindow, Action openSettings, Action exit)
    {
        _logger = logger;

        // 默认 ContextMenuMode.PopupMenu 是原生弹出菜单，只认 Command，不触发 Click 事件
        var menu = new MenuFlyout();

        menu.Items.Add(new MenuFlyoutItem
        {
            Text = "显示/隐藏",
            Command = new RelayCommand(toggleWindow)
        });

        menu.Items.Add(new MenuFlyoutItem
        {
            Text = "设置",
            Command = new RelayCommand(openSettings)
        });

        menu.Items.Add(new MenuFlyoutSeparator());

        menu.Items.Add(new MenuFlyoutItem
        {
            Text = "退出",
            Command = new RelayCommand(exit)
        });

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");

        _icon = new TaskbarIcon
        {
            Icon = new Icon(iconPath),
            ToolTipText = "快捷提示",
            ContextFlyout = menu,
            DoubleClickCommand = new RelayCommand(toggleWindow)
        };

        _icon.ForceCreate(false);
        _logger.Info("Tray", "托盘图标已创建");
    }

    /// <summary>首次隐藏到托盘时提示一次（附带当前快捷键说明）。</summary>
    public void NotifyMinimizedToTray(string? hotkeyDisplay = null)
    {
        if (_minimizedTipShown) return;

        _minimizedTipShown = true;
        var via = string.IsNullOrWhiteSpace(hotkeyDisplay)
            ? "托盘图标"
            : $"托盘图标或 {hotkeyDisplay}";
        _icon.ShowNotification("快捷提示", $"程序仍在后台运行，可通过{via}唤出");
    }

    public void Dispose()
    {
        _icon.Dispose();
        _logger.Info("Tray", "托盘图标已释放");
    }
}
