using LittleTips.Models;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Color = Windows.UI.Color;

namespace LittleTips.Services;

/// <summary>主题应用：根元素 RequestedTheme + 自绘标题栏按钮配色 + 自定义文字颜色。</summary>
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

    /// <summary>
    /// 应用自定义文字颜色（#RRGGBB）；传 null 恢复主题默认文字色。
    /// 直接改写主题资源字典中的文字画刷颜色，所有引用 AppTextPrimaryBrush / AppTextSecondaryBrush 的元素立即生效。
    /// </summary>
    public void ApplyTextColor(string? hex)
    {
        if (Application.Current?.Resources is not ResourceDictionary resources) return;

        var useCustom = TryParseHex(hex, out var primary);
        var visited = new HashSet<ResourceDictionary>();
        ApplyWalk(resources, visited, useCustom, primary);
    }

    private static void ApplyWalk(
        ResourceDictionary dictionary,
        HashSet<ResourceDictionary> visited,
        bool useCustom,
        Color primary)
    {
        if (!visited.Add(dictionary)) return;

        if (dictionary.ThemeDictionaries is not null)
        {
            foreach (var pair in dictionary.ThemeDictionaries)
            {
                if (pair.Value is not ResourceDictionary themeDictionary) continue;
                var dark = string.Equals(pair.Key?.ToString(), "Dark", StringComparison.OrdinalIgnoreCase);
                var background = dark ? Color.FromArgb(255, 32, 32, 32) : Color.FromArgb(255, 243, 243, 243);

                if (themeDictionary.TryGetValue("AppTextPrimaryBrush", out var p) && p is SolidColorBrush primaryBrush)
                {
                    primaryBrush.Color = useCustom
                        ? primary
                        : dark ? Color.FromArgb(255, 242, 242, 242) : Color.FromArgb(255, 27, 27, 27);
                }

                if (themeDictionary.TryGetValue("AppTextSecondaryBrush", out var s) && s is SolidColorBrush secondaryBrush)
                {
                    // 次文字由「带透明度」改为与主题底色实色混合：在透明/Mica 背景上不再发虚
                    secondaryBrush.Color = useCustom
                        ? Mix(primary, background, 0.30)
                        : dark ? Color.FromArgb(255, 168, 168, 168) : Color.FromArgb(255, 107, 107, 107);
                }
            }
        }

        foreach (var merged in dictionary.MergedDictionaries)
        {
            if (merged is not null) ApplyWalk(merged, visited, useCustom, primary);
        }
    }

    private static Color Mix(Color foreground, Color background, double backgroundWeight)
    {
        var w = Math.Clamp(backgroundWeight, 0, 1);
        return Color.FromArgb(255,
            (byte)Math.Round(foreground.R * (1 - w) + background.R * w),
            (byte)Math.Round(foreground.G * (1 - w) + background.G * w),
            (byte)Math.Round(foreground.B * (1 - w) + background.B * w));
    }

    private static bool TryParseHex(string? hex, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(hex)) return false;

        var text = hex.Trim();
        if (text.Length != 7 || text[0] != '#') return false;

        if (!byte.TryParse(text.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) ||
            !byte.TryParse(text.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) ||
            !byte.TryParse(text.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            return false;
        }

        color = Color.FromArgb(255, r, g, b);
        return true;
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
