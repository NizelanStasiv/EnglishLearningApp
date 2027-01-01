using System.Globalization;

namespace EnglishLearningApp.Presentation;

internal static class ByteSizeFormatter
{
    private const double BytesPerMegabyte = 1024d * 1024;
    private const double BytesPerGigabyte = BytesPerMegabyte * 1024;

    public static string Format(long bytes) => bytes < BytesPerGigabyte
        ? string.Create(CultureInfo.CurrentCulture, $"{bytes / BytesPerMegabyte:F0} MB")
        : string.Create(CultureInfo.CurrentCulture, $"{bytes / BytesPerGigabyte:F1} GB");
}
