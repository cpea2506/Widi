using System.Diagnostics.CodeAnalysis;

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using Widi.Models;
using Widi.ViewModels;

using Windows.System;
using Windows.UI.Core;

namespace Widi.Views;

/// <summary>
/// The page with the language, startup and mouse lookup settings.
/// </summary>
public sealed partial class SettingsPage : Page
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsPage"/> class.
    /// </summary>
    public SettingsPage()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Gets the shared settings view model.
    /// </summary>
    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Bound from XAML through an instance.")]
    public SettingsViewModel ViewModel => SettingsViewModel.Instance;

    /// <summary>
    /// Gets the list of offline language packs.
    /// </summary>
    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Bound from XAML through an instance.")]
    public PackManagerViewModel PackManager => SettingsViewModel.Instance.PackManager;

    private static bool IsModifierKey(VirtualKey key)
    {
        return key is VirtualKey.Control or VirtualKey.LeftControl or VirtualKey.RightControl
            or VirtualKey.Menu or VirtualKey.LeftMenu or VirtualKey.RightMenu
            or VirtualKey.Shift or VirtualKey.LeftShift or VirtualKey.RightShift
            or VirtualKey.LeftWindows or VirtualKey.RightWindows;
    }

    private static bool IsDown(VirtualKey key)
    {
        return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await PackManager.EnsureLoaded();
    }

    private void Hotkey_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Tab must keep moving the focus out of the box.
        if (e.Key == VirtualKey.Tab)
        {
            return;
        }

        e.Handled = true;

        if (IsModifierKey(e.Key))
        {
            return;
        }

        var modifiers = 0u;
        modifiers |= IsDown(VirtualKey.Control) ? Hotkey.Control : 0;
        modifiers |= IsDown(VirtualKey.Menu) ? Hotkey.Alt : 0;
        modifiers |= IsDown(VirtualKey.Shift) ? Hotkey.Shift : 0;
        modifiers |= IsDown(VirtualKey.LeftWindows) || IsDown(VirtualKey.RightWindows) ? Hotkey.Windows : 0;

        var hotkey = new Hotkey(modifiers, (uint)e.Key);

        // Shift alone would take over a typing key in every app.
        if (!hotkey.HasCommandModifier)
        {
            ViewModel.HotkeyMessage = "A shortcut needs Ctrl, Alt or Win.";
            return;
        }

        switch ((sender as FrameworkElement)?.Tag as string)
        {
            case "lookup":
                ViewModel.LookupHotkey = hotkey;
                break;
            case "translate":
                ViewModel.TranslateHotkey = hotkey;
                break;
            case "screenshot":
                ViewModel.ScreenshotHotkey = hotkey;
                break;
        }
    }

    private void ShowShortcuts_Click(object sender, RoutedEventArgs e)
    {
        _ = App.Main.ShowShortcuts();
    }

    private void ResetHotkeys_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.LookupHotkey = SettingsViewModel.DefaultLookup;
        ViewModel.TranslateHotkey = SettingsViewModel.DefaultTranslate;
        ViewModel.ScreenshotHotkey = SettingsViewModel.DefaultScreenshot;
    }
}
