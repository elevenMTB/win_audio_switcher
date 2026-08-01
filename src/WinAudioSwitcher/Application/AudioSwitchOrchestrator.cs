using ElevenMTB.WinAudioSwitcher.Audio;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Application;

internal sealed class AudioSwitchOrchestrator
{
    private static readonly ERole[] Roles =
    [
        ERole.Console,
        ERole.Multimedia,
        ERole.Communications,
    ];

    private readonly CoreAudioEndpointCatalog endpointCatalog;
    private readonly PolicyConfigEndpointSetter endpointSetter;
    private readonly EndpointResolver endpointResolver;
    private readonly AppLogger logger;
    private readonly SemaphoreSlim audioOperationLock;

    public AudioSwitchOrchestrator(
        CoreAudioEndpointCatalog endpointCatalog,
        PolicyConfigEndpointSetter endpointSetter,
        EndpointResolver endpointResolver,
        AppLogger logger,
        SemaphoreSlim audioOperationLock)
    {
        this.endpointCatalog = endpointCatalog;
        this.endpointSetter = endpointSetter;
        this.endpointResolver = endpointResolver;
        this.logger = logger;
        this.audioOperationLock = audioOperationLock;
    }

    public async Task<SwitchResult> SwitchAsync(
        HotkeyBinding binding,
        CancellationToken cancellationToken = default)
    {
        await audioOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return await Task.Run(
                () => SwitchCore(binding),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            audioOperationLock.Release();
        }
    }

    private SwitchResult SwitchCore(HotkeyBinding binding)
    {
        Exception? lastError = null;

        for (var attempt = 1; attempt <= 2; attempt++)
        {
            EndpointResolution? resolution = null;

            try
            {
                var endpoints = endpointCatalog.GetActiveRenderEndpoints();
                resolution = endpointResolver.Resolve(binding, endpoints);
                if (resolution is null)
                {
                    const string noDeviceMessage = "当前没有可用的播放设备。";
                    logger.Warning(
                        $"切换“{binding.Name}”失败：{noDeviceMessage}");
                    return new SwitchResult(false, noDeviceMessage);
                }

                ApplyAndVerify(resolution.Endpoint.Id);
                var message = BuildSuccessMessage(resolution);
                logger.Information(
                    $"切换“{binding.Name}”成功；设备=\"{resolution.Endpoint.FriendlyName}\"；" +
                    $"原因={resolution.Reason}；尝试={attempt}。");

                return new SwitchResult(
                    true,
                    message,
                    resolution.Endpoint,
                    resolution.Reason);
            }
            catch (Exception exception) when (
                exception is not OperationCanceledException)
            {
                lastError = exception;
                logger.Error(
                    $"切换“{binding.Name}”第 {attempt} 次尝试失败；" +
                    $"目标=\"{resolution?.Endpoint.FriendlyName ?? "未解析"}\"。",
                    exception);
            }
        }

        return new SwitchResult(
            false,
            $"切换失败：{lastError?.Message ?? "未知错误"}",
            Error: lastError);
    }

    private void ApplyAndVerify(string targetEndpointId)
    {
        var originalEndpoints = Roles.ToDictionary(
            role => role,
            endpointCatalog.GetDefaultRenderEndpointId);

        try
        {
            foreach (var role in Roles)
            {
                endpointSetter.SetDefaultEndpoint(targetEndpointId, role);
            }

            foreach (var role in Roles)
            {
                var actualEndpointId =
                    endpointCatalog.GetDefaultRenderEndpointId(role);

                if (!string.Equals(
                        actualEndpointId,
                        targetEndpointId,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"角色 {role} 切换后验证失败。");
                }
            }
        }
        catch
        {
            RollBack(originalEndpoints);
            throw;
        }
    }

    private void RollBack(IReadOnlyDictionary<ERole, string?> originalEndpoints)
    {
        foreach (var role in Roles)
        {
            if (!originalEndpoints.TryGetValue(role, out var endpointId) ||
                string.IsNullOrWhiteSpace(endpointId))
            {
                continue;
            }

            try
            {
                endpointSetter.SetDefaultEndpoint(endpointId, role);
            }
            catch (Exception exception)
            {
                logger.Error($"恢复角色 {role} 的原播放设备失败。", exception);
            }
        }
    }

    private static string BuildSuccessMessage(EndpointResolution resolution) =>
        resolution.Reason switch
        {
            EndpointResolutionReason.Primary =>
                $"已切换到：{resolution.Endpoint.FriendlyName}",
            EndpointResolutionReason.ConfiguredBackup =>
                $"主设备不可用，已切换到备用设备：{resolution.Endpoint.FriendlyName}",
            EndpointResolutionReason.FirstAvailable =>
                $"主设备和备用设备不可用，已切换到：{resolution.Endpoint.FriendlyName}",
            _ => $"已切换到：{resolution.Endpoint.FriendlyName}",
        };
}
