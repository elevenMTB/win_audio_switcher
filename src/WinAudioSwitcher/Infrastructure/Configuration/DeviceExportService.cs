using System.Text;
using System.Text.Json;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;

internal sealed class DeviceExportService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private readonly CoreAudioEndpointCatalog endpointCatalog;

    public DeviceExportService(CoreAudioEndpointCatalog endpointCatalog)
    {
        this.endpointCatalog = endpointCatalog;
    }

    public string Export(string path)
    {
        var endpoints = endpointCatalog.GetActiveRenderEndpoints()
            .OrderBy(endpoint => endpoint.FriendlyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(endpoint => endpoint.Id, StringComparer.Ordinal)
            .ToArray();

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(endpoints, SerializerOptions);
        File.WriteAllText(
            path,
            json + Environment.NewLine,
            new UTF8Encoding(false));

        return path;
    }
}
