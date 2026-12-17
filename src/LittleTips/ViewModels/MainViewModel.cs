using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LittleTips.Helpers;
using LittleTips.Models;
using LittleTips.Services;
using Microsoft.UI.Dispatching;

namespace LittleTips.ViewModels;

/// <summary>界面提示类型（由视图映射为 InfoBarSeverity）。</summary>
public enum NoticeKind
{
    Informational,
    Success,
    Warning,
    Error
}

/// <summary>主界面：场景切换、列表投影、分页、复制与反馈。</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly IScenarioService _scenarios;
    private readonly ISettingsService _settings;
    private readonly ClipboardService _clipboard;
    private readonly DispatcherQueueTimer _flashTimer;
    private readonly DispatcherQueueTimer _noticeTimer;

    private TipItem? _flashingItem;
    private int _currentPage = 1;
    private int _appliedPageSize;
    private PagingMode _appliedPagingMode;

    public MainViewModel(
        IScenarioService scenarios,
        ISettingsService settings,
        ClipboardService clipboard,
        DispatcherQueue dispatcher)
    {
        _scenarios = scenarios;
        _settings = settings;
        _clipboard = clipboard;

        _appliedPageSize = settings.Current.Behavior.PageSize;
        _appliedPagingMode = settings.Current.Behavior.PagingMode;

        _flashTimer = dispatcher.CreateTimer();
        _flashTimer.Interval = TimeSpan.FromMilliseconds(600);
        _flashTimer.Tick += (_, _) =>
        {
            _flashTimer.Stop();
            if (_flashingItem is not null) _flashingItem.IsCopyFlash = false;
            _flashingItem = null;
        };

        _noticeTimer = dispatcher.CreateTimer();
        _noticeTimer.Interval = TimeSpan.FromMilliseconds(1500);
        _noticeTimer.Tick += (_, _) =>
        {
            _noticeTimer.Stop();
            IsInfoVisible = false;
        };

        _settings.Warning += (_, message) => ShowNotice(NoticeKind.Warning, message);
        _scenarios.Warning += (_, message) => ShowNotice(NoticeKind.Warning, message);

        RefreshScenarios();
    }

    /// <summary>列表被整体重建时触发，视图据此把滚动位置复位到顶部。</summary>
    public event EventHandler? ListReset;

    public ObservableCollection<ScenarioItemViewModel> Scenarios { get; } = new();

    public ObservableRangeCollection<TipItem> VisibleItems { get; } = new();

    [ObservableProperty]
    private ScenarioItemViewModel? _selectedScenario;

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private bool _isButtonPaging;

    [ObservableProperty]
    private bool _canGoPrevious;

    [ObservableProperty]
    private bool _canGoNext;

    [ObservableProperty]
    private bool _isInfoVisible;

    [ObservableProperty]
    private string _infoMessage = string.Empty;

    [ObservableProperty]
    private NoticeKind _infoKind;

    public bool IsEmpty => VisibleItems.Count == 0;

    public string CurrentScenarioName => SelectedScenario?.Name ?? string.Empty;

    private Scenario? CurrentScenario => SelectedScenario?.Scenario;

    private int PageSize => _settings.Current.Behavior.PageSize;

    private PagingMode PagingMode => _settings.Current.Behavior.PagingMode;

    private int TotalCount => CurrentScenario?.Items.Count ?? 0;

    private int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    /// <summary>分页设置变化后由视图调用；仅在页大小或模式确实变化时重建列表。</summary>
    public void RefreshPaging()
    {
        var behavior = _settings.Current.Behavior;
        if (behavior.PageSize == _appliedPageSize && behavior.PagingMode == _appliedPagingMode) return;

        _appliedPageSize = behavior.PageSize;
        _appliedPagingMode = behavior.PagingMode;
        ResetList();
    }

    public void RefreshScenarios(string? preferScenarioId = null)
    {
        var targetId = preferScenarioId
            ?? SelectedScenario?.Id
            ?? _settings.Current.State.LastScenarioId;

        Scenarios.Clear();
        var scenarioFontSize = AppearanceMetrics.For(_settings.Current.Appearance.FontScale).Scenario;
        foreach (var scenario in _scenarios.Scenarios.OrderBy(s => s.Order))
        {
            Scenarios.Add(new ScenarioItemViewModel(scenario, SelectScenario) { FontSize = scenarioFontSize });
        }

        var target = Scenarios.FirstOrDefault(v => v.Id == targetId) ?? Scenarios.FirstOrDefault();
        if (target is null)
        {
            SelectedScenario = null;
            ResetList();
            return;
        }

        if (ReferenceEquals(target, SelectedScenario))
        {
            foreach (var item in Scenarios) item.IsSelected = item == target;
            ResetList();
        }
        else
        {
            SelectedScenario = target;
        }
    }

    /// <summary>新建场景；返回校验错误文本，成功返回 null。</summary>
    public string? CreateScenario(string name)
    {
        if (!_scenarios.ValidateName(name, null, out var error)) return error;

        var scenario = _scenarios.CreateScenario(name);
        RefreshScenarios(scenario.Id);
        return null;
    }

    public string? ValidateScenarioName(string name) =>
        _scenarios.ValidateName(name, null, out var error) ? null : error;

    /// <summary>重命名场景/新建场景的名称校验（可排除自身）。</summary>
    public string? ValidateScenarioNameFor(string name, Scenario? exclude) =>
        _scenarios.ValidateName(name, exclude, out var error) ? null : error;

    public string? RenameScenario(Scenario scenario, string name)
    {
        if (!_scenarios.ValidateName(name, scenario, out var error)) return error;

        var trimmed = name.Trim();
        _scenarios.RenameScenario(scenario, trimmed);
        RefreshScenarios(scenario.Id);
        ShowNotice(NoticeKind.Success, $"已重命名场景：{trimmed}");
        return null;
    }

    public string? DeleteScenario(Scenario scenario)
    {
        if (_scenarios.Scenarios.Count <= 1) return "至少保留一个场景";

        var name = scenario.Name;
        if (!_scenarios.DeleteScenario(scenario)) return "至少保留一个场景";

        RefreshScenarios();
        ShowNotice(NoticeKind.Informational, $"已删除场景：{name}");
        return null;
    }

    public void MoveScenario(Scenario scenario, int delta)
    {
        _scenarios.MoveScenario(scenario, delta);
        RefreshScenarios(scenario.Id);
    }

    public void RestoreBuiltIn()
    {
        _scenarios.RestoreBuiltIn();
        RefreshScenarios();
        ShowNotice(NoticeKind.Success, "已恢复内置场景及缺失条目");
    }

    /// <summary>把解析预览写入目标场景（当前场景或新建场景），返回结果；失败返回错误文本。</summary>
    public ImportApplyResult ApplyImport(ImportPreview preview, bool useNewScenario, string? newScenarioName)
    {
        Scenario? target;
        if (useNewScenario)
        {
            if (!_scenarios.ValidateName(newScenarioName ?? string.Empty, null, out var error))
                return new ImportApplyResult(error, 0, 0, null);

            target = _scenarios.CreateScenario((newScenarioName ?? string.Empty).Trim());
        }
        else
        {
            target = CurrentScenario;
            if (target is null) return new ImportApplyResult("当前没有可用的场景", 0, 0, null);
        }

        var (added, skipped) = _scenarios.AddItems(target, preview.Items);
        RefreshScenarios(target.Id);
        return new ImportApplyResult(null, added, skipped, target);
    }

    /// <summary>按字号设置刷新场景栏标签字号。</summary>
    public void ApplyFontScale()
    {
        var size = AppearanceMetrics.For(_settings.Current.Appearance.FontScale).Scenario;
        foreach (var item in Scenarios) item.FontSize = size;
    }

    public string? ValidateItemInput(string name, string command, string? remark) =>
        ValidateItem(name, command);

    public string? AddItem(string name, string command, string? remark)
    {
        var error = ValidateItem(name, command);
        if (error is not null) return error;
        if (CurrentScenario is not { } scenario) return "当前没有可用的场景";

        var item = new TipItem
        {
            Name = name.Trim(),
            Command = command,
            Remark = string.IsNullOrWhiteSpace(remark) ? null : remark
        };

        _scenarios.AddItem(scenario, item);
        ResetList();
        ShowNotice(NoticeKind.Success, $"已新增条目：{item.Name}");
        return null;
    }

    public string? UpdateItem(TipItem original, string name, string command, string? remark)
    {
        var error = ValidateItem(name, command);
        if (error is not null) return error;
        if (CurrentScenario is not { } scenario) return "当前没有可用的场景";

        var updated = new TipItem
        {
            Id = original.Id,
            Name = name.Trim(),
            Command = command,
            Remark = string.IsNullOrWhiteSpace(remark) ? null : remark,
            Order = original.Order,
            CreatedAt = original.CreatedAt
        };

        _scenarios.UpdateItem(scenario, updated);
        ResetList();
        ShowNotice(NoticeKind.Success, $"已更新条目：{updated.Name}");
        return null;
    }

    public void DeleteItem(TipItem item)
    {
        if (CurrentScenario is not { } scenario) return;

        _scenarios.DeleteItem(scenario, item);
        ResetList();
        ShowNotice(NoticeKind.Informational, $"已删除条目：{item.Name}");
    }

    public async Task CopyItemAsync(TipItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Command))
        {
            ShowNotice(NoticeKind.Warning, "该条目的快捷指令为空");
            return;
        }

        var copied = await _clipboard.TryCopyAsync(item.Command);
        if (!copied)
        {
            ShowNotice(NoticeKind.Warning, "剪贴板被占用，请稍后重试");
            return;
        }

        ShowNotice(NoticeKind.Success, $"已复制：{item.Name}");
        Flash(item);
    }

    /// <summary>滚动翻页：接近底部时追加下一页。</summary>
    public void LoadNextPage()
    {
        if (PagingMode != PagingMode.Scroll) return;
        if (VisibleItems.Count >= TotalCount) return;

        _currentPage++;
        VisibleItems.AddRange(GetPageItems(_currentPage));
        UpdateStatus();
    }

    public void ShowNotice(NoticeKind kind, string message)
    {
        InfoKind = kind;
        InfoMessage = message;
        IsInfoVisible = true;

        _noticeTimer.Stop();
        _noticeTimer.Start();
    }

    [RelayCommand]
    private void PreviousPage() => GoToPage(_currentPage - 1);

    [RelayCommand]
    private void NextPage() => GoToPage(_currentPage + 1);

    private void SelectScenario(ScenarioItemViewModel item)
    {
        if (ReferenceEquals(item, SelectedScenario)) return;
        SelectedScenario = item;
    }

    partial void OnSelectedScenarioChanged(ScenarioItemViewModel? value)
    {
        foreach (var item in Scenarios) item.IsSelected = ReferenceEquals(item, value);

        if (value is not null)
        {
            _settings.Current.State.LastScenarioId = value.Id;
            _settings.RequestSave();
        }

        OnPropertyChanged(nameof(CurrentScenarioName));
        ResetList();
    }

    private void GoToPage(int page)
    {
        if (PagingMode != PagingMode.Button) return;
        if (page < 1 || page > TotalPages || page == _currentPage) return;

        _currentPage = page;
        VisibleItems.ReplaceRange(GetPageItems(page));
        ListReset?.Invoke(this, EventArgs.Empty);
        UpdateStatus();
    }

    private void ResetList()
    {
        _currentPage = 1;
        VisibleItems.ReplaceRange(GetPageItems(1));
        ListReset?.Invoke(this, EventArgs.Empty);
        UpdateStatus();
    }

    private IEnumerable<TipItem> GetPageItems(int page)
    {
        if (CurrentScenario is not { } scenario) return Array.Empty<TipItem>();
        return scenario.Items.Skip((page - 1) * PageSize).Take(PageSize).ToList();
    }

    private void UpdateStatus()
    {
        var total = TotalCount;
        IsButtonPaging = PagingMode == PagingMode.Button;

        if (IsButtonPaging)
        {
            StatusText = $"第 {_currentPage} / {TotalPages} 页 · 共 {total} 条";
        }
        else
        {
            var tail = VisibleItems.Count >= total ? " · 已到底部" : string.Empty;
            StatusText = $"已加载 {VisibleItems.Count} / 共 {total} 条{tail}";
        }

        CanGoPrevious = IsButtonPaging && _currentPage > 1;
        CanGoNext = IsButtonPaging && _currentPage < TotalPages;

        OnPropertyChanged(nameof(IsEmpty));
    }

    private void Flash(TipItem item)
    {
        if (_flashingItem is not null) _flashingItem.IsCopyFlash = false;

        _flashingItem = item;
        item.IsCopyFlash = true;
        _flashTimer.Stop();
        _flashTimer.Start();
    }

    private static string? ValidateItem(string name, string command)
    {
        if (string.IsNullOrWhiteSpace(name)) return "功能名称不能为空";
        if (string.IsNullOrWhiteSpace(command)) return "快捷指令不能为空";
        if (name.Trim().Length > 100) return "功能名称不能超过 100 个字符";
        if (command.Length > 4000) return "快捷指令不能超过 4000 个字符";
        return null;
    }
}


/// <summary>导入写入结果：Error 非空表示未写入。</summary>
public sealed record ImportApplyResult(string? Error, int Added, int Skipped, Scenario? Target);
