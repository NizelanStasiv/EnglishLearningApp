using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Memorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed class MemorizationProgressStore(
    LearningDatabase database, ILogger<MemorizationProgressStore> logger) : IMemorizationProgressStore
{
    // SQLite limits the number of parameters of one query.
    private const int KeysPerQuery = 500;

    public Task<IReadOnlyList<ItemProgress>> GetAsync(
        IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var groups = keys.Distinct(StringComparer.Ordinal).Chunk(KeysPerQuery).ToList();
        return database.ExecuteAsync<IReadOnlyList<ItemProgress>>(
            async (context, token) =>
            {
                var result = new List<ItemProgress>();
                foreach (var group in groups)
                {
                    var entities = await context.MemorizationProgress.AsNoTracking()
                        .Where(progress => group.Contains(progress.Key))
                        .ToListAsync(token);
                    result.AddRange(entities.Select(ToProgress).OfType<ItemProgress>());
                }

                return result;
            },
            cancellationToken);
    }

    /// <summary>All progress, ordered by key. The data export needs it.</summary>
    public Task<IReadOnlyList<ItemProgress>> GetAllAsync(CancellationToken cancellationToken) =>
        database.ExecuteAsync<IReadOnlyList<ItemProgress>>(
            async (context, token) =>
            {
                var entities = await context.MemorizationProgress.AsNoTracking()
                    .OrderBy(progress => progress.Key)
                    .ToListAsync(token);
                return entities.Select(ToProgress).OfType<ItemProgress>().ToList();
            },
            cancellationToken);

    public Task SaveAsync(ItemProgress progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        return database.ExecuteAsync(
            async (context, token) =>
            {
                // The transaction takes the write lock before the read, so another instance cannot add the key between.
                await using var transaction = await context.Database.BeginTransactionAsync(token);
                var entity = await context.MemorizationProgress.FindAsync([progress.Key], token);
                if (entity is null)
                {
                    entity = new MemorizationProgressEntity { Key = progress.Key };
                    context.MemorizationProgress.Add(entity);
                }

                entity.Box = progress.Box;
                entity.DueAt = progress.DueAt;
                entity.LastReviewedAt = progress.LastReviewedAt;
                entity.CorrectCount = progress.CorrectCount;
                entity.WrongCount = progress.WrongCount;
                await context.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            },
            cancellationToken);
    }

    /// <summary>Returns null for a row that cannot be understood. The item is then new again.</summary>
    private ItemProgress? ToProgress(MemorizationProgressEntity entity)
    {
        if (entity.DueAt == LearningDbContext.UnreadableTime
            || entity.LastReviewedAt == LearningDbContext.UnreadableTime
            || entity.Box < 0
            || entity.Box > ReviewSchedule.MaximumBox)
        {
            // The key can contain a word of the user, so it is not logged.
            logger.LogWarning("A memorization progress row has an unreadable value and is skipped");
            return null;
        }

        return new ItemProgress(
            entity.Key, entity.Box, entity.DueAt, entity.LastReviewedAt, entity.CorrectCount, entity.WrongCount);
    }
}
