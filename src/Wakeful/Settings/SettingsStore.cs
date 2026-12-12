using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wakeful.Settings;

/// <summary>Loads and saves settings as JSON. A bad file never crashes the app.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        // Store enums as readable names. Rejecting numbers stops values like 99 slipping through.
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) },
    };

    private readonly string _path;
    private readonly Action<string> _logWarning;

    /// <param name="path">Full path of the JSON file. Tests pass a temporary one.</param>
    /// <param name="logWarning">Called with a message when the file can't be used.</param>
    public SettingsStore(string path, Action<string> logWarning)
    {
        _path = path;
        _logWarning = logWarning;
    }

    /// <summary>%APPDATA%\Wakeful\settings.json</summary>
    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Wakeful",
        "settings.json");

    /// <summary>Reads the file, or returns defaults and logs a warning if it can't be used.</summary>
    public AppSettings Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path), JsonOptions);
            if (settings is not null)
            {
                return settings.Normalize();
            }

            _logWarning("Settings file contains no settings. Using defaults.");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            _logWarning($"Could not load settings, using defaults. {ex.Message}");
        }

        return new AppSettings();
    }

    /// <summary>
    /// Writes a temporary file first, then swaps it in, so a crash mid-write can't leave
    /// a half-written settings file. Throws if the disk write fails, so the UI can say so.
    /// </summary>
    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);

        var temporaryPath = _path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings.Normalize(), JsonOptions));
        File.Move(temporaryPath, _path, overwrite: true);
    }
}
