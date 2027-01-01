using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Models;

/// <param name="Exercises">Validated exercises. The list can be shorter than requested, but it is never empty.</param>
/// <param name="Error">The failure of the AI engine that stopped the generation early, or null.</param>
public sealed record ExerciseGenerationResult(
    IReadOnlyList<Exercise> Exercises, int RequestedCount, ModelRuntimeError? Error = null);
