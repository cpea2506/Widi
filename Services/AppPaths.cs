namespace Widi.Services;

/// <summary>
/// The folders where the app keeps its files.
/// </summary>
public static class AppPaths
{
    /// <summary>
    /// Gets the folder of the settings, the cache and the packs.
    /// </summary>
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Widi");

    /// <summary>
    /// Gets the folder of the installed language packs.
    /// </summary>
    public static string Packs { get; } = Path.Combine(Root, "packs");
}
