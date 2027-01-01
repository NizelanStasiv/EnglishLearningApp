using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Setup of grammar exercises. One instance keeps the set between page changes.</summary>
public partial class ExerciseViewModel : ObservableObject
{
    private readonly IAIService _aiService;
    private readonly ISettingsStore _settingsStore;
    private readonly RuntimeViewModel _runtime;
    private readonly ILogger<ExerciseViewModel> _logger;
    [Flags]
    private enum Options
    {
        None = 0,
        Level = 1,
        Topic = 2,
        Type = 4,
        Count = 8,
        Instructions = 16,
        TenseMode = 32,
        Tenses = 64
    }

    private bool _isProfileRead;
    private bool _isApplyingProfile;
    private Options _chosenOptions; // A stored profile does not replace these.
    private int _generation;

    public ExerciseViewModel(
        IAIService aiService,
        ILearningService learningService,
        ISettingsStore settingsStore,
        RuntimeViewModel runtime,
        ILogger<ExerciseViewModel> logger)
    {
        _aiService = aiService;
        _settingsStore = settingsStore;
        _runtime = runtime;
        _logger = logger;
        Set = new ExerciseSetViewModel(aiService, learningService, logger);
        PresentTenses = CreateTenseOptions(TenseTime.Present);
        PastTenses = CreateTenseOptions(TenseTime.Past);
        FutureTenses = CreateTenseOptions(TenseTime.Future);
        ShowSupportedTenses();
        runtime.StatusUpdated += (_, _) => GenerateCommand.NotifyCanExecuteChanged();
    }

    public ExerciseSetViewModel Set { get; }

    public IReadOnlyList<DifficultyLevel> Levels { get; } = Enum.GetValues<DifficultyLevel>();
    public IReadOnlyList<GrammarTopic> Topics { get; } = GrammarTopic.All;
    public IReadOnlyList<ExerciseDefinition> Types { get; } = ExerciseDefinition.TopicBased;
    public IReadOnlyList<int> Counts { get; } = [3, 5, 10, 15, ExerciseGenerationRequest.MaximumCount];
    public int MaximumInstructionsLength => ExerciseGenerationRequest.MaximumInstructionsLength;
    public int MaximumAnswerLength => AnswerEvaluationRequest.MaximumAnswerLength;

    [ObservableProperty]
    public partial DifficultyLevel SelectedLevel { get; set; } = DifficultyLevel.B1;

    [ObservableProperty]
    public partial GrammarTopic SelectedTopic { get; set; } = GrammarTopic.All[0];

    [ObservableProperty]
    public partial ExerciseDefinition SelectedType { get; set; } = ExerciseDefinition.Get(ExerciseType.MultipleChoice);

    [ObservableProperty]
    public partial int SelectedCount { get; set; } = 5;

    [ObservableProperty]
    public partial string CustomInstructions { get; set; } = string.Empty;

    /// <summary>The value of <see cref="Domain.Enums.TenseMode"/>. A ComboBox binds to it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMyChoice), nameof(TenseWarning), nameof(HasTenseWarning))]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand))]
    public partial int TenseModeIndex { get; set; } = (int)TenseMode.ModelChoice;

    public IReadOnlyList<TenseOptionViewModel> PresentTenses { get; }
    public IReadOnlyList<TenseOptionViewModel> PastTenses { get; }
    public IReadOnlyList<TenseOptionViewModel> FutureTenses { get; }

    public bool HasTenses => SelectedTopic.SupportedTenses.Count > 0;
    public bool HasPresentTenses => PresentTenses.Any(option => option.IsSupported);
    public bool HasPastTenses => PastTenses.Any(option => option.IsSupported);
    public bool HasFutureTenses => FutureTenses.Any(option => option.IsSupported);
    public bool IsMyChoice => HasTenses && TenseModeIndex == (int)TenseMode.Selected;

    /// <summary>Why "My choice" cannot create exercises. Empty when it can.</summary>
    public string TenseWarning =>
        !IsMyChoice || SupportedOptions.Count(option => option.IsSelected) >= MinimumTenses ? string.Empty
        // With one tense, the answer of "Select the tense" is always the same.
        : MinimumTenses > 1 ? "Select at least two tenses for this exercise type."
        : AllTenseOptions.Any(option => option.IsSelected)
            ? "None of your selected tenses fits this topic. Select at least one tense."
            : "Select at least one tense.";

    private int MinimumTenses => SelectedType.Type == ExerciseType.SelectCorrectTense ? 2 : 1;

    public bool HasTenseWarning => TenseWarning.Length > 0;

    private IEnumerable<TenseOptionViewModel> AllTenseOptions => [.. PresentTenses, .. PastTenses, .. FutureTenses];

    private IEnumerable<TenseOptionViewModel> SupportedOptions => AllTenseOptions.Where(option => option.IsSupported);

