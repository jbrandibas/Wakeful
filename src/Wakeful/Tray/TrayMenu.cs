using Wakeful.Scheduling;
using Wakeful.Settings;

namespace Wakeful.Tray;

/// <summary>The right-click menu. It only reports clicks; other classes do the work.</summary>
internal sealed class TrayMenu : IDisposable
{
    private readonly ToolStripMenuItem _activeItem;
    private readonly Dictionary<KeepAwakeMode, ToolStripMenuItem> _modeItems = [];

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

    public void Update(Decision decision, KeepAwakeMode currentMode)
    {
        _activeItem.Checked = decision.Session.IsOn;

        foreach (var (mode, item) in _modeItems)
        {
            // WinForms draws "Indeterminate" as a dot, which is the usual look for pick-one menus.
            item.CheckState = mode == currentMode ? CheckState.Indeterminate : CheckState.Unchecked;
        }
    }

    public void Dispose() => Strip.Dispose();

    private ToolStripMenuItem CreateDurationMenu()
    {
        var menu = new ToolStripMenuItem("Keep awake for");
        foreach (var duration in Enum.GetValues<KeepAwakeDuration>())
        {
            menu.DropDownItems.Add(
                CreateItem(DisplayText.NameOf(duration), () => DurationClicked?.Invoke(duration)));
        }

        menu.DropDownItems.Add(new ToolStripSeparator());
        menu.DropDownItems.Add(CreateItem("Until a specific time...", () => UntilTimeClicked?.Invoke()));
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
