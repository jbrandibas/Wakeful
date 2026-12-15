using System.Globalization;
using System.Security;
using Wakeful.Settings;
using Wakeful.Tray;

namespace Wakeful.UI;

/// <summary>
/// The settings window. It shows the values it is given and passes edited ones to the save
/// callback. Closing or minimizing it discards unsaved edits and leaves Wakeful in the tray.
/// </summary>
public sealed class SettingsForm : Form
{
    private static readonly KeepAwakeDuration[] Durations = Enum.GetValues<KeepAwakeDuration>();

    private static readonly DayOfWeek[] WeekFromMonday =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    private AppSettings _original;
    private readonly Action<AppSettings, bool> _save;

    // Dark enough to read easily on the light window background.
    private static readonly Color ActiveGreen = Color.FromArgb(0x10, 0x7C, 0x10);
    private static readonly Color InactiveRed = Color.FromArgb(0xC4, 0x2B, 0x1C);

    private readonly Label _status = CreateLabel("");
    private readonly Label _statusDetail = CreateLabel("");
    private readonly Button _toggle = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly Label _trayHint = CreateLabel("You can also click the tray icon to toggle the status.");

    private readonly RadioButton _systemOnly = CreateRadio(KeepAwakeMode.SystemOnly);
    private readonly RadioButton _systemAndDisplay = CreateRadio(KeepAwakeMode.SystemAndDisplay);
    private readonly RadioButton _simulateActivity = CreateRadio(KeepAwakeMode.SimulateActivity);
    private readonly ComboBox _method = CreateDropDown("Input method", "F15 key", "1-pixel mouse nudge");
    private readonly NumericUpDown _interval = CreateNumber(
        "Interval in seconds", AppSettings.MinIntervalSeconds, AppSettings.MaxIntervalSeconds, step: 30);
    private readonly ComboBox _defaultDuration = CreateDropDown(
        "Default duration", Durations.Select(DisplayText.NameOf).ToArray());

    private readonly CheckBox _scheduleEnabled = CreateCheck("Only be active during these times");
    private readonly CheckBox[] _days = WeekFromMonday.Select(CreateDayCheck).ToArray();
    private readonly DateTimePicker _start = CreateTimePicker("Start time");
    private readonly DateTimePicker _end = CreateTimePicker("End time");

    private readonly CheckBox _batteryEnabled = CreateCheck("Pause when on battery below");
    private readonly NumericUpDown _batteryThreshold = CreateNumber(
        "Battery percent", BatterySettings.MinThresholdPercent, BatterySettings.MaxThresholdPercent, step: 5);

    private readonly CheckBox _startWithWindows = CreateCheck("Start with Windows");
    private readonly CheckBox _startMinimized = CreateCheck("Start minimized to tray");
    private readonly CheckBox _activateOnLaunch = CreateCheck("Activate automatically on launch");
    private readonly CheckBox _showNotifications = CreateCheck("Show notifications");

    private readonly Button _apply = new() { Text = "Apply", AutoSize = true, Enabled = false };

    // What the window showed when it opened or was last applied. Apply is greyed out until
    // the controls differ from this.
    private AppSettings _applied = new();
    private bool _appliedStartWithWindows;

    /// <param name="save">Receives the new settings and whether to start with Windows.</param>
    public SettingsForm(AppSettings settings, bool startWithWindows, Action<AppSettings, bool> save)
    {
        _original = settings;
        _save = save;

        SetUpWindow();
        Controls.Add(CreateLayout());
        ShowValues(settings, startWithWindows);

        _simulateActivity.CheckedChanged += (_, _) => UpdateEnabledControls();
        _scheduleEnabled.CheckedChanged += (_, _) => UpdateEnabledControls();
        _batteryEnabled.CheckedChanged += (_, _) => UpdateEnabledControls();
        UpdateEnabledControls();

        RememberApplied();
        WatchForChanges();
    }

    /// <summary>Raised when the Turn on / Turn off button is clicked. Takes effect at once.</summary>
    public event Action? ToggleClicked;

    public bool StartWithWindows => _startWithWindows.Checked;

