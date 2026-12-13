namespace Widi.Services;

/// <summary>
/// Tiny diagnostic log in the LocalState folder of the app, because Debug output is removed in Release.
/// </summary>
public static class Logger
{
    private const long MaxLength = 256 * 1024;

    private static readonly string Folder = ResolveFolder();

    // The hook thread and the UI thread both write, so writes must not overlap.
    private static readonly object Gate = new();

    /// <summary>
    /// Appends a line to the log. This method never throws.
    /// </summary>
    /// <param name="message">The text to write.</param>
    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                var path = Path.Combine(Folder, "app.log");

                if (File.Exists(path) && new FileInfo(path).Length > MaxLength)
                {
                    File.Delete(path);
                }

                File.AppendAllText(path, $"{DateTime.Now:s} {message}\n");
            }
        }
        catch
        {
            // Logging is best effort and must never break the app.
        }
    }

    private static string ResolveFolder()
    {
        try
        {
            return Windows.Storage.ApplicationData.Current.LocalFolder.Path;
        }
        catch
        {
            // Without package identity there is no LocalState folder, so use the temp folder.
            return Path.GetTempPath();
        }
    }
}
