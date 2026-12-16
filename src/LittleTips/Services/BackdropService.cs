using LittleTips.Models;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace LittleTips.Services;

/// <summary>窗口材质切换：Mica / 亚克力 / 纯色层，含支持性判定与回退。</summary>
public sealed class BackdropService
{
    public bool IsMicaSupported => MicaController.IsSupported();

    public bool IsAcrylicSupported => DesktopAcrylicController.IsSupported();

    /// <summary>应用材质；返回回退说明（未回退时为 null）。</summary>
    public string? Apply(Window window, BackdropKind kind, bool hasBackgroundImage)
    {
        // 背景图与材质互斥：有背景图时必须回到纯色层
        if (hasBackgroundImage)
        {
            window.SystemBackdrop = null;
            return null;
        }

        switch (kind)
        {
            case BackdropKind.Mica when IsMicaSupported:
                window.SystemBackdrop = new MicaBackdrop();
                return null;

            case BackdropKind.Acrylic when IsAcrylicSupported:
                window.SystemBackdrop = new DesktopAcrylicBackdrop();
                return null;

            case BackdropKind.Solid:
                window.SystemBackdrop = null;
                return null;

            default:
                window.SystemBackdrop = null;
                return "当前系统不支持该材质，已回退纯色";
        }
    }
}
