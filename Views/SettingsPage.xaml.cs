using System.Diagnostics.CodeAnalysis;

using Microsoft.UI.Xaml.Controls;

using Widi.ViewModels;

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
}
