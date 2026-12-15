using Wakeful.Scheduling;
using Wakeful.Settings;

namespace Wakeful.Tray;

/// <summary>The right-click menu. It only reports clicks; other classes do the work.</summary>
internal sealed class TrayMenu : IDisposable
{
    private readonly ToolStripMenuItem _activeItem;
    private readonly Dictionary<KeepAwakeMode, ToolStripMenuItem> _modeItems = [];
    private readonly Dictionary<KeepAwakeDuration, ToolStripMenuItem> _durationItems = [];
    private ToolStripMenuItem? _untilItem;

    public TrayMenu()
    {
        _activeItem = CreateItem("Active", () => ToggleClicked?.Invoke());

        Strip.Items.AddRange(
        [
            _activeItem,
            CreateDurationMenu(),
            CreateModeMenu(),
            new ToolStripSeparator(),
            CreateItem("Settings...", () => SettingsClicked?.Invoke()),
            CreateItem("About", () => AboutClicked?.Invoke()),
            new ToolStripSeparator(),
            CreateItem("Exit", () => ExitClicked?.Invoke()),
        ]);
    }

    public event Action? ToggleClicked;
    public event Action<KeepAwakeDuration>? DurationClicked;
    public event Action? UntilTimeClicked;
    public event Action<KeepAwakeMode>? ModeClicked;
    public event Action? SettingsClicked;
    public event Action? AboutClicked;
    public event Action? ExitClicked;

    public ContextMenuStrip Strip { get; } = new();

    /// <param name="timerLength">The length that started the current timer; see AppController.</param>
    public void Update(Decision decision, KeepAwakeMode currentMode, KeepAwakeDuration? timerLength, DateTimeOffset now)
    {
        _activeItem.Checked = decision.Session.IsOn;
        _activeItem.Text = DisplayText.ActiveMenuText(decision, now);

        foreach (var (mode, item) in _modeItems)
        {
            ShowDot(item, mode == currentMode);
        }

        foreach (var (duration, item) in _durationItems)
        {
            ShowDot(item, DisplayText.IsRunning(duration, decision, timerLength));
        }

        ShowDot(_untilItem!, DisplayText.IsRunning(null, decision, timerLength));
    }

    public void Dispose() => Strip.Dispose();

    // WinForms draws "Indeterminate" as a dot, which is the usual look for pick-one menus.
    private static void ShowDot(ToolStripMenuItem item, bool show) =>
        item.CheckState = show ? CheckState.Indeterminate : CheckState.Unchecked;

    private ToolStripMenuItem CreateDurationMenu()
    {
        var menu = new ToolStripMenuItem("Keep awake for");
        foreach (var duration in Enum.GetValues<KeepAwakeDuration>())
        {
            var item = CreateItem(DisplayText.NameOf(duration), () => DurationClicked?.Invoke(duration));
            _durationItems[duration] = item;
            menu.DropDownItems.Add(item);
        }

        _untilItem = CreateItem("Until a specific time...", () => UntilTimeClicked?.Invoke());
        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(_untilItem);
        return menu;
    }

    private ToolStripMenuItem CreateModeMenu()
    {
        var menu = new ToolStripMenuItem("Mode");
        foreach (var mode in Enum.GetValues<KeepAwakeMode>())
        {
            var item = CreateItem(DisplayText.NameOf(mode), () => ModeClicked?.Invoke(mode));
            _modeItems[mode] = item;
            menu.DropDownItems.Add(item);
        }

        return menu;
    }

    private static ToolStripMenuItem CreateItem(string text, Action onClick) =>
        new(text, image: null, (_, _) => onClick());
}
