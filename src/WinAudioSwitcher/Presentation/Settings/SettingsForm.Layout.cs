namespace ElevenMTB.WinAudioSwitcher.Presentation.Settings;

internal sealed partial class SettingsForm
{
    private readonly TabControl tabs = new();
    private readonly TabPage deviceTabPage = new("设备切换");
    private readonly TabPage processTabPage = new("应用静音");
    private readonly TabPage generalTabPage = new("常规");

    private readonly ListBox deviceBindingList = new();
    private readonly Button deviceAddButton = new();
    private readonly Button deviceDeleteButton = new();
    private readonly Button deviceRefreshButton = new();
    private readonly Panel deviceDetailPanel = new();
    private readonly TextBox deviceNameTextBox = new();
    private readonly HotkeyEditorControl deviceHotkeyEditor = new();
    private readonly DevicePickerControl primaryDevicePicker = new();
    private readonly DevicePickerControl backupDevicePicker = new();
    private readonly Label deviceHintLabel = new();

    private readonly ListBox processBindingList = new();
    private readonly Button processAddButton = new();
    private readonly Button processDeleteButton = new();
    private readonly Panel processDetailPanel = new();
    private readonly TextBox processNameTextBox = new();
    private readonly HotkeyEditorControl processHotkeyEditor = new();
    private readonly TextBox processPathTextBox = new();
    private readonly Button processBrowseButton = new();
    private readonly Button processSessionsButton = new();
    private readonly CheckBox processRestoreCheckBox = new();
    private readonly CheckBox processMatchAllCheckBox = new();
    private readonly Label processHintLabel = new();

    private readonly CheckBox startWithWindowsCheckBox = new();
    private readonly CheckBox notificationsCheckBox = new();
    private readonly Label configPathLabel = new();
    private readonly Button openConfigButton = new();
    private readonly Button reloadButton = new();
    private readonly Button exportDevicesButton = new();
    private readonly Button exportSessionsButton = new();
    private readonly Button restoreAllButton = new();
    private readonly Button openLogsButton = new();
    private readonly Label logPathLabel = new();
    private readonly Label versionLabel = new();

    private readonly Label statusLabel = new();
    private readonly Button applyButton = new();
    private readonly Button closeButton = new();

    private void InitializeWindow()
    {
        Text = "Win Audio Switcher 设置";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(920, 640);
        MinimumSize = new Size(820, 560);
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Icon = SystemIcons.Application;
        FormClosing += HandleFormClosing;
    }

