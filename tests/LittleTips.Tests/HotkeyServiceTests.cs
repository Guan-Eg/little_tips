using LittleTips.Services;
using Xunit;

namespace LittleTips.Tests;

public class HotkeyServiceTests
{
    [Fact]
    public void TryParse_DefaultCombo_ParsesModifiersAndSpace()
    {
        var ok = HotkeyService.TryParse(new[] { "control", "alt" }, "space", out var mods, out var vk);

        Assert.True(ok);
        Assert.Equal(0x0002u | 0x0001u, mods);
        Assert.Equal(0x20u, vk);
    }

    [Fact]
    public void TryParse_RequiresModifierAndSupportedKey()
    {
        Assert.False(HotkeyService.TryParse(Array.Empty<string>(), "space", out _, out _));
        Assert.False(HotkeyService.TryParse(new[] { "control" }, "未知键", out _, out _));
        Assert.True(HotkeyService.TryParse(new[] { "ctrl", "shift" }, "j", out var mods, out var vk));
        Assert.Equal(0x0002u | 0x0004u, mods);
        Assert.Equal((uint)'J', vk);
        Assert.True(HotkeyService.TryParse(new[] { "win" }, "f12", out _, out var f12));
        Assert.Equal(0x7Bu, f12);
    }

    [Fact]
    public void Describe_FormatsReadableCombo()
    {
        Assert.Equal("Ctrl+Alt+Space", HotkeyService.Describe(new[] { "control", "alt" }, "space"));
        Assert.Equal("Ctrl+Shift+J", HotkeyService.Describe(new[] { "control", "shift" }, "j"));
        Assert.Equal("Alt+F5", HotkeyService.Describe(new[] { "alt" }, "f5"));
    }

    [Fact]
    public void VirtualKeyToName_MapsCommonKeys()
    {
        Assert.Equal("space", HotkeyService.VirtualKeyToName(0x20));
        Assert.Equal("j", HotkeyService.VirtualKeyToName(0x4A));
        Assert.Equal("7", HotkeyService.VirtualKeyToName(0x37));
        Assert.Equal("f12", HotkeyService.VirtualKeyToName(0x7B));
        Assert.Null(HotkeyService.VirtualKeyToName(0x12)); // 单独 Alt 不可作为主键
    }
}
