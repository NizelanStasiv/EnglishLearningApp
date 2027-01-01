namespace EnglishLearningApp.Application.Models;

public sealed record ExplanationRequest
{
    public string Question { get; init; } = string.Empty;
    public string UserAnswer { get; init; } = string.Empty;
    public string CorrectAnswer { get; init; } = string.Empty;
    public IReadOnlyList<string> Mistakes { get; init; } = [];
}
