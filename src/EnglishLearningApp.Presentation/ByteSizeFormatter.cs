using System.Globalization;

namespace EnglishLearningApp.Presentation;

internal static class ByteSizeFormatter
{
    private const double BytesPerGigabyte = 1024d * 1024 * 1024;

    public static string Format(long bytes) =>
        string.Create(CultureInfo.CurrentCulture, $"{bytes / BytesPerGigabyte:F1} GB");
}
