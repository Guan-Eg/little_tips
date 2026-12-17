using System.ComponentModel;
using LittleTips.Controls;
using LittleTips.Models;
using LittleTips.Services;
using LittleTips.ViewModels;
using LittleTips.Views;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace LittleTips;

public sealed partial class MainWindow : Window
{
    private readonly ISettingsService _settings;
    private readonly Logger _logger;
    private readonly IImportService _import;
    private readonly ThemeService _themeService = new();
    private readonly BackdropService _backdropService = new();
    private readonly AppWindow _appWindow;
    private readonly AppWindowService _appWindowService;
    private readonly HotkeyService _hotkey;
    private readonly ScenarioBar _scenarioBar;
    private readonly TipListView _tipListView;
    private readonly TrayService _tray;
    private readonly IntPtr _hwnd;

    private SettingsWindow? _settingsWindow;
    private string? _loadedBackgroundPath;
    private ThemeMode? _appliedTheme;
    private FontScale? _appliedFontScale;
    private string? _appliedTextColor;
    private bool _appliedTextColorSet;
    private BackdropKind? _appliedBackdrop;
    private bool _appliedHasImage;
    private bool _appliedTransparent;
    private bool? _appliedAlwaysOnTop;
    private bool _applyingHotkey;
    private (List<string> Modifiers, string Key)? _lastHotkey;
    private Storyboard? _toastStoryboard;
    private int _toastVersion;

    public MainWindow(
        PathService paths,
        ISettingsService settings,
        IScenarioService scenarios,
        ClipboardService clipboard,
        Logger logger,
        IAutoStartService autoStart,
        IImportService importService)
    {
        _settings = settings;
        _logger = logger;
        _import = importService;

        ViewModel = new MainViewModel(scenarios, settings, clipboard, DispatcherQueue);
        SettingsViewModel = new SettingsViewModel(paths, settings, _backdropService, logger, autoStart);
        SettingsViewModel.ImportRequested += async (_, kind) => await StartImportAsync(kind);
        SettingsViewModel.RestoreBuiltInRequested += OnRestoreBuiltInRequested;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(_hwnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);
        _appWindowService = new AppWindowService(_appWindow, windowId, _hwnd);
        _hotkey = new HotkeyService(_hwnd, ToggleWindow, logger);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragArea);

        _appWindowService.ConfigurePresenter(settings.Current.Window);
        _appWindowService.ApplyPlacement(settings.Current.Window);

        _scenarioBar = new ScenarioBar(ViewModel);
        _scenarioBar.CreateScenarioRequested += OnCreateScenarioRequested;
        _scenarioBar.RenameScenarioRequested += OnRenameScenarioRequested;
        _scenarioBar.DeleteScenarioRequested += OnDeleteScenarioRequested;
        _scenarioBar.MoveScenarioRequested += OnMoveScenarioRequested;
        ScenarioBarHost.Children.Add(_scenarioBar);

        _tipListView = new TipListView(ViewModel);
        _tipListView.AddRequested += OnAddItemRequested;
        _tipListView.EditRequested += OnEditItemRequested;
        _tipListView.DeleteRequested += OnDeleteItemRequested;
        _tipListView.ImportRequested += async (_, _) => await StartImportAsync("all");
        TipListHost.Children.Add(_tipListView);

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        _appWindow.Changed += OnAppWindowChanged;
        _appWindow.Closing += OnAppWindowClosing;
        _settings.Changed += OnSettingsChanged;
        RootGrid.ActualThemeChanged += OnActualThemeChanged;
        Closed += OnClosed;

        _tray = new TrayService(logger, ToggleWindow, OpenSettings, ExitApplication);

