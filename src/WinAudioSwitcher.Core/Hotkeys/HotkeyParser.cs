using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Hotkeys;

public static class HotkeyParser
{
    private const uint VirtualKeyF1 = 0x70;
    private const uint VirtualKeyF12 = 0x7B;
    private const uint VirtualKeyF24 = 0x87;

    public static HotkeyGesture Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException("快捷键不能为空。");
        }

        var parts = value
            .Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 2)
        {
            throw new FormatException($"快捷键“{value}”必须包含至少一个修饰键。");
        }

        var modifiers = HotkeyModifiers.NoRepeat;
        for (var index = 0; index < parts.Length - 1; index++)
        {
            modifiers |= ParseModifier(parts[index]);
        }

        if ((modifiers & ~HotkeyModifiers.NoRepeat) == HotkeyModifiers.None)
        {
            throw new FormatException($"快捷键“{value}”必须包含 Ctrl、Alt、Shift 或 Win。");
        }

        var virtualKey = ParseKey(parts[^1]);
        if (virtualKey == VirtualKeyF12)
        {
            throw new FormatException("F12 由 Windows 调试器保留，不能注册为全局快捷键。");
        }

        var displayModifiers = new List<string>();
        if (modifiers.HasFlag(HotkeyModifiers.Control))
        {
            displayModifiers.Add("Ctrl");
        }

        if (modifiers.HasFlag(HotkeyModifiers.Alt))
        {
            displayModifiers.Add("Alt");
        }

        if (modifiers.HasFlag(HotkeyModifiers.Shift))
        {
            displayModifiers.Add("Shift");
        }

        if (modifiers.HasFlag(HotkeyModifiers.Win))
        {
            displayModifiers.Add("Win");
        }

        displayModifiers.Add(NormalizeKeyName(parts[^1]));
        return new HotkeyGesture(modifiers, virtualKey, string.Join('+', displayModifiers));
    }

    private static HotkeyModifiers ParseModifier(string value) =>
        value.Trim().ToUpperInvariant() switch
        {
            "CTRL" or "CONTROL" => HotkeyModifiers.Control,
            "ALT" => HotkeyModifiers.Alt,
            "SHIFT" => HotkeyModifiers.Shift,
            "WIN" or "WINDOWS" => HotkeyModifiers.Win,
            _ => throw new FormatException($"未知快捷键修饰键：“{value}”。"),
        };

    private static uint ParseKey(string value)
    {
        var normalized = value.Trim().ToUpperInvariant();

        if (normalized.Length == 1)
        {
            var character = normalized[0];
            if (character is >= 'A' and <= 'Z')
            {
                return character;
            }

            if (character is >= '0' and <= '9')
            {
                return character;
            }
        }

        if (normalized.StartsWith('F') &&
            int.TryParse(normalized.AsSpan(1), out var functionKey) &&
            functionKey is >= 1 and <= 24)
        {
            return VirtualKeyF1 + (uint)(functionKey - 1);
        }

        return normalized switch
        {
            "SPACE" => 0x20,
            "PAGEUP" => 0x21,
            "PAGEDOWN" => 0x22,
            "END" => 0x23,
            "HOME" => 0x24,
            "LEFT" => 0x25,
            "UP" => 0x26,
            "RIGHT" => 0x27,
            "DOWN" => 0x28,
            "INSERT" => 0x2D,
            "DELETE" => 0x2E,
            _ => throw new FormatException($"不支持快捷键按键：“{value}”。"),
        };
    }

    private static string NormalizeKeyName(string value)
    {
        var normalized = value.Trim().ToUpperInvariant();
        return normalized switch
        {
            "PAGEUP" => "PageUp",
            "PAGEDOWN" => "PageDown",
            "INSERT" => "Insert",
            "DELETE" => "Delete",
            "SPACE" => "Space",
            "LEFT" => "Left",
            "UP" => "Up",
            "RIGHT" => "Right",
            "DOWN" => "Down",
            "HOME" => "Home",
            "END" => "End",
            _ when normalized[0] == 'F' => normalized,
            _ => normalized,
        };
    }
}
