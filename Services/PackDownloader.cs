using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace Widi.Services;

/// <summary>
/// A language pack that can be downloaded.
/// </summary>
/// <param name="Code">The base language code.</param>
/// <param name="Name">The name of the language.</param>
/// <param name="Size">The size of the installed pack file in bytes.</param>
/// <param name="DownloadSize">The size of the download in bytes.</param>
/// <param name="Sha256">The SHA-256 of the download as lower case hex.</param>
public sealed record PackInfo(string Code, string Name, long Size, long DownloadSize, string Sha256);

/// <summary>
/// Lists the packs on GitHub and installs them. A download is checked against its hash before it replaces anything.
/// </summary>
public static class PackDownloader
{
    private const string BaseUrl = "https://github.com/cpea2506/Widi/releases/download/packs";
    private const int BufferSize = 81920;

    private static readonly HttpClient Http = WebClient.Create(Timeout.InfiniteTimeSpan, "Widi-Packs/1.0");

    /// <summary>
    /// Gets the list of packs that GitHub offers.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The packs, sorted by language name.</returns>
    public static async Task<List<PackInfo>> GetCatalog(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        var text = await Http.GetStringAsync(new Uri($"{BaseUrl}/manifest.json"), timeout.Token).ConfigureAwait(false);
        using var document = JsonDocument.Parse(text);

        return [.. document.RootElement.EnumerateArray()
            .Select(item => new PackInfo(
                item.GetStringOrEmpty("code"),
                item.GetStringOrEmpty("name"),
                item.GetProperty("size").GetInt64(),
                item.GetProperty("downloadSize").GetInt64(),
                item.GetStringOrEmpty("sha256")))
            .Where(info => info.Code.Length > 0 && info.Sha256.Length > 0)
            .OrderBy(info => info.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// Downloads a pack, checks it and puts it in the packs folder.
    /// </summary>
    /// <param name="info">The pack to install.</param>
    /// <param name="progress">Receives the finished part of the download, from 0 to 1.</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    /// <returns>A task that completes when the pack is installed.</returns>
    public static async Task Install(
        PackInfo info, IProgress<double> progress, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(AppPaths.Packs);
        CheckFreeSpace(info);

        var target = Packs.GetPath(info.Code);
        var download = $"{target}.gz.part";
        var unpacked = $"{target}.part";

        try
        {
            await Download(info, download, progress, cancellationToken).ConfigureAwait(false);
            await Unpack(download, unpacked, cancellationToken).ConfigureAwait(false);

            if (!new Pack(info.Code, unpacked).IsUsable())
            {
                throw new InvalidDataException("The downloaded pack cannot be read by this version of Widi.");
            }

            // The check above pooled a connection to the new file, which would block the move.
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Move(unpacked, target, overwrite: true);
            Packs.Refresh();
        }
        finally
        {
            File.Delete(download);
            File.Delete(unpacked);
        }
    }

    private static void CheckFreeSpace(PackInfo info)
    {
        var drive = new DriveInfo(Path.GetPathRoot(AppPaths.Packs)!);

        // The download and the unpacked file exist at the same time.
        if (drive.AvailableFreeSpace < info.DownloadSize + info.Size)
        {
            throw new IOException("There is not enough free disk space for this pack.");
        }
    }

    private static async Task Download(
        PackInfo info, string path, IProgress<double> progress, CancellationToken cancellationToken)
    {
        using var response = await Http.GetAsync(
            new Uri($"{BaseUrl}/{info.Code}.pack.gz"), HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        long received = 0;

        await using (var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
        await using (var file = File.Create(path))
        {
            int read;

            while ((read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                received += read;
                progress.Report(info.DownloadSize > 0 ? Math.Min(1, (double)received / info.DownloadSize) : 0);
            }
        }

        if (!Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(info.Sha256, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The downloaded pack is damaged. Try again.");
        }
    }

    private static async Task Unpack(string source, string target, CancellationToken cancellationToken)
    {
        await using var input = File.OpenRead(source);
        await using var gzip = new GZipStream(input, CompressionMode.Decompress);
        await using var output = File.Create(target);
        await gzip.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
    }
}
