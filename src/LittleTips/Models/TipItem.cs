using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LittleTips.Models;

/// <summary>条目：功能名称 → 快捷指令（+ 备注）。</summary>
public sealed class TipItem : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string Name { get; set; } = string.Empty;

    public string Command { get; set; } = string.Empty;

    public string? Remark { get; set; }

    public int Order { get; set; }

    public string CreatedAt { get; set; } = DateTimeOffset.Now.ToString("O");

    public string UpdatedAt { get; set; } = DateTimeOffset.Now.ToString("O");

    /// <summary>悬浮提示内容：备注为空时回退为完整快捷指令。</summary>
    [JsonIgnore]
    public string RemarkOrCommand => string.IsNullOrWhiteSpace(Remark) ? Command : Remark;

    private bool _isCopyFlash;

    /// <summary>复制成功后的行高亮状态（仅界面使用，不落盘）。</summary>
    [JsonIgnore]
    public bool IsCopyFlash
    {
        get => _isCopyFlash;
        set => SetProperty(ref _isCopyFlash, value);
    }
}
