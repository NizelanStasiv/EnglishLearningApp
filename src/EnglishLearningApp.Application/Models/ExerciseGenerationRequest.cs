using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Application.Models;

public sealed record ExerciseGenerationRequest
{
    public DifficultyLevel Level { get; init; }
    public string GrammarTopic { get; init; } = string.Empty;
    public ExerciseType ExerciseType { get; init; }
    public int Count { get; init; } = 1;
    public string? CustomInstructions { get; init; }
}
