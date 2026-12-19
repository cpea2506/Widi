using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Widi.Models;
using Widi.Services;

namespace Widi.ViewModels;

/// <summary>
/// State behind the sentence translation page: two language pickers, the input text and the translation that
/// follows it while the user types.
/// </summary>
public sealed partial class TranslateViewModel : ObservableObject
{
    /// <summary>
    /// The longest text that is sent to the translation service.
    /// </summary>
    public const int MaxLength = 5000;

    private const int DebounceMilliseconds = 500;

    private static readonly Language Detect = new("auto", "Detect language");

    private CancellationTokenSource? requestSource;
    private bool isSwapping;

    /// <summary>
    /// Initializes a new instance of the <see cref="TranslateViewModel"/> class.
    /// </summary>
    public TranslateViewModel()
    {
        List<Language> sourceLanguages = [Detect, .. LanguageCatalog.All];
        SourceLanguages = sourceLanguages;
        TargetLanguages = LanguageCatalog.All;
        Source = Detect;
        Target = SettingsViewModel.Instance.Second;
    }

    /// <summary>
    /// Gets the languages the input can be in, starting with automatic detection.
    /// </summary>
    public IReadOnlyList<Language> SourceLanguages { get; }

    /// <summary>
    /// Gets the languages the output can be in.
    /// </summary>
    public IReadOnlyList<Language> TargetLanguages { get; }

    /// <summary>
    /// Gets or sets the language of the input text, or the detect entry.
    /// </summary>
    [ObservableProperty]
    public partial Language Source { get; set; }

    /// <summary>
    /// Gets or sets the language of the translation.
    /// </summary>
    [ObservableProperty]
    public partial Language Target { get; set; }

    /// <summary>
    /// Gets or sets the text to translate.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Counter))]
    public partial string Input { get; set; } = "";

    /// <summary>
    /// Gets or sets the translation.
    /// </summary>
    [ObservableProperty]
    public partial string Output { get; set; } = "";

    /// <summary>
    /// Gets or sets the transliteration of the translation.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTransliteration))]
    public partial string Transliteration { get; set; } = "";

    /// <summary>
    /// Gets or sets the language that was detected for the input, or an empty string.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetected), nameof(DetectedLabel))]
    public partial string Detected { get; set; } = "";

    /// <summary>
    /// Gets or sets the error of the last translation, or an empty string.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string Error { get; set; } = "";

    /// <summary>
    /// Gets or sets a value indicating whether a translation is running.
    /// </summary>
    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    /// <summary>
    /// Gets the character counter text, for example "12 / 5000".
    /// </summary>
    public string Counter => $"{Input.Length} / {MaxLength}";

    /// <summary>
    /// Gets a value indicating whether a transliteration exists.
    /// </summary>
    public bool HasTransliteration => Transliteration.Length > 0;

    /// <summary>
    /// Gets a value indicating whether a language was detected.
    /// </summary>
    public bool HasDetected => Detected.Length > 0;

    /// <summary>
    /// Gets the text that names the detected language.
    /// </summary>
    public string DetectedLabel => Detected.Length > 0 ? $"Detected: {LanguageCatalog.Get(Detected)?.Name ?? Detected}" : "";

    /// <summary>
    /// Gets a value indicating whether the last translation failed.
    /// </summary>
    public bool HasError => Error.Length > 0;

    /// <summary>
    /// Sets the input text and translates it at once. Used when text arrives from outside the page.
    /// </summary>
    /// <param name="text">The text to translate.</param>
    /// <returns>A task that completes when the translation has finished.</returns>
    public Task Present(string text)
    {
        isSwapping = true;
        Input = text;
        isSwapping = false;

        return Translate(0);
    }

    partial void OnInputChanged(string value)
    {
        if (!isSwapping)
        {
            _ = Translate(DebounceMilliseconds);
        }
    }

    partial void OnSourceChanged(Language value)
    {
        if (!isSwapping)
        {
            _ = Translate(0);
        }
    }

    partial void OnTargetChanged(Language value)
    {
        if (!isSwapping)
        {
            _ = Translate(0);
        }
    }

    [RelayCommand]
    private void Swap()
    {
        // With automatic detection the detected language becomes the new target.
        var detected = Detected.Length > 0 ? LanguageCatalog.Get(Detected) : null;
        var newTarget = Source.Code == "auto" ? detected : Source;

        if (newTarget is null)
        {
            return;
        }

        var newSource = Target;
        var newInput = Output;

        isSwapping = true;
        Source = newSource;
        Target = newTarget;
        Input = newInput;
        isSwapping = false;

        _ = Translate(0);
    }

    [RelayCommand]
    private void Clear()
    {
        Input = "";
    }

    private async Task Translate(int delayMilliseconds)
    {
        var previous = requestSource;
        var source = new CancellationTokenSource();

        requestSource = source;
        previous?.Cancel();
        previous?.Dispose();

        var text = Input.Trim();

        if (text.Length == 0)
        {
            Output = "";
            Transliteration = "";
            Detected = "";
            Error = "";
            IsBusy = false;

            return;
        }

        if (text.Length > MaxLength)
        {
            text = text[..MaxLength];
        }

        try
        {
            if (delayMilliseconds > 0)
            {
                await Task.Delay(delayMilliseconds, source.Token);
            }

            IsBusy = true;
            Error = "";

            var result = await Translator.Sentence(text, Source.Code, Target.Code, source.Token);

            if (source.IsCancellationRequested)
            {
                return;
            }

            Output = result.Translation;
            Transliteration = result.Transliteration;
            Detected = Source.Code == "auto" ? result.SourceCode : "";
        }
        catch (OperationCanceledException)
        {
            // Newer typing replaced this request.
        }
        catch (Exception exception)
        {
            if (!source.IsCancellationRequested)
            {
                Error = exception.Message;
            }
        }
        finally
        {
            if (requestSource == source)
            {
                IsBusy = false;
            }
        }
    }
}
