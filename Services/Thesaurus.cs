using System.Text.Json;

using Widi.Models;

namespace Widi.Services;

/// <summary>
/// Looks up synonyms and antonyms (Free Dictionary API and Datamuse) and word suggestions (Datamuse).
/// Both services are free, need no API key and cover English only.
/// </summary>
public static class Thesaurus
{
    private const int MaxWords = 12;
    private const int MaxSuggestions = 20;

    private static readonly HttpClient Http = CreateClient();

    /// <summary>
    /// Gets synonyms and antonyms for an English word, grouped by part of speech where the source knows it.
    /// A failing service gives an empty list instead of an error, because the thesaurus is an extra.
    /// </summary>
    /// <param name="word">The English word.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The groups, possibly empty.</returns>
    public static async Task<List<ThesaurusGroup>> Get(string word, CancellationToken cancellationToken = default)
    {
        var local = Packs.Find("en")?.GetThesaurus(word);

        if (local is { Count: > 0 })
        {
            return local;
        }

        var key = $"thesaurus:{word.ToLowerInvariant()}";

        if (DiskCache.TryGet(key, DiskCacheContext.Default.ListThesaurusGroup, out var stored) && stored is not null)
        {
            return stored;
        }

        var groups = await Fetch(word, cancellationToken).ConfigureAwait(false);

        if (groups.Count > 0)
        {
            DiskCache.Set(key, groups, DiskCacheContext.Default.ListThesaurusGroup);
        }

        return groups;
    }

    private static async Task<List<ThesaurusGroup>> Fetch(string word, CancellationToken cancellationToken)
    {
        var escaped = Uri.EscapeDataString(word);
        var dictionary = Safe(() => GetDictionary(escaped, cancellationToken));
        var synonyms = Safe(() => GetWords("rel_syn", escaped, cancellationToken));
        var antonyms = Safe(() => GetWords("rel_ant", escaped, cancellationToken));

        await Task.WhenAll(dictionary, synonyms, antonyms).ConfigureAwait(false);

        var groups = dictionary.Result;

        if (groups.Count == 0 && (synonyms.Result.Count > 0 || antonyms.Result.Count > 0))
        {
            groups.Add(new ThesaurusGroup("", Join(synonyms.Result), Join(antonyms.Result)));
        }

        return groups;
    }

    /// <summary>
    /// Gets English words that start like the typed text, for the list of similar words.
    /// </summary>
    /// <param name="prefix">The text typed so far.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The suggested words, possibly empty.</returns>
    public static async Task<List<string>> Suggest(string prefix, CancellationToken cancellationToken = default)
    {
        var local = Packs.Find("en")?.Suggest(prefix, MaxSuggestions);

        if (local is { Count: > 0 })
        {
            return local;
        }

        try
        {
            var url = $"https://api.datamuse.com/sug?max={MaxSuggestions}&s={Uri.EscapeDataString(prefix)}";
            using var document = await GetJson(url, cancellationToken).ConfigureAwait(false);

            return ReadWords(document);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return [];
        }
    }

    private static HttpClient CreateClient()
    {
        return WebClient.Create(TimeSpan.FromSeconds(10), "Widi/1.0");
    }

    private static async Task<T> Safe<T>(Func<Task<T>> action)
        where T : new()
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new T();
        }
    }

    private static async Task<JsonDocument> GetJson(string url, CancellationToken cancellationToken)
    {
        using var response = await Http.GetAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        return JsonDocument.Parse(text);
    }

    private static async Task<List<string>> GetWords(
        string relation, string escaped, CancellationToken cancellationToken)
    {
        var url = $"https://api.datamuse.com/words?max={MaxWords}&{relation}={escaped}";
        using var document = await GetJson(url, cancellationToken).ConfigureAwait(false);

        return ReadWords(document);
    }

    private static List<string> ReadWords(JsonDocument document)
    {
        return [.. document.RootElement.EnumerateArray()
            .Select(item => item.GetStringOrEmpty("word"))
            .Where(word => word.Length > 0)];
    }

    private static async Task<List<ThesaurusGroup>> GetDictionary(string escaped, CancellationToken cancellationToken)
    {
        using var document = await GetJson(
            $"https://api.dictionaryapi.dev/api/v2/entries/en/{escaped}", cancellationToken).ConfigureAwait(false);

        var byPartOfSpeech = new Dictionary<string, (List<string> Synonyms, List<string> Antonyms)>();

        foreach (var entry in document.RootElement.EnumerateArray())
        {
            if (!entry.TryGetProperty("meanings", out var meanings))
            {
                continue;
            }

            foreach (var meaning in meanings.EnumerateArray())
            {
                var pos = meaning.GetStringOrEmpty("partOfSpeech");

                if (!byPartOfSpeech.TryGetValue(pos, out var lists))
                {
                    lists = ([], []);
                    byPartOfSpeech[pos] = lists;
                }

                Collect(meaning, "synonyms", lists.Synonyms);
                Collect(meaning, "antonyms", lists.Antonyms);

                if (meaning.TryGetProperty("definitions", out var definitions))
                {
                    foreach (var definition in definitions.EnumerateArray())
                    {
                        Collect(definition, "synonyms", lists.Synonyms);
                        Collect(definition, "antonyms", lists.Antonyms);
                    }
                }
            }
        }

        return [.. byPartOfSpeech
            .Where(pair => pair.Value.Synonyms.Count > 0 || pair.Value.Antonyms.Count > 0)
            .Select(pair => new ThesaurusGroup(pair.Key, Join(pair.Value.Synonyms), Join(pair.Value.Antonyms)))];
    }

    private static void Collect(JsonElement element, string name, List<string> target)
    {
        if (!element.TryGetProperty(name, out var list))
        {
            return;
        }

        foreach (var item in list.EnumerateArray())
        {
            var word = item.GetString();

            if (!string.IsNullOrEmpty(word) && !target.Contains(word, StringComparer.OrdinalIgnoreCase))
            {
                target.Add(word);
            }
        }
    }

    private static string Join(List<string> words)
    {
        return string.Join(", ", words.Take(MaxWords));
    }
}
