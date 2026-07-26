using System.Runtime.InteropServices;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

internal static class ComUtilities
{
    public static T CreateInstance<T>(Guid classId)
        where T : class
    {
        var type = Type.GetTypeFromCLSID(classId, throwOnError: true)
            ?? throw new COMException($"无法解析 COM 类 {classId}。");

        return (T)(Activator.CreateInstance(type)
            ?? throw new COMException($"无法创建 COM 类 {classId}。"));
    }

    public static void ThrowIfFailed(int hresult, string operation)
    {
        if (hresult < 0)
        {
            throw new COMException($"{operation}失败，HRESULT=0x{hresult:X8}。", hresult);
        }
    }

    public static void Release(object? instance)
    {
        if (instance is not null && Marshal.IsComObject(instance))
        {
            _ = Marshal.FinalReleaseComObject(instance);
        }
    }
}
