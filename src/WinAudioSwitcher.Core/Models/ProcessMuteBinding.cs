namespace ElevenMTB.WinAudioSwitcher.Models;

public sealed record ProcessMuteBinding
{
    public string Name { get; init; } = string.Empty;

    public string Hotkey { get; init; } = string.Empty;

    public string ExecutablePath { get; init; } = string.Empty;

    public bool MatchAllInstances { get; init; } = true;

    public bool RestoreOnExit { get; init; } = true;
}
