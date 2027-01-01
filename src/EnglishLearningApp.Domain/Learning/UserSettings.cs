using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

public sealed record UserSettings
{
    public string? SelectedModelId { get; init; }
    public AppTheme Theme { get; init; } = AppTheme.System;
    public ExplanationLanguage ExplanationLanguage { get; init; } = ExplanationLanguage.Ukrainian;
    public bool UseCpuOnly { get; init; }
    public bool StartModelOnLaunch { get; init; }
}
