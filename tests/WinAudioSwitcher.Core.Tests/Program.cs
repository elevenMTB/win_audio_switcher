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
        ("设备与应用静音快捷键不可重复", RejectCrossTypeDuplicateHotkeys),
        ("规范化 Windows 可执行文件路径", NormalizeExecutablePath),
        ("拒绝重复应用路径", RejectDuplicateExecutablePaths),
        ("版本 1 配置继续兼容", AcceptVersionOneConfiguration),
        ("版本 1 不允许应用静音绑定", RejectProcessBindingInVersionOne),
        ("配置草稿往返保留全部字段", DraftRoundTrip),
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

    private static void RejectCrossTypeDuplicateHotkeys()
    {
        var configuration = new AppConfiguration
        {
            Bindings = [CreateBinding()],
            ProcessBindings =
            [
                CreateProcessBinding() with { Hotkey = "control + f2" },
            ],
        };

        var errors = ConfigurationValidator.Validate(configuration);
        True(errors.Any(error => error.Contains("重复", StringComparison.Ordinal)));
    }

    private static void NormalizeExecutablePath()
    {
        Equal(
            @"C:\PROGRAM FILES\TEST\PLAYER.EXE",
            ExecutablePath.Normalize(@"c:/Program Files/Test/player.exe"));
        True(ExecutablePath.IsValidConfiguredPath(@"C:\Apps\Player.exe"));
        True(ExecutablePath.IsValidConfiguredPath(@"\\server\share\Player.exe"));
        True(ExecutablePath.IsValidConfiguredPath(@"%LOCALAPPDATA%\Player\Player.exe"));
        True(!ExecutablePath.IsValidConfiguredPath(@"Apps\Player.exe"));
    }

    private static void RejectDuplicateExecutablePaths()
    {
        var binding = CreateProcessBinding();
        var configuration = new AppConfiguration
        {
            ProcessBindings =
            [
                binding,
                binding with
                {
                    Name = "Second",
                    Hotkey = "Ctrl+F4",
                    ExecutablePath = @"c:/apps/player.exe",
                },
            ],
        };

        var errors = ConfigurationValidator.Validate(configuration);
        True(errors.Any(error => error.Contains(
            "executablePath 与其他",
            StringComparison.Ordinal)));
    }

    private static void AcceptVersionOneConfiguration()
    {
        var configuration = new AppConfiguration
        {
            SchemaVersion = 1,
            Bindings = [CreateBinding()],
        };

        Equal(0, ConfigurationValidator.Validate(configuration).Count);
    }

    private static void RejectProcessBindingInVersionOne()
    {
        var configuration = new AppConfiguration
        {
            SchemaVersion = 1,
            ProcessBindings = [CreateProcessBinding()],
        };

        var errors = ConfigurationValidator.Validate(configuration);
        True(errors.Any(error => error.Contains(
            "schemaVersion",
            StringComparison.Ordinal)));
    }

    private static void DraftRoundTrip()
    {
        var configuration = new AppConfiguration
        {
            StartWithWindows = true,
            ShowSuccessNotifications = false,
            Bindings = [CreateBinding()],
            ProcessBindings =
            [
                CreateProcessBinding() with { RestoreOnExit = false },
            ],
        };

        var roundTrip = ConfigurationDraft
            .FromConfiguration(configuration)
            .ToConfiguration();

        Equal(2, roundTrip.SchemaVersion);
        Equal(true, roundTrip.StartWithWindows);
        Equal(false, roundTrip.ShowSuccessNotifications);
        Equal(1, roundTrip.Bindings.Count);
        Equal("primary", roundTrip.Bindings[0].PrimaryDevice.Id);
        Equal("backup", roundTrip.Bindings[0].BackupDevice.Id);
        Equal(1, roundTrip.ProcessBindings.Count);
        Equal(false, roundTrip.ProcessBindings[0].RestoreOnExit);
        Equal(true, roundTrip.ProcessBindings[0].MatchAllInstances);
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

    private static ProcessMuteBinding CreateProcessBinding() =>
        new()
        {
            Name = "Player mute",
            Hotkey = "Ctrl+F3",
            ExecutablePath = @"C:\Apps\Player.exe",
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
