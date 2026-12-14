using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Widi.Models;
using Widi.Services;

using Windows.ApplicationModel;
using Windows.Storage;

namespace Widi.ViewModels;

/// <summary>
/// App settings: the two languages, mouse lookup and start with Windows. Saved in the local settings.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private const string StartupTaskId = "WidiStartup";
    private const string LastUpdateCheckKey = "LastUpdateCheck";

    private readonly bool isLoading = true;
    private UpdateInfo? pendingUpdate;
    private bool isApplyingStartup;

    private SettingsViewModel()
    {
        var migratedStartup = MigrateLegacySettings();
        First = LanguageCatalog.Get(Read("First", "en"));
        Second = LanguageCatalog.Get(Read("Second", "vi"));
        MouseLookupEnabled = Read("MouseLookup", "1") == "1";
        AutoUpdate = Read("AutoUpdate", "1") == "1";
        LookupHotkey = Hotkey.Parse(Read(nameof(LookupHotkey), ""), DefaultLookup);
        TranslateHotkey = Hotkey.Parse(Read(nameof(TranslateHotkey), ""), DefaultTranslate);
        ScreenshotHotkey = Hotkey.Parse(Read(nameof(ScreenshotHotkey), ""), DefaultScreenshot);
        isLoading = false;
        _ = migratedStartup ? ApplyStartup(true) : RefreshStartup();
    }

    /// <summary>
    /// Gets the default shortcut that looks up the selection.
    /// </summary>
    public static Hotkey DefaultLookup { get; } = new(Hotkey.Control | Hotkey.Alt, 'D');

    /// <summary>
    /// Gets the default shortcut that translates the selection.
    /// </summary>
    public static Hotkey DefaultTranslate { get; } = new(Hotkey.Control | Hotkey.Alt, 'T');

    /// <summary>
    /// Gets the default shortcut that looks up text from a screen region.
    /// </summary>
    public static Hotkey DefaultScreenshot { get; } = new(Hotkey.Control | Hotkey.Alt, 'S');

    /// <summary>
    /// Gets the single shared instance.
    /// </summary>
    public static SettingsViewModel Instance { get; } = new();

    /// <summary>
    /// Gets or sets the shortcut that looks up the selection.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LookupHotkeyText))]
    public partial Hotkey LookupHotkey { get; set; }

    /// <summary>
    /// Gets or sets the shortcut that translates the selection.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TranslateHotkeyText))]
    public partial Hotkey TranslateHotkey { get; set; }

    /// <summary>
    /// Gets or sets the shortcut that looks up text from a screen region.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScreenshotHotkeyText))]
    public partial Hotkey ScreenshotHotkey { get; set; }

    /// <summary>
    /// Gets or sets the warning shown when a shortcut could not be registered.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHotkeyMessage))]
    public partial string HotkeyMessage { get; set; } = "";

    /// <summary>
    /// Gets or sets a value indicating whether the app looks for a new release about once a day.
    /// </summary>
    [ObservableProperty]
    public partial bool AutoUpdate { get; set; } = true;

    /// <summary>
    /// Gets or sets the result of the last update check.
    /// </summary>
    [ObservableProperty]
    public partial string UpdateMessage { get; set; } = "";

    /// <summary>
    /// Gets or sets a value indicating whether a newer release is ready to install.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallUpdateCommand))]
    public partial bool IsUpdateAvailable { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a check or download is running.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdatesCommand), nameof(InstallUpdateCommand))]
    public partial bool IsUpdateBusy { get; set; }

    /// <summary>
    /// Gets the version of the running app, for example "Version 1.2.0".
    /// </summary>
    public static string VersionText => "Version " + Updater.CurrentVersion();

    /// <summary>
    /// Checks for a new release when the daily check is due. Used when the app starts.
    /// </summary>
    /// <returns>A task that completes when the check has finished.</returns>
    public async Task CheckForUpdatesIfDue()
    {
        if (!AutoUpdate)
        {
            return;
        }

        if (long.TryParse(Read(LastUpdateCheckKey, "0"), out var ticks)
            && DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc) < TimeSpan.FromHours(24))
        {
            return;
        }

        await CheckForUpdates();
    }

    /// <summary>
    /// Gets the display text of the look up shortcut.
    /// </summary>
    public string LookupHotkeyText => LookupHotkey.ToString();

    /// <summary>
    /// Gets the display text of the translate shortcut.
    /// </summary>
    public string TranslateHotkeyText => TranslateHotkey.ToString();

    /// <summary>
    /// Gets the display text of the screenshot shortcut.
    /// </summary>
    public string ScreenshotHotkeyText => ScreenshotHotkey.ToString();

    /// <summary>
    /// Gets a value indicating whether a shortcut warning exists.
    /// </summary>
    public bool HasHotkeyMessage => HotkeyMessage.Length > 0;

    /// <summary>
    /// Gets every language the user can choose.
    /// </summary>
    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Bound from XAML through an instance.")]
    public IReadOnlyList<Language> AllLanguages => LanguageCatalog.All;

    /// <summary>
    /// Gets or sets the first (usually native) language.
    /// </summary>
    [ObservableProperty]
    public partial Language First { get; set; }

    /// <summary>
    /// Gets or sets the second language.
    /// </summary>
    [ObservableProperty]
    public partial Language Second { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the app starts when the user signs in.
    /// </summary>
    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether Ctrl+Alt+click looks up the word under the pointer.
    /// </summary>
    [ObservableProperty]
    public partial bool MouseLookupEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the explanation shown when the startup setting is locked.
    /// </summary>
    [ObservableProperty]
    public partial string StartupMessage { get; set; } = "";

    /// <summary>
    /// Gets a value indicating whether a startup message exists.
    /// </summary>
    public bool HasStartupMessage => StartupMessage.Length > 0;

    partial void OnFirstChanged(Language value)
    {
        if (value is not null)
        {
            Write(nameof(First), value.Code);
        }
    }

    partial void OnSecondChanged(Language value)
    {
        if (value is not null)
        {
            Write(nameof(Second), value.Code);
        }
    }

    partial void OnLookupHotkeyChanged(Hotkey value)
    {
        if (value is not null)
        {
            Write(nameof(LookupHotkey), value.Serialize());
        }
    }

    partial void OnTranslateHotkeyChanged(Hotkey value)
    {
        if (value is not null)
        {
            Write(nameof(TranslateHotkey), value.Serialize());
        }
    }

    partial void OnScreenshotHotkeyChanged(Hotkey value)
    {
        if (value is not null)
        {
            Write(nameof(ScreenshotHotkey), value.Serialize());
        }
    }

    partial void OnMouseLookupEnabledChanged(bool value)
    {
        Write("MouseLookup", value ? "1" : "0");
    }

    partial void OnStartupMessageChanged(string value)
    {
        OnPropertyChanged(nameof(HasStartupMessage));
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (!isLoading && !isApplyingStartup)
        {
            _ = ApplyStartup(value);
        }
    }

    /// <summary>
    /// Imports the settings file of the older version once (%APPDATA%\WinDictionary\settings.json).
    /// Returns true when the old file asked to start with Windows.
    /// </summary>
    private static bool MigrateLegacySettings()
    {
        try
        {
            var values = ApplicationData.Current.LocalSettings.Values;

            if (values.ContainsKey("LegacyMigrated"))
            {
                return false;
            }

            values["LegacyMigrated"] = "1";
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinDictionary", "settings.json");

            if (!File.Exists(path))
            {
                return false;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;

            if (root.TryGetProperty(nameof(First), out var first) && first.GetString() is { } firstCode)
            {
                values["First"] = firstCode;
            }

            if (root.TryGetProperty(nameof(Second), out var second) && second.GetString() is { } secondCode)
            {
                values["Second"] = secondCode;
            }

            var hasStart = root.TryGetProperty(nameof(StartWithWindows), out var start);

            return hasStart && start.ValueKind == JsonValueKind.True;
        }
        catch
        {
            // Settings must never stop the app from starting, so a broken old file is ignored.
            return false;
        }
    }

    private static string Read(string key, string fallback)
    {
        try
        {
            return ApplicationData.Current.LocalSettings.Values[key] as string ?? fallback;
        }
        catch
        {
            // The app can run without package identity, where local settings do not exist.
            return fallback;
        }
    }

    private void Write(string key, string value)
    {
        if (isLoading)
        {
            return;
        }

        try
        {
            ApplicationData.Current.LocalSettings.Values[key] = value;
        }
        catch
        {
            // Not being able to save a setting must not break the UI.
        }
    }

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckForUpdates()
    {
        IsUpdateBusy = true;
        UpdateMessage = "Checking for updates…";

        try
        {
            var found = await Updater.Check();

            Write(LastUpdateCheckKey, DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
            pendingUpdate = found;
            IsUpdateAvailable = found is not null;
            UpdateMessage = found is null
                ? "Dictionary is up to date."
                : $"Version {found.Version} is available.";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            UpdateMessage = "Could not check for updates: " + exception.Message;
        }
        finally
        {
            IsUpdateBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallUpdate()
    {
        if (pendingUpdate is null)
        {
            return;
        }

        IsUpdateBusy = true;
        UpdateMessage = "Downloading…";

        try
        {
            await Updater.Install(pendingUpdate);
            UpdateMessage = "The installer is open. Finish it to update Dictionary.";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            UpdateMessage = "Could not install the update: " + exception.Message;
        }
        finally
        {
            IsUpdateBusy = false;
        }
    }

    private bool CanCheck()
    {
        return !IsUpdateBusy;
    }

    private bool CanInstall()
    {
        return IsUpdateAvailable && !IsUpdateBusy;
    }

    partial void OnAutoUpdateChanged(bool value)
    {
        Write("AutoUpdate", value ? "1" : "0");
    }

    private async Task RefreshStartup()
    {
        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            SetStartup(task.State);
        }
        catch
        {
            // Not packaged, so leave the option off.
        }
    }

    private async Task ApplyStartup(bool enable)
    {
        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);

            if (enable)
            {
                await task.RequestEnableAsync();
            }
            else
            {
                task.Disable();
            }

            SetStartup(task.State);
        }
        catch (Exception exception)
        {
            SetStartup(StartupTaskState.Disabled);
            StartupMessage = "Could not change the startup setting: " + exception.Message;
        }
    }

    private void SetStartup(StartupTaskState state)
    {
        isApplyingStartup = true;
        StartWithWindows = state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        isApplyingStartup = false;
        StartupMessage = state switch
        {
            StartupTaskState.DisabledByUser =>
                "Startup is turned off for Dictionary in Windows Settings > Apps > Startup. " +
                "Turn it on there to enable this option.",
            StartupTaskState.DisabledByPolicy => "Startup is disabled by the policy of your organization.",
            StartupTaskState.EnabledByPolicy => "Startup is required by the policy of your organization.",
            _ => "",
        };
    }
}
