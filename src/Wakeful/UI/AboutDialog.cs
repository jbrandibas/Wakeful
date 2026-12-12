namespace Wakeful.UI;

/// <summary>Shows the version and license in a standard Windows dialog.</summary>
internal static class AboutDialog
{
    public static void Show()
    {
        var version = typeof(AboutDialog).Assembly.GetName().Version?.ToString(fieldCount: 3);
        using var icon = AppIcons.Load("active.ico", SystemInformation.IconSize);

        TaskDialog.ShowDialog(new TaskDialogPage
        {
            Caption = "About Wakeful",
            Heading = $"Wakeful {version}",
            Text = "Keeps your PC awake.\n\nCopyright (c) 2026 Joe Brandibas\nMIT License",
            Icon = new TaskDialogIcon(icon),
            Buttons = { TaskDialogButton.OK },
            AllowCancel = true, // Esc closes it.
        });
    }
}
