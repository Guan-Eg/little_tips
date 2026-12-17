using System.Runtime.InteropServices;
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
    private ThemeMode? _appliedTheme;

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

        // AppWindow.Resize 使用物理像素：按窗口 DPI 换算，保证高缩放下仍是 460×700 DIP 的设计尺寸
        var dpi = GetDpiForWindow(hwnd);
        var scale = dpi == 0 ? 1.0 : dpi / 96.0;
        appWindow.Resize(new SizeInt32(
            (int)Math.Round(WindowWidth * scale),
            (int)Math.Round(WindowHeight * scale)));

        _settings.Changed += OnSettingsChanged;
        Closed += (_, _) => _settings.Changed -= OnSettingsChanged;

        ApplyTheme();
    }

    public SettingsViewModel ViewModel { get; }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private void ApplyTheme()
    {
        var mode = _settings.Current.Appearance.ThemeMode;
        if (_appliedTheme == mode) return;

        _themeService.Apply(RootGrid, mode);
        _appliedTheme = mode;
    }

    private void OnSettingsChanged(object? sender, AppSettings settings) => ApplyTheme();
}
