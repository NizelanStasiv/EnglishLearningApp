using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>Records what the user does and calculates statistics. Every method throws <see cref="StorageException"/> on failure.</summary>
public interface ILearningService
{
    Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, CancellationToken cancellationToken);

    /// <summary>Saves the exercise too, if it is not stored yet.</summary>
    Task RecordAnswerAsync(
        Exercise exercise, string userAnswer, AnswerEvaluationResult evaluation, CancellationToken cancellationToken);

    Task<LearningStatistics> GetStatisticsAsync(CancellationToken cancellationToken);
}
