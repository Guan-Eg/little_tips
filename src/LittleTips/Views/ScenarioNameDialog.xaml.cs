using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LittleTips.Views;

public sealed partial class ScenarioNameDialog : ContentDialog
{
    public ScenarioNameDialog()
    {
        InitializeComponent();
        PrimaryButtonClick += OnPrimaryButtonClick;
    }

    /// <summary>校验函数：返回错误文本表示不通过，返回 null 表示通过。</summary>
    public Func<string, string?>? Validate { get; set; }

    public string ResultName { get; private set; } = string.Empty;

    /// <summary>配置对话框文案与初始值（新建 / 重命名复用）。</summary>
    public void Configure(string title, string primaryButtonText, string initialName)
    {
        Title = title;
        PrimaryButtonText = primaryButtonText;
        NameBox.Text = initialName;
        Loaded += (_, _) =>
        {
            NameBox.Focus(FocusState.Programmatic);
            NameBox.SelectAll();
        };
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var error = Validate?.Invoke(NameBox.Text);
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
            return;
        }

        ErrorText.Visibility = Visibility.Collapsed;
        ResultName = NameBox.Text.Trim();
    }
}
