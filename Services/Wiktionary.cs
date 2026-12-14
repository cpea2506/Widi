using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Widi.Services;

/// <summary>
/// One part of speech with its definitions from Wiktionary.
/// </summary>
/// <param name="PartOfSpeech">The part of speech in English, for example Noun.</param>
/// <param name="Glosses">The definition texts, in English, without numbers.</param>
public sealed record WiktionaryGroup(string PartOfSpeech, List<string> Glosses);

/// <summary>
/// Reads definitions from the English Wiktionary. It describes words of many languages, so it is a richer source than
/// the definitions that come with Google Translate. Free, no API key.
/// </summary>
public static partial class Wiktionary
{
    private const int MaxGroups = 6;
    private const int MaxGlosses = 5;

    private static readonly HttpClient Http = CreateClient();

    /// <summary>
    /// Gets the definitions of a word in the given language.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="languageCode">The language of the word, for example en or zh-CN.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The groups, or an empty list when Wiktionary has no entry or cannot be reached.</returns>
    public static async Task<List<WiktionaryGroup>> Get(
        string word, string languageCode, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = "https://en.wiktionary.org/api/rest_v1/page/definition/" + Uri.EscapeDataString(word);
            using var response = await Http.GetAsync(new Uri(url), cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return [];
            }

            var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            using var document = JsonDocument.Parse(text);
            var key = languageCode.Split('-')[0];

            if (!document.RootElement.TryGetProperty(key, out var sections))
            {
                return [];
            }

            var groups = new List<WiktionaryGroup>();

            foreach (var section in sections.EnumerateArray())
            {
                var glosses = new List<string>();

                if (section.TryGetProperty("definitions", out var definitions))
                {
                    foreach (var definition in definitions.EnumerateArray())
                    {
                        var gloss = definition.TryGetProperty("definition", out var value)
                            ? Clean(value.GetString() ?? "")
                            : "";

                        if (gloss.Length > 0 && glosses.Count < MaxGlosses)
                        {
                            glosses.Add(gloss);
                        }
                    }
                }

                var pos = section.TryGetProperty("partOfSpeech", out var p) ? p.GetString() ?? "" : "";

                if (glosses.Count > 0 && groups.Count < MaxGroups)
                {
                    groups.Add(new WiktionaryGroup(pos, glosses));
                }
            }

            return groups;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Wiktionary is an extra source. The Google definitions stay as a fallback.
            return [];
        }
    }

    [GeneratedRegex("<style[^>]*>.*?</style>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex StylePattern();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacePattern();

    private static string Clean(string html)
    {
        // The content of a style element is CSS, not text, so it goes before the tags do.
        var text = WebUtility.HtmlDecode(TagPattern().Replace(StylePattern().Replace(html, ""), ""));

        return SpacePattern().Replace(text, " ").Trim();
    }

    private static HttpClient CreateClient()
    {
        // Wikimedia rejects clients without a descriptive User-Agent.
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("WidiDictionary/1.0 (Windows desktop dictionary app)");

        return client;
    }
}
