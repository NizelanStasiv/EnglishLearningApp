using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Exercise setup and the current set of exercises. One instance keeps the set between page changes.</summary>
public partial class ExerciseViewModel : ObservableObject
{
    private readonly IAIService _aiService;
    private readonly ILearningService _learningService;
    private readonly ISettingsStore _settingsStore;
    private readonly IModelManager _modelManager;
    private readonly IModelCatalog _modelCatalog;
    private readonly IModelRuntimeManager _runtimeManager;
    private readonly ILogger<ExerciseViewModel> _logger;
    [Flags]
    private enum Options
    {
        None = 0,
        Level = 1,
        Topic = 2,
        Type = 4,
        Count = 8,
        Instructions = 16
    }

    private bool _isProfileRead;
    private bool _isApplyingProfile;
    private Options _chosenOptions; // A stored profile does not replace these.
    private string? _selectedModelId;
    private string? _seenModelId;
    private int _generation;

    public ExerciseViewModel(
        IAIService aiService,
        ILearningService learningService,
        ISettingsStore settingsStore,
        IModelManager modelManager,
        IModelCatalog modelCatalog,
        IModelRuntimeManager runtimeManager,
        RuntimeViewModel runtime,
        ILogger<ExerciseViewModel> logger)
    {
        _aiService = aiService;
        _learningService = learningService;
        _settingsStore = settingsStore;
        _modelManager = modelManager;
        _modelCatalog = modelCatalog;
        _runtimeManager = runtimeManager;
        _logger = logger;
        Runtime = runtime;
        runtime.StatusUpdated += (_, _) =>
        {
            OnPropertyChanged(nameof(NeedsModel));
            OnPropertyChanged(nameof(CanRunSelectedModel));
            GenerateCommand.NotifyCanExecuteChanged();
            if (runtime.LastReadyModelId != _seenModelId)
            {
                _seenModelId = runtime.LastReadyModelId;
                // It handles every error.
                _ = LoadSelectedModelAsync();
            }
        };
    }

    public RuntimeViewModel Runtime { get; }

    public bool NeedsModel => !Runtime.IsModelLoaded;

    /// <summary>Button text for the selected model, or an empty string if that model is not installed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRunSelectedModel))]
    public partial string RunModelText { get; private set; } = string.Empty;

    public bool CanRunSelectedModel => NeedsModel && !Runtime.IsBusy && RunModelText.Length > 0;

    public IReadOnlyList<DifficultyLevel> Levels { get; } = Enum.GetValues<DifficultyLevel>();
    public IReadOnlyList<GrammarTopic> Topics { get; } = GrammarTopic.All;
    public IReadOnlyList<ExerciseDefinition> Types { get; } = [.. ExerciseDefinition.All];
    public IReadOnlyList<int> Counts { get; } = [3, 5, ExerciseGenerationRequest.MaximumCount];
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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    /// <summary>On the page and not in the item, because a save can fail after the user left the exercise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSaveMessage))]
    public partial string SaveMessage { get; private set; } = string.Empty;

