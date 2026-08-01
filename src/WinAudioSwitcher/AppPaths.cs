namespace ElevenMTB.WinAudioSwitcher;

internal sealed record AppPaths(
    string DataDirectory,
    string ConfigurationPath,
    string DeviceExportPath,
    string AudioSessionExportPath,
    string LogDirectory)
{
    public static AppPaths Create()
    {
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        var dataDirectory = Path.Combine(localAppData, "WinAudioSwitcher");

        return new AppPaths(
            dataDirectory,
            Path.Combine(dataDirectory, "config.json"),
            Path.Combine(dataDirectory, "devices.json"),
            Path.Combine(dataDirectory, "audio-sessions.json"),
            Path.Combine(dataDirectory, "logs"));
    }
}
