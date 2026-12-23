using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

using PackBuilder;

// Usage: PackBuilder <outFolder> <workFolder> <code:KaikkiName[:FileName]|@listFile>...
// Example: PackBuilder packs work en:English vi:Vietnamese ht:Haitian Creole:HaitianCreole @languages.txt
if (args.Length < 3)
{
    Console.WriteLine("Usage: PackBuilder <outFolder> <workFolder> <code:Name[:FileName]>...");

    return 1;
}

var output = args[0];
var work = args[1];

Directory.CreateDirectory(output);

var manifest = new List<Dictionary<string, object>>();
var specs = args.Skip(2).SelectMany(arg => arg.StartsWith("@", StringComparison.Ordinal)
    ? File.ReadAllLines(arg[1..]).Where(line => line.Trim().Length > 0 && !line.StartsWith("#", StringComparison.Ordinal))
    : [arg]);

foreach (var spec in specs)
{
    var parts = spec.Split(':');
    var code = parts[0];
    var name = parts[1];
    var fileName = parts.Length > 2 ? parts[2] : name;

    await BuildPack(code, name, fileName);
}

File.WriteAllText(
    Path.Combine(output, "manifest.json"),
    JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));

return 0;

async Task BuildPack(string code, string name, string fileName)
{
    Console.WriteLine($"[{code}] {name}");

    var url = $"https://kaikki.org/dictionary/{Uri.EscapeDataString(name)}/kaikki.org-dictionary-{fileName}.jsonl";
    var dump = await Downloader.Fetch(url, work, $"{fileName}.jsonl");

    if (dump is null)
    {
        return;
    }

    var path = Path.Combine(output, $"{code}.pack");

    using var writer = new PackWriter(path);
    var entries = KaikkiReader.Read(dump, code, writer);

    Console.WriteLine($"  {entries} entries");

    if (code == "en")
    {
        await AddEnglishExtras(writer);
    }

    writer.AddMeta("schema_version", "1");
    writer.AddMeta("code", code);
    writer.AddMeta("name", name);
    writer.AddMeta("built", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
    writer.AddMeta("license", "Definitions and translations: Wiktionary contributors, CC BY-SA 4.0 (via kaikki.org). Thesaurus: Princeton WordNet 3.1. Word frequencies: FrequencyWords, CC BY-SA 4.0.");
    writer.Finish();
    writer.Dispose();
    Console.WriteLine($"  {new FileInfo(path).Length / 1_000_000} MB");

    manifest.Add(Compress(path, code, name));
}

Dictionary<string, object> Compress(string path, string code, string name)
{
    var archive = $"{path}.gz";

    using (var source = File.OpenRead(path))
    using (var target = File.Create(archive))
    using (var gzip = new GZipStream(target, CompressionLevel.SmallestSize))
    {
        source.CopyTo(gzip);
    }

    using var file = File.OpenRead(archive);

    return new Dictionary<string, object>
    {
        ["code"] = code,
        ["name"] = name,
        ["size"] = new FileInfo(path).Length,
        ["downloadSize"] = new FileInfo(archive).Length,
        ["sha256"] = Convert.ToHexStringLower(SHA256.HashData(file)),
    };
}

async Task AddEnglishExtras(PackWriter writer)
{
    var wordnet = await Downloader.Fetch(
        "https://wordnetcode.princeton.edu/wn3.1.dict.tar.gz", work, "wn3.1.dict.tar.gz");

    if (wordnet is not null)
    {
        Console.WriteLine($"  {WordNetReader.Read(wordnet, writer)} thesaurus groups");
    }

    var frequency = await Downloader.Fetch(
        "https://raw.githubusercontent.com/hermitdave/FrequencyWords/master/content/2018/en/en_50k.txt",
        work,
        "en_50k.txt");

    if (frequency is not null)
    {
        var rank = 0;

        foreach (var line in File.ReadLines(frequency))
        {
            var word = line.Split(' ')[0].ToLowerInvariant().Normalize();

            if (word.Length > 0 && word.All(char.IsLetter))
            {
                writer.SetRank(word, ++rank);
            }
        }
    }
}