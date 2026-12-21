namespace Widi.Models;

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
