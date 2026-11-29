using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ElevenMTB.WinAudioSwitcher.Configuration;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;

internal sealed class JsonConfigurationService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private readonly string configurationPath;

    public JsonConfigurationService(string configurationPath)
    {
        this.configurationPath = configurationPath;
    }

    public string ConfigurationPath => configurationPath;

    public bool EnsureExists()
    {
        if (File.Exists(configurationPath))
        {
            return false;
        }

        var directory = Path.GetDirectoryName(configurationPath)
            ?? throw new InvalidOperationException("配置文件目录无效。");

        Directory.CreateDirectory(directory);
        var initialConfiguration = new AppConfiguration();
        Save(initialConfiguration);
        return true;
    }

    public AppConfiguration Load()
    {
        var json = File.ReadAllText(configurationPath, Encoding.UTF8);
        var configuration = JsonSerializer.Deserialize<AppConfiguration>(
                json,
                SerializerOptions)
            ?? throw new InvalidDataException("配置文件内容为空。");

        var validationErrors = ConfigurationValidator.Validate(configuration);
        if (validationErrors.Count > 0)
        {
            throw new InvalidDataException(string.Join(
                Environment.NewLine,
                validationErrors));
        }

        return configuration;
    }

    public void Save(AppConfiguration configuration)
    {
        var validationErrors = ConfigurationValidator.Validate(configuration);
        if (validationErrors.Count > 0)
        {
            throw new InvalidDataException(string.Join(
                Environment.NewLine,
                validationErrors));
        }

        var directory = Path.GetDirectoryName(configurationPath)
            ?? throw new InvalidOperationException("配置文件目录无效。");

        Directory.CreateDirectory(directory);
        if (File.Exists(configurationPath))
        {
            File.Copy(
                configurationPath,
                configurationPath + ".bak",
                overwrite: true);
        }

        var temporaryPath = configurationPath + ".tmp";
        var json = JsonSerializer.Serialize(configuration, SerializerOptions);
        File.WriteAllText(
            temporaryPath,
            json + Environment.NewLine,
            new UTF8Encoding(false));
        File.Move(temporaryPath, configurationPath, overwrite: true);
    }
}
