namespace ElevenMTB.WinAudioSwitcher.Models;

public sealed record HotkeyBinding
{
    public required string Name { get; init; }

    public required string Hotkey { get; init; }

    public required DeviceReference PrimaryDevice { get; init; }

    public required DeviceReference BackupDevice { get; init; }
}
