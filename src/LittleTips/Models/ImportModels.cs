namespace LittleTips.Models;

/// <summary>导入过程中产生的问题（行级错误 / 警告），致命错误通过 ImportException 抛出。</summary>
public sealed class ImportIssue
{
    public string Code { get; init; } = string.Empty;

    /// <summary>已带位置前缀的可读说明，例如「第 18 行：缺少快捷指令，已跳过」。</summary>
    public string Message { get; init; } = string.Empty;

    public bool IsWarning { get; init; }
}

/// <summary>解析结果预览：解析出的条目 + 行级问题，尚未写入任何数据。</summary>
public sealed class ImportPreview
{
    public List<TipItem> Items { get; } = new();

    public List<ImportIssue> Issues { get; } = new();

    /// <summary>行级失败数量（跳过未导入的行）。</summary>
    public int FailedRows { get; set; }

    /// <summary>JSON 结构 B 中附带的建议场景名（仅作建议，不自动创建）。</summary>
    public string? SuggestedScenarioName { get; set; }

    public int WarningCount => Issues.Count(i => i.IsWarning);

    public int RowErrorCount => Issues.Count(i => !i.IsWarning);
}
