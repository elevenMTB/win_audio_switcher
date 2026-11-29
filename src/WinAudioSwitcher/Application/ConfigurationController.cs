using ElevenMTB.WinAudioSwitcher.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Hotkeys;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Startup;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Application;

internal sealed class ConfigurationController
{
    private readonly JsonConfigurationService configurationService;
    private readonly RegistryStartupService startupService;
    private readonly GlobalHotkeyService hotkeyService;
    private readonly AppLogger logger;
    private AppConfiguration currentConfiguration = new();

    public ConfigurationController(
        JsonConfigurationService configurationService,
        RegistryStartupService startupService,
        GlobalHotkeyService hotkeyService,
        AppLogger logger)
    {
        this.configurationService = configurationService;
        this.startupService = startupService;
        this.hotkeyService = hotkeyService;
        this.logger = logger;
    }

    public event EventHandler? ConfigurationApplied;

    public AppConfiguration CurrentConfiguration => currentConfiguration;

    public string ConfigurationPath => configurationService.ConfigurationPath;

    public bool IsStartupEnabled => startupService.IsEnabled;

    public ConfigurationApplyResult Initialize()
    {
        var configuration = configurationService.Load();
        var hotkeyErrors = hotkeyService.ReplaceBindings(configuration);
        currentConfiguration = configuration;
        SynchronizeStartup(configuration.StartWithWindows);

        return hotkeyErrors.Count == 0
            ? ConfigurationApplyResult.Ok(configuration)
            : ConfigurationApplyResult.Failed(configuration, hotkeyErrors);
    }

    public ConfigurationApplyResult Reload()
    {
        try
        {
            return Apply(configurationService.Load());
        }
        catch (Exception exception)
        {
            logger.Error("重新加载配置失败，继续使用上一份有效配置。", exception);
            return ConfigurationApplyResult.Failed(
                currentConfiguration,
                [exception.Message]);
        }
    }

    public ConfigurationApplyResult Apply(AppConfiguration configuration)
    {
        var validationErrors = ConfigurationValidator.Validate(configuration);
        if (validationErrors.Count > 0)
        {
            return ConfigurationApplyResult.Failed(
                currentConfiguration,
                validationErrors);
        }

        var previousConfiguration = currentConfiguration;
        var previousStartup = startupService.IsEnabled;

        IReadOnlyList<string> hotkeyErrors;
        try
        {
            hotkeyErrors = hotkeyService.ReplaceBindings(configuration);
        }
        catch (Exception exception)
        {
            logger.Error("注册新快捷键失败。", exception);
            RestoreHotkeys(previousConfiguration);
            return ConfigurationApplyResult.Failed(
                previousConfiguration,
                [exception.Message]);
        }

        if (hotkeyErrors.Count > 0)
        {
            RestoreHotkeys(previousConfiguration);
            return ConfigurationApplyResult.Failed(
                previousConfiguration,
                hotkeyErrors);
        }

        try
        {
            configurationService.Save(configuration);
            if (startupService.IsEnabled != configuration.StartWithWindows)
            {
                startupService.SetEnabled(configuration.StartWithWindows);
            }

            currentConfiguration = configuration;
            logger.Information(
                $"配置已应用；设备绑定={configuration.Bindings.Count}；" +
                $"应用静音绑定={configuration.ProcessBindings.Count}。");
            NotifyConfigurationApplied();
            return ConfigurationApplyResult.Ok(configuration);
        }
        catch (Exception exception)
        {
            logger.Error("应用配置失败，正在恢复上一份配置。", exception);
            TryRestoreConfiguration(previousConfiguration);
            TryRestoreStartup(previousStartup);
            RestoreHotkeys(previousConfiguration);
            return ConfigurationApplyResult.Failed(
                previousConfiguration,
                [exception.Message]);
        }
    }

    public ConfigurationApplyResult SetStartWithWindows(bool enabled)
    {
        if (currentConfiguration.StartWithWindows == enabled &&
            startupService.IsEnabled == enabled)
        {
            return ConfigurationApplyResult.Ok(currentConfiguration);
        }

        var previousConfiguration = currentConfiguration;
        var previousStartup = startupService.IsEnabled;

        try
        {
            startupService.SetEnabled(enabled);
            var nextConfiguration = previousConfiguration with
            {
                StartWithWindows = enabled,
            };
            configurationService.Save(nextConfiguration);
            currentConfiguration = nextConfiguration;
            logger.Information(
                $"登录自启已{(enabled ? "开启" : "关闭")}。");
            NotifyConfigurationApplied();
            return ConfigurationApplyResult.Ok(nextConfiguration);
        }
        catch (Exception exception)
        {
            logger.Error("更新登录自启设置失败。", exception);
            TryRestoreStartup(previousStartup);
            return ConfigurationApplyResult.Failed(
                previousConfiguration,
                [exception.Message]);
        }
    }

    private void SynchronizeStartup(bool enabled)
    {
        try
        {
            if (startupService.IsEnabled != enabled)
            {
                startupService.SetEnabled(enabled);
            }
        }
        catch (Exception exception)
        {
            logger.Error("同步登录自启设置失败，继续使用当前注册表状态。", exception);
        }
    }

    private void NotifyConfigurationApplied()
    {
        try
        {
            ConfigurationApplied?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            logger.Error("通知配置已应用时发生异常。", exception);
        }
    }

    private void RestoreHotkeys(AppConfiguration configuration)
    {
        try
        {
            var errors = hotkeyService.ReplaceBindings(configuration);
            if (errors.Count > 0)
            {
                logger.Error(
                    "恢复上一份快捷键时部分失败：" +
                    string.Join("；", errors));
            }
        }
        catch (Exception exception)
        {
            logger.Error("恢复上一份快捷键失败。", exception);
        }
    }

    private void TryRestoreConfiguration(AppConfiguration configuration)
    {
        try
        {
            configurationService.Save(configuration);
        }
        catch (Exception exception)
        {
            logger.Error("恢复上一份配置文件失败。", exception);
        }
    }

    private void TryRestoreStartup(bool enabled)
    {
        try
        {
            startupService.SetEnabled(enabled);
        }
        catch (Exception exception)
        {
            logger.Error("恢复登录自启状态失败。", exception);
        }
    }
}
