namespace Widi.Models;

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
