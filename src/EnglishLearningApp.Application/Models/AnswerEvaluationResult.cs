using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Models;

public enum EvaluationSource
{
    Rules,
    AI,

    /// <summary>The AI was not available, so the result is an estimate of the rules.</summary>
    Estimate
}

public sealed record AnswerEvaluationResult
{
    public required AnswerVerdict Verdict { get; init; }
    public required string CorrectedAnswer { get; init; }
    public IReadOnlyList<AnswerMistake> Mistakes { get; init; } = [];
    public EvaluationSource Source { get; init; }
}
