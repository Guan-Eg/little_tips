using LittleTips.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LittleTips.Controls;

public sealed partial class ScenarioBar : UserControl
{
    public ScenarioBar(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public MainViewModel ViewModel { get; }

    /// <summary>用户点击「新建场景」，由主窗口弹出输入对话框。</summary>
    public event EventHandler? CreateScenarioRequested;

    private void OnCreateScenarioClick(object sender, RoutedEventArgs e) =>
        CreateScenarioRequested?.Invoke(this, EventArgs.Empty);
}
