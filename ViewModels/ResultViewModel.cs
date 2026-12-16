using CommunityToolkit.Mvvm.ComponentModel;

using Widi.Models;
using Widi.Services;

namespace Widi.ViewModels;

/// <summary>
/// State behind a result view: idle hint, busy, error, or a result in compact or full form.
/// </summary>
public partial class ResultViewModel : ObservableObject
{
    private const int BusyDelayMilliseconds = 150;

    private static readonly List<PartOfSpeechEntry> NoEntries = [];
    private static readonly List<DefinitionEntry> NoDefinitions = [];
    private static readonly List<ExampleLine> NoExamples = [];
    private static readonly List<ThesaurusGroup> NoThesaurus = [];

    private int version;
    private int runningVersion;

    /// <summary>
    /// Gets the text shown while no lookup has run.
    /// </summary>
    public string Hint { get; init; } =
        "Type a word and press Enter.\n" +
        "Or select text in any app and press Ctrl+Alt+D to look it up, or Ctrl+Alt+T to translate it.";

    /// <summary>
    /// Gets or sets the current result, or null when there is none.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(ShowFull), nameof(ShowCompact), nameof(HasHint))]
    public partial LookupResult? Result { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the full entry (not only the translation) is shown.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowFull), nameof(ShowCompact))]
    public partial bool IsFull { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a lookup is running.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHint))]
    public partial bool IsBusy { get; set; }

    /// <summary>
    /// Gets or sets the error message of the last lookup, or an empty string.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(HasHint))]
    public partial string Error { get; set; } = "";

    /// <summary>
    /// Gets the original text.
    /// </summary>
    public string Text => Result?.Text ?? "";

    /// <summary>
    /// Gets the translated text.
    /// </summary>
    public string Translation => Result?.Translation ?? "";

    /// <summary>
    /// Gets the transliteration of the translation.
    /// </summary>
    public string Transliteration => Result?.Transliteration ?? "";

    /// <summary>
    /// Gets the transliteration of the original text.
    /// </summary>
    public string SourceTransliteration => Result?.SourceTransliteration ?? "";

    /// <summary>
    /// Gets the display text of the language pair.
    /// </summary>
    public string LanguagePair => Result?.LanguagePair ?? "";

    /// <summary>
    /// Gets a value indicating whether a transliteration exists.
    /// </summary>
    public bool HasTransliteration => Result?.HasTransliteration ?? false;

    /// <summary>
    /// Gets a value indicating whether a source transliteration exists.
    /// </summary>
    public bool HasSourceTransliteration => Result?.HasSourceTransliteration ?? false;

    /// <summary>
    /// Gets a value indicating whether example sentences exist.
    /// </summary>
    public bool HasExamples => Result?.HasExamples ?? false;

    /// <summary>
    /// Gets the alternative translations.
    /// </summary>
    public List<PartOfSpeechEntry> Entries => Result?.Entries ?? NoEntries;

    /// <summary>
    /// Gets the definitions.
    /// </summary>
    public List<DefinitionEntry> Definitions => Result is null ? NoDefinitions : [.. Result.Definitions];

    /// <summary>
    /// Gets the example sentences.
    /// </summary>
    public List<ExampleLine> Examples => Result is null ? NoExamples : [.. Result.Examples];

    /// <summary>
    /// Gets the heading above the example sentences.
    /// </summary>
    public string ExamplesTitle => Result?.ExamplesTitle ?? "Examples";

    /// <summary>
    /// Gets the synonyms and antonyms.
    /// </summary>
    public List<ThesaurusGroup> Thesaurus => Result is null ? NoThesaurus : [.. Result.Thesaurus];

    /// <summary>
    /// Gets a value indicating whether synonyms or antonyms exist.
    /// </summary>
    public bool HasThesaurus => Result?.HasThesaurus ?? false;

    /// <summary>
    /// Gets a value indicating whether a result exists.
    /// </summary>
    public bool HasResult => Result is not null;

    /// <summary>
    /// Gets a value indicating whether the last lookup failed.
    /// </summary>
    public bool HasError => Error.Length > 0;

    /// <summary>
    /// Gets a value indicating whether the full entry is visible.
    /// </summary>
    public bool ShowFull => HasResult && IsFull;

    /// <summary>
    /// Gets a value indicating whether the compact translation is visible.
    /// </summary>
    public bool ShowCompact => HasResult && !IsFull;

    /// <summary>
    /// Gets a value indicating whether the idle hint is visible.
    /// </summary>
    public bool HasHint => !IsBusy && !HasError && !HasResult;

    /// <summary>
    /// Runs a lookup and keeps the previous result visible until the new one arrives. A newer lookup that starts
    /// meanwhile wins over this one.
    /// </summary>
    /// <param name="text">The text to look up.</param>
    /// <param name="full">True for the full entry, false for the translation only.</param>
    /// <param name="cancellationToken">Cancels the lookup, for example when the user keeps typing.</param>
    /// <returns>True when this lookup produced the result that is shown now.</returns>
    public async Task<bool> Run(string text, bool full, CancellationToken cancellationToken = default)
    {
        text = text.Trim();

        if (text.Length == 0)
        {
            return false;
        }

        var current = ++version;
        runningVersion = current;
        Error = "";

        _ = ShowBusyAfterDelay(current, cancellationToken);

        try
        {
            var settings = SettingsViewModel.Instance;
            var first = (settings.First ?? LanguageCatalog.Get("en")).Code;
            var second = (settings.Second ?? LanguageCatalog.Get("vi")).Code;
            var result = await Translator.Run(text, first, second, cancellationToken);

            if (current != version)
            {
                return false;
            }

            IsFull = full;
            Result = result;

            // The extras arrive later, so the answer itself is shown as early as possible.
            _ = Enrich(result, current, cancellationToken);

            return true;
        }
        catch (OperationCanceledException)
        {
            // A cancelled lookup is not an error, because a newer one replaced it.
            return false;
        }
        catch (Exception exception)
        {
            if (current == version)
            {
                Error = exception.Message;
            }

            return false;
        }
        finally
        {
            if (current == version)
            {
                runningVersion = 0;
                IsBusy = false;
            }
        }
    }

    /// <summary>
    /// Removes the result, the error and the progress, and drops any lookup that is still running.
    /// </summary>
    public void Clear()
    {
        version++;
        runningVersion = 0;
        Error = "";
        IsBusy = false;
        Result = null;
    }

    partial void OnResultChanged(LookupResult? value)
    {
        // Every derived property depends on the result, so refresh all of them.
        OnPropertyChanged(string.Empty);
    }

    private async Task Enrich(LookupResult result, int request, CancellationToken cancellationToken)
    {
        try
        {
            await Translator.Enrich(result, cancellationToken);

            if (request == version && ReferenceEquals(Result, result))
            {
                OnPropertyChanged(string.Empty);
            }
        }
        catch (Exception)
        {
            // The extras are optional. A cancelled or failed request leaves the main answer as it is.
        }
    }

    private async Task ShowBusyAfterDelay(int request, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(BusyDelayMilliseconds, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // Short lookups finish before this point, and a spinner that flashes for them looks like flicker.
        if (runningVersion == request)
        {
            IsBusy = true;
        }
    }
}
