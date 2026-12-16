using LittleTips.Models;
using LittleTips.Services;
using LittleTips.ViewModels;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinRT.Interop;

namespace LittleTips.Views;

/// <summary>独立的设置窗口：承载设置面板，跟随主窗口的主题设置。</summary>
public sealed partial class SettingsWindow : Window
{
    private const int WindowWidth = 460;
    private const int WindowHeight = 700;

    private readonly ISettingsService _settings;
    private readonly ThemeService _themeService = new();

    public SettingsWindow(ISettingsService settings, SettingsViewModel viewModel)
    {
        _settings = settings;
        ViewModel = viewModel;

        InitializeComponent();

        RootGrid.Children.Add(new SettingsFlyout(this, viewModel));

        var hwnd = WindowNative.GetWindowHandle(this);
        var appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(hwnd));

        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = true;
            presenter.IsAlwaysOnTop = false;
        }

        appWindow.Resize(new SizeInt32(WindowWidth, WindowHeight));

        _settings.Changed += OnSettingsChanged;
        Closed += (_, _) => _settings.Changed -= OnSettingsChanged;

        ApplyTheme();
    }

    public SettingsViewModel ViewModel { get; }

    private void ApplyTheme() => _themeService.Apply(RootGrid, _settings.Current.Appearance.ThemeMode);

    private void OnSettingsChanged(object? sender, AppSettings settings) => ApplyTheme();
}
