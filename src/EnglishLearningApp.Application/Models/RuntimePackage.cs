namespace EnglishLearningApp.Application.Models;

/// <summary>An installable build of the inference engine.</summary>
public sealed record RuntimePackage
{
    public required string PackageId { get; init; }
    public required string DisplayName { get; init; }
    public required string Version { get; init; }
    public string Description { get; init; } = string.Empty;
    public long DownloadSizeBytes { get; init; }
    public string License { get; init; } = string.Empty;
    public string SourceUrl { get; init; } = string.Empty;

    /// <summary>Values from <see cref="InferenceBackends"/>.</summary>
    public IReadOnlyList<string> Backends { get; init; } = [];

    public bool IsInstalled { get; init; }
}
