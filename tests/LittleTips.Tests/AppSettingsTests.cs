using System.Text.Json;
using LittleTips.Helpers;
using LittleTips.Models;
using Xunit;

namespace LittleTips.Tests;

public class AppSettingsTests
{
    [Fact]
    public void Normalize_ClampsOutOfRangeValues()
    {
        var settings = new AppSettings();
        settings.Appearance.ContentOpacity = 5;
        settings.Appearance.MaskOpacity = -1;
        settings.Window.Width = 100;
        settings.Window.Height = 10;
        settings.Behavior.PageSize = 33;

        settings.Normalize();

        Assert.Equal(1.0, settings.Appearance.ContentOpacity);
        Assert.Equal(0.0, settings.Appearance.MaskOpacity);
        Assert.Equal(settings.Window.MinWidth, settings.Window.Width);
        Assert.Equal(settings.Window.MinHeight, settings.Window.Height);
        Assert.Equal(20, settings.Behavior.PageSize);
    }

    [Fact]
    public void Normalize_ClampsLowerBoundOfOpacity()
    {
        var settings = new AppSettings();
        settings.Appearance.ContentOpacity = 0.05;
        settings.Appearance.MaskOpacity = 0.95;

        settings.Normalize();

        Assert.Equal(0.3, settings.Appearance.ContentOpacity);
        Assert.Equal(0.9, settings.Appearance.MaskOpacity);
    }

    [Fact]
    public void Normalize_FillsMissingSections()
    {
        var json = """{"schemaVersion":1}""";
        var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonDefaults.Options)!;

        settings.Normalize();

        Assert.NotNull(settings.Appearance);
        Assert.NotNull(settings.Window);
        Assert.NotNull(settings.Behavior);
        Assert.NotNull(settings.Hotkey);
        Assert.NotNull(settings.State);
        Assert.Equal(ThemeMode.System, settings.Appearance.ThemeMode);
        Assert.True(settings.Window.AlwaysOnTop);
    }

    [Fact]
    public void Normalize_FontScaleAndTextColor()
    {
        var settings = new AppSettings();
        settings.Appearance.FontScale = (FontScale)99;
        settings.Appearance.TextColor = "  #a1b2c3 ";
        settings.Normalize();
        Assert.Equal(FontScale.Medium, settings.Appearance.FontScale);
        Assert.Equal("#A1B2C3", settings.Appearance.TextColor);

        settings.Appearance.TextColor = "red";
        settings.Normalize();
        Assert.Null(settings.Appearance.TextColor);

        settings.Appearance.TextColor = "   ";
        settings.Normalize();
        Assert.Null(settings.Appearance.TextColor);
    }

    [Fact]
    public void JsonRoundTrip_WritesCamelCaseAndEnumNames()
    {
        var settings = new AppSettings();
        settings.Appearance.ThemeMode = ThemeMode.Dark;
        settings.Behavior.PagingMode = PagingMode.Button;
        settings.Normalize();

        var json = JsonSerializer.Serialize(settings, JsonDefaults.Options);

        Assert.Contains("\"themeMode\": \"dark\"", json);
        Assert.Contains("\"pagingMode\": \"button\"", json);

        var restored = JsonSerializer.Deserialize<AppSettings>(json, JsonDefaults.Options)!;
        Assert.Equal(ThemeMode.Dark, restored.Appearance.ThemeMode);
        Assert.Equal(PagingMode.Button, restored.Behavior.PagingMode);
    }
}
