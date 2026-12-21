namespace Widi.Models;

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
