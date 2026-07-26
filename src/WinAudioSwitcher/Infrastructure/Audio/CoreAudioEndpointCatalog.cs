using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

internal sealed class CoreAudioEndpointCatalog
{
    public IReadOnlyList<AudioEndpoint> GetActiveRenderEndpoints()
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDeviceCollection? collection = null;

        try
        {
            enumerator = CreateEnumerator();
            ComUtilities.ThrowIfFailed(
                enumerator.EnumAudioEndpoints(
                    EDataFlow.Render,
                    DeviceState.Active,
                    out collection),
                "枚举播放设备");

            ComUtilities.ThrowIfFailed(collection.GetCount(out var count), "读取播放设备数量");
            var endpoints = new List<AudioEndpoint>((int)count);

            for (uint index = 0; index < count; index++)
            {
                IMMDevice? device = null;
                try
                {
                    ComUtilities.ThrowIfFailed(collection.Item(index, out device), "读取播放设备");
                    endpoints.Add(ReadEndpoint(device));
                }
                finally
                {
                    ComUtilities.Release(device);
                }
            }

            return endpoints;
        }
        finally
        {
            ComUtilities.Release(collection);
            ComUtilities.Release(enumerator);
        }
    }

    public string? GetDefaultRenderEndpointId(ERole role)
    {
        IMMDeviceEnumerator? enumerator = null;
        IMMDevice? device = null;

        try
        {
            enumerator = CreateEnumerator();
            var hresult = enumerator.GetDefaultAudioEndpoint(
                EDataFlow.Render,
                role,
                out device);

            const int ElementNotFound = unchecked((int)0x80070490);
            if (hresult == ElementNotFound)
            {
                return null;
            }

            ComUtilities.ThrowIfFailed(hresult, $"读取默认播放设备角色 {role}");
            ComUtilities.ThrowIfFailed(device.GetId(out var id), "读取默认播放设备 ID");
            return id;
        }
        finally
        {
            ComUtilities.Release(device);
            ComUtilities.Release(enumerator);
        }
    }

    private static IMMDeviceEnumerator CreateEnumerator() =>
        ComUtilities.CreateInstance<IMMDeviceEnumerator>(
            CoreAudioNativeMethods.MmDeviceEnumeratorClassId);

    private static AudioEndpoint ReadEndpoint(IMMDevice device)
    {
        ComUtilities.ThrowIfFailed(device.GetId(out var id), "读取播放设备 ID");

        IPropertyStore? propertyStore = null;
        var propertyValue = default(PropVariant);
        var hasPropertyValue = false;

        try
        {
            const uint StructuredStorageRead = 0;
            ComUtilities.ThrowIfFailed(
                device.OpenPropertyStore(StructuredStorageRead, out propertyStore),
                "打开播放设备属性");

            var key = CoreAudioNativeMethods.DeviceFriendlyNameKey;
            ComUtilities.ThrowIfFailed(
                propertyStore.GetValue(ref key, out propertyValue),
                "读取播放设备名称");

            hasPropertyValue = true;
            var friendlyName = propertyValue.GetString();
            return new AudioEndpoint(
                id,
                string.IsNullOrWhiteSpace(friendlyName) ? id : friendlyName);
        }
        finally
        {
            if (hasPropertyValue)
            {
                _ = CoreAudioNativeMethods.PropVariantClear(ref propertyValue);
            }

            ComUtilities.Release(propertyStore);
        }
    }
}
