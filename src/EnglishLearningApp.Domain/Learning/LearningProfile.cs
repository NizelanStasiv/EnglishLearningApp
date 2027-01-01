using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

/// <summary>The exercise setup that the user selected.</summary>
public sealed record LearningProfile
{
    public DifficultyLevel Level { get; init; } = DifficultyLevel.B1;
    public string TopicId { get; init; } = GrammarTopic.All[0].Id;
    public ExerciseType ExerciseType { get; init; } = ExerciseType.MultipleChoice;
    public int ExerciseCount { get; init; } = 5;
    public string CustomInstructions { get; init; } = string.Empty;
}
