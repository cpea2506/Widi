using System.Formats.Tar;
using System.IO.Compression;

namespace PackBuilder;

/// <summary>
/// Reads WordNet synsets into thesaurus groups: the other words of a synset are synonyms and the lexical antonym
/// pointers give the antonyms.
/// </summary>
internal static class WordNetReader
{
    private const int MaxWords = 12;

    private static readonly (string File, string Pos)[] Parts =
    [
        ("data.noun", "Noun"), ("data.verb", "Verb"), ("data.adj", "Adjective"), ("data.adv", "Adverb"),
    ];

    private sealed record Synset(List<string> Lemmas, List<(int Source, string Target, int TargetWord)> Antonyms);

    /// <summary>
    /// Adds a thesaurus group for every word and part of speech.
    /// </summary>
    /// <param name="archive">The wn3.1.dict.tar.gz file.</param>
    /// <param name="writer">The pack to fill.</param>
    /// <returns>The number of groups added.</returns>
    public static int Read(string archive, PackWriter writer)
    {
        var count = 0;

        foreach (var (file, pos) in Parts)
        {
            var synsets = Parse(archive, file);
            var groups = new Dictionary<string, (List<string> Synonyms, List<string> Antonyms)>();

            foreach (var (_, synset) in synsets)
            {
                for (var i = 0; i < synset.Lemmas.Count; i++)
                {
                    var word = synset.Lemmas[i].ToLowerInvariant().Normalize();

                    if (!groups.TryGetValue(word, out var lists))
                    {
                        lists = ([], []);
                        groups[word] = lists;
                    }

                    // A word has one group per part of speech, which gathers the words of all its senses.
                    AddNew(lists.Synonyms, synset.Lemmas.Where((_, index) => index != i), word);
                    AddNew(
                        lists.Antonyms,
                        synset.Antonyms
                            .Where(pointer => pointer.Source == i + 1 || pointer.Source == 0)
                            .Select(pointer => FindLemma(synsets, pointer))
                            .OfType<string>(),
                        word);
                }
            }

            foreach (var (word, lists) in groups)
            {
                if (lists.Synonyms.Count > 0 || lists.Antonyms.Count > 0)
                {
                    writer.AddThesaurus(word, pos, string.Join(", ", lists.Synonyms), string.Join(", ", lists.Antonyms));
                    count++;
                }
            }
        }

        return count;
    }

    private static void AddNew(List<string> target, IEnumerable<string> words, string self)
    {
        foreach (var word in words)
        {
            if (target.Count < MaxWords
                && !word.Equals(self, StringComparison.OrdinalIgnoreCase)
                && !target.Contains(word, StringComparer.OrdinalIgnoreCase))
            {
                target.Add(word);
            }
        }
    }

    private static string? FindLemma(Dictionary<string, Synset> synsets, (int Source, string Target, int TargetWord) pointer)
    {
        if (!synsets.TryGetValue(pointer.Target, out var target) || pointer.TargetWord == 0)
        {
            return null;
        }

        return pointer.TargetWord <= target.Lemmas.Count ? target.Lemmas[pointer.TargetWord - 1] : null;
    }

    private static Dictionary<string, Synset> Parse(string archive, string name)
    {
        var synsets = new Dictionary<string, Synset>();

        using var gzip = new GZipStream(File.OpenRead(archive), CompressionMode.Decompress);
        using var tar = new TarReader(gzip);

        while (tar.GetNextEntry() is { } entry)
        {
            if (entry.DataStream is null || !entry.Name.EndsWith($"/{name}", StringComparison.Ordinal))
            {
                continue;
            }

            using var reader = new StreamReader(entry.DataStream);

            while (reader.ReadLine() is { } line)
            {
                if (!line.StartsWith("  ", StringComparison.Ordinal))
                {
                    var parsed = ParseLine(line);
                    synsets[parsed.Offset] = parsed.Synset;
                }
            }
        }

        return synsets;
    }

    private static (string Offset, Synset Synset) ParseLine(string line)
    {
        var fields = line.Split('|')[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wordCount = Convert.ToInt32(fields[3], 16);
        var lemmas = new List<string>();

        for (var i = 0; i < wordCount; i++)
        {
            lemmas.Add(fields[4 + (i * 2)].Replace('_', ' '));
        }

        var antonyms = new List<(int Source, string Target, int TargetWord)>();
        var pointerStart = 4 + (wordCount * 2);
        var pointerCount = int.Parse(fields[pointerStart]);

        for (var i = 0; i < pointerCount; i++)
        {
            var at = pointerStart + 1 + (i * 4);

            if (fields[at] == "!")
            {
                var link = fields[at + 3];
                var source = Convert.ToInt32(link[..2], 16);
                var targetWord = Convert.ToInt32(link[2..], 16);

                // The key of a synset is its offset plus its type, so adjective satellites resolve too.
                antonyms.Add((source, $"{fields[at + 1]}{fields[at + 2]}", targetWord));
            }
        }

        return ($"{fields[0]}{fields[2]}", new Synset(lemmas, antonyms));
    }
}