using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

public sealed record WordListOption(WordList List)
{
    public string Name => List.Name;

    // Screen readers read it.
    public override string ToString() => Name;
}

/// <summary>Setup of exercises with words of the user. It does not change the learning profile.</summary>
public partial class WordsInUseViewModel : ObservableObject
{
    private readonly IAIService _aiService;
    private readonly ISettingsStore _settingsStore;
    private readonly RuntimeViewModel _runtime;
    private readonly WordListLibrary _library;
    private readonly ILogger<WordsInUseViewModel> _logger;
    private Guid? _selectedId;
    private Guid? _savedId;
    private bool _isLevelChosen; // The user selected a level here, so the default level no longer applies.
    private bool _isApplyingDefault;

    public WordsInUseViewModel(
        IAIService aiService,
        ILearningService learningService,
        ISettingsStore settingsStore,
        RuntimeViewModel runtime,
        WordListLibrary library,
        ILogger<WordsInUseViewModel> logger)
    {
        _aiService = aiService;
        _settingsStore = settingsStore;
        _runtime = runtime;
        _library = library;
        _logger = logger;
        Set = new ExerciseSetViewModel(aiService, learningService, logger);
        BuildLists();
        runtime.StatusUpdated += (_, _) => GenerateCommand.NotifyCanExecuteChanged();
        library.Saved += id => _savedId = id;
        library.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(WordListLibrary.Lists))
            {
                BuildLists();
            }
        };
    }

    public ExerciseSetViewModel Set { get; }

    public IReadOnlyList<DifficultyLevel> Levels { get; } = Enum.GetValues<DifficultyLevel>();
    public IReadOnlyList<int> Counts { get; } = [3, 5, 10, 15, ExerciseGenerationRequest.MaximumCount];
    public int MaximumInstructionsLength => ExerciseGenerationRequest.MaximumInstructionsLength;

    [ObservableProperty]
    public partial IReadOnlyList<WordListOption> Lists { get; private set; } = [];

    public WordListOption? SelectedList
    {
        get => Lists.FirstOrDefault(option => option.List.Id == _selectedId);
        set
        {
            // A ComboBox sets null while its items change.
            if (value is not null && value.List.Id != _selectedId)
            {
                _selectedId = value.List.Id;
                RaiseSelectionChanged();
            }
        }
    }

    public WordList? SelectedWordList => SelectedList?.List;

    public bool HasNoLists => Lists.Count == 0;

    public bool HasWordLimit => WordLimitText.Length > 0;

    public string WordLimitText => SelectedWordList?.Items.Count > ExerciseGenerationRequest.MaximumWords
        ? $"Each request uses {ExerciseGenerationRequest.MaximumWords} random words of this list."
        : string.Empty;

    [ObservableProperty]
    public partial DifficultyLevel SelectedLevel { get; set; } = DifficultyLevel.B1;

    [ObservableProperty]
    public partial int SelectedCount { get; set; } = 5;

    [ObservableProperty]
    public partial string CustomInstructions { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    partial void OnSelectedLevelChanged(DifficultyLevel value) => _isLevelChosen |= !_isApplyingDefault;

    [RelayCommand]
    private async Task LoadAsync()
    {
        await _library.LoadAsync();
        if (_isLevelChosen)
        {
            return;
        }

        try
        {
            var profile = await _settingsStore.GetLearningProfileAsync(CancellationToken.None);

            // A level that the user selected during the read stays.
            if (!_isLevelChosen && profile is not null)
            {
                _isApplyingDefault = true;
                SelectedLevel = profile.Level;
                _isApplyingDefault = false;
            }
        }
        catch (StorageException exception)
        {
            _logger.LogError(exception, "The level of the user could not be read");
        }
    }

    private bool CanGenerate() => _runtime.Status.State == RuntimeState.Ready && SelectedList is not null;

    [RelayCommand(CanExecute = nameof(CanGenerate), IncludeCancelCommand = true)]
    private async Task GenerateAsync(CancellationToken cancellationToken)
    {
        if (SelectedWordList is not { } list)
        {
            return;
        }

        Message = string.Empty;
        var words = list.Items.Select(entry => entry.English).Where(WordText.IsValidEnglish).ToArray();
        if (words.Length == 0)
        {
            Message = "This list has no words that an exercise can use.";
            return;
        }

        Random.Shared.Shuffle(words);
        try
        {
            var result = await _aiService.GenerateExercisesAsync(
                new ExerciseGenerationRequest
                {
                    Level = SelectedLevel,
                    Topic = GrammarTopic.Vocabulary,
                    Type = ExerciseType.WordsInUse,
                    Count = SelectedCount,
                    CustomInstructions = CustomInstructions,
                    Words = words.Take(ExerciseGenerationRequest.MaximumWords).ToList()
                },
                cancellationToken);
            Set.Show(result, AddMessage);
        }
        catch (OperationCanceledException)
        {
            // The previous set stays on the page.
        }
        catch (ModelRuntimeException exception)
        {
            _logger.LogError(exception, "Exercises could not be generated");
            AddMessage(exception.Error == ModelRuntimeError.InvalidResponse
                ? "The model could not create good exercises. Try again, or select a larger model."
                : RuntimeMessages.GetError(exception.Error));
        }
    }

    private void AddMessage(string text) => Message = Message.Length > 0 ? $"{Message} {text}" : text;

    private void BuildLists()
    {
        Lists = _library.Lists.Select(list => new WordListOption(list)).ToList();
        if (_savedId is { } saved && Lists.Any(option => option.List.Id == saved))
        {
            _selectedId = saved;
            _savedId = null;
        }

        if (SelectedList is null)
        {
            _selectedId = Lists.Count > 0 ? Lists[0].List.Id : null;
        }

        RaiseSelectionChanged();
    }

    private void RaiseSelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedList));
        OnPropertyChanged(nameof(SelectedWordList));
        OnPropertyChanged(nameof(HasNoLists));
        OnPropertyChanged(nameof(WordLimitText));
        OnPropertyChanged(nameof(HasWordLimit));
        GenerateCommand.NotifyCanExecuteChanged();
    }
}
