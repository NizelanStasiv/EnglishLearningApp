using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>
/// AI operations for learning. Every result is validated. A failure throws <see cref="ModelRuntimeException"/>.
/// </summary>
public interface IAIService
{
    /// <param name="progress">Receives the number of accepted exercises during the generation.</param>
    Task<ExerciseGenerationResult> GenerateExercisesAsync(
        ExerciseGenerationRequest request,
        CancellationToken cancellationToken = default,
        IProgress<int>? progress = null);

    Task<AnswerEvaluationResult> EvaluateAnswerAsync(
        AnswerEvaluationRequest request,
        CancellationToken cancellationToken = default);

    Task<ExplanationResult> ExplainMistakeAsync(
        ExplanationRequest request,
        CancellationToken cancellationToken = default);
}
