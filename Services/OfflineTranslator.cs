using Widi.Models;

namespace Widi.Services;

/// <summary>
/// Translates a single word from the installed language packs when Google Translate cannot be reached.
/// </summary>
public static class OfflineTranslator
{
    /// <summary>
    /// Finds a word-for-word translation, in the same direction that <see cref="Translator.Run"/> would choose.
    /// </summary>
    /// <param name="text">The text to look up.</param>
    /// <param name="first">The code of the first language.</param>
    /// <param name="second">The code of the second language.</param>
    /// <returns>The translation, or null when the text is not a single word that a pack knows.</returns>
    public static LookupResult? Translate(string text, string first, string second)
    {
        var word = text.Trim();

        if (word.Length == 0 || word.Any(char.IsWhiteSpace))
        {
            return null;
        }

        // The pack that lists the word tells which of the two languages it is in.
        return Find(word, first, second) ?? Find(word, second, first);
    }

    private static LookupResult? Find(string word, string source, string target)
    {
        var translation = Packs.Find(source)?.GetTranslation(word, Packs.GetBaseCode(target));

        return translation is null
            ? null
            : new LookupResult { Text = word, SourceCode = source, TargetCode = target, Translation = translation };
    }
}
