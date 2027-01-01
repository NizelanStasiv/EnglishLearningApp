namespace EnglishLearningApp.Infrastructure.Persistence;

internal static class MemorizationProgressQueries
{
    /// <summary>
    /// The rows whose key starts with the prefix. It compares a range instead of a pattern, so that no character of a
    /// key is a wildcard, and the primary key index is used.
    /// </summary>
    public static IQueryable<MemorizationProgressEntity> WithPrefix(
        this IQueryable<MemorizationProgressEntity> query, string prefix)
    {
        // The first text after all texts with this prefix.
        var end = prefix[..^1] + (char)(prefix[^1] + 1);
        return query.Where(progress =>
            string.Compare(progress.Key, prefix) >= 0 && string.Compare(progress.Key, end) < 0);
    }
}
