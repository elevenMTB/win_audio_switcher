using System.ComponentModel;
using ElevenMTB.WinAudioSwitcher.Hotkeys;
using ElevenMTB.WinAudioSwitcher.Models;

namespace ElevenMTB.WinAudioSwitcher.Presentation.Settings;

internal sealed class HotkeyEditorControl : UserControl
{
    private static readonly string[] KeyNames = BuildKeyNames();

    private readonly CheckBox controlModifier = CreateModifier("Ctrl");
    private readonly CheckBox altModifier = CreateModifier("Alt");
    private readonly CheckBox shiftModifier = CreateModifier("Shift");
    private readonly CheckBox winModifier = CreateModifier("Win");
    private readonly ComboBox keySelector = new();
    private bool suppressEvents;

    public HotkeyEditorControl()
    {
        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };

        keySelector.DropDownStyle = ComboBoxStyle.DropDownList;
        keySelector.Width = 100;
        keySelector.Margin = new Padding(6, 0, 0, 0);
        keySelector.Items.AddRange(KeyNames);
        keySelector.SelectedIndexChanged += HandleValueChanged;
        controlModifier.CheckedChanged += HandleValueChanged;
        altModifier.CheckedChanged += HandleValueChanged;
        shiftModifier.CheckedChanged += HandleValueChanged;
        winModifier.CheckedChanged += HandleValueChanged;

        layout.Controls.Add(controlModifier);
        layout.Controls.Add(altModifier);
        layout.Controls.Add(shiftModifier);
        layout.Controls.Add(winModifier);
        layout.Controls.Add(keySelector);
        Controls.Add(layout);

        Height = 30;
        MinimumSize = new Size(280, 30);
    }

    public event EventHandler? ValueChanged;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Hotkey
    {
        get => BuildHotkey();
        set => SetHotkey(value);
    }

    private static string[] BuildKeyNames()
    {
        var keys = new List<string>();
        for (var index = 1; index <= 24; index++)
        {
            if (index != 12)
            {
                keys.Add($"F{index}");
            }
        }

        for (var character = 'A'; character <= 'Z'; character++)
        {
            keys.Add(character.ToString());
        }

        for (var digit = '0'; digit <= '9'; digit++)
        {
            keys.Add(digit.ToString());
        }

        keys.AddRange(
        [
            "Space",
            "PageUp",
            "PageDown",
            "End",
            "Home",
            "Left",
            "Up",
            "Right",
            "Down",
            "Insert",
            "Delete",
        ]);

        return keys.ToArray();
    }

    private static CheckBox CreateModifier(string text) =>
        new()
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 4, 8, 0),
        };

    private void HandleValueChanged(object? sender, EventArgs eventArgs)
    {
        if (!suppressEvents)
        {
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetHotkey(string value)
    {
        suppressEvents = true;
        try
        {
            controlModifier.Checked = false;
            altModifier.Checked = false;
            shiftModifier.Checked = false;
            winModifier.Checked = false;
            keySelector.SelectedIndex = -1;

            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            HotkeyGesture gesture;
            try
            {
                gesture = HotkeyParser.Parse(value);
            }
            catch (FormatException)
            {
                return;
            }

            controlModifier.Checked =
                gesture.Modifiers.HasFlag(HotkeyModifiers.Control);
            altModifier.Checked =
                gesture.Modifiers.HasFlag(HotkeyModifiers.Alt);
            shiftModifier.Checked =
                gesture.Modifiers.HasFlag(HotkeyModifiers.Shift);
            winModifier.Checked =
                gesture.Modifiers.HasFlag(HotkeyModifiers.Win);

            var displayParts = gesture.DisplayName.Split('+');
            var keyName = displayParts[^1];
            if (keySelector.Items.Contains(keyName))
            {
                keySelector.SelectedItem = keyName;
            }
        }
        finally
        {
            suppressEvents = false;
        }
    }

    private string BuildHotkey()
    {
        if (keySelector.SelectedItem is not string keyName)
        {
            return string.Empty;
        }

        var parts = new List<string>(5);
        if (controlModifier.Checked)
        {
            parts.Add("Ctrl");
        }

        if (altModifier.Checked)
        {
            parts.Add("Alt");
        }

        if (shiftModifier.Checked)
        {
            parts.Add("Shift");
        }

        if (winModifier.Checked)
        {
            parts.Add("Win");
        }

        parts.Add(keyName);
        return string.Join('+', parts);
    }
}
