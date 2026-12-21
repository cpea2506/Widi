namespace Widi.Models;

/// <summary>
/// The parsed answer of one translation request.
/// </summary>
public sealed class LookupResult
{
    /// <summary>
    /// Gets or sets the original text.
    /// </summary>
    public string Text { get; set; } = "";

    /// <summary>
    /// Gets or sets the detected source language code.
    /// </summary>
    public string SourceCode { get; set; } = "";

    /// <summary>
    /// Gets or sets the target language code.
    /// </summary>
    public string TargetCode { get; set; } = "";

    /// <summary>
    /// Gets or sets the translated text.
    /// </summary>
    public string Translation { get; set; } = "";

    /// <summary>
    /// Gets or sets the transliteration of the translation.
    /// </summary>
    public string Transliteration { get; set; } = "";

    /// <summary>
    /// Gets or sets the transliteration of the original text.
    /// </summary>
    public string SourceTransliteration { get; set; } = "";

    /// <summary>
    /// Gets the alternative translations grouped by part of speech.
    /// </summary>
    public List<PartOfSpeechEntry> Entries { get; } = [];

    /// <summary>
    /// Gets the definitions grouped by part of speech.
    /// </summary>
    public List<DefinitionEntry> Definitions { get; } = [];

    /// <summary>
    /// Gets the example sentences.
    /// </summary>
    public List<ExampleLine> Examples { get; } = [];

    /// <summary>
    /// Gets the synonyms and antonyms.
    /// </summary>
    public List<ThesaurusGroup> Thesaurus { get; } = [];

    /// <summary>
    /// Gets or sets the word for "Examples" in the language of the translation.
    /// </summary>
    public string ExamplesTitle { get; set; } = "Examples";

    /// <summary>
    /// Gets or sets a value indicating whether the slower extras (example translations, thesaurus) were added.
    /// </summary>
    public bool IsEnriched { get; set; }

    /// <summary>
    /// Gets or sets the running request for the extras, which every lookup of this result shares.
    /// </summary>
    public Task? Enrichment { get; set; }

    /// <summary>
    /// Gets the display text such as "English → Vietnamese".
    /// </summary>
    public string LanguagePair => $"{GetLanguageName(SourceCode)} → {GetLanguageName(TargetCode)}";

    /// <summary>
    /// Gets a value indicating whether a transliteration exists.
    /// </summary>
    public bool HasTransliteration => Transliteration.Length > 0;

    /// <summary>
    /// Gets a value indicating whether a source transliteration exists.
    /// </summary>
    public bool HasSourceTransliteration => SourceTransliteration.Length > 0;

    /// <summary>
    /// Gets a value indicating whether alternative translations exist.
    /// </summary>
    public bool HasEntries => Entries.Count > 0;

    /// <summary>
    /// Gets a value indicating whether definitions exist.
    /// </summary>
    public bool HasDefinitions => Definitions.Count > 0;

    /// <summary>
    /// Gets a value indicating whether example sentences exist.
    /// </summary>
    public bool HasExamples => Examples.Count > 0;

    /// <summary>
    /// Gets a value indicating whether synonyms or antonyms exist.
    /// </summary>
    public bool HasThesaurus => Thesaurus.Count > 0;

    private static string GetLanguageName(string code)
    {
        return LanguageCatalog.Get(code)?.Name ?? code;
    }
}
