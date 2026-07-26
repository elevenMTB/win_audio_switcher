using ElevenMTB.WinAudioSwitcher.Audio;
using ElevenMTB.WinAudioSwitcher.Configuration;
using ElevenMTB.WinAudioSwitcher.Hotkeys;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.CoreTests;

internal static class Program
{
    private static readonly List<(string Name, Action Test)> Tests =
    [
        ("解析 Ctrl+F2", ParseControlF2),
        ("拒绝 F12", RejectF12),
        ("主设备可用时选择主设备", ResolvePrimary),
        ("主设备不可用时选择备用设备", ResolveBackup),
        ("主备均不可用时确定性选择第一个", ResolveFirstAvailable),
        ("同名设备不做模糊猜测", RejectAmbiguousFriendlyName),
        ("拒绝重复快捷键", RejectDuplicateHotkeys),
    ];

    private static int Main()
    {
        var failed = 0;

        foreach (var (name, test) in Tests)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {name}");
            }
            catch (Exception exception)
            {
                failed++;
                Console.Error.WriteLine(
                    $"FAIL {name}: {exception.Message}");
            }
        }

        Console.WriteLine(
            $"Executed {Tests.Count} tests; {failed} failed.");
        return failed == 0 ? 0 : 1;
    }

    private static void ParseControlF2()
    {
        var gesture = HotkeyParser.Parse("control + f2");
        Equal("Ctrl+F2", gesture.DisplayName);
        True(gesture.Modifiers.HasFlag(HotkeyModifiers.Control));
        True(gesture.Modifiers.HasFlag(HotkeyModifiers.NoRepeat));
        Equal(0x71u, gesture.VirtualKey);
    }

    private static void RejectF12()
    {
        Throws<FormatException>(() => HotkeyParser.Parse("Ctrl+F12"));
    }

    private static void ResolvePrimary()
    {
        var primary = new AudioEndpoint("primary", "Speakers");
        var resolution = RequireNotNull(new EndpointResolver().Resolve(
            CreateBinding(),
            [primary, new AudioEndpoint("backup", "Headphones")]));

        Equal(primary, resolution.Endpoint);
        Equal(EndpointResolutionReason.Primary, resolution.Reason);
    }

    private static void ResolveBackup()
    {
        var backup = new AudioEndpoint("backup", "Headphones");
        var resolution = RequireNotNull(new EndpointResolver().Resolve(
            CreateBinding(),
            [backup]));

        Equal(backup, resolution.Endpoint);
        Equal(EndpointResolutionReason.ConfiguredBackup, resolution.Reason);
    }

    private static void ResolveFirstAvailable()
    {
        var resolution = RequireNotNull(new EndpointResolver().Resolve(
            CreateBinding(),
            [
                new AudioEndpoint("z", "Zulu"),
                new AudioEndpoint("b", "alpha"),
                new AudioEndpoint("a", "Alpha"),
            ]));

        Equal("a", resolution.Endpoint.Id);
        Equal(EndpointResolutionReason.FirstAvailable, resolution.Reason);
    }

    private static void RejectAmbiguousFriendlyName()
    {
        var reference = new DeviceReference { Name = "Speakers" };
        var result = EndpointResolver.Find(
            reference,
            [
                new AudioEndpoint("first", "Speakers"),
                new AudioEndpoint("second", "SPEAKERS"),
            ]);

        Equal<AudioEndpoint?>(null, result);
    }

    private static void RejectDuplicateHotkeys()
    {
        var binding = CreateBinding();
        var configuration = new AppConfiguration
        {
            Bindings =
            [
                binding,
                binding with { Name = "Second", Hotkey = "control+F2" },
            ],
        };

        var errors = ConfigurationValidator.Validate(configuration);
        True(errors.Any(error => error.Contains(
            "重复",
            StringComparison.Ordinal)));
    }

    private static HotkeyBinding CreateBinding() =>
        new()
        {
            Name = "Test",
            Hotkey = "Ctrl+F2",
            PrimaryDevice = new DeviceReference
            {
                Id = "primary",
                Name = "Speakers",
            },
            BackupDevice = new DeviceReference
            {
                Id = "backup",
                Name = "Headphones",
            },
        };

    private static void True(bool condition)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Expected true.");
        }
    }

    private static T RequireNotNull<T>(T? value)
        where T : class
    {
        if (value is null)
        {
            throw new InvalidOperationException("Expected non-null value.");
        }

        return value;
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"Expected '{expected}', actual '{actual}'.");
        }
    }

    private static void Throws<TException>(Action action)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }

        throw new InvalidOperationException(
            $"Expected exception {typeof(TException).Name}.");
    }
}
