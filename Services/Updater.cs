using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Widi.Services;

/// <summary>
/// A newer release on GitHub.
/// </summary>
/// <param name="Version">The version of the release.</param>
/// <param name="PageUrl">The web page of the release.</param>
public sealed record UpdateInfo(Version Version, string PageUrl);

/// <summary>
/// Looks for a newer release on GitHub. The zip build is updated by downloading the new zip from the release page.
/// </summary>
public static partial class Updater
{
    private const string ReleasesUrl = "https://api.github.com/repos/cpea2506/Widi/releases?per_page=5";

    private static readonly HttpClient Http = CreateClient();

    /// <summary>
    /// Gets the version of the running app.
    /// </summary>
    /// <returns>The package version when the app is installed, otherwise the assembly version.</returns>
    public static Version CurrentVersion()
    {
        try
        {
            var version = Windows.ApplicationModel.Package.Current.Id.Version;

            return new Version(version.Major, version.Minor, version.Build);
        }
        catch
        {
            // Without package identity there is no package version.
            var assembly = typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0, 0);

            return new Version(assembly.Major, assembly.Minor, Math.Max(assembly.Build, 0));
        }
    }

    /// <summary>
    /// Asks GitHub for the newest release, including pre-releases, and compares it with the running version.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The newer release, or null when the app is up to date.</returns>
    public static async Task<UpdateInfo?> Check(CancellationToken cancellationToken = default)
    {
        var text = await Http.GetStringAsync(new Uri(ReleasesUrl), cancellationToken).ConfigureAwait(false);
        using var document = JsonDocument.Parse(text);
        UpdateInfo? best = null;

        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.TryGetProperty("draft", out var draft) && draft.GetBoolean())
            {
                continue;
            }

            var tag = release.GetProperty("tag_name").GetString() ?? "";
            var match = VersionPattern().Match(tag);

            if (!match.Success || !Version.TryParse(match.Value, out var version))
            {
                continue;
            }

            if (best is null || version > best.Version)
            {
                best = new UpdateInfo(version, release.GetProperty("html_url").GetString() ?? "");
            }
        }

        return best is not null && best.Version > CurrentVersion() ? best : null;
    }

    /// <summary>
    /// Opens the web page of a release, where the zip can be downloaded.
    /// </summary>
    /// <param name="update">The release to open.</param>
    public static void OpenReleasePage(UpdateInfo update)
    {
        Process.Start(new ProcessStartInfo(update.PageUrl) { UseShellExecute = true });
    }

    [GeneratedRegex(@"\d+\.\d+\.\d+")]
    private static partial Regex VersionPattern();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Widi-Updater/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        return client;
    }
}
