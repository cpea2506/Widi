using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Widi.Models;
using Widi.Services;

using Windows.ApplicationModel;

namespace Widi.ViewModels;

/// <summary>
/// App settings: the two languages, mouse lookup and start with Windows. Saved in the local settings.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private const string StartupTaskId = "WidiStartup";
    private const string LastUpdateCheckKey = "LastUpdateCheck";
    private const string MouseLookupKey = "MouseLookup";
    private const string AutoUpdateKey = "AutoUpdate";

    private readonly bool isLoading = true;
    private UpdateInfo? pendingUpdate;
    private bool isApplyingStartup;

    private SettingsViewModel()
    {
        First = LanguageCatalog.Get(Read("First", "en")) ?? LanguageCatalog.Get("en")!;
        Second = LanguageCatalog.Get(Read("Second", "vi")) ?? LanguageCatalog.Get("vi")!;
        MouseLookupEnabled = ReadFlag(MouseLookupKey, false);
        AutoUpdate = ReadFlag(AutoUpdateKey, true);
        LookupHotkey = Hotkey.Parse(Read(nameof(LookupHotkey), ""), DefaultLookup);
        TranslateHotkey = Hotkey.Parse(Read(nameof(TranslateHotkey), ""), DefaultTranslate);
        ScreenshotHotkey = Hotkey.Parse(Read(nameof(ScreenshotHotkey), ""), DefaultScreenshot);
        isLoading = false;
        _ = RefreshStartup();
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
    /// Gets the list of offline language packs.
    /// </summary>
    public PackManagerViewModel PackManager { get; } = new();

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
    /// Gets a value indicating whether the app checks GitHub for updates. A packaged build is updated by its store.
    /// </summary>
    public static bool IsUpdateSupported => !SettingsStore.IsPackaged;

    /// <summary>
    /// Gets a value indicating whether the app is installed from the Microsoft Store, which also updates it.
    /// </summary>
    public static bool IsStoreBuild => SettingsStore.IsPackaged;

    /// <summary>
    /// Gets a value indicating whether the Start with Windows option works. It needs the startup task of the package.
    /// </summary>
    public static bool IsStartupSupported => SettingsStore.IsPackaged;

    /// <summary>
    /// Gets the version of the running app, for example "Version 1.2.0".
    /// </summary>
    public static string VersionText => $"Version {Updater.CurrentVersion()}";

    /// <summary>
    /// Checks for a new release when the daily check is due. Used when the app starts.
    /// </summary>
    /// <returns>A task that completes when the check has finished.</returns>
    public async Task CheckForUpdatesIfDue()
    {
        if (!AutoUpdate || !IsUpdateSupported)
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
    /// Gets or sets the first language.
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
    public partial bool MouseLookupEnabled { get; set; }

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
        WriteFlag(MouseLookupKey, value);
    }

    partial void OnAutoUpdateChanged(bool value)
    {
        WriteFlag(AutoUpdateKey, value);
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

    private static string Read(string key, string fallback)
    {
        return SettingsStore.Read(key, fallback);
    }

    private static bool ReadFlag(string key, bool fallback)
    {
        return Read(key, fallback ? "1" : "0") == "1";
    }

    private void WriteFlag(string key, bool value)
    {
        Write(key, value ? "1" : "0");
    }

    private void Write(string key, string value)
    {
        if (!isLoading)
        {
            SettingsStore.Write(key, value);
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

            Write(LastUpdateCheckKey, DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture));
            pendingUpdate = found;
            IsUpdateAvailable = found is not null;
            UpdateMessage = found is null
                ? "Widi is up to date."
                : $"Version {found.Version} is available.";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            UpdateMessage = $"Could not check for updates: {exception.Message}";
        }
        finally
        {
            IsUpdateBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private void InstallUpdate()
    {
        if (pendingUpdate is null)
        {
            return;
        }

        try
        {
            Updater.OpenReleasePage(pendingUpdate);
            UpdateMessage = "The release page is open. Download the zip and replace this folder to update Widi.";
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            UpdateMessage = $"Could not open the release page: {exception.Message}";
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
            StartupMessage = $"Could not change the startup setting: {exception.Message}";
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
                "Startup is turned off for Widi in Windows Settings > Apps > Startup. " +
                "Turn it on there to enable this option.",
            StartupTaskState.DisabledByPolicy => "Startup is disabled by the policy of your organization.",
            StartupTaskState.EnabledByPolicy => "Startup is required by the policy of your organization.",
            _ => "",
        };
    }
}
