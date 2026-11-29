using ElevenMTB.WinAudioSwitcher.Infrastructure.Audio;

namespace ElevenMTB.WinAudioSwitcher.Presentation.Settings;

internal sealed class AudioSessionPickerDialog : Form
{
    private readonly CoreAudioSessionService sessionService;
    private readonly ListView sessionList = new();
    private readonly Label statusLabel = new();
    private readonly Button okButton = new();
    private bool loading;

    public AudioSessionPickerDialog(CoreAudioSessionService sessionService)
    {
        this.sessionService = sessionService;

        Text = "从活动音频会话选择程序";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(820, 440);
        MinimumSize = new Size(640, 320);
        Font = new Font("Segoe UI", 9F);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12),
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        sessionList.Dock = DockStyle.Fill;
        sessionList.View = View.Details;
        sessionList.FullRowSelect = true;
        sessionList.MultiSelect = false;
        sessionList.HideSelection = false;
        sessionList.Columns.Add("程序", 180);
        sessionList.Columns.Add("可执行文件", 360);
        sessionList.Columns.Add("播放设备", 180);
        sessionList.Columns.Add("状态", 100);
        sessionList.SelectedIndexChanged += (_, _) =>
        {
            okButton.Enabled =
                !loading && sessionList.SelectedItems.Count > 0;
        };
        sessionList.DoubleClick += (_, _) => ConfirmSelection();

        statusLabel.Text = "正在读取活动音频会话...";
        statusLabel.Dock = DockStyle.Fill;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
        };
        okButton.Text = "使用此程序";
        okButton.AutoSize = true;
        okButton.MinimumSize = new Size(110, 28);
        okButton.Enabled = false;
        okButton.Click += (_, _) => ConfirmSelection();

        var cancelButton = new Button
        {
            Text = "取消",
            DialogResult = DialogResult.Cancel,
            AutoSize = true,
            MinimumSize = new Size(80, 28),
        };
        buttons.Controls.Add(okButton);
        buttons.Controls.Add(cancelButton);

        root.Controls.Add(sessionList, 0, 0);
        root.Controls.Add(statusLabel, 0, 1);
        root.Controls.Add(buttons, 0, 2);
        Controls.Add(root);
        CancelButton = cancelButton;
    }

    public string? SelectedPath { get; private set; }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await LoadSessionsAsync();
    }

    private async Task LoadSessionsAsync()
    {
        loading = true;
        try
        {
            var sessions = await Task.Run(sessionService.EnumerateSessions);
            if (IsDisposed)
            {
                foreach (var session in sessions)
                {
                    session.Dispose();
                }

                return;
            }

            try
            {
                var choices = sessions
                    .Where(session =>
                        !string.IsNullOrWhiteSpace(session.ExecutablePath))
                    .GroupBy(
                        session => session.ExecutablePath!,
                        StringComparer.OrdinalIgnoreCase)
                    .Select(group => group.First())
                    .OrderBy(
                        session => session.ExecutablePath,
                        StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                sessionList.BeginUpdate();
                sessionList.Items.Clear();
                foreach (var session in choices)
                {
                    var item = new ListViewItem(
                        string.IsNullOrWhiteSpace(session.DisplayName)
                            ? "(未命名)"
                            : session.DisplayName);
                    item.SubItems.Add(session.ExecutablePath ?? string.Empty);
                    item.SubItems.Add(session.EndpointName);
                    item.SubItems.Add(session.State);
                    item.Tag = session.ExecutablePath;
                    sessionList.Items.Add(item);
                }

                sessionList.EndUpdate();
                statusLabel.Text = choices.Length == 0
                    ? "没有找到带可执行文件路径的活动音频会话。请先让目标程序播放声音，再重新打开此窗口。"
                    : $"找到 {choices.Length} 个程序。选择后点击“使用此程序”。";
            }
            finally
            {
                foreach (var session in sessions)
                {
                    session.Dispose();
                }
            }
        }
        catch (Exception exception)
        {
            statusLabel.Text = $"读取活动音频会话失败：{exception.Message}";
            MessageBox.Show(
                this,
                statusLabel.Text,
                "读取失败",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            loading = false;
            if (!IsDisposed)
            {
                okButton.Enabled = sessionList.SelectedItems.Count > 0;
            }
        }
    }

    private void ConfirmSelection()
    {
        if (sessionList.SelectedItems.Count == 0)
        {
            return;
        }

        SelectedPath =
            sessionList.SelectedItems[0].Tag as string;
        DialogResult = DialogResult.OK;
        Close();
    }
}
