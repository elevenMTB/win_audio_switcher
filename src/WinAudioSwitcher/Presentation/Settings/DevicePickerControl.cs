using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Presentation.Settings;

internal sealed class DevicePickerControl : UserControl
{
    private readonly ComboBox deviceSelector = new();
    private readonly Button manualButton = new();
    private IReadOnlyList<AudioEndpoint> activeDevices = [];
    private DeviceReference? currentValue;
    private bool suppressEvents;

    public DevicePickerControl()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        deviceSelector.Dock = DockStyle.Fill;
        deviceSelector.DropDownStyle = ComboBoxStyle.DropDownList;
        deviceSelector.Margin = new Padding(0, 0, 4, 0);
        deviceSelector.SelectedIndexChanged += HandleSelectionChanged;

        manualButton.Text = "手动...";
        manualButton.AutoSize = true;
        manualButton.MinimumSize = new Size(72, 28);
        manualButton.Margin = new Padding(4, 0, 0, 0);
        manualButton.Click += HandleManualClick;

        layout.Controls.Add(deviceSelector, 0, 0);
        layout.Controls.Add(manualButton, 1, 0);
        Controls.Add(layout);

        Height = 30;
        MinimumSize = new Size(280, 30);
    }

    public event EventHandler? ValueChanged;

    public DeviceReference? SelectedDevice => currentValue;

    public void SetDevices(
        IReadOnlyList<AudioEndpoint> devices,
        DeviceReference? value)
    {
        activeDevices = devices;
        currentValue = value;
        Rebuild();
    }

    public void SetValue(DeviceReference? value)
    {
        currentValue = value;
        Rebuild();
    }

    private void Rebuild()
    {
        suppressEvents = true;
        try
        {
            deviceSelector.Items.Clear();
            deviceSelector.Items.Add(DeviceChoice.None);

            var configured = currentValue;
            var configuredMatch = FindActiveMatch(configured);
            if (configured is { IsEmpty: false } && configuredMatch is null)
            {
                deviceSelector.Items.Add(
                    new DeviceChoice(
                        configured,
                        $"[离线] {FormatReference(configured)}"));
            }

            foreach (var device in activeDevices
                         .OrderBy(
                             endpoint => endpoint.FriendlyName,
                             StringComparer.OrdinalIgnoreCase)
                         .ThenBy(endpoint => endpoint.Id, StringComparer.Ordinal))
            {
                deviceSelector.Items.Add(
                    new DeviceChoice(
                        new DeviceReference
                        {
                            Id = device.Id,
                            Name = device.FriendlyName,
                        },
                        FormatEndpoint(device)));
            }

            deviceSelector.Items.Add(DeviceChoice.Manual);

            if (configured is null || configured.IsEmpty)
            {
                deviceSelector.SelectedItem = DeviceChoice.None;
                return;
            }

            DeviceChoice? selected = null;
            if (configuredMatch is not null)
            {
                selected = deviceSelector.Items
                    .OfType<DeviceChoice>()
                    .FirstOrDefault(choice =>
                        choice.Device is not null &&
                        string.Equals(
                            choice.Device.Id,
                            configuredMatch.Id,
                            StringComparison.Ordinal));
            }

            selected ??= deviceSelector.Items
                .OfType<DeviceChoice>()
                .FirstOrDefault(choice =>
                    choice.Device is not null &&
                    SameDevice(choice.Device, configured));

            deviceSelector.SelectedItem = selected ?? DeviceChoice.None;
        }
        finally
        {
            suppressEvents = false;
        }
    }

    private AudioEndpoint? FindActiveMatch(DeviceReference? reference)
    {
        if (reference is null || string.IsNullOrWhiteSpace(reference.Id))
        {
            return null;
        }

        return activeDevices.FirstOrDefault(device =>
            string.Equals(device.Id, reference.Id, StringComparison.Ordinal));
    }

    private void HandleSelectionChanged(object? sender, EventArgs eventArgs)
    {
        if (suppressEvents || deviceSelector.SelectedItem is not DeviceChoice choice)
        {
            return;
        }

        if (choice.IsManual)
        {
            EditManual();
            return;
        }

        currentValue = choice.IsNone ? new DeviceReference() : choice.Device;
        ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleManualClick(object? sender, EventArgs eventArgs) =>
        EditManual();

    private void EditManual()
    {
        using var dialog = new DeviceReferenceDialog(currentValue);
        var owner = FindForm();
        var result = owner is null
            ? dialog.ShowDialog()
            : dialog.ShowDialog(owner);

        if (result == DialogResult.OK && dialog.Device is not null)
        {
            currentValue = dialog.Device;
            Rebuild();
            ValueChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        Rebuild();
    }

    private static string FormatEndpoint(AudioEndpoint endpoint)
    {
        var suffix = endpoint.Id.Length > 8
            ? endpoint.Id[^8..]
            : endpoint.Id;
        return $"{endpoint.FriendlyName}  [{suffix}]";
    }

    private static string FormatReference(DeviceReference reference)
    {
        var name = string.IsNullOrWhiteSpace(reference.Name)
            ? "未命名设备"
            : reference.Name;
        if (string.IsNullOrWhiteSpace(reference.Id))
        {
            return name;
        }

        var suffix = reference.Id.Length > 8
            ? reference.Id[^8..]
            : reference.Id;
        return $"{name}  [{suffix}]";
    }

    private static bool SameDevice(
        DeviceReference first,
        DeviceReference second)
    {
        if (!string.IsNullOrWhiteSpace(first.Id) &&
            !string.IsNullOrWhiteSpace(second.Id))
        {
            return string.Equals(first.Id, second.Id, StringComparison.Ordinal);
        }

        return !string.IsNullOrWhiteSpace(first.Name) &&
               !string.IsNullOrWhiteSpace(second.Name) &&
               string.Equals(
                   first.Name,
                   second.Name,
                   StringComparison.OrdinalIgnoreCase);
    }

    private sealed class DeviceChoice
    {
        private DeviceChoice(
            DeviceReference? device,
            string display,
            bool isManual,
            bool isNone)
        {
            Device = device;
            Display = display;
            IsManual = isManual;
            IsNone = isNone;
        }

        public DeviceReference? Device { get; }

        public string Display { get; }

        public bool IsManual { get; }

        public bool IsNone { get; }

        public static DeviceChoice Manual { get; } =
            new(null, "手动输入...", isManual: true, isNone: false);

        public static DeviceChoice None { get; } =
            new(null, "（未选择）", isManual: false, isNone: true);

        public DeviceChoice(DeviceReference device, string display)
            : this(device, display, isManual: false, isNone: false)
        {
        }

        public override string ToString() => Display;
    }
}
