using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Application.Models;

public sealed record RuntimeStatus(RuntimeState State)
{
    public string? ModelId { get; init; }
    public string? ModelName { get; init; }

    /// <summary>Value from <see cref="InferenceBackends"/>.</summary>
    public string? Backend { get; init; }

    public ModelRuntimeError? Error { get; init; }
}
