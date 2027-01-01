using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Memorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed class WordListStore(LearningDatabase database, ILogger<WordListStore> logger) : IWordListStore
{
    public Task<IReadOnlyList<WordList>> GetAllAsync(CancellationToken cancellationToken) =>
        database.ExecuteAsync<IReadOnlyList<WordList>>(
            async (context, token) =>
            {
                var entities = await context.WordLists.AsNoTracking()
                    .Include(list => list.Items)
                    .ToListAsync(token);
                // SQLite orders text by its bytes, which puts "b" after "Z".
                return entities.Select(ToWordList)
                    .OrderBy(list => list.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(list => list.Id)
                    .ToList();
            },
            cancellationToken);

    public Task<WordList?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            async (context, token) =>
            {
                var entity = await context.WordLists.AsNoTracking()
                    .Include(list => list.Items)
                    .SingleOrDefaultAsync(list => list.Id == id, token);
                return entity is null ? null : ToWordList(entity);
            },
            cancellationToken);

    public Task SaveAsync(WordList list, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(list);

        // Copied here, so that a later change of the caller's collection has no effect.
        var id = list.Id;
        var name = list.Name;
        var items = list.Items
            .Select((entry, position) => new WordListItemEntity
            {
                ListId = id,
                Position = position,
                English = entry.English,
                Translation = entry.Translation
            })
            .ToList();
        var keys = items.Select(item => WordList.GetItemKey(id, item.English)).ToList();

        return database.ExecuteAsync(
            async (context, token) =>
            {
                // The transaction takes the write lock before the read, so another instance cannot write between.
                await using var transaction = await context.Database.BeginTransactionAsync(token);
                await context.Set<WordListItemEntity>().Where(item => item.ListId == id).ExecuteDeleteAsync(token);
                var entity = await context.WordLists.FindAsync([id], token);
                if (entity is null)
                {
                    entity = new WordListEntity { Id = id };
                    context.WordLists.Add(entity);
                }

                entity.Name = name;
                context.AddRange(items);
                await context.SaveChangesAsync(token);
                await context.MemorizationProgress
                    .WithPrefix(WordList.GetKeyPrefix(id))
                    .Where(progress => !keys.Contains(progress.Key))
                    .ExecuteDeleteAsync(token);
                await transaction.CommitAsync(token);
            },
            cancellationToken);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            async (context, token) =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync(token);
                // The database deletes the items with their list.
                await context.WordLists.Where(list => list.Id == id).ExecuteDeleteAsync(token);
                await context.MemorizationProgress
                    .WithPrefix(WordList.GetKeyPrefix(id))
                    .ExecuteDeleteAsync(token);
                await transaction.CommitAsync(token);
            },
            cancellationToken);

    private WordList ToWordList(WordListEntity entity)
    {
        var items = new List<WordEntry>();
        foreach (var item in entity.Items.OrderBy(item => item.Position))
        {
            if (string.IsNullOrWhiteSpace(item.English))
            {
                logger.LogWarning("A word of list {ListId} is empty and is skipped", entity.Id);
                continue;
            }

            items.Add(new WordEntry(item.English, item.Translation));
        }

        return new WordList { Id = entity.Id, Name = entity.Name, Items = items };
    }
}
