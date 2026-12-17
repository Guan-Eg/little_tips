using Microsoft.Win32;

namespace LittleTips.Services;

public interface IAutoStartService
{
    string ExePath { get; }

    /// <summary>注册表当前值是否指向正在运行的这个 exe。</summary>
    bool IsEnabled();

    bool Enable(out string? error);

    bool Disable(out string? error);
}

/// <summary>开机自启：写入 HKCU\Software\Microsoft\Windows\CurrentVersion\Run 的 LittleTips 值。</summary>
public sealed class AutoStartService : IAutoStartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "LittleTips";

    private readonly Logger _logger;

    public AutoStartService(Logger logger)
    {
        _logger = logger;
    }

    public string ExePath =>
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "LittleTips.exe");

    public bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            var raw = key?.GetValue(ValueName) as string;
            return string.Equals(raw?.Trim().Trim('"'), ExePath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            _logger.Warn("AutoStart", $"读取自启注册表失败：{ex.Message}");
            return false;
        }
    }

    public bool Enable(out string? error)
    {
        if (IsEnabled())
        {
            error = null;
            return true;
        }

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            key.SetValue(ValueName, $"\"{ExePath}\"", RegistryValueKind.String);
            error = null;
            _logger.Info("AutoStart", "已开启开机自启");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error("AutoStart", "写入自启注册表失败", ex);
            error = $"开机自启设置失败：{ex.Message}";
            return false;
        }
    }

    public bool Disable(out string? error)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            var hadValue = key?.GetValue(ValueName) is not null;
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
            error = null;
            if (hadValue) _logger.Info("AutoStart", "已关闭开机自启");
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error("AutoStart", "移除自启注册表失败", ex);
            error = $"关闭开机自启失败：{ex.Message}";
            return false;
        }
    }
}
