using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

using Widi.Services;
using Widi.ViewModels;

using Windows.Graphics;

namespace Widi.Views;

/// <summary>
/// Small borderless window shown near the pointer for lookups. It closes on Esc or on a click outside.
/// </summary>
public sealed partial class PopupWindow : Window
{
    private const int WidthDip = 420;
    private const int HeightDip = 300;
    private const double MaxTextScale = 2.25;
    private const int GapDip = 6;

    private DispatcherQueueTimer? watchTimer;
    private CancellationTokenSource? lookupSource;
    private nint windowHandle;
    private string text = "";
    private bool isShowing;
    private bool wasPointerDown;
    private bool wasEscapeDown;

    /// <summary>
    /// Initializes a new instance of the <see cref="PopupWindow"/> class.
    /// </summary>
    public PopupWindow()
    {
        InitializeComponent();

        var presenter = OverlappedPresenter.Create();
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;

        Closed += (_, _) => watchTimer?.Stop();
        Activated += (_, e) =>
        {
            if (e.WindowActivationState == WindowActivationState.Deactivated && !isShowing)
            {
                Logger.Write($"Popup deactivated. Foreground now: {NativeMethods.GetForegroundTitle()}");
                Dismiss();
            }
        };
    }

    /// <summary>
    /// Gets the result that the popup displays.
    /// </summary>
    public ResultViewModel Result { get; } = new() { Hint = "" };

    /// <summary>
    /// Gets a value indicating whether the popup is visible.
    /// </summary>
    public bool IsShown => AppWindow.IsVisible;

    /// <summary>
    /// Shows the popup at the bottom right of the selection and runs the lookup.
    /// </summary>
    /// <param name="selection">The text to look up.</param>
    /// <param name="full">True for the full entry, false for the translation only.</param>
    /// <param name="anchor">The selection rectangle, or an empty rectangle at the pointer, in physical pixels.</param>
    /// <returns>A task that completes when the lookup has finished.</returns>
    public async Task ShowFor(string selection, bool full, RectInt32 anchor)
    {
        text = selection;

        // Move first so the DPI that is read belongs to the target monitor.
        AppWindow.Move(new PointInt32(anchor.X + anchor.Width, anchor.Y + anchor.Height));
        windowHandle = WinRT.Interop.WindowNative.GetWindowHandle(this);
        AppWindow.MoveAndResize(CalculateBounds(anchor));

        // Activate can report "deactivated" while the foreground lock still belongs to another app.
        // The popup must not dismiss itself then.
        isShowing = true;
        AppWindow.Show();
        Activate();

        if (NativeMethods.GetForegroundWindow() != windowHandle)
        {
            NativeMethods.ForceForeground(windowHandle);
        }

        _ = Task.Delay(300).ContinueWith(
            _ => DispatcherQueue.TryEnqueue(() => isShowing = false),
            TaskScheduler.Default);
        Logger.Write($"Popup shown. Foreground now: {NativeMethods.GetForegroundTitle()}");
        StartDismissWatch();

        // A new lookup replaces the one that is still running, so stop its requests instead of letting them finish.
        var previous = lookupSource;
        var source = new CancellationTokenSource();

        lookupSource = source;
        previous?.Cancel();
        previous?.Dispose();

        Result.Clear();
        await Result.Run(selection, full, source.Token);
    }

    /// <summary>
    /// Hides the popup and stops watching for outside clicks.
    /// </summary>
    public void Dismiss()
    {
        watchTimer?.Stop();
        AppWindow.Hide();
    }

    private static bool IsAnyButtonDown()
    {
        return (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0
            || (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RBUTTON) & 0x8000) != 0
            || (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MBUTTON) & 0x8000) != 0;
    }

    /// <summary>
    /// Checks whether the pointer is over the popup or one of its owned windows such as context menus.
    /// </summary>
    private static bool IsPointerInside(nint popupHandle)
    {
        NativeMethods.GetCursorPos(out var point);
        var under = NativeMethods.WindowFromPoint(point);

        if (under == 0)
        {
            return false;
        }

        return under == popupHandle || NativeMethods.GetAncestor(under, NativeMethods.GA_ROOTOWNER) == popupHandle;
    }

    private RectInt32 CalculateBounds(RectInt32 anchor)
    {
        var textScale = 1.0;

        try
        {
            textScale = Math.Clamp(new Windows.UI.ViewManagement.UISettings().TextScaleFactor, 1, MaxTextScale);
        }
        catch
        {
        }

        var scale = NativeMethods.GetDpiForWindow(windowHandle) / 96.0;
        var corner = new PointInt32(anchor.X + anchor.Width, anchor.Y + anchor.Height);
        var area = DisplayArea.GetFromPoint(corner, DisplayAreaFallback.Nearest).WorkArea;
        var width = Math.Min((int)(WidthDip * scale * textScale), area.Width * 9 / 10);
        var height = Math.Min((int)(HeightDip * scale * textScale), area.Height * 9 / 10);
        var gap = (int)(GapDip * scale);
        var right = anchor.X + anchor.Width;
        var bottom = anchor.Y + anchor.Height;
        var x = right + gap;
        var y = bottom + gap;

        if (x + width > area.X + area.Width)
        {
            x = right - width;
        }

        if (y + height > area.Y + area.Height)
        {
            y = anchor.Y - height - gap;
        }

        x = Math.Max(area.X, Math.Min(x, area.X + area.Width - width));
        y = Math.Max(area.Y, Math.Min(y, area.Y + area.Height - height));

        return new RectInt32(x, y, width, height);
    }

    /// <summary>
    /// The popup often fails to take the foreground from the app the user was reading, so it never gets a Deactivated
    /// event. While it is visible, poll the global button and Esc state and dismiss on a click outside or on Esc,
    /// the standard Windows flyout behavior.
    /// </summary>
    private void StartDismissWatch()
    {
        // A button still held from the triggering click must not count as an outside click.
        wasPointerDown = IsAnyButtonDown();
        wasEscapeDown = true;

        if (watchTimer is null)
        {
            watchTimer = DispatcherQueue.CreateTimer();
            watchTimer.Interval = TimeSpan.FromMilliseconds(30);
            watchTimer.Tick += (_, _) => CheckForDismissal();
        }

        watchTimer.Start();
    }

    private void CheckForDismissal()
    {
        if (!AppWindow.IsVisible)
        {
            watchTimer?.Stop();
            return;
        }

        var isEscapeDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_ESCAPE) & 0x8000) != 0;
        var isPointerDown = IsAnyButtonDown();

        if (isEscapeDown && !wasEscapeDown)
        {
            Logger.Write("Popup dismissed by Esc");
            Dismiss();

            return;
        }

        if (isPointerDown && !wasPointerDown && !IsPointerInside(windowHandle))
        {
            Logger.Write("Popup dismissed by outside click");
            Dismiss();

            return;
        }

        wasEscapeDown = isEscapeDown;
        wasPointerDown = isPointerDown;
    }

    private void Escape_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        Dismiss();
        args.Handled = true;
    }

    private async void OpenInDictionary_Click(object sender, RoutedEventArgs e)
    {
        Dismiss();
        await App.Main.Present(text, true);
    }
}
