using System.Diagnostics;
using LittleTips.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace LittleTips.Views;

public sealed partial class SettingsFlyout : UserControl
{
    private readonly Window _owner;

    public SettingsFlyout(Window owner, SettingsViewModel viewModel)
    {
        _owner = owner;
        ViewModel = viewModel;
        InitializeComponent();
    }

    public SettingsViewModel ViewModel { get; }

    private void OnSwatchClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string hex) ViewModel.SetCustomTextColorHex(hex);
    }

    private void OnApplyHexClick(object sender, RoutedEventArgs e)
    {
        ViewModel.ApplyHexInput(HexBox.Text);
        HexBox.Text = ViewModel.HexInput;
    }

    private void OnResetTextColorClick(object sender, RoutedEventArgs e)
    {
        ViewModel.UseCustomTextColor = false;
        ColorFlyout.Hide();
    }

    private async void OnChooseBackgroundClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(_owner));
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".bmp");
            picker.FileTypeFilter.Add(".webp");

            var file = await picker.PickSingleFileAsync();
            if (file is null) return;

            ViewModel.SetBackgroundImage(file.Path);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"打开文件选择器失败：{ex.Message}";
        }
    }

    private void OnClearBackgroundClick(object sender, RoutedEventArgs e) => ViewModel.ClearBackgroundImage();

    private async void OnRecordHotkeyClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new HotkeyCaptureDialog { XamlRoot = XamlRoot };
            await dialog.ShowAsync();
            if (dialog.Captured) ViewModel.SetHotkey(dialog.ResultModifiers, dialog.ResultKey);
        }
        catch (Exception ex)
        {
            ViewModel.SystemMessage = $"录制快捷键失败：{ex.Message}";
        }
    }

    private void OnImportExcelClick(object sender, RoutedEventArgs e) => ViewModel.RequestImport("excel");

    private void OnImportJsonClick(object sender, RoutedEventArgs e) => ViewModel.RequestImport("json");

    private void OnRestoreBuiltInClick(object sender, RoutedEventArgs e) => ViewModel.RequestRestoreBuiltIn();

    private void OnOpenTemplatesClick(object sender, RoutedEventArgs e) => OpenFolder(ViewModel.TemplatesDirectory);

    private void OnOpenDataDirectoryClick(object sender, RoutedEventArgs e) => OpenFolder(ViewModel.DataDirectory);

    private void OpenFolder(string path)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                ViewModel.DataMessage = $"目录不存在：{path}";
                return;
            }

            ViewModel.DataMessage = null;
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{path}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ViewModel.DataMessage = $"打开目录失败：{ex.Message}";
        }
    }
}
