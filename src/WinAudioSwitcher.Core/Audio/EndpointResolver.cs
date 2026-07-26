using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Audio;

public sealed class EndpointResolver
{
    public EndpointResolution? Resolve(
        HotkeyBinding binding,
        IReadOnlyCollection<AudioEndpoint> activeEndpoints)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(activeEndpoints);

        var primary = Find(binding.PrimaryDevice, activeEndpoints);
        if (primary is not null)
        {
            return new EndpointResolution(primary, EndpointResolutionReason.Primary);
        }

        var backup = Find(binding.BackupDevice, activeEndpoints);
        if (backup is not null)
        {
            return new EndpointResolution(backup, EndpointResolutionReason.ConfiguredBackup);
        }

        var firstAvailable = activeEndpoints
            .OrderBy(endpoint => endpoint.FriendlyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(endpoint => endpoint.Id, StringComparer.Ordinal)
            .FirstOrDefault();

        return firstAvailable is null
            ? null
            : new EndpointResolution(firstAvailable, EndpointResolutionReason.FirstAvailable);
    }

    public static AudioEndpoint? Find(
        DeviceReference reference,
        IReadOnlyCollection<AudioEndpoint> endpoints)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(endpoints);

        if (!string.IsNullOrWhiteSpace(reference.Id))
        {
            var byId = endpoints.FirstOrDefault(
                endpoint => string.Equals(endpoint.Id, reference.Id, StringComparison.Ordinal));

            if (byId is not null)
            {
                return byId;
            }
        }

        if (string.IsNullOrWhiteSpace(reference.Name))
        {
            return null;
        }

        var nameMatches = endpoints
            .Where(endpoint => string.Equals(
                endpoint.FriendlyName,
                reference.Name,
                StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToArray();

        return nameMatches.Length == 1 ? nameMatches[0] : null;
    }
}
