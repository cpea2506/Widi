using System.Diagnostics.CodeAnalysis;

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

using Widi.Services;
using Widi.ViewModels;
using Widi.Views;

using Windows.Graphics;

namespace Widi;

/// <summary>
/// The application. It owns the tray icon, the popup and the main window.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "The tray service lives as long as the process and QuitApp disposes it.")]
public partial class App : Application
{
    private TrayService? tray;
    private PopupWindow? popup;
    private TrayMenuWindow? trayMenu;
    private bool isTriggerRunning;

    /// <summary>
    /// Initializes a new instance of the <see cref="App"/> class.
    /// </summary>
    public App()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Gets the current application.
    /// </summary>
    public static new App Current => (App)Application.Current;

    /// <summary>
    /// Gets the main window.
    /// </summary>
    public static MainWindow Main { get; private set; } = null!;

    /// <summary>
    /// Gets the dictionary state that the main window shows.
    /// </summary>
    public static DictionaryViewModel Dictionary { get; } = new();

    /// <summary>
    /// Gets the sentence translation state that the Translate page shows.
    /// </summary>
    public static TranslateViewModel Translate { get; } = new();

    /// <summary>
    /// Gets a value indicating whether the app is exiting, so that closing the window must not hide it.
    /// </summary>
    public static bool IsQuitting { get; private set; }

    /// <summary>
    /// Captures the selection of the foreground app and shows the result.
    /// </summary>
    /// <param name="full">True for the full entry, false for the translation only.</param>
    /// <param name="atCursor">True to select the word under the pointer first.</param>
    public static void Trigger(bool full, bool atCursor = false)
    {
        Current.TriggerLookup(full, atCursor);
    }

    /// <summary>
    /// Exits the app, which closes all windows and removes the tray icon.
    /// </summary>
    public static void Quit()
    {
        Current.QuitApp();
    }

    /// <inheritdoc/>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The handlers live as long as the process, so they are never removed.
        UnhandledException += LogUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += LogDomainException;
        TaskScheduler.UnobservedTaskException += LogUnobservedTaskException;

        Main = new MainWindow();
        var dispatcher = DispatcherQueue.GetForCurrentThread();

        tray = new TrayService();
        tray.LookupRequested += () => Trigger(true);
        tray.TranslateRequested += () => Trigger(false);
        tray.OpenRequested += () => _ = Main.Present("", true);
        tray.MenuRequested += (x, y) => (trayMenu ??= new TrayMenuWindow()).ShowAt(x, y);
        tray.MouseLookupRequested += () => Trigger(true, atCursor: true);

        tray.ScreenshotRequested += TriggerScreenshot;

