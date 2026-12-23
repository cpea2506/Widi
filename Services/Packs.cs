using Microsoft.Data.Sqlite;

namespace Widi.Services;

/// <summary>
/// Finds the language packs that are installed in the packs folder.
/// </summary>
public static class Packs
{
    private const string Extension = ".pack";

    private static readonly object Gate = new();
    private static Dictionary<string, Pack>? installed;

    /// <summary>
    /// Gets the base language code, for example zh for zh-CN.
    /// </summary>
    /// <param name="languageCode">The language code.</param>
    /// <returns>The code that names the pack.</returns>
    public static string GetBaseCode(string languageCode)
    {
        return languageCode.Split('-')[0];
    }

    /// <summary>
    /// Finds the installed pack of a language.
    /// </summary>
    /// <param name="languageCode">The language code, for example en or zh-CN.</param>
    /// <returns>The pack, or null when it is not installed.</returns>
    public static Pack? Find(string languageCode)
    {
        return Load().GetValueOrDefault(GetBaseCode(languageCode));
    }

    /// <summary>
    /// Gets the codes of the installed packs.
    /// </summary>
    /// <returns>The base language codes.</returns>
    public static IReadOnlyCollection<string> GetInstalledCodes()
    {
        return [.. Load().Keys];
    }

    /// <summary>
    /// Gets the path where the pack of a language is stored.
    /// </summary>
    /// <param name="languageCode">The language code.</param>
    /// <returns>The path of the pack file.</returns>
    public static string GetPath(string languageCode)
    {
        return Path.Combine(AppPaths.Packs, $"{GetBaseCode(languageCode)}{Extension}");
    }

    /// <summary>
    /// Forgets the list of installed packs, so the next lookup reads the folder again.
    /// </summary>
    public static void Refresh()
    {
        lock (Gate)
        {
            installed = null;
        }
    }

    /// <summary>
    /// Deletes the pack of a language.
    /// </summary>
    /// <param name="languageCode">The language code.</param>
    public static void Delete(string languageCode)
    {
        // Pooled connections keep the file open, so they go first.
        SqliteConnection.ClearAllPools();
        File.Delete(GetPath(languageCode));
        Refresh();
    }

    private static Dictionary<string, Pack> Load()
    {
        lock (Gate)
        {
            if (installed is not null)
            {
                return installed;
            }

            var found = new Dictionary<string, Pack>();

            if (Directory.Exists(AppPaths.Packs))
            {
                foreach (var path in Directory.EnumerateFiles(AppPaths.Packs, $"*{Extension}"))
                {
                    var pack = new Pack(Path.GetFileNameWithoutExtension(path), path);

                    if (pack.IsUsable())
                    {
                        found[pack.Code] = pack;
                    }
                }
            }

            installed = found;

            return found;
        }
    }
}