using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Presentation.Settings;

internal sealed class DeviceReferenceDialog : Form
{
    private readonly TextBox idTextBox = new();
    private readonly TextBox nameTextBox = new();

    public DeviceReferenceDialog(DeviceReference? current)
    {
        Text = "手动输入播放设备";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(520, 190);
        Font = new Font("Segoe UI", 9F);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            Padding = new Padding(16),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        idTextBox.Dock = DockStyle.Fill;
        idTextBox.Text = current?.Id ?? string.Empty;
        nameTextBox.Dock = DockStyle.Fill;
        nameTextBox.Text = current?.Name ?? string.Empty;

        layout.Controls.Add(CreateLabel("设备 ID"), 0, 0);
        layout.Controls.Add(idTextBox, 1, 0);
        layout.Controls.Add(CreateLabel("设备名称"), 0, 1);
        layout.Controls.Add(nameTextBox, 1, 1);

        var hint = new Label
        {
            Text = "至少填写一项。通常优先使用设备 ID；名称仅作为 ID 失效后的回退。",
            Dock = DockStyle.Fill,
            ForeColor = SystemColors.GrayText,
            AutoSize = false,
        };
        layout.Controls.Add(hint, 0, 2);
        layout.SetColumnSpan(hint, 2);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
        };
        var okButton = new Button
        {
            Text = "确定",
            DialogResult = DialogResult.OK,
            AutoSize = true,
            MinimumSize = new Size(80, 28),
        };
        okButton.Click += Confirm;
        var cancelButton = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            AutoSize = true,
            MinimumSize = new Size(80, 28),
        };
        buttons.Controls.Add(okButton);
        buttons.Controls.Add(cancelButton);
        layout.Controls.Add(buttons, 0, 3);
        layout.SetColumnSpan(buttons, 2);

        Controls.Add(layout);
        AcceptButton = okButton;
        CancelButton = cancelButton;
    }

    public DeviceReference? Device { get; private set; }

    private static Label CreateLabel(string text) =>
        new()
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false,
        };

    private void Confirm(object? sender, EventArgs eventArgs)
    {
        var id = idTextBox.Text.Trim();
        var name = nameTextBox.Text.Trim();
        if (id.Length == 0 && name.Length == 0)
        {
            MessageBox.Show(
                this,
                "设备 ID 和设备名称至少填写一项。",
                "无法保存",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            DialogResult = DialogResult.None;
            return;
        }

        Device = new DeviceReference
        {
            Id = id.Length == 0 ? null : id,
            Name = name.Length == 0 ? null : name,
        };
        DialogResult = DialogResult.OK;
    }
}
