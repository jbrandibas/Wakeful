namespace Wakeful.Platform;

/// <summary>
/// A small text log. When the file is full it becomes wakeful.1.log, the old .1 becomes .2,
/// and so on, and the oldest is deleted. Logging problems never crash the app.
/// </summary>
public sealed class FileLog
{
    private const int MaxFiles = 5;

    private readonly string _folder;
    private readonly long _maxBytes;
    private readonly Lock _lock = new(); // Crash messages can arrive from another thread.

    /// <param name="folder">Where the log files go.</param>
    /// <param name="maxBytes">Size at which a new file starts (1 MB unless a test changes it).</param>
    public FileLog(string folder, long maxBytes = 1024 * 1024)
    {
        _folder = folder;
        _maxBytes = maxBytes;
    }

    /// <summary>%LOCALAPPDATA%\Wakeful\logs</summary>
    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Wakeful",
        "logs");

    public void Write(string message)
    {
        lock (_lock)
        {
            try
            {
                Directory.CreateDirectory(_folder);
                RotateIfFull();
                File.AppendAllText(PathOf(0), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Nowhere left to report this, and a full disk shouldn't stop the app.
            }
        }
    }

    private void RotateIfFull()
    {
        var current = new FileInfo(PathOf(0));
        if (!current.Exists || current.Length < _maxBytes)
        {
            return;
        }

        // Move the oldest first. Overwriting the last one is what deletes it.
        for (var number = MaxFiles - 2; number >= 0; number--)
        {
            if (File.Exists(PathOf(number)))
            {
                File.Move(PathOf(number), PathOf(number + 1), overwrite: true);
            }
        }
    }

    private string PathOf(int number) =>
        Path.Combine(_folder, number == 0 ? "wakeful.log" : $"wakeful.{number}.log");
}
