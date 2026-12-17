using System.Runtime.InteropServices;
using LittleTips.Interop;

namespace LittleTips.Services;

public interface IHotkeyService : IDisposable
{
    bool IsRegistered { get; }

    /// <summary>尝试注册新的全局快捷键；成功前会先注销旧键，失败时 IsRegistered 为 false 并返回错误文本。</summary>
    bool Register(IReadOnlyList<string> modifiers, string key, out string? error);

    void Unregister();
}

/// <summary>
/// 全局快捷键：主窗口 HWND + SetWindowSubclass 接收 WM_HOTKEY，窗口隐藏后仍然有效。
/// </summary>
public sealed class HotkeyService : IHotkeyService
{
    public const int HotkeyId = 0x4C54;
    private const int SubclassId = 2;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private readonly IntPtr _hwnd;
    private readonly Action _onHotkey;
    private readonly Logger _logger;
    private readonly NativeMethods.SubclassProc _subclassProc;
    private bool _subclassed;
    private bool _disposed;

    private uint _registeredModifiers;
    private uint _registeredVk;

    public HotkeyService(IntPtr hwnd, Action onHotkey, Logger logger)
    {
        _hwnd = hwnd;
        _onHotkey = onHotkey;
        _logger = logger;
        _subclassProc = OnWindowMessage;
        _subclassed = NativeMethods.SetWindowSubclass(_hwnd, _subclassProc, (UIntPtr)SubclassId, IntPtr.Zero);
    }

    public bool IsRegistered { get; private set; }

    public bool Register(IReadOnlyList<string> modifiers, string key, out string? error)
    {
        if (!TryParse(modifiers, key, out var mods, out var vk))
        {
            Unregister();
            error = "快捷键格式无效，请重新录制";
            _logger.Warn("Hotkey", $"无效快捷键组合：{string.Join("+", modifiers)}+{key}");
            return false;
        }

        // 已是当前注册的组合键：直接视为成功，避免每次改设置都重复注销/注册
        if (IsRegistered && _registeredModifiers == mods && _registeredVk == vk)
        {
            error = null;
            return true;
        }

        Unregister();

        if (!NativeMethods.RegisterHotKey(_hwnd, HotkeyId, mods | ModNoRepeat, vk))
        {
            var code = Marshal.GetLastWin32Error();
            error = code == ErrorHotkeyAlreadyRegistered
                ? $"快捷键 {Describe(modifiers, key)} 已被其他程序占用"
                : $"快捷键注册失败（错误码 {code}）";
            _logger.Warn("Hotkey", $"注册失败 {Describe(modifiers, key)} code={code}");
            return false;
        }

        IsRegistered = true;
        _registeredModifiers = mods;
        _registeredVk = vk;
        error = null;
        _logger.Info("Hotkey", $"已注册全局快捷键 {Describe(modifiers, key)}");
        return true;
    }

    public void Unregister()
    {
        if (!IsRegistered) return;

        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        IsRegistered = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Unregister();
        if (_subclassed)
        {
            NativeMethods.RemoveWindowSubclass(_hwnd, _subclassProc, (UIntPtr)SubclassId);
            _subclassed = false;
        }
    }

