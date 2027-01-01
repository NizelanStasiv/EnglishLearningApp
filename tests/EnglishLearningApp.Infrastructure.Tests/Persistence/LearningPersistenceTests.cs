using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Infrastructure.Extensions;
using EnglishLearningApp.Infrastructure.Persistence;
using EnglishLearningApp.Infrastructure.Tests.LlamaCpp;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ThreadState = System.Threading.ThreadState;

namespace EnglishLearningApp.Infrastructure.Tests.Persistence;

/// <summary>Runs the registered services against a real SQLite file in a temporary folder.</summary>
public sealed class LearningPersistenceTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTimeOffset Noon = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly TestDirectory _directory = new();
    private readonly List<ServiceProvider> _providers = [];
    private readonly string _path;
    private readonly ServiceProvider _services;

    public LearningPersistenceTests()
    {
        // The folder does not exist before the first operation.
        _path = Path.Combine(_directory.Path, "data", "learning.db");
        _services = CreateServices(_path);
    }

    private ILearningHistory History => _services.GetRequiredService<ILearningHistory>();

    private ISettingsStore Settings => _services.GetRequiredService<ISettingsStore>();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }

        // Fails if a connection still holds the file open.
        _directory.Dispose();
    }

    [Fact]
    public async Task FirstOperation_CreatesDatabaseInMissingFolder()
    {
        Assert.Empty(await History.GetAttemptsAsync(null, None));

        Assert.True(File.Exists(_path));
    }

    [Fact]
    public async Task Model_HasNoChangesWithoutMigration()
    {
        var factory = _services.GetRequiredService<IDbContextFactory<LearningDbContext>>();
        await using var context = await factory.CreateDbContextAsync();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task NewInstance_ReadsDataOfPreviousRun()
    {
        var exercise = CreateExercise();
        var attempt = CreateAttempt(exercise);
        await History.SaveExercisesAsync([exercise], None);
        await History.SaveAttemptAsync(attempt, None);
        await Settings.UpdateUserSettingsAsync(settings => settings with { SelectedModelId = "model-a" }, None);
        await _services.DisposeAsync();

        var restarted = CreateServices(_path);

        var stored = await restarted.GetRequiredService<ILearningHistory>().GetAttemptsAsync(null, None);
        Assert.Equal(attempt.Id, Assert.Single(stored).Id);
        var settings = await restarted.GetRequiredService<ISettingsStore>().GetUserSettingsAsync(None);
        Assert.Equal("model-a", settings.SelectedModelId);
    }

    [Fact]
    public async Task LearningProfile_IsNullThenRoundTripsAndIsOverwritten()
    {
        Assert.Null(await Settings.GetLearningProfileAsync(None));
        var first = new LearningProfile
        {
            Level = DifficultyLevel.C1,
            TopicId = "articles",
            ExerciseType = ExerciseType.SentenceCorrection,
            ExerciseCount = 8,
            CustomInstructions = "Про подорожі"
        };

        await Settings.SaveLearningProfileAsync(first, None);
        Assert.Equal(first, await Settings.GetLearningProfileAsync(None));

        var second = first with { Level = DifficultyLevel.A1, ExerciseCount = 3, CustomInstructions = "" };
        await Settings.SaveLearningProfileAsync(second, None);
        Assert.Equal(second, await Settings.GetLearningProfileAsync(None));
    }

    [Fact]
    public async Task LearningProfile_TenseSelectionRoundTripsAndKeepsUnknownIds()
    {
        var profile = new LearningProfile
        {
            TenseMode = TenseMode.Selected, SelectedTenses = ["past-simple", "removed-tense", "present-perfect"]
        };

        await Settings.SaveLearningProfileAsync(profile, None);

        var restarted = CreateServices(_path).GetRequiredService<ISettingsStore>();
        Assert.Equal(profile, await restarted.GetLearningProfileAsync(None));
    }

    [Theory]
    [InlineData("TenseMode = 'Unknown'", TenseMode.ModelChoice, 2)]
    [InlineData("TenseMode = '2'", TenseMode.ModelChoice, 2)]
    [InlineData("SelectedTensesJson = '[\"past-simple\"'", TenseMode.Selected, 0)]
    [InlineData("SelectedTensesJson = '{}'", TenseMode.Selected, 0)]
    [InlineData("SelectedTensesJson = '[1]'", TenseMode.Selected, 0)]
    [InlineData("SelectedTensesJson = ''", TenseMode.Selected, 0)]
    [InlineData("SelectedTensesJson = 'null'", TenseMode.Selected, 0)]
    [InlineData("SelectedTensesJson = '[null]'", TenseMode.Selected, 0)]
    [InlineData("SelectedTensesJson = '[null,\"past-simple\"]'", TenseMode.Selected, 1)]
    public async Task LearningProfile_UnreadableTenseValue_GetsDefaultAndKeepsTheRest(
        string damage, TenseMode mode, int tenses)
    {
        await Settings.SaveLearningProfileAsync(
            new LearningProfile
            {
                TopicId = "do", ExerciseCount = 20, TenseMode = TenseMode.Selected,
                SelectedTenses = ["past-simple", "past-perfect"]
            },
            None);

        Execute($"UPDATE LearningProfile SET {damage}");

        var stored = (await Settings.GetLearningProfileAsync(None))!;
        Assert.Equal((mode, tenses), (stored.TenseMode, stored.SelectedTenses.Count));
        Assert.Equal(("do", 20), (stored.TopicId, stored.ExerciseCount));
    }

    [Fact]
    public async Task UserSettings_DefaultThenRoundTripsAndCanBeCleared()
    {
        Assert.Equal(new UserSettings(), await Settings.GetUserSettingsAsync(None));

        foreach (var modelId in new[] { "model-a", "model-b", null })
        {
            await Settings.UpdateUserSettingsAsync(settings => settings with { SelectedModelId = modelId }, None);
            Assert.Equal(modelId, (await Settings.GetUserSettingsAsync(None)).SelectedModelId);
        }
    }

    [Fact]
    public async Task SaveExercisesAsync_RepeatedExercises_AreStoredOnceAndUnchanged()
    {
        var exercise = CreateExercise();
        await History.SaveExercisesAsync([exercise, exercise], None);

        await History.SaveExercisesAsync([exercise with { Question = "Changed" }, CreateExercise()], None);

        Assert.Equal(2L, Scalar("SELECT COUNT(*) FROM Exercises"));
        await History.SaveAttemptAsync(CreateAttempt(exercise), None);
        Assert.Equal(exercise.Question, Assert.Single(await History.GetAttemptsAsync(null, None)).Question);
    }

    [Fact]
    public async Task SaveAttemptAsync_RoundTripsFieldsAndMistakeOrder()
    {
        var exercise = CreateExercise();
        var attempt = CreateAttempt(exercise) with
        {
            UserAnswer = "Я не знаю — м'яч",
            Mistakes =
            [
                new AnswerMistake(MistakeKind.WordOrder, "б", "а", "Порядок слів: їжак, ґанок."),
                new AnswerMistake(MistakeKind.Grammar),
                new AnswerMistake(MistakeKind.Spelling, "recieve", "receive")
            ]
        };
        await History.SaveExercisesAsync([exercise], None);

        await History.SaveAttemptAsync(attempt, None);

        var stored = Assert.Single(await History.GetAttemptsAsync(null, None));
        Assert.Equal(attempt.Mistakes, stored.Mistakes);
        Assert.Equal(attempt with { Mistakes = stored.Mistakes }, stored);
    }

    [Fact]
    public async Task GetAttemptsAsync_ReturnsNewestFirstAndIncludesSinceBoundary()
    {
        var exercise = CreateExercise();
        await History.SaveExercisesAsync([exercise], None);
        var older = CreateAttempt(exercise, Noon.AddTicks(-1));
        // The same instant as noon UTC, written with another offset.
        var boundary = CreateAttempt(exercise, Noon.ToOffset(TimeSpan.FromHours(3)));
        var newer = CreateAttempt(exercise, Noon.AddHours(1).ToOffset(TimeSpan.FromHours(-5)));
        foreach (var attempt in new[] { boundary, newer, older })
        {
            await History.SaveAttemptAsync(attempt, None);
        }

        var all = await History.GetAttemptsAsync(null, None);
        var recent = await History.GetAttemptsAsync(Noon.ToOffset(TimeSpan.FromHours(2)), None);

        Assert.Equal([newer.Id, boundary.Id, older.Id], all.Select(item => item.Id));
        Assert.Equal([newer.Id, boundary.Id], recent.Select(item => item.Id));
        Assert.Equal(Noon, recent[1].CompletedAt);
    }

    [Fact]
    public async Task SaveAttemptAsync_ExerciseNotStored_Throws()
    {
        var error = await Assert.ThrowsAsync<StorageException>(
            () => History.SaveAttemptAsync(CreateAttempt(CreateExercise()), None));

        Assert.Equal(StorageError.ExerciseNotStored, error.Error);
        Assert.Empty(await History.GetAttemptsAsync(null, None));
    }

    [Fact]
    public async Task SaveAttemptAsync_DuplicateId_ThrowsAndKeepsFirstAttempt()
    {
        var exercise = CreateExercise();
        var first = CreateAttempt(exercise);
        await History.SaveExercisesAsync([exercise], None);
        await History.SaveAttemptAsync(first, None);

        var error = await Assert.ThrowsAsync<StorageException>(
            () => History.SaveAttemptAsync(first with { UserAnswer = "second" }, None));

        Assert.Equal(StorageError.OperationFailed, error.Error);
        var stored = Assert.Single(await History.GetAttemptsAsync(null, None));
        Assert.Equal(first.UserAnswer, stored.UserAnswer);
        Assert.Equal(first.Mistakes, stored.Mistakes);
    }

    [Theory]
    [InlineData("UPDATE ExerciseAttempts SET Verdict = 'Brilliant' WHERE UserAnswer = 'bad'")]
    [InlineData("UPDATE ExerciseAttempts SET Verdict = '0' WHERE UserAnswer = 'bad'")]
    [InlineData("UPDATE ExerciseAttempts SET Verdict = '99' WHERE UserAnswer = 'bad'")]
    [InlineData("UPDATE ExerciseAttempts SET Verdict = ' Correct' WHERE UserAnswer = 'bad'")]
    [InlineData("UPDATE ExerciseAttempts SET CompletedAt = -1 WHERE UserAnswer = 'bad'")]
    [InlineData("UPDATE ExerciseAttempts SET CompletedAt = 9223372036854775807 WHERE UserAnswer = 'bad'")]
    public async Task GetAttemptsAsync_UnreadableValue_SkipsOnlyThatAttempt(string damage)
    {
        var exercise = CreateExercise();
        await History.SaveExercisesAsync([exercise], None);
        await History.SaveAttemptAsync(CreateAttempt(exercise), None);
        await History.SaveAttemptAsync(CreateAttempt(exercise) with { UserAnswer = "bad" }, None);

        Execute(damage);

        Assert.Equal("see", Assert.Single(await History.GetAttemptsAsync(null, None)).UserAnswer);
    }

    [Theory]
    [InlineData("Punctuation")]
    [InlineData("1")]
    public async Task GetAttemptsAsync_UnreadableMistakeKind_SkipsOnlyThatMistake(string kind)
    {
        var exercise = CreateExercise();
        await History.SaveExercisesAsync([exercise], None);
        await History.SaveAttemptAsync(
            CreateAttempt(exercise) with
            {
                Mistakes = [new AnswerMistake(MistakeKind.Grammar), new AnswerMistake(MistakeKind.Spelling)]
            },
            None);

        Execute($"UPDATE AttemptMistakes SET Kind = '{kind}' WHERE Position = 0");

        var stored = Assert.Single(await History.GetAttemptsAsync(null, None));
        Assert.Equal(MistakeKind.Spelling, Assert.Single(stored.Mistakes).Kind);
    }

    [Fact]
    public async Task GetAttemptsAsync_UnknownTopicId_IsReturned()
    {
        var exercise = CreateExercise() with { Topic = new GrammarTopic("removed-topic", "Removed") };
        await History.SaveExercisesAsync([exercise], None);
        await History.SaveAttemptAsync(CreateAttempt(exercise), None);

        Assert.Equal("removed-topic", Assert.Single(await History.GetAttemptsAsync(null, None)).TopicId);
    }

    [Fact]
    public async Task GetLearningProfileAsync_UnreadableValues_GetDefaultsAndKeepTheRest()
    {
        await Settings.SaveLearningProfileAsync(
            new LearningProfile { Level = DifficultyLevel.C2, TopicId = "articles", ExerciseCount = 7 }, None);

        Execute("UPDATE LearningProfile SET Level = 'Z9', ExerciseType = '2'");

        Assert.Equal(
            new LearningProfile { TopicId = "articles", ExerciseCount = 7 },
            await Settings.GetLearningProfileAsync(None));
    }

    [Fact]
    public async Task DamagedFile_ThrowsAndStaysUnchanged()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var content = Enumerable.Repeat("not a database ", 500).SelectMany(text => text).Select(c => (byte)c).ToArray();
        await File.WriteAllBytesAsync(_path, content);

        var read = await Assert.ThrowsAsync<StorageException>(() => History.GetAttemptsAsync(null, None));
        await Assert.ThrowsAsync<StorageException>(
            () => Settings.UpdateUserSettingsAsync(settings => settings with { SelectedModelId = "model-a" }, None));

        Assert.Equal(StorageError.OperationFailed, read.Error);
        Assert.DoesNotContain(_directory.Path, read.Message);
        Assert.DoesNotContain("learning.db", read.Message);
        Assert.Equal(content, await File.ReadAllBytesAsync(_path));
    }

    [Fact]
    public async Task FailedMigration_IsRetriedAfterCauseIsRemoved()
    {
        // A file in place of the database folder.
        var folder = Path.GetDirectoryName(_path)!;
        await File.WriteAllTextAsync(folder, "in the way");
        var error = await Assert.ThrowsAsync<StorageException>(() => Settings.GetUserSettingsAsync(None));
        Assert.DoesNotContain(_directory.Path, error.Message);

        File.Delete(folder);

        Assert.Equal(new UserSettings(), await Settings.GetUserSettingsAsync(None));
    }

    [Fact]
    public async Task CancelledToken_StopsBeforeAnyWork()
    {
        var cancelled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => History.SaveExercisesAsync([CreateExercise()], cancelled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Settings.GetLearningProfileAsync(cancelled));

        Assert.False(File.Exists(_path));
    }

    [Fact]
    public async Task ConcurrentSaves_FromSeveralTasks_AllSucceed()
    {
        var shared = CreateExercise();

        // The first operations also compete for the migration.
        await Task.WhenAll(Enumerable.Range(0, 20).Select(index => Task.Run(async () =>
        {
            await History.SaveExercisesAsync([shared], None);
            await History.SaveAttemptAsync(CreateAttempt(shared, Noon.AddMinutes(index)), None);
            await Settings.UpdateUserSettingsAsync(settings => settings with { SelectedModelId = "model-a" }, None);
        })));

        Assert.Equal(20, (await History.GetAttemptsAsync(null, None)).Count);
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM Exercises"));
    }

    [Fact]
    public async Task StaleMigrationLockRow_DoesNotBlockPendingMigration()
    {
        // The state that a process leaves if it is killed during the first migration.
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        Execute(
            "CREATE TABLE __EFMigrationsLock (Id INTEGER NOT NULL PRIMARY KEY, Timestamp TEXT NOT NULL);" +
            "INSERT INTO __EFMigrationsLock VALUES (1, '2027-01-01 00:00:00+00:00')");

        Assert.Empty(await History.GetAttemptsAsync(null, None));

        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM __EFMigrationsLock"));
    }

    [Fact]
    public async Task HeldMigrationLockFile_DelaysFirstOperationUntilReleased()
    {
        Task<UserSettings> read;
        using (HoldMigrationLock())
        {
            read = Settings.GetUserSettingsAsync(None);
            await Task.Delay(300);
            Assert.False(read.IsCompleted);
        }

        Assert.Equal(new UserSettings(), await read);
    }

    [Fact]
    public async Task Dispose_WaitsForRunningAndQueuedOperations()
    {
        var database = _services.GetRequiredService<LearningDatabase>();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = database.ExecuteAsync(
            async (_, _) =>
            {
                started.SetResult();
                await release.Task;
            },
            None);
        await started.Task;
        var queued = database.ExecuteAsync((_, _) => Task.FromResult(42), None);

        var dispose = StartDispose(database.Dispose);
        Assert.False(dispose.Join(100));
        release.SetResult();

        await running;
        Assert.Equal(42, await queued);
        dispose.Join();
    }

    [Fact]
    public async Task Dispose_SavesBothStepsOfAnAnswer_WithoutTheCallingThread()
    {
        var exercise = CreateExercise();
        var evaluation = new AnswerEvaluationResult { Verdict = AnswerVerdict.Correct, CorrectedAnswer = "saw" };
        var database = _services.GetRequiredService<LearningDatabase>();
        Task record;
        Thread dispose;
        using (HoldMigrationLock())
        {
            // Like the UI thread while it closes the application: posted continuations never run.
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new BlockedContext());
            try
            {
                record = new LearningService(History, TimeProvider.System)
                    .RecordAnswerAsync(exercise, "saw", evaluation, None);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }

            dispose = StartDispose(database.Dispose);
        }

        dispose.Join();
        await record.WaitAsync(TimeSpan.FromSeconds(60));

        var restarted = CreateServices(_path).GetRequiredService<ILearningHistory>();
        Assert.Equal(exercise.Id, Assert.Single(await restarted.GetAttemptsAsync(null, None)).ExerciseId);
    }

    [Fact]
    public async Task Dispose_RejectsLaterOperationsAndCanBeRepeated()
    {
        var database = _services.GetRequiredService<LearningDatabase>();

        database.Dispose();
        database.Dispose();

        var error = await Assert.ThrowsAsync<StorageException>(() => Settings.GetUserSettingsAsync(None));
        Assert.Equal(StorageError.OperationFailed, error.Error);
        Assert.False(File.Exists(_path));
    }

    [Fact]
    public async Task ProviderDispose_SavesOperationThatIsQueuedBehindARunningOne()
    {
        var services = CreateServices(_path, withLogging: true);
        var history = services.GetRequiredService<ILearningHistory>();
        var exercise = CreateExercise();
        var attempt = CreateAttempt(exercise);
        await history.SaveExercisesAsync([exercise], None);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var running = services.GetRequiredService<LearningDatabase>().ExecuteAsync(
            async (_, _) =>
            {
                started.SetResult();
                await release.Task;
            },
            None);
        await started.Task;

        var dispose = StartDispose(services.Dispose);
        var queued = history.SaveAttemptAsync(attempt, None);
        release.SetResult();

        await running;
        await queued;
        dispose.Join();
        var restarted = CreateServices(_path).GetRequiredService<ILearningHistory>();
        Assert.Equal(attempt.Id, Assert.Single(await restarted.GetAttemptsAsync(null, None)).Id);
    }

    [Fact]
    public async Task ProviderDispose_BetweenTheStepsOfAnAnswer_SavesTheAttempt()
    {
        var services = CreateServices(_path, withLogging: true);
        Thread? dispose = null;
        var history = new AfterExerciseSave(
            services.GetRequiredService<ILearningHistory>(), () => dispose = StartDispose(services.Dispose));
        var exercise = CreateExercise();
        var evaluation = new AnswerEvaluationResult { Verdict = AnswerVerdict.Correct, CorrectedAnswer = "saw" };

        await new LearningService(history, TimeProvider.System).RecordAnswerAsync(exercise, "saw", evaluation, None);

        dispose!.Join();
        var restarted = CreateServices(_path).GetRequiredService<ILearningHistory>();
        Assert.Equal(exercise.Id, Assert.Single(await restarted.GetAttemptsAsync(null, None)).ExerciseId);
    }

    private FileStream HoldMigrationLock()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        return new FileStream(_path + ".migration-lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    /// <summary>Returns when Dispose blocks its thread or has ended.</summary>
    private static Thread StartDispose(Action disposeAction)
    {
        var thread = new Thread(() => disposeAction()) { IsBackground = true };
        thread.Start();
        SpinWait.SpinUntil(() =>
            (thread.ThreadState & (ThreadState.WaitSleepJoin | ThreadState.Stopped)) != 0);
        return thread;
    }

    private sealed class AfterExerciseSave(ILearningHistory inner, Action afterSave) : ILearningHistory
    {
        public async Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, CancellationToken cancellationToken)
        {
            await inner.SaveExercisesAsync(exercises, cancellationToken).ConfigureAwait(false);
            afterSave();
        }

        public Task SaveAttemptAsync(ExerciseAttempt attempt, CancellationToken cancellationToken) =>
            inner.SaveAttemptAsync(attempt, cancellationToken);

        public Task<IReadOnlyList<ExerciseAttempt>> GetAttemptsAsync(
            DateTimeOffset? since, CancellationToken cancellationToken) =>
            inner.GetAttemptsAsync(since, cancellationToken);

        public Task ClearAsync(CancellationToken cancellationToken) => inner.ClearAsync(cancellationToken);
    }

    private sealed class BlockedContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
        }
    }

    private ServiceProvider CreateServices(string path, bool withLogging = false)
    {
        var services = new ServiceCollection();
        if (withLogging)
        {
            // A logger factory that the provider owns and disposes, as in the application.
            services.AddLogging();
        }
        else
        {
            services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        }

        services.AddInfrastructureServices();
        // The later registration wins, so the folder of the user is never opened.
        services.AddSingleton(new LearningDatabaseOptions { DatabasePath = path });
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        return provider;
    }

    private void Execute(string sql) => Scalar(sql);

    private object? Scalar(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static Exercise CreateExercise() => new()
    {
        Topic = GrammarTopic.All.Single(topic => topic.Id == "past-tenses"),
        Difficulty = DifficultyLevel.A2,
        Type = ExerciseType.MultipleChoice,
        Question = "I ___ him yesterday.",
        ExpectedAnswer = "saw",
        Explanation = "Минулий час.",
        Choices = ["saw", "see"],
        Tags = ["past-tenses"]
    };

    private static ExerciseAttempt CreateAttempt(Exercise exercise, DateTimeOffset? completedAt = null) => new()
    {
        ExerciseId = exercise.Id,
        TopicId = exercise.Topic.Id,
        ExerciseType = exercise.Type,
        Difficulty = exercise.Difficulty,
        Question = exercise.Question,
        UserAnswer = "see",
        CorrectedAnswer = "saw",
        Verdict = AnswerVerdict.Incorrect,
        Mistakes = [new AnswerMistake(MistakeKind.WrongChoice, "see", "saw", "Потрібен минулий час.")],
        CompletedAt = completedAt ?? Noon
    };
}
