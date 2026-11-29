using ElevenMTB.WinAudioSwitcher;
using ElevenMTB.WinAudioSwitcher.Application;
using ElevenMTB.WinAudioSwitcher.Audio;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Hotkeys;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Startup;
using ElevenMTB.WinAudioSwitcher.Presentation.Settings;

namespace ElevenMTB.WinAudioSwitcher.UiTests;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        System.Windows.Forms.Application.SetHighDpiMode(
            HighDpiMode.PerMonitorV2);
        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

        var root = Path.Combine(
            Path.GetTempPath(),
            "WinAudioSwitcher.Ui.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        try
        {
            var paths = new AppPaths(
                root,
                Path.Combine(root, "config.json"),
                Path.Combine(root, "legacy-config.json"),
                Path.Combine(root, "devices.json"),
                Path.Combine(root, "audio-sessions.json"),
                Path.Combine(root, "logs"));

            var logger = new AppLogger(paths.LogDirectory);
            var configurationService = new JsonConfigurationService(
                paths.ConfigurationPath);
            _ = configurationService.EnsureExists();

            using var hotkeyService = new GlobalHotkeyService();
            var controller = new ConfigurationController(
                configurationService,
                new RegistryStartupService(),
                hotkeyService,
                logger);
            var endpointCatalog = new CoreAudioEndpointCatalog();
            var sessionService = new CoreAudioSessionService(
                new ProcessPathResolver(),
                logger);
            using var audioOperationLock = new SemaphoreSlim(1, 1);
            var orchestrator = new AudioSwitchOrchestrator(
                endpointCatalog,
                new PolicyConfigEndpointSetter(),
                new EndpointResolver(),
                logger,
                audioOperationLock);
            var processMuteOrchestrator = new ProcessMuteOrchestrator(
                sessionService,
                logger,
                audioOperationLock);

            using var form = new SettingsForm(
                controller,
                endpointCatalog,
                sessionService,
                new DeviceExportService(endpointCatalog),
                new AudioSessionExportService(sessionService),
                processMuteOrchestrator,
                paths,
                logger);

            form.CreateControl();
            form.PerformLayout();

            if (form.Controls.Count == 0)
            {
                throw new InvalidOperationException(
                    "设置窗口没有创建任何控件。");
            }

            Console.WriteLine("PASS settings form construction");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch
            {
                // The test result matters more than temp cleanup.
            }
        }
    }
}
