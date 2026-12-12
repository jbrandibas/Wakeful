using Microsoft.Win32;

namespace Wakeful.Platform;

/// <summary>
/// "Start with Windows". Windows runs every command listed under this key when the user signs
/// in. It belongs to the current user (HKCU), so no admin rights are needed.
/// </summary>
public sealed class StartupRegistry
{
    private const string ValueName = "Wakeful"; // installer/wakeful.iss uses the same name.

    private readonly string _keyPath;
    private readonly string _command;

    /// <param name="exePath">The program to start.</param>
    /// <param name="keyPath">Tests pass their own key, so they never touch the real one.</param>
    public StartupRegistry(
        string exePath, string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Run")
    {
        _keyPath = keyPath;
        _command = $"\"{exePath}\""; // Quotes are needed when the path contains spaces.
    }

    /// <summary>True only if the entry starts this copy of Wakeful, not one in another folder.</summary>
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
            return string.Equals(
                key?.GetValue(ValueName) as string, _command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(_keyPath); // Opens it if it exists.
        if (enabled)
        {
            key.SetValue(ValueName, _command);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
