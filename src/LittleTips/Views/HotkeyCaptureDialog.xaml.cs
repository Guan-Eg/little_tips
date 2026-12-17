using LittleTips.Services;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;

namespace LittleTips.Views;

/// <summary>捕获新的全局快捷键组合（修饰键 + 主键）。</summary>
public sealed partial class HotkeyCaptureDialog : ContentDialog
{
    public HotkeyCaptureDialog()
    {
        InitializeComponent();
        Opened += (_, _) => CaptureBox.Focus(FocusState.Programmatic);
    }

    public bool Captured { get; private set; }

    public IReadOnlyList<string> ResultModifiers { get; private set; } = Array.Empty<string>();

    public string ResultKey { get; private set; } = string.Empty;

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        e.Handled = true;

        if (e.Key == VirtualKey.Escape)
        {
            Hide();
            return;
        }

        if (e.Key is VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl
            or VirtualKey.Menu or VirtualKey.LeftMenu or VirtualKey.RightMenu
            or VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift
            or VirtualKey.LeftWindows or VirtualKey.RightWindows)
        {
            HintText.Text = "继续按下主键（字母 / 数字 / F1~F24 / Space 等）";
            return;
        }

        var modifiers = new List<string>();
        if (IsDown(VirtualKey.Control)) modifiers.Add("control");
        if (IsDown(VirtualKey.Menu)) modifiers.Add("alt");
        if (IsDown(VirtualKey.Shift)) modifiers.Add("shift");
        if (IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows)) modifiers.Add("win");

        if (modifiers.Count == 0)
        {
            HintText.Text = "至少需要包含一个修饰键（Ctrl / Alt / Shift）";
            return;
        }

        var keyName = HotkeyService.VirtualKeyToName((uint)e.Key);
        if (keyName is null)
        {
            HintText.Text = "不支持该按键，请换一个组合键";
            return;
        }

        ResultModifiers = modifiers;
        ResultKey = keyName;
        Captured = true;
        Hide();
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
}
