using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class LearningStatisticsTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    // Custom zones keep the results independent of the time zone data of the computer.
    private static readonly TimeZoneInfo UtcPlusTwo =
        TimeZoneInfo.CreateCustomTimeZone("test+2", TimeSpan.FromHours(2), "test+2", "test+2");

    // UTC+2, and UTC+3 from the last Sunday of March 03:00 to the last Sunday of October 04:00.
    private static readonly TimeZoneInfo WithDaylightSaving = TimeZoneInfo.CreateCustomTimeZone(
        "test-dst", TimeSpan.FromHours(2), "test-dst", "standard", "daylight",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 3, 5, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 4, 0, 0), 10, 5, DayOfWeek.Sunday))
        ]);

    [Fact]
    public void Calculate_NoAttempts_ReturnsEmptyStatistics()
    {
        var statistics = LearningStatistics.Calculate([], Now, TimeZoneInfo.Utc);

        Assert.Equal(new AnswerCount(0, 0), statistics.Today);
        Assert.Equal(new AnswerCount(0, 0), statistics.Total);
        Assert.Equal(0, statistics.Total.CorrectShare);
        Assert.Empty(statistics.Topics);
        Assert.Empty(statistics.RepeatedMistakes);
    }

    [Theory]
    [InlineData("2027-01-14T21:59:59Z", 0)] // 23:59:59 of the previous local day
    [InlineData("2027-01-14T22:00:00Z", 1)] // local midnight
    [InlineData("2027-01-15T21:59:59Z", 1)] // 23:59:59 of the local day
    [InlineData("2027-01-15T22:00:00Z", 0)] // next local day, still the same UTC day
    public void Calculate_Today_UsesLocalCalendarDay(string completedAt, int expected)
    {
        var statistics = LearningStatistics.Calculate([Attempt(completedAt: Time(completedAt))], Now, UtcPlusTwo);

        Assert.Equal(expected, statistics.Today.Completed);
        Assert.Equal(1, statistics.Total.Completed);
    }

    [Theory]
    [InlineData("2027-03-27T21:30:00Z", 0)] // 23:30 before the change, at UTC+2
    [InlineData("2027-03-27T22:30:00Z", 1)] // 00:30 before the change, at UTC+2
    [InlineData("2027-03-28T20:30:00Z", 1)] // 23:30 after the change, at UTC+3
    [InlineData("2027-03-28T21:30:00Z", 0)] // 00:30 of the next day, at UTC+3
    public void Calculate_DayOfDaylightSavingChange_UsesOffsetOfEachAttempt(string completedAt, int expected)
    {
        var statistics = LearningStatistics.Calculate(
            [Attempt(completedAt: Time(completedAt))], Time("2027-03-28T09:00:00Z"), WithDaylightSaving);

        Assert.Equal(expected, statistics.Today.Completed);
    }

    [Theory]
    [InlineData(AnswerVerdict.Correct, 1)]
    [InlineData(AnswerVerdict.CorrectAlternative, 1)]
    [InlineData(AnswerVerdict.MinorSpellingMistake, 0)]
    [InlineData(AnswerVerdict.GrammarMistake, 0)]
    [InlineData(AnswerVerdict.PartiallyCorrect, 0)]
    [InlineData(AnswerVerdict.Incorrect, 0)]
    public void Calculate_CorrectCount_FollowsVerdict(AnswerVerdict verdict, int correct)
    {
        var statistics = LearningStatistics.Calculate([Attempt(verdict: verdict)], Now, TimeZoneInfo.Utc);

        Assert.Equal(new AnswerCount(1, correct), statistics.Total);
        Assert.Equal(new AnswerCount(1, correct), statistics.Today);
        Assert.Equal(correct, statistics.Total.CorrectShare);
    }

    [Fact]
    public void Calculate_Topics_AreOrderedByAnswerCountThenId()
    {
        var statistics = LearningStatistics.Calculate(
            [
                Attempt("vocabulary", AnswerVerdict.Correct),
                Attempt("unknown-old-topic"),
                Attempt("past-tenses", AnswerVerdict.Correct),
                Attempt("past-tenses"),
                Attempt("articles")
            ],
            Now, TimeZoneInfo.Utc);

        Assert.Equal(
            [
                new TopicResult("past-tenses", 2, 1),
                new TopicResult("articles", 1, 0),
                new TopicResult("unknown-old-topic", 1, 0),
                new TopicResult("vocabulary", 1, 1)
            ],
            statistics.Topics);
    }

    [Fact]
    public void Calculate_RepeatedMistakes_CountAttemptsPerTopicAndKind()
    {
        var statistics = LearningStatistics.Calculate(
            [
                // Two equal kinds in one attempt count once. One attempt is not a repetition.
                Attempt("articles", completedAt: Now, mistakes: [MistakeKind.Grammar, MistakeKind.Grammar]),
                // The same kind in two topics is not added up.
                Attempt("past-tenses", completedAt: Now, mistakes: [MistakeKind.Spelling]),
                Attempt("vocabulary", completedAt: Now, mistakes: [MistakeKind.Spelling]),
                Attempt("unknown-old-topic", completedAt: Now.AddDays(-3), mistakes: [MistakeKind.WordOrder]),
                Attempt("unknown-old-topic", completedAt: Now.AddDays(-2),
                    mistakes: [MistakeKind.WordOrder, MistakeKind.WordOrder])
            ],
            Now, TimeZoneInfo.Utc);

        Assert.Equal(
            new RepeatedMistake("unknown-old-topic", MistakeKind.WordOrder, 2, Now.AddDays(-2)),
            Assert.Single(statistics.RepeatedMistakes));
    }

    [Fact]
    public void Calculate_RepeatedMistakes_KeepsFiveByCountThenMostRecent()
    {
        // The value is the number of days since the last occurrence.
        (MistakeKind Kind, int Count, int Age)[] groups =
        [
            (MistakeKind.WrongChoice, 2, 6),
            (MistakeKind.Unchanged, 2, 1),
            (MistakeKind.Spelling, 2, 5),
            (MistakeKind.Grammar, 3, 9),
            (MistakeKind.WordOrder, 2, 2),
            (MistakeKind.MissingWord, 2, 4),
            (MistakeKind.ExtraWord, 2, 3)
        ];
        var attempts = groups
            .SelectMany(group => Enumerable.Range(0, group.Count).Select(index =>
                Attempt(completedAt: Now.AddDays(-group.Age - index), mistakes: [group.Kind])))
            .ToList();

        var statistics = LearningStatistics.Calculate(attempts, Now, TimeZoneInfo.Utc);

        Assert.Equal(
            [
                MistakeKind.Grammar, MistakeKind.Unchanged, MistakeKind.WordOrder, MistakeKind.ExtraWord,
                MistakeKind.MissingWord
            ],
            statistics.RepeatedMistakes.Select(mistake => mistake.Kind));
    }

    [Fact]
    public void Calculate_RecentAttempts_KeepsFiveNewestFromUnsortedInput()
    {
        var attempts = new[] { 3, 6, 0, 5, 1, 4, 2 }
            .Select(age => Attempt(completedAt: Now.AddDays(-age)))
            .ToList();

        var statistics = LearningStatistics.Calculate(attempts, Now, TimeZoneInfo.Utc);

        Assert.Equal(
            Enumerable.Range(0, 5).Select(age => Now.AddDays(-age)),
            statistics.RecentAttempts.Select(attempt => attempt.CompletedAt));
    }

    private static DateTimeOffset Time(string text) =>
        DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static ExerciseAttempt Attempt(
        string topicId = "past-tenses",
        AnswerVerdict verdict = AnswerVerdict.Incorrect,
        DateTimeOffset? completedAt = null,
        MistakeKind[]? mistakes = null) => new()
    {
        ExerciseId = Guid.NewGuid(),
        TopicId = topicId,
        ExerciseType = ExerciseType.FillInTheBlank,
        Difficulty = DifficultyLevel.B1,
        Question = "I ___ him.",
        UserAnswer = "see",
        CorrectedAnswer = "saw",
        Verdict = verdict,
        Mistakes = (mistakes ?? []).Select(kind => new AnswerMistake(kind)).ToList(),
        CompletedAt = completedAt ?? Now
    };
}
