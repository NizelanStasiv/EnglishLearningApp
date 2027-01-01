using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class LearningServiceTests
{
    // 01:30 of 16 January at UTC+3.
    private static readonly DateTimeOffset Now = new(2027, 1, 15, 22, 30, 0, TimeSpan.Zero);

    private readonly FakeHistory _history = new();
    private readonly LearningService _service;

    public LearningServiceTests() => _service = new LearningService(_history, new FixedTime(Now));

    [Fact]
    public async Task SaveExercisesAsync_PassesExercisesAndToken()
    {
        using var cancellation = new CancellationTokenSource();
        IReadOnlyList<Exercise> exercises = [CreateExercise()];

        await _service.SaveExercisesAsync(exercises, cancellation.Token);

        Assert.Equal(["exercises"], _history.Calls);
        Assert.Same(exercises, _history.Exercises);
        Assert.Equal([cancellation.Token], _history.Tokens);
    }

    [Fact]
    public async Task RecordAnswerAsync_SavesExerciseBeforeMappedAttempt()
    {
        using var cancellation = new CancellationTokenSource();
        var exercise = CreateExercise();
        var mistake = new AnswerMistake(MistakeKind.Grammar, "see", "saw", "Минулий час.");
        var evaluation = new AnswerEvaluationResult
        {
            Verdict = AnswerVerdict.GrammarMistake, CorrectedAnswer = "saw", Mistakes = [mistake]
        };

        await _service.RecordAnswerAsync(exercise, "see", evaluation, cancellation.Token);

        Assert.Equal(["exercises", "attempt"], _history.Calls);
        Assert.Same(exercise, Assert.Single(_history.Exercises!));
        Assert.Equal([cancellation.Token, cancellation.Token], _history.Tokens);
        var attempt = _history.Attempt!;
        Assert.NotEqual(Guid.Empty, attempt.Id);
        Assert.Equal(exercise.Id, attempt.ExerciseId);
        Assert.Equal("past-tenses", attempt.TopicId);
        Assert.Equal(ExerciseType.FillInTheBlank, attempt.ExerciseType);
        Assert.Equal(DifficultyLevel.A2, attempt.Difficulty);
        Assert.Equal(exercise.Question, attempt.Question);
        Assert.Equal("see", attempt.UserAnswer);
        Assert.Equal("saw", attempt.CorrectedAnswer);
        Assert.Equal(AnswerVerdict.GrammarMistake, attempt.Verdict);
        Assert.Equal([mistake], attempt.Mistakes);
        Assert.Equal(Now, attempt.CompletedAt);
        Assert.Equal(TimeSpan.Zero, attempt.CompletedAt.Offset);
    }

    [Fact]
    public async Task RecordAnswerAsync_ExerciseSaveFails_DoesNotSaveAttempt()
    {
        var failure = new StorageException(StorageError.OperationFailed, "Failed.");
        _history.ExerciseFailure = failure;
        var evaluation = new AnswerEvaluationResult { Verdict = AnswerVerdict.Correct, CorrectedAnswer = "saw" };

        var thrown = await Assert.ThrowsAsync<StorageException>(
            () => _service.RecordAnswerAsync(CreateExercise(), "saw", evaluation, CancellationToken.None));

        Assert.Same(failure, thrown);
        Assert.Null(_history.Attempt);
    }

    [Fact]
    public async Task GetStatisticsAsync_UsesLocalTimeZoneOfTimeProvider()
    {
        using var cancellation = new CancellationTokenSource();
        // 00:00 of the local day, and one second before it. Both are on the same UTC day as "now".
        _history.Stored = [CreateAttempt(Now.AddMinutes(-90)), CreateAttempt(Now.AddMinutes(-90).AddSeconds(-1))];

        var statistics = await _service.GetStatisticsAsync(cancellation.Token);

        Assert.Equal(1, statistics.Today.Completed);
        Assert.Equal(2, statistics.Total.Completed);
        Assert.Null(_history.Since);
        Assert.Equal([cancellation.Token], _history.Tokens);
    }

    private static Exercise CreateExercise() => new()
    {
        Topic = GrammarTopic.All.Single(topic => topic.Id == "past-tenses"),
        Difficulty = DifficultyLevel.A2,
        Type = ExerciseType.FillInTheBlank,
        Question = "I ___ him yesterday.",
        ExpectedAnswer = "saw",
        Explanation = "Пояснення."
    };

    private static ExerciseAttempt CreateAttempt(DateTimeOffset completedAt) => new()
    {
        ExerciseId = Guid.NewGuid(),
        TopicId = "past-tenses",
        ExerciseType = ExerciseType.FillInTheBlank,
        Difficulty = DifficultyLevel.A2,
        Question = "I ___ him.",
        UserAnswer = "saw",
        CorrectedAnswer = "saw",
        Verdict = AnswerVerdict.Correct,
        CompletedAt = completedAt
    };

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone { get; } =
            TimeZoneInfo.CreateCustomTimeZone("test+3", TimeSpan.FromHours(3), "test+3", "test+3");
    }

    private sealed class FakeHistory : ILearningHistory
    {
        public List<string> Calls { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public IReadOnlyList<Exercise>? Exercises { get; private set; }
        public ExerciseAttempt? Attempt { get; private set; }
        public DateTimeOffset? Since { get; private set; }
        public IReadOnlyList<ExerciseAttempt> Stored { get; set; } = [];
        public StorageException? ExerciseFailure { get; set; }

        public Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, CancellationToken cancellationToken)
        {
            Calls.Add("exercises");
            Tokens.Add(cancellationToken);
            Exercises = exercises;
            return ExerciseFailure is null ? Task.CompletedTask : Task.FromException(ExerciseFailure);
        }

        public Task SaveAttemptAsync(ExerciseAttempt attempt, CancellationToken cancellationToken)
        {
            Calls.Add("attempt");
            Tokens.Add(cancellationToken);
            Attempt = attempt;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ExerciseAttempt>> GetAttemptsAsync(
            DateTimeOffset? since, CancellationToken cancellationToken)
        {
            Tokens.Add(cancellationToken);
            Since = since;
            return Task.FromResult(Stored);
        }

        public Task ClearAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
