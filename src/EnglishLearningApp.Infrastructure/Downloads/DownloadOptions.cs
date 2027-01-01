namespace EnglishLearningApp.Infrastructure.Downloads;

internal sealed record DownloadOptions
{
    /// <summary>Free space that must remain on the drive after a download.</summary>
    public long ReservedDiskBytes { get; init; } = 1024L * 1024 * 1024;

    /// <summary>The download fails when no data arrives for this time.</summary>
    public TimeSpan StallTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>Automatic reconnects in a row that receive no data. Received data resets the count.</summary>
    public int MaximumRetries { get; init; } = 5;

    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(3);

    public Func<string, long> GetFreeDiskBytes { get; init; } =
        path => new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).AvailableFreeSpace;
}
