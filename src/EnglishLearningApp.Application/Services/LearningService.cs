using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Services;

public sealed class LearningService(ILearningHistory history, TimeProvider timeProvider) : ILearningService
{
    public Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, CancellationToken cancellationToken) =>
        history.SaveExercisesAsync(exercises, cancellationToken);

    public async Task RecordAnswerAsync(
        Exercise exercise, string userAnswer, AnswerEvaluationResult evaluation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(userAnswer);
        ArgumentNullException.ThrowIfNull(evaluation);

        var attempt = new ExerciseAttempt
        {
            ExerciseId = exercise.Id,
            TopicId = exercise.Topic.Id,
            ExerciseType = exercise.Type,
            Difficulty = exercise.Difficulty,
            Question = exercise.Question,
            UserAnswer = userAnswer,
            CorrectedAnswer = evaluation.CorrectedAnswer,
            Verdict = evaluation.Verdict,
            Mistakes = evaluation.Mistakes,
            CompletedAt = timeProvider.GetUtcNow()
        };

        // No continuation on the UI thread: closing the window blocks that thread until the database is ready,
        // and the second save must still start.
        // The save of the generated set can have failed. Saving a stored exercise again changes nothing.
        await history.SaveExercisesAsync([exercise], cancellationToken).ConfigureAwait(false);
        await history.SaveAttemptAsync(attempt, cancellationToken).ConfigureAwait(false);
    }

    public async Task<LearningStatistics> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        var attempts = await history.GetAttemptsAsync(null, cancellationToken).ConfigureAwait(false);
        return LearningStatistics.Calculate(attempts, timeProvider.GetUtcNow(), timeProvider.LocalTimeZone);
    }
}
