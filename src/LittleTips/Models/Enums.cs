namespace LittleTips.Models;

/// <summary>主题模式：跟随系统 / 浅色 / 深色。</summary>
public enum ThemeMode
{
    System,
    Light,
    Dark
}

/// <summary>窗口材质：Mica / 亚克力 / 纯色层。</summary>
public enum BackdropKind
{
    Mica,
    Acrylic,
    Solid
}

/// <summary>分页模式：滚动翻页 / 按钮翻页。</summary>
public enum PagingMode
{
    Scroll,
    Button
}

/// <summary>列表字号：小 / 中 / 大。</summary>
public enum FontScale
{
    Small,
    Medium,
    Large
}
