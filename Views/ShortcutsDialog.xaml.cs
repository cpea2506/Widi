using Microsoft.UI.Xaml.Controls;

using Widi.ViewModels;

namespace Widi.Views;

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
