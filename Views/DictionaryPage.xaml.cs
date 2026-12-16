using System.Diagnostics.CodeAnalysis;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

using Widi.ViewModels;

namespace Widi.Views;

/// <summary>
/// The page with the search box, the history buttons and the result.
/// </summary>
public sealed partial class DictionaryPage : Page
{
    private TextBox? inputBox;

    /// <summary>
    /// Initializes a new instance of the <see cref="DictionaryPage"/> class.
    /// </summary>
    public DictionaryPage()
    {
        InitializeComponent();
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
        // The page is cached and loads again after each navigation, so detach first and attach exactly once.
        DetachInputBox();

        if (FindInnerBox() is not { } box)
        {
            return;
        }

        inputBox = box;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAutomationId(box, "QueryTextBox");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, "Word or phrase");
        box.TextCompositionStarted += InputBox_TextCompositionStarted;
        box.TextCompositionEnded += InputBox_TextCompositionEnded;
        box.LostFocus += InputBox_LostFocus;
        box.SelectionFlyout = LookUpMenu.Create(() => box.SelectedText);
        box.ContextFlyout = LookUpMenu.Create(() => box.SelectedText);
    }

    private void QueryBox_Unloaded(object sender, RoutedEventArgs e)
    {
        DetachInputBox();
    }

    private void DetachInputBox()
    {
        if (inputBox is not { } box)
        {
            return;
        }

        box.TextCompositionStarted -= InputBox_TextCompositionStarted;
        box.TextCompositionEnded -= InputBox_TextCompositionEnded;
        box.LostFocus -= InputBox_LostFocus;
        box.SelectionFlyout = null;
        box.ContextFlyout = null;
        inputBox = null;
    }

    private void InputBox_TextCompositionStarted(TextBox sender, TextCompositionStartedEventArgs args)
    {
        ViewModel.IsComposing = true;
    }

    private void InputBox_TextCompositionEnded(TextBox sender, TextCompositionEndedEventArgs args)
    {
        ViewModel.EndComposition();
    }

    private void InputBox_LostFocus(object sender, RoutedEventArgs e)
    {
        ViewModel.CommitHistory();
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
        if (ViewModel.LookUpCommand.CanExecute(null))
        {
            ViewModel.LookUpCommand.Execute(null);
        }
    }
}