        var settings = SettingsViewModel.Instance;
        tray.MouseLookupEnabled = settings.MouseLookupEnabled;
        ApplyHotkeys();
        SelectionLocator.StartAccessibilityWarmUp();
        settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsViewModel.MouseLookupEnabled))
            {
                tray.MouseLookupEnabled = settings.MouseLookupEnabled;
            }
            else if (e.PropertyName is nameof(SettingsViewModel.LookupHotkey)
                or nameof(SettingsViewModel.TranslateHotkey) or nameof(SettingsViewModel.ScreenshotHotkey))
            {
                ApplyHotkeys();
            }
        };

        AppInstance.GetCurrent().Activated += (_, e) =>
        {
            // A startup task relaunch must not pop the window up.
            if (e.Kind == ExtendedActivationKind.StartupTask)
            {
                return;
            }

            dispatcher.TryEnqueue(Main.Bring);
        };

        var kind = AppInstance.GetCurrent().GetActivatedEventArgs().Kind;
        var startHidden = kind == ExtendedActivationKind.StartupTask
            || args.Arguments.Contains("--tray", StringComparison.OrdinalIgnoreCase)
            || Environment.GetCommandLineArgs().Contains("--tray", StringComparer.OrdinalIgnoreCase);

        if (!startHidden)
        {
            Main.Activate();
        }

        _ = CheckForUpdatesInBackground();
    }

    private static void LogUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Logger.Write($"Unhandled exception: {e.Exception}");
    }

    private static void LogDomainException(object sender, System.UnhandledExceptionEventArgs e)
    {
        Logger.Write($"Unhandled domain exception (terminating={e.IsTerminating}): {e.ExceptionObject}");
    }

    private static void LogUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Logger.Write($"Unobserved task exception: {e.Exception}");
    }

    private async Task CheckForUpdatesInBackground()
    {
        try
        {
            var settings = SettingsViewModel.Instance;

            await settings.CheckForUpdatesIfDue();

            if (settings.IsUpdateAvailable)
            {
                tray?.Notify("Widi update", $"{settings.UpdateMessage} Open Settings to install it.");
            }
        }
        catch (Exception exception)
        {
            Logger.Write($"Update check failed: {exception}");
        }
    }

    // This is async void because it is started by events. Every failure is logged here so that a failed lookup
    // never crashes the tray app.
    private async void TriggerLookup(bool full, bool atCursor)
    {
        try
        {
            if (isTriggerRunning)
            {
                return;
            }

            Logger.Write($"Trigger full={full} atCursor={atCursor}");

            // Only the capture is single-flight. A trigger during the lookup must still replace it.
            isTriggerRunning = true;

            (string Text, RectInt32 Anchor)? target;

            try
            {
                target = await CaptureLookupTarget(atCursor);
            }
            finally
            {
                isTriggerRunning = false;
            }

            if (target is not { } found)
            {
                await Main.Present("", full);
                return;
            }

            popup ??= new PopupWindow();
            await popup.ShowFor(found.Text, full, found.Anchor);
        }
        catch (Exception exception)
        {
            Logger.Write($"Lookup trigger failed: {exception}");
        }
    }

    private async Task<(string Text, RectInt32 Anchor)?> CaptureLookupTarget(bool atCursor)
    {
        // A new lookup replaces the open popup. Hide it first so it does not hold the focus that Ctrl+C needs.
        if (popup?.IsShown == true)
        {
            popup.Dismiss();
            await Task.Delay(80);
        }

        NativeMethods.GetCursorPos(out var point);
        Logger.Write($"Foreground at trigger: {NativeMethods.GetForegroundTitle()}");

        var captured = await SelectionCapture.Capture(atCursor);
        var text = captured.Text;

        Logger.Write($"Captured {(text is null ? "nothing" : $"{text.Length} chars")}");

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        // A whole page can be selected, and the services accept only a short text.
        text = text.Trim();
        text = text.Length > TranslateViewModel.MaxLength ? text[..TranslateViewModel.MaxLength] : text;

        return (text, captured.Bounds ?? new RectInt32(point.X, point.Y, 0, 0));
    }
    private void ApplyHotkeys()
    {
        var settings = SettingsViewModel.Instance;

        settings.HotkeyMessage = tray?.ApplyHotkeys(
            settings.LookupHotkey, settings.TranslateHotkey, settings.ScreenshotHotkey) ?? "";
    }

    // Async void for the same reason as TriggerLookup: it starts from a global hotkey and must never crash the app.
    private async void TriggerScreenshot()
    {
        try
        {
            if (isTriggerRunning)
            {
                return;
            }

            // Only the capture is single-flight. A trigger during the lookup must still replace it.
            isTriggerRunning = true;

            (string Text, RectInt32 Anchor)? target;

            try
            {
                target = await CaptureScreenshotTarget();
            }
            finally
            {
                isTriggerRunning = false;
            }

            if (target is not { } found)
            {
                return;
            }

            popup ??= new PopupWindow();
            await popup.ShowFor(found.Text, true, found.Anchor);
        }
        catch (Exception exception)
        {
            Logger.Write($"Screenshot lookup failed: {exception}");
        }
    }

    private async Task<(string Text, RectInt32 Anchor)?> CaptureScreenshotTarget()
    {
        if (popup?.IsShown == true)
        {
            popup.Dismiss();
        }

        var shot = ScreenCapture.Capture();

        if (shot is null)
        {
            tray?.Notify("Widi", "The screen could not be captured.");
            return null;
        }

        var region = await new ScreenshotWindow(shot).Pick();

        if (region is not { } picked)
        {
            return null;
        }

        var settings = SettingsViewModel.Instance;
        var text = await ScreenTextReader.Read(shot, picked, (string[])[settings.First.Code, settings.Second.Code]);

        Logger.Write($"Screenshot OCR read {text.Length} chars");

        if (string.IsNullOrWhiteSpace(text))
        {
            tray?.Notify("Widi", "No text was found in the selected area.");
            return null;
        }

        return (text, new RectInt32(shot.Bounds.X + picked.X, shot.Bounds.Y + picked.Y, picked.Width, picked.Height));
    }
    private void QuitApp()
    {
        IsQuitting = true;
        tray?.Dispose();
        popup?.Close();
        trayMenu?.Close();
        Main.Close();
        Exit();
    }
}
