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
    public TenseMode TenseMode { get; init; } = TenseMode.ModelChoice;

    /// <summary>Ids of <see cref="GrammarTense"/>. They apply with <see cref="TenseMode.Selected"/>.</summary>
    public IReadOnlyList<string> SelectedTenses { get; init; } = [];

    // A record compares a list by reference. A stored profile must equal the saved one.
    public bool Equals(LearningProfile? other) =>
        other is not null
        && (Level, TopicId, ExerciseType, ExerciseCount, CustomInstructions, TenseMode)
            == (other.Level, other.TopicId, other.ExerciseType, other.ExerciseCount, other.CustomInstructions,
                other.TenseMode)
        && SelectedTenses.SequenceEqual(other.SelectedTenses);

    public override int GetHashCode() =>
        HashCode.Combine(Level, TopicId, ExerciseType, ExerciseCount, CustomInstructions, TenseMode,
            SelectedTenses.Count);
}
