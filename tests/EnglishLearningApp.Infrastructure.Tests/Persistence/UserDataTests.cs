using System.Text.Json;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Infrastructure.Extensions;
using EnglishLearningApp.Infrastructure.Persistence;
using EnglishLearningApp.Infrastructure.Tests.LlamaCpp;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.Persistence;

/// <summary>User settings, clearing and export against a real SQLite file in a temporary folder.</summary>
public sealed class UserDataTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTimeOffset Noon = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly TestDirectory _directory = new();
    private readonly List<ServiceProvider> _providers = [];
    private readonly string _path;
    private readonly string _exportPath;
    private readonly ServiceProvider _services;

    public UserDataTests()
    {
        _path = Path.Combine(_directory.Path, "data", "learning.db");
        _exportPath = Path.Combine(_directory.Path, "export", "history.json");
        Directory.CreateDirectory(Path.GetDirectoryName(_exportPath)!);
        _services = CreateServices();
    }

    private ILearningHistory History => _services.GetRequiredService<ILearningHistory>();

    private ISettingsStore Settings => _services.GetRequiredService<ISettingsStore>();

    private ILearningDataExporter Exporter => _services.GetRequiredService<ILearningDataExporter>();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        foreach (var provider in _providers)
        {
            await provider.DisposeAsync();
        }

        _directory.Dispose();
    }

    [Fact]
    public async Task UserSettings_AllFieldsRoundTripAfterRestart()
    {
        Assert.Equal(
            new UserSettings
            {
                Theme = AppTheme.System, ExplanationLanguage = ExplanationLanguage.Ukrainian,
                UseCpuOnly = false, StartModelOnLaunch = false
            },
            await Settings.GetUserSettingsAsync(None));
        var changed = new UserSettings
        {
            SelectedModelId = "model-a", Theme = AppTheme.Dark, ExplanationLanguage = ExplanationLanguage.English,
            UseCpuOnly = true, StartModelOnLaunch = true
        };

        await Settings.UpdateUserSettingsAsync(_ => changed, None);

        Assert.Equal(changed, await CreateServices().GetRequiredService<ISettingsStore>().GetUserSettingsAsync(None));
    }

    [Fact]
    public async Task UpdateUserSettings_ConcurrentChangesFromTwoInstances_LoseNothing()
    {
        var other = CreateServices().GetRequiredService<ISettingsStore>();
        await Settings.GetUserSettingsAsync(None);

        // Each change depends on the value before it, so a lost update shortens the text.
        await Task.WhenAll(Enumerable.Range(0, 20).SelectMany(_ => new[] { Settings, other })
            .Select(store => store.UpdateUserSettingsAsync(
                settings => settings with { SelectedModelId = settings.SelectedModelId + "x" }, None))
            .Append(Settings.UpdateUserSettingsAsync(settings => settings with { Theme = AppTheme.Dark }, None))
            .Append(other.UpdateUserSettingsAsync(settings => settings with { UseCpuOnly = true }, None)));

        var result = await Settings.GetUserSettingsAsync(None);
        Assert.Equal(new string('x', 40), result.SelectedModelId);
        Assert.Equal(AppTheme.Dark, result.Theme);
        Assert.True(result.UseCpuOnly);
    }

    [Theory]
    [InlineData("Theme", AppTheme.System, ExplanationLanguage.English)]
    [InlineData("ExplanationLanguage", AppTheme.Dark, ExplanationLanguage.Ukrainian)]
    public async Task GetUserSettings_UnreadableEnum_GetsDefaultAndKeepsTheRest(
        string column, AppTheme theme, ExplanationLanguage language)
    {
        var saved = new UserSettings
        {
            SelectedModelId = "model-a", Theme = AppTheme.Dark, ExplanationLanguage = ExplanationLanguage.English,
            UseCpuOnly = true, StartModelOnLaunch = true
        };
        await Settings.UpdateUserSettingsAsync(_ => saved, None);

        Execute($"UPDATE UserSettings SET {column} = 'Unknown'");

        Assert.Equal(
            saved with { Theme = theme, ExplanationLanguage = language }, await Settings.GetUserSettingsAsync(None));
    }

    [Fact]
    public async Task UpdateUserSettings_WhenChangeThrows_SavesNothing()
    {
        await Settings.UpdateUserSettingsAsync(settings => settings with { Theme = AppTheme.Light }, None);

        await Assert.ThrowsAsync<ArgumentException>(
            () => Settings.UpdateUserSettingsAsync(_ => throw new ArgumentException("change"), None));

        Assert.Equal(new UserSettings { Theme = AppTheme.Light }, await Settings.GetUserSettingsAsync(None));
        await Settings.UpdateUserSettingsAsync(settings => settings with { UseCpuOnly = true }, None);
        Assert.True((await Settings.GetUserSettingsAsync(None)).UseCpuOnly);
    }

    [Fact]
    public async Task Upgrade_FromInitialCreate_KeepsData()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var factory = _services.GetRequiredService<IDbContextFactory<LearningDbContext>>();
        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.GetService<IMigrator>().MigrateAsync("20270101125440_InitialCreate");
        }

        const string ExerciseId = "11111111-1111-1111-1111-111111111111";
        Execute("INSERT INTO UserSettings (Id, SelectedModelId) VALUES (1, 'model-a')");
        Execute(
            "INSERT INTO LearningProfile (Id, Level, TopicId, ExerciseType, ExerciseCount, CustomInstructions) "
            + "VALUES (1, 'C1', 'articles', 'SentenceCorrection', 7, 'Подорожі')");
        Execute(
            "INSERT INTO Exercises (Id, TopicId, Type, Difficulty, Question, ExpectedAnswer, Explanation, "
            + $"ChoicesJson, TagsJson) VALUES ('{ExerciseId}', 'articles', 'FillInTheBlank', 'B1', 'I ___ him.', "
            + "'saw', 'Минулий час.', '[]', '[]')");
        Execute(
            "INSERT INTO ExerciseAttempts (Id, ExerciseId, UserAnswer, CorrectedAnswer, Verdict, CompletedAt) "
            + $"VALUES ('22222222-2222-2222-2222-222222222222', '{ExerciseId}', 'see', 'saw', 'Incorrect', "
            + $"{Noon.UtcTicks})");

        var settings = await Settings.GetUserSettingsAsync(None);

        Assert.Equal(new UserSettings { SelectedModelId = "model-a" }, settings);
        Assert.Equal(
            new LearningProfile
            {
                Level = DifficultyLevel.C1, TopicId = "articles", ExerciseType = ExerciseType.SentenceCorrection,
                ExerciseCount = 7, CustomInstructions = "Подорожі"
            },
            await Settings.GetLearningProfileAsync(None));
        var attempt = Assert.Single(await History.GetAttemptsAsync(null, None));
        Assert.Equal(("see", "articles", Noon), (attempt.UserAnswer, attempt.TopicId, attempt.CompletedAt));
    }

    [Fact]
    public async Task Clear_RemovesHistoryAndKeepsSettingsAndProfile()
    {
        await SaveAnswerAsync();
        var profile = new LearningProfile { Level = DifficultyLevel.C1 };
        await Settings.SaveLearningProfileAsync(profile, None);
        await Settings.UpdateUserSettingsAsync(settings => settings with { Theme = AppTheme.Dark }, None);

        await History.ClearAsync(None);

        Assert.Empty(await History.GetAttemptsAsync(null, None));
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM AttemptMistakes"));
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM Exercises"));
        Assert.Equal(profile, await Settings.GetLearningProfileAsync(None));
        Assert.Equal(AppTheme.Dark, (await Settings.GetUserSettingsAsync(None)).Theme);
        await SaveAnswerAsync();
        Assert.Single(await History.GetAttemptsAsync(null, None));
    }

    [Fact]
    public async Task Clear_WhenLastDeletionFails_DeletesNothing()
    {
        await SaveAnswerAsync();
        Execute("CREATE TRIGGER KeepExercises BEFORE DELETE ON Exercises BEGIN SELECT RAISE(ABORT, 'no'); END");

        var error = await Assert.ThrowsAsync<StorageException>(() => History.ClearAsync(None));

        Assert.Equal(StorageError.OperationFailed, error.Error);
        Assert.Single(Assert.Single(await History.GetAttemptsAsync(null, None)).Mistakes);
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM Exercises"));
    }

    [Fact]
    public async Task Export_WritesReadableHistoryInUtcWithoutProfileAndOverwrites()
    {
        await File.WriteAllTextAsync(_exportPath, new string('o', 10_000));
        await SaveAnswerAsync();

        await Exporter.ExportAsync(_exportPath, None);

        var text = await File.ReadAllTextAsync(_exportPath);
        Assert.Contains("Я не знаю — м'яч", text);
        using var json = JsonDocument.Parse(text);
        var root = json.RootElement;
        Assert.Equal(2, root.GetProperty("formatVersion").GetInt32());
        Assert.Equal("2027-01-15T12:00:00Z", root.GetProperty("exportedAtUtc").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("profile").ValueKind);
        var attempt = Assert.Single(root.GetProperty("attempts").EnumerateArray());
        // The answer was saved with the offset +02:00.
        Assert.Equal("2027-01-15T10:00:00Z", attempt.GetProperty("completedAtUtc").GetString());
        Assert.Equal("past-tenses", attempt.GetProperty("topicId").GetString());
        Assert.Equal("Incorrect", attempt.GetProperty("verdict").GetString());
        Assert.Equal("Я не знаю — м'яч", attempt.GetProperty("userAnswer").GetString());
        Assert.Equal("Grammar", Assert.Single(attempt.GetProperty("mistakes").EnumerateArray()).GetProperty("kind").GetString());
        AssertOnlyExportFile();
    }

    [Fact]
    public async Task Export_IncludesWordListsAndMemorizationProgress()
    {
        var list = new WordList { Name = "Тварини", Items = [new WordEntry("cat", "кіт"), new WordEntry("dog")] };
        await _services.GetRequiredService<IWordListStore>().SaveAsync(list, None);
        var key = WordList.GetItemKey(list.Id, "cat");
        await _services.GetRequiredService<IMemorizationProgressStore>().SaveAsync(
            new ItemProgress(key, 2, Noon.AddDays(3).ToOffset(TimeSpan.FromHours(2)), Noon, 4, 1), None);

        await Exporter.ExportAsync(_exportPath, None);

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(_exportPath));
        var stored = Assert.Single(json.RootElement.GetProperty("wordLists").EnumerateArray());
        Assert.Equal(list.Id, stored.GetProperty("id").GetGuid());
        Assert.Equal("Тварини", stored.GetProperty("name").GetString());
        var items = stored.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["cat", "dog"], items.Select(item => item.GetProperty("english").GetString()));
        Assert.Equal("кіт", items[0].GetProperty("translation").GetString());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("translation").ValueKind);
        var progress = Assert.Single(json.RootElement.GetProperty("memorizationProgress").EnumerateArray());
        Assert.Equal(key, progress.GetProperty("key").GetString());
        Assert.Equal(2, progress.GetProperty("box").GetInt32());
        Assert.Equal("2027-01-18T12:00:00Z", progress.GetProperty("dueAtUtc").GetString());
        Assert.Equal("2027-01-15T12:00:00Z", progress.GetProperty("lastReviewedAtUtc").GetString());
        Assert.Equal(4, progress.GetProperty("correctCount").GetInt32());
        Assert.Equal(1, progress.GetProperty("wrongCount").GetInt32());
    }

    [Fact]
    public async Task Upgrade_FromAddUserPreferences_KeepsDataAndAddsMemorization()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var factory = _services.GetRequiredService<IDbContextFactory<LearningDbContext>>();
        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.GetService<IMigrator>().MigrateAsync("20270101132647_AddUserPreferences");
        }

        const string ExerciseId = "11111111-1111-1111-1111-111111111111";
        Execute(
            "INSERT INTO UserSettings (Id, SelectedModelId, Theme, ExplanationLanguage, UseCpuOnly, StartModelOnLaunch) "
            + "VALUES (1, 'model-a', 'Dark', 'English', 1, 1)");
        Execute(
            "INSERT INTO Exercises (Id, TopicId, Type, Difficulty, Question, ExpectedAnswer, Explanation, "
            + $"ChoicesJson, TagsJson) VALUES ('{ExerciseId}', 'articles', 'FillInTheBlank', 'B1', 'I ___ him.', "
            + "'saw', 'Минулий час.', '[]', '[]')");
        Execute(
            "INSERT INTO ExerciseAttempts (Id, ExerciseId, UserAnswer, CorrectedAnswer, Verdict, CompletedAt) "
            + $"VALUES ('22222222-2222-2222-2222-222222222222', '{ExerciseId}', 'see', 'saw', 'Incorrect', "
            + $"{Noon.UtcTicks})");

        var lists = _services.GetRequiredService<IWordListStore>();
        Assert.Empty(await lists.GetAllAsync(None));

        Assert.Equal(
            new UserSettings
            {
                SelectedModelId = "model-a", Theme = AppTheme.Dark, ExplanationLanguage = ExplanationLanguage.English,
                UseCpuOnly = true, StartModelOnLaunch = true
            },
            await Settings.GetUserSettingsAsync(None));
        Assert.Equal("see", Assert.Single(await History.GetAttemptsAsync(null, None)).UserAnswer);
        await lists.SaveAsync(new WordList { Name = "n", Items = [new WordEntry("cat")] }, None);
        Assert.Single(await lists.GetAllAsync(None));
    }

    [Fact]
    public async Task Upgrade_FromAddMemorization_KeepsProfileWithoutTenseSelection()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var factory = _services.GetRequiredService<IDbContextFactory<LearningDbContext>>();
        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.GetService<IMigrator>().MigrateAsync("20270101141318_AddMemorization");
        }

        Execute(
            "INSERT INTO LearningProfile (Id, Level, TopicId, ExerciseType, ExerciseCount, CustomInstructions) "
            + "VALUES (1, 'C1', 'articles', 'SentenceCorrection', 7, 'Подорожі')");

        Assert.Equal(
            new LearningProfile
            {
                Level = DifficultyLevel.C1, TopicId = "articles", ExerciseType = ExerciseType.SentenceCorrection,
                ExerciseCount = 7, CustomInstructions = "Подорожі", TenseMode = TenseMode.ModelChoice
            },
            await Settings.GetLearningProfileAsync(None));
    }

    [Fact]
    public async Task Export_IncludesSavedProfile()
    {
        await Settings.SaveLearningProfileAsync(
            new LearningProfile
            {
                Level = DifficultyLevel.C1, TenseMode = TenseMode.Selected, SelectedTenses = ["past-simple"]
            },
            None);

        await Exporter.ExportAsync(_exportPath, None);

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(_exportPath));
        var profile = json.RootElement.GetProperty("profile");
        Assert.Equal("C1", profile.GetProperty("level").GetString());
        Assert.Equal("Selected", profile.GetProperty("tenseMode").GetString());
        Assert.Equal("past-simple", Assert.Single(profile.GetProperty("selectedTenses").EnumerateArray()).GetString());
        Assert.Equal(2, json.RootElement.GetProperty("formatVersion").GetInt32());
        Assert.Empty(json.RootElement.GetProperty("attempts").EnumerateArray());
    }

    [Fact]
    public async Task Export_CancelledDuringExport_KeepsOldFileWithoutTemporaryFile()
    {
        await File.WriteAllTextAsync(_exportPath, "old");
        using var cancellation = new CancellationTokenSource();
        var exporter = CreateServices(cancellation.Cancel).GetRequiredService<ILearningDataExporter>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => exporter.ExportAsync(_exportPath, cancellation.Token));

        Assert.Equal("old", await File.ReadAllTextAsync(_exportPath));
        AssertOnlyExportFile();
    }

    [Fact]
    public async Task Export_TargetInUse_KeepsOldFileWithoutTemporaryFileOrPathInMessage()
    {
        await File.WriteAllTextAsync(_exportPath, "old");

        StorageException error;
        using (new FileStream(_exportPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            error = await Assert.ThrowsAsync<StorageException>(() => Exporter.ExportAsync(_exportPath, None));
        }

        Assert.Equal(StorageError.ExportFailed, error.Error);
        Assert.DoesNotContain(_directory.Path, error.Message);
        Assert.DoesNotContain("history.json", error.Message);
        Assert.Equal("old", await File.ReadAllTextAsync(_exportPath));
        AssertOnlyExportFile();
    }

    [Fact]
    public async Task Export_MissingFolder_Fails()
    {
        var path = Path.Combine(_directory.Path, "missing", "history.json");

        var error = await Assert.ThrowsAsync<StorageException>(() => Exporter.ExportAsync(path, None));

        Assert.Equal(StorageError.ExportFailed, error.Error);
        Assert.DoesNotContain(_directory.Path, error.Message);
    }

    private void AssertOnlyExportFile() =>
        Assert.Equal([_exportPath], Directory.GetFiles(Path.GetDirectoryName(_exportPath)!));

    private async Task SaveAnswerAsync()
    {
        var exercise = new Exercise
        {
            Topic = GrammarTopic.All.Single(topic => topic.Id == "past-tenses"),
            Difficulty = DifficultyLevel.A2,
            Type = ExerciseType.FillInTheBlank,
            Question = "I ___ him yesterday.",
            ExpectedAnswer = "saw",
            Explanation = "Минулий час."
        };
        await History.SaveExercisesAsync([exercise], None);
        await History.SaveAttemptAsync(
            new ExerciseAttempt
            {
                ExerciseId = exercise.Id,
                TopicId = exercise.Topic.Id,
                ExerciseType = exercise.Type,
                Difficulty = exercise.Difficulty,
                Question = exercise.Question,
                UserAnswer = "Я не знаю — м'яч",
                CorrectedAnswer = "saw",
                Verdict = AnswerVerdict.Incorrect,
                Mistakes = [new AnswerMistake(MistakeKind.Grammar, "see", "saw", "Потрібен минулий час.")],
                CompletedAt = new DateTimeOffset(2027, 1, 15, 12, 0, 0, TimeSpan.FromHours(2))
            },
            None);
    }

    /// <param name="afterHistoryRead">Runs after the history is read, for example to cancel an export.</param>
    private ServiceProvider CreateServices(Action? afterHistoryRead = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddInfrastructureServices();
        // The later registrations win, so the folder of the user is never opened.
        services.AddSingleton(new LearningDatabaseOptions { DatabasePath = _path });
        services.AddSingleton<TimeProvider>(new FixedTime());
        if (afterHistoryRead is not null)
        {
            services.AddSingleton<ILearningHistory>(new CallbackHistory(afterHistoryRead));
        }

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

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Noon;
    }

    private sealed class CallbackHistory(Action afterRead) : ILearningHistory
    {
        public Task<IReadOnlyList<ExerciseAttempt>> GetAttemptsAsync(
            DateTimeOffset? since, CancellationToken cancellationToken)
        {
            afterRead();
            return Task.FromResult<IReadOnlyList<ExerciseAttempt>>([]);
        }

        public Task SaveExercisesAsync(IReadOnlyList<Exercise> exercises, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveAttemptAsync(ExerciseAttempt attempt, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task ClearAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
