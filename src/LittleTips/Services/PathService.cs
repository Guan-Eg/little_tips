namespace LittleTips.Services;

/// <summary>统一提供 %APPDATA%\LittleTips 及其子目录路径。</summary>
public sealed class PathService
{
    public PathService(string? root = null)
    {
        Root = root ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "LittleTips");
    }

    public string Root { get; }

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string ScenariosFile => Path.Combine(Root, "scenarios.json");

    public string BackgroundsDirectory => Path.Combine(Root, "backgrounds");

    public string BackupDirectory => Path.Combine(Root, "backup");

    public string LogsDirectory => Path.Combine(Root, "logs");

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(BackgroundsDirectory);
        Directory.CreateDirectory(BackupDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
