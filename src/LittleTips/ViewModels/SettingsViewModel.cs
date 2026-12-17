using CommunityToolkit.Mvvm.ComponentModel;
using LittleTips.Models;
using LittleTips.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Color = Windows.UI.Color;

namespace LittleTips.ViewModels;

/// <summary>设置面板：外观与行为设置，即时生效并防抖落盘。</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly PathService _paths;
    private readonly ISettingsService _settings;
    private readonly BackdropService _backdrop;
    private readonly Logger _logger;
    private readonly IAutoStartService _autoStart;

    // 上一次已通知界面的值：只有真正变化才重发通知，避免双向绑定回推造成死循环
    private ThemeMode _notifiedTheme;
    private BackdropKind _notifiedBackdrop;
    private PagingMode _notifiedPagingMode;
    private int _notifiedPageSize;
    private double _notifiedContentOpacity;
    private bool _notifiedAlwaysOnTop;
    private bool _notifiedCloseToTray;
    private string? _notifiedBackgroundPath;
    private FontScale _notifiedFontScale;
    private string? _notifiedTextColor;
    private bool _notifiedAutoStart;
    private bool _notifiedHotkeyEnabled;
    private string _notifiedHotkeyDisplay = string.Empty;

    public SettingsViewModel(
        PathService paths,
        ISettingsService settings,
        BackdropService backdrop,
        Logger logger,
        IAutoStartService autoStart)
    {
        _paths = paths;
        _settings = settings;
        _backdrop = backdrop;
        _logger = logger;
        _autoStart = autoStart;

        CaptureSnapshot();
        SyncColorFromSetting();
        _settings.Changed += (_, _) => RaiseAllChanged();
    }

    public IReadOnlyList<OptionItem<ThemeMode>> ThemeOptions { get; } = new[]
    {
        new OptionItem<ThemeMode>(ThemeMode.System, "跟随系统"),
        new OptionItem<ThemeMode>(ThemeMode.Light, "浅色"),
        new OptionItem<ThemeMode>(ThemeMode.Dark, "深色")
    };

    public IReadOnlyList<OptionItem<BackdropKind>> BackdropOptions { get; } = new[]
    {
        new OptionItem<BackdropKind>(BackdropKind.Mica, "Mica"),
        new OptionItem<BackdropKind>(BackdropKind.Acrylic, "亚克力"),
        new OptionItem<BackdropKind>(BackdropKind.Solid, "纯色")
    };

    public IReadOnlyList<OptionItem<PagingMode>> PagingModeOptions { get; } = new[]
    {
        new OptionItem<PagingMode>(PagingMode.Scroll, "滚动翻页"),
        new OptionItem<PagingMode>(PagingMode.Button, "按钮翻页")
    };

    public IReadOnlyList<OptionItem<int>> PageSizeOptions { get; } = new[]
    {
        new OptionItem<int>(10, "10 条"),
        new OptionItem<int>(20, "20 条"),
        new OptionItem<int>(50, "50 条"),
        new OptionItem<int>(100, "100 条")
    };

    public IReadOnlyList<OptionItem<FontScale>> FontScaleOptions { get; } = new[]
    {
        new OptionItem<FontScale>(FontScale.Small, "小"),
        new OptionItem<FontScale>(FontScale.Medium, "中"),
        new OptionItem<FontScale>(FontScale.Large, "大")
    };

    public OptionItem<ThemeMode> SelectedTheme
    {
        get => Find(ThemeOptions, _settings.Current.Appearance.ThemeMode);
        set
        {
            if (value is null || value.Value == _settings.Current.Appearance.ThemeMode) return;

            _settings.Current.Appearance.ThemeMode = value.Value;
            _settings.RequestSave();
        }
    }

    public OptionItem<BackdropKind> SelectedBackdrop
    {
        get => Find(BackdropOptions, _settings.Current.Appearance.Backdrop);
        set
        {
            if (value is null || value.Value == _settings.Current.Appearance.Backdrop) return;

            _settings.Current.Appearance.Backdrop = value.Value;
            _settings.RequestSave();
        }
    }

    public OptionItem<PagingMode> SelectedPagingMode
    {
        get => Find(PagingModeOptions, _settings.Current.Behavior.PagingMode);
        set
        {
            if (value is null || value.Value == _settings.Current.Behavior.PagingMode) return;

            _settings.Current.Behavior.PagingMode = value.Value;
            _settings.RequestSave();
        }
    }

    public OptionItem<int> SelectedPageSize
    {
        get => Find(PageSizeOptions, _settings.Current.Behavior.PageSize);
        set
        {
            if (value is null || value.Value == _settings.Current.Behavior.PageSize) return;

            _settings.Current.Behavior.PageSize = value.Value;
            _settings.RequestSave();
        }
    }

    public OptionItem<FontScale> SelectedFontScale
    {
        get => Find(FontScaleOptions, _settings.Current.Appearance.FontScale);
        set
        {
            if (value is null || value.Value == _settings.Current.Appearance.FontScale) return;

            _settings.Current.Appearance.FontScale = value.Value;
            _settings.RequestSave();
        }
    }

    public double ContentOpacity
    {
        get => _settings.Current.Appearance.ContentOpacity;
        set
        {
            var normalized = Math.Round(Math.Clamp(value, 0.3, 1.0), 2);
            if (Math.Abs(normalized - _settings.Current.Appearance.ContentOpacity) < 0.001) return;

            _settings.Current.Appearance.ContentOpacity = normalized;
            _settings.RequestSave();
        }
    }

    public string ContentOpacityPercent => $"{Math.Round(ContentOpacity * 100):0}%";

    public bool ShowLowOpacityHint => ContentOpacity < 0.699;

    public string LowOpacityHint => "不透明度低于 70% 时底层窗口内容会明显透出，可能影响阅读";

    /// <summary>是否使用自定义文字颜色（关闭时跟随主题）。</summary>
    public bool UseCustomTextColor
    {
        get => _settings.Current.Appearance.TextColor is not null;
        set
        {
            var current = _settings.Current.Appearance.TextColor;
            if (value == (current is not null)) return;

            _settings.Current.Appearance.TextColor = value ? DefaultCustomTextColorHex() : null;
            ColorInputError = null;
            _settings.RequestSave();
        }
    }

    private static readonly (string Name, string Hex)[] LightPresets =
    {
        ("墨黑", "#1B1B1B"), ("石墨", "#3B3F46"), ("深蓝", "#1F4E8C"), ("靛紫", "#5B3A9E"),
        ("青绿", "#0E6E6E"), ("赭石", "#7A4B1E"), ("酒红", "#9B2C3A"), ("森绿", "#146B3A")
    };

    private static readonly (string Name, string Hex)[] DarkPresets =
    {
        ("云白", "#F2F2F2"), ("浅灰", "#C9CDD4"), ("天蓝", "#6CB4FF"), ("薰紫", "#B9A2FF"),
        ("薄荷", "#5FD6C6"), ("暖杏", "#FFC27A"), ("珊瑚", "#FF8F9C"), ("嫩绿", "#8BD450")
    };

    private Color CurrentTextColor =>
        ParseHex(_settings.Current.Appearance.TextColor)
        ?? ParseHex(DefaultCustomTextColorHex())!.Value;

    private bool IsDarkTheme =>
        _settings.Current.Appearance.ThemeMode == ThemeMode.Dark ||
        (_settings.Current.Appearance.ThemeMode == ThemeMode.System &&
         Application.Current?.RequestedTheme == ApplicationTheme.Dark);

    private Color ThemeBackgroundColor => IsDarkTheme
        ? Color.FromArgb(255, 32, 32, 32)
        : Color.FromArgb(255, 243, 243, 243);

    public string TextColorHex => _settings.Current.Appearance.TextColor ?? DefaultCustomTextColorHex();

    public SolidColorBrush PickerBrush => new(CurrentTextColor);

    public SolidColorBrush PreviewPrimaryBrush => new(CurrentTextColor);

    public SolidColorBrush PreviewSecondaryBrush => new(Mix(CurrentTextColor, ThemeBackgroundColor, 0.30));

    public double ColorContrastRatio => Math.Round(Contrast(CurrentTextColor, ThemeBackgroundColor), 1);

    public bool IsLowContrast => ColorContrastRatio < 4.5;

    public string ColorContrastText =>
        IsLowContrast
            ? $"对比度 {ColorContrastRatio:0.0}:1 · 偏淡"
            : $"对比度 {ColorContrastRatio:0.0}:1 · 清晰";

    public SolidColorBrush ColorContrastBrush => new(IsLowContrast
        ? (IsDarkTheme ? Color.FromArgb(255, 255, 194, 122) : Color.FromArgb(255, 180, 83, 9))
        : (IsDarkTheme ? Color.FromArgb(255, 168, 168, 168) : Color.FromArgb(255, 107, 107, 107)));

    /// <summary>预设色板：随当前主题切换，并标出当前已选颜色。</summary>
    public IReadOnlyList<ColorSwatch> PaletteSwatches
    {
        get
        {
            var currentHex = _settings.Current.Appearance.TextColor ?? string.Empty;
            var presets = IsDarkTheme ? DarkPresets : LightPresets;
            var list = new List<ColorSwatch>(presets.Length);

            foreach (var (name, hex) in presets)
            {
                var color = ParseHex(hex)!.Value;
                var ratio = Contrast(color, ThemeBackgroundColor);
                list.Add(new ColorSwatch
                {
                    Name = name,
                    Hex = hex,
                    Display = $"{name} {hex}，对比度 {ratio:0.0}:1",
                    Brush = new SolidColorBrush(color),
                    OnBrush = new SolidColorBrush(RelativeLuminance(color) > 0.45
                        ? Color.FromArgb(255, 27, 27, 27)
                        : Color.FromArgb(255, 250, 250, 250)),
                    SelectedMarkVisibility = string.Equals(currentHex, hex, StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible
                        : Visibility.Collapsed
                });
            }

            return list;
        }
    }

    private string _hexInput = string.Empty;

    public string HexInput
    {
        get => _hexInput;
        set => SetProperty(ref _hexInput, value);
    }

    private string? _colorInputError;

    public string? ColorInputError
    {
        get => _colorInputError;
        set
        {
            if (SetProperty(ref _colorInputError, value)) OnPropertyChanged(nameof(HasColorInputError));
        }
    }

    public bool HasColorInputError => !string.IsNullOrEmpty(ColorInputError);

    private double _hue;
    private double _saturation;
    private double _lightness = 50;
    private bool _syncingSliders;
    private bool _updatingColorFromSliders;

    public double Hue
    {
        get => _hue;
        set
        {
            if (SetProperty(ref _hue, value) && !_syncingSliders) ApplySlidersToColor();
        }
    }

    public double Saturation
    {
        get => _saturation;
        set
        {
            if (SetProperty(ref _saturation, value) && !_syncingSliders) ApplySlidersToColor();
        }
    }

    public double Lightness
    {
        get => _lightness;
        set
        {
            if (SetProperty(ref _lightness, value) && !_syncingSliders) ApplySlidersToColor();
        }
    }

    public void SetCustomTextColorHex(string? hex)
    {
        var normalized = NormalizeHex(hex);
        if (normalized is null)
        {
            ColorInputError = "请输入 #RRGGBB 格式的颜色，例如 #1F4E8C";
            return;
        }

        ColorInputError = null;
        if (string.Equals(_settings.Current.Appearance.TextColor, normalized, StringComparison.OrdinalIgnoreCase)) return;

        _settings.Current.Appearance.TextColor = normalized;
        _settings.RequestSave();
    }

    public void ApplyHexInput(string? text) => SetCustomTextColorHex(text);

    private void ApplySlidersToColor()
    {
        var hex = HslToHex(_hue, _saturation, _lightness);
        _updatingColorFromSliders = true;
        try
        {
            if (!string.Equals(_settings.Current.Appearance.TextColor, hex, StringComparison.OrdinalIgnoreCase))
            {
                _settings.Current.Appearance.TextColor = hex;
                _settings.RequestSave();
            }
        }
        finally
        {
            _updatingColorFromSliders = false;
        }
    }

    private void SyncColorFromSetting()
    {
        var color = CurrentTextColor;
        HexInput = ToHex(color);
        if (_updatingColorFromSliders) return;

        ColorInputError = null;
        var (h, s, l) = RgbToHsl(color);
        _syncingSliders = true;
        Hue = h;
        Saturation = s;
        Lightness = l;
        _syncingSliders = false;
    }

    private void NotifyColorBindings()
    {
        OnPropertyChanged(nameof(UseCustomTextColor));
        OnPropertyChanged(nameof(TextColorHex));
        OnPropertyChanged(nameof(PickerBrush));
        OnPropertyChanged(nameof(PreviewPrimaryBrush));
        OnPropertyChanged(nameof(PreviewSecondaryBrush));
        OnPropertyChanged(nameof(PaletteSwatches));
        OnPropertyChanged(nameof(ColorContrastRatio));
        OnPropertyChanged(nameof(IsLowContrast));
        OnPropertyChanged(nameof(ColorContrastText));
        OnPropertyChanged(nameof(ColorContrastBrush));
    }

    public bool AlwaysOnTop
    {
        get => _settings.Current.Window.AlwaysOnTop;
        set
        {
            if (_settings.Current.Window.AlwaysOnTop == value) return;

            _settings.Current.Window.AlwaysOnTop = value;
            _settings.RequestSave();
        }
    }

    public bool CloseToTray
    {
        get => _settings.Current.Behavior.CloseToTray;
        set
        {
            if (_settings.Current.Behavior.CloseToTray == value) return;

            _settings.Current.Behavior.CloseToTray = value;
            _settings.RequestSave();
        }
    }

    /// <summary>开机自启开关：直接写/删注册表，失败时在面板显示原因。</summary>
    public bool AutoStart
    {
        get => _settings.Current.Behavior.AutoStart;
        set
        {
            if (_settings.Current.Behavior.AutoStart == value) return;

            var ok = value ? _autoStart.Enable(out var error) : _autoStart.Disable(out error);
            if (!ok)
            {
                SystemMessage = error;
                OnPropertyChanged(nameof(AutoStart));
                return;
            }

            SystemMessage = null;
            _settings.Current.Behavior.AutoStart = value;
            _settings.RequestSave();
        }
    }

    public bool HotkeyEnabled
    {
        get => _settings.Current.Hotkey.Enabled;
        set
        {
            if (_settings.Current.Hotkey.Enabled == value) return;

            _settings.Current.Hotkey.Enabled = value;
            _settings.RequestSave();
        }
    }

    public string HotkeyDisplay => HotkeyService.Describe(_settings.Current.Hotkey.Modifiers, _settings.Current.Hotkey.Key);

    private string? _hotkeyError;
    private string? _systemMessage;
    private string? _dataMessage;

    /// <summary>快捷键注册失败提示（由主窗口在应用快捷键后写入）。</summary>
    public string? HotkeyError
    {
        get => _hotkeyError;
        set
        {
            if (SetProperty(ref _hotkeyError, value)) OnPropertyChanged(nameof(HasHotkeyError));
        }
    }

    /// <summary>系统项（自启等）错误提示。</summary>
    public string? SystemMessage
    {
        get => _systemMessage;
        set
        {
            if (SetProperty(ref _systemMessage, value)) OnPropertyChanged(nameof(HasSystemMessage));
        }
    }

    /// <summary>数据分组（导入 / 模板目录）提示。</summary>
    public string? DataMessage
    {
        get => _dataMessage;
        set
        {
            if (SetProperty(ref _dataMessage, value)) OnPropertyChanged(nameof(HasDataMessage));
        }
    }

    public bool HasHotkeyError => !string.IsNullOrEmpty(HotkeyError);

    public bool HasSystemMessage => !string.IsNullOrEmpty(SystemMessage);

    public bool HasDataMessage => !string.IsNullOrEmpty(DataMessage);

    public void SetHotkey(IReadOnlyList<string> modifiers, string key)
    {
        var config = _settings.Current.Hotkey;
        config.Modifiers = modifiers
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();
        config.Key = key.Trim().ToLowerInvariant();
        _settings.RequestSave();
    }

    public bool IsBackdropEditable => _backdrop.IsMicaSupported || _backdrop.IsAcrylicSupported;

    public bool IsBackdropUnsupported => !IsBackdropEditable;

    public bool HasBackgroundImage => !string.IsNullOrEmpty(_settings.Current.Appearance.BackgroundImagePath);

    /// <summary>不透明度 100% 且无背景图时材质才真正生效。</summary>
    public bool IsBackdropSelectable => IsBackdropEditable && ContentOpacity >= 0.999 && !HasBackgroundImage;

    public string BackdropHint
    {
        get
        {
            if (!IsBackdropEditable) return "当前系统不支持该材质，已回退纯色";
            if (HasBackgroundImage) return "已设置背景图，窗口使用背景图 + 纯色材质";
            if (ContentOpacity < 0.999) return "整体不透明度小于 100% 时自动使用透明背景";
            return string.Empty;
        }
    }

    public bool HasBackdropHint => BackdropHint.Length > 0;

    public string BackgroundImageName =>
        HasBackgroundImage
            ? Path.GetFileName(_settings.Current.Appearance.BackgroundImagePath!)
            : "未设置背景图";

    public string DataDirectory => _paths.Root;

    /// <summary>内置导入模板目录（位于程序目录 Assets\templates）。</summary>
    public string TemplatesDirectory => Path.Combine(AppContext.BaseDirectory, "Assets", "templates");

    public string Version =>
        $"版本 {typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.0.0"}";

    [ObservableProperty]
    private string? _errorMessage;

    public bool HasErrorMessage => !string.IsNullOrEmpty(ErrorMessage);

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasErrorMessage));

    /// <summary>设置面板的导入入口被点击（excel / json）。</summary>
    public event EventHandler<string>? ImportRequested;

    /// <summary>请求恢复内置场景。</summary>
    public event EventHandler? RestoreBuiltInRequested;

    public void RequestImport(string kind) => ImportRequested?.Invoke(this, kind);

    public void RequestRestoreBuiltIn() => RestoreBuiltInRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>把用户选择的背景图复制到数据目录，设置中只记录副本路径。</summary>
    public void SetBackgroundImage(string sourcePath)
    {
        try
        {
            Directory.CreateDirectory(_paths.BackgroundsDirectory);

            var extension = Path.GetExtension(sourcePath);
            var target = Path.Combine(
                _paths.BackgroundsDirectory,
                $"bg-{DateTime.Now:yyyyMMdd-HHmmss}{extension}");

            File.Copy(sourcePath, target, overwrite: true);

            var previous = _settings.Current.Appearance.BackgroundImagePath;
            _settings.Current.Appearance.BackgroundImagePath = target;
            DeleteCopy(previous, target);

            ErrorMessage = null;
            _settings.RequestSave();
            _logger.Info("Appearance", $"已设置背景图 {Path.GetFileName(target)}");
        }
        catch (Exception ex)
        {
            _logger.Error("Appearance", "复制背景图失败", ex);
            ErrorMessage = "背景图复制失败，请检查文件权限";
        }
    }

    public void ClearBackgroundImage()
    {
        var previous = _settings.Current.Appearance.BackgroundImagePath;
        _settings.Current.Appearance.BackgroundImagePath = null;
        DeleteCopy(previous, null);

        ErrorMessage = null;
        _settings.RequestSave();
        _logger.Info("Appearance", "已清除背景图");
    }

    private void DeleteCopy(string? path, string? keepPath)
    {
        if (string.IsNullOrEmpty(path) || string.Equals(path, keepPath, StringComparison.OrdinalIgnoreCase)) return;
        if (!path.StartsWith(_paths.BackgroundsDirectory, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException ex)
        {
            _logger.Warn("Appearance", $"删除旧背景图副本失败：{ex.Message}");
        }
    }

    private string DefaultCustomTextColorHex()
    {
        var appearance = _settings.Current.Appearance;
        var dark = appearance.ThemeMode == ThemeMode.Dark ||
                   (appearance.ThemeMode == ThemeMode.System &&
                    Application.Current?.RequestedTheme == ApplicationTheme.Dark);
        return dark ? "#F2F2F2" : "#1B1B1B";
    }

    internal static string? NormalizeHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var text = hex.Trim();
        if (text[0] != '#') text = "#" + text;
        if (text.Length != 7) return null;
        if (text.Skip(1).Any(c => !Uri.IsHexDigit(c))) return null;
        return text.ToUpperInvariant();
    }

    internal static Color? ParseHex(string? hex)
    {
        var text = NormalizeHex(hex);
        if (text is null) return null;

        if (!byte.TryParse(text.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) ||
            !byte.TryParse(text.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) ||
            !byte.TryParse(text.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            return null;
        }

        return Color.FromArgb(255, r, g, b);
    }

    internal static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    internal static Color Mix(Color foreground, Color background, double backgroundWeight)
    {
        var w = Math.Clamp(backgroundWeight, 0, 1);
        return Color.FromArgb(255,
            (byte)Math.Round(foreground.R * (1 - w) + background.R * w),
            (byte)Math.Round(foreground.G * (1 - w) + background.G * w),
            (byte)Math.Round(foreground.B * (1 - w) + background.B * w));
    }

    internal static double RelativeLuminance(Color color)
    {
        static double Channel(byte value)
        {
            var s = value / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }

    internal static double Contrast(Color a, Color b)
    {
        var l1 = RelativeLuminance(a);
        var l2 = RelativeLuminance(b);
        return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
    }

    private static (double H, double S, double L) RgbToHsl(Color color)
    {
        var r = color.R / 255.0;
        var g = color.G / 255.0;
        var b = color.B / 255.0;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2.0;
        double h;
        double s;

        if (Math.Abs(max - min) < 1e-9)
        {
            h = 0;
            s = 0;
        }
        else
        {
            var d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
            if (Math.Abs(max - r) < 1e-9) h = (g - b) / d + (g < b ? 6 : 0);
            else if (Math.Abs(max - g) < 1e-9) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h *= 60;
        }

        return (Math.Round(h), Math.Round(s * 100), Math.Round(l * 100));
    }

    private static string HslToHex(double h, double s, double l)
    {
        var hue = ((h % 360) + 360) % 360 / 360.0;
        var sat = Math.Clamp(s / 100.0, 0, 1);
        var lum = Math.Clamp(l / 100.0, 0, 1);

        double r, g, b;
        if (sat < 1e-9)
        {
            r = g = b = lum;
        }
        else
        {
            var q = lum < 0.5 ? lum * (1 + sat) : lum + sat - lum * sat;
            var p = 2 * lum - q;
            r = HueToRgb(p, q, hue + 1.0 / 3);
            g = HueToRgb(p, q, hue);
            b = HueToRgb(p, q, hue - 1.0 / 3);
        }

        return ToHex(Color.FromArgb(255,
            (byte)Math.Round(r * 255),
            (byte)Math.Round(g * 255),
            (byte)Math.Round(b * 255)));
    }

    private static double HueToRgb(double p, double q, double t)
    {
        if (t < 0) t += 1;
        if (t > 1) t -= 1;
        if (t < 1.0 / 6) return p + (q - p) * 6 * t;
        if (t < 1.0 / 2) return q;
        if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6;
        return p;
    }

    private static OptionItem<T> Find<T>(IReadOnlyList<OptionItem<T>> options, T value) =>
        options.FirstOrDefault(o => EqualityComparer<T>.Default.Equals(o.Value, value)) ?? options[0];

    private void CaptureSnapshot()
    {
        var settings = _settings.Current;

        _notifiedTheme = settings.Appearance.ThemeMode;
        _notifiedBackdrop = settings.Appearance.Backdrop;
        _notifiedPagingMode = settings.Behavior.PagingMode;
        _notifiedPageSize = settings.Behavior.PageSize;
        _notifiedContentOpacity = settings.Appearance.ContentOpacity;
        _notifiedAlwaysOnTop = settings.Window.AlwaysOnTop;
        _notifiedCloseToTray = settings.Behavior.CloseToTray;
        _notifiedBackgroundPath = settings.Appearance.BackgroundImagePath;
        _notifiedFontScale = settings.Appearance.FontScale;
        _notifiedTextColor = settings.Appearance.TextColor;
        _notifiedAutoStart = settings.Behavior.AutoStart;
        _notifiedHotkeyEnabled = settings.Hotkey.Enabled;
        _notifiedHotkeyDisplay = HotkeyService.Describe(settings.Hotkey.Modifiers, settings.Hotkey.Key);
    }

    /// <summary>只对真正变化的设置项重发通知。</summary>
    private void RaiseAllChanged()
    {
        var settings = _settings.Current;

        if (settings.Appearance.ThemeMode != _notifiedTheme)
        {
            _notifiedTheme = settings.Appearance.ThemeMode;
            OnPropertyChanged(nameof(SelectedTheme));
            NotifyColorBindings();
        }

        if (settings.Appearance.Backdrop != _notifiedBackdrop)
        {
            _notifiedBackdrop = settings.Appearance.Backdrop;
            OnPropertyChanged(nameof(SelectedBackdrop));
        }

        if (settings.Behavior.PagingMode != _notifiedPagingMode)
        {
            _notifiedPagingMode = settings.Behavior.PagingMode;
            OnPropertyChanged(nameof(SelectedPagingMode));
        }

        if (settings.Behavior.PageSize != _notifiedPageSize)
        {
            _notifiedPageSize = settings.Behavior.PageSize;
            OnPropertyChanged(nameof(SelectedPageSize));
        }

        if (Math.Abs(settings.Appearance.ContentOpacity - _notifiedContentOpacity) >= 0.001)
        {
            _notifiedContentOpacity = settings.Appearance.ContentOpacity;
            OnPropertyChanged(nameof(ContentOpacity));
            OnPropertyChanged(nameof(ContentOpacityPercent));
            OnPropertyChanged(nameof(ShowLowOpacityHint));
            OnPropertyChanged(nameof(IsBackdropSelectable));
            OnPropertyChanged(nameof(BackdropHint));
            OnPropertyChanged(nameof(HasBackdropHint));
        }

        if (settings.Window.AlwaysOnTop != _notifiedAlwaysOnTop)
        {
            _notifiedAlwaysOnTop = settings.Window.AlwaysOnTop;
            OnPropertyChanged(nameof(AlwaysOnTop));
        }

        if (settings.Behavior.CloseToTray != _notifiedCloseToTray)
        {
            _notifiedCloseToTray = settings.Behavior.CloseToTray;
            OnPropertyChanged(nameof(CloseToTray));
        }

        if (!string.Equals(settings.Appearance.BackgroundImagePath, _notifiedBackgroundPath, StringComparison.Ordinal))
        {
            _notifiedBackgroundPath = settings.Appearance.BackgroundImagePath;
            OnPropertyChanged(nameof(HasBackgroundImage));
            OnPropertyChanged(nameof(BackgroundImageName));
            OnPropertyChanged(nameof(IsBackdropSelectable));
            OnPropertyChanged(nameof(BackdropHint));
            OnPropertyChanged(nameof(HasBackdropHint));
        }

        if (settings.Appearance.FontScale != _notifiedFontScale)
        {
            _notifiedFontScale = settings.Appearance.FontScale;
            OnPropertyChanged(nameof(SelectedFontScale));
        }

        if (!string.Equals(settings.Appearance.TextColor, _notifiedTextColor, StringComparison.OrdinalIgnoreCase))
        {
            _notifiedTextColor = settings.Appearance.TextColor;
            SyncColorFromSetting();
            NotifyColorBindings();
        }

        if (settings.Behavior.AutoStart != _notifiedAutoStart)
        {
            _notifiedAutoStart = settings.Behavior.AutoStart;
            OnPropertyChanged(nameof(AutoStart));
        }

        if (settings.Hotkey.Enabled != _notifiedHotkeyEnabled)
        {
            _notifiedHotkeyEnabled = settings.Hotkey.Enabled;
            OnPropertyChanged(nameof(HotkeyEnabled));
        }

        var display = HotkeyService.Describe(settings.Hotkey.Modifiers, settings.Hotkey.Key);
        if (!string.Equals(display, _notifiedHotkeyDisplay, StringComparison.Ordinal))
        {
            _notifiedHotkeyDisplay = display;
            OnPropertyChanged(nameof(HotkeyDisplay));
        }
    }
}
