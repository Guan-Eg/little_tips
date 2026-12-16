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

    private Flyout? _settingsFlyout;
    private string? _loadedBackgroundPath;
    private ThemeMode? _appliedTheme;
    private BackdropKind? _appliedBackdrop;
    private bool _appliedHasImage;
    private bool? _appliedAlwaysOnTop;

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

        _appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(this)));
        _appWindowService = new AppWindowService(_appWindow, WindowNative.GetWindowHandle(this));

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
        _settings.Changed += OnSettingsChanged;
        RootGrid.ActualThemeChanged += OnActualThemeChanged;
        Closed += OnClosed;

        ApplyAppearance();
    }

    public MainViewModel ViewModel { get; }

    public SettingsViewModel SettingsViewModel { get; }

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

        if (_appliedBackdrop != appearance.Backdrop || _appliedHasImage != hasImage)
        {
            var note = _backdropService.Apply(this, appearance.Backdrop, hasImage);
            if (note is not null) _logger.Warn("Appearance", note);

            _appliedBackdrop = appearance.Backdrop;
            _appliedHasImage = hasImage;
        }

        UpdateBackground(imagePath, hasImage);

        MaskLayer.Opacity = appearance.MaskOpacity;
        ContentLayer.Opacity = appearance.ContentOpacity;

        var alwaysOnTop = _settings.Current.Window.AlwaysOnTop;
        if (_appliedAlwaysOnTop != alwaysOnTop)
        {
            _appWindowService.SetAlwaysOnTop(alwaysOnTop);
            _appliedAlwaysOnTop = alwaysOnTop;
        }

        PinButton.IsChecked = alwaysOnTop;
        UpdateTitleBarColors();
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

        if (e.PropertyName != nameof(MainViewModel.InfoKind)) return;

        StatusInfoBar.Severity = ViewModel.InfoKind switch
        {
            NoticeKind.Success => InfoBarSeverity.Success,
            NoticeKind.Warning => InfoBarSeverity.Warning,
            NoticeKind.Error => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Informational
        };
    }

    private void OnPinClick(object sender, RoutedEventArgs e) =>
        SettingsViewModel.AlwaysOnTop = ((ToggleButton)sender).IsChecked == true;

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        _settingsFlyout ??= new Flyout
        {
            Content = new SettingsFlyout(this, SettingsViewModel),
            Placement = FlyoutPlacementMode.BottomEdgeAlignedRight,
            FlyoutPresenterStyle = (Style)Application.Current.Resources["SettingsFlyoutPresenterStyle"]
        };

        _settingsFlyout.ShowAt((FrameworkElement)sender);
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
        _appWindowService.CapturePlacement(_settings.Current.Window);
        _settings.SaveNow();
        _logger.Info("App", "窗口关闭，已保存设置");
    }
}
