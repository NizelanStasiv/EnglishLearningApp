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
    private readonly LearningProfile _initialProfile;
    private bool _isProfileRead;
    private string? _selectedModelId;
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
        _initialProfile = CreateProfile();
        runtime.StatusUpdated += (_, _) =>
        {
            OnPropertyChanged(nameof(NeedsModel));
            OnPropertyChanged(nameof(CanRunSelectedModel));
            GenerateCommand.NotifyCanExecuteChanged();
            if (runtime.LastReadyModelId is { } id && id != _selectedModelId)
            {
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

            // The choices that the user made stay.
            if (profile is null || CreateProfile() != _initialProfile)
            {
                return;
            }

            SelectedLevel = profile.Level;
            SelectedTopic = Topics.FirstOrDefault(topic => topic.Id == profile.TopicId) ?? SelectedTopic;
            SelectedType = ExerciseDefinition.Get(profile.ExerciseType);
            SelectedCount = Counts.Contains(profile.ExerciseCount) ? profile.ExerciseCount : SelectedCount;
            CustomInstructions = profile.CustomInstructions.Length > MaximumInstructionsLength
                ? profile.CustomInstructions[..MaximumInstructionsLength]
                : profile.CustomInstructions;
        }
        catch (StorageException exception)
        {
            _logger.LogError(exception, "The learning profile could not be loaded");
            Message = StorageMessages.ProfileNotLoaded;
        }
    }

    private async Task LoadSelectedModelAsync()
    {
        try
        {
            // The model that was ready last is newer than the stored one, which can still be saving.
            var id = Runtime.LastReadyModelId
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

            // A model that became ready during this load has its own load.
            if (id != (Runtime.LastReadyModelId ?? id))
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
        var profile = CreateProfile();
        // Untouched options must not replace a stored profile that was not read yet.
        if (_isProfileRead || profile != _initialProfile)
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
