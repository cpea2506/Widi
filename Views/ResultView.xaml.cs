using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

using Widi.ViewModels;

namespace Widi.Views;

/// <summary>
/// Shows a <see cref="ResultViewModel"/> as a Fluent dictionary entry. The main page and the popup share it.
/// </summary>
public sealed partial class ResultView : UserControl
{
    /// <summary>
    /// Identifies the ViewModel dependency property.
    /// </summary>
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(ResultViewModel), typeof(ResultView),
        new PropertyMetadata(null, (view, _) => ((ResultView)view).Bindings.Update()));

    /// <summary>
    /// Initializes a new instance of the <see cref="ResultView"/> class.
    /// </summary>
    public ResultView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Gets or sets the view model that the view displays.
    /// </summary>
    public ResultViewModel? ViewModel
    {
        get => (ResultViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }
}
