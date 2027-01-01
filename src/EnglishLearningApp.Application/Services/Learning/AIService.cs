using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Application.Services.Learning;

public sealed class AIService(
    ExerciseGenerator exerciseGenerator,
    AnswerEvaluator answerEvaluator,
    ExplanationGenerator explanationGenerator,
    ISettingsStore settingsStore,
    ILogger<AIService> logger) : IAIService
{
    public async Task<ExerciseGenerationResult> GenerateExercisesAsync(
        ExerciseGenerationRequest request,
        CancellationToken cancellationToken = default,
        IProgress<int>? progress = null)
    {
        var language = await GetLanguageAsync(cancellationToken).ConfigureAwait(false);
        return await exerciseGenerator.GenerateAsync(request, language, cancellationToken, progress).ConfigureAwait(false);
    }

    public async Task<AnswerEvaluationResult> EvaluateAnswerAsync(
        AnswerEvaluationRequest request, CancellationToken cancellationToken = default)
    {
        var language = await GetLanguageAsync(cancellationToken).ConfigureAwait(false);
        return await answerEvaluator.EvaluateAsync(request, language, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ExplanationResult> ExplainMistakeAsync(
        ExplanationRequest request, CancellationToken cancellationToken = default)
    {
        var language = await GetLanguageAsync(cancellationToken).ConfigureAwait(false);
        return await explanationGenerator.ExplainAsync(request, language, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Read for each operation, so a change in the settings applies at once.</summary>
    private async Task<ExplanationLanguage> GetLanguageAsync(CancellationToken cancellationToken)
    {
        try
        {
            var settings = await settingsStore.GetUserSettingsAsync(cancellationToken).ConfigureAwait(false);
            return settings.ExplanationLanguage;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A database failure must not stop the exercises.
            logger.LogError(exception, "The settings could not be read, so the default explanation language applies");
            return new UserSettings().ExplanationLanguage;
        }
    }
}
