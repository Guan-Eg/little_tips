using CommunityToolkit.Mvvm.ComponentModel;
using LittleTips.Models;
using LittleTips.Services;
using Microsoft.UI.Xaml;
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

    /// <summary>是否使用自定义文字颜色（关闭时跟随主题）。</summary>
    public bool UseCustomTextColor
    {
        get => _settings.Current.Appearance.TextColor is not null;
        set
        {
            var current = _settings.Current.Appearance.TextColor;
            if (value == (current is not null)) return;

            _settings.Current.Appearance.TextColor = value ? DefaultCustomTextColorHex() : null;
            _settings.RequestSave();
        }
    }

    /// <summary>颜色选择器当前颜色（未启用自定义颜色时显示默认推荐色）。</summary>
    public Color PickerColor => ParseHex(_settings.Current.Appearance.TextColor)
                                 ?? ParseHex(DefaultCustomTextColorHex())!.Value;

    public void SetCustomTextColor(Color color)
    {
        var hex = ToHex(color);
        if (string.Equals(_settings.Current.Appearance.TextColor, hex, StringComparison.OrdinalIgnoreCase)) return;

        _settings.Current.Appearance.TextColor = hex;
        _settings.RequestSave();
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

    public string BackgroundImageName =>
        HasBackgroundImage
            ? Path.GetFileName(_settings.Current.Appearance.BackgroundImagePath!)
            : "未设置背景图";

    public string DataDirectory => _paths.Root;

    /// <summary>内置导入模板目录（位于程序目录 Assets\templates）。</summary>
    public string TemplatesDirectory => Path.Combine(AppContext.BaseDirectory, "Assets", "templates");

    public string Version =>
        typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    [ObservableProperty]
    private string? _errorMessage;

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

    internal static Color? ParseHex(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var text = hex.Trim();
        if (text.Length != 7 || text[0] != '#') return null;

        if (!byte.TryParse(text.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r) ||
            !byte.TryParse(text.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g) ||
            !byte.TryParse(text.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
        {
            return null;
        }

        return Color.FromArgb(255, r, g, b);
    }

    internal static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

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
        }

        if (settings.Appearance.FontScale != _notifiedFontScale)
        {
            _notifiedFontScale = settings.Appearance.FontScale;
            OnPropertyChanged(nameof(SelectedFontScale));
        }

        if (!string.Equals(settings.Appearance.TextColor, _notifiedTextColor, StringComparison.OrdinalIgnoreCase))
        {
            _notifiedTextColor = settings.Appearance.TextColor;
            OnPropertyChanged(nameof(UseCustomTextColor));
            OnPropertyChanged(nameof(PickerColor));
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
