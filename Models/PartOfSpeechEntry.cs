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
