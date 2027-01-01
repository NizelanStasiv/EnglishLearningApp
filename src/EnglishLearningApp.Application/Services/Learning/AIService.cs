using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Services.Learning;

public sealed class AIService(
    ExerciseGenerator exerciseGenerator,
    AnswerEvaluator answerEvaluator,
    ExplanationGenerator explanationGenerator) : IAIService
{
    public Task<ExerciseGenerationResult> GenerateExercisesAsync(
        ExerciseGenerationRequest request, CancellationToken cancellationToken = default) =>
        exerciseGenerator.GenerateAsync(request, cancellationToken);

    public Task<AnswerEvaluationResult> EvaluateAnswerAsync(
        AnswerEvaluationRequest request, CancellationToken cancellationToken = default) =>
        answerEvaluator.EvaluateAsync(request, cancellationToken);

    public Task<ExplanationResult> ExplainMistakeAsync(
        ExplanationRequest request, CancellationToken cancellationToken = default) =>
        explanationGenerator.ExplainAsync(request, cancellationToken);
}
