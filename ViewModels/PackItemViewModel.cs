using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Widi.Services;

namespace Widi.ViewModels;

/// <summary>
/// One language pack in the list: its state and the commands to download or delete it.
/// </summary>
public sealed partial class PackItemViewModel : ObservableObject
{
    private const double BytesPerMegabyte = 1_000_000;

    private readonly PackInfo info;

    /// <summary>
    /// Initializes a new instance of the <see cref="PackItemViewModel"/> class.
    /// </summary>
    /// <param name="info">The pack that the item stands for.</param>
    public PackItemViewModel(PackInfo info)
    {
        this.info = info;
        IsInstalled = Packs.Find(info.Code) is not null;
        UpdateStatus();
    }

    /// <summary>
    /// Gets the name of the language.
    /// </summary>
    public string Name => info.Name;

    /// <summary>
    /// Gets the name that screen readers read for the download button.
    /// </summary>
    public string DownloadLabel => $"Download {info.Name}";

    /// <summary>
    /// Gets the name that screen readers read for the delete button.
    /// </summary>
    public string DeleteLabel => $"Delete {info.Name}";

    /// <summary>
    /// Gets the name that screen readers read for the cancel button.
    /// </summary>
    public string CancelLabel => $"Cancel the download of {info.Name}";

    /// <summary>
    /// Gets a value indicating whether the pack can be downloaded now.
    /// </summary>
    public bool CanDownload => !IsInstalled && !IsBusy && info.Sha256.Length > 0;

    /// <summary>
    /// Gets a value indicating whether the pack can be deleted now.
    /// </summary>
    public bool CanDelete => IsInstalled && !IsBusy;

    /// <summary>
    /// Gets or sets a value indicating whether the pack is installed.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload), nameof(CanDelete))]
    public partial bool IsInstalled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a download is running.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDownload), nameof(CanDelete))]
    public partial bool IsBusy { get; set; }

    /// <summary>
    /// Gets or sets the finished part of the download in percent.
    /// </summary>
    [ObservableProperty]
    public partial double Percent { get; set; }

    /// <summary>
    /// Gets or sets the line under the language name.
    /// </summary>
    [ObservableProperty]
    public partial string Status { get; set; } = "";

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task Download(CancellationToken cancellationToken)
    {
        IsBusy = true;
        Percent = 0;
        Status = "Downloading…";

        try
        {
            var progress = new Progress<double>(value => Percent = value * 100);

            await PackDownloader.Install(info, progress, cancellationToken);
            IsInstalled = true;
        }
        catch (OperationCanceledException)
        {
            // The user pressed Cancel, which needs no message.
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException)
        {
            UpdateStatus(exception.Message);

            return;
        }
        finally
        {
            IsBusy = false;
        }

        UpdateStatus();
    }

    [RelayCommand]
    private void Delete()
    {
        try
        {
            Packs.Delete(info.Code);
            IsInstalled = false;
            UpdateStatus();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            UpdateStatus(exception.Message);
        }
    }

    private void UpdateStatus(string? error = null)
    {
        var size = info.Size > 0 ? $"{Math.Max(1, Math.Round(info.Size / BytesPerMegabyte))} MB" : "";
        var state = IsInstalled ? "Installed" : "Not installed";

        Status = error ?? (size.Length > 0 ? $"{state} · {size}" : state);
    }
}
