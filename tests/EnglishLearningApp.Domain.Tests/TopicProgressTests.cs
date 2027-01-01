using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class TopicProgressTests
{
    private static readonly DateTimeOffset Start = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Calculate_NoAttempts_AllTopicsAreNotStartedInCatalogOrder()
    {
        var progress = LevelProgress.Calculate([], DifficultyLevel.B1);

        Assert.Equal(GrammarTopic.All.Select(topic => topic.Id), progress.Topics.Select(topic => topic.TopicId));
        Assert.All(progress.Topics, topic => Assert.Equal(TopicStatus.NotStarted, topic.Status));
        Assert.Equal(
            GrammarTopic.All.Take(3).Select(topic => new ActivityRecommendation(topic, RecommendationReason.NotStarted)),
            progress.Recommendations);
    }

    [Theory]
    [InlineData(9, 9, TopicStatus.InProgress)]
    [InlineData(10, 7, TopicStatus.InProgress)]
    [InlineData(10, 8, TopicStatus.Completed)]
    public void Calculate_Status_NeedsTenAnswersWithEightCorrect(int answers, int correct, TopicStatus expected)
    {
        var progress = LevelProgress.Calculate(Answers("articles", correct, answers - correct), DifficultyLevel.B1);

        Assert.Equal(new TopicProgress("articles", expected, answers, correct), Topic(progress, "articles"));
    }

    [Fact]
    public void Calculate_Status_UsesOnlyTheNewestTenAnswers()
    {
        var completed = Answers("articles", correct: 10, wrong: 0);
        var newerWrong = Answers("articles", correct: 0, wrong: 3, firstDay: 20);

        // The input order does not match the time order.
        var progress = LevelProgress.Calculate([.. newerWrong, .. completed], DifficultyLevel.B1);

        Assert.Equal(new TopicProgress("articles", TopicStatus.InProgress, 13, 10), Topic(progress, "articles"));
    }

    [Fact]
    public void Calculate_CorrectAlternative_CountsAsCorrect()
    {
        var attempts = Enumerable.Range(0, 10)
            .Select(day => Attempt("articles", day, AnswerVerdict.CorrectAlternative))
            .ToList();

        var progress = LevelProgress.Calculate(attempts, DifficultyLevel.B1);

        Assert.Equal(new TopicProgress("articles", TopicStatus.Completed, 10, 10), Topic(progress, "articles"));
    }

    [Fact]
    public void Calculate_OtherLevels_AreIgnored()
    {
        var other = Answers("articles", correct: 10, wrong: 2)
            .Select(attempt => attempt with
            {
                Difficulty = DifficultyLevel.C1, Mistakes = [new AnswerMistake(MistakeKind.Grammar)]
            })
            .ToList();

        var progress = LevelProgress.Calculate(other, DifficultyLevel.B1);

        Assert.Equal(new TopicProgress("articles", TopicStatus.NotStarted, 0, 0), Topic(progress, "articles"));
        Assert.All(progress.Recommendations, item => Assert.Equal(RecommendationReason.NotStarted, item.Reason));
    }

    [Fact]
    public void Calculate_Recommendations_RepeatedMistakesThenLowestShareThenNotStarted()
    {
        List<ExerciseAttempt> attempts =
        [
            // Completed, but with a repeated mistake.
            .. Answers("articles", correct: 10, wrong: 0),
            Attempt("articles", 11, mistake: MistakeKind.Grammar),
            Attempt("articles", 12, mistake: MistakeKind.Grammar),
            .. Answers("vocabulary", correct: 2, wrong: 1),
            .. Answers("prepositions", correct: 1, wrong: 3)
        ];

        var progress = LevelProgress.Calculate(attempts, DifficultyLevel.B1);

        Assert.Equal(TopicStatus.Completed, Topic(progress, "articles").Status);
        Assert.Equal(
            [
                ("articles", RecommendationReason.RepeatedMistakes),
                ("prepositions", RecommendationReason.LowScore),
                ("vocabulary", RecommendationReason.LowScore)
            ],
            progress.Recommendations.Select(item => (item.Topic.Id, item.Reason)));
    }

    [Fact]
    public void Calculate_Recommendations_HaveNoDuplicatesAndSkipCompletedAndUnknownTopics()
    {
        List<ExerciseAttempt> attempts =
        [
            // Completed without a repeated mistake.
            .. Answers("present-tenses", correct: 10, wrong: 0),
            // In progress and with a repeated mistake, so it belongs to two groups.
            Attempt("past-tenses", 1, mistake: MistakeKind.Spelling),
            Attempt("past-tenses", 2, mistake: MistakeKind.Spelling),
            Attempt("removed-topic", 3, mistake: MistakeKind.Grammar),
            Attempt("removed-topic", 4, mistake: MistakeKind.Grammar)
        ];

        var progress = LevelProgress.Calculate(attempts, DifficultyLevel.B1);

        Assert.Equal(
            [
                ("past-tenses", RecommendationReason.RepeatedMistakes),
                ("present-perfect-past-simple", RecommendationReason.NotStarted),
                ("future-forms", RecommendationReason.NotStarted)
            ],
            progress.Recommendations.Select(item => (item.Topic.Id, item.Reason)));
        Assert.Equal(GrammarTopic.All.Count, progress.Topics.Count);
    }

    private static TopicProgress Topic(LevelProgress progress, string id) =>
        progress.Topics.Single(topic => topic.TopicId == id);

    /// <summary>One answer per day. The wrong answers are the newest ones.</summary>
    private static List<ExerciseAttempt> Answers(string topicId, int correct, int wrong, int firstDay = 0) =>
        Enumerable.Range(0, correct + wrong)
            .Select(index => Attempt(
                topicId, firstDay + index, index < correct ? AnswerVerdict.Correct : AnswerVerdict.Incorrect))
            .ToList();

    private static ExerciseAttempt Attempt(
        string topicId, int day, AnswerVerdict verdict = AnswerVerdict.Incorrect, MistakeKind? mistake = null) => new()
    {
        ExerciseId = Guid.NewGuid(),
        TopicId = topicId,
        ExerciseType = ExerciseType.FillInTheBlank,
        Difficulty = DifficultyLevel.B1,
        Question = "I ___ him.",
        UserAnswer = "see",
        CorrectedAnswer = "saw",
        Verdict = verdict,
        Mistakes = mistake is { } kind ? [new AnswerMistake(kind)] : [],
        CompletedAt = Start.AddDays(day)
    };
}
