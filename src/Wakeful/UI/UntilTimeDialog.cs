using System.Globalization;

namespace Wakeful.UI;

/// <summary>Small window that asks for an end time.</summary>
public sealed class UntilTimeDialog : Form
{
    private readonly DateTimePicker _timePicker;

    public UntilTimeDialog(DateTime initialTime)
    {
        Text = "Wakeful";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        // Lets WinForms scale everything below on high-DPI screens.
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);

        _timePicker = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern,
            ShowUpDown = true,
            Width = 110,
            Value = initialTime,
            AccessibleName = "End time",
        };

        var ok = new Button { Text = "Start", DialogResult = DialogResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true };
        AcceptButton = ok;     // Enter
        CancelButton = cancel; // Esc

        Controls.Add(CreateLayout(ok, cancel));
    }

    /// <summary>The chosen time in whole minutes.</summary>
    public TimeOnly SelectedTime => new(_timePicker.Value.Hour, _timePicker.Value.Minute);

    private FlowLayoutPanel CreateLayout(Button ok, Button cancel)
    {
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 16, 0, 0) };
        buttons.Controls.AddRange([ok, cancel]);

        var layout = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            Location = new Point(Padding.Left, Padding.Top),
        };
        layout.Controls.AddRange(
        [
            new Label { Text = "Keep this PC awake until:", AutoSize = true },
            _timePicker,
            new Label { Text = "A time that has already passed means tomorrow.", AutoSize = true },
            buttons,
        ]);
        return layout;
    }
}
