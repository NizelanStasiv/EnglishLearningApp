namespace EnglishLearningApp.Application.Models;

public sealed record ExplanationResult
{
    public bool IsSuccess { get; init; }
    public string UserAnswer { get; init; } = string.Empty;
    public bool WasCorrect { get; init; }
    public string? CorrectedVersion { get; init; }
    public string? WhatWasWrong { get; init; }
    public string? WhyItWasWrong { get; init; }
    public string? GrammarRule { get; init; }
    public IReadOnlyList<string> AdditionalExamples { get; init; } = [];
    public string? FurtherPracticeRecommendation { get; init; }
    public string? ErrorMessage { get; init; }
}
