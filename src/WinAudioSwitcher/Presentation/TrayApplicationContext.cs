using System.Diagnostics;
using ElevenMTB.WinAudioSwitcher.Application;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Hotkeys;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Startup;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Presentation;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly JsonConfigurationService configurationService;
    private readonly RegistryStartupService startupService;
    private readonly DeviceExportService deviceExportService;
    private readonly AudioSessionExportService audioSessionExportService;
    private readonly AudioSwitchOrchestrator orchestrator;
    private readonly ProcessMuteOrchestrator processMuteOrchestrator;
    private readonly AppLogger logger;
    private readonly AppPaths paths;
    private readonly NotifyIcon notifyIcon;
    private readonly GlobalHotkeyService hotkeyService;
    private AppConfiguration currentConfiguration = new();
    private bool suppressStartupEvent;
    private bool disposed;

    public TrayApplicationContext(
        JsonConfigurationService configurationService,
        RegistryStartupService startupService,
        DeviceExportService deviceExportService,
        AudioSessionExportService audioSessionExportService,
        AudioSwitchOrchestrator orchestrator,
        ProcessMuteOrchestrator processMuteOrchestrator,
        AppLogger logger,
        AppPaths paths)
    {
        this.configurationService = configurationService;
        this.startupService = startupService;
        this.deviceExportService = deviceExportService;
        this.audioSessionExportService = audioSessionExportService;
        this.orchestrator = orchestrator;
        this.processMuteOrchestrator = processMuteOrchestrator;
        this.logger = logger;
        this.paths = paths;

        hotkeyService = new GlobalHotkeyService();
        hotkeyService.HotkeyPressed += HandleHotkeyPressed;

        notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "Win Audio Switcher",
            Visible = true,
        };

        notifyIcon.ContextMenuStrip = CreateMenu();
        notifyIcon.DoubleClick += (_, _) => OpenConfiguration();

        var createdConfiguration = configurationService.EnsureExists();
        ReloadConfiguration(showSuccess: false);

        if (createdConfiguration)
        {
            ShowNotification(
                ToolTipIcon.Info,
                "首次运行",
                "已创建配置文件。请先导出设备列表，再编辑配置并重新加载。");
        }
    }

    protected override void ExitThreadCore()
    {
        try
        {
            processMuteOrchestrator.RestoreAllAsync().GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            logger.Error("退出时恢复应用音量失败。", exception);
        }

        Dispose();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposed)
        {
            base.Dispose(disposing);
            return;
        }

        disposed = true;
        if (disposing)
        {
            hotkeyService.HotkeyPressed -= HandleHotkeyPressed;
            hotkeyService.Dispose();
            notifyIcon.Visible = false;
            notifyIcon.Dispose();
        }

        base.Dispose(disposing);
    }

    private ContextMenuStrip CreateMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(
            "重新加载配置",
            null,
            (_, _) => ReloadConfiguration(showSuccess: true));
        menu.Items.Add(
            "打开配置文件",
            null,
            (_, _) => OpenConfiguration());
        menu.Items.Add(
            "导出可用设备列表",
            null,
            (_, _) => ExportDevices());
        menu.Items.Add(
            "导出活动音频会话",
            null,
            (_, _) => ExportAudioSessions());
        menu.Items.Add(
            "恢复全部应用音量",
            null,
            async (_, _) => await RestoreAllProcessVolumesAsync());
        menu.Items.Add(
            "打开日志目录",
            null,
            (_, _) => OpenPath(paths.LogDirectory));
        menu.Items.Add(new ToolStripSeparator());

        var startupItem = new ToolStripMenuItem("登录时自动启动")
        {
            Checked = startupService.IsEnabled,
            CheckOnClick = true,
        };
        startupItem.CheckedChanged += (_, _) =>
        {
            if (!suppressStartupEvent)
            {
                UpdateStartupSetting(startupItem);
            }
        };
        menu.Items.Add(startupItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(
            "退出",
            null,
            (_, _) => ExitThread());
        return menu;
    }

    private void ReloadConfiguration(bool showSuccess)
    {
        try
        {
            var nextConfiguration = configurationService.Load();
            var hotkeyErrors = hotkeyService.ReplaceBindings(nextConfiguration);

            currentConfiguration = nextConfiguration;
            if (startupService.IsEnabled != nextConfiguration.StartWithWindows)
            {
                startupService.SetEnabled(nextConfiguration.StartWithWindows);
                UpdateStartupMenuCheck(nextConfiguration.StartWithWindows);
            }

            logger.Information(
                $"配置加载成功；设备绑定={nextConfiguration.Bindings.Count}；" +
                $"应用静音绑定={nextConfiguration.ProcessBindings.Count}；" +
                $"快捷键错误数量={hotkeyErrors.Count}。");

            if (hotkeyErrors.Count > 0)
            {
                var message = string.Join(Environment.NewLine, hotkeyErrors);
                logger.Warning(message);
                ShowNotification(
                    ToolTipIcon.Warning,
                    "部分快捷键注册失败",
                    message);
                return;
            }

            if (showSuccess)
            {
                ShowNotification(
                    ToolTipIcon.Info,
                    "配置已加载",
                    $"已注册 {nextConfiguration.Bindings.Count + nextConfiguration.ProcessBindings.Count} 个快捷键。");
            }
        }
        catch (Exception exception)
        {
            logger.Error("配置重新加载失败，继续使用上一份有效配置。", exception);
            ShowNotification(
                ToolTipIcon.Error,
                "配置加载失败",
                exception.Message);
        }
    }

    private async void HandleHotkeyPressed(
        object? sender,
        HotkeyRegistration registration)
    {
        try
        {
            if (registration.ProcessBinding is not null)
            {
                await HandleProcessMuteAsync(registration.ProcessBinding);
                return;
            }

            var binding = registration.DeviceBinding
                ?? throw new InvalidOperationException("快捷键没有关联操作。");
            var result = await orchestrator.SwitchAsync(binding);
            if (result.Succeeded)
            {
                if (currentConfiguration.ShowSuccessNotifications)
                {
                    ShowNotification(
                        result.Reason == EndpointResolutionReason.Primary
                            ? ToolTipIcon.Info
                            : ToolTipIcon.Warning,
                        binding.Name,
                        result.Message);
                }
            }
            else
            {
                ShowNotification(
                    ToolTipIcon.Error,
                    binding.Name,
                    result.Message);
            }
        }
        catch (Exception exception)
        {
            logger.Error($"处理快捷键“{registration.Name}”失败。", exception);
            ShowNotification(
                ToolTipIcon.Error,
                registration.Name,
                $"切换失败：{exception.Message}");
        }
    }

    private async Task HandleProcessMuteAsync(ProcessMuteBinding binding)
    {
        var result = await processMuteOrchestrator.ToggleAsync(binding);
        if (!result.Succeeded || currentConfiguration.ShowSuccessNotifications)
        {
            ShowNotification(
                result.Succeeded
                    ? (result.IsMuted ? ToolTipIcon.Warning : ToolTipIcon.Info)
                    : ToolTipIcon.Error,
                binding.Name,
                result.Message);
        }
    }

    private void ExportDevices()
    {
        try
        {
            var outputPath = deviceExportService.Export(
                paths.DeviceExportPath);
            logger.Information($"已导出设备列表：{outputPath}");
            OpenPath(outputPath);
        }
        catch (Exception exception)
        {
            logger.Error("导出设备列表失败。", exception);
            ShowNotification(
                ToolTipIcon.Error,
                "导出失败",
                exception.Message);
        }
    }

    private void ExportAudioSessions()
    {
        try
        {
            var outputPath = audioSessionExportService.Export(
                paths.AudioSessionExportPath);
            logger.Information($"已导出音频会话列表：{outputPath}");
            OpenPath(outputPath);
        }
        catch (Exception exception)
        {
            logger.Error("导出音频会话列表失败。", exception);
            ShowNotification(ToolTipIcon.Error, "导出失败", exception.Message);
        }
    }

    private async Task RestoreAllProcessVolumesAsync()
    {
        try
        {
            await processMuteOrchestrator.RestoreAllAsync(
                respectRestoreOnExit: false);
            ShowNotification(ToolTipIcon.Info, "应用音量", "已尝试恢复所有由本工具静音的应用会话。");
        }
        catch (Exception exception)
        {
            logger.Error("恢复全部应用音量失败。", exception);
            ShowNotification(ToolTipIcon.Error, "恢复失败", exception.Message);
        }
    }

    private void OpenConfiguration()
    {
        try
        {
            _ = configurationService.EnsureExists();
            OpenPath(configurationService.ConfigurationPath);
        }
        catch (Exception exception)
        {
            logger.Error("打开配置文件失败。", exception);
            ShowNotification(
                ToolTipIcon.Error,
                "无法打开配置",
                exception.Message);
        }
    }

    private void UpdateStartupSetting(ToolStripMenuItem menuItem)
    {
        var requestedValue = menuItem.Checked;

        try
        {
            startupService.SetEnabled(requestedValue);
            currentConfiguration = currentConfiguration with
            {
                StartWithWindows = requestedValue,
            };
            configurationService.Save(currentConfiguration);
            logger.Information(
                $"登录自启已{(requestedValue ? "开启" : "关闭")}。");
        }
        catch (Exception exception)
        {
            try
            {
                startupService.SetEnabled(!requestedValue);
            }
            catch (Exception rollbackException)
            {
                logger.Error("恢复登录自启设置失败。", rollbackException);
            }

            suppressStartupEvent = true;
            menuItem.Checked = !requestedValue;
            suppressStartupEvent = false;
            logger.Error("更新登录自启设置失败。", exception);
            ShowNotification(
                ToolTipIcon.Error,
                "设置失败",
                exception.Message);
        }
    }

    private void UpdateStartupMenuCheck(bool enabled)
    {
        var startupItem = notifyIcon.ContextMenuStrip?.Items
            .OfType<ToolStripMenuItem>()
            .FirstOrDefault(item => item.Text == "登录时自动启动");

        if (startupItem is not null)
        {
            suppressStartupEvent = true;
            startupItem.Checked = enabled;
            suppressStartupEvent = false;
        }
    }

    private static void OpenPath(string path)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = true,
        };
        _ = Process.Start(startInfo);
    }

    private void ShowNotification(
        ToolTipIcon icon,
        string title,
        string message)
    {
        const int MaximumBalloonTitleLength = 63;
        const int MaximumBalloonTextLength = 255;
        var safeTitle = title.Length <= MaximumBalloonTitleLength
            ? title
            : title[..(MaximumBalloonTitleLength - 1)] + "…";
        var safeMessage = message.Length <= MaximumBalloonTextLength
            ? message
            : message[..(MaximumBalloonTextLength - 1)] + "…";

        notifyIcon.ShowBalloonTip(
            timeout: 4000,
            tipTitle: safeTitle,
            tipText: safeMessage,
            tipIcon: icon);
    }
}
