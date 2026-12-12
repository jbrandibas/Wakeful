using Microsoft.Win32;
using Wakeful.Platform;

namespace Wakeful.Tests;

/// <summary>Uses a throwaway registry key, never the real Windows startup key.</summary>
public sealed class StartupRegistryTests : IDisposable
{
    private readonly string _keyPath = @"Software\WakefulTests-" + Guid.NewGuid();

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);

    [Fact]
    public void EnableThenDisable_WritesAndRemovesQuotedCommand()
    {
        var startup = new StartupRegistry(@"C:\My Apps\Wakeful.exe", _keyPath);
        Assert.False(startup.IsEnabled);

        startup.SetEnabled(true);
        Assert.True(startup.IsEnabled);
        Assert.Equal("\"C:\\My Apps\\Wakeful.exe\"", ReadValue());

        startup.SetEnabled(false);
        Assert.False(startup.IsEnabled);
        Assert.Null(ReadValue());
    }

    [Fact]
    public void Disable_WhenAlreadyDisabled_DoesNothing() =>
        new StartupRegistry(@"C:\Wakeful.exe", _keyPath).SetEnabled(false);

    [Fact]
    public void EntryForAnotherCopy_DoesNotCountAsEnabled()
    {
        new StartupRegistry(@"C:\Old\Wakeful.exe", _keyPath).SetEnabled(true);
        Assert.False(new StartupRegistry(@"C:\New\Wakeful.exe", _keyPath).IsEnabled);
    }

    private object? ReadValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        return key?.GetValue("Wakeful");
    }
}
