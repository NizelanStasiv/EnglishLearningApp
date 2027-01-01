using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface IAIService
{
    Task<ExerciseGenerationResult> GenerateExercisesAsync(
        ExerciseGenerationRequest request,
        CancellationToken cancellationToken = default);

    Task<AnswerEvaluationResult> EvaluateAnswerAsync(
        AnswerEvaluationRequest request,
        CancellationToken cancellationToken = default);

    Task<ExplanationResult> ExplainMistakeAsync(
        ExplanationRequest request,
        CancellationToken cancellationToken = default);
}
