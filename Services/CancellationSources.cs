namespace Widi.Services;

/// <summary>
/// Helps requests that a newer request replaces, such as a search while the user types.
/// </summary>
internal static class CancellationSources
{
    /// <summary>
    /// Cancels the earlier source, if any, and stores a new one in its place.
    /// </summary>
    /// <param name="current">The field that holds the source of the latest request.</param>
    /// <returns>The new source.</returns>
    public static CancellationTokenSource Replace(ref CancellationTokenSource? current)
    {
        var previous = current;
        var source = new CancellationTokenSource();

        current = source;

        // Cancel before dispose, so code that still holds the old token sees the cancellation.
        previous?.Cancel();
        previous?.Dispose();

        return source;
    }
}
