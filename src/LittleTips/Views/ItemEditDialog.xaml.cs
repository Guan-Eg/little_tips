using LittleTips.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LittleTips.Views;

public sealed partial class ItemEditDialog : ContentDialog
{
    public ItemEditDialog()
    {
        InitializeComponent();
        PrimaryButtonClick += OnPrimaryButtonClick;
    }

    /// <summary>校验函数：返回错误文本表示不通过，返回 null 表示通过。</summary>
    public Func<string, string, string?, string?>? Validate { get; set; }

    public string ItemName => NameBox.Text.Trim();

    public string ItemCommand => CommandBox.Text;

    public string? ItemRemark => string.IsNullOrWhiteSpace(RemarkBox.Text) ? null : RemarkBox.Text;

    public void Load(TipItem? item, string? scenarioName = null)
    {
        var action = item is null ? "新增条目" : "编辑条目";
        Title = string.IsNullOrWhiteSpace(scenarioName) ? action : $"{action} · {scenarioName}";
        NameBox.Text = item?.Name ?? string.Empty;
        CommandBox.Text = item?.Command ?? string.Empty;
        RemarkBox.Text = item?.Remark ?? string.Empty;
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var error = Validate?.Invoke(ItemName, ItemCommand, ItemRemark);
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        ErrorText.Visibility = Visibility.Collapsed;
    }
}