    private void BuildLayout()
    {
        SuspendLayout();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(10),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));

        tabs.Dock = DockStyle.Fill;
        tabs.Padding = new Point(12, 6);
        deviceTabPage.Padding = new Padding(8);
        processTabPage.Padding = new Padding(8);
        generalTabPage.Padding = new Padding(8);
        deviceTabPage.UseVisualStyleBackColor = true;
        processTabPage.UseVisualStyleBackColor = true;
        generalTabPage.UseVisualStyleBackColor = true;
        tabs.TabPages.Add(deviceTabPage);
        tabs.TabPages.Add(processTabPage);
        tabs.TabPages.Add(generalTabPage);

        deviceTabPage.Controls.Add(BuildDeviceTab());
        processTabPage.Controls.Add(BuildProcessTab());
        generalTabPage.Controls.Add(BuildGeneralTab());

        root.Controls.Add(tabs, 0, 0);
        root.Controls.Add(BuildBottomBar(), 0, 1);
        Controls.Add(root);

        ResumeLayout(true);
        AcceptButton = applyButton;
        CancelButton = closeButton;
    }

    private Control BuildDeviceTab()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        deviceBindingList.Dock = DockStyle.Fill;
        deviceBindingList.IntegralHeight = false;
        deviceBindingList.HorizontalScrollbar = true;
        deviceBindingList.SelectedIndexChanged += HandleDeviceSelectionChanged;

        deviceAddButton.Text = "新增";
        deviceAddButton.AutoSize = true;
        deviceAddButton.MinimumSize = new Size(64, 28);
        deviceAddButton.Click += HandleAddDeviceBinding;

        deviceDeleteButton.Text = "删除";
        deviceDeleteButton.AutoSize = true;
        deviceDeleteButton.MinimumSize = new Size(64, 28);
        deviceDeleteButton.Enabled = false;
        deviceDeleteButton.Click += HandleDeleteDeviceBinding;

        deviceRefreshButton.Text = "刷新设备";
        deviceRefreshButton.AutoSize = true;
        deviceRefreshButton.MinimumSize = new Size(84, 28);
        deviceRefreshButton.Click += async (_, _) => await RefreshDevicesAsync();

        layout.Controls.Add(
            BuildListSection(
                deviceBindingList,
                deviceAddButton,
                deviceDeleteButton,
                deviceRefreshButton),
            0,
            0);
        layout.Controls.Add(BuildDeviceDetail(), 1, 0);
        return layout;
    }

    private Control BuildProcessTab()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        processBindingList.Dock = DockStyle.Fill;
        processBindingList.IntegralHeight = false;
        processBindingList.HorizontalScrollbar = true;
        processBindingList.SelectedIndexChanged += HandleProcessSelectionChanged;

        processAddButton.Text = "新增";
        processAddButton.AutoSize = true;
        processAddButton.MinimumSize = new Size(64, 28);
        processAddButton.Click += HandleAddProcessBinding;

        processDeleteButton.Text = "删除";
        processDeleteButton.AutoSize = true;
        processDeleteButton.MinimumSize = new Size(64, 28);
        processDeleteButton.Enabled = false;
        processDeleteButton.Click += HandleDeleteProcessBinding;

        layout.Controls.Add(
            BuildListSection(
                processBindingList,
                processAddButton,
                processDeleteButton,
                null),
            0,
            0);
        layout.Controls.Add(BuildProcessDetail(), 1, 0);
        return layout;
    }

    private static Control BuildListSection(
        ListBox list,
        Button addButton,
        Button deleteButton,
        Button? extraButton)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0, 0, 8, 0),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 2, 0, 4),
        };
        buttons.Controls.Add(addButton);
        buttons.Controls.Add(deleteButton);
        if (extraButton is not null)
        {
            buttons.Controls.Add(extraButton);
        }

        table.Controls.Add(buttons, 0, 0);
        table.Controls.Add(list, 0, 1);
        return table;
    }

    private Control BuildDeviceDetail()
    {
        deviceDetailPanel.Dock = DockStyle.Fill;
        deviceDetailPanel.Padding = new Padding(12, 4, 4, 4);
        deviceDetailPanel.AutoScroll = true;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 5,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < 4; index++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        }

        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        deviceNameTextBox.Dock = DockStyle.Fill;
        deviceNameTextBox.TextChanged += (_, _) => CommitDeviceBinding();
        deviceHotkeyEditor.Dock = DockStyle.Fill;
        deviceHotkeyEditor.ValueChanged += (_, _) => CommitDeviceBinding();
        primaryDevicePicker.Dock = DockStyle.Fill;
        primaryDevicePicker.ValueChanged += (_, _) => CommitDeviceBinding();
        backupDevicePicker.Dock = DockStyle.Fill;
        backupDevicePicker.ValueChanged += (_, _) => CommitDeviceBinding();

        deviceHintLabel.Text =
            "设备列表显示当前可用设备；已离线的配置会保留。找不到设备时可点“手动...”输入 ID 或名称。";
        deviceHintLabel.Dock = DockStyle.Fill;
        deviceHintLabel.ForeColor = SystemColors.GrayText;
        deviceHintLabel.AutoSize = false;

        table.Controls.Add(CreateFieldLabel("名称"), 0, 0);
        table.Controls.Add(deviceNameTextBox, 1, 0);
        table.Controls.Add(CreateFieldLabel("快捷键"), 0, 1);
        table.Controls.Add(deviceHotkeyEditor, 1, 1);
        table.Controls.Add(CreateFieldLabel("主设备"), 0, 2);
        table.Controls.Add(primaryDevicePicker, 1, 2);
        table.Controls.Add(CreateFieldLabel("备用设备"), 0, 3);
        table.Controls.Add(backupDevicePicker, 1, 3);
        table.Controls.Add(deviceHintLabel, 0, 4);
        table.SetColumnSpan(deviceHintLabel, 2);

        deviceDetailPanel.Controls.Add(table);
        return deviceDetailPanel;
    }

    private Control BuildProcessDetail()
    {
        processDetailPanel.Dock = DockStyle.Fill;
        processDetailPanel.Padding = new Padding(12, 4, 4, 4);
        processDetailPanel.AutoScroll = true;

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 6,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < 5; index++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        }

        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        processNameTextBox.Dock = DockStyle.Fill;
        processNameTextBox.TextChanged += (_, _) => CommitProcessBinding();
        processHotkeyEditor.Dock = DockStyle.Fill;
        processHotkeyEditor.ValueChanged += (_, _) => CommitProcessBinding();
        processPathTextBox.Dock = DockStyle.Fill;
        processPathTextBox.TextChanged += (_, _) => CommitProcessBinding();

        processBrowseButton.Text = "浏览...";
        processBrowseButton.AutoSize = true;
        processBrowseButton.MinimumSize = new Size(72, 28);
        processBrowseButton.Click += HandleBrowseProcessPath;

        processSessionsButton.Text = "从会话选择...";
        processSessionsButton.AutoSize = true;
        processSessionsButton.MinimumSize = new Size(110, 28);
        processSessionsButton.Click += HandleSelectProcessFromSessions;

        var pathLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
        };
        pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pathLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pathLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        pathLayout.Controls.Add(processPathTextBox, 0, 0);
        pathLayout.Controls.Add(processBrowseButton, 1, 0);
        pathLayout.Controls.Add(processSessionsButton, 2, 0);

        processRestoreCheckBox.Text = "退出时恢复音量";
        processRestoreCheckBox.AutoSize = true;
        processRestoreCheckBox.Margin = new Padding(0, 6, 16, 0);
        processRestoreCheckBox.CheckedChanged +=
            (_, _) => CommitProcessBinding();

        processMatchAllCheckBox.Text = "匹配所有实例（当前版本固定）";
        processMatchAllCheckBox.AutoSize = true;
        processMatchAllCheckBox.Checked = true;
        processMatchAllCheckBox.Enabled = false;
        processMatchAllCheckBox.Margin = new Padding(0, 6, 0, 0);

        var options = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };
        options.Controls.Add(processRestoreCheckBox);
        options.Controls.Add(processMatchAllCheckBox);

        processHintLabel.Text =
            "按 EXE 完整路径匹配；快捷键第一次按下静音，再按一次恢复。";
        processHintLabel.Dock = DockStyle.Fill;
        processHintLabel.ForeColor = SystemColors.GrayText;
        processHintLabel.AutoSize = false;

        table.Controls.Add(CreateFieldLabel("名称"), 0, 0);
        table.Controls.Add(processNameTextBox, 1, 0);
        table.Controls.Add(CreateFieldLabel("快捷键"), 0, 1);
        table.Controls.Add(processHotkeyEditor, 1, 1);
        table.Controls.Add(CreateFieldLabel("程序路径"), 0, 2);
        table.Controls.Add(pathLayout, 1, 2);
        table.Controls.Add(CreateFieldLabel("选项"), 0, 3);
        table.Controls.Add(options, 1, 3);
        table.Controls.Add(processHintLabel, 0, 4);
        table.SetColumnSpan(processHintLabel, 2);

        processDetailPanel.Controls.Add(table);
        return processDetailPanel;
    }

    private Control BuildGeneralTab()
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(4),
            AutoScroll = true,
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var index = 0; index < 3; index++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }

        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        table.Controls.Add(BuildStartupGroup(), 0, 0);
        table.Controls.Add(BuildConfigGroup(), 0, 1);
        table.Controls.Add(BuildMaintenanceGroup(), 0, 2);
        table.Controls.Add(BuildAboutGroup(), 0, 3);
        return table;
    }

    private Control BuildStartupGroup()
    {
        var group = new GroupBox
        {
            Text = "启动与通知",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(12),
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
        };

        startWithWindowsCheckBox.Text = "登录 Windows 时自动启动";
        startWithWindowsCheckBox.AutoSize = true;
        startWithWindowsCheckBox.Margin = new Padding(0, 0, 0, 8);
        startWithWindowsCheckBox.CheckedChanged +=
            HandleStartWithWindowsChanged;

        notificationsCheckBox.Text = "切换成功时显示通知";
        notificationsCheckBox.AutoSize = true;
        notificationsCheckBox.CheckedChanged +=
            HandleNotificationsChanged;

        flow.Controls.Add(startWithWindowsCheckBox);
        flow.Controls.Add(notificationsCheckBox);
        group.Controls.Add(flow);
        return group;
    }

    private Control BuildConfigGroup()
    {
        var group = new GroupBox
        {
            Text = "配置文件",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(12),
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
        };

        configPathLabel.Text = controller.ConfigurationPath;
        configPathLabel.AutoSize = false;
        configPathLabel.Width = 720;
        configPathLabel.Height = 22;
        configPathLabel.AutoEllipsis = true;
        configPathLabel.ForeColor = SystemColors.GrayText;

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
        };
        openConfigButton.Text = "打开配置文件";
        openConfigButton.AutoSize = true;
        openConfigButton.MinimumSize = new Size(100, 28);
        openConfigButton.Click += HandleOpenConfig;
        reloadButton.Text = "从磁盘重新加载";
        reloadButton.AutoSize = true;
        reloadButton.MinimumSize = new Size(110, 28);
        reloadButton.Click += HandleReloadFromDisk;
        buttons.Controls.Add(openConfigButton);
        buttons.Controls.Add(reloadButton);

        flow.Controls.Add(configPathLabel);
        flow.Controls.Add(buttons);
        group.Controls.Add(flow);
        return group;
    }

    private Control BuildMaintenanceGroup()
    {
        var group = new GroupBox
        {
            Text = "维护",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(12),
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
        };

        exportDevicesButton.Text = "导出设备列表";
        exportDevicesButton.AutoSize = true;
        exportDevicesButton.MinimumSize = new Size(110, 28);
        exportDevicesButton.Click += HandleExportDevices;
        exportSessionsButton.Text = "导出活动会话";
        exportSessionsButton.AutoSize = true;
        exportSessionsButton.MinimumSize = new Size(110, 28);
        exportSessionsButton.Click += HandleExportSessions;
        restoreAllButton.Text = "恢复全部应用音量";
        restoreAllButton.AutoSize = true;
        restoreAllButton.MinimumSize = new Size(130, 28);
        restoreAllButton.Click += HandleRestoreAll;
        openLogsButton.Text = "打开日志目录";
        openLogsButton.AutoSize = true;
        openLogsButton.MinimumSize = new Size(110, 28);
        openLogsButton.Click += HandleOpenLogs;

        flow.Controls.Add(exportDevicesButton);
        flow.Controls.Add(exportSessionsButton);
        flow.Controls.Add(restoreAllButton);
        flow.Controls.Add(openLogsButton);
        group.Controls.Add(flow);
        return group;
    }

    private Control BuildAboutGroup()
    {
        var group = new GroupBox
        {
            Text = "关于",
            Dock = DockStyle.Top,
            AutoSize = true,
            Padding = new Padding(12),
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
        };

        versionLabel.Text =
            $"版本 {System.Windows.Forms.Application.ProductVersion}";
        versionLabel.AutoSize = true;
        logPathLabel.Text = $"日志：{paths.LogDirectory}";
        logPathLabel.AutoSize = false;
        logPathLabel.Width = 720;
        logPathLabel.Height = 22;
        logPathLabel.AutoEllipsis = true;
        logPathLabel.ForeColor = SystemColors.GrayText;

        flow.Controls.Add(versionLabel);
        flow.Controls.Add(logPathLabel);
        group.Controls.Add(flow);
        return group;
    }

    private Control BuildBottomBar()
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0, 8, 0, 0),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        statusLabel.Text = "已加载当前配置。";
        statusLabel.Dock = DockStyle.Fill;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        statusLabel.AutoSize = false;

        applyButton.Text = "应用";
        applyButton.AutoSize = true;
        applyButton.MinimumSize = new Size(88, 30);
        applyButton.Enabled = false;
        applyButton.Click += HandleApply;

        closeButton.Text = "关闭";
        closeButton.AutoSize = true;
        closeButton.MinimumSize = new Size(88, 30);
        closeButton.Click += (_, _) => Close();

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
        };
        buttons.Controls.Add(applyButton);
        buttons.Controls.Add(closeButton);

        table.Controls.Add(statusLabel, 0, 0);
        table.Controls.Add(buttons, 1, 0);
        return table;
    }

    private static Label CreateFieldLabel(string text) =>
        new()
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false,
        };
}
