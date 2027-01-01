namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed record LearningDatabaseOptions
{
    public required string DatabasePath { get; init; }

    public static LearningDatabaseOptions Create() =>
        new() { DatabasePath = ApplicationDataDirectory.GetPath("learning.db") };
}
