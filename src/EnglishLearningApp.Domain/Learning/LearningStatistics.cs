using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

public sealed record AnswerCount(int Completed, int Correct)
{
    /// <summary>Share of correct answers from 0 to 1. It is 0 when there are no answers.</summary>
    public double CorrectShare => Completed == 0 ? 0 : (double)Correct / Completed;
}

/// <summary>Learning progress in one topic.</summary>
public sealed record TopicResult(string TopicId, int Completed, int Correct);

/// <param name="Count">Number of attempts with this mistake.</param>
public sealed record RepeatedMistake(string TopicId, MistakeKind Kind, int Count, DateTimeOffset LastOccurredAt);

/// <summary>Statistics that are calculated from the answer history. They are not stored.</summary>
public sealed record LearningStatistics
{
    public const int MinimumRepeatCount = 2;
    public const int MaximumRepeatedMistakes = 5;
    public const int MaximumRecentAttempts = 5;

    /// <summary>Answers of the current calendar day in the time zone of the user.</summary>
    public required AnswerCount Today { get; init; }

    public required AnswerCount Total { get; init; }

    /// <summary>The topics with the most answers are first.</summary>
    public required IReadOnlyList<TopicResult> Topics { get; init; }

    /// <summary>The most frequent mistakes are first.</summary>
    public required IReadOnlyList<RepeatedMistake> RepeatedMistakes { get; init; }

    /// <summary>Topic status and recommendations of every difficulty level.</summary>
    public required IReadOnlyList<LevelProgress> Levels { get; init; }

    /// <summary>The newest answers are first.</summary>
    public required IReadOnlyList<ExerciseAttempt> RecentAttempts { get; init; }

    public LevelProgress GetLevel(DifficultyLevel level) => Levels.Single(progress => progress.Level == level);

    public static LearningStatistics Calculate(
        IReadOnlyList<ExerciseAttempt> attempts, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(attempts);
        ArgumentNullException.ThrowIfNull(timeZone);

        var today = GetDay(now, timeZone);
        return new LearningStatistics
        {
            Today = Count(attempts.Where(attempt => GetDay(attempt.CompletedAt, timeZone) == today)),
            Total = Count(attempts),
            Topics = attempts
                .GroupBy(attempt => attempt.TopicId)
                .Select(group =>
                {
                    var count = Count(group);
                    return new TopicResult(group.Key, count.Completed, count.Correct);
                })
                .OrderByDescending(topic => topic.Completed)
                .ThenBy(topic => topic.TopicId, StringComparer.Ordinal)
                .ToList(),
            RepeatedMistakes = FindRepeatedMistakes(attempts).Take(MaximumRepeatedMistakes).ToList(),
            Levels = Enum.GetValues<DifficultyLevel>()
                .Select(level => LevelProgress.Calculate(attempts, level))
                .ToList(),
            RecentAttempts = attempts
                .OrderByDescending(attempt => attempt.CompletedAt)
                .Take(MaximumRecentAttempts)
                .ToList()
        };
    }

    private static DateTime GetDay(DateTimeOffset time, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTime(time, timeZone).Date;

    private static AnswerCount Count(IEnumerable<ExerciseAttempt> attempts)
    {
        var completed = 0;
        var correct = 0;
        foreach (var attempt in attempts)
        {
            completed++;
            if (attempt.Verdict.IsCorrect())
            {
                correct++;
            }
        }

        return new AnswerCount(completed, correct);
    }

    internal static IEnumerable<RepeatedMistake> FindRepeatedMistakes(IReadOnlyList<ExerciseAttempt> attempts) =>
        attempts
            // Equal mistakes in one attempt count once.
            .SelectMany(attempt => attempt.Mistakes
                .Select(mistake => mistake.Kind)
                .Distinct()
                .Select(kind => (attempt.TopicId, Kind: kind, attempt.CompletedAt)))
            .GroupBy(mistake => (mistake.TopicId, mistake.Kind))
            .Where(group => group.Count() >= MinimumRepeatCount)
            .Select(group => new RepeatedMistake(
                group.Key.TopicId, group.Key.Kind, group.Count(), group.Max(mistake => mistake.CompletedAt)))
            .OrderByDescending(mistake => mistake.Count)
            .ThenByDescending(mistake => mistake.LastOccurredAt)
            .ThenBy(mistake => mistake.TopicId, StringComparer.Ordinal)
            .ThenBy(mistake => mistake.Kind);
}
