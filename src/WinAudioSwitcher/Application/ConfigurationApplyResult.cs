using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Application;

internal sealed record ConfigurationApplyResult(
    bool Succeeded,
    AppConfiguration Configuration,
    IReadOnlyList<string> Errors)
{
    public static ConfigurationApplyResult Ok(AppConfiguration configuration) =>
        new(true, configuration, []);

    public static ConfigurationApplyResult Failed(
        AppConfiguration configuration,
        IReadOnlyList<string> errors) =>
        new(false, configuration, errors);
}
