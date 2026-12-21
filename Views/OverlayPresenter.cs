using Microsoft.UI.Windowing;

namespace Widi.Views;

/// <summary>
/// Gives a window the look of a transient overlay: always on top, fixed size, no title bar, hidden from the switchers.
/// </summary>
internal static class OverlayPresenter
{
    /// <summary>
    /// Applies the overlay presenter to a window.
    /// </summary>
    /// <param name="window">The window to change.</param>
    /// <param name="hasBorder">True to keep the thin window border.</param>
    public static void Apply(AppWindow window, bool hasBorder)
    {
        var presenter = OverlappedPresenter.Create();
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(hasBorder, false);
        window.SetPresenter(presenter);
        window.IsShownInSwitchers = false;
    }
}
