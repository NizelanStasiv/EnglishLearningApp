using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>A generated set of exercises and the position of the user in it.</summary>
public partial class ExerciseSetViewModel(
    IAIService aiService,
    ILearningService learningService,
    ILogger logger) : ObservableObject
{
    private int _generation;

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

    /// <summary>Replaces the set and saves its exercises in the background.</summary>
    /// <param name="notify">Receives the messages that the setup of the set shows.</param>
    public void Show(ExerciseGenerationResult result, Action<string> notify)
    {
        Current?.CancelOperations();
        Exercises = result.Exercises
            .Select(exercise => new ExerciseItemViewModel(
                exercise, aiService, learningService, OnEvaluated, message => SaveMessage = message, logger))
            .ToList();
        Current = Exercises[0];
        SaveMessage = string.Empty;
        if (result.Exercises.Count < result.RequestedCount)
        {
            var counts = $"Only {result.Exercises.Count} of {result.RequestedCount} exercises";
            notify(result.Error is { } error and not ModelRuntimeError.InvalidResponse
                ? $"{counts} are ready. {RuntimeMessages.GetError(error)}"
                : $"{counts} passed the quality check.");
        }

        _ = SaveExercisesAsync(result.Exercises, ++_generation, notify);
    }

    /// <summary>Handles every error, because no caller waits for it.</summary>
    private async Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, int generation, Action<string> notify)
    {
        try
        {
            await learningService.SaveExercisesAsync(exercises, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The exercises could not be saved");

            // The message of a newer set does not get an old failure.
            if (generation == _generation)
            {
                notify(StorageMessages.ExercisesNotSaved);
            }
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

    private void OnEvaluated()
    {
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(CompletedCount));
    }
}
