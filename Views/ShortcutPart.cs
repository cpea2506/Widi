using Microsoft.UI.Xaml;

namespace Widi.Views;

/// <summary>
/// A key cap or the word between two alternative key combinations.
/// </summary>
/// <param name="Text">The text to show.</param>
/// <param name="IsKey">True for a key cap, false for a separator such as "or".</param>
public sealed record ShortcutPart(string Text, bool IsKey)
{
    /// <summary>
    /// Gets the visibility of the key cap.
    /// </summary>
    public Visibility KeyVisibility => IsKey ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Gets the visibility of the separator text.
    /// </summary>
    public Visibility SeparatorVisibility => IsKey ? Visibility.Collapsed : Visibility.Visible;
}
