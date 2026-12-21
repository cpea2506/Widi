
namespace Widi.Views;

/// <summary>
/// One shortcut row: an action and one or more key combinations that trigger it.
/// </summary>
public sealed record ShortcutItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ShortcutItem"/> class.
    /// </summary>
    /// <param name="action">What the shortcut does.</param>
    /// <param name="chords">The key combinations, for example "Ctrl+Alt+D". Each one triggers the action.</param>
    public ShortcutItem(string action, params string[] chords)
    {
        Action = action;

        var parts = new List<ShortcutPart>();
        foreach (var chord in chords)
        {
            if (parts.Count > 0)
            {
                parts.Add(new ShortcutPart("or", false));
            }

            parts.AddRange(chord.Split('+').Select(key => new ShortcutPart(key, true)));
        }

        Parts = parts;

        var spoken = string.Join(" or ", chords.Select(chord => chord.Replace("+,", "+comma").Replace("+", " plus ")));
        Spoken = $"{spoken}, {action}";
    }

    /// <summary>
    /// Gets what the shortcut does.
    /// </summary>
    public string Action { get; }

    /// <summary>
    /// Gets the key caps and separators shown on the right of the row.
    /// </summary>
    public IReadOnlyList<ShortcutPart> Parts { get; }

    /// <summary>
    /// Gets the text a screen reader reads for the row.
    /// </summary>
    public string Spoken { get; }
}
