namespace Widi.Models;

/// <summary>
/// A language that can be translated from or to.
/// </summary>
/// <param name="Code">The language code used by the translation service.</param>
/// <param name="Name">The English display name.</param>
public sealed record Language(string Code, string Name)
{
    /// <summary>
    /// Returns the display name so the language reads well in lists.
    /// </summary>
    public override string ToString()
    {
        return Name;
    }
}
