using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Models;

public sealed record ExplanationRequest(Exercise Exercise, string UserAnswer, AnswerEvaluationResult Evaluation);
