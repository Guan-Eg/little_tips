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

    private void OnOpenDataDirectoryClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{ViewModel.DataDirectory}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"打开数据目录失败：{ex.Message}";
        }
    }
}
