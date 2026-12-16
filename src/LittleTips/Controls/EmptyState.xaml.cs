using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LittleTips.Controls;

public sealed partial class EmptyState : UserControl
{
    public EmptyState() => InitializeComponent();

    /// <summary>用户点击「手动新增」。</summary>
    public event EventHandler? AddRequested;

    private void OnAddClick(object sender, RoutedEventArgs e) =>
        AddRequested?.Invoke(this, EventArgs.Empty);
}