    [ObservableProperty]
    public partial string ProgressText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    partial void OnSelectedLevelChanged(DifficultyLevel value) => MarkChosen(Options.Level);

    partial void OnSelectedTopicChanged(GrammarTopic value)
    {
        MarkChosen(Options.Topic);
        ShowSupportedTenses();
        OnPropertyChanged(nameof(HasTenses));
        OnPropertyChanged(nameof(HasPresentTenses));
        OnPropertyChanged(nameof(HasPastTenses));
        OnPropertyChanged(nameof(HasFutureTenses));
        OnPropertyChanged(nameof(IsMyChoice));
        OnTenseSelectionChanged();
    }

    partial void OnTenseModeIndexChanged(int value) => MarkChosen(Options.TenseMode);

    private List<TenseOptionViewModel> CreateTenseOptions(TenseTime time) => GrammarTense.All
        .Where(tense => tense.Time == time)
        .Select(tense => new TenseOptionViewModel(tense, () =>
        {
            MarkChosen(Options.Tenses);
            OnTenseSelectionChanged();
        }))
        .ToList();

    private void ShowSupportedTenses()
    {
        foreach (var option in AllTenseOptions)
        {
            option.IsSupported = SelectedTopic.SupportedTenses.Contains(option.Tense);
        }
    }

    private void OnTenseSelectionChanged()
    {
        OnPropertyChanged(nameof(TenseWarning));
        OnPropertyChanged(nameof(HasTenseWarning));
        GenerateCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void SelectAllTenses() => SetSupportedTenses(true);

    [RelayCommand]
    private void ClearTenses() => SetSupportedTenses(false);

    private void SetSupportedTenses(bool isSelected)
    {
        foreach (var option in SupportedOptions)
        {
            option.IsSelected = isSelected;
        }
    }

    private IReadOnlyList<GrammarTense> GetRequestedTenses() => (TenseMode)TenseModeIndex switch
    {
        TenseMode.Random => SelectedTopic.SupportedTenses,
        TenseMode.Selected => SupportedOptions.Where(option => option.IsSelected).Select(option => option.Tense).ToList(),
        _ => []
    };

    partial void OnSelectedTypeChanged(ExerciseDefinition value)
    {
        MarkChosen(Options.Type);
        OnTenseSelectionChanged();
    }

    partial void OnSelectedCountChanged(int value) => MarkChosen(Options.Count);

    partial void OnCustomInstructionsChanged(string value) => MarkChosen(Options.Instructions);

    private void MarkChosen(Options option)
    {
        if (!_isApplyingProfile)
        {
            _chosenOptions |= option;
        }
    }

    private bool CanGenerate() => _runtime.Status.State == RuntimeState.Ready && !HasTenseWarning;

    /// <summary>Called each time the page is shown.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        // A failed load runs again at the next visit of the page.
        if (!_isProfileRead)
        {
            await LoadProfileAsync();
        }
    }

    /// <summary>
    /// Sets options that the user selected on another page. It does not start a generation and does not change
    /// the current exercises. A null value keeps the option.
    /// </summary>
    public async Task SetOptionsAsync(
        DifficultyLevel? level = null, string? topicId = null, ExerciseType? type = null, int? count = null)
    {
        // Marked before the read, so that the stored profile does not replace a requested value.
        _chosenOptions |= (level is null ? Options.None : Options.Level)
            | (topicId is null ? Options.None : Options.Topic)
            | (type is null ? Options.None : Options.Type)
            | (count is null ? Options.None : Options.Count);
        if (!_isProfileRead)
        {
            await LoadProfileAsync();
        }

        SelectedLevel = level ?? SelectedLevel;
        SelectedTopic = Topics.FirstOrDefault(topic => topic.Id == topicId) ?? SelectedTopic;
        SelectedType = type is { } value ? Types.FirstOrDefault(item => item.Type == value) ?? SelectedType : SelectedType;
        SelectedCount = count is { } number && Counts.Contains(number) ? number : SelectedCount;
    }

    private async Task LoadProfileAsync()
    {
        try
        {
            var profile = await _settingsStore.GetLearningProfileAsync(CancellationToken.None);

            _isProfileRead = true;
            if (Message == StorageMessages.ProfileNotLoaded)
            {
                Message = string.Empty;
            }

            if (profile is not null)
            {
                ApplyProfile(profile);
            }
        }
        catch (StorageException exception)
        {
            _logger.LogError(exception, "The learning profile could not be loaded");
            Message = StorageMessages.ProfileNotLoaded;
        }
    }

