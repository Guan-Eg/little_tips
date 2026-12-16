using LittleTips.Models;
using LittleTips.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace LittleTips.Controls;

public sealed partial class TipListView : UserControl
{
    private const double LoadMoreThreshold = 80;

    private ScrollViewer? _scrollViewer;

    public TipListView(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ViewModel.ListReset += OnListReset;
        Loaded += OnLoaded;
    }

    public MainViewModel ViewModel { get; }

    /// <summary>用户点击空状态中的「手动新增」。</summary>
    public event EventHandler? AddRequested;

    public event EventHandler<TipItem>? EditRequested;

    public event EventHandler<TipItem>? DeleteRequested;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_scrollViewer is not null) return;

        _scrollViewer = FindScrollViewer(ItemsList);
        if (_scrollViewer is not null) _scrollViewer.ViewChanged += OnViewChanged;
    }

    private void OnViewChanged(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (_scrollViewer is null) return;
        if (_scrollViewer.ScrollableHeight - _scrollViewer.VerticalOffset > LoadMoreThreshold) return;

        ViewModel.LoadNextPage();
    }

    private void OnListReset(object? sender, EventArgs e) =>
        _scrollViewer?.ChangeView(null, 0, null, true);

    private async void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not TipItem item) return;

        try
        {
            await ViewModel.CopyItemAsync(item);
        }
        catch (Exception ex)
        {
            ViewModel.ShowNotice(NoticeKind.Error, $"复制失败：{ex.Message}");
        }
    }

    private void OnEditItemClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is TipItem item) EditRequested?.Invoke(this, item);
    }

    private void OnDeleteItemClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is TipItem item) DeleteRequested?.Invoke(this, item);
    }

    private void OnAddRequested(object? sender, EventArgs e) => AddRequested?.Invoke(this, EventArgs.Empty);

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer viewer) return viewer;

            var nested = FindScrollViewer(child);
            if (nested is not null) return nested;
        }

        return null;
    }
}
