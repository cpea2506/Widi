namespace Widi.Models;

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
