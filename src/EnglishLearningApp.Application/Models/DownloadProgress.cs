namespace EnglishLearningApp.Application.Models;

public sealed record DownloadProgress
{
    public long TotalBytes { get; init; }
    public long DownloadedBytes { get; init; }

    /// <summary>True after the last byte arrives, while the checksum is calculated.</summary>
    public bool IsVerifying { get; init; }

    public double ProgressPercentage => TotalBytes > 0 ? (double)DownloadedBytes / TotalBytes * 100.0 : 0.0;
}
