using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Presentation.ViewModels;

internal static class MemorizationMessages
{
    public const string StatusNotLoaded = "The progress could not be loaded.";

    public static string GetStatus(MemorizationStatus status) =>
        $"Due now: {status.DueCount} · New: {status.NewCount} · Waiting for review: {status.ScheduledCount}";

    public static string GetTime(DateTimeOffset time) => time.ToLocalTime().ToString("g");

    /// <summary>Says when an item with a correct answer comes again.</summary>
    public static string GetNextReview(DateTimeOffset dueAt, DateTimeOffset now)
    {
        var due = dueAt.ToLocalTime().Date;
        var days = (due - now.ToLocalTime().Date).Days;
        return days switch
        {
            <= 0 => "Next review: today.",
            1 => "Next review: tomorrow.",
            _ => $"Next review: in {days} days ({due:d})."
        };
    }
}
