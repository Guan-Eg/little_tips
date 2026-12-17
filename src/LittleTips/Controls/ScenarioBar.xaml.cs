using LittleTips.Models;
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

    public event EventHandler<Scenario>? RenameScenarioRequested;

    public event EventHandler<Scenario>? DeleteScenarioRequested;

    public event EventHandler<(Scenario Scenario, int Delta)>? MoveScenarioRequested;

    private void OnCreateScenarioClick(object sender, RoutedEventArgs e) =>
        CreateScenarioRequested?.Invoke(this, EventArgs.Empty);

    private void OnRenameScenarioClick(object sender, RoutedEventArgs e)
    {
        if (ScenarioOf(sender) is { } scenario) RenameScenarioRequested?.Invoke(this, scenario);
    }

    private void OnDeleteScenarioClick(object sender, RoutedEventArgs e)
    {
        if (ScenarioOf(sender) is { } scenario) DeleteScenarioRequested?.Invoke(this, scenario);
    }

    private void OnMoveLeftScenarioClick(object sender, RoutedEventArgs e)
    {
        if (ScenarioOf(sender) is { } scenario) MoveScenarioRequested?.Invoke(this, (scenario, -1));
    }

    private void OnMoveRightScenarioClick(object sender, RoutedEventArgs e)
    {
        if (ScenarioOf(sender) is { } scenario) MoveScenarioRequested?.Invoke(this, (scenario, 1));
    }

    private static Scenario? ScenarioOf(object sender) =>
        (sender as FrameworkElement)?.DataContext is ScenarioItemViewModel item ? item.Scenario : null;
}
