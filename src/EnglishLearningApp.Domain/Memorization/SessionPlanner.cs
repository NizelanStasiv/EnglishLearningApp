namespace EnglishLearningApp.Domain.Memorization;

/// <param name="NextDueAt">The earliest due time of the items that are not due yet, or null.</param>
public sealed record MemorizationStatus(int DueCount, int NewCount, int ScheduledCount, DateTimeOffset? NextDueAt);

/// <summary>Selects the items of a session.</summary>
public static class SessionPlanner
{
    public static MemorizationStatus GetStatus(
        IReadOnlyList<MemorizationItem> items,
        IReadOnlyDictionary<string, ItemProgress> progress,
        DateTimeOffset now)
    {
        var known = items.Where(item => progress.ContainsKey(item.Key)).Select(item => progress[item.Key]).ToList();
        var scheduled = known.Where(item => !ReviewSchedule.IsDue(item, now)).ToList();
        return new MemorizationStatus(
            known.Count - scheduled.Count,
            items.Count - known.Count,
            scheduled.Count,
            scheduled.Count > 0 ? scheduled.Min(item => item.DueAt) : null);
    }

    /// <summary>Due items first, the oldest due time first, then new items. Empty when there is neither.</summary>
    public static IReadOnlyList<MemorizationItem> Select(
        IReadOnlyList<MemorizationItem> items,
        IReadOnlyDictionary<string, ItemProgress> progress,
        DateTimeOffset now,
        int limit,
        Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var mixed = Shuffle(items, random);
        var due = mixed
            .Where(item => progress.TryGetValue(item.Key, out var state) && ReviewSchedule.IsDue(state, now))
            .OrderBy(item => progress[item.Key].DueAt);
        var unseen = mixed.Where(item => !progress.ContainsKey(item.Key));
        return due.Concat(unseen).Take(limit).ToList();
    }

    /// <summary>Items for practice outside the schedule: new items and those that are due soonest.</summary>
    public static IReadOnlyList<MemorizationItem> SelectForPractice(
        IReadOnlyList<MemorizationItem> items,
        IReadOnlyDictionary<string, ItemProgress> progress,
        int limit,
        Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        return Shuffle(items, random)
            .OrderBy(item => progress.TryGetValue(item.Key, out var state) ? state.DueAt : DateTimeOffset.MinValue)
            .Take(limit)
            .ToList();
    }

    private static MemorizationItem[] Shuffle(IReadOnlyList<MemorizationItem> items, Random random)
    {
        var mixed = items.ToArray();
        random.Shuffle(mixed);
        return mixed;
    }
}
