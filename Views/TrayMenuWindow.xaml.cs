using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

using Widi.Services;
using Widi.ViewModels;

using Windows.Graphics;

namespace Widi.Views;

/// <summary>
/// A tiny borderless window that hosts the <see cref="MenuFlyout"/> of the tray icon. This way the menu follows
/// the app theme, dark mode and Windows 11 styling instead of the native Win32 popup menu.
/// </summary>
public sealed partial class TrayMenuWindow : Window
{
    private double anchorHeightDip;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrayMenuWindow"/> class.
    /// </summary>
    public TrayMenuWindow()
    {
        InitializeComponent();

        var presenter = OverlappedPresenter.Create();
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(false, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        const uint alphaFlag = 2;
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        var newStyle = (nint)(style | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOOLWINDOW);

        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, newStyle);
        NativeMethods.SetLayeredWindowAttributes(hwnd, 0, 1, alphaFlag);
    }

    /// <summary>
    /// Opens the menu above the given screen position.
    /// </summary>
    /// <param name="x">The horizontal position in physical pixels.</param>
    /// <param name="y">The vertical position in physical pixels.</param>
    public void ShowAt(int x, int y)
    {
        // Windows enforces a minimum window size, so anchor the window ending at the pointer and open the
        // menu upward from its bottom edge. The notification area is at the bottom of the screen.
        AppWindow.MoveAndResize(new RectInt32(x, y, 1, 1));
        var height = AppWindow.Size.Height;
        AppWindow.Move(new PointInt32(x, y - height));

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        anchorHeightDip = height / (NativeMethods.GetDpiForWindow(hwnd) / 96.0);
        AppWindow.Show();
        Activate();

        // The flyout needs a loaded visual tree, so on first use wait for it.
        if (Anchor.IsLoaded)
        {
            OpenFlyout();
        }
        else
        {
            Anchor.Loaded += OnAnchorLoaded;
        }
    }

    private void OnAnchorLoaded(object sender, RoutedEventArgs e)
    {
        Anchor.Loaded -= OnAnchorLoaded;
        OpenFlyout();
    }

    private void OpenFlyout()
    {
        var flyout = (MenuFlyout)Anchor.Resources["TrayMenu"];
        var settings = SettingsViewModel.Instance;

        // The shortcuts can be changed in Settings, so the hints are read each time the menu opens.
        foreach (var item in flyout.Items.OfType<MenuFlyoutItem>())
        {
            item.KeyboardAcceleratorTextOverride = (item.Tag as string) switch
            {
                "lookup" => settings.LookupHotkeyText,
                "translate" => settings.TranslateHotkeyText,
                _ => "",
            };
        }

        flyout.ShowAt(Anchor, new FlyoutShowOptions
        {
            Position = new Windows.Foundation.Point(0, anchorHeightDip),
            Placement = FlyoutPlacementMode.TopEdgeAlignedLeft,
        });
    }

    private void TrayMenu_Closed(object? sender, object e)
    {
        AppWindow.Hide();
    }

    private void LookUp_Click(object sender, RoutedEventArgs e)
    {
        App.Trigger(true);
    }

    private void Translate_Click(object sender, RoutedEventArgs e)
    {
        App.Trigger(false);
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        _ = App.Main.Present("", true);
    }

    private void Quit_Click(object sender, RoutedEventArgs e)
    {
        App.Quit();
    }
}
