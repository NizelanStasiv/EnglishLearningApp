using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Services.Memorization;

public sealed class MemorizationService(
    IMemorizationProgressStore store, TimeProvider timeProvider, Random random) : IMemorizationService
{
    public async Task<MemorizationStatus> GetStatusAsync(
        IReadOnlyList<MemorizationItem> items, CancellationToken cancellationToken)
    {
        var progress = await ReadAsync(items, cancellationToken).ConfigureAwait(false);
        return SessionPlanner.GetStatus(items, progress, timeProvider.GetUtcNow());
    }

    public async Task<MemorizationStart> StartAsync(
        IReadOnlyList<MemorizationItem> items, int limit, bool isPractice, CancellationToken cancellationToken)
    {
        var progress = await ReadAsync(items, cancellationToken).ConfigureAwait(false);
        var now = timeProvider.GetUtcNow();
        var selected = isPractice
            ? SessionPlanner.SelectForPractice(items, progress, limit, random)
            : SessionPlanner.Select(items, progress, now, limit, random);
        return new MemorizationStart(
            selected.Count > 0 ? new MemorizationSession(selected, progress, timeProvider) : null,
            SessionPlanner.GetStatus(items, progress, now));
    }

    public Task SaveAsync(ItemProgress progress, CancellationToken cancellationToken) =>
        store.SaveAsync(progress, cancellationToken);

    private async Task<Dictionary<string, ItemProgress>> ReadAsync(
        IReadOnlyList<MemorizationItem> items, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        var keys = items.Select(item => item.Key).ToList();
        var progress = await store.GetAsync(keys, cancellationToken).ConfigureAwait(false);
        return progress.ToDictionary(item => item.Key);
    }
}
