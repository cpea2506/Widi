namespace Widi.Services;

/// <summary>
/// Creates the HTTP clients of the web services. Each service keeps one client for the life of the app, which reuses
/// connections. The pooled connections are recycled regularly so that DNS changes are picked up.
/// </summary>
internal static class WebClient
{
    private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Creates a client for one service.
    /// </summary>
    /// <param name="timeout">The time limit of a single request.</param>
    /// <param name="userAgent">The User-Agent header that the service expects.</param>
    /// <returns>The client, which the caller keeps in a static field and never disposes.</returns>
    public static HttpClient Create(TimeSpan timeout, string userAgent)
    {
        var client = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime })
        {
            Timeout = timeout,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);

        return client;
    }
}
