using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Services.Memorization;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Domain.Memorization.Lists;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>A built-in list or a word list of the user.</summary>
/// <param name="List">Null for a built-in list.</param>
public sealed record MemorizationSource(
    string Id, string Title, IReadOnlyList<MemorizationItem> Items, WordList? List = null)
{
    public static string GetId(Guid listId) => $"user:{listId:N}";

    // Screen readers read it.
    public override string ToString() => Title;
}

/// <summary>Selection of a list and the memorization session. One instance keeps the session between pages.</summary>
public partial class MemorizeViewModel : ObservableObject
{
    private readonly WordListLibrary _library;
    private readonly IMemorizationService _memorization;
    private readonly SerialTaskQueue _saveQueue;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MemorizeViewModel> _logger;
    private MemorizationSession? _session;
    private string _selectedId;
    private string? _savedId;
    private string _sessionSourceId = string.Empty;
    private int _sessionVersion;
    private int _statusVersion;

    public MemorizeViewModel(
        WordListLibrary library,
        IMemorizationService memorization,
        SerialTaskQueue saveQueue,
        TimeProvider timeProvider,
        ILogger<MemorizeViewModel> logger)
    {
        _library = library;
        _memorization = memorization;
        _saveQueue = saveQueue;
        _timeProvider = timeProvider;
        _logger = logger;
        _selectedId = BuiltInLists.All[0].Id;
        BuildSources();
        library.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(WordListLibrary.Lists))
            {
                BuildSources();
                _ = RefreshStatusAsync();
            }
        };
        library.Saved += id => _savedId = MemorizationSource.GetId(id);
        library.Changing += id =>
        {
            // A start that still runs has the old items.
            _sessionVersion++;
            if (_session is not null && _sessionSourceId == MemorizationSource.GetId(id))
            {
                EndSession("The session ended because the list changed.");
            }
        };
    }

    public IReadOnlyList<int> Sizes { get; } = [10, 20, 30];

    [ObservableProperty]
    public partial IReadOnlyList<MemorizationSource> Sources { get; private set; } = [];

    public MemorizationSource? SelectedSource
    {
        get => Sources.FirstOrDefault(source => source.Id == _selectedId);
        set
        {
            // A ComboBox sets null while its items change.
            if (value is not null && value.Id != _selectedId)
            {
                Select(value.Id, endOtherSession: false);
            }
        }
    }

    /// <summary>The word list of the selection, or null for a built-in list.</summary>
    public WordList? SelectedWordList => SelectedSource?.List;

    public bool HasMissingTranslation => MissingTranslationText.Length > 0;

    public string MissingTranslationText
    {
        get
        {
            var missing = SelectedWordList is { } list ? list.Items.Count - list.ToMemorizationItems().Count : 0;
            return missing > 0 ? $"Words without a translation, which are not in this mode: {missing}." : string.Empty;
        }
    }

    [ObservableProperty]
    public partial int SelectedSize { get; set; } = 10;

    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>Set when a start found nothing to do.</summary>
    [ObservableProperty]
    public partial string NothingDueText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanPractice { get; private set; }

    /// <summary>Result of the last session, or why it ended.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    public partial string SummaryText { get; private set; } = string.Empty;

    public bool HasSummary => SummaryText.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSaveMessage))]
    public partial string SaveMessage { get; private set; } = string.Empty;

    public bool HasSaveMessage => SaveMessage.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRunning), nameof(IsChoosing))]
    public partial MemorizationCardViewModel? Card { get; private set; }

    public bool IsRunning => Card is not null;
    public bool IsChoosing => !IsRunning;

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = string.Empty;

    public void Select(string sourceId, bool endOtherSession)
    {
        if (endOtherSession && _session is not null && _sessionSourceId != sourceId)
        {
            EndSession(string.Empty);
        }

        _selectedId = sourceId;
        NothingDueText = string.Empty;
        CanPractice = false;
        RaiseSelectionChanged();
        _ = RefreshStatusAsync();
    }

    /// <summary>Ends the session without a save. Saved answers stay.</summary>
    public void EndSession(string reason)
    {
        _sessionVersion++;
        var hadSession = _session is not null;
        _session = null;
        Card = null;
        SaveMessage = string.Empty;
        NothingDueText = string.Empty;
        CanPractice = false;
        SummaryText = hadSession ? reason : string.Empty;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await _library.LoadAsync();
        await RefreshStatusAsync();
    }

    [RelayCommand]
    private Task StartAsync() => BeginAsync(isPractice: false);

    [RelayCommand]
    private Task PracticeAsync() => BeginAsync(isPractice: true);

    [RelayCommand]
    private async Task EndAsync()
    {
        EndSession("You ended the session. Your answers are saved.");
        await RefreshStatusAsync();
    }

    /// <summary>Checks the answers, or goes to the next item.</summary>
    [RelayCommand]
    private void Continue()
    {
        if (_session is not { } session || Card is not { } card)
        {
            return;
        }

        if (!card.IsAnswered)
        {
            var result = session.Answer(card.Answers.Select(answer => answer.Text).ToList());
            card.Show(result, session.Current is null, _timeProvider.GetUtcNow());
            ShowProgress(session);
            _ = SaveAsync(result.Progress);
            return;
        }

        if (session.Current is { } item)
        {
            Card = new MemorizationCardViewModel(item);
            return;
        }

        _session = null;
        Card = null;
        SummaryText = $"Session finished. Items done: {session.TotalCount}. Wrong answers: {session.WrongAnswerCount}.";
        _ = RefreshStatusAsync();
    }

    private async Task BeginAsync(bool isPractice)
    {
        if (SelectedSource is not { } source)
        {
            return;
        }

        Message = string.Empty;
        SummaryText = string.Empty;
        SaveMessage = string.Empty;
        NothingDueText = string.Empty;
        CanPractice = false;
        if (source.Items.Count == 0)
        {
            Message = "This list has no words with a translation. Edit the list to add translations.";
            return;
        }

        var version = ++_sessionVersion;
        var size = SelectedSize;
        try
        {
            Application.Models.MemorizationStart? start = null;
            await _saveQueue.RunAsync(async () => start = await _memorization
                .StartAsync(source.Items, size, isPractice, CancellationToken.None)
                .ConfigureAwait(false));

            // The user selected another list, or the list or the history changed meanwhile.
            if (version != _sessionVersion || source.Id != _selectedId || start is null)
            {
                return;
            }

            StatusText = MemorizationMessages.GetStatus(start.Status);
            if (start.Session is not { Current: { } item } session)
            {
                NothingDueText = start.Status.NextDueAt is { } next
                    ? $"Nothing is due now. The next item is due {MemorizationMessages.GetTime(next)}."
                    : "Nothing is due now.";
                CanPractice = true;
                return;
            }

            _session = session;
            _sessionSourceId = source.Id;
            ShowProgress(session);
            Card = new MemorizationCardViewModel(item);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "A memorization session could not start");
            Message = MemorizationMessages.StatusNotLoaded;
        }
    }

    private void ShowProgress(MemorizationSession session) => ProgressText =
        $"Done: {session.CompletedCount} of {session.TotalCount} · Wrong answers: {session.WrongAnswerCount}";

    /// <summary>Handles every error. A failed save does not stop the session.</summary>
    private async Task SaveAsync(ItemProgress progress)
    {
        try
        {
            await _saveQueue.RunAsync(() => _memorization.SaveAsync(progress, CancellationToken.None));
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The memorization progress could not be saved");
            SaveMessage = "The progress of an answer could not be saved.";
        }
    }

    private async Task RefreshStatusAsync()
    {
        var version = ++_statusVersion;
        if (SelectedSource is not { } source)
        {
            StatusText = string.Empty;
            return;
        }

        try
        {
            MemorizationStatus? status = null;
            // The queue makes the read wait for the saves that are not complete.
            await _saveQueue.RunAsync(async () => status = await _memorization
                .GetStatusAsync(source.Items, CancellationToken.None)
                .ConfigureAwait(false));
            if (version == _statusVersion && status is not null)
            {
                StatusText = MemorizationMessages.GetStatus(status);
                Message = string.Empty;
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The memorization status could not be read");
            if (version == _statusVersion)
            {
                StatusText = string.Empty;
                Message = MemorizationMessages.StatusNotLoaded;
            }
        }
    }

    private void BuildSources()
    {
        Sources =
        [
            .. BuiltInLists.All.Select(list => new MemorizationSource(list.Id, list.Title, list.Items)),
            .. _library.Lists.Select(list => new MemorizationSource(
                MemorizationSource.GetId(list.Id), $"My list: {list.Name}", list.ToMemorizationItems(), list))
        ];

        if (_savedId is not null && Sources.Any(source => source.Id == _savedId))
        {
            _selectedId = _savedId;
            _savedId = null;
        }

        // The selected list was deleted.
        if (SelectedSource is null)
        {
            _selectedId = Sources[0].Id;
        }

        // The old result of a start is not about the new items.
        NothingDueText = string.Empty;
        CanPractice = false;
        RaiseSelectionChanged();
    }

    private void RaiseSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedSource));
        OnPropertyChanged(nameof(SelectedWordList));
        OnPropertyChanged(nameof(MissingTranslationText));
        OnPropertyChanged(nameof(HasMissingTranslation));
    }
}
