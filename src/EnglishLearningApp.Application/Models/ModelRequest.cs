namespace EnglishLearningApp.Application.Models;

public sealed record ModelRequest
{
    public string Prompt { get; init; } = string.Empty;
    public int MaxTokens { get; init; } = 1024;
    public float Temperature { get; init; } = 0.7f;
    public string? SystemPrompt { get; init; }

    /// <summary>JSON schema of the response. Null allows any text.</summary>
    public string? JsonSchema { get; init; }
}
