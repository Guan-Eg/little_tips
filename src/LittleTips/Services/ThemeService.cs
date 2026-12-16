using LittleTips.Models;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Color = Windows.UI.Color;

namespace LittleTips.Services;

/// <summary>主题应用：根元素 RequestedTheme + 自绘标题栏按钮配色。</summary>
public sealed class ThemeService
{
    public void Apply(FrameworkElement root, ThemeMode mode)
    {
        root.RequestedTheme = mode switch
        {
            ThemeMode.Light => ElementTheme.Light,
            ThemeMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
    }

    /// <summary>系统标题栏按钮不会自动跟随主题，需手动设置颜色。</summary>
    public void UpdateTitleBar(AppWindow appWindow, bool isDark)
    {
        var bar = appWindow.TitleBar;

        bar.ButtonBackgroundColor = Color.FromArgb(0, 0, 0, 0);
        bar.ButtonInactiveBackgroundColor = Color.FromArgb(0, 0, 0, 0);

        bar.ButtonForegroundColor = isDark
            ? Color.FromArgb(255, 242, 242, 242)
            : Color.FromArgb(255, 27, 27, 27);
        bar.ButtonInactiveForegroundColor = isDark
            ? Color.FromArgb(255, 150, 150, 150)
            : Color.FromArgb(255, 120, 120, 120);
        bar.ButtonHoverForegroundColor = bar.ButtonForegroundColor;
        bar.ButtonPressedForegroundColor = bar.ButtonForegroundColor;

        bar.ButtonHoverBackgroundColor = isDark
            ? Color.FromArgb(26, 255, 255, 255)
            : Color.FromArgb(13, 0, 0, 0);
        bar.ButtonPressedBackgroundColor = isDark
            ? Color.FromArgb(40, 255, 255, 255)
            : Color.FromArgb(26, 0, 0, 0);
    }
}
