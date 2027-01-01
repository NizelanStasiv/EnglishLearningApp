namespace EnglishLearningApp.Application.Models;

public sealed record AnswerEvaluationResult
{
    public bool IsCorrect { get; init; }
    public bool IsPartiallyCorrect { get; init; }
    public string? CorrectedAnswer { get; init; }
    public IReadOnlyList<string> Mistakes { get; init; } = [];
    public string? ErrorMessage { get; init; }
}
