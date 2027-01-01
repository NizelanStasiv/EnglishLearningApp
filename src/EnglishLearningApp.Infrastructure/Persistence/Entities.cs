namespace EnglishLearningApp.Infrastructure.Persistence;

// Enums are stored as text and parsed on read, so one unknown value does not break a query.

internal sealed class UserSettingsEntity
{
    public int Id { get; set; }
    public string? SelectedModelId { get; set; }
    public string Theme { get; set; } = string.Empty;
    public string ExplanationLanguage { get; set; } = string.Empty;
    public bool UseCpuOnly { get; set; }
    public bool StartModelOnLaunch { get; set; }
}

internal sealed class LearningProfileEntity
{
    public int Id { get; set; }
    public string Level { get; set; } = string.Empty;
    public string TopicId { get; set; } = string.Empty;
    public string ExerciseType { get; set; } = string.Empty;
    public int ExerciseCount { get; set; }
    public string CustomInstructions { get; set; } = string.Empty;
    public string TenseMode { get; set; } = string.Empty;
    public string SelectedTensesJson { get; set; } = "[]";
}

internal sealed class ExerciseEntity
{
    public Guid Id { get; set; }
    public string TopicId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public string Question { get; set; } = string.Empty;
    public string ExpectedAnswer { get; set; } = string.Empty;
    public string Explanation { get; set; } = string.Empty;
    public string ChoicesJson { get; set; } = "[]";
    public string TagsJson { get; set; } = "[]";
}

internal sealed class ExerciseAttemptEntity
{
    public Guid Id { get; set; }
    public Guid ExerciseId { get; set; }
    public ExerciseEntity? Exercise { get; set; }
    public string UserAnswer { get; set; } = string.Empty;
    public string CorrectedAnswer { get; set; } = string.Empty;
    public string Verdict { get; set; } = string.Empty;
    public DateTimeOffset CompletedAt { get; set; }
    public List<AttemptMistakeEntity> Mistakes { get; set; } = [];
}

internal sealed class AttemptMistakeEntity
{
    public Guid AttemptId { get; set; }

    /// <summary>Keeps the order of the mistakes.</summary>
    public int Position { get; set; }

    public string Kind { get; set; } = string.Empty;
    public string? Actual { get; set; }
    public string? Expected { get; set; }
    public string? Comment { get; set; }
}

internal sealed class WordListEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public List<WordListItemEntity> Items { get; set; } = [];
}

internal sealed class WordListItemEntity
{
    public Guid ListId { get; set; }

    /// <summary>Keeps the order of the words.</summary>
    public int Position { get; set; }

    public string English { get; set; } = string.Empty;
    public string? Translation { get; set; }
}

/// <summary>
/// Has no relation to the word lists, because the keys of the built-in lists belong to no stored row.
/// </summary>
internal sealed class MemorizationProgressEntity
{
    public string Key { get; set; } = string.Empty;
    public int Box { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset LastReviewedAt { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
}
