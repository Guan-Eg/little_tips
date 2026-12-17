using LittleTips.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LittleTips.Views;

/// <summary>导入前预览与目标场景选择：确认后才一次性写入。</summary>
public sealed partial class ImportDialog : ContentDialog
{
    public ImportDialog()
    {
        InitializeComponent();
        PrimaryButtonClick += OnPrimaryButtonClick;
    }

    public Func<string, string?>? ValidateNewName { get; set; }

    public bool UseNewScenario => NewRadio.IsChecked == true;

    public string NewScenarioName => NewNameBox.Text.Trim();

    public void Initialize(ImportPreview preview, string currentScenarioName, Func<string, string?> validateNewName)
    {
        ValidateNewName = validateNewName;

        FileText.Text = $"来自文件共解析到 {preview.Items.Count} 条可导入条目。";

        var parts = new List<string> { $"有效 {preview.Items.Count} 条" };
        if (preview.FailedRows > 0) parts.Add($"失败 {preview.FailedRows} 行");
        if (preview.WarningCount > 0) parts.Add($"警告 {preview.WarningCount} 条");
        SummaryText.Text = string.Join("，", parts) + "。确认后将追加到目标场景（重复指令自动跳过）。";

        if (preview.Issues.Count > 0)
        {
            const int maxLines = 30;
            var lines = preview.Issues.Take(maxLines).Select(i => i.Message).ToList();
            if (preview.Issues.Count > maxLines)
                lines.Add($"… 其余 {preview.Issues.Count - maxLines} 条问题已省略");
            IssuesText.Text = string.Join("\n", lines);
            IssuesScroll.Visibility = Visibility.Visible;
        }

        CurrentRadio.Content = $"导入到当前场景「{(string.IsNullOrEmpty(currentScenarioName) ? "未选择" : currentScenarioName)}」";
        CurrentRadio.IsEnabled = !string.IsNullOrEmpty(currentScenarioName);

        if (!string.IsNullOrEmpty(preview.SuggestedScenarioName))
        {
            NewNameBox.Text = preview.SuggestedScenarioName;
            NewRadio.IsChecked = true;
        }
        else
        {
            CurrentRadio.IsChecked = true;
        }

        UpdateTargetFields();
    }

    private void OnTargetChanged(object sender, RoutedEventArgs e) => UpdateTargetFields();

    private void UpdateTargetFields()
    {
        if (NewNameBox is null) return;
        NewNameBox.IsEnabled = NewRadio.IsChecked == true;
        if (NewRadio.IsChecked == true) NewNameBox.Focus(FocusState.Programmatic);
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!UseNewScenario) return;

        var error = ValidateNewName?.Invoke(NewScenarioName);
        if (error is not null)
        {
            ErrorText.Text = error;
            ErrorText.Visibility = Visibility.Visible;
            args.Cancel = true;
        }
    }
}
