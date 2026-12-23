namespace PackBuilder;

/// <summary>
/// Downloads source data once and keeps it in a work folder.
/// </summary>
internal static class Downloader
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromHours(1) };

    /// <summary>
    /// Gets a local copy of a file, downloading it when the work folder has none.
    /// </summary>
    /// <param name="url">The address of the file.</param>
    /// <param name="folder">The work folder.</param>
    /// <param name="name">The file name to keep it under.</param>
    /// <returns>The path of the local file, or null when the server has no such file.</returns>
    public static async Task<string?> Fetch(string url, string folder, string name)
    {
        var path = Path.Combine(folder, name);

        if (File.Exists(path))
        {
            return path;
        }

        Directory.CreateDirectory(folder);
        using var response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"  skipped {url}: {(int)response.StatusCode}");

            return null;
        }

        var partial = $"{path}.part";

        await using (var target = File.Create(partial))
        await using (var source = await response.Content.ReadAsStreamAsync())
        {
            await source.CopyToAsync(target);
        }

        File.Move(partial, path, overwrite: true);

        return path;
    }
}