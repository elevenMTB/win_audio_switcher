using System.Diagnostics;
using ElevenMTB.WinAudioSwitcher.Application;
using ElevenMTB.WinAudioSwitcher.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Configuration;
using ElevenMTB.WinAudioSwitcher.Infrastructure.Logging;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Presentation.Settings;

internal sealed partial class SettingsForm : Form
{
    private readonly ConfigurationController controller;
    private readonly CoreAudioEndpointCatalog endpointCatalog;
    private readonly CoreAudioSessionService sessionService;
    private readonly DeviceExportService deviceExportService;
    private readonly AudioSessionExportService audioSessionExportService;
    private readonly ProcessMuteOrchestrator processMuteOrchestrator;
    private readonly AppPaths paths;
    private readonly AppLogger logger;

    private ConfigurationDraft draft = new();
    private IReadOnlyList<AudioEndpoint> activeDevices = [];
    private bool loading;
    private bool dirty;
    private bool applying;
    private int deviceIndex = -1;
    private int processIndex = -1;

    public SettingsForm(
        ConfigurationController controller,
        CoreAudioEndpointCatalog endpointCatalog,
        CoreAudioSessionService sessionService,
        DeviceExportService deviceExportService,
        AudioSessionExportService audioSessionExportService,
        ProcessMuteOrchestrator processMuteOrchestrator,
        AppPaths paths,
        AppLogger logger)
    {
        this.controller = controller;
        this.endpointCatalog = endpointCatalog;
        this.sessionService = sessionService;
        this.deviceExportService = deviceExportService;
        this.audioSessionExportService = audioSessionExportService;
        this.processMuteOrchestrator = processMuteOrchestrator;
        this.paths = paths;
        this.logger = logger;

        draft = ConfigurationDraft.FromConfiguration(
            controller.CurrentConfiguration);

        InitializeWindow();
        BuildLayout();
        LoadDraft();
        Shown += HandleShown;
    }

    private async void HandleShown(object? sender, EventArgs eventArgs)
    {
        await RefreshDevicesAsync();
    }