    /// <summary>Shows whether the PC is being kept awake right now, and why or for how long.</summary>
    /// <param name="isActive">Keeping the PC awake right now.</param>
    /// <param name="isOn">
    /// Switched on. Can be true while inactive, for example while waiting for the schedule,
    /// so the button offers "Turn off" then too, just like the tray menu.
    /// </param>
    public void ShowStatus(bool isActive, bool isOn, string detail)
    {
        // Called every second. WinForms ignores values that haven't changed, so it won't flicker.
        _status.Text = isActive ? "ACTIVE" : "INACTIVE";
        _status.ForeColor = isActive ? ActiveGreen : InactiveRed;
        _toggle.Text = isOn ? "Turn off" : "Turn on";
        _statusDetail.Text = detail;
    }

    /// <summary>
    /// Shows a mode chosen in the tray menu. That choice is already saved, so it doesn't count
    /// as an unsaved change, and any other unsaved changes in the window are kept.
    /// </summary>
    public void ShowMode(KeepAwakeMode mode)
    {
        _original = _original with { Mode = mode };
        _applied = _applied with { Mode = mode };

        _systemOnly.Checked = mode == KeepAwakeMode.SystemOnly;
        _systemAndDisplay.Checked = mode == KeepAwakeMode.SystemAndDisplay;
        _simulateActivity.Checked = mode == KeepAwakeMode.SimulateActivity;
        UpdateApplyButton();
    }

