using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

public sealed record Exercise
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required GrammarTopic Topic { get; init; }
    public required DifficultyLevel Difficulty { get; init; }
    public required ExerciseType Type { get; init; }
    public required string Question { get; init; }
    public required string ExpectedAnswer { get; init; }

    /// <summary>Explanation of the expected answer in the language that the user selected.</summary>
    public required string Explanation { get; init; }

    /// <summary>Empty when the user types the answer.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];

    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>The tense that the exercise practises. Null when no tense was requested. It is also a tag.</summary>
    public GrammarTense? Tense { get; init; }
}
