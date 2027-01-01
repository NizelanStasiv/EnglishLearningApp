using System.Text.Json;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed class LearningHistory(LearningDatabase database, ILogger<LearningHistory> logger) : ILearningHistory
{
    public Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exercises);
        var entities = exercises.DistinctBy(exercise => exercise.Id).Select(ToEntity).ToList();
        return database.ExecuteAsync(
            async (context, token) =>
            {
                var ids = entities.Select(entity => entity.Id).ToList();
                var stored = await context.Exercises
                    .Where(exercise => ids.Contains(exercise.Id))
                    .Select(exercise => exercise.Id)
                    .ToListAsync(token);
                context.Exercises.AddRange(entities.Where(entity => !stored.Contains(entity.Id)));
                await context.SaveChangesAsync(token);
            },
            cancellationToken);
    }

    public Task SaveAttemptAsync(ExerciseAttempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var entity = ToEntity(attempt);
        return database.ExecuteAsync(
            async (context, token) =>
            {
                if (!await context.Exercises.AnyAsync(exercise => exercise.Id == attempt.ExerciseId, token))
                {
                    logger.LogError(
                        "Attempt {AttemptId} refers to exercise {ExerciseId}, which is not stored",
                        attempt.Id, attempt.ExerciseId);
                    throw new StorageException(
                        StorageError.ExerciseNotStored, "The exercise of this answer is not saved.");
                }

                // One call saves the attempt and its mistakes in one transaction.
                context.Attempts.Add(entity);
                await context.SaveChangesAsync(token);
            },
            cancellationToken);
    }

    public Task<IReadOnlyList<ExerciseAttempt>> GetAttemptsAsync(
        DateTimeOffset? since, CancellationToken cancellationToken) =>
        database.ExecuteAsync<IReadOnlyList<ExerciseAttempt>>(
            async (context, token) =>
            {
                var query = context.Attempts.AsNoTracking();
                if (since is { } start)
                {
                    query = query.Where(attempt => attempt.CompletedAt >= start);
                }

                var entities = await query
                    .Include(attempt => attempt.Exercise)
                    .Include(attempt => attempt.Mistakes)
                    .OrderByDescending(attempt => attempt.CompletedAt)
                    .ThenBy(attempt => attempt.Id)
                    .ToListAsync(token);
                return entities.Select(ToAttempt).OfType<ExerciseAttempt>().ToList();
            },
            cancellationToken);

    public Task ClearAsync(CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            async (context, token) =>
            {
                // Disposing the transaction without a commit undoes all deletions.
                await using var transaction = await context.Database.BeginTransactionAsync(token);
                await context.Set<AttemptMistakeEntity>().ExecuteDeleteAsync(token);
                var attempts = await context.Attempts.ExecuteDeleteAsync(token);
                var exercises = await context.Exercises.ExecuteDeleteAsync(token);
                var memorized = await context.MemorizationProgress.ExecuteDeleteAsync(token);
                await transaction.CommitAsync(token);
                logger.LogInformation(
                    "Cleared the history: {Attempts} attempts, {Exercises} exercises, {Memorized} memorized items",
                    attempts, exercises, memorized);
            },
            cancellationToken);

    private static ExerciseEntity ToEntity(Exercise exercise) => new()
    {
        Id = exercise.Id,
        TopicId = exercise.Topic.Id,
        Type = exercise.Type.ToString(),
        Difficulty = exercise.Difficulty.ToString(),
        Question = exercise.Question,
        ExpectedAnswer = exercise.ExpectedAnswer,
        Explanation = exercise.Explanation,
        ChoicesJson = JsonSerializer.Serialize(exercise.Choices),
        TagsJson = JsonSerializer.Serialize(exercise.Tags)
    };

    private static ExerciseAttemptEntity ToEntity(ExerciseAttempt attempt) => new()
    {
        Id = attempt.Id,
        ExerciseId = attempt.ExerciseId,
        UserAnswer = attempt.UserAnswer,
        CorrectedAnswer = attempt.CorrectedAnswer,
        Verdict = attempt.Verdict.ToString(),
        CompletedAt = attempt.CompletedAt,
        Mistakes = attempt.Mistakes
            .Select((mistake, position) => new AttemptMistakeEntity
            {
                AttemptId = attempt.Id,
                Position = position,
                Kind = mistake.Kind.ToString(),
                Actual = mistake.Actual,
                Expected = mistake.Expected,
                Comment = mistake.Comment
            })
            .ToList()
    };

    /// <summary>Returns null for a row that this version of the application cannot understand.</summary>
    private ExerciseAttempt? ToAttempt(ExerciseAttemptEntity entity)
    {
        var exercise = entity.Exercise!;
        if (entity.CompletedAt == LearningDbContext.UnreadableTime
            || !StoredEnum.TryParse(exercise.Type, out ExerciseType type)
            || !StoredEnum.TryParse(exercise.Difficulty, out DifficultyLevel difficulty)
            || !StoredEnum.TryParse(entity.Verdict, out AnswerVerdict verdict))
        {
            logger.LogWarning("Attempt {AttemptId} has an unknown value and is skipped", entity.Id);
            return null;
        }

        var mistakes = new List<AnswerMistake>();
        foreach (var mistake in entity.Mistakes.OrderBy(mistake => mistake.Position))
        {
            if (StoredEnum.TryParse(mistake.Kind, out MistakeKind kind))
            {
                mistakes.Add(new AnswerMistake(kind, mistake.Actual, mistake.Expected, mistake.Comment));
            }
            else
            {
                logger.LogWarning("A mistake of attempt {AttemptId} has an unknown kind and is skipped", entity.Id);
            }
        }

        return new ExerciseAttempt
        {
            Id = entity.Id,
            ExerciseId = entity.ExerciseId,
            TopicId = exercise.TopicId,
            ExerciseType = type,
            Difficulty = difficulty,
            Question = exercise.Question,
            UserAnswer = entity.UserAnswer,
            CorrectedAnswer = entity.CorrectedAnswer,
            Verdict = verdict,
            Mistakes = mistakes,
            CompletedAt = entity.CompletedAt
        };
    }
}