    /// <summary>The settings as currently shown in the window.</summary>
    public AppSettings ReadValues() => _original with
    {
        Mode = ReadMode(),
        ActivityMethod = (ActivityMethod)_method.SelectedIndex,
        ActivityIntervalSeconds = (int)_interval.Value,
        DefaultDuration = Durations[_defaultDuration.SelectedIndex],
        Schedule = new ScheduleSettings
        {
            Enabled = _scheduleEnabled.Checked,
            Days = WeekFromMonday.Where((_, index) => _days[index].Checked).ToArray(),
            Start = ReadTime(_start),
            End = ReadTime(_end),
        },
        Battery = new BatterySettings
        {
            Enabled = _batteryEnabled.Checked,
            ThresholdPercent = (int)_batteryThreshold.Value,
        },
        StartMinimized = _startMinimized.Checked,
        ActivateOnLaunch = _activateOnLaunch.Checked,
        ShowNotifications = _showNotifications.Checked,
    };

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized)
        {
            Close(); // Wakeful itself keeps running in the tray.
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Icon?.Dispose();
            _status.Font.Dispose();
            _trayHint.Font.Dispose();
        }

        base.Dispose(disposing);
    }

    private void SetUpWindow()
    {
        Text = "Wakeful Settings";
        Icon = AppIcons.Load("active.ico", SystemInformation.IconSize);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        // Lets WinForms scale everything on high-DPI screens.
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(8);
    }

    // ---- Moving values in and out of the controls ----

    private void ShowValues(AppSettings settings, bool startWithWindows)
    {
        _systemOnly.Checked = settings.Mode == KeepAwakeMode.SystemOnly;
        _systemAndDisplay.Checked = settings.Mode == KeepAwakeMode.SystemAndDisplay;
        _simulateActivity.Checked = settings.Mode == KeepAwakeMode.SimulateActivity;
        _method.SelectedIndex = (int)settings.ActivityMethod;
        _interval.Value = settings.ActivityIntervalSeconds;
        _defaultDuration.SelectedIndex = Array.IndexOf(Durations, settings.DefaultDuration);

        _scheduleEnabled.Checked = settings.Schedule.Enabled;
        for (var index = 0; index < _days.Length; index++)
        {
            _days[index].Checked = settings.Schedule.Days.Contains(WeekFromMonday[index]);
        }

        _start.Value = DateTime.Today + settings.Schedule.Start.ToTimeSpan();
        _end.Value = DateTime.Today + settings.Schedule.End.ToTimeSpan();

        _batteryEnabled.Checked = settings.Battery.Enabled;
        _batteryThreshold.Value = settings.Battery.ThresholdPercent;

        _startWithWindows.Checked = startWithWindows;
        _startMinimized.Checked = settings.StartMinimized;
        _activateOnLaunch.Checked = settings.ActivateOnLaunch;
        _showNotifications.Checked = settings.ShowNotifications;
    }

    private KeepAwakeMode ReadMode()
    {
        if (_systemOnly.Checked)
        {
            return KeepAwakeMode.SystemOnly;
        }

        return _simulateActivity.Checked ? KeepAwakeMode.SimulateActivity : KeepAwakeMode.SystemAndDisplay;
    }

    private static TimeOnly ReadTime(DateTimePicker picker) => new(picker.Value.Hour, picker.Value.Minute);

    private void UpdateEnabledControls()
    {
        _method.Enabled = _simulateActivity.Checked;
        _interval.Enabled = _simulateActivity.Checked;

        foreach (var day in _days)
        {
            day.Enabled = _scheduleEnabled.Checked;
        }

        _start.Enabled = _scheduleEnabled.Checked;
        _end.Enabled = _scheduleEnabled.Checked;
        _batteryThreshold.Enabled = _batteryEnabled.Checked;
    }

    // ---- Save and Apply ----

    private void OnSaveClicked(object? sender, EventArgs e)
    {
        if (TrySave())
        {
            Close();
        }
    }

    /// <summary>Saves like Save, but keeps the window open so the status line updates.</summary>
    private void OnApplyClicked(object? sender, EventArgs e)
    {
        if (TrySave())
        {
            RememberApplied();
            UpdateApplyButton();
        }
    }

    /// <summary>Checks and saves the values shown. Returns false, after telling the user, if it can't.</summary>
    private bool TrySave()
    {
        var settings = ReadValues();
        if (settings.Schedule.Enabled && settings.Schedule.Days.Count == 0)
        {
            ShowProblem("Choose at least one day for the schedule, or turn the schedule off.");
            return false;
        }

        try
        {
            _save(settings, StartWithWindows);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            ShowProblem($"Your settings could not be saved.\n\n{ex.Message}");
            return false;
        }

        _original = settings;
        return true;
    }

    private void RememberApplied()
    {
        _applied = ReadValues();
        _appliedStartWithWindows = StartWithWindows;
    }

    /// <summary>Greys out Apply unless something has changed since the last save.</summary>
    private void UpdateApplyButton() =>
        _apply.Enabled = StartWithWindows != _appliedStartWithWindows || !SameSettings(ReadValues(), _applied);

    // Records compare their fields, but the list of days is compared as a list object,
    // not by its contents, so the days are checked separately.
    private static bool SameSettings(AppSettings a, AppSettings b) =>
        a.Schedule.Days.SequenceEqual(b.Schedule.Days)
        && a with { Schedule = a.Schedule with { Days = b.Schedule.Days } } == b;

    /// <summary>Re-checks the Apply button whenever any control changes.</summary>
    private void WatchForChanges()
    {
        CheckBox[] checks =
        [
            _scheduleEnabled, _batteryEnabled, _startWithWindows, _startMinimized,
            _activateOnLaunch, _showNotifications, .. _days,
        ];
        foreach (var check in checks)
        {
            check.CheckedChanged += (_, _) => UpdateApplyButton();
        }

        foreach (var radio in new[] { _systemOnly, _systemAndDisplay, _simulateActivity })
        {
            radio.CheckedChanged += (_, _) => UpdateApplyButton();
        }

        foreach (var dropDown in new[] { _method, _defaultDuration })
        {
            dropDown.SelectedIndexChanged += (_, _) => UpdateApplyButton();
        }

        foreach (var number in new[] { _interval, _batteryThreshold })
        {
            number.ValueChanged += (_, _) => UpdateApplyButton();
        }

        foreach (var picker in new[] { _start, _end })
        {
            picker.ValueChanged += (_, _) => UpdateApplyButton();
        }
    }

    private void ShowProblem(string message) =>
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    // ---- Layout ----

    private TableLayoutPanel CreateLayout()
    {
        // Two columns keep the window short enough for small laptop screens.
        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            Location = new Point(Padding.Left, Padding.Top),
        };
        var status = CreateStatusRow();
        layout.Controls.Add(status, 0, 0);
        layout.SetColumnSpan(status, 2);

        layout.Controls.Add(CreateModeGroup(), 0, 1);
        layout.Controls.Add(CreateScheduleGroup(), 1, 1);
        layout.Controls.Add(CreateBatteryGroup(), 0, 2);
        layout.Controls.Add(CreateGeneralGroup(), 1, 2);

        var buttons = CreateButtons();
        layout.Controls.Add(buttons, 0, 3);
        layout.SetColumnSpan(buttons, 2);
        return layout;
    }

    private FlowLayoutPanel CreateStatusRow()
    {
        _status.Font = new Font(Font, FontStyle.Bold);

        // Room for the longer word, so the button doesn't shift when the status changes.
        _status.MinimumSize = new Size(TextRenderer.MeasureText("INACTIVE", _status.Font).Width, 0);

        // Switches straight away, without Save, like clicking the tray icon.
        _toggle.Click += (_, _) => ToggleClicked?.Invoke();

        var row = CreateRow(CreateLabel("Wakeful Status:"), _status, _toggle, _statusDetail);
        _trayHint.Font = new Font(Font, FontStyle.Italic);

        // Status row on top, the hint underneath.
        var stack = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0, 4, 0, 8),
        };
        stack.Controls.AddRange([row, _trayHint]);
        return stack;
    }

    private GroupBox CreateModeGroup() => CreateGroup(
        "Mode",
        _systemOnly,
        _systemAndDisplay,
        _simulateActivity,
        CreateRow(CreateLabel("Input:"), _method),
        CreateRow(CreateLabel("After"), _interval, CreateLabel("seconds without input")));

    private GroupBox CreateScheduleGroup() => CreateGroup(
        "Schedule",
        _scheduleEnabled,
        CreateRow(_days[..4]),
        CreateRow(_days[4..]),
        CreateRow(CreateLabel("From"), _start, CreateLabel("to"), _end),
        CreateLabel("An end time before the start runs overnight."));

    private GroupBox CreateBatteryGroup() => CreateGroup(
        "Battery and timer",
        CreateRow(_batteryEnabled, _batteryThreshold, CreateLabel("%")),
        CreateRow(CreateLabel("When turned on, stay on for:"), _defaultDuration));

    private GroupBox CreateGeneralGroup() => CreateGroup(
        "General", _startWithWindows, _startMinimized, _activateOnLaunch, _showNotifications);

    private FlowLayoutPanel CreateButtons()
    {
        var save = new Button { Text = "Save", AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true };
        save.Click += OnSaveClicked;
        cancel.Click += (_, _) => Close();
        _apply.Click += OnApplyClicked;
        AcceptButton = save;   // Enter
        CancelButton = cancel; // Esc

        var row = CreateRow(save, cancel, _apply);
        row.Anchor = AnchorStyles.Right;
        return row;
    }

    private static GroupBox CreateGroup(string title, params Control[] rows)
    {
        var stack = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Dock = DockStyle.Fill,
        };
        stack.Controls.AddRange(rows);

        var group = new GroupBox
        {
            Text = title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
        };
        group.Controls.Add(stack);
        return group;
    }

    private static FlowLayoutPanel CreateRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        row.Controls.AddRange(controls);
        return row;
    }

    // Anchoring to the left only centers the text vertically within its row.
    private static Label CreateLabel(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    private static CheckBox CreateCheck(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };

    private static CheckBox CreateDayCheck(DayOfWeek day) => CreateCheck(day.ToString()[..3]);

    private static RadioButton CreateRadio(KeepAwakeMode mode) =>
        new() { Text = DisplayText.NameOf(mode), AutoSize = true };

    private static ComboBox CreateDropDown(string accessibleName, params string[] items)
    {
        var dropDown = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            AccessibleName = accessibleName,
            Width = 150,
        };
        dropDown.Items.AddRange(items);
        return dropDown;
    }

    private static NumericUpDown CreateNumber(string accessibleName, int minimum, int maximum, int step) => new()
    {
        AccessibleName = accessibleName,
        Minimum = minimum,
        Maximum = maximum,
        Increment = step,
        Width = 60,
    };

    private static DateTimePicker CreateTimePicker(string accessibleName) => new()
    {
        AccessibleName = accessibleName,
        Format = DateTimePickerFormat.Custom,
        CustomFormat = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern,
        ShowUpDown = true,
        Width = 110, // Room for "12:00 PM" at any scale.
    };
}
