namespace EnglishLearningApp.Application.Models;

public sealed record ModelResponse
{
    public string Text { get; init; } = string.Empty;
    public int TokensGenerated { get; init; }
    public TimeSpan GenerationTime { get; init; }
}
