using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace LittleTips.ViewModels;

/// <summary>预设文字色块：名称、Hex、色样与对比度说明。</summary>
public sealed class ColorSwatch
{
    public string Name { get; init; } = string.Empty;

    public string Hex { get; init; } = string.Empty;

    public string Display { get; init; } = string.Empty;

    public SolidColorBrush Brush { get; init; } = new(Color.FromArgb(255, 0, 0, 0));

    public SolidColorBrush OnBrush { get; init; } = new(Color.FromArgb(255, 255, 255, 255));

    public Visibility SelectedMarkVisibility { get; init; } = Visibility.Collapsed;
}
