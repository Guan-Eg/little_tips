using CommunityToolkit.Mvvm.ComponentModel;
using LittleTips.Models;
using LittleTips.Services;

namespace LittleTips.ViewModels;

/// <summary>设置面板：外观与行为设置，即时生效并防抖落盘。</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly PathService _paths;
    private readonly ISettingsService _settings;
    private readonly BackdropService _backdrop;
    private readonly Logger _logger;

    // 上一次已通知界面的值：只有真正变化才重发通知，避免双向绑定回推造成死循环
    private ThemeMode _notifiedTheme;
    private BackdropKind _notifiedBackdrop;
    private PagingMode _notifiedPagingMode;
    private int _notifiedPageSize;
    private double _notifiedContentOpacity;
    private double _notifiedMaskOpacity;
    private bool _notifiedAlwaysOnTop;
    private bool _notifiedCloseToTray;
    private string? _notifiedBackgroundPath;

    public SettingsViewModel(PathService paths, ISettingsService settings, BackdropService backdrop, Logger logger)
    {
        _paths = paths;
        _settings = settings;
        _backdrop = backdrop;
        _logger = logger;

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

    public double MaskOpacity
    {
        get => _settings.Current.Appearance.MaskOpacity;
        set
        {
            var normalized = Math.Round(Math.Clamp(value, 0.0, 0.9), 2);
            if (Math.Abs(normalized - _settings.Current.Appearance.MaskOpacity) < 0.001) return;

            _settings.Current.Appearance.MaskOpacity = normalized;
            _settings.RequestSave();
        }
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

    public bool IsBackdropEditable => _backdrop.IsMicaSupported || _backdrop.IsAcrylicSupported;

    public bool IsBackdropUnsupported => !IsBackdropEditable;

    public bool HasBackgroundImage => !string.IsNullOrEmpty(_settings.Current.Appearance.BackgroundImagePath);

    public string BackgroundImageName =>
        HasBackgroundImage
            ? Path.GetFileName(_settings.Current.Appearance.BackgroundImagePath!)
            : "未设置背景图";

    public string DataDirectory => _paths.Root;

    public string Version =>
        typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    [ObservableProperty]
    private string? _errorMessage;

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
        _notifiedMaskOpacity = settings.Appearance.MaskOpacity;
        _notifiedAlwaysOnTop = settings.Window.AlwaysOnTop;
        _notifiedCloseToTray = settings.Behavior.CloseToTray;
        _notifiedBackgroundPath = settings.Appearance.BackgroundImagePath;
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

        if (Math.Abs(settings.Appearance.MaskOpacity - _notifiedMaskOpacity) >= 0.001)
        {
            _notifiedMaskOpacity = settings.Appearance.MaskOpacity;
            OnPropertyChanged(nameof(MaskOpacity));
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
    }
}
