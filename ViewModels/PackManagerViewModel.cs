using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Widi.Models;
using Widi.Services;

namespace Widi.ViewModels;

/// <summary>
/// The list of language packs on the settings page.
/// </summary>
public sealed partial class PackManagerViewModel : ObservableObject
{
    private bool isLoaded;

    /// <summary>
    /// Gets the packs that can be downloaded or deleted.
    /// </summary>
    public ObservableCollection<PackItemViewModel> Items { get; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the list is being loaded.
    /// </summary>
    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    /// <summary>
    /// Gets or sets the line that tells why the list is incomplete.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; set; } = "";

    /// <summary>
    /// Gets a value indicating whether the message is shown.
    /// </summary>
    public bool HasMessage => Message.Length > 0;

    /// <summary>
    /// Loads the list the first time it is needed.
    /// </summary>
    /// <returns>A task that completes when the list is shown.</returns>
    public Task EnsureLoaded()
    {
        return isLoaded ? Task.CompletedTask : Refresh();
    }

    [RelayCommand]
    private async Task Refresh()
    {
        IsLoading = true;
        Message = "";

        try
        {
            Fill(await PackDownloader.GetCatalog());
            isLoaded = true;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException or KeyNotFoundException)
        {
            // Offline, only the packs that are already installed can be managed.
            Fill([.. Packs.GetInstalledCodes().Select(code =>
                new PackInfo(code, LanguageCatalog.Get(code)?.Name ?? code, 0, 0, ""))]);
            Message = "The list of packs could not be loaded. Showing installed packs only.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Fill(List<PackInfo> infos)
    {
        Items.Clear();

        foreach (var info in infos)
        {
            Items.Add(new PackItemViewModel(info));
        }
    }
}
