using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LittleTips.Models;

namespace LittleTips.ViewModels;

/// <summary>场景栏单项。</summary>
public sealed partial class ScenarioItemViewModel : ObservableObject
{
    private readonly Action<ScenarioItemViewModel> _select;

    public ScenarioItemViewModel(Scenario scenario, Action<ScenarioItemViewModel> select)
    {
        Scenario = scenario;
        _select = select;
    }

    public Scenario Scenario { get; }

    public string Id => Scenario.Id;

    public string Name => Scenario.Name;

    public int ItemCount => Scenario.Items.Count;

    [ObservableProperty]
    private bool _isSelected;

    private double _fontSize = 13;

    public double FontSize
    {
        get => _fontSize;
        set => SetProperty(ref _fontSize, value);
    }

    [RelayCommand]
    private void Select() => _select(this);
}
