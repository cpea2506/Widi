using System.Diagnostics.CodeAnalysis;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using Widi.ViewModels;

using Windows.ApplicationModel.DataTransfer;

namespace Widi.Views;

/// <summary>
/// The sentence translation page, laid out like Google Translate.
/// </summary>
public sealed partial class TranslatePage : Page
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TranslatePage"/> class.
    /// </summary>
    public TranslatePage()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Gets the shared translation view model.
    /// </summary>
    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Bound from XAML through an instance.")]
    public TranslateViewModel ViewModel => App.Translate;

    /// <summary>
    /// Moves the focus to the input box.
    /// </summary>
    public void FocusInput()
    {
        InputBox.Focus(FocusState.Programmatic);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(ViewModel.Output);
        Clipboard.SetContent(package);
    }
}