        ApplyAppearance();
        ApplyHotkey();
    }

    public MainViewModel ViewModel { get; }

    public SettingsViewModel SettingsViewModel { get; }

    /// <summary>托盘菜单「显示/隐藏」与双击：可见则隐藏，隐藏则显示并激活。</summary>
    public void ToggleWindow()
    {
        if (_appWindow.IsVisible) HideWindow();
        else ShowWindow();
    }

    public void ShowWindow()
    {
        _appWindow.Show();
        Activate();

        if (_settings.Current.Window.AlwaysOnTop) _appWindowService.SetAlwaysOnTop(true);
    }

    public void HideWindow() => _appWindow.Hide();

    public void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_settings, SettingsViewModel);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        }

        _settingsWindow.Activate();
    }

    private void ApplyAppearance()
    {
        var appearance = _settings.Current.Appearance;
        var root = (FrameworkElement)Content;

        if (_appliedTheme != appearance.ThemeMode)
        {
            _themeService.Apply(root, appearance.ThemeMode);
            _appliedTheme = appearance.ThemeMode;
        }

        var imagePath = appearance.BackgroundImagePath;
        var hasImage = !string.IsNullOrEmpty(imagePath) && File.Exists(imagePath);

        // 不透明度小于 1 时换成透明窗口底，并把底色与内容作为一个整体按比例淡出，实现整窗透视
        var transparent = appearance.ContentOpacity < 1.0;

        if (_appliedBackdrop != appearance.Backdrop || _appliedHasImage != hasImage || _appliedTransparent != transparent)
        {
            var result = _backdropService.Apply(this, appearance.Backdrop, hasImage, transparent);
            if (result.Note is not null) _logger.Warn("Appearance", result.Note);

            _appliedBackdrop = appearance.Backdrop;
            _appliedHasImage = hasImage;
            _appliedTransparent = transparent;

            // 用上材质时不再画纯色底，否则材质会被盖住；透明模式保留底色，让它随整窗一起淡出
            BaseColorLayer.Visibility = result.MaterialApplied ? Visibility.Collapsed : Visibility.Visible;
        }

        UpdateBackground(imagePath, hasImage);

        // 整体不透明度只作用于背景组（底色 / 背景图 / 遮罩），内容层保持不透明，保证文字始终清晰可读
        MaskLayer.Opacity = AppearanceSettings.DefaultMaskOpacity;
        BackgroundLayer.Opacity = appearance.ContentOpacity;

        var alwaysOnTop = _settings.Current.Window.AlwaysOnTop;
        if (_appliedAlwaysOnTop != alwaysOnTop)
        {
            _appWindowService.SetAlwaysOnTop(alwaysOnTop);
            _appliedAlwaysOnTop = alwaysOnTop;
        }

        PinButton.IsChecked = alwaysOnTop;
        UpdateWindowBorder();
        UpdateTitleBarColors();

        // 字号与文字颜色：仅在对应设置真正变化时重算，避免拖动滑杆/改其他设置时重复遍历资源与容器
        if (_appliedFontScale != appearance.FontScale)
        {
            var metrics = AppearanceMetrics.For(appearance.FontScale);
            AppTitleText.FontSize = metrics.Title;
            StatusText.FontSize = metrics.Status;
            ToastText.FontSize = metrics.Row;
            ViewModel.ApplyFontScale();
            _tipListView?.ApplyFontScale(metrics);
            _appliedFontScale = appearance.FontScale;
        }

        if (!_appliedTextColorSet || !string.Equals(_appliedTextColor, appearance.TextColor, StringComparison.OrdinalIgnoreCase))
        {
            _themeService.ApplyTextColor(appearance.TextColor);
            _appliedTextColor = appearance.TextColor;
            _appliedTextColorSet = true;
        }
    }

    private void ApplyHotkey()
    {
        if (_applyingHotkey) return;

        _applyingHotkey = true;
        try
        {
            var config = _settings.Current.Hotkey;
            if (!config.Enabled)
            {
                _hotkey.Unregister();
                SettingsViewModel.HotkeyError = null;
                return;
            }

            if (_hotkey.Register(config.Modifiers, config.Key, out var error))
            {
                _lastHotkey = (config.Modifiers.ToList(), config.Key);
                SettingsViewModel.HotkeyError = null;
                return;
            }

            // 注册失败：如果之前有可用组合键则回滚，避免用户设置被无效组合键覆盖
            if (_lastHotkey is { } last &&
                !(last.Modifiers.SequenceEqual(config.Modifiers, StringComparer.OrdinalIgnoreCase) &&
                  string.Equals(last.Key, config.Key, StringComparison.OrdinalIgnoreCase)))
            {
                config.Modifiers = last.Modifiers.ToList();
                config.Key = last.Key;
                _hotkey.Register(config.Modifiers, config.Key, out _);
                _settings.RequestSave();
            }

            SettingsViewModel.HotkeyError = error;
        }
        finally
        {
            _applyingHotkey = false;
        }
    }

    private void UpdateWindowBorder()
    {
        var maximized = _appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized };
        WindowBorder.Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateBackground(string? path, bool hasImage)
    {
        if (!hasImage)
        {
            BackgroundImage.Source = null;
            BackgroundImage.Visibility = Visibility.Collapsed;
            MaskLayer.Visibility = Visibility.Collapsed;
            _loadedBackgroundPath = null;
            return;
        }

        if (!string.Equals(_loadedBackgroundPath, path, StringComparison.OrdinalIgnoreCase))
        {
            _ = LoadBackgroundAsync(path!);
            return;
        }

        BackgroundImage.Visibility = Visibility.Visible;
        MaskLayer.Visibility = Visibility.Visible;
    }

    private async Task LoadBackgroundAsync(string path)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            using var stream = await file.OpenAsync(FileAccessMode.Read);

            var bitmap = new BitmapImage { DecodePixelWidth = Math.Max(1, _appWindow.Size.Width) };
            await bitmap.SetSourceAsync(stream);

            BackgroundImage.Source = bitmap;
            BackgroundImage.Visibility = Visibility.Visible;
            MaskLayer.Visibility = Visibility.Visible;
            _loadedBackgroundPath = path;
        }
        catch (Exception ex)
        {
            _logger.Error("Appearance", "加载背景图失败", ex);
            BackgroundImage.Visibility = Visibility.Collapsed;
            MaskLayer.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateTitleBarColors() =>
        _themeService.UpdateTitleBar(_appWindow, ((FrameworkElement)Content).ActualTheme == ElementTheme.Dark);

    private void OnActualThemeChanged(FrameworkElement sender, object args) => UpdateTitleBarColors();

    private void OnSettingsChanged(object? sender, AppSettings settings)
    {
        ApplyAppearance();
        ApplyHotkey();
        ViewModel.RefreshPaging();
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        UpdateWindowBorder();
        if (args.DidSizeChange && _appWindowService.EnsureMinimumSize(_settings.Current.Window)) return;
        if (!args.DidPositionChange && !args.DidSizeChange) return;

        _appWindowService.CapturePlacement(_settings.Current.Window);
        _settings.RequestSave();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsButtonPaging))
        {
            PagingPanel.Visibility = ViewModel.IsButtonPaging ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        // 通知文案/可见状态变化时驱动底部小弹窗；连续提示时重新播放进入动画
        if (e.PropertyName == nameof(MainViewModel.InfoMessage))
        {
            if (ViewModel.IsInfoVisible) ShowToast(ViewModel.InfoKind, ViewModel.InfoMessage);
            return;
        }

        if (e.PropertyName != nameof(MainViewModel.IsInfoVisible)) return;

        if (ViewModel.IsInfoVisible) ShowToast(ViewModel.InfoKind, ViewModel.InfoMessage);
        else HideToast();
    }

    private void ShowToast(NoticeKind kind, string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        ToastSuccessIcon.Visibility = kind == NoticeKind.Success ? Visibility.Visible : Visibility.Collapsed;
        ToastWarningIcon.Visibility = kind == NoticeKind.Warning ? Visibility.Visible : Visibility.Collapsed;
        ToastErrorIcon.Visibility = kind == NoticeKind.Error ? Visibility.Visible : Visibility.Collapsed;
        ToastInfoIcon.Visibility = kind == NoticeKind.Informational ? Visibility.Visible : Visibility.Collapsed;
        ToastText.Text = message;

        var version = ++_toastVersion;
        ToastCard.Visibility = Visibility.Visible;
        PlayToastAnimation(version, show: true, toY: 0);
    }

    private void HideToast()
    {
        if (ToastCard.Visibility != Visibility.Visible) return;

        var version = ++_toastVersion;
        PlayToastAnimation(version, show: false, toY: 6);
    }

    private void PlayToastAnimation(int version, bool show, double toY)
    {
        _toastStoryboard?.Stop();

        var duration = TimeSpan.FromMilliseconds(show ? 160 : 140);
        var easing = new CubicEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn };

        var fade = new DoubleAnimation
        {
            To = show ? 1 : 0,
            Duration = duration,
            EasingFunction = easing,
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(fade, ToastCard);
        Storyboard.SetTargetProperty(fade, "Opacity");

        var slide = new DoubleAnimation
        {
            To = toY,
            Duration = duration,
            EasingFunction = easing,
            EnableDependentAnimation = true
        };
        Storyboard.SetTarget(slide, ToastTranslate);
        Storyboard.SetTargetProperty(slide, "Y");

        var storyboard = new Storyboard();
        storyboard.Children.Add(fade);
        storyboard.Children.Add(slide);
        storyboard.Completed += (_, _) =>
        {
            if (version != _toastVersion) return;
            if (show) ToastCard.Opacity = 1;
            else if (!ViewModel.IsInfoVisible) ToastCard.Visibility = Visibility.Collapsed;
        };

        _toastStoryboard = storyboard;
        storyboard.Begin();
    }

    private void OnPinClick(object sender, RoutedEventArgs e) =>
        SettingsViewModel.AlwaysOnTop = ((ToggleButton)sender).IsChecked == true;

    private void OnSettingsClick(object sender, RoutedEventArgs e) => OpenSettings();

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (App.IsExiting || !_settings.Current.Behavior.CloseToTray) return;

        args.Cancel = true;
        HideWindow();
        _tray.NotifyMinimizedToTray(_settings.Current.Hotkey.Enabled ? SettingsViewModel.HotkeyDisplay : null);
    }

    /// <summary>托盘菜单「退出」：放行窗口关闭，清理后结束进程。</summary>
    private void ExitApplication()
    {
        _logger.Info("Tray", "托盘菜单请求退出");
        App.IsExiting = true;
        Close();
    }

    private async void OnRestoreBuiltInRequested(object? sender, EventArgs e)
    {
        try
        {
            if (!_appWindow.IsVisible) ShowWindow();
            Activate();
            await Task.Yield();

            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = "恢复内置场景",
                Content = "将找回被删除的内置场景，并补齐内置场景中缺失的示例条目；你自行新增的场景和条目不受影响。",
                PrimaryButtonText = "恢复",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary) ViewModel.RestoreBuiltIn();
        }
        catch (Exception ex)
        {
            _logger.Error("UI", "恢复内置场景对话框异常", ex);
        }
    }

    private async void OnCreateScenarioRequested(object? sender, EventArgs e)
    {
        try
        {
            var dialog = new ScenarioNameDialog
            {
                XamlRoot = Content.XamlRoot,
                Validate = ViewModel.ValidateScenarioName
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            var error = ViewModel.CreateScenario(dialog.ResultName);
            if (error is not null) ViewModel.ShowNotice(NoticeKind.Warning, error);
        }
        catch (Exception ex)
        {
            _logger.Error("UI", "新建场景对话框异常", ex);
        }
    }

    private async void OnRenameScenarioRequested(object? sender, Scenario scenario)
    {
        try
        {
            var dialog = new ScenarioNameDialog
            {
                XamlRoot = Content.XamlRoot,
                Validate = name => ViewModel.ValidateScenarioNameFor(name, scenario)
            };
            dialog.Configure("重命名场景", "保存", scenario.Name);

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            var error = ViewModel.RenameScenario(scenario, dialog.ResultName);
            if (error is not null) ViewModel.ShowNotice(NoticeKind.Warning, error);
        }
        catch (Exception ex)
        {
            _logger.Error("UI", "重命名场景对话框异常", ex);
        }
    }

    private async void OnDeleteScenarioRequested(object? sender, Scenario scenario)
    {
        try
        {
            if (ViewModel.Scenarios.Count <= 1)
            {
                ViewModel.ShowNotice(NoticeKind.Warning, "至少保留一个场景");
                return;
            }

            var hint = scenario.IsBuiltIn ? "\n内置场景删除后可在设置中通过「恢复内置场景」找回。" : string.Empty;
            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = "删除场景",
                Content = $"确定删除场景「{scenario.Name}」及其 {scenario.Items.Count} 条条目吗？{hint}",
                PrimaryButtonText = "删除",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            var error = ViewModel.DeleteScenario(scenario);
            if (error is not null) ViewModel.ShowNotice(NoticeKind.Warning, error);
        }
        catch (Exception ex)
        {
            _logger.Error("UI", "删除场景对话框异常", ex);
        }
    }

    private void OnMoveScenarioRequested(object? sender, (Scenario Scenario, int Delta) e) =>
        ViewModel.MoveScenario(e.Scenario, e.Delta);

    private async Task StartImportAsync(string kind)
    {
        try
        {
            if (!_appWindow.IsVisible) ShowWindow();
            Activate();

            var picker = new FileOpenPicker();
            InitializeWithWindow.Initialize(picker, _hwnd);

            if (string.Equals(kind, "json", StringComparison.OrdinalIgnoreCase))
            {
                picker.FileTypeFilter.Add(".json");
            }
            else
            {
                picker.FileTypeFilter.Add(".xlsx");
                picker.FileTypeFilter.Add(".xls");
                picker.FileTypeFilter.Add(".csv");
                if (string.Equals(kind, "all", StringComparison.OrdinalIgnoreCase)) picker.FileTypeFilter.Add(".json");
            }

            var file = await picker.PickSingleFileAsync();
            if (file is null) return;

            await ImportFileAsync(file.Path);
        }
        catch (Exception ex)
        {
            _logger.Error("Import", "打开导入文件选择器失败", ex);
            ViewModel.ShowNotice(NoticeKind.Error, $"打开文件选择器失败：{ex.Message}");
        }
    }

    private async Task ImportFileAsync(string path)
    {
        ImportPreview preview;
        try
        {
            // 大文件解析放到线程池，避免解析 Excel/CSV 时卡住界面
            preview = await Task.Run(() => _import.Parse(path));
        }
        catch (ImportException ex)
        {
            _logger.Warn("Import", $"导入失败 {ex.Code}：{ex.Message}");
            await ShowImportErrorAsync(ex.Message);
            return;
        }
        catch (Exception ex)
        {
            _logger.Error("Import", "导入解析异常", ex);
            await ShowImportErrorAsync($"导入失败：{ex.Message}");
            return;
        }

        if (!_appWindow.IsVisible) ShowWindow();
        Activate();

        await Task.Yield();

        var dialog = new ImportDialog { XamlRoot = Content.XamlRoot };
        dialog.Initialize(preview, ViewModel.CurrentScenarioName, name => ViewModel.ValidateScenarioNameFor(name, null));
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        var result = ViewModel.ApplyImport(preview, dialog.UseNewScenario, dialog.NewScenarioName);
        if (result.Error is not null)
        {
            ViewModel.ShowNotice(NoticeKind.Warning, result.Error);
            return;
        }

        _logger.Info("Import", $"file={Path.GetFileName(path)} added={result.Added} skipped={result.Skipped} failed={preview.FailedRows}");
        var message = $"导入完成：新增 {result.Added}，跳过重复 {result.Skipped}，失败 {preview.FailedRows}";
        ViewModel.ShowNotice(result.Added > 0 ? NoticeKind.Success : NoticeKind.Warning, message);
    }

    private async Task ShowImportErrorAsync(string message)
    {
        try
        {
            if (!_appWindow.IsVisible) ShowWindow();
            Activate();
            await Task.Yield();

            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = "导入失败",
                Content = message,
                CloseButtonText = "知道了"
            };
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            _logger.Error("Import", "显示导入错误对话框失败", ex);
            ViewModel.ShowNotice(NoticeKind.Error, message);
        }
    }

    private async void OnAddItemRequested(object? sender, EventArgs e) => await ShowItemDialogAsync(null);

    private async void OnEditItemRequested(object? sender, TipItem item) => await ShowItemDialogAsync(item);

    private async Task ShowItemDialogAsync(TipItem? item)
    {
        try
        {
            var dialog = new ItemEditDialog
            {
                XamlRoot = Content.XamlRoot,
                Validate = ViewModel.ValidateItemInput
            };
            dialog.Load(item, ViewModel.CurrentScenarioName);

            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            var error = item is null
                ? ViewModel.AddItem(dialog.ItemName, dialog.ItemCommand, dialog.ItemRemark)
                : ViewModel.UpdateItem(item, dialog.ItemName, dialog.ItemCommand, dialog.ItemRemark);

            if (error is not null) ViewModel.ShowNotice(NoticeKind.Warning, error);
        }
        catch (Exception ex)
        {
            _logger.Error("UI", "条目对话框异常", ex);
        }
    }

    private async void OnDeleteItemRequested(object? sender, TipItem item)
    {
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = Content.XamlRoot,
                Title = "删除条目",
                Content = $"确定删除「{item.Name}」吗？",
                PrimaryButtonText = "删除",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };

            if (await dialog.ShowAsync() == ContentDialogResult.Primary) ViewModel.DeleteItem(item);
        }
        catch (Exception ex)
        {
            _logger.Error("UI", "删除确认对话框异常", ex);
        }
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _hotkey.Dispose();
        _settingsWindow?.Close();
        _tray.Dispose();

        _appWindowService.CapturePlacement(_settings.Current.Window);
        _settings.SaveNow();
        _logger.Info("App", "窗口关闭，已保存设置");

        App.Terminate();
    }
}
