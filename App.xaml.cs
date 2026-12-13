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
public partial class App : Application
{
    private TrayService? tray;
    private PopupWindow? popup;
    private TrayMenuWindow? trayMenu;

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
        Main = new MainWindow();
        var dispatcher = DispatcherQueue.GetForCurrentThread();

        tray = new TrayService();
        tray.LookupRequested += () => Trigger(true);
        tray.TranslateRequested += () => Trigger(false);
        tray.OpenRequested += () => _ = Main.Present("", true);
        tray.MenuRequested += (x, y) => (trayMenu ??= new TrayMenuWindow()).ShowAt(x, y);
        tray.MouseLookupRequested += () => Trigger(true, atCursor: true);

        var settings = SettingsViewModel.Instance;
        tray.MouseLookupEnabled = settings.MouseLookupEnabled;
        settings.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SettingsViewModel.MouseLookupEnabled))
            {
                tray.MouseLookupEnabled = settings.MouseLookupEnabled;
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
    }

    // This is async void because it is started by events. Every failure is logged here so that a failed lookup
    // never crashes the tray app.
    private async void TriggerLookup(bool full, bool atCursor)
    {
        try
        {
            Logger.Write($"Trigger full={full} atCursor={atCursor}");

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

            Logger.Write($"Captured {(text is null ? "nothing" : text.Length + " chars")}");

            if (string.IsNullOrWhiteSpace(text))
            {
                await Main.Present("", full);
                return;
            }

            popup ??= new PopupWindow();
            var anchor = captured.Bounds ?? new RectInt32(point.X, point.Y, 0, 0);
            await popup.ShowFor(text.Trim(), full, anchor);
        }
        catch (Exception exception)
        {
            Logger.Write($"Lookup trigger failed: {exception}");
        }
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
