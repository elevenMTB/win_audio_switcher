namespace ElevenMTB.WinAudioSwitcher.Models;

public sealed record AppConfiguration
{
    public int SchemaVersion { get; init; } = 2;

    public bool StartWithWindows { get; init; }

    public bool ShowSuccessNotifications { get; init; } = true;

    public IReadOnlyList<HotkeyBinding> Bindings { get; init; } = [];

    public IReadOnlyList<ProcessMuteBinding> ProcessBindings { get; init; } = [];
}
