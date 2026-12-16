using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Widi.Services;

namespace Widi.ViewModels;

/// <summary>
/// State behind the dictionary page: the query, the result and the back and forward history.
/// The result follows the query while the user types.
/// </summary>
public sealed partial class DictionaryViewModel : ObservableObject
{
    private const int DebounceMilliseconds = 150;
    private const int SuggestDelayMilliseconds = 80;
    private const int HistoryIdleMilliseconds = 1500;

    private readonly List<(string Text, bool Full)> history = [];

    private int index = -1;
    private CancellationTokenSource? requestSource;
    private CancellationTokenSource? suggestSource;
    private CancellationTokenSource? historySource;
    private (string Text, bool Full)? pendingHistory;
    private string lastSearched = "";
    private bool isUpdatingQuery;

    /// <summary>
    /// Gets the result of the current lookup.
    /// </summary>
    public ResultViewModel Result { get; } = new();

    /// <summary>
    /// Gets the words that look like the typed text, shown as a list beside the result.
    /// </summary>
    public ObservableCollection<string> Suggestions { get; } = [];

    /// <summary>
    /// Gets or sets the text in the search box.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LookUpCommand), nameof(TranslateCommand))]
    public partial string Query { get; set; } = "";

    /// <summary>
    /// Gets or sets a value indicating whether lookups show the full entry instead of only the translation.
    /// </summary>
    [ObservableProperty]
    public partial bool IsFullEntry { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether an input method is composing text. Half composed text is not sent.
    /// </summary>
    public bool IsComposing { get; set; }

    /// <summary>
    /// Runs a lookup now and records it in the back and forward history.
    /// </summary>
    /// <param name="text">The text to look up.</param>
    /// <param name="full">True for the full entry, false for the translation only.</param>
    /// <returns>A task that completes when the lookup has finished.</returns>
    public Task Run(string text, bool full)
    {
        text = text.Trim();

        if (text.Length == 0)
        {
            return Task.CompletedTask;
        }

        SetQuery(text);
        CancelPendingHistory();
        AddHistory(text, full);

        return Search(text, full, 0);
    }

    /// <summary>
    /// Searches again for the text that an input method has just finished composing.
    /// </summary>
    public void EndComposition()
    {
        IsComposing = false;
        _ = Search(Query, IsFullEntry, DebounceMilliseconds);
        _ = Suggest(Query);
    }

    /// <summary>
    /// Looks up a word the user picked from the list of similar words.
    /// </summary>
    /// <param name="word">The picked word.</param>
    /// <returns>A task that completes when the lookup has finished.</returns>
    public Task Pick(string word)
    {
        return Run(word, IsFullEntry);
    }

    /// <summary>
    /// Records the shown lookup in the history now, for example when the search box loses the focus.
    /// </summary>
    public void CommitHistory()
    {
        CancelPendingHistory();

        if (pendingHistory is { } entry)
        {
            pendingHistory = null;
            AddHistory(entry.Text, entry.Full);
        }
    }

    partial void OnQueryChanged(string value)
    {
        if (isUpdatingQuery || IsComposing)
        {
            return;
        }

        CancelPendingHistory();
        pendingHistory = null;

        _ = Search(value, IsFullEntry, DebounceMilliseconds);
        _ = Suggest(value);
    }

    private async Task Suggest(string text)
    {
        var previous = suggestSource;
        var source = new CancellationTokenSource();

        suggestSource = source;
        previous?.Cancel();
        previous?.Dispose();

        text = text.Trim();

        if (text.Length == 0)
        {
            Suggestions.Clear();

            return;
        }

        try
        {
            await Task.Delay(SuggestDelayMilliseconds, source.Token);

            var words = await Thesaurus.Suggest(text, source.Token);

            if (source.IsCancellationRequested)
            {
                return;
            }

            Suggestions.Clear();

            foreach (var word in words)
            {
                Suggestions.Add(word);
            }
        }
        catch (OperationCanceledException)
        {
            // Newer typing replaced this request.
        }
    }

    partial void OnIsFullEntryChanged(bool value)
    {
        Result.IsFull = value;
    }

    private bool CanRun()
    {
        return Query.Trim().Length > 0;
    }

    private bool CanGoBack()
    {
        return index > 0;
    }

    private bool CanGoForward()
    {
        return index < history.Count - 1;
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task LookUp()
    {
        return Run(Query, IsFullEntry);
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private Task Translate()
    {
        return Run(Query, false);
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private Task GoBack()
    {
        return ShowHistory(index - 1);
    }

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private Task GoForward()
    {
        return ShowHistory(index + 1);
    }

    /// <summary>
    /// Waits for the typing to pause, then looks the text up. An earlier search that is still waiting or running
    /// is cancelled, so an old answer never replaces a newer one.
    /// </summary>
    private async Task Search(string text, bool full, int delayMilliseconds)
    {
        text = text.Trim();

        var source = ReplaceRequest();

        if (text.Length == 0)
        {
            lastSearched = "";
            pendingHistory = null;
            Result.Clear();

            return;
        }

        // Typing that ends on the text that is already shown needs no request. Immediate lookups still run.
        if (delayMilliseconds > 0 && text == lastSearched)
        {
            return;
        }

        try
        {
            if (delayMilliseconds > 0)
            {
                await Task.Delay(delayMilliseconds, source.Token);
            }

            if (await Result.Run(text, full, source.Token))
            {
                lastSearched = text;

                if (delayMilliseconds > 0)
                {
                    ScheduleHistory(text, full);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // A newer search replaced this one while it waited.
        }
    }

    private CancellationTokenSource ReplaceRequest()
    {
        var previous = requestSource;
        var source = new CancellationTokenSource();

        requestSource = source;

        // Cancel before dispose, so code that still holds the old token sees the cancellation.
        previous?.Cancel();
        previous?.Dispose();

        return source;
    }

    private void ScheduleHistory(string text, bool full)
    {
        CancelPendingHistory();
        pendingHistory = (text, full);

        var source = new CancellationTokenSource();

        historySource = source;
        _ = CommitHistoryWhenIdle(source);
    }

    private async Task CommitHistoryWhenIdle(CancellationTokenSource source)
    {
        try
        {
            await Task.Delay(HistoryIdleMilliseconds, source.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        CommitHistory();
    }

    private void CancelPendingHistory()
    {
        var source = historySource;

        historySource = null;
        source?.Cancel();
        source?.Dispose();
    }

    private void AddHistory(string text, bool full)
    {
        if (index >= 0 && history[index] == (text, full))
        {
            return;
        }

        history.RemoveRange(index + 1, history.Count - index - 1);
        history.Add((text, full));
        index = history.Count - 1;
        UpdateHistoryCommands();
    }

    private Task ShowHistory(int newIndex)
    {
        index = newIndex;
        UpdateHistoryCommands();
        CancelPendingHistory();
        pendingHistory = null;

        var (text, full) = history[newIndex];

        SetQuery(text);

        return Search(text, full, 0);
    }

    private void SetQuery(string text)
    {
        // The change was not typed, so it must not start a delayed search of its own.
        isUpdatingQuery = true;
        Query = text;
        isUpdatingQuery = false;
    }

    private void UpdateHistoryCommands()
    {
        GoBackCommand.NotifyCanExecuteChanged();
        GoForwardCommand.NotifyCanExecuteChanged();
    }
}
