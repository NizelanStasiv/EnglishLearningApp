using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>Stored exercises and answers. Every method throws <see cref="StorageException"/> on failure.</summary>
public interface ILearningHistory
{
    /// <summary>Exercises that are already stored stay unchanged.</summary>
    Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, CancellationToken cancellationToken);

    /// <summary>
    /// The exercise of the attempt must be stored. Its topic, type, difficulty and question are read from the
    /// stored exercise, not from the attempt.
    /// </summary>
    Task SaveAttemptAsync(ExerciseAttempt attempt, CancellationToken cancellationToken);

    /// <summary>Returns the newest attempts first. A null <paramref name="since"/> returns all attempts.</summary>
    Task<IReadOnlyList<ExerciseAttempt>> GetAttemptsAsync(
        DateTimeOffset? since, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes all answers, their mistakes, all stored exercises and all memorization progress
    /// (<see cref="IMemorizationProgressStore"/>). It deletes all of them or, on failure, nothing. The learning
    /// profile, the user settings and the word lists stay.
    /// </summary>
    Task ClearAsync(CancellationToken cancellationToken);
}
