namespace Wakeful.UI;

/// <summary>Loads the icons stored inside the exe.</summary>
internal static class AppIcons
{
    public static Icon Load(string name, Size size)
    {
        using var stream = typeof(AppIcons).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Icon {name} is missing from the exe.");
        return new Icon(stream, size);
    }
}
