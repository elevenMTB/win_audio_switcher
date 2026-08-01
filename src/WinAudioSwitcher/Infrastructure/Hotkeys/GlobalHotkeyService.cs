using System.ComponentModel;
using System.Runtime.InteropServices;
using ElevenMTB.WinAudioSwitcher.Hotkeys;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Infrastructure.Hotkeys;

internal sealed class GlobalHotkeyService : NativeWindow, IDisposable
{
    private const int HotkeyMessage = 0x0312;
    private readonly Dictionary<int, HotkeyRegistration> bindings = [];
    private bool disposed;

    public GlobalHotkeyService()
    {
        CreateHandle(new CreateParams
        {
            Caption = "ElevenMTB.WinAudioSwitcher.HotkeyWindow",
        });
    }

    public event EventHandler<HotkeyRegistration>? HotkeyPressed;

    public IReadOnlyList<string> ReplaceBindings(
        AppConfiguration configuration)
    {
        UnregisterAll();
        var errors = new List<string>();
        var id = 1;
        var registrations = configuration.Bindings
            .Select(binding => new HotkeyRegistration(
                binding.Name,
                binding.Hotkey,
                DeviceBinding: binding))
            .Concat(configuration.ProcessBindings.Select(binding =>
                new HotkeyRegistration(
                    binding.Name,
                    binding.Hotkey,
                    ProcessBinding: binding)));

        foreach (var registration in registrations)
        {
            var gesture = HotkeyParser.Parse(registration.Hotkey);
            if (!NativeMethods.RegisterHotKey(
                    Handle,
                    id,
                    (uint)gesture.Modifiers,
                    gesture.VirtualKey))
            {
                var exception = new Win32Exception(
                    Marshal.GetLastWin32Error());
                errors.Add(
                    $"{gesture.DisplayName} 注册失败：{exception.Message}");
                id++;
                continue;
            }

            bindings.Add(id, registration);
            id++;
        }

        return errors;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        UnregisterAll();
        DestroyHandle();
        GC.SuppressFinalize(this);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == HotkeyMessage)
        {
            var id = message.WParam.ToInt32();
            if (bindings.TryGetValue(id, out var binding))
            {
                HotkeyPressed?.Invoke(this, binding);
            }
        }

        base.WndProc(ref message);
    }

    private void UnregisterAll()
    {
        foreach (var id in bindings.Keys)
        {
            _ = NativeMethods.UnregisterHotKey(Handle, id);
        }

        bindings.Clear();
    }

    private static class NativeMethods
    {
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterHotKey(
            nint windowHandle,
            int id,
            uint modifiers,
            uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterHotKey(
            nint windowHandle,
            int id);
    }
}
