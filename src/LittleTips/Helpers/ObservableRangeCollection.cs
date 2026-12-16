using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace LittleTips.Helpers;

/// <summary>支持批量增删的 ObservableCollection，减少分页加载时的通知次数。</summary>
public sealed class ObservableRangeCollection<T> : ObservableCollection<T>
{
    public void AddRange(IEnumerable<T> items)
    {
        var list = items as IList<T> ?? items.ToList();
        if (list.Count == 0) return;

        var startIndex = Count;
        foreach (var item in list) Items.Add(item);

        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, list, startIndex));
    }

    public void ReplaceRange(IEnumerable<T> items)
    {
        var list = items as IList<T> ?? items.ToList();

        Items.Clear();
        foreach (var item in list) Items.Add(item);

        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new System.ComponentModel.PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
