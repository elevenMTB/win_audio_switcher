using ElevenMTB.WinAudioSwitcher.Hotkeys;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Configuration;

public static class ConfigurationValidator
{
    public static IReadOnlyList<string> Validate(AppConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var errors = new List<string>();
        if (configuration.SchemaVersion != 1)
        {
            errors.Add($"不支持配置版本 {configuration.SchemaVersion}，当前只支持版本 1。");
        }

        var registeredHotkeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < configuration.Bindings.Count; index++)
        {
            var binding = configuration.Bindings[index];
            var location = $"bindings[{index}]";

            if (string.IsNullOrWhiteSpace(binding.Name))
            {
                errors.Add($"{location}.name 不能为空。");
            }

            try
            {
                var gesture = HotkeyParser.Parse(binding.Hotkey);
                if (!registeredHotkeys.Add(gesture.DisplayName))
                {
                    errors.Add($"{location}.hotkey 与其他绑定重复：{gesture.DisplayName}。");
                }
            }
            catch (FormatException exception)
            {
                errors.Add($"{location}.hotkey 无效：{exception.Message}");
            }

            if (binding.PrimaryDevice is null || binding.PrimaryDevice.IsEmpty)
            {
                errors.Add($"{location}.primaryDevice 至少需要 id 或 name。");
            }

            if (binding.BackupDevice is null || binding.BackupDevice.IsEmpty)
            {
                errors.Add($"{location}.backupDevice 至少需要 id 或 name。");
            }

            if (binding.PrimaryDevice is not null &&
                binding.BackupDevice is not null &&
                AreSameReference(binding.PrimaryDevice, binding.BackupDevice))
            {
                errors.Add($"{location} 的主设备和备用设备不能相同。");
            }
        }

        return errors;
    }

    private static bool AreSameReference(DeviceReference first, DeviceReference second)
    {
        if (!string.IsNullOrWhiteSpace(first.Id) &&
            !string.IsNullOrWhiteSpace(second.Id))
        {
            return string.Equals(first.Id, second.Id, StringComparison.Ordinal);
        }

        return !string.IsNullOrWhiteSpace(first.Name) &&
               !string.IsNullOrWhiteSpace(second.Name) &&
               string.Equals(first.Name, second.Name, StringComparison.OrdinalIgnoreCase);
    }
}
