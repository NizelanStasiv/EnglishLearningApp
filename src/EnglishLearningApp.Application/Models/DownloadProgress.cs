namespace EnglishLearningApp.Application.Models;

public sealed record DownloadProgress
{
    public long TotalBytes { get; init; }
    public long DownloadedBytes { get; init; }
    public double ProgressPercentage => TotalBytes > 0 ? (double)DownloadedBytes / TotalBytes * 100.0 : 0.0;
}