    private IntPtr OnWindowMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, IntPtr refData)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt64() == HotkeyId)
        {
            try
            {
                _onHotkey();
            }
            catch (Exception ex)
            {
                _logger.Error("Hotkey", "处理快捷键回调失败", ex);
            }

            return IntPtr.Zero;
        }

        return NativeMethods.DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    /// <summary>修饰键名称 → Win32 MOD_*；未知项忽略。</summary>
    public static uint ParseModifiers(IEnumerable<string>? modifiers)
    {
        uint mods = 0;
        if (modifiers is null) return mods;

        foreach (var raw in modifiers)
        {
            switch (raw?.Trim().ToLowerInvariant())
            {
                case "control":
                case "ctrl":
                    mods |= ModControl;
                    break;
                case "alt":
                    mods |= ModAlt;
                    break;
                case "shift":
                    mods |= ModShift;
                    break;
                case "win":
                case "windows":
                    mods |= ModWin;
                    break;
            }
        }

        return mods;
    }

    /// <summary>校验并解析组合键：至少一个修饰键 + 一个受支持的主键。</summary>
    public static bool TryParse(IReadOnlyList<string>? modifiers, string? key, out uint mods, out uint vk)
    {
        mods = ParseModifiers(modifiers);
        vk = 0;

        if (mods == 0 || string.IsNullOrWhiteSpace(key)) return false;
        if (!KeyNameToVirtualKey.TryGetValue(key.Trim().ToLowerInvariant(), out vk)) return false;
        return vk != 0;
    }

    public static string Describe(IReadOnlyList<string>? modifiers, string? key)
    {
        var parts = new List<string>();
        if (modifiers is not null)
        {
            foreach (var raw in modifiers)
            {
                var display = raw?.Trim().ToLowerInvariant() switch
                {
                    "control" or "ctrl" => "Ctrl",
                    "alt" => "Alt",
                    "shift" => "Shift",
                    "win" or "windows" => "Win",
                    _ => null
                };
                if (display is not null && !parts.Contains(display)) parts.Add(display);
            }
        }

        var keyDisplay = VirtualKeyToName((string?)key?.Trim().ToLowerInvariant(), out var label) ? label : key ?? string.Empty;
        parts.Add(keyDisplay);
        return string.Join("+", parts);
    }

    private static bool VirtualKeyToName(string? key, out string label)
    {
        if (key is null)
        {
            label = string.Empty;
            return false;
        }

        var known = new Dictionary<uint, string>
        {
            [0x20] = "Space", [0x09] = "Tab", [0x0D] = "Enter", [0x1B] = "Esc", [0x08] = "Backspace",
            [0x2E] = "Delete", [0x2D] = "Insert", [0x24] = "Home", [0x23] = "End", [0x21] = "PageUp",
            [0x22] = "PageDown", [0x26] = "Up", [0x28] = "Down", [0x25] = "Left", [0x27] = "Right"
        };

        if (KeyNameToVirtualKey.TryGetValue(key, out var vk) && known.TryGetValue(vk, out var name))
        {
            label = name;
            return true;
        }

        if (KeyNameToVirtualKey.TryGetValue(key, out vk) && vk is >= 0x41 and <= 0x5A or >= 0x30 and <= 0x39)
        {
            label = key.ToUpperInvariant();
            return true;
        }

        if (key.Length >= 2 && key[0] == 'f' && int.TryParse(key[1..], out var fn) && fn is >= 1 and <= 24)
        {
            label = $"F{fn}";
            return true;
        }

        label = key.ToUpperInvariant();
        return key.Length > 0;
    }

    /// <summary>受支持的主键名称（小写）→ Win32 虚拟键码。</summary>
    public static readonly IReadOnlyDictionary<string, uint> KeyNameToVirtualKey = BuildKeyMap();

    private static Dictionary<string, uint> BuildKeyMap()
    {
        var map = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            ["space"] = 0x20,
            ["tab"] = 0x09,
            ["enter"] = 0x0D,
            ["return"] = 0x0D,
            ["esc"] = 0x1B,
            ["escape"] = 0x1B,
            ["backspace"] = 0x08,
            ["delete"] = 0x2E,
            ["del"] = 0x2E,
            ["insert"] = 0x2D,
            ["ins"] = 0x2D,
            ["home"] = 0x24,
            ["end"] = 0x23,
            ["pageup"] = 0x21,
            ["pgup"] = 0x21,
            ["pagedown"] = 0x22,
            ["pgdn"] = 0x22,
            ["up"] = 0x26,
            ["down"] = 0x28,
            ["left"] = 0x25,
            ["right"] = 0x27
        };

        for (var c = 'a'; c <= 'z'; c++) map[c.ToString()] = (uint)char.ToUpperInvariant(c);
        for (var c = '0'; c <= '9'; c++) map[c.ToString()] = c;

        for (var i = 1; i <= 24; i++) map[$"f{i}"] = (uint)(0x6F + i);

        return map;
    }

    /// <summary>把捕获到的虚拟键码转为主键名称；不受支持返回 null。</summary>
    public static string? VirtualKeyToName(uint vk)
    {
        if (vk is >= 0x41 and <= 0x5A) return ((char)vk).ToString().ToLowerInvariant();
        if (vk is >= 0x30 and <= 0x39) return ((char)vk).ToString();
        if (vk is >= 0x70 and <= 0x87) return $"f{vk - 0x6F}";

        return vk switch
        {
            0x20 => "space",
            0x09 => "tab",
            0x0D => "enter",
            0x1B => "esc",
            0x08 => "backspace",
            0x2E => "delete",
            0x2D => "insert",
            0x24 => "home",
            0x23 => "end",
            0x21 => "pageup",
            0x22 => "pagedown",
            0x26 => "up",
            0x28 => "down",
            0x25 => "left",
            0x27 => "right",
            _ => null
        };
    }
}
