namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

internal sealed class PolicyConfigEndpointSetter
{
    public void SetDefaultEndpoint(string endpointId, ERole role)
    {
        IPolicyConfig? policyConfig = null;

        try
        {
            policyConfig = ComUtilities.CreateInstance<IPolicyConfig>(
                CoreAudioNativeMethods.PolicyConfigClientClassId);

            ComUtilities.ThrowIfFailed(
                policyConfig.SetDefaultEndpoint(endpointId, role),
                $"设置默认播放设备角色 {role}");
        }
        finally
        {
            ComUtilities.Release(policyConfig);
        }
    }
}
