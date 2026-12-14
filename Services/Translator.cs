using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

using Widi.Models;

namespace Widi.Services;

/// <summary>
/// Talks to the public web endpoint of Google Translate (no API key, no documented daily quota).
/// </summary>
public static partial class Translator
{
    private const int MaxAttempts = 3;
    private const int CachedResultCount = 50;
    private const int MaxExamples = 5;

    private static readonly HttpClient Http = CreateClient();
    private static readonly RecentCache<LookupResult> Cache = new(CachedResultCount);

    /// <summary>
    /// Detects the source language. When it is the first language the text is translated to the second language,
    /// otherwise it is translated to the first language.
    /// </summary>
    /// <param name="text">The text to look up.</param>
    /// <param name="first">The code of the first (usually native) language.</param>
    /// <param name="second">The code of the second language.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The parsed translation result.</returns>
    public static async Task<LookupResult> Run(
        string text, string first, string second, CancellationToken cancellationToken = default)
    {
        var key = $"{first}\u0001{second}\u0001{text}";

        if (Cache.TryGet(key, out var cached) && cached is not null)
        {
            return cached;
        }

        var result = await Fetch(text, second, first, cancellationToken).ConfigureAwait(false);

        if (!LanguageCatalog.AreSame(result.SourceCode, first) && !LanguageCatalog.AreSame(result.TargetCode, first))
        {
            result = await Fetch(text, first, first, cancellationToken).ConfigureAwait(false);
        }

        Cache.Set(key, result);

        return result;
    }

    /// <summary>
    /// Adds the slower extras (example translations, synonyms and antonyms) to a result that is already shown, so
    /// the main answer does not wait for them. The caller continues on its own context, which is where the result
    /// is changed.
    /// </summary>
    /// <param name="result">The result from <see cref="Run"/>.</param>
    /// <param name="first">The code of the first language.</param>
    /// <param name="second">The code of the second language.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>A task that completes when the extras were added.</returns>
    public static async Task Enrich(
        LookupResult result, string first, string second, CancellationToken cancellationToken = default)
    {
        if (result.IsEnriched)
        {
            return;
        }

        result.IsEnriched = true;

        try
        {
            var thesaurus = IsEnglishWord(result)
                ? Thesaurus.Get(result.Text, cancellationToken)
                : Task.FromResult<List<ThesaurusGroup>>([]);
            var examples = TranslateExamples(result, first, second, cancellationToken);

            await Task.WhenAll(thesaurus, examples);

            result.Thesaurus.AddRange(thesaurus.Result);

            for (var index = 0; index < examples.Result.Length; index++)
            {
                result.Examples[index] = result.Examples[index] with { Translation = examples.Result[index] };
            }
        }
        catch (OperationCanceledException)
        {
            // Let a later lookup of the same text try again.
            result.IsEnriched = false;
            throw;
        }
    }

    /// <summary>
    /// Translates a whole sentence or paragraph, like the Google Translate page.
    /// </summary>
    /// <param name="text">The text to translate.</param>
    /// <param name="sourceCode">The source language code, or "auto" to detect it.</param>
    /// <param name="targetCode">The target language code.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The translation, its transliteration and the detected source language code.</returns>
    public static async Task<LookupResult> Sentence(
        string text, string sourceCode, string targetCode, CancellationToken cancellationToken = default)
    {
        var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=" +
            Uri.EscapeDataString(sourceCode) + "&tl=" + Uri.EscapeDataString(targetCode) + "&dt=t&dt=rm&dj=1";
        var json = await Post(url, text, cancellationToken).ConfigureAwait(false);
        var result = Parse(json, text, targetCode);

        if (result.SourceCode.Length == 0)
        {
            result.SourceCode = sourceCode;
        }

        return result;
    }

    private static bool IsEnglishWord(LookupResult result)
    {
        return LanguageCatalog.AreSame(result.SourceCode, "en") && !result.Text.Any(char.IsWhiteSpace);
    }

    private static Task<string[]> TranslateExamples(
        LookupResult result, string first, string second, CancellationToken cancellationToken)
    {
        // Examples are written in the language of the word. Translate them to the other configured language.
        var target = LanguageCatalog.AreSame(result.SourceCode, first) ? second : first;

        return Task.WhenAll(result.Examples.Select(example => TranslateLine(example.Text, target, cancellationToken)));
    }

    private static async Task<string> TranslateLine(string text, string targetCode, CancellationToken cancellationToken)
    {
        try
        {
            var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" +
                Uri.EscapeDataString(targetCode) + "&dt=t&dj=1";
            var json = await Post(url, text, cancellationToken).ConfigureAwait(false);

            return Parse(json, text, targetCode).Translation;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A missing example translation must not fail the whole lookup.
            return "";
        }
    }

