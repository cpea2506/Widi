namespace Widi.Models;

/// <summary>
/// Translations grouped by part of speech. The items are pre-numbered display lines.
/// </summary>
public sealed class PartOfSpeechEntry
{
    /// <summary>
    /// Gets or sets the part of speech, for example noun.
    /// </summary>
    public string PartOfSpeech { get; set; } = "";

    /// <summary>
    /// Gets the numbered translation lines.
    /// </summary>
    public List<string> Items { get; } = [];
}

/// <summary>
/// One numbered definition with an optional example sentence.
/// </summary>
/// <param name="Gloss">The numbered definition text.</param>
/// <param name="Example">The quoted example sentence, or an empty string.</param>
/// <param name="Labels">Domain and register labels such as "Mathematics · informal", or an empty string.</param>
public sealed record DefinitionLine(string Gloss, string Example, string Labels = "")
{
    /// <summary>
    /// Gets a value indicating whether labels exist.
    /// </summary>
    public bool HasLabels => Labels.Length > 0;

    /// <summary>
    /// Gets a value indicating whether an example sentence exists.
    /// </summary>
    public bool HasExample => Example.Length > 0;
}

/// <summary>
/// An example sentence and its translation.
/// </summary>
/// <param name="Text">The example in the language of the looked-up word.</param>
/// <param name="Translation">The translation into the other configured language, or an empty string.</param>
public sealed record ExampleLine(string Text, string Translation)
{
    /// <summary>
    /// Gets a value indicating whether a translation exists.
    /// </summary>
    public bool HasTranslation => Translation.Length > 0;
}

/// <summary>
/// Definitions grouped by part of speech.
/// </summary>
public sealed class DefinitionEntry
{
    /// <summary>
    /// Gets or sets the part of speech, for example noun.
    /// </summary>
    public string PartOfSpeech { get; set; } = "";

    /// <summary>
    /// Gets the section header shown above the definitions.
    /// </summary>
    public string Header => $"{Title} · {PartOfSpeech}";

    /// <summary>
    /// Gets or sets the word for "Definitions" in the second language.
    /// </summary>
    public string Title { get; set; } = "Definitions";

    /// <summary>
    /// Gets the definition lines.
    /// </summary>
    public List<DefinitionLine> Items { get; } = [];
}

/// <summary>
/// Synonyms and antonyms for one part of speech. The words are comma separated display text.
/// </summary>
/// <param name="PartOfSpeech">The part of speech, or an empty string when unknown.</param>
/// <param name="Synonyms">The synonyms, or an empty string.</param>
/// <param name="Antonyms">The antonyms, or an empty string.</param>
/// <param name="ThesaurusTitle">The word for "Thesaurus" in the language of the translation.</param>
/// <param name="SynonymsTitle">The word for "Synonyms" in the language of the translation.</param>
/// <param name="AntonymsTitle">The word for "Antonyms" in the language of the translation.</param>
public sealed record ThesaurusGroup(
    string PartOfSpeech,
    string Synonyms,
    string Antonyms,
    string ThesaurusTitle = "Thesaurus",
    string SynonymsTitle = "Synonyms",
    string AntonymsTitle = "Antonyms")
{
    /// <summary>
    /// Gets the header line, for example "Thesaurus · noun".
    /// </summary>
    public string Header => PartOfSpeech.Length > 0 ? $"{ThesaurusTitle} · {PartOfSpeech}" : ThesaurusTitle;

    /// <summary>
    /// Gets a value indicating whether synonyms exist.
    /// </summary>
    public bool HasSynonyms => Synonyms.Length > 0;

    /// <summary>
    /// Gets a value indicating whether antonyms exist.
    /// </summary>
    public bool HasAntonyms => Antonyms.Length > 0;

    /// <summary>
    /// Gets the synonym line.
    /// </summary>
    public string SynonymLine => $"{SynonymsTitle}: {Synonyms}";

    /// <summary>
    /// Gets the antonym line.
    /// </summary>
    public string AntonymLine => $"{AntonymsTitle}: {Antonyms}";
}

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

    private static string GetLanguageName(string code)
    {
        return LanguageCatalog.Get(code)?.Name ?? code;
    }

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
}
