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
    private readonly ILogger<ExerciseViewModel> _logger;

    public ExerciseViewModel(IAIService aiService, RuntimeViewModel runtime, ILogger<ExerciseViewModel> logger)
    {
        _aiService = aiService;
        _logger = logger;
        Runtime = runtime;
        runtime.StatusUpdated += (_, _) =>
        {
            OnPropertyChanged(nameof(NeedsModel));
            GenerateCommand.NotifyCanExecuteChanged();
        };
    }

    public RuntimeViewModel Runtime { get; }

    public bool NeedsModel => !Runtime.IsModelLoaded;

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

    [RelayCommand(CanExecute = nameof(CanGenerate), IncludeCancelCommand = true)]
    private async Task GenerateAsync(CancellationToken cancellationToken)
    {
        Message = string.Empty;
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
                .Select(exercise => new ExerciseItemViewModel(exercise, _aiService, OnEvaluated, _logger))
                .ToList();
            Current = Exercises[0];
            if (result.Exercises.Count < result.RequestedCount)
            {
                Message = $"Only {result.Exercises.Count} of {result.RequestedCount} exercises passed the quality check.";
            }
        }
        catch (OperationCanceledException)
        {
            // The previous set stays on the page.
        }
        catch (ModelRuntimeException exception)
        {
            _logger.LogError(exception, "Exercises could not be generated");
            Message = exception.Error == ModelRuntimeError.InvalidResponse
                ? "The model could not create good exercises. Try again, or select another topic or a larger model."
                : RuntimeMessages.GetError(exception.Error);
        }
    }

    [RelayCommand]
    private void Next()
    {
        Current?.CancelOperations();
        var next = CurrentIndex + 1;
        Current = next < Exercises.Count ? Exercises[next] : null;
    }

    private void OnEvaluated()
    {
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CompletedCount));
    }
}
