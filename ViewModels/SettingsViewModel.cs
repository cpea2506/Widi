using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;

using Widi.Models;

using Windows.ApplicationModel;
using Windows.Storage;

namespace Widi.ViewModels;

/// <summary>
/// App settings: the two languages, mouse lookup and start with Windows. Saved in the local settings.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private const string StartupTaskId = "WidiStartup";

    private readonly bool isLoading = true;
    private bool isApplyingStartup;

    private SettingsViewModel()
    {
        var migratedStartup = MigrateLegacySettings();
        First = LanguageCatalog.Get(Read("First", "en"));
        Second = LanguageCatalog.Get(Read("Second", "vi"));
        MouseLookupEnabled = Read("MouseLookup", "1") == "1";
        isLoading = false;
        _ = migratedStartup ? ApplyStartup(true) : RefreshStartup();
    }

    /// <summary>
    /// Gets the single shared instance.
    /// </summary>
    public static SettingsViewModel Instance { get; } = new();

    /// <summary>
    /// Gets every language the user can choose.
    /// </summary>
    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Bound from XAML through an instance.")]
    public IReadOnlyList<Language> AllLanguages => LanguageCatalog.All;

    /// <summary>
    /// Gets or sets the first (usually NativeMethods) language.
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
