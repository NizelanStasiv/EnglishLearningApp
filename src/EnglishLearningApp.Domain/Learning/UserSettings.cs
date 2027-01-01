namespace EnglishLearningApp.Domain.Learning;

public sealed record UserSettings
{
    public string? SelectedModelId { get; init; }
}
