namespace ElevenMTB.WinAudioSwitcher.Models;

public enum EndpointResolutionReason
{
    Primary,
    ConfiguredBackup,
    FirstAvailable,
}

public sealed record EndpointResolution(
    AudioEndpoint Endpoint,
    EndpointResolutionReason Reason);
