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
using WinRT.Interop;

namespace LittleTips;

public sealed partial class MainWindow : Window
{
    private readonly ISettingsService _settings;
    private readonly Logger _logger;
    private readonly ThemeService _themeService = new();
    private readonly BackdropService _backdropService = new();
    private readonly AppWindow _appWindow;
    private readonly AppWindowService _appWindowService;
    private readonly ScenarioBar _scenarioBar;
    private readonly TipListView _tipListView;
    private readonly TrayService _tray;

    private SettingsWindow? _settingsWindow;
    private string? _loadedBackgroundPath;
    private ThemeMode? _appliedTheme;
    private BackdropKind? _appliedBackdrop;
    private bool _appliedHasImage;
    private bool _appliedTransparent;
    private bool? _appliedAlwaysOnTop;
    private Storyboard? _toastStoryboard;
    private int _toastVersion;

    public MainWindow(
        PathService paths,
        ISettingsService settings,
        IScenarioService scenarios,
        ClipboardService clipboard,
        Logger logger)
    {
        _settings = settings;
        _logger = logger;

        ViewModel = new MainViewModel(scenarios, settings, clipboard, DispatcherQueue);
        SettingsViewModel = new SettingsViewModel(paths, settings, _backdropService, logger);

        InitializeComponent();

        var hwnd = WindowNative.GetWindowHandle(this);
        var windowId = Win32Interop.GetWindowIdFromWindow(hwnd);
        _appWindow = AppWindow.GetFromWindowId(windowId);
        _appWindowService = new AppWindowService(_appWindow, windowId, hwnd);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarDragArea);

        _appWindowService.ConfigurePresenter(settings.Current.Window);
        _appWindowService.ApplyPlacement(settings.Current.Window);

        _scenarioBar = new ScenarioBar(ViewModel);
        _scenarioBar.CreateScenarioRequested += OnCreateScenarioRequested;
        ScenarioBarHost.Children.Add(_scenarioBar);

        _tipListView = new TipListView(ViewModel);
        _tipListView.AddRequested += OnAddItemRequested;
        _tipListView.EditRequested += OnEditItemRequested;
        _tipListView.DeleteRequested += OnDeleteItemRequested;
        TipListHost.Children.Add(_tipListView);

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        _appWindow.Changed += OnAppWindowChanged;
        _appWindow.Closing += OnAppWindowClosing;
        _settings.Changed += OnSettingsChanged;
        RootGrid.ActualThemeChanged += OnActualThemeChanged;
        Closed += OnClosed;

        _tray = new TrayService(logger, ToggleWindow, OpenSettings, ExitApplication);

        ApplyAppearance();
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
        _tray.NotifyMinimizedToTray();
    }

    /// <summary>托盘菜单「退出」：放行窗口关闭，清理后结束进程。</summary>
    private void ExitApplication()
    {
        _logger.Info("Tray", "托盘菜单请求退出");
        App.IsExiting = true;
        Close();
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
            dialog.Load(item);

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
        _settingsWindow?.Close();
        _tray.Dispose();

        _appWindowService.CapturePlacement(_settings.Current.Window);
        _settings.SaveNow();
        _logger.Info("App", "窗口关闭，已保存设置");

        App.Terminate();
    }
}