    /// <summary>The options that the user selected or requested stay.</summary>
    private void ApplyProfile(LearningProfile profile)
    {
        bool IsFree(Options option) => (_chosenOptions & option) == Options.None;

        _isApplyingProfile = true;
        try
        {
            if (IsFree(Options.Level))
            {
                SelectedLevel = profile.Level;
            }

            if (IsFree(Options.Topic))
            {
                SelectedTopic = Topics.FirstOrDefault(topic => topic.Id == profile.TopicId) ?? SelectedTopic;
            }

            if (IsFree(Options.Type))
            {
                SelectedType = Types.FirstOrDefault(item => item.Type == profile.ExerciseType) ?? SelectedType;
            }

            if (IsFree(Options.Count) && Counts.Contains(profile.ExerciseCount))
            {
                SelectedCount = profile.ExerciseCount;
            }

            if (IsFree(Options.TenseMode) && Enum.IsDefined(profile.TenseMode))
            {
                TenseModeIndex = (int)profile.TenseMode;
            }

            if (IsFree(Options.Tenses))
            {
                foreach (var option in AllTenseOptions)
                {
                    option.IsSelected = profile.SelectedTenses.Contains(option.Tense.Id);
                }
            }

            if (IsFree(Options.Instructions))
            {
                CustomInstructions = profile.CustomInstructions.Length > MaximumInstructionsLength
                    ? profile.CustomInstructions[..MaximumInstructionsLength]
                    : profile.CustomInstructions;
            }
        }
        finally
        {
            _isApplyingProfile = false;
        }
    }

    private LearningProfile CreateProfile() => new()
    {
        Level = SelectedLevel,
        TopicId = SelectedTopic.Id,
        ExerciseType = SelectedType.Type,
        ExerciseCount = SelectedCount,
        CustomInstructions = CustomInstructions,
        TenseMode = (TenseMode)TenseModeIndex,
        SelectedTenses = AllTenseOptions.Where(option => option.IsSelected).Select(option => option.Tense.Id).ToList()
    };

    /// <summary>Handles every error, because no caller waits for it.</summary>
    private async Task SaveInBackgroundAsync(Func<Task> save, string failureMessage, int generation)
    {
        try
        {
            await save();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Learning data could not be saved");

            // The message of a newer generation does not get an old failure.
            if (generation == _generation)
            {
                AddMessage(failureMessage);
            }
        }
    }

    private void AddMessage(string? text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            Message = Message.Length > 0 ? $"{Message} {text}" : text;
        }
    }

    [RelayCommand(CanExecute = nameof(CanGenerate), IncludeCancelCommand = true)]
    private async Task GenerateAsync(CancellationToken cancellationToken)
    {
        var generation = ++_generation;
        Message = string.Empty;
        if (!_isProfileRead)
        {
            await LoadProfileAsync();
        }

        var profile = CreateProfile();
        // Untouched options must not replace a stored profile that was not read.
        if (_isProfileRead)
        {
            // The command does not wait for saves, so a slow database does not keep it busy.
            _ = SaveInBackgroundAsync(
                () => _settingsStore.SaveLearningProfileAsync(profile, CancellationToken.None),
                StorageMessages.ProfileNotSaved,
                generation);
        }

        var count = SelectedCount;
        var tenses = GetRequestedTenses();
        // A smaller set than the pool does not use every tense.
        IReadOnlyList<GrammarTense> chosenTenses =
            TenseModeIndex == (int)TenseMode.Selected && count >= tenses.Count ? tenses : [];
        ProgressText = $"Ready: 0 of {count}";
        var progress = new Progress<int>(ready =>
        {
            // A late report of an older generation does not replace the current text.
            if (generation == _generation)
            {
                ProgressText = $"Ready: {ready} of {count}";
            }
        });
        try
        {
            var result = await _aiService.GenerateExercisesAsync(
                new ExerciseGenerationRequest
                {
                    Level = SelectedLevel,
                    Topic = SelectedTopic,
                    Type = SelectedType.Type,
                    Count = count,
                    CustomInstructions = CustomInstructions,
                    Tenses = tenses
                },
                cancellationToken,
                progress);

            Set.Show(result, AddMessage);
            var missing = chosenTenses.Except(result.Exercises.Select(exercise => exercise.Tense!)).ToList();
            // After a failure of the AI engine, a missing tense says nothing about the quality.
            if (result.Error is null && missing.Count > 0)
            {
                AddMessage(
                    $"No exercise in {string.Join(", ", missing.Select(tense => tense.Name))} passed the quality check.");
            }
        }
        catch (OperationCanceledException)
        {
            // The previous set stays on the page.
        }
        catch (ModelRuntimeException exception)
        {
            _logger.LogError(exception, "Exercises could not be generated");
            AddMessage(exception.Error == ModelRuntimeError.InvalidResponse
                ? "The model could not create good exercises. Try again, or select another topic or a larger model."
                : RuntimeMessages.GetError(exception.Error));
        }
    }
}
