using NAudio.CoreAudioApi;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

internal sealed class AudioSessionHandle : IDisposable
{
    private readonly AudioSessionControl session;

    public AudioSessionHandle(
        string endpointId,
        string endpointName,
        string sessionInstanceId,
        uint processId,
        string? executablePath,
        string displayName,
        string state,
        AudioSessionControl session)
    {
        EndpointId = endpointId;
        EndpointName = endpointName;
        SessionInstanceId = sessionInstanceId;
        ProcessId = processId;
        ExecutablePath = executablePath;
        DisplayName = displayName;
        State = state;
        this.session = session;
    }

    public string EndpointId { get; }

    public string EndpointName { get; }

    public string SessionInstanceId { get; }

    public string SessionKey => $"{EndpointId}|{SessionInstanceId}";

    public uint ProcessId { get; }

    public string? ExecutablePath { get; }

    public string DisplayName { get; }

    public string State { get; }

    public float Volume
    {
        get => session.SimpleAudioVolume.Volume;
        set => session.SimpleAudioVolume.Volume = value;
    }

    public bool Mute
    {
        get => session.SimpleAudioVolume.Mute;
        set => session.SimpleAudioVolume.Mute = value;
    }

    public void Dispose() => session.Dispose();
}
