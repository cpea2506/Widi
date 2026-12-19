using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using Widi.ViewModels;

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

/// <summary>
/// Dialog that lists every keyboard shortcut in groups. It is shared by F1 and the Settings page.
/// </summary>
public sealed partial class ShortcutsDialog : ContentDialog
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ShortcutsDialog"/> class.
    /// </summary>
    public ShortcutsDialog()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Gets the shortcut groups shown in the dialog. Keep them in sync with the README.
    /// </summary>
    public List<ShortcutGroup> Groups { get; } =
    [
        new("Global",
        [
            new("Look up the selection in any app", GetChord(SettingsViewModel.Instance.LookupHotkeyText)),
            new("Translate the selection in any app", GetChord(SettingsViewModel.Instance.TranslateHotkeyText)),
            new("Look up text from a screen region", GetChord(SettingsViewModel.Instance.ScreenshotHotkeyText)),
            new("Look up the word under the pointer", "Ctrl+Alt+click"),
        ]),
        new("Search",
        [
            new("Look up the text in the search box", "Enter"),
            new("Focus the search box", "Ctrl+L", "Ctrl+F"),
        ]),
        new("Navigation",
        [
            new("Back", "Alt+Left"),
            new("Forward", "Alt+Right"),
            new("Open the Dictionary page", "Ctrl+1"),
            new("Open the Translate page", "Ctrl+2"),
            new("Open Settings", "Ctrl+,"),
        ]),
        new("Window",
        [
            new("Show keyboard shortcuts", "F1"),
            new("Close the window (Widi keeps running in the tray)", "Ctrl+W"),
            new("Quit Widi", "Ctrl+Q"),
            new("Close the popup", "Esc"),
        ]),
    ];

    private static string GetChord(string hotkeyText)
    {
        return hotkeyText.Replace(" + ", "+");
    }
}
