using Windows.Storage;

namespace Widi.Services;

/// <summary>
/// Saves the app settings. A packaged (MSIX) app uses the local settings of its package. The zip build has no package
/// identity, so it keeps the settings in a small text file under the local app data folder instead.
/// </summary>
public static class SettingsStore
{
    private static readonly Lock Gate = new();
    private static Dictionary<string, string>? values;

    /// <summary>
    /// Gets a value indicating whether the app runs with package identity (installed from the MSIX).
    /// </summary>
    public static bool IsPackaged { get; } = DetectPackaged();

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Widi", "settings.txt");

    /// <summary>
    /// Reads a setting.
    /// </summary>
    /// <param name="key">The name of the setting.</param>
    /// <param name="fallback">The value to use when the setting was never saved.</param>
    /// <returns>The saved value, or the fallback.</returns>
    public static string Read(string key, string fallback)
    {
        if (IsPackaged)
        {
            try
            {
                return ApplicationData.Current.LocalSettings.Values[key] as string ?? fallback;
            }
            catch
            {
                return fallback;
            }
        }

        lock (Gate)
        {
            return Load().TryGetValue(key, out var value) ? value : fallback;
        }
    }

    /// <summary>
    /// Saves a setting. Failing to save is ignored, so a setting can never break the UI.
    /// </summary>
    /// <param name="key">The name of the setting.</param>
    /// <param name="value">The value to save. It must not contain line breaks or tabs.</param>
    public static void Write(string key, string value)
    {
        try
        {
            if (IsPackaged)
            {
                ApplicationData.Current.LocalSettings.Values[key] = value;

                return;
            }

            lock (Gate)
            {
                var all = Load();
                all[key] = value;
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllLines(FilePath, all.Select(pair => pair.Key + "\t" + pair.Value));
            }
        }
        catch
        {
            // Not being able to save a setting must not break the UI.
        }
    }

    private static bool DetectPackaged()
    {
        try
        {
            _ = Windows.ApplicationModel.Package.Current.Id;

            return true;
        }
        catch
        {
            // Without package identity the package APIs throw.
            return false;
        }
    }

    private static Dictionary<string, string> Load()
    {
        if (values is not null)
        {
            return values;
        }

        values = [];

        try
        {
            foreach (var line in File.ReadLines(FilePath))
            {
                var tab = line.IndexOf('\t');

                if (tab > 0)
                {
                    values[line[..tab]] = line[(tab + 1)..];
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // No saved settings yet.
        }

        return values;
    }
}
