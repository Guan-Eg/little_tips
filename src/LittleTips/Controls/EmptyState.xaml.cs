using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LittleTips.Controls;

public sealed partial class EmptyState : UserControl
{
    public EmptyState() => InitializeComponent();

    /// <summary>用户点击「手动新增」。</summary>
    public event EventHandler? AddRequested;

    /// <summary>用户点击「导入 Excel/CSV/JSON」。</summary>
    public event EventHandler? ImportRequested;

    private void OnAddClick(object sender, RoutedEventArgs e) =>
        AddRequested?.Invoke(this, EventArgs.Empty);

    private void OnImportClick(object sender, RoutedEventArgs e) =>
        ImportRequested?.Invoke(this, EventArgs.Empty);
}
