using System.Runtime.InteropServices.WindowsRuntime;

using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;

using Widi.Services;

using Windows.Foundation;
using Windows.Graphics;

namespace Widi.Views;

/// <summary>
/// A full screen overlay that shows a frozen screenshot. The user drags a rectangle over the text to read.
/// </summary>
public sealed partial class ScreenshotWindow : Window
{
    private const double MinSelectionDip = 6;

    private Screenshot? shot;
    private readonly TaskCompletionSource<RectInt32?> completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private bool isDragging;
    private Point start;
    private Rect selection;
    private double scale = 1;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScreenshotWindow"/> class.
    /// </summary>
    /// <param name="shot">The frozen screen that is shown behind the selection.</param>
    public ScreenshotWindow(Screenshot shot)
    {
        this.shot = shot;
        InitializeComponent();

        var presenter = OverlappedPresenter.Create();
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(false, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        Closed += (_, _) => completion.TrySetResult(null);
    }

    /// <summary>
    /// Shows the overlay and waits for the user to pick a region.
    /// </summary>
    /// <returns>The region in physical pixels relative to the screenshot, or null when the user cancelled.</returns>
    public async Task<RectInt32?> Pick()
    {
        var frozen = shot ?? throw new InvalidOperationException("The overlay can be picked from only once.");
        var bounds = frozen.Bounds;

        AppWindow.MoveAndResize(bounds);

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;

        var bitmap = new WriteableBitmap(bounds.Width, bounds.Height);

        using (var stream = bitmap.PixelBuffer.AsStream())
        {
            await stream.WriteAsync(frozen.Pixels);
        }

        // The bitmap holds its own copy, and the window object outlives Close, so release the pixels now.
        shot = null;

        var timer = DispatcherQueue.CreateTimer();

        try
        {
            Picture.Source = bitmap;
            Picture.Width = bounds.Width / scale;
            Picture.Height = bounds.Height / scale;

            UpdateShade(new Rect(0, 0, 0, 0));
            AppWindow.Show();
            Activate();
            NativeMethods.ForceForeground(hwnd);

            // The overlay often has no keyboard focus, so Esc is polled like in the lookup popup.
            var escapeWasDown = true;

            timer.Interval = TimeSpan.FromMilliseconds(30);
            timer.Tick += (_, _) =>
            {
                var escapeIsDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_ESCAPE) & 0x8000) != 0;

                if (escapeIsDown && !escapeWasDown)
                {
                    completion.TrySetResult(null);
                }

                escapeWasDown = escapeIsDown;
            };
            timer.Start();

            return await completion.Task;
        }
        finally
        {
            timer.Stop();
            Picture.Source = null;
            Close();
        }
    }

    private void UpdateShade(Rect area)
    {
        var width = Picture.Width;
        var height = Picture.Height;

        if (area.Width <= 0 || area.Height <= 0)
        {
            Place(ShadeTop, 0, 0, width, height);
            Place(ShadeBottom, 0, 0, 0, 0);
            Place(ShadeLeft, 0, 0, 0, 0);
            Place(ShadeRight, 0, 0, 0, 0);
            Frame.Visibility = Visibility.Collapsed;

            return;
        }

        Place(ShadeTop, 0, 0, width, area.Top);
        Place(ShadeBottom, 0, area.Bottom, width, height - area.Bottom);
        Place(ShadeLeft, 0, area.Top, area.Left, area.Height);
        Place(ShadeRight, area.Right, area.Top, width - area.Right, area.Height);
        Place(Frame, area.Left, area.Top, area.Width, area.Height);
        Frame.Visibility = Visibility.Visible;
    }

    private static void Place(FrameworkElement element, double x, double y, double width, double height)
    {
        Microsoft.UI.Xaml.Controls.Canvas.SetLeft(element, x);
        Microsoft.UI.Xaml.Controls.Canvas.SetTop(element, y);
        element.Width = Math.Max(0, width);
        element.Height = Math.Max(0, height);
    }

    private void Root_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        isDragging = true;
        start = e.GetCurrentPoint(Root).Position;
        selection = new Rect(start, new Size(0, 0));
        Root.CapturePointer(e.Pointer);
        UpdateShade(selection);
    }

    private void Root_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!isDragging)
        {
            return;
        }

        var point = e.GetCurrentPoint(Root).Position;

        selection = new Rect(
            new Point(Math.Min(start.X, point.X), Math.Min(start.Y, point.Y)),
            new Point(Math.Max(start.X, point.X), Math.Max(start.Y, point.Y)));
        UpdateShade(selection);
    }

    private void Root_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!isDragging)
        {
            return;
        }

        isDragging = false;
        Root.ReleasePointerCapture(e.Pointer);

        if (selection.Width < MinSelectionDip || selection.Height < MinSelectionDip)
        {
            // A click without a drag is not a selection. Keep the overlay open for another try.
            UpdateShade(new Rect(0, 0, 0, 0));

            return;
        }

        completion.TrySetResult(new RectInt32(
            (int)Math.Round(selection.X * scale),
            (int)Math.Round(selection.Y * scale),
            (int)Math.Round(selection.Width * scale),
            (int)Math.Round(selection.Height * scale)));
    }

    private void Escape_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        completion.TrySetResult(null);
    }
}
