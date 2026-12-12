namespace Wakeful;

internal static class Program
{
    /// <summary>Placeholder entry point. The tray app arrives in milestone 3.</summary>
    [STAThread] // WinForms requires a single-threaded apartment.
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
    }
}
