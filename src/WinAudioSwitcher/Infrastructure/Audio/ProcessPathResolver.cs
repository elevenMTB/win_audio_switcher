using System.Runtime.InteropServices;
using System.Text;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

internal sealed class ProcessPathResolver
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    public string? TryGetExecutablePath(uint processId)
    {
        if (processId == 0)
        {
            return null;
        }

        var processHandle = NativeMethods.OpenProcess(
            ProcessQueryLimitedInformation,
            inheritHandle: false,
            processId);
        if (processHandle == 0)
        {
            return null;
        }

        try
        {
            var capacity = 32768;
            var buffer = new StringBuilder(capacity);
            return NativeMethods.QueryFullProcessImageName(
                processHandle,
                flags: 0,
                buffer,
                ref capacity)
                ? buffer.ToString()
                : null;
        }
        finally
        {
            _ = NativeMethods.CloseHandle(processHandle);
        }
    }

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern nint OpenProcess(
            uint desiredAccess,
            [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
            uint processId);

        [DllImport(
            "kernel32.dll",
            EntryPoint = "QueryFullProcessImageNameW",
            SetLastError = true,
            CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool QueryFullProcessImageName(
            nint processHandle,
            uint flags,
            StringBuilder executablePath,
            ref int size);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(nint handle);
    }
}
