using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Domain.Memorization.Lists;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class MemorizationTests
{
    private static readonly DateTimeOffset Noon = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("irregular-verb:get", "got", "got", true)]
    [InlineData("irregular-verb:get", "got", "gotten", true)]
    [InlineData("irregular-verb:get", "Got ", "got/gotten", true)]
    [InlineData("irregular-verb:be", "was/were", "been", true)]
    [InlineData("irregular-verb:be", "was", "been", true)]
    [InlineData("irregular-verb:be", "were, was", "been", true)]
    [InlineData("irregular-verb:be", "was or were", "been", true)]
    [InlineData("irregular-verb:be", "was/are", "been", false)]
    [InlineData("irregular-verb:go", "went", "went", false)]
    [InlineData("irregular-verb:go", "", "gone", false)]
    public void Check_AcceptsAlternativesForEveryPart(string key, string past, string participle, bool expected) =>
        Assert.Equal(expected, MemorizationAnswer.Check(Item(key), [past, participle]).IsCorrect);

    [Fact]
    public void Check_ReportsEachPartAndMissingAnswerIsWrong()
    {
        var check = MemorizationAnswer.Check(Item("irregular-verb:go"), ["went"]);

        Assert.Equal([true, false], check.Parts.Select(part => part.IsCorrect));
        Assert.Empty(check.Parts[0].Mistakes);
        Assert.NotEmpty(check.Parts[1].Mistakes);
        Assert.Equal(string.Empty, check.Parts[1].Answer);
    }

    [Fact]
    public void Check_SpellingMistake_IsWrongButDescribed()
    {
        var item = new MemorizationItem("k", "отримувати", [new AnswerPart("English", ["receive"])]);

        var check = MemorizationAnswer.Check(item, ["recieve"]);

        Assert.False(check.IsCorrect);
        Assert.Equal(MistakeKind.Spelling, Assert.Single(check.Parts[0].Mistakes).Kind);
    }

    [Theory]
    [InlineData("to run", "run", true)]
    [InlineData("to run", "to run", true)]
    [InlineData("an apple", "apple", true)]
    [InlineData("the sun", "sun", true)]
    [InlineData("a cat", "cat", true)]
    [InlineData("run", "to run", false)]
    [InlineData("an apple", "a apple", false)]
    [InlineData("a dog", "dog", true)]
    [InlineData("a few", "few", false)]
    [InlineData("a few", "a few", true)]
    [InlineData("A few friends", "few friends", false)]
    [InlineData("a little", "little", false)]
    [InlineData("a little", "a little", true)]
    public void Check_UserWord_ToAndArticleAreOptional(string word, string answer, bool expected)
    {
        var item = Assert.Single(new WordList { Name = "n", Items = [new WordEntry(word, "слово")] }
            .ToMemorizationItems());

        Assert.Equal(expected, MemorizationAnswer.Check(item, [answer]).IsCorrect);
    }

    [Fact]
    public void Apply_CorrectAnswersWhenDue_UseGrowingIntervalsAndStopAtTheLastBox()
    {
        ItemProgress? progress = null;
        var now = Noon;
        foreach (var (box, days) in new[] { (1, 1), (2, 3), (3, 7), (4, 14), (5, 30), (5, 30) })
        {
            progress = ReviewSchedule.Apply(progress, "k", true, now, TimeZoneInfo.Utc);

            Assert.Equal(box, progress.Box);
            Assert.Equal(new DateTimeOffset(now.UtcDateTime.Date.AddDays(days), TimeSpan.Zero), progress.DueAt);
            now = progress.DueAt;
        }

        Assert.Equal(6, progress!.CorrectCount);
    }

    [Fact]
    public void Apply_WrongAnswer_ResetsAndIsDueAtOnce()
    {
        var current = new ItemProgress("k", 4, Noon.AddDays(5), Noon.AddDays(-9), 4, 1);

        var progress = ReviewSchedule.Apply(current, "k", false, Noon, TimeZoneInfo.Utc);

        Assert.Equal(new ItemProgress("k", 0, Noon, Noon, 4, 2), progress);
        Assert.True(ReviewSchedule.IsDue(progress, Noon));
    }

    [Fact]
    public void Apply_CorrectBeforeDueTime_KeepsBoxAndDueTime()
    {
        var current = new ItemProgress("k", 2, Noon.AddTicks(1), Noon.AddDays(-2), 2, 0);

        var progress = ReviewSchedule.Apply(current, "k", true, Noon, TimeZoneInfo.Utc);

        Assert.Equal(current with { LastReviewedAt = Noon, CorrectCount = 3 }, progress);
    }

    [Theory]
    // 23:30 and 00:30 local time: the due time is the start of the next local day.
    [InlineData("2027-01-15T21:30:00Z", "2027-01-15T22:00:00Z")]
    [InlineData("2027-01-15T22:30:00Z", "2027-01-16T22:00:00Z")]
    // The clocks go forward on 28 March: that day starts at +02, the next one at +03.
    [InlineData("2027-03-27T12:00:00Z", "2027-03-27T22:00:00Z")]
    [InlineData("2027-03-28T12:00:00Z", "2027-03-28T21:00:00Z")]
    // The clocks go back on 31 October.
    [InlineData("2027-10-30T12:00:00Z", "2027-10-30T21:00:00Z")]
    [InlineData("2027-10-31T12:00:00Z", "2027-10-31T22:00:00Z")]
    public void Apply_UsesCalendarDayOfTheTimeZone(string now, string due)
    {
        var zone = CreateZone(new TimeSpan(3, 0, 0), new TimeSpan(4, 0, 0));

        var progress = ReviewSchedule.Apply(null, "k", true, DateTimeOffset.Parse(now), zone);

        Assert.Equal(DateTimeOffset.Parse(due), progress.DueAt);
        Assert.Equal(TimeSpan.Zero, progress.DueAt.Offset);
    }

    [Fact]
    public void Apply_WhenMidnightIsSkipped_UsesTheFirstValidTime()
    {
        var zone = CreateZone(TimeSpan.Zero, new TimeSpan(1, 0, 0));

        var progress = ReviewSchedule.Apply(null, "k", true, DateTimeOffset.Parse("2027-03-27T12:00:00Z"), zone);

        // 01:00 of 28 March at +03.
        Assert.Equal(DateTimeOffset.Parse("2027-03-27T22:00:00Z"), progress.DueAt);
    }

    [Fact]
    public void Planner_TakesOldestDueThenNewUpToTheLimit()
    {
        var items = Enumerable.Range(0, 6).Select(index => Word($"k{index}")).ToList();
        var progress = States(("k1", -1), ("k2", -5), ("k3", 2), ("k4", 1));

        var all = SessionPlanner.Select(items, progress, Noon, 10, new Random(1));
        var limited = SessionPlanner.Select(items, progress, Noon, 3, new Random(1));

        Assert.Equal(["k2", "k1"], all.Take(2).Select(item => item.Key));
        Assert.Equal(["k0", "k5"], all.Skip(2).Select(item => item.Key).Order());
        Assert.Equal(all.Take(3), limited);
        Assert.Equal(
            new MemorizationStatus(2, 2, 2, Noon.AddDays(1)), SessionPlanner.GetStatus(items, progress, Noon));
    }

    [Fact]
    public void Planner_NothingDue_IsEmptyButPracticeTakesNewThenSoonest()
    {
        var items = new[] { Word("late"), Word("soon"), Word("new") };
        var progress = States(("late", 9), ("soon", 1));

        Assert.Empty(SessionPlanner.Select(items[..2], progress, Noon, 5, new Random(1)));
        Assert.Equal(
            ["new", "soon", "late"],
            SessionPlanner.SelectForPractice(items, progress, 5, new Random(1)).Select(item => item.Key));
        Assert.Equal(
            ["new", "soon"],
            SessionPlanner.SelectForPractice(items, progress, 2, new Random(1)).Select(item => item.Key));
        Assert.Equal(new MemorizationStatus(0, 0, 0, null), SessionPlanner.GetStatus([], progress, Noon));
    }

    [Fact]
    public void Planner_LimitBelowOne_Throws()
    {
        var none = new Dictionary<string, ItemProgress>();

        Assert.Throws<ArgumentOutOfRangeException>(() => SessionPlanner.Select([], none, Noon, 0, new Random(1)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SessionPlanner.SelectForPractice([], none, 0, new Random(1)));
    }

    private static MemorizationItem Item(string key) =>
        BuiltInLists.All.SelectMany(list => list.Items).Single(item => item.Key == key);

    private static MemorizationItem Word(string key) => new(key, key, [new AnswerPart("English", [key])]);

    private static Dictionary<string, ItemProgress> States(params (string Key, int DueInDays)[] states) =>
        states.ToDictionary(
            state => state.Key,
            state => new ItemProgress(state.Key, 1, Noon.AddDays(state.DueInDays), Noon.AddDays(-30), 1, 0));

    /// <summary>+02, and +03 from the last Sunday of March to the last Sunday of October.</summary>
    private static TimeZoneInfo CreateZone(TimeSpan springTime, TimeSpan autumnTime)
    {
        var start = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(
            new DateTime(1, 1, 1).Add(springTime), 3, 5, DayOfWeek.Sunday);
        var end = TimeZoneInfo.TransitionTime.CreateFloatingDateRule(
            new DateTime(1, 1, 1).Add(autumnTime), 10, 5, DayOfWeek.Sunday);
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1), start, end);
        return TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), "test", "test", "test", [rule]);
    }
}
