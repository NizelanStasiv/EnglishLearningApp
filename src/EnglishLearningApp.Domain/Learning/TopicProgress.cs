using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

public enum TopicStatus
{
    NotStarted,
    InProgress,
    Completed
}

/// <summary>Progress in one topic at one difficulty level.</summary>
public sealed record TopicProgress(string TopicId, TopicStatus Status, int Completed, int Correct)
{
    /// <summary>A completed topic needs at least this number of answers.</summary>
    public const int MinimumAnswersForCompletion = 10;

    /// <summary>Number of the newest answers that decide the completion.</summary>
    public const int RecentAnswerCount = 10;

    /// <summary>A completed topic needs at least this number of correct answers among the newest ones.</summary>
    public const int MinimumRecentCorrect = 8;
}

public enum RecommendationReason
{
    RepeatedMistakes,
    LowScore,
    NotStarted
}

public sealed record ActivityRecommendation(GrammarTopic Topic, RecommendationReason Reason);

/// <param name="Topics">All catalog topics in catalog order.</param>
/// <param name="Recommendations">The most useful activities are first.</param>
public sealed record LevelProgress(
    DifficultyLevel Level,
    IReadOnlyList<TopicProgress> Topics,
    IReadOnlyList<ActivityRecommendation> Recommendations)
{
    public const int MaximumRecommendations = 3;

    /// <summary>Uses only the attempts of this level. Topics that are not in the catalog are ignored.</summary>
    public static LevelProgress Calculate(IReadOnlyList<ExerciseAttempt> attempts, DifficultyLevel level)
    {
        ArgumentNullException.ThrowIfNull(attempts);

        var levelAttempts = attempts.Where(attempt => attempt.Difficulty == level).ToList();
        var byTopic = levelAttempts.ToLookup(attempt => attempt.TopicId);
        var topics = GrammarTopic.All.Select(topic => GetProgress(topic.Id, byTopic[topic.Id])).ToList();
        return new LevelProgress(level, topics, Recommend(levelAttempts, topics));
    }

    private static TopicProgress GetProgress(string topicId, IEnumerable<ExerciseAttempt> attempts)
    {
        var newestFirst = attempts.OrderByDescending(attempt => attempt.CompletedAt).ToList();
        var status = newestFirst.Count == 0 ? TopicStatus.NotStarted
            : newestFirst.Count >= TopicProgress.MinimumAnswersForCompletion
                && newestFirst.Take(TopicProgress.RecentAnswerCount).Count(IsCorrect)
                    >= TopicProgress.MinimumRecentCorrect
                ? TopicStatus.Completed
                : TopicStatus.InProgress;
        return new TopicProgress(topicId, status, newestFirst.Count, newestFirst.Count(IsCorrect));
    }

    private static bool IsCorrect(ExerciseAttempt attempt) => attempt.Verdict.IsCorrect();

    private static List<ActivityRecommendation> Recommend(
        IReadOnlyList<ExerciseAttempt> attempts, IReadOnlyList<TopicProgress> topics)
    {
        var repeated = LearningStatistics.FindRepeatedMistakes(attempts)
            .Select(mistake => (mistake.TopicId, Reason: RecommendationReason.RepeatedMistakes));
        var lowScore = topics
            .Where(topic => topic.Status == TopicStatus.InProgress)
            .OrderBy(topic => (double)topic.Correct / topic.Completed)
            .Select(topic => (topic.TopicId, Reason: RecommendationReason.LowScore));
        var notStarted = topics
            .Where(topic => topic.Status == TopicStatus.NotStarted)
            .Select(topic => (topic.TopicId, Reason: RecommendationReason.NotStarted));

        return repeated.Concat(lowScore).Concat(notStarted)
            .Where(item => GrammarTopic.All.Any(topic => topic.Id == item.TopicId))
            .DistinctBy(item => item.TopicId)
            .Take(MaximumRecommendations)
            .Select(item => new ActivityRecommendation(
                GrammarTopic.All.Single(topic => topic.Id == item.TopicId), item.Reason))
            .ToList();
    }
}
