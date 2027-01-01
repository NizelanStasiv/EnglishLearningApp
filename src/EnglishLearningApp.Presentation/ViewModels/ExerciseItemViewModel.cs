using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>One exercise with the answer of the user, its evaluation and the explanation.</summary>
public partial class ExerciseItemViewModel(
    Exercise exercise,
    IAIService aiService,
    ILearningService learningService,
    Action evaluated,
    Action<string> saveFailed,
    ILogger logger) : ObservableObject
{
    public string TypeName { get; } = ExerciseDefinition.Get(exercise.Type).Name;
    public string Details { get; } = $"{exercise.Topic.Name} · {exercise.Difficulty}";
    public string Instruction { get; } = ExerciseDefinition.Get(exercise.Type).Instruction;
    public string Question => exercise.Question;
    /// <summary>The page shows it only after the answer.</summary>
    public string TenseText => exercise.Tense is { } tense ? $"Tense: {tense.Name}" : string.Empty;
    public bool HasTense => exercise.Tense is not null;
    public IReadOnlyList<string> Choices => exercise.Choices;
    public bool HasChoices => exercise.Choices.Count > 0;
    public bool HasTextInput => !HasChoices;

    /// <summary>Selected choice or typed text.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand))]
    public partial string Answer { get; set; } = string.Empty;

    /// <summary>ListView accepts null, but not an empty string, when nothing is selected.</summary>
    public object? SelectedChoice
    {
        get => Answer.Length > 0 ? Answer : null;
        set => Answer = value as string ?? string.Empty;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEvaluated), nameof(CanEdit), nameof(IsCorrect), nameof(IsWrong), nameof(VerdictText),
        nameof(CorrectedAnswer), nameof(Mistakes), nameof(SourceText), nameof(HasSourceText), nameof(CanExplain))]
    [NotifyCanExecuteChangedFor(nameof(SubmitCommand), nameof(ExplainCommand))]
    public partial AnswerEvaluationResult? Evaluation { get; private set; }

    public bool IsEvaluated => Evaluation is not null;
    public bool CanEdit => !IsEvaluated;
    public bool IsCorrect => Evaluation?.Verdict.IsCorrect() == true;
    public bool IsWrong => IsEvaluated && !IsCorrect;
    public string VerdictText => Evaluation is null ? string.Empty : EvaluationMessages.GetVerdict(Evaluation.Verdict);
    public string CorrectedAnswer => Evaluation?.CorrectedAnswer ?? string.Empty;
    public IReadOnlyList<string> Mistakes => Evaluation?.Mistakes.Select(EvaluationMessages.GetMistake).ToList() ?? [];
    public string SourceText => Evaluation is null ? string.Empty : EvaluationMessages.GetSource(Evaluation.Source);
    public bool HasSourceText => SourceText.Length > 0;
    public string ShortExplanation => exercise.Explanation;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExplanation), nameof(CanExplain), nameof(ExamplesText))]
    public partial ExplanationResult? Explanation { get; private set; }

    public bool HasExplanation => Explanation is not null;
    public bool CanExplain => IsWrong && !HasExplanation;
    public string ExamplesText => Explanation is null ? string.Empty : string.Join('\n', Explanation.AdditionalExamples);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    public void CancelOperations()
    {
        SubmitCommand.Cancel();
        ExplainCommand.Cancel();
    }

    private bool CanSubmit() => !IsEvaluated && !string.IsNullOrWhiteSpace(Answer);

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private Task SubmitAsync(CancellationToken cancellationToken) => RunAsync(async () =>
    {
        // The text box stays enabled during the evaluation, so the history gets the evaluated text.
        var answer = Answer;
        var evaluation = await aiService.EvaluateAnswerAsync(
            new AnswerEvaluationRequest(exercise, answer), cancellationToken);
        Evaluation = evaluation;
        evaluated();
        await SaveAttemptAsync(answer, evaluation);
    });

    [RelayCommand(CanExecute = nameof(CanExplain))]
    private Task ExplainAsync(CancellationToken cancellationToken) => RunAsync(async () =>
        Explanation = await aiService.ExplainMistakeAsync(
            new ExplanationRequest(exercise, Answer, Evaluation!), cancellationToken));

    private async Task SaveAttemptAsync(string answer, AnswerEvaluationResult evaluation)
    {
        try
        {
            // Not cancellable: an evaluated answer stays in the history when the user goes to another exercise.
            await learningService.RecordAnswerAsync(exercise, answer, evaluation, CancellationToken.None);
        }
        catch (StorageException exception)
        {
            logger.LogError(exception, "The answer could not be saved");
            saveFailed(StorageMessages.GetAnswerError(exception.Error));
        }
    }

    private async Task RunAsync(Func<Task> operation)
    {
        Message = string.Empty;
        try
        {
            await operation();
        }
        catch (OperationCanceledException)
        {
            // The user went to another exercise.
        }
        catch (ModelRuntimeException exception)
        {
            logger.LogError(exception, "The AI operation failed");
            Message = RuntimeMessages.GetError(exception.Error);
        }
    }
}
