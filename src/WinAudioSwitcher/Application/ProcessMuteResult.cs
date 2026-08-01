namespace ElevenMTB.WinAudioSwitcher.Application;

internal sealed record ProcessMuteResult(
    bool Succeeded,
    bool IsMuted,
    string Message,
    int AffectedSessionCount = 0,
    Exception? Error = null);