    [GeneratedRegex("<.*?>")]
    private static partial Regex MarkupPattern();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Widi/1.0");

        return client;
    }

    private static async Task<LookupResult> Fetch(
        string text, string targetCode, string labelCode, CancellationToken cancellationToken)
    {
        // hl sets the language of labels such as "noun", which always follow the first language.
        var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" +
            Uri.EscapeDataString(targetCode) + "&hl=" + Uri.EscapeDataString(labelCode) +
            "&dt=t&dt=bd&dt=md&dt=ex&dt=rm&dj=1";
        var json = await Post(url, text, cancellationToken).ConfigureAwait(false);

        return Parse(json, text, targetCode);
    }

    private static async Task<string> Post(string url, string text, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var content = new FormUrlEncodedContent([new KeyValuePair<string, string>("q", text)]);
            using var response = await Http.PostAsync(new Uri(url), content, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode != (HttpStatusCode)429)
            {
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }

            if (attempt == MaxAttempts)
            {
                throw new InvalidOperationException(
                    "Google is temporarily throttling requests from this network. Try again in a minute.");
            }

            await Task.Delay(1500 * attempt, cancellationToken).ConfigureAwait(false);
        }
    }

    private static LookupResult Parse(string json, string text, string targetCode)
    {
        var result = new LookupResult { Text = text, TargetCode = targetCode };
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.TryGetProperty("src", out var source))
        {
            result.SourceCode = source.GetString() ?? "";
        }

        if (root.TryGetProperty("sentences", out var sentences))
        {
            foreach (var sentence in sentences.EnumerateArray())
            {
                result.Translation += GetString(sentence, "trans");
                result.Transliteration += GetString(sentence, "translit");
                result.SourceTransliteration += GetString(sentence, "src_translit");
            }
        }

        if (root.TryGetProperty("dict", out var dictionary))
        {
            foreach (var group in dictionary.EnumerateArray())
            {
                result.Entries.Add(ParseEntry(group));
            }
        }

        if (root.TryGetProperty("definitions", out var definitions))
        {
            foreach (var group in definitions.EnumerateArray())
            {
                result.Definitions.Add(ParseDefinition(group));
            }
        }

        if (root.TryGetProperty("examples", out var examples) && examples.TryGetProperty("example", out var list))
        {
            foreach (var example in list.EnumerateArray())
            {
                var line = MarkupPattern().Replace(GetString(example, "text"), "");

                if (line.Length > 0 && result.Examples.Count < MaxExamples)
                {
                    result.Examples.Add(new ExampleLine(line, ""));
                }
            }
        }

        return result;
    }

    private static PartOfSpeechEntry ParseEntry(JsonElement group)
    {
        var entry = new PartOfSpeechEntry { PartOfSpeech = GetString(group, "pos") };

        if (!group.TryGetProperty("entry", out var words))
        {
            return entry;
        }

        foreach (var word in words.EnumerateArray())
        {
            var reverse = new List<string>();

            if (word.TryGetProperty("reverse_translation", out var reverseTranslations))
            {
                foreach (var back in reverseTranslations.EnumerateArray())
                {
                    reverse.Add(back.GetString() ?? "");
                }
            }

            var reverseText = string.Join(", ", reverse);
            var suffix = reverseText.Length > 0 ? $"   ({reverseText})" : "";

            entry.Items.Add($"{entry.Items.Count + 1}.  {GetString(word, "word")}{suffix}");
        }

        return entry;
    }

    private static DefinitionEntry ParseDefinition(JsonElement group)
    {
        var entry = new DefinitionEntry { PartOfSpeech = GetString(group, "pos") };

        if (!group.TryGetProperty("entry", out var glosses))
        {
            return entry;
        }

        foreach (var gloss in glosses.EnumerateArray())
        {
            var example = GetString(gloss, "example");
            var quoted = example.Length > 0 ? "“" + example + "”" : "";

            entry.Items.Add(new DefinitionLine(
                $"{entry.Items.Count + 1}.  {GetString(gloss, "gloss")}", quoted, GetLabels(gloss)));
        }

        return entry;
    }

    /// <summary>
    /// Joins the subject (Mathematics, Physics, Computing…), register and region labels of one definition.
    /// </summary>
    private static string GetLabels(JsonElement gloss)
    {
        if (!gloss.TryGetProperty("label_info", out var info) || info.ValueKind != JsonValueKind.Object)
        {
            return "";
        }

        var labels = new List<string>();

        foreach (var kind in info.EnumerateObject())
        {
            if (kind.Value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            labels.AddRange(kind.Value.EnumerateArray().Select(label => label.GetString() ?? "").Where(label => label.Length > 0));
        }

        return string.Join(" · ", labels);
    }

    private static string GetString(JsonElement element, string name)
    {
        if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? "";
        }

        return "";
    }
}
