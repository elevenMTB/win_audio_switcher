using System.Text;
using System.Text.Json;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;

internal sealed class AudioSessionExportService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly CoreAudioSessionService sessionService;

    public AudioSessionExportService(CoreAudioSessionService sessionService)
    {
        this.sessionService = sessionService;
    }

    public string Export(string path)
    {
        var sessions = sessionService.EnumerateSessions();
        try
        {
            var export = sessions
                .Select(session => new ExportedAudioSession(
                    session.EndpointId,
                    session.EndpointName,
                    session.SessionInstanceId,
                    session.ProcessId,
                    session.ExecutablePath,
                    session.DisplayName,
                    session.State,
                    session.Volume,
                    session.Mute))
                .OrderBy(session => session.ExecutablePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(session => session.EndpointName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(session => session.SessionInstanceId, StringComparer.Ordinal)
                .ToArray();

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(export, SerializerOptions);
            File.WriteAllText(
                path,
                json + Environment.NewLine,
                new UTF8Encoding(false));
            return path;
        }
        finally
        {
            foreach (var session in sessions)
            {
                session.Dispose();
            }
        }
    }

    private sealed record ExportedAudioSession(
        string EndpointId,
        string EndpointName,
        string SessionInstanceId,
        uint ProcessId,
        string? ExecutablePath,
        string DisplayName,
        string State,
        float Volume,
        bool Muted);
}