    private async Task RefreshDevicesAsync()
    {
        deviceRefreshButton.Enabled = false;
        try
        {
            var endpoints = await Task.Run(
                () => endpointCatalog.GetActiveRenderEndpoints());
            if (IsDisposed)
            {
                return;
            }

            activeDevices = endpoints;
            UpdatePickersForSelectedBinding();
            statusLabel.Text =
                $"已刷新 {endpoints.Count} 个可用播放设备。";
        }
        catch (Exception exception)
        {
            logger.Error("刷新播放设备列表失败。", exception);
            if (!IsDisposed)
            {
                statusLabel.Text = "刷新播放设备失败，可继续使用手动输入。";
                MessageBox.Show(
                    this,
                    $"刷新播放设备失败：{exception.Message}",
                    "刷新失败",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                deviceRefreshButton.Enabled = true;
            }
        }
    }

    private void LoadDraft()
    {
        loading = true;
        try
        {
            startWithWindowsCheckBox.Checked = draft.StartWithWindows;
            notificationsCheckBox.Checked = draft.ShowSuccessNotifications;
        }
        finally
        {
            loading = false;
        }

        deviceIndex = draft.Bindings.Count > 0 ? 0 : -1;
        processIndex = draft.ProcessBindings.Count > 0 ? 0 : -1;
        RebuildDeviceList();
        RebuildProcessList();
        dirty = false;
        statusLabel.Text = "已加载当前配置。";
        UpdateUiState();
    }

    private void RebuildDeviceList()
    {
        var previous = deviceIndex;
        loading = true;
        try
        {
            deviceBindingList.BeginUpdate();
            deviceBindingList.Items.Clear();
            foreach (var binding in draft.Bindings)
            {
                deviceBindingList.Items.Add(FormatDeviceBinding(binding));
            }

            deviceBindingList.EndUpdate();

            if (draft.Bindings.Count == 0)
            {
                deviceBindingList.SelectedIndex = -1;
                deviceIndex = -1;
            }
            else
            {
                deviceBindingList.SelectedIndex =
                    previous >= 0 && previous < draft.Bindings.Count
                        ? previous
                        : 0;
                deviceIndex = deviceBindingList.SelectedIndex;
            }
        }
        finally
        {
            loading = false;
        }

        LoadDeviceBinding(deviceIndex);
    }

    private void RebuildProcessList()
    {
        var previous = processIndex;
        loading = true;
        try
        {
            processBindingList.BeginUpdate();
            processBindingList.Items.Clear();
            foreach (var binding in draft.ProcessBindings)
            {
                processBindingList.Items.Add(FormatProcessBinding(binding));
            }

            processBindingList.EndUpdate();

            if (draft.ProcessBindings.Count == 0)
            {
                processBindingList.SelectedIndex = -1;
                processIndex = -1;
            }
            else
            {
                processBindingList.SelectedIndex =
                    previous >= 0 && previous < draft.ProcessBindings.Count
                        ? previous
                        : 0;
                processIndex = processBindingList.SelectedIndex;
            }
        }
        finally
        {
            loading = false;
        }

        LoadProcessBinding(processIndex);
    }

    private void LoadDeviceBinding(int index)
    {
        deviceIndex = index;
        loading = true;
        try
        {
            if (index < 0 || index >= draft.Bindings.Count)
            {
                deviceDetailPanel.Enabled = false;
                deviceNameTextBox.Text = string.Empty;
                deviceHotkeyEditor.Hotkey = string.Empty;
                primaryDevicePicker.SetDevices(activeDevices, new DeviceReference());
                backupDevicePicker.SetDevices(activeDevices, new DeviceReference());
            }
            else
            {
                deviceDetailPanel.Enabled = true;
                var binding = draft.Bindings[index];
                deviceNameTextBox.Text = binding.Name;
                deviceHotkeyEditor.Hotkey = binding.Hotkey;
                primaryDevicePicker.SetDevices(activeDevices, binding.PrimaryDevice);
                backupDevicePicker.SetDevices(activeDevices, binding.BackupDevice);
            }
        }
        finally
        {
            loading = false;
        }

        UpdateUiState();
    }

    private void LoadProcessBinding(int index)
    {
        processIndex = index;
        loading = true;
        try
        {
            if (index < 0 || index >= draft.ProcessBindings.Count)
            {
                processDetailPanel.Enabled = false;
                processNameTextBox.Text = string.Empty;
                processHotkeyEditor.Hotkey = string.Empty;
                processPathTextBox.Text = string.Empty;
                processRestoreCheckBox.Checked = true;
            }
            else
            {
                processDetailPanel.Enabled = true;
                var binding = draft.ProcessBindings[index];
                processNameTextBox.Text = binding.Name;
                processHotkeyEditor.Hotkey = binding.Hotkey;
                processPathTextBox.Text = binding.ExecutablePath;
                processRestoreCheckBox.Checked = binding.RestoreOnExit;
            }
        }
        finally
        {
            loading = false;
        }

        UpdateUiState();
    }

    private void UpdatePickersForSelectedBinding()
    {
        if (deviceIndex < 0 || deviceIndex >= draft.Bindings.Count)
        {
            primaryDevicePicker.SetDevices(activeDevices, new DeviceReference());
            backupDevicePicker.SetDevices(activeDevices, new DeviceReference());
            return;
        }

        var binding = draft.Bindings[deviceIndex];
        primaryDevicePicker.SetDevices(activeDevices, binding.PrimaryDevice);
        backupDevicePicker.SetDevices(activeDevices, binding.BackupDevice);
    }

    private static string FormatDeviceBinding(HotkeyBindingDraft binding)
    {
        var name = string.IsNullOrWhiteSpace(binding.Name)
            ? "(未命名)"
            : binding.Name;
        var hotkey = string.IsNullOrWhiteSpace(binding.Hotkey)
            ? "(未设置)"
            : binding.Hotkey;
        return $"{name}    {hotkey}";
    }

    private static string FormatProcessBinding(ProcessMuteBindingDraft binding)
    {
        var name = string.IsNullOrWhiteSpace(binding.Name)
            ? "(未命名)"
            : binding.Name;
        var hotkey = string.IsNullOrWhiteSpace(binding.Hotkey)
            ? "(未设置)"
            : binding.Hotkey;
        return $"{name}    {hotkey}";
    }

    private void HandleDeviceSelectionChanged(
        object? sender,
        EventArgs eventArgs)
    {
        if (loading)
        {
            return;
        }

        CommitDeviceBinding();
        LoadDeviceBinding(deviceBindingList.SelectedIndex);
    }

    private void HandleProcessSelectionChanged(
        object? sender,
        EventArgs eventArgs)
    {
        if (loading)
        {
            return;
        }

        CommitProcessBinding();
        LoadProcessBinding(processBindingList.SelectedIndex);
    }

    private void CommitDeviceBinding()
    {
        if (loading ||
            deviceIndex < 0 ||
            deviceIndex >= draft.Bindings.Count)
        {
            return;
        }

        var binding = draft.Bindings[deviceIndex];
        var name = deviceNameTextBox.Text.Trim();
        var hotkey = deviceHotkeyEditor.Hotkey;
        var primary = primaryDevicePicker.SelectedDevice ??
            new DeviceReference();
        var backup = backupDevicePicker.SelectedDevice ??
            new DeviceReference();

        if (string.Equals(binding.Name, name, StringComparison.Ordinal) &&
            string.Equals(binding.Hotkey, hotkey, StringComparison.Ordinal) &&
            Equals(binding.PrimaryDevice, primary) &&
            Equals(binding.BackupDevice, backup))
        {
            return;
        }

        binding.Name = name;
        binding.Hotkey = hotkey;
        binding.PrimaryDevice = primary;
        binding.BackupDevice = backup;

        if (deviceIndex < deviceBindingList.Items.Count)
        {
            deviceBindingList.Items[deviceIndex] =
                FormatDeviceBinding(binding);
        }

        MarkDirty();
    }

    private void CommitProcessBinding()
    {
        if (loading ||
            processIndex < 0 ||
            processIndex >= draft.ProcessBindings.Count)
        {
            return;
        }

        var binding = draft.ProcessBindings[processIndex];
        var name = processNameTextBox.Text.Trim();
        var hotkey = processHotkeyEditor.Hotkey;
        var path = processPathTextBox.Text.Trim();
        var restoreOnExit = processRestoreCheckBox.Checked;

        if (string.Equals(binding.Name, name, StringComparison.Ordinal) &&
            string.Equals(binding.Hotkey, hotkey, StringComparison.Ordinal) &&
            string.Equals(
                binding.ExecutablePath,
                path,
                StringComparison.OrdinalIgnoreCase) &&
            binding.RestoreOnExit == restoreOnExit)
        {
            return;
        }

        binding.Name = name;
        binding.Hotkey = hotkey;
        binding.ExecutablePath = path;
        binding.RestoreOnExit = restoreOnExit;

        if (processIndex < processBindingList.Items.Count)
        {
            processBindingList.Items[processIndex] =
                FormatProcessBinding(binding);
        }

        MarkDirty();
    }

    private void MarkDirty()
    {
        if (loading)
        {
            return;
        }

        dirty = true;
        statusLabel.Text = "有未应用的修改。";
        UpdateUiState();
    }

    private void HandleAddDeviceBinding(object? sender, EventArgs eventArgs)
    {
        CommitDeviceBinding();
        draft.Bindings.Add(
            new HotkeyBindingDraft
            {
                Name = "新的设备绑定",
                Hotkey = "Ctrl+Alt+F2",
            });
        deviceIndex = draft.Bindings.Count - 1;
        dirty = true;
        RebuildDeviceList();
        statusLabel.Text = "已新增设备绑定，请完善后应用。";
        UpdateUiState();
    }

    private void HandleDeleteDeviceBinding(
        object? sender,
        EventArgs eventArgs)
    {
        if (deviceIndex < 0 || deviceIndex >= draft.Bindings.Count)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "确定删除当前设备绑定吗？",
            "删除设备绑定",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (result != DialogResult.Yes)
        {
            return;
        }

        draft.Bindings.RemoveAt(deviceIndex);
        deviceIndex = Math.Min(deviceIndex, draft.Bindings.Count - 1);
        dirty = true;
        RebuildDeviceList();
        statusLabel.Text = "已删除设备绑定。";
        UpdateUiState();
    }

    private void HandleAddProcessBinding(object? sender, EventArgs eventArgs)
    {
        CommitProcessBinding();
        draft.ProcessBindings.Add(
            new ProcessMuteBindingDraft
            {
                Name = "新的应用静音",
                Hotkey = "Ctrl+Alt+M",
                RestoreOnExit = true,
            });
        processIndex = draft.ProcessBindings.Count - 1;
        dirty = true;
        RebuildProcessList();
        statusLabel.Text = "已新增应用静音绑定，请完善后应用。";
        UpdateUiState();
    }

    private void HandleDeleteProcessBinding(
        object? sender,
        EventArgs eventArgs)
    {
        if (processIndex < 0 ||
            processIndex >= draft.ProcessBindings.Count)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "确定删除当前应用静音绑定吗？",
            "删除应用静音绑定",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (result != DialogResult.Yes)
        {
            return;
        }

        draft.ProcessBindings.RemoveAt(processIndex);
        processIndex = Math.Min(
            processIndex,
            draft.ProcessBindings.Count - 1);
        dirty = true;
        RebuildProcessList();
        statusLabel.Text = "已删除应用静音绑定。";
        UpdateUiState();
    }

    private void HandleBrowseProcessPath(object? sender, EventArgs eventArgs)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "选择要静音的程序",
            Filter = "可执行文件 (*.exe)|*.exe|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            processPathTextBox.Text = dialog.FileName;
            CommitProcessBinding();
        }
    }

    private void HandleSelectProcessFromSessions(
        object? sender,
        EventArgs eventArgs)
    {
        using var dialog = new AudioSessionPickerDialog(sessionService);
        if (dialog.ShowDialog(this) == DialogResult.OK &&
            !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            processPathTextBox.Text = dialog.SelectedPath;
            CommitProcessBinding();
        }
    }

    private void HandleStartWithWindowsChanged(
        object? sender,
        EventArgs eventArgs)
    {
        if (loading)
        {
            return;
        }

        draft.StartWithWindows = startWithWindowsCheckBox.Checked;
        MarkDirty();
    }

    private void HandleNotificationsChanged(
        object? sender,
        EventArgs eventArgs)
    {
        if (loading)
        {
            return;
        }

        draft.ShowSuccessNotifications = notificationsCheckBox.Checked;
        MarkDirty();
    }

    private void HandleApply(object? sender, EventArgs eventArgs)
    {
        if (applying)
        {
            return;
        }

        CommitDeviceBinding();
        CommitProcessBinding();

        var configuration = draft.ToConfiguration();
        var validationErrors =
            ConfigurationValidator.Validate(configuration);
        if (validationErrors.Count > 0)
        {
            ShowErrors(validationErrors);
            return;
        }

        applying = true;
        UpdateUiState();
        try
        {
            var result = controller.Apply(configuration);
            if (!result.Succeeded)
            {
                ShowErrors(result.Errors);
                return;
            }

            draft = ConfigurationDraft.FromConfiguration(result.Configuration);
            dirty = false;
            statusLabel.Text = "配置已应用。";
        }
        catch (Exception exception)
        {
            logger.Error("从设置窗口应用配置失败。", exception);
            MessageBox.Show(
                this,
                $"应用配置失败：{exception.Message}",
                "应用失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            statusLabel.Text = "应用配置失败。";
        }
        finally
        {
            applying = false;
            UpdateUiState();
        }
    }

    private void HandleReloadFromDisk(object? sender, EventArgs eventArgs)
    {
        if (applying)
        {
            return;
        }

        if (dirty)
        {
            var confirm = MessageBox.Show(
                this,
                "当前有未应用的修改，重新加载会丢弃这些修改。继续吗？",
                "重新加载配置",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes)
            {
                return;
            }
        }

        var result = controller.Reload();
        if (!result.Succeeded)
        {
            ShowErrors(result.Errors);
            return;
        }

        draft = ConfigurationDraft.FromConfiguration(result.Configuration);
        deviceIndex = draft.Bindings.Count > 0 ? 0 : -1;
        processIndex = draft.ProcessBindings.Count > 0 ? 0 : -1;
        LoadDraft();
        statusLabel.Text = "已从磁盘重新加载配置。";
    }

    private void HandleOpenConfig(object? sender, EventArgs eventArgs)
    {
        try
        {
            OpenPath(controller.ConfigurationPath);
        }
        catch (Exception exception)
        {
            ShowError("打开配置文件失败", exception);
        }
    }

    private void HandleExportDevices(object? sender, EventArgs eventArgs)
    {
        try
        {
            var path = deviceExportService.Export(paths.DeviceExportPath);
            logger.Information($"已导出设备列表：{path}");
            OpenPath(path);
        }
        catch (Exception exception)
        {
            logger.Error("导出设备列表失败。", exception);
            ShowError("导出设备列表失败", exception);
        }
    }

    private void HandleExportSessions(object? sender, EventArgs eventArgs)
    {
        try
        {
            var path = audioSessionExportService.Export(
                paths.AudioSessionExportPath);
            logger.Information($"已导出活动音频会话：{path}");
            OpenPath(path);
        }
        catch (Exception exception)
        {
            logger.Error("导出活动音频会话失败。", exception);
            ShowError("导出活动音频会话失败", exception);
        }
    }

    private async void HandleRestoreAll(object? sender, EventArgs eventArgs)
    {
        restoreAllButton.Enabled = false;
        try
        {
            await processMuteOrchestrator.RestoreAllAsync(
                respectRestoreOnExit: false);
            statusLabel.Text = "已尝试恢复全部由本工具静音的应用会话。";
        }
        catch (Exception exception)
        {
            logger.Error("恢复全部应用音量失败。", exception);
            ShowError("恢复全部应用音量失败", exception);
        }
        finally
        {
            if (!IsDisposed)
            {
                restoreAllButton.Enabled = true;
            }
        }
    }

    private void HandleOpenLogs(object? sender, EventArgs eventArgs)
    {
        try
        {
            OpenPath(paths.LogDirectory);
        }
        catch (Exception exception)
        {
            ShowError("打开日志目录失败", exception);
        }
    }

    private void ShowErrors(IReadOnlyList<string> errors)
    {
        statusLabel.Text = $"配置未应用：{errors.Count} 个错误。";
        MessageBox.Show(
            this,
            string.Join(Environment.NewLine, errors),
            "配置校验失败",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void ShowError(string title, Exception exception)
    {
        MessageBox.Show(
            this,
            $"{title}：{exception.Message}",
            title,
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private void UpdateUiState()
    {
        applyButton.Enabled = dirty && !applying;
        closeButton.Enabled = !applying;
        deviceTabPage.Enabled = !applying;
        processTabPage.Enabled = !applying;
        generalTabPage.Enabled = !applying;
        deviceDeleteButton.Enabled =
            !applying && deviceIndex >= 0;
        processDeleteButton.Enabled =
            !applying && processIndex >= 0;
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (!dirty || applying)
        {
            return;
        }

        var result = MessageBox.Show(
            this,
            "有未应用的修改，确定关闭设置窗口吗？",
            "Win Audio Switcher",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);
        if (result != DialogResult.Yes)
        {
            e.Cancel = true;
        }
    }

    private static void OpenPath(string path)
    {
        _ = Process.Start(
            new ProcessStartInfo
            {
                FileName = path,
                UseShellExecute = true,
            });
    }
}
