using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

internal sealed class CoreAudioSessionService
{
    private readonly ProcessPathResolver processPathResolver;
    private readonly AppLogger logger;

    public CoreAudioSessionService(
        ProcessPathResolver processPathResolver,
        AppLogger logger)
    {
        this.processPathResolver = processPathResolver;
        this.logger = logger;
    }

    public IReadOnlyList<AudioSessionHandle> EnumerateSessions()
    {
        var result = new List<AudioSessionHandle>();
        using var enumerator = new MMDeviceEnumerator();
        var endpoints = enumerator.EnumerateAudioEndPoints(
            DataFlow.Render,
            NAudio.CoreAudioApi.DeviceState.Active);

        try
        {
            foreach (var endpoint in endpoints)
            {
                using (endpoint)
                {
                    EnumerateEndpointSessions(endpoint, result);
                }
            }

            return result;
        }
        catch
        {
            foreach (var session in result)
            {
                session.Dispose();
            }

            throw;
        }
    }

    private void EnumerateEndpointSessions(
        MMDevice endpoint,
        ICollection<AudioSessionHandle> result)
    {
        var sessions = endpoint.AudioSessionManager.Sessions;
        for (var index = 0; index < sessions.Count; index++)
        {
            AudioSessionControl? session = null;
            try
            {
                session = sessions[index];
                if (session.State == AudioSessionState.AudioSessionStateExpired)
                {
                    session.Dispose();
                    continue;
                }

                var processId = session.GetProcessID;
                result.Add(new AudioSessionHandle(
                    endpoint.ID,
                    endpoint.FriendlyName,
                    session.GetSessionInstanceIdentifier,
                    processId,
                    processPathResolver.TryGetExecutablePath(processId),
                    session.DisplayName,
                    session.State.ToString(),
                    session));
                session = null;
            }
            catch (Exception exception)
            {
                session?.Dispose();
                logger.Error(
                    $"读取音频会话失败；设备=\"{endpoint.FriendlyName}\"；索引={index}。",
                    exception);
                throw new InvalidOperationException(
                    $"无法读取设备“{endpoint.FriendlyName}”的全部音频会话。",
                    exception);
            }
        }
    }
}
