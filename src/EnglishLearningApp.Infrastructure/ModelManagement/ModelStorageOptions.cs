namespace EnglishLearningApp.Infrastructure.ModelManagement;

internal sealed record ModelStorageOptions
{
    public string Directory { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnglishLearningApp", "models");

    /// <summary>Free space that must remain on the drive after a download.</summary>
    public long ReservedDiskBytes { get; init; } = 1024L * 1024 * 1024;

    /// <summary>The download fails when no data arrives for this time.</summary>
    public TimeSpan StallTimeout { get; init; } = TimeSpan.FromSeconds(60);

    public Func<string, long> GetFreeDiskBytes { get; init; } =
        directory => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(directory))!).AvailableFreeSpace;
}
