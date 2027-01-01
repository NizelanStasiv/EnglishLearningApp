namespace EnglishLearningApp.Application.Models;

public sealed record ExerciseGenerationResult
{
    public bool IsSuccess { get; init; }
    public IReadOnlyList<GeneratedExercise> Exercises { get; init; } = [];
    public string? ErrorMessage { get; init; }
}

public sealed record GeneratedExercise
{
    public string Question { get; init; } = string.Empty;
    public string ExpectedAnswer { get; init; } = string.Empty;
    public string Explanation { get; init; } = string.Empty;
    public IReadOnlyList<string>? Choices { get; init; }
}
