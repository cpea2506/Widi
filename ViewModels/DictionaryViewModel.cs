using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Widi.ViewModels;

/// <summary>
/// State behind the dictionary page: the query, the result and the back and forward history.
/// </summary>
public partial class DictionaryViewModel : ObservableObject
{
    private readonly List<(string Text, bool Full)> history = new();
    private int index = -1;

    /// <summary>
    /// Gets the result of the current lookup.
    /// </summary>
    public ResultViewModel Result { get; } = new();

    /// <summary>
    /// Gets or sets the text in the search box.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LookUpCommand), nameof(TranslateCommand))]
    public partial string Query { get; set; } = "";

    /// <summary>
    /// Runs a lookup and records it in the back and forward history.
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

        Query = text;

        if (index < 0 || history[index] != (text, full))
        {
            history.RemoveRange(index + 1, history.Count - index - 1);
            history.Add((text, full));
            index = history.Count - 1;
            UpdateHistoryCommands();
        }

        return Result.Run(text, full);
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
        return Run(Query, true);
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

    private Task ShowHistory(int newIndex)
    {
        index = newIndex;
        UpdateHistoryCommands();
        var (text, full) = history[newIndex];
        Query = text;

        return Result.Run(text, full);
    }

    private void UpdateHistoryCommands()
    {
        GoBackCommand.NotifyCanExecuteChanged();
        GoForwardCommand.NotifyCanExecuteChanged();
    }
}
