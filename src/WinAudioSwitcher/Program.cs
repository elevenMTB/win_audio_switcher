using ElevenMTB.WinAudioSwitcher.Audio;
using ElevenMTB.WinAudioSwitcher.Application;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Startup;
using ElevenMTB.WinAudioSwitcher.Presentation;

namespace ElevenMTB.WinAudioSwitcher;

internal static class Program
{
    private const string MutexName =
        @"Local\ElevenMTB.WinAudioSwitcher.SingleInstance";

    [STAThread]
    private static int Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            return 1;
        }

        ApplicationConfiguration.Initialize();
        var paths = AppPaths.Create();
        var logger = new AppLogger(paths.LogDirectory);

        try
        {
            if (TryHandleCommandLine(args, paths, logger, out var exitCode))
            {
                return exitCode;
            }

            using var instanceMutex = new Mutex(
                initiallyOwned: true,
                MutexName,
                out var createdNew);

            if (!createdNew)
            {
                MessageBox.Show(
                    "Win Audio Switcher 已经在当前会话中运行。",
                    "Win Audio Switcher",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 0;
            }

            if (paths.MigrateLegacyConfiguration())
            {
                logger.Information(
                    $"已将旧配置迁移到程序目录：{paths.ConfigurationPath}");
            }

            logger.Information(
                $"应用启动；版本={System.Windows.Forms.Application.ProductVersion}；" +
                $"Windows={Environment.OSVersion.VersionString}；" +
                $"架构={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}。");

            var endpointCatalog = new CoreAudioEndpointCatalog();
            using var audioOperationLock = new SemaphoreSlim(1, 1);
            var orchestrator = new AudioSwitchOrchestrator(
                endpointCatalog,
                new PolicyConfigEndpointSetter(),
                new EndpointResolver(),
                logger,
                audioOperationLock);

            var sessionService = new CoreAudioSessionService(
                new ProcessPathResolver(),
                logger);
            var processMuteOrchestrator = new ProcessMuteOrchestrator(
                sessionService,
                logger,
                audioOperationLock);

            var configurationService = new JsonConfigurationService(
                paths.ConfigurationPath);
            var startupService = new RegistryStartupService();
            var deviceExportService = new DeviceExportService(
                endpointCatalog);
            var audioSessionExportService = new AudioSessionExportService(
                sessionService);

            using var context = new TrayApplicationContext(
                configurationService,
                startupService,
                endpointCatalog,
                sessionService,
                deviceExportService,
                audioSessionExportService,
                orchestrator,
                processMuteOrchestrator,
                logger,
                paths);

            System.Windows.Forms.Application.Run(context);
            logger.Information("应用正常退出。");
            return 0;
        }
        catch (Exception exception)
        {
            logger.Error("应用发生未处理异常。", exception);
            MessageBox.Show(
                $"Win Audio Switcher 启动失败：{exception.Message}",
                "Win Audio Switcher",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }

    private static bool TryHandleCommandLine(
        IReadOnlyList<string> args,
        AppPaths paths,
        AppLogger logger,
        out int exitCode)
    {
        exitCode = 0;
        if (args.Count == 0)
        {
            return false;
        }

        if (!string.Equals(
                args[0],
                "--export-devices",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var outputPath = args.Count >= 2
                ? Path.GetFullPath(args[1])
                : paths.DeviceExportPath;

            var exportService = new DeviceExportService(
                new CoreAudioEndpointCatalog());
            exportService.Export(outputPath);
            logger.Information($"已通过命令行导出设备列表：{outputPath}");
        }
        catch (Exception exception)
        {
            logger.Error("通过命令行导出设备列表失败。", exception);
            MessageBox.Show(
                $"导出设备列表失败：{exception.Message}",
                "Win Audio Switcher",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            exitCode = 1;
        }

        return true;
    }
}
