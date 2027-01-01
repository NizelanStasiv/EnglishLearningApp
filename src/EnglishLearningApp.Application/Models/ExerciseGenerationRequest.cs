using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Models;

public sealed record ExerciseGenerationRequest
{
    public const int MaximumCount = 20;
    public const int MaximumInstructionsLength = 300;
    public const int MaximumWords = 50;

    /// <summary>English level of the user.</summary>
    public required DifficultyLevel Level { get; init; }

    /// <summary>Difficulty of the exercises. Null means the level of the user.</summary>
    public DifficultyLevel? Difficulty { get; init; }

    public required GrammarTopic Topic { get; init; }
    public required ExerciseType Type { get; init; }
    public int Count { get; init; } = 5;
    public string? CustomInstructions { get; init; }

    /// <summary>
    /// The tenses to mix. Each one must be in <see cref="GrammarTopic.SupportedTenses"/>. The generator gives each
    /// exercise one of them. Empty means that the model chooses. A type that needs words takes no tenses.
    /// </summary>
    public IReadOnlyList<GrammarTense> Tenses { get; init; } = [];

    /// <summary>
    /// English words or phrases to practise. Required for a type with <see cref="ExerciseDefinition.RequiresWords"/>
    /// and empty for the other types. Each word must pass <see cref="WordText.IsValidEnglish"/>. For such a type the
    /// exercises get the vocabulary topic, whatever <see cref="Topic"/> says.
    /// </summary>
    public IReadOnlyList<string> Words { get; init; } = [];
}
