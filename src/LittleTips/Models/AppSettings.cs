namespace LittleTips.Models;

/// <summary>settings.json 聚合根。</summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public AppearanceSettings Appearance { get; set; } = new();

    public WindowSettings Window { get; set; } = new();

    public BehaviorSettings Behavior { get; set; } = new();

    public HotkeySettings Hotkey { get; set; } = new();

    public StateSettings State { get; set; } = new();

    /// <summary>补齐缺失字段并把越界值夹取到合法区间。</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;

        Appearance ??= new AppearanceSettings();
        Window ??= new WindowSettings();
        Behavior ??= new BehaviorSettings();
        Hotkey ??= new HotkeySettings();
        State ??= new StateSettings();

        Appearance.Normalize();
        Window.Normalize();
        Behavior.Normalize();
        Hotkey.Normalize();
    }
}

public sealed class AppearanceSettings
{
    public ThemeMode ThemeMode { get; set; } = ThemeMode.System;

    public BackdropKind Backdrop { get; set; } = BackdropKind.Mica;

    public string? BackgroundImagePath { get; set; }

    /// <summary>整体不透明度 0.3 ~ 1.0。</summary>
    public double ContentOpacity { get; set; } = 1.0;

    /// <summary>有背景图时叠加的半透明遮罩强度（固定 0.55，保证文字可读，不再作为设置项）。</summary>
    public const double DefaultMaskOpacity = 0.55;

    /// <summary>背景遮罩强度 0 ~ 0.9，保留字段兼容旧配置。</summary>
    public double MaskOpacity { get; set; } = DefaultMaskOpacity;

    /// <summary>列表字号：小 / 中 / 大。</summary>
    public FontScale FontScale { get; set; } = FontScale.Medium;

    /// <summary>自定义文字颜色（#RRGGBB）；null 表示跟随当前主题。</summary>
    public string? TextColor { get; set; }

    public void Normalize()
    {
        if (double.IsNaN(ContentOpacity) || ContentOpacity < 0.3) ContentOpacity = 0.3;
        if (ContentOpacity > 1.0) ContentOpacity = 1.0;

        if (double.IsNaN(MaskOpacity) || MaskOpacity < 0) MaskOpacity = 0;
        if (MaskOpacity > 0.9) MaskOpacity = 0.9;

        if (string.IsNullOrWhiteSpace(BackgroundImagePath)) BackgroundImagePath = null;

        if (!Enum.IsDefined(typeof(FontScale), FontScale)) FontScale = FontScale.Medium;

        if (string.IsNullOrWhiteSpace(TextColor)) TextColor = null;
        else
        {
            var hex = TextColor.Trim().ToUpperInvariant();
            if (hex.Length == 7 && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit)) TextColor = hex;
            else TextColor = null;
        }
    }
}

public sealed class WindowSettings
{
    public int X { get; set; } = int.MinValue;

    public int Y { get; set; } = int.MinValue;

    public int Width { get; set; } = 720;

    public int Height { get; set; } = 520;

    public bool IsMaximized { get; set; }

    public bool AlwaysOnTop { get; set; } = true;

    public int MinWidth { get; set; } = 320;

    public int MinHeight { get; set; } = 240;

    public void Normalize()
    {
        if (MinWidth < 320) MinWidth = 320;
        if (MinHeight < 240) MinHeight = 240;
        if (Width < MinWidth) Width = MinWidth;
        if (Height < MinHeight) Height = MinHeight;
        if (Width > 10000) Width = 10000;
        if (Height > 10000) Height = 10000;
    }
}

public sealed class BehaviorSettings
{
    public bool CloseToTray { get; set; } = true;

    public bool AutoStart { get; set; }

    public PagingMode PagingMode { get; set; } = PagingMode.Scroll;

    public int PageSize { get; set; } = 20;

    public void Normalize()
    {
        if (PageSize is not (10 or 20 or 50 or 100)) PageSize = 20;
    }
}

public sealed class HotkeySettings
{
    public bool Enabled { get; set; } = true;

    public List<string> Modifiers { get; set; } = new() { "control", "alt" };

    public string Key { get; set; } = "space";

    public void Normalize()
    {
        Modifiers ??= new List<string>();
        Modifiers = Modifiers
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        if (string.IsNullOrWhiteSpace(Key)) Key = "space";
        else Key = Key.Trim().ToLowerInvariant();
    }
}

public sealed class StateSettings
{
    public string? LastScenarioId { get; set; }

    public int LastPageIndex { get; set; }

    public void Normalize()
    {
        if (LastPageIndex < 0) LastPageIndex = 0;
        if (string.IsNullOrWhiteSpace(LastScenarioId)) LastScenarioId = null;
    }
}
