namespace ElevenMTB.WinAudioSwitcher;

internal sealed record AppPaths(
    string DataDirectory,
    string ConfigurationPath,
    string LegacyConfigurationPath,
    string DeviceExportPath,
    string AudioSessionExportPath,
    string LogDirectory)
{
    public static AppPaths Create()
    {
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        var dataDirectory = Path.Combine(localAppData, "WinAudioSwitcher");
        var executableDirectory = Path.GetFullPath(AppContext.BaseDirectory);

        return new AppPaths(
            dataDirectory,
            Path.Combine(executableDirectory, "config.json"),
            Path.Combine(dataDirectory, "config.json"),
            Path.Combine(dataDirectory, "devices.json"),
            Path.Combine(dataDirectory, "audio-sessions.json"),
            Path.Combine(dataDirectory, "logs"));
    }

    public bool MigrateLegacyConfiguration()
    {
        if (File.Exists(ConfigurationPath) ||
            !File.Exists(LegacyConfigurationPath))
        {
            return false;
        }

        var directory = Path.GetDirectoryName(ConfigurationPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.Copy(LegacyConfigurationPath, ConfigurationPath, overwrite: false);
        return true;
    }
}
