using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Configuration;

public sealed class ConfigurationDraft
{
    public bool StartWithWindows { get; set; }

    public bool ShowSuccessNotifications { get; set; } = true;

    public List<HotkeyBindingDraft> Bindings { get; } = [];

    public List<ProcessMuteBindingDraft> ProcessBindings { get; } = [];

    public static ConfigurationDraft FromConfiguration(
        AppConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var draft = new ConfigurationDraft
        {
            StartWithWindows = configuration.StartWithWindows,
            ShowSuccessNotifications = configuration.ShowSuccessNotifications,
        };

        foreach (var binding in configuration.Bindings)
        {
            draft.Bindings.Add(new HotkeyBindingDraft
            {
                Name = binding.Name,
                Hotkey = binding.Hotkey,
                PrimaryDevice = binding.PrimaryDevice,
                BackupDevice = binding.BackupDevice,
            });
        }

        foreach (var binding in configuration.ProcessBindings)
        {
            draft.ProcessBindings.Add(new ProcessMuteBindingDraft
            {
                Name = binding.Name,
                Hotkey = binding.Hotkey,
                ExecutablePath = binding.ExecutablePath,
                RestoreOnExit = binding.RestoreOnExit,
            });
        }

        return draft;
    }

    public AppConfiguration ToConfiguration() =>
        new()
        {
            SchemaVersion = 2,
            StartWithWindows = StartWithWindows,
            ShowSuccessNotifications = ShowSuccessNotifications,
            Bindings = Bindings
                .Select(binding => new HotkeyBinding
                {
                    Name = binding.Name,
                    Hotkey = binding.Hotkey,
                    PrimaryDevice = binding.PrimaryDevice,
                    BackupDevice = binding.BackupDevice,
                })
                .ToArray(),
            ProcessBindings = ProcessBindings
                .Select(binding => new ProcessMuteBinding
                {
                    Name = binding.Name,
                    Hotkey = binding.Hotkey,
                    ExecutablePath = binding.ExecutablePath,
                    MatchAllInstances = true,
                    RestoreOnExit = binding.RestoreOnExit,
                })
                .ToArray(),
        };
}

public sealed class HotkeyBindingDraft
{
    public string Name { get; set; } = string.Empty;

    public string Hotkey { get; set; } = string.Empty;

    public DeviceReference PrimaryDevice { get; set; } = new();

    public DeviceReference BackupDevice { get; set; } = new();
}

public sealed class ProcessMuteBindingDraft
{
    public string Name { get; set; } = string.Empty;

    public string Hotkey { get; set; } = string.Empty;

    public string ExecutablePath { get; set; } = string.Empty;

    public bool RestoreOnExit { get; set; } = true;
}
