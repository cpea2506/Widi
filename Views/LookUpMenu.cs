using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Widi.Views;

/// <summary>
/// Adds a macOS style "Look Up" command to the selection and context flyouts of text controls.
/// </summary>
public static class LookUpMenu
{
    /// <summary>
    /// Identifies the Enabled attached property.
    /// </summary>
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(LookUpMenu), new PropertyMetadata(false, OnEnabledChanged));

    /// <summary>
    /// Gets a value indicating whether the Look Up command is added to the control.
    /// </summary>
    /// <param name="element">The control to read from.</param>
    /// <returns>True when the command is enabled.</returns>
    public static bool GetEnabled(DependencyObject element)
    {
        return (bool)element.GetValue(EnabledProperty);
    }

    /// <summary>
    /// Sets a value indicating whether the Look Up command is added to the control.
    /// </summary>
    /// <param name="element">The control to change.</param>
    /// <param name="value">True to add the command.</param>
    public static void SetEnabled(DependencyObject element, bool value)
    {
        element.SetValue(EnabledProperty, value);
    }

    /// <summary>
    /// Builds a command bar flyout whose extra "Look Up" command opens the selection in the Dictionary.
    /// </summary>
    /// <param name="getSelection">Returns the text that is currently selected.</param>
    /// <returns>The new flyout.</returns>
    public static TextCommandBarFlyout Create(Func<string> getSelection)
    {
        var flyout = new TextCommandBarFlyout();
        var button = new AppBarButton { Label = "Look Up", Icon = new FontIcon { Glyph = "" } };

        AutomationProperties.SetAutomationId(button, "LookUpSelectionButton");
        button.Click += async (_, _) =>
        {
            flyout.Hide();
            var text = getSelection().Trim();

            if (text.Length > 0)
            {
                await App.Main.Present(text, true);
            }
        };
        flyout.SecondaryCommands.Add(button);

        return flyout;
    }

    private static void OnEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is TextBlock block && (bool)args.NewValue)
        {
            block.SelectionFlyout = Create(() => block.SelectedText);
        }
    }
}
