namespace EnglishLearningApp.Domain.Memorization;

/// <summary>Spaced repetition state of one item.</summary>
/// <param name="Box">0 after a wrong answer, up to <see cref="ReviewSchedule.MaximumBox"/>.</param>
public sealed record ItemProgress(
    string Key, int Box, DateTimeOffset DueAt, DateTimeOffset LastReviewedAt, int CorrectCount, int WrongCount);

/// <summary>Leitner boxes. An interval counts calendar days of the user, so an item is due from the start of that day.</summary>
public static class ReviewSchedule
{
    private static readonly int[] IntervalDays = [1, 3, 7, 14, 30];

    public static int MaximumBox => IntervalDays.Length;

    /// <summary>
    /// A wrong answer moves the item to box 0 and makes it due at once. A correct answer moves a due or new item to
    /// the next box. A correct answer before the due time does not change the schedule, so practice does no damage.
    /// </summary>
    public static ItemProgress Apply(
        ItemProgress? current, string key, bool isCorrect, DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(timeZone);

        var progress = current ?? new ItemProgress(key, 0, now, now, 0, 0);
        if (!isCorrect)
        {
            return progress with
            {
                Box = 0,
                DueAt = now,
                LastReviewedAt = now,
                WrongCount = progress.WrongCount + 1
            };
        }

        var reviewed = progress with { LastReviewedAt = now, CorrectCount = progress.CorrectCount + 1 };
        if (!IsDue(progress, now))
        {
            return reviewed;
        }

        var box = Math.Clamp(progress.Box + 1, 1, MaximumBox);
        return reviewed with { Box = box, DueAt = GetStartOfDay(now, IntervalDays[box - 1], timeZone) };
    }

    public static bool IsDue(ItemProgress progress, DateTimeOffset now) => progress.DueAt <= now;

    private static DateTimeOffset GetStartOfDay(DateTimeOffset now, int daysLater, TimeZoneInfo timeZone)
    {
        var day = TimeZoneInfo.ConvertTime(now, timeZone).Date.AddDays(daysLater);

        // Some time zones skip midnight when the clocks change.
        while (timeZone.IsInvalidTime(day))
        {
            day = day.AddMinutes(30);
        }

        return new DateTimeOffset(day, timeZone.GetUtcOffset(day)).ToUniversalTime();
    }
}
