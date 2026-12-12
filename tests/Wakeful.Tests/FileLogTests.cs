using Wakeful.Platform;

namespace Wakeful.Tests;

public sealed class FileLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "WakefulTests-" + Guid.NewGuid());

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Write_AppendsLines()
    {
        var log = new FileLog(_folder);

        log.Write("first");
        log.Write("second");

        var lines = File.ReadAllLines(Path.Combine(_folder, "wakeful.log"));
        Assert.Equal(2, lines.Length);
        Assert.EndsWith("second", lines[1]);
    }

    [Fact]
    public void FullLog_RotatesAndKeepsFiveNewestFiles()
    {
        var log = new FileLog(_folder, maxBytes: 1); // Every message fills a file.

        for (var number = 1; number <= 8; number++)
        {
            log.Write($"message {number}");
        }

        Assert.Equal(5, Directory.GetFiles(_folder).Length);
        Assert.EndsWith("message 8", File.ReadAllLines(Path.Combine(_folder, "wakeful.log")).Single());
        Assert.EndsWith("message 4", File.ReadAllLines(Path.Combine(_folder, "wakeful.4.log")).Single());
    }

    [Fact]
    public void LockedLog_DoesNotThrow()
    {
        Directory.CreateDirectory(_folder);
        using var locked = new FileStream(
            Path.Combine(_folder, "wakeful.log"), FileMode.Create, FileAccess.Write, FileShare.None);

        new FileLog(_folder).Write("ignored");
    }
}
