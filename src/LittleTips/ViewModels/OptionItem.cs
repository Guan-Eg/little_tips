namespace LittleTips.ViewModels;

/// <summary>下拉选项：值 + 展示文本。</summary>
public sealed record OptionItem<T>(T Value, string Display);
