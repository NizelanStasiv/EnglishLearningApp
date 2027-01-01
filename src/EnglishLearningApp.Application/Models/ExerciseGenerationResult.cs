using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Models;

/// <param name="Exercises">Validated exercises. The list can be shorter than requested, but it is never empty.</param>
public sealed record ExerciseGenerationResult(IReadOnlyList<Exercise> Exercises, int RequestedCount);
