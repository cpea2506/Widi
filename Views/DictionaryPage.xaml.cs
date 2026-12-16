using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;

using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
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

        ModeBar.SelectedItem = ViewModel.IsFullEntry ? FullEntryItem : TranslationOnlyItem;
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
        FindInnerBox()?.SelectAll();
    }

    private void FocusQuery_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        FocusQuery();
        args.Handled = true;
    }

    private TextBox? FindInnerBox()
    {
        return Find(QueryBox);
    }

    private static TextBox? Find(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);

            if (child is TextBox box)
            {
                return box;
            }

            if (Find(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }
    private void QueryBox_Loaded(object sender, RoutedEventArgs e)
    {
        // The inner text box carries the input method and clipboard hooks that the auto suggest box hides.
        if (FindInnerBox() is not { } box)
        {
            return;
        }

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(box, "QueryTextBox");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, "Word or phrase");
        box.TextCompositionStarted += (_, _) => ViewModel.IsComposing = true;
        box.TextCompositionEnded += (_, _) => ViewModel.EndComposition();
        box.LostFocus += (_, _) => ViewModel.CommitHistory();
        box.SelectionFlyout = LookUpMenu.Create(() => box.SelectedText);
        box.ContextFlyout = LookUpMenu.Create(() => box.SelectedText);
    }

    private void ModeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        ViewModel.IsFullEntry = ReferenceEquals(sender.SelectedItem, FullEntryItem);
    }
    private void Suggestion_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is string word)
        {
            _ = ViewModel.Pick(word);
        }
    }

    private void QueryBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var isControlDown = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(CoreVirtualKeyStates.Down);
        ICommand command = isControlDown ? ViewModel.TranslateCommand : ViewModel.LookUpCommand;

        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}