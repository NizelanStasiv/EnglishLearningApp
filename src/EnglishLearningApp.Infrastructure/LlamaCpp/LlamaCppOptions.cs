namespace EnglishLearningApp.Infrastructure.LlamaCpp;

internal sealed record LlamaCppOptions
{
    public string Directory { get; init; } = ApplicationDataDirectory.GetPath("runtimes");

    /// <summary>Time limit for loading a model. A large model on a slow drive needs minutes.</summary>
    public TimeSpan StartupTimeout { get; init; } = TimeSpan.FromMinutes(5);

    public TimeSpan HealthCheckInterval { get; init; } = TimeSpan.FromMilliseconds(250);
}
