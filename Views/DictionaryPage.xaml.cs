using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using Widi.ViewModels;

using Windows.System;
using Windows.UI.Core;

namespace Widi.Views;

/// <summary>
/// The page with the search box, the history buttons and the result.
/// </summary>
public sealed partial class DictionaryPage : Page
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryPage"/> class.
    /// </summary>
    public DictionaryPage()
    {
        InitializeComponent();

        QueryBox.SelectionFlyout = LookUpMenu.Create(() => QueryBox.SelectedText);
        QueryBox.ContextFlyout = LookUpMenu.Create(() => QueryBox.SelectedText);
    }

    /// <summary>
    /// Gets the shared dictionary view model.
    /// </summary>
    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Bound from XAML through an instance.")]
    public DictionaryViewModel ViewModel => App.Dictionary;

    /// <summary>
    /// Moves the focus to the search box and selects its text.
    /// </summary>
    public void FocusQuery()
    {
        QueryBox.Focus(FocusState.Programmatic);
        QueryBox.SelectAll();
    }

    private void FocusQuery_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        FocusQuery();
        args.Handled = true;
    }

    private void QueryBox_TextCompositionStarted(TextBox sender, TextCompositionStartedEventArgs args)
    {
        ViewModel.IsComposing = true;
    }

    private void QueryBox_TextCompositionEnded(TextBox sender, TextCompositionEndedEventArgs args)
    {
        ViewModel.EndComposition();
    }

    private void Suggestion_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is string word)
        {
            _ = ViewModel.Pick(word);
        }
    }

    private void QueryBox_LostFocus(object sender, RoutedEventArgs e)
    {
        ViewModel.CommitHistory();
    }

    private void QueryBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter)
        {
            return;
        }

        var isControlDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);
        ICommand command = isControlDown ? ViewModel.TranslateCommand : ViewModel.LookUpCommand;

        if (command.CanExecute(null))
        {
            command.Execute(null);
        }

        e.Handled = true;
    }
}
