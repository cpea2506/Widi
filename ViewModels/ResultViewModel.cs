using CommunityToolkit.Mvvm.ComponentModel;
using Widi.Models;
using Widi.Services;

namespace Widi.ViewModels;

/// <summary>
/// State behind a result view: idle hint, busy, error, or a result in compact or full form.
/// </summary>
public partial class ResultViewModel : ObservableObject
{
    private static readonly List<PartOfSpeechEntry> NoEntries = new();
    private static readonly List<DefinitionEntry> NoDefinitions = new();
    private static readonly List<string> NoLines = new();

    private int version;

    /// <summary>
    /// Gets the text shown while no lookup has run.
    /// </summary>
    public string Hint { get; init; } =
        "Type a word and press Look up.\n" +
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
    public List<DefinitionEntry> Definitions => Result?.Definitions ?? NoDefinitions;

    /// <summary>
    /// Gets the example sentences.
    /// </summary>
    public List<string> Examples => Result?.Examples ?? NoLines;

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
    /// Runs a lookup. A newer lookup that starts meanwhile wins over this one.
    /// </summary>
    /// <param name="text">The text to look up.</param>
    /// <param name="full">True for the full entry, false for the translation only.</param>
    /// <returns>A task that completes when the lookup has finished.</returns>
    public async Task Run(string text, bool full)
    {
        text = text.Trim();

        if (text.Length == 0)
        {
            return;
        }

        var current = ++version;
        Result = null;
        Error = "";
        IsBusy = true;

        try
        {
            var settings = SettingsViewModel.Instance;
            var first = (settings.First ?? LanguageCatalog.Get("en")).Code;
            var second = (settings.Second ?? LanguageCatalog.Get("vi")).Code;
            var result = await Translator.Run(text, first, second);

            if (current != version)
            {
                return;
            }

            IsFull = full;
            Result = result;
        }
        catch (Exception exception)
        {
            if (current == version)
            {
                Error = exception.Message;
            }
        }
        finally
        {
            if (current == version)
            {
                IsBusy = false;
            }
        }
    }

    partial void OnResultChanged(LookupResult? value)
    {
        // Every derived property depends on the result, so refresh all of them.
        OnPropertyChanged(string.Empty);
    }
}
