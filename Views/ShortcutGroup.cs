
namespace Widi.Views;

/// <summary>
/// A group of related shortcuts with a heading.
/// </summary>
/// <param name="title">The group heading.</param>
/// <param name="items">The shortcuts in the group.</param>
public sealed class ShortcutGroup(string title, List<ShortcutItem> items)
{
    /// <summary>
    /// Gets the group heading.
    /// </summary>
    public string Title { get; } = title;

    /// <summary>
    /// Gets the shortcuts in the group.
    /// </summary>
    public List<ShortcutItem> Items { get; } = items;
}
