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
    private const string ThrottledMessage =
        "Google is temporarily throttling requests from this network. Try again in a minute.";

    private static readonly TimeSpan DefaultCooldown = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan MaxCooldown = TimeSpan.FromMinutes(5);

    private static long cooldownUntilTicks;

    private static readonly HttpClient Http = CreateClient();
    private static readonly RecentCache<LookupResult> Cache = new(CachedResultCount);

    /// <summary>
    /// Detects the source language. When it is the first language the text is translated to the second language,
    /// otherwise it is translated to the first language.
    /// </summary>
    /// <param name="text">The text to look up.</param>
    /// <param name="first">The code of the first language.</param>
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

        LookupResult result;

        try
        {
            result = await Fetch(text, second, cancellationToken).ConfigureAwait(false);

            if (!LanguageCatalog.AreSame(result.SourceCode, first) && !LanguageCatalog.AreSame(result.TargetCode, first))
            {
                result = await Fetch(text, first, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (IsUnreachable(exception, cancellationToken))
        {
            // Offline or throttled: a downloaded pack can still give the translation of a single word.
            // The answer is not cached, so the next lookup asks Google again.
            var offline = OfflineTranslator.Translate(text, first, second);

            if (offline is null)
            {
                throw;
            }

            return offline;
        }

        Cache.Set(key, result);

        return result;
    }

    private static bool IsUnreachable(Exception exception, CancellationToken cancellationToken)
    {
        // A timeout of the HTTP client is reported as a cancellation that the caller did not ask for.
        return exception is HttpRequestException or InvalidOperationException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);
    }

    /// <summary>
    /// Adds the slower extras (example translations, synonyms and antonyms) to a result that is already shown, so
    /// the main answer does not wait for them. The caller continues on its own context, which is where the result
    /// is changed.
    /// </summary>
    /// <param name="result">The result from <see cref="Run"/>.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>A task that completes when the extras were added.</returns>
    public static async Task Enrich(LookupResult result, CancellationToken cancellationToken = default)
    {
        if (result.IsEnriched)
        {
            return;
        }

        var running = result.Enrichment ??= AddExtras(result, cancellationToken);

        try
        {
            await running.WaitAsync(cancellationToken);
        }
        catch (Exception) when (running.IsCompleted)
        {
            // A failed or cancelled attempt is not reused, so a later lookup of the same text tries again.
            if (ReferenceEquals(result.Enrichment, running))
            {
                result.Enrichment = null;
            }

            if (running.IsCanceled && !cancellationToken.IsCancellationRequested)
            {
                // The lookup that started the requests was replaced, so this one starts them again.
                await Enrich(result, cancellationToken);
                return;
            }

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
        var url = BuildUrl(sourceCode, targetCode, "dt=t&dt=rm");
        var json = await Post(url, text, cancellationToken).ConfigureAwait(false);
        var result = Parse(json, text, targetCode);

        if (result.SourceCode.Length == 0)
        {
            result.SourceCode = sourceCode;
        }

        return result;
    }

    private static async Task AddExtras(LookupResult result, CancellationToken cancellationToken)
    {
        var thesaurus = IsEnglishWord(result)
            ? Thesaurus.Get(result.Text, cancellationToken)
            : Task.FromResult<List<ThesaurusGroup>>([]);
        var examples = TranslateExamples(result, cancellationToken);
        var definitions = BuildDefinitions(result, cancellationToken);

        var labels = TranslateLabels(result, cancellationToken);

        await Task.WhenAll(thesaurus, examples, definitions, labels);

        if (labels.Result is { } titles)
        {
            result.ExamplesTitle = titles[0];
            result.Thesaurus.AddRange(thesaurus.Result.Select(group => group with
            {
                ThesaurusTitle = titles[1],
                SynonymsTitle = titles[2],
                AntonymsTitle = titles[3],
            }));
        }
        else
        {
            result.Thesaurus.AddRange(thesaurus.Result);
        }

        if (definitions.Result.Count > 0)
        {
            result.Definitions.Clear();
            result.Definitions.AddRange(definitions.Result);
        }

        for (var index = 0; index < examples.Result.Length; index++)
        {
            result.Examples[index] = result.Examples[index] with { Translation = examples.Result[index] };
        }

        result.IsEnriched = true;
    }

    private static bool IsEnglishWord(LookupResult result)
    {
        return LanguageCatalog.AreSame(result.SourceCode, "en") && !result.Text.Any(char.IsWhiteSpace);
    }

    /// <summary>
    /// Takes the definitions from Wiktionary (or from Google when Wiktionary has none) and translates them and their
    /// part-of-speech names into the language of the translation, with one request for all lines.
    /// </summary>
    private static async Task<List<DefinitionEntry>> BuildDefinitions(
        LookupResult result, CancellationToken cancellationToken)
    {
        var groups = new List<(string Pos, List<string> Glosses)>();

        if (!result.Text.Any(char.IsWhiteSpace))
        {
            var wiktionary = await Wiktionary.Get(result.Text, result.SourceCode, cancellationToken)
                .ConfigureAwait(false);

            groups.AddRange(wiktionary.Select(group => (group.PartOfSpeech, group.Glosses)));
        }

        if (groups.Count == 0)
        {
            groups.AddRange(result.Definitions.Select(definition => (
                definition.PartOfSpeech,
                definition.Items.Select(line => NumberPattern().Replace(line.Gloss, "")).ToList())));
        }

        if (groups.Count == 0)
        {
            return [];
        }

        // Definitions follow the language of the translation. Wiktionary writes them in English.
        var target = result.TargetCode;
        var lines = new List<string> { "Definitions" };

        foreach (var (pos, glosses) in groups)
        {
            lines.Add(pos);
            lines.AddRange(glosses);
        }

        var translated = LanguageCatalog.AreSame(target, "en")
            ? lines
            : await TranslateLines(lines, target, cancellationToken).ConfigureAwait(false) ?? lines;
        var next = 1;
        var entries = new List<DefinitionEntry>();

        foreach (var (_, glosses) in groups)
        {
            var entry = new DefinitionEntry
            {
                PartOfSpeech = translated[next++].ToLowerInvariant(),
                Title = translated[0],
            };

            foreach (var _ in glosses)
            {
                entry.Items.Add(new DefinitionLine($"{entry.Items.Count + 1}.  {translated[next++]}", ""));
            }

            entries.Add(entry);
        }

        return entries;
    }

    /// <summary>
    /// Translates several lines with one request and splits the answer at the line breaks.
    /// </summary>
    /// <returns>The translated lines, or null when the answer does not have as many lines as the question.</returns>
    private static async Task<List<string>?> TranslateLines(
        List<string> lines, string targetCode, CancellationToken cancellationToken)
    {
        try
        {
            var url = BuildUrl("auto", targetCode, "dt=t");
            var joined = string.Join("\n", lines.Select(line => line.Replace('\n', ' ')));
            var json = await Post(url, joined, cancellationToken).ConfigureAwait(false);
            var translation = Parse(json, joined, targetCode).Translation;
            var parts = translation.Split('\n').Select(part => part.Trim()).ToList();

            if (parts.Count == lines.Count)
            {
                return parts;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Fall through to the line by line translation below.
        }

        // The batch answer did not split cleanly. Translate line by line, a few at a time.
        using var limit = new SemaphoreSlim(4);
        var singles = await Task.WhenAll(lines.Select(async line =>
        {
            await limit.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                var single = await TranslateLine(line, targetCode, cancellationToken).ConfigureAwait(false);

                return single.Length > 0 ? single : line;
            }
            finally
            {
                limit.Release();
            }
        })).ConfigureAwait(false);

        return [.. singles];
    }

    [GeneratedRegex(@"^\d+\.\s+")]
    private static partial Regex NumberPattern();

    /// <summary>
    /// Translates the section labels (Examples, Thesaurus, Synonyms, Antonyms) into the language of the translation.
    /// </summary>
    /// <returns>The four labels in that order, or null when they stay English.</returns>
    private static async Task<List<string>?> TranslateLabels(LookupResult result, CancellationToken cancellationToken)
    {
        if (LanguageCatalog.AreSame(result.TargetCode, "en"))
        {
            return null;
        }

        var labels = await TranslateLines(
            ["Examples", "Thesaurus", "Synonyms", "Antonyms"], result.TargetCode, cancellationToken)
            .ConfigureAwait(false);

        return labels is { Count: 4 } ? labels : null;
    }

    private static Task<string[]> TranslateExamples(LookupResult result, CancellationToken cancellationToken)
    {
        // Examples are written in the language of the word. Translate them to the language of the translation.
        var target = result.TargetCode;

        return Task.WhenAll(result.Examples.Select(example => TranslateLine(example.Text, target, cancellationToken)));
    }

    private static async Task<string> TranslateLine(string text, string targetCode, CancellationToken cancellationToken)
    {
        try
        {
            var url = BuildUrl("auto", targetCode, "dt=t");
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
        // Google throttles clients without a browser-like User-Agent more aggressively.
        var client = WebClient.Create(
            TimeSpan.FromSeconds(15),
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/133.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Accept.ParseAdd("*/*");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");

        return client;
    }

    private static async Task<LookupResult> Fetch(
        string text, string targetCode, CancellationToken cancellationToken)
    {
        // hl sets the language of labels such as "noun", which follow the language of the translation.
        var url = BuildUrl("auto", targetCode, $"hl={Uri.EscapeDataString(targetCode)}&dt=t&dt=bd&dt=md&dt=ex&dt=rm");
        var json = await Post(url, text, cancellationToken).ConfigureAwait(false);

        return Parse(json, text, targetCode);
    }

    private static string BuildUrl(string sourceCode, string targetCode, string options)
    {
        return $"https://translate.googleapis.com/translate_a/single?client=gtx&sl={Uri.EscapeDataString(sourceCode)}" +
            $"&tl={Uri.EscapeDataString(targetCode)}&{options}&dj=1";
    }

    private static async Task<string> Post(string url, string text, CancellationToken cancellationToken)
    {
        // While cooling down after repeated 429s, fail fast instead of sending more requests that would be refused.
        if (DateTime.UtcNow.Ticks < Interlocked.Read(ref cooldownUntilTicks))
        {
            throw new InvalidOperationException(ThrottledMessage);
        }

        for (var attempt = 1; ; attempt++)
        {
            using var content = new FormUrlEncodedContent((KeyValuePair<string, string>[])[new("q", text)]);
            using var response = await Http.PostAsync(new Uri(url), content, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode != (HttpStatusCode)429)
            {
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }

            if (attempt == MaxAttempts)
            {
                StartCooldown(response);
                throw new InvalidOperationException(ThrottledMessage);
            }

            await Task.Delay(1500 * attempt, cancellationToken).ConfigureAwait(false);
        }
    }

    private static void StartCooldown(HttpResponseMessage response)
    {
        var wait = response.Headers.RetryAfter is { } retryAfter
            ? retryAfter.Delta ?? (retryAfter.Date is { } date ? date - DateTimeOffset.UtcNow : TimeSpan.Zero)
            : TimeSpan.Zero;

        if (wait <= TimeSpan.Zero)
        {
            wait = DefaultCooldown;
        }

        if (wait > MaxCooldown)
        {
            wait = MaxCooldown;
        }

        Interlocked.Exchange(ref cooldownUntilTicks, (DateTime.UtcNow + wait).Ticks);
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
                result.Translation += sentence.GetStringOrEmpty("trans");
                result.Transliteration += sentence.GetStringOrEmpty("translit");
                result.SourceTransliteration += sentence.GetStringOrEmpty("src_translit");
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
                var line = MarkupPattern().Replace(example.GetStringOrEmpty("text"), "");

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
        var entry = new PartOfSpeechEntry { PartOfSpeech = group.GetStringOrEmpty("pos") };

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

            entry.Items.Add($"{entry.Items.Count + 1}.  {word.GetStringOrEmpty("word")}{suffix}");
        }

        return entry;
    }

    private static DefinitionEntry ParseDefinition(JsonElement group)
    {
        var entry = new DefinitionEntry { PartOfSpeech = group.GetStringOrEmpty("pos") };

        if (!group.TryGetProperty("entry", out var glosses))
        {
            return entry;
        }

        foreach (var gloss in glosses.EnumerateArray())
        {
            var example = gloss.GetStringOrEmpty("example");
            var quoted = example.Length > 0 ? $"“{example}”" : "";

            entry.Items.Add(new DefinitionLine(
                $"{entry.Items.Count + 1}.  {gloss.GetStringOrEmpty("gloss")}", quoted, GetLabels(gloss)));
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

            labels.AddRange(kind.Value.EnumerateArray()
                .Select(label => label.GetString() ?? "")
                .Where(label => label.Length > 0));
        }

        return string.Join(" · ", labels);
    }

}
