namespace EnglishLearningApp.Application.Models;

/// <summary>Explanation of one answer. The AI text is in the language that the user selected.</summary>
public sealed record ExplanationResult
{
    public required string UserAnswer { get; init; }
    public required bool WasCorrect { get; init; }
    public required string CorrectedVersion { get; init; }
    public required string WhatWasWrong { get; init; }
    public required string WhyItWasWrong { get; init; }
    public required string GrammarRule { get; init; }

    /// <summary>English sentences.</summary>
    public required IReadOnlyList<string> AdditionalExamples { get; init; }

    public string? PracticeRecommendation { get; init; }
}
