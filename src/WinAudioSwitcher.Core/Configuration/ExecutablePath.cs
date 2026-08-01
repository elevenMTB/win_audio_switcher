namespace ElevenMTB.WinAudioSwitcher.Configuration;

public static class ExecutablePath
{
    public static bool IsValidConfiguredPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            !path.Trim().EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var expanded = Environment.ExpandEnvironmentVariables(path.Trim());
        return IsDriveRooted(expanded) ||
               expanded.StartsWith(@"\\", StringComparison.Ordinal) ||
               IsEnvironmentVariableRooted(path.Trim());
    }

    public static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var expanded = Environment.ExpandEnvironmentVariables(path.Trim())
            .Replace('/', '\\');

        while (expanded.Length > 3 && expanded.EndsWith('\\'))
        {
            expanded = expanded[..^1];
        }

        return expanded.ToUpperInvariant();
    }

    private static bool IsDriveRooted(string path) =>
        path.Length >= 3 &&
        char.IsAsciiLetter(path[0]) &&
        path[1] == ':' &&
        (path[2] == '\\' || path[2] == '/');

    private static bool IsEnvironmentVariableRooted(string path)
    {
        if (!path.StartsWith('%'))
        {
            return false;
        }

        var closingPercent = path.IndexOf('%', 1);
        return closingPercent > 1 &&
               path.Length > closingPercent + 1 &&
               (path[closingPercent + 1] == '\\' || path[closingPercent + 1] == '/');
    }
}
