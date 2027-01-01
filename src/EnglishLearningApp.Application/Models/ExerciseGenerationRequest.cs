using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Models;

public sealed record ExerciseGenerationRequest
{
    public const int MaximumCount = 10;
    public const int MaximumInstructionsLength = 300;

    /// <summary>English level of the user.</summary>
    public required DifficultyLevel Level { get; init; }

    /// <summary>Difficulty of the exercises. Null means the level of the user.</summary>
    public DifficultyLevel? Difficulty { get; init; }

    public required GrammarTopic Topic { get; init; }
    public required ExerciseType Type { get; init; }
    public int Count { get; init; } = 5;
    public string? CustomInstructions { get; init; }
}
