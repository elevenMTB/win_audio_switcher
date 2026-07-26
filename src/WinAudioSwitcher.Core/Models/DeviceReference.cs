namespace ElevenMTB.WinAudioSwitcher.Models;

public sealed record DeviceReference
{
    public string? Id { get; init; }

    public string? Name { get; init; }

    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Id) &&
        string.IsNullOrWhiteSpace(Name);
}
