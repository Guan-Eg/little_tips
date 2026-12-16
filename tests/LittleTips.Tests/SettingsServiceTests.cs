using System.Text.Json;
using LittleTips.Helpers;
using LittleTips.Models;
using LittleTips.Services;
using Xunit;

namespace LittleTips.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void Load_MissingFile_UsesDefaults()
    {
        using var workspace = new TestWorkspace();
        var service = new SettingsService(workspace.Paths, workspace.Logger);

        service.Load();

        Assert.Equal(ThemeMode.System, service.Current.Appearance.ThemeMode);
        Assert.Equal(720, service.Current.Window.Width);
        Assert.False(File.Exists(workspace.Paths.SettingsFile));
    }

    [Fact]
    public void Load_CorruptFile_ResetsAndBacksUpOriginal()
    {
        using var workspace = new TestWorkspace();
        File.WriteAllText(workspace.Paths.SettingsFile, "{ this is not json");

        var service = new SettingsService(workspace.Paths, workspace.Logger);
        string? warning = null;
        service.Warning += (_, message) => warning = message;

        service.Load();

        Assert.Equal(ThemeMode.System, service.Current.Appearance.ThemeMode);
        Assert.NotNull(warning);
        Assert.Contains("settings.corrupt-", string.Join(string.Empty,
            Directory.GetFiles(workspace.Root, "settings.corrupt-*.json").Select(Path.GetFileName)));
    }

    [Fact]
    public void Load_OldSchemaVersion_BacksUpBeforeMigration()
    {
        using var workspace = new TestWorkspace();
        var legacy = new AppSettings { SchemaVersion = 0 };
        legacy.Appearance.ContentOpacity = 0.5;
        File.WriteAllText(workspace.Paths.SettingsFile, JsonSerializer.Serialize(legacy, JsonDefaults.Options));

        var service = new SettingsService(workspace.Paths, workspace.Logger);
        service.Load();

        Assert.Equal(AppSettings.CurrentSchemaVersion, service.Current.SchemaVersion);
        Assert.Equal(0.5, service.Current.Appearance.ContentOpacity);
        Assert.Single(Directory.GetFiles(workspace.Paths.BackupDirectory, "settings-v0-*.json"));
    }

    [Fact]
    public void SaveNow_WritesFileWithoutLeftoverTemp()
    {
        using var workspace = new TestWorkspace();
        var service = new SettingsService(workspace.Paths, workspace.Logger);
        service.Load();

        service.Current.Appearance.ThemeMode = ThemeMode.Dark;
        service.SaveNow();

        Assert.True(File.Exists(workspace.Paths.SettingsFile));
        Assert.False(File.Exists(workspace.Paths.SettingsFile + ".tmp"));

        var reloaded = new SettingsService(workspace.Paths, workspace.Logger);
        reloaded.Load();
        Assert.Equal(ThemeMode.Dark, reloaded.Current.Appearance.ThemeMode);
    }

    [Fact]
    public void SaveNow_WhenTargetPathIsDirectory_ReportsWarningWithoutThrowing()
    {
        using var workspace = new TestWorkspace();
        Directory.CreateDirectory(workspace.Paths.SettingsFile);

        var service = new SettingsService(workspace.Paths, workspace.Logger);
        string? warning = null;
        service.Warning += (_, message) => warning = message;

        service.SaveNow();

        Assert.NotNull(warning);
    }
}
