namespace EnglishLearningApp.Application.Models;

public sealed record AnswerEvaluationRequest
{
    public string Question { get; init; } = string.Empty;
    public string ExpectedAnswer { get; init; } = string.Empty;
    public string UserAnswer { get; init; } = string.Empty;
    public string ExerciseType { get; init; } = string.Empty;
}
