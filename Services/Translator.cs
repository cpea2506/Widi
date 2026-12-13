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
    private const int MaxCachedResults = 500;
    private const int MaxExamples = 5;

    private static readonly HttpClient Http = CreateClient();
    private static readonly Dictionary<string, LookupResult> Cache = [];

    /// <summary>
    /// Detects the source language. When it is the first language the text is translated to the second language,
    /// otherwise it is translated to the first language.
    /// </summary>
    /// <param name="text">The text to look up.</param>
    /// <param name="first">The code of the first (usually NativeMethods) language.</param>
    /// <param name="second">The code of the second language.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The parsed translation result.</returns>
    public static async Task<LookupResult> Run(
        string text, string first, string second, CancellationToken cancellationToken = default)
    {
        var result = await Fetch(text, second, cancellationToken).ConfigureAwait(false);

        if (!LanguageCatalog.AreSame(result.SourceCode, first) && !LanguageCatalog.AreSame(result.TargetCode, first))
        {
            result = await Fetch(text, first, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    [GeneratedRegex("<.*?>")]
    private static partial Regex MarkupPattern();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Widi/1.0");

        return client;
    }

    private static async Task<LookupResult> Fetch(string text, string targetCode, CancellationToken cancellationToken)
    {
        var key = targetCode + "\u0001" + text;

        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var cached))
            {
                return cached;
            }
        }

        var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=" +
            Uri.EscapeDataString(targetCode) + "&dt=t&dt=bd&dt=md&dt=ex&dt=rm&dj=1";
        var json = await Post(url, text, cancellationToken).ConfigureAwait(false);

        var result = Parse(json, text, targetCode);

        lock (Cache)
        {
            if (Cache.Count > MaxCachedResults)
            {
                Cache.Clear();
            }

            Cache[key] = result;
        }

        return result;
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
                    result.Examples.Add("• " + line);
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

            entry.Items.Add(new DefinitionLine($"{entry.Items.Count + 1}.  {GetString(gloss, "gloss")}", quoted));
        }

        return entry;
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
