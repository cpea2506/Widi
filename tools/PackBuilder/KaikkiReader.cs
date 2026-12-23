using System.Text.Json;

namespace PackBuilder;

/// <summary>
/// Reads a Wiktextract (kaikki.org) JSON lines dump of one language into a pack.
/// </summary>
internal static class KaikkiReader
{
    private const int MaxGlossesPerEntry = 5;
    private const int MaxTranslationsPerWord = 3;
    private const int MaxShortGlossWords = 3;

    private static readonly Dictionary<string, string> PartNames = new()
    {
        ["adj"] = "Adjective",
        ["adv"] = "Adverb",
        ["prep"] = "Preposition",
        ["conj"] = "Conjunction",
        ["intj"] = "Interjection",
        ["pron"] = "Pronoun",
        ["det"] = "Determiner",
        ["num"] = "Numeral",
        ["name"] = "Proper noun",
        ["prep_phrase"] = "Prepositional phrase",
        ["abbrev"] = "Abbreviation",
        ["postp"] = "Postposition",
        ["contraction"] = "Contraction",
        ["particle"] = "Particle",
        ["phrase"] = "Phrase",
        ["proverb"] = "Proverb",
        ["punct"] = "Punctuation mark",
        ["symbol"] = "Symbol",
        ["suffix"] = "Suffix",
        ["prefix"] = "Prefix",
        ["infix"] = "Infix",
        ["affix"] = "Affix",
        ["character"] = "Letter",
    };

    /// <summary>
    /// Adds the headwords, definitions and translations of a dump to the pack.
    /// </summary>
    /// <param name="path">The JSON lines file.</param>
    /// <param name="languageCode">The code of the dumped language.</param>
    /// <param name="writer">The pack to fill.</param>
    /// <returns>The number of entries read.</returns>
    public static int Read(string path, string languageCode, PackWriter writer)
    {
        var count = 0;
        var translationCounts = new Dictionary<string, int>();
        var shortGlossed = new HashSet<string>();

        foreach (var line in File.ReadLines(path))
        {
            using var entry = JsonDocument.Parse(line);
            var root = entry.RootElement;
            var word = GetString(root, "word").Trim().ToLowerInvariant().Normalize();

            if (word.Length == 0 || word.Any(char.IsWhiteSpace))
            {
                continue;
            }

            count++;
            writer.AddWord(word, PackWriter.CommonRank + word.Length);

            var pos = Capitalize(GetString(root, "pos"));

            if (root.TryGetProperty("senses", out var senses))
            {
                AddSenses(word, pos, senses, writer, shortGlossed, languageCode != "en");
            }

            AddTranslations(word, root, writer, translationCounts);
        }

        return count;
    }

    private static void AddSenses(
        string word,
        string pos,
        JsonElement senses,
        PackWriter writer,
        HashSet<string> shortGlossed,
        bool translatesToEnglish)
    {
        var added = 0;

        foreach (var sense in senses.EnumerateArray())
        {
            if (added == MaxGlossesPerEntry
                || !sense.TryGetProperty("glosses", out var glosses)
                || glosses.GetArrayLength() == 0)
            {
                continue;
            }

            var gloss = glosses[glosses.GetArrayLength() - 1].GetString() ?? "";

            if (gloss.Length == 0)
            {
                continue;
            }

            writer.AddDefinition(word, pos, gloss);
            added++;

            // The first alternative of a short gloss is a usable word-for-word translation into English.
            var alternative = glosses[0].GetString()?.Split(";")[0].Trim() ?? "";

            if (translatesToEnglish && IsShort(alternative) && shortGlossed.Add($"{word}\u0001{pos}"))
            {
                writer.AddTranslation(word, "en", alternative);
            }
        }
    }

    private static void AddTranslations(
        string word, JsonElement entry, PackWriter writer, Dictionary<string, int> counts)
    {
        if (!entry.TryGetProperty("translations", out var translations))
        {
            return;
        }

        foreach (var translation in translations.EnumerateArray())
        {
            var code = GetString(translation, "lang_code");
            var target = GetString(translation, "word");

            if (code.Length == 0 || target.Length == 0)
            {
                continue;
            }

            var key = $"{word}\u0001{code}";
            counts.TryGetValue(key, out var seen);

            if (seen < MaxTranslationsPerWord)
            {
                counts[key] = seen + 1;
                writer.AddTranslation(word, code, target);
            }
        }
    }

    private static bool IsShort(string gloss)
    {
        return gloss.Length > 0 && !gloss.Contains('(') && gloss.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= MaxShortGlossWords;
    }

    private static string GetString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
    }

    private static string Capitalize(string text)
    {
        // Wiktextract abbreviates some parts of speech. The names match the ones that the Wiktionary web API uses.
        if (PartNames.TryGetValue(text, out var name))
        {
            return name;
        }

        return text.Length == 0 ? text : $"{char.ToUpperInvariant(text[0])}{text[1..]}";
    }
}