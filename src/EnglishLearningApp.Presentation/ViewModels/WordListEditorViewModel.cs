using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Creates, changes and deletes word lists. One instance keeps the typed text between pages.</summary>
public partial class WordListEditorViewModel : ObservableObject
{
    private readonly WordListLibrary _library;
    private readonly IWordTranslator _translator;
    private readonly IDialogService _dialogService;
    private readonly RuntimeViewModel _runtime;
    private readonly ILogger<WordListEditorViewModel> _logger;
    private Guid _listId;
    private string _originalName = string.Empty;
    private string _originalText = string.Empty;
    private ParsedWordList _parsed = new([], []);
    private int _version; // Changes when another list opens, so that a late result is not applied.

    public WordListEditorViewModel(
        WordListLibrary library,
        IWordTranslator translator,
        IDialogService dialogService,
        RuntimeViewModel runtime,
        ILogger<WordListEditorViewModel> logger)
    {
        _library = library;
        _translator = translator;
        _dialogService = dialogService;
        _runtime = runtime;
        _logger = logger;
        runtime.StatusUpdated += (_, _) => TranslateCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The user asked for the editor, so the view must show it.</summary>
    public event Action? ShowRequested;

    public int MaximumNameLength => WordList.MaximumNameLength;
    public int MaximumTextLength => WordListParser.MaximumTextLength;

    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    [ObservableProperty]
    public partial string Title { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>One line for each problem of the text.</summary>
    [ObservableProperty]
    public partial string ProblemsText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasProblems { get; private set; }

    [ObservableProperty]
    public partial string SummaryText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsTranslating { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    private bool IsDirty => Name != _originalName || Normalize(Text) != _originalText;

    partial void OnTextChanged(string value)
    {
        _parsed = WordListParser.Parse(value);
        ProblemsText = string.Join('\n', _parsed.Problems.Select(Describe));
        HasProblems = _parsed.Problems.Count > 0;
        var missing = _parsed.Entries.Count(entry => entry.Translation is null);
        SummaryText = $"Words: {_parsed.Entries.Count} of {WordList.MaximumItems}. Without translation: {missing}.";
        TranslateCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task NewAsync()
    {
        if (await CanLeaveAsync())
        {
            Open(Guid.NewGuid(), "New word list", string.Empty, string.Empty);
        }
    }

    [RelayCommand]
    private async Task EditAsync(WordList? list)
    {
        if (list is null)
        {
            return;
        }

        // The list that is open keeps its typed text.
        if (IsOpen && list.Id == _listId)
        {
            ShowRequested?.Invoke();
            return;
        }

        if (!await CanLeaveAsync())
        {
            return;
        }

        Open(list.Id, "Edit word list", list.Name, WordListParser.Format(list.Items));
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        if (await CanLeaveAsync())
        {
            Close();
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(WordList? list)
    {
        if (list is null || !await _dialogService.ConfirmAsync(
            "Delete word list?",
            $"This deletes the list \"{list.Name}\" and its memorization progress. You cannot undo this.",
            "Delete"))
        {
            return;
        }

        try
        {
            await _library.DeleteAsync(list.Id);

            // After the delete, so that a failure keeps the typed text.
            if (IsOpen && list.Id == _listId)
            {
                Close();
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A word list could not be deleted");
            _library.ShowMessage("The list could not be deleted. Try again.");
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var name = Name.Trim();
        var problem = IsTranslating ? "Wait until the translation ends, or cancel it."
            : name.Length == 0 ? "Enter a name for the list."
            : HasProblems ? "Correct the lines with problems first."
            : _parsed.Entries.Count == 0 ? "Add at least one word."
            : null;
        if (problem is not null)
        {
            Message = problem;
            return;
        }

        Message = string.Empty;
        var version = _version;
        try
        {
            await _library.SaveAsync(new WordList { Id = _listId, Name = name, Items = _parsed.Entries });
            if (version == _version)
            {
                Close();
            }
        }
        catch (Exception exception)
        {
            // The typed text stays.
            _logger.LogError(exception, "A word list could not be saved");
            if (version == _version)
            {
                Message = "The list could not be saved. Your text is still here. Try again.";
            }
        }
    }

    private bool CanTranslate() => _runtime.Status.State == RuntimeState.Ready
        && !HasProblems && _parsed.Entries.Any(entry => entry.Translation is null);

    [RelayCommand(CanExecute = nameof(CanTranslate), IncludeCancelCommand = true)]
    private async Task TranslateAsync(CancellationToken cancellationToken)
    {
        var version = _version;
        Message = string.Empty;
        IsTranslating = true;
        try
        {
            ModelRuntimeError? failure = null;
            var result = await _translator.TranslateMissingAsync(
                _parsed.Entries, cancellationToken, error => failure = error);
            // After Stop or a failure, the result holds the finished translations.
            if (version == _version)
            {
                Text = WordListParser.Format(result);
                var missing = result.Count(entry => entry.Translation is null);
                if (missing > 0)
                {
                    var reason = failure is { } error ? GetTranslationError(error) : "The translation stopped.";
                    Message = $"{reason} Words still without a translation: {missing}.";
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The text stays as it is.
        }
        catch (ModelRuntimeException exception)
        {
            _logger.LogError(exception, "The words could not be translated");
            if (version == _version)
            {
                Message = GetTranslationError(exception.Error);
            }
        }
        finally
        {
            IsTranslating = false;
        }
    }

    private static string GetTranslationError(ModelRuntimeError error) => error == ModelRuntimeError.InvalidResponse
        ? "The model could not translate the words. Try again or select a larger model."
        : RuntimeMessages.GetError(error);

    private async Task<bool> CanLeaveAsync() => !IsOpen || !IsDirty || await _dialogService.ConfirmAsync(
        "Discard changes?", "The changes of the open word list are not saved.", "Discard");

    private void Open(Guid id, string title, string name, string text)
    {
        TranslateCommand.Cancel();
        _version++;
        _listId = id;
        _originalName = name;
        _originalText = Normalize(text);
        Title = title;
        Name = name;
        Text = text;
        OnTextChanged(Text); // An equal text raises no change.
        Message = string.Empty;
        IsOpen = true;
        ShowRequested?.Invoke();
    }

    private void Close()
    {
        TranslateCommand.Cancel();
        _version++;
        IsOpen = false;
        Message = string.Empty;
    }

    private static string Normalize(string text) => text.ReplaceLineEndings("\n");

    private static string Describe(WordListProblem problem)
    {
        var description = problem.Kind switch
        {
            WordListProblemKind.InvalidWord =>
                $"not an English word or phrase (at most {WordText.MaximumLength} characters)",
            WordListProblemKind.Duplicate => "the word is already in the list",
            WordListProblemKind.TranslationTooLong =>
                $"the translation is longer than {WordList.MaximumTranslationLength} characters",
            WordListProblemKind.OtherWordInTranslation =>
                "the translation has another English word. Put each word on its own line, or put English text in "
                + "parentheses",
            WordListProblemKind.TooManyItems => $"a list holds at most {WordList.MaximumItems} words",
            _ => "the text is too long"
        };
        var line = problem.Line > 0 ? $"Line {problem.Line}: " : string.Empty;
        var word = problem.Text.Length > 0 ? $"\"{problem.Text}\" - " : string.Empty;
        return line + word + description;
    }
}
