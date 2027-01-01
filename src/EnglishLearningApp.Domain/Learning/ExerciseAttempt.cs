using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

/// <summary>One evaluated answer of the user.</summary>
public sealed record ExerciseAttempt
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ExerciseId { get; init; }

    /// <summary>Can be an id that <see cref="GrammarTopic.All"/> does not contain, if the history is old.</summary>
    public required string TopicId { get; init; }

    public required ExerciseType ExerciseType { get; init; }
    public required DifficultyLevel Difficulty { get; init; }
    public required string Question { get; init; }
    public required string UserAnswer { get; init; }
    public required string CorrectedAnswer { get; init; }
    public required AnswerVerdict Verdict { get; init; }
    public IReadOnlyList<AnswerMistake> Mistakes { get; init; } = [];
    public required DateTimeOffset CompletedAt { get; init; }
}
