using System.Threading.Channels;

namespace Widi.Services;

/// <summary>
/// Tiny diagnostic log in the LocalState folder of the app, because Debug output is removed in Release.
/// </summary>
public static class Logger
{
    private const long MaxLength = 256 * 1024;

    private static readonly string Folder = ResolveFolder();

    // The hook thread and the UI thread both write. One background task writes the file so that nobody waits for
    // the disk.
    private static readonly Channel<string> Queue = Channel.CreateUnbounded<string>(
        new UnboundedChannelOptions { SingleReader = true });

    private static readonly Task Worker = Task.Run(WriteQueued);

    /// <summary>
    /// Queues a line for the log. This method never throws.
    /// </summary>
    /// <param name="message">The text to write.</param>
    public static void Write(string message)
    {
        Queue.Writer.TryWrite($"{DateTime.Now:s} {message}\n");
    }

    /// <summary>
    /// Stops accepting lines and waits a moment until the queued ones are in the file, for example before a crash.
    /// </summary>
    public static void Close()
    {
        Queue.Writer.TryComplete();
        // Shutdown and crash paths are synchronous, so the bounded wait cannot be awaited.
        Worker.Wait(TimeSpan.FromSeconds(1));
    }

    private static async Task WriteQueued()
    {
        var path = Path.Combine(Folder, "app.log");

        await foreach (var line in Queue.Reader.ReadAllAsync())
        {
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > MaxLength)
                {
                    File.Delete(path);
                }

                File.AppendAllText(path, line);
            }
            catch
            {
                // Logging is best effort and must never break the app.
            }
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
