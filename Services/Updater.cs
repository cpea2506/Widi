using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Widi.Services;

/// <summary>
/// A newer release on GitHub.
/// </summary>
/// <param name="Version">The version of the release.</param>
/// <param name="PageUrl">The web page of the release.</param>
/// <param name="PackageUrl">The download URL of the MSIX file, or an empty string when the release has none.</param>
public sealed record UpdateInfo(Version Version, string PageUrl, string PackageUrl);

/// <summary>
/// Looks for a newer release on GitHub and installs it. Windows App Installer replaces the installed package and
/// keeps the settings, so there is no update code in the app itself.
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

            var package = "";

            if (release.TryGetProperty("assets", out var assets))
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = asset.GetProperty("name").GetString() ?? "";

                    if (name.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)
                        && name.Contains("x64", StringComparison.OrdinalIgnoreCase))
                    {
                        package = asset.GetProperty("browser_download_url").GetString() ?? "";
                    }
                }
            }

            if (best is null || version > best.Version)
            {
                best = new UpdateInfo(version, release.GetProperty("html_url").GetString() ?? "", package);
            }
        }

        return best is not null && best.Version > CurrentVersion() ? best : null;
    }

    /// <summary>
    /// Downloads the MSIX of a release and opens it in App Installer, which offers to update the app.
    /// Releases without an MSIX open their web page instead.
    /// </summary>
    /// <param name="update">The release to install.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    /// <returns>A task that completes when App Installer has been started.</returns>
    public static async Task Install(UpdateInfo update, CancellationToken cancellationToken = default)
    {
        var target = update.PackageUrl.Length > 0 ? update.PackageUrl : update.PageUrl;

        if (update.PackageUrl.Length > 0)
        {
            var folder = Path.Combine(Path.GetTempPath(), "Widi-update");
            Directory.CreateDirectory(folder);
            target = Path.Combine(folder, $"Widi-{update.Version}-x64.msix");

            await using var source = await Http.GetStreamAsync(new Uri(update.PackageUrl), cancellationToken)
                .ConfigureAwait(false);
            await using var file = File.Create(target);
            await source.CopyToAsync(file, cancellationToken).ConfigureAwait(false);
        }

        Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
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