    public bool HasSaveMessage => SaveMessage.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExercises), nameof(ExerciseCount))]
    public partial IReadOnlyList<ExerciseItemViewModel> Exercises { get; private set; } = [];

    public bool HasExercises => Exercises.Count > 0;
    public int ExerciseCount => Exercises.Count;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgressText), nameof(CompletedCount), nameof(NextText), nameof(HasCurrent))]
    public partial ExerciseItemViewModel? Current { get; private set; }

    public bool HasCurrent => Current is not null;

    public int CompletedCount => Exercises.Count(item => item.IsEvaluated);

    public string ProgressText => Current is null
        ? $"Finished: {CorrectCount} of {Exercises.Count} correct"
        : $"Exercise {CurrentIndex + 1} of {Exercises.Count} · {CorrectCount} correct";

    public string NextText => CurrentIndex == Exercises.Count - 1 ? "Finish" : "Next";

    private int CurrentIndex => Current is null ? Exercises.Count : Exercises.ToList().IndexOf(Current);

    private int CorrectCount => Exercises.Count(item => item.Evaluation?.Verdict.IsCorrect() == true);

    partial void OnSelectedLevelChanged(DifficultyLevel value) => MarkChosen(Options.Level);

    partial void OnSelectedTopicChanged(GrammarTopic value) => MarkChosen(Options.Topic);

    partial void OnSelectedTypeChanged(ExerciseDefinition value) => MarkChosen(Options.Type);

    partial void OnSelectedCountChanged(int value) => MarkChosen(Options.Count);

    partial void OnCustomInstructionsChanged(string value) => MarkChosen(Options.Instructions);

    private void MarkChosen(Options option)
    {
        if (!_isApplyingProfile)
        {
            _chosenOptions |= option;
        }
    }

    private bool CanGenerate() => Runtime.Status.State == RuntimeState.Ready;

    /// <summary>Called each time the page is shown.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        // A failed load runs again at the next visit of the page.
        if (!_isProfileRead)
        {
            await LoadProfileAsync();
        }

        await LoadSelectedModelAsync();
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
        SelectedType = type is { } value ? ExerciseDefinition.Get(value) : SelectedType;
        SelectedCount = count is { } number && Counts.Contains(number) ? number : SelectedCount;
    }

    [RelayCommand]
    private async Task RunSelectedModelAsync()
    {
        if (_selectedModelId is not { } modelId)
        {
            return;
        }

        Message = string.Empty;
        AddMessage(await _runtimeManager.TryStartAsync(modelId));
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
                SelectedType = ExerciseDefinition.Get(profile.ExerciseType);
            }

            if (IsFree(Options.Count) && Counts.Contains(profile.ExerciseCount))
            {
                SelectedCount = profile.ExerciseCount;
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

    private async Task LoadSelectedModelAsync()
    {
        try
        {
            // The model that was ready last is newer than the stored one, which can still be saving.
            var chosenId = Runtime.LastReadyModelId;
            var id = chosenId
                ?? (await _settingsStore.GetUserSettingsAsync(CancellationToken.None)).SelectedModelId;
            var text = string.Empty;
            if (id is not null && await _modelManager.IsModelInstalledAsync(id))
            {
                var models = await _modelCatalog.GetModelsAsync();
                if (models.FirstOrDefault(model => model.ModelId == id) is { } model)
                {
                    text = $"Run {model.DisplayName}";
                }
            }

            // A choice that changed during this load has its own load.
            if (chosenId != Runtime.LastReadyModelId)
            {
                return;
            }

            _selectedModelId = id;
            RunModelText = text;
        }
        catch (Exception exception)
        {
            // Only the shortcut is missing. The user can still run a model on the AI Models page.
            _logger.LogError(exception, "The selected model could not be read");
            RunModelText = string.Empty;
        }
    }

    private LearningProfile CreateProfile() => new()
    {
        Level = SelectedLevel,
        TopicId = SelectedTopic.Id,
        ExerciseType = SelectedType.Type,
        ExerciseCount = SelectedCount,
        CustomInstructions = CustomInstructions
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

        try
        {
            var result = await _aiService.GenerateExercisesAsync(
                new ExerciseGenerationRequest
                {
                    Level = SelectedLevel,
                    Topic = SelectedTopic,
                    Type = SelectedType.Type,
                    Count = SelectedCount,
                    CustomInstructions = CustomInstructions
                },
                cancellationToken);

            Current?.CancelOperations();
            Exercises = result.Exercises
                .Select(exercise => new ExerciseItemViewModel(
                    exercise, _aiService, _learningService, OnEvaluated, OnSaveFailed, _logger))
                .ToList();
            Current = Exercises[0];
            SaveMessage = string.Empty;
            if (result.Exercises.Count < result.RequestedCount)
            {
                AddMessage($"Only {result.Exercises.Count} of {result.RequestedCount} exercises passed the quality check.");
            }

            _ = SaveInBackgroundAsync(
                () => _learningService.SaveExercisesAsync(result.Exercises, CancellationToken.None),
                StorageMessages.ExercisesNotSaved,
                generation);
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

    [RelayCommand]
    private void Next()
    {
        Current?.CancelOperations();
        SaveMessage = string.Empty;
        var next = CurrentIndex + 1;
        Current = next < Exercises.Count ? Exercises[next] : null;
    }

    private void OnSaveFailed(string message) => SaveMessage = message;

    private void OnEvaluated()
    {
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CompletedCount));
    }
}
