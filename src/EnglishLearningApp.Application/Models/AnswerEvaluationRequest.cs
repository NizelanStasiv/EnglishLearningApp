using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Models;

public sealed record AnswerEvaluationRequest(Exercise Exercise, string UserAnswer)
{
    public const int MaximumAnswerLength = 500;
}
