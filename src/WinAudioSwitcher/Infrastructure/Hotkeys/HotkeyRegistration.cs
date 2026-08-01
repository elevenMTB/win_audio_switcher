using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Hotkeys;

internal sealed record HotkeyRegistration(
    string Name,
    string Hotkey,
    HotkeyBinding? DeviceBinding = null,
    ProcessMuteBinding? ProcessBinding = null);
