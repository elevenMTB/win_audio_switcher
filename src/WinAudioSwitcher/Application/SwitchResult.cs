using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Application;

internal sealed record SwitchResult(
    bool Succeeded,
    string Message,
    AudioEndpoint? Endpoint = null,
    EndpointResolutionReason? Reason = null,
    Exception? Error = null);
