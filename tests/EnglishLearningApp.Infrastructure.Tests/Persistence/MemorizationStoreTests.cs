using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Infrastructure.Extensions;
using EnglishLearningApp.Infrastructure.Persistence;
using EnglishLearningApp.Infrastructure.Tests.LlamaCpp;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.Persistence;

/// <summary>Word lists and memorization progress against a real SQLite file in a temporary folder.</summary>
public sealed class MemorizationStoreTests : IAsyncLifetime
{
    private static readonly CancellationToken None = CancellationToken.None;
    private static readonly DateTimeOffset Noon = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly TestDirectory _directory = new();
    private readonly List<ServiceProvider> _providers = [];
    private readonly string _path;
    private readonly ServiceProvider _services;

    public MemorizationStoreTests()
    {
        _path = Path.Combine(_directory.Path, "data", "learning.db");
        _services = CreateServices();
    }

    private IWordListStore Lists => _services.GetRequiredService<IWordListStore>();

    private IMemorizationProgressStore Progress => _services.GetRequiredService<IMemorizationProgressStore>();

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
    public async Task WordLists_RoundTripAfterRestartInNameAndItemOrder()
    {
        var zoo = List("Zoo", "zebra", "ant", "mole");
        zoo = zoo with { Items = [new WordEntry("zebra", "зебра"), .. zoo.Items.Skip(1)] };
        var verbs = List("verbs");
        var animals = List("animals", "cat");
        foreach (var list in new[] { zoo, verbs, animals })
        {
            await Lists.SaveAsync(list, None);
        }

        var stored = await CreateServices().GetRequiredService<IWordListStore>().GetAllAsync(None);

        Assert.Equal([animals.Id, verbs.Id, zoo.Id], stored.Select(list => list.Id));
        Assert.Equal(zoo.Items, stored[2].Items);
        Assert.Empty(stored[1].Items);
        var single = await Lists.GetAsync(zoo.Id, None);
        Assert.Equal("Zoo", single!.Name);
        Assert.Equal(zoo.Items, single.Items);
        Assert.Null(await Lists.GetAsync(Guid.NewGuid(), None));
    }

    [Fact]
    public async Task Save_Replaces_AndRemovesProgressOnlyOfRemovedWords()
    {
        var list = List("one", "keep", "drop", "Change");
        var other = List("two", "drop");
        await Lists.SaveAsync(list, None);
        await Lists.SaveAsync(other, None);
        var prefix = WordList.GetKeyPrefix(list.Id);
        string[] kept =
        [
            Key(list, "keep"), Key(list, "change"), Key(other, "drop"), "irregular-verb:go",
            // The first text after all keys of the list.
            prefix[..^1] + ";x", prefix.ToUpperInvariant() + "drop"
        ];
        string[] removed = [Key(list, "drop"), prefix + "a_b", prefix + "a%", prefix + "яблуко"];
        await SaveProgressAsync([.. kept, .. removed]);

        var changed = list with { Name = "renamed", Items = [new WordEntry("change", "міна"), new WordEntry("keep")] };
        await Lists.SaveAsync(changed, None);

        var stored = await Lists.GetAsync(list.Id, None);
        Assert.Equal("renamed", stored!.Name);
        Assert.Equal(changed.Items, stored.Items);
        Assert.Equal(kept.Order(), await KeysAsync([.. kept, .. removed]));
    }

    [Fact]
    public async Task Delete_RemovesListAndItsProgressOnly()
    {
        var list = List("one", "drop");
        var other = List("two", "drop");
        await Lists.SaveAsync(list, None);
        await Lists.SaveAsync(other, None);
        string[] kept = [Key(other, "drop"), "preposition:arrive-at"];
        string[] removed = [Key(list, "drop"), WordList.GetKeyPrefix(list.Id) + "a_%"];
        await SaveProgressAsync([.. kept, .. removed]);

        await Lists.DeleteAsync(Guid.NewGuid(), None);
        Assert.Equal(2, (await Lists.GetAllAsync(None)).Count);
        await Lists.DeleteAsync(list.Id, None);

        Assert.Equal(other.Id, Assert.Single(await Lists.GetAllAsync(None)).Id);
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM WordListItems"));
        Assert.Equal(kept.Order(), await KeysAsync([.. kept, .. removed]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveOrDelete_WhenProgressDeletionFails_ChangesNothing(bool isDelete)
    {
        var list = List("one", "drop");
        await Lists.SaveAsync(list, None);
        await SaveProgressAsync(Key(list, "drop"));
        Execute("CREATE TRIGGER Keep BEFORE DELETE ON MemorizationProgress BEGIN SELECT RAISE(ABORT, 'no'); END");

        var error = await Assert.ThrowsAsync<StorageException>(() => isDelete
            ? Lists.DeleteAsync(list.Id, None)
            : Lists.SaveAsync(list with { Name = "new", Items = [] }, None));

        Assert.Equal(StorageError.OperationFailed, error.Error);
        var stored = await Lists.GetAsync(list.Id, None);
        Assert.Equal("one", stored!.Name);
        Assert.Equal(list.Items, stored.Items);
    }

    [Fact]
    public async Task WordLists_EmptyWordRow_IsSkipped()
    {
        var list = List("one", "first", "second");
        await Lists.SaveAsync(list, None);

        Execute("UPDATE WordListItems SET English = ' ' WHERE Position = 0");

        Assert.Equal("second", Assert.Single((await Lists.GetAsync(list.Id, None))!.Items).English);
    }

    [Fact]
    public async Task Progress_RoundTripsAndIsReplaced()
    {
        var first = new ItemProgress("k", 1, Noon.AddDays(1).ToOffset(TimeSpan.FromHours(3)), Noon, 1, 0);
        await Progress.SaveAsync(first, None);
        Assert.Equal(first, Assert.Single(await Progress.GetAsync(["k"], None)));

        var second = new ItemProgress("k", 0, Noon.AddDays(2), Noon.AddDays(2), 1, 1);
        await Progress.SaveAsync(second, None);

        var restarted = CreateServices().GetRequiredService<IMemorizationProgressStore>();
        Assert.Equal(second, Assert.Single(await restarted.GetAsync(["k"], None)));
    }

    [Fact]
    public async Task Progress_ManyKeys_ExactCaseAndDuplicates()
    {
        var keys = Enumerable.Range(0, 1100).Select(index => $"k{index:D4}").ToList();
        foreach (var key in new[] { keys[0], keys[499], keys[500], keys[1099], "Case" })
        {
            await SaveProgressAsync(key);
        }

        var found = await KeysAsync([.. keys, keys[0], keys[500], "case", "CASE", "unknown"]);

        Assert.Equal([keys[0], keys[499], keys[500], keys[1099]], found);
        Assert.Equal(["Case"], await KeysAsync("Case", "Case"));
        Assert.Empty(await KeysAsync());
    }

    [Theory]
    [InlineData("Box = -1")]
    [InlineData("Box = 6")]
    [InlineData("DueAt = -1")]
    [InlineData("LastReviewedAt = 9223372036854775807")]
    public async Task Progress_BadRow_IsSkippedAndCanBeReplaced(string damage)
    {
        await SaveProgressAsync("good", "bad");

        Execute($"UPDATE MemorizationProgress SET {damage} WHERE Key = 'bad'");

        Assert.Equal(["good"], await KeysAsync("good", "bad"));
        await SaveProgressAsync("bad");
        Assert.Equal(["bad", "good"], await KeysAsync("good", "bad"));
    }

    [Fact]
    public async Task ConcurrentSaves_FromTwoInstances_AllSucceed()
    {
        var other = CreateServices();
        var otherProgress = other.GetRequiredService<IMemorizationProgressStore>();
        var list = List("one", "word");
        await Lists.SaveAsync(list, None);

        await Task.WhenAll(Enumerable.Range(0, 20).Select(index => Task.Run(async () =>
        {
            await (index % 2 == 0 ? Progress : otherProgress).SaveAsync(Item($"k{index % 3}"), None);
            await (index % 2 == 0 ? Lists : other.GetRequiredService<IWordListStore>()).SaveAsync(list, None);
        })));

        Assert.Equal(["k0", "k1", "k2"], await KeysAsync("k0", "k1", "k2"));
        Assert.Equal(list.Items, Assert.Single(await Lists.GetAllAsync(None)).Items);
    }

    [Fact]
    public async Task EveryMethod_DamagedFile_ThrowsStorageException()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        await File.WriteAllTextAsync(_path, string.Concat(Enumerable.Repeat("not a database ", 500)));

        foreach (var operation in Operations(None))
        {
            Assert.Equal(StorageError.OperationFailed, (await Assert.ThrowsAsync<StorageException>(operation)).Error);
        }
    }

    [Fact]
    public async Task EveryMethod_CancelledToken_StopsBeforeAnyWork()
    {
        foreach (var operation in Operations(new CancellationToken(canceled: true)))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(operation);
        }

        Assert.False(File.Exists(_path));
    }

    [Fact]
    public async Task ClearHistory_RemovesProgressAndKeepsWordLists()
    {
        var list = List("one", "word");
        await Lists.SaveAsync(list, None);
        await SaveProgressAsync(Key(list, "word"), "irregular-verb:go");

        await _services.GetRequiredService<ILearningHistory>().ClearAsync(None);

        Assert.Empty(await KeysAsync(Key(list, "word"), "irregular-verb:go"));
        Assert.Equal(list.Items, Assert.Single(await Lists.GetAllAsync(None)).Items);
    }

    [Fact]
    public async Task WordsInUseAttempt_RoundTrips()
    {
        var history = _services.GetRequiredService<ILearningHistory>();
        var exercise = new Exercise
        {
            Topic = GrammarTopic.Vocabulary, Difficulty = DifficultyLevel.B1, Type = ExerciseType.WordsInUse,
            Question = "She ___ (go) home.", ExpectedAnswer = "went", Explanation = "Минулий час.",
            Tags = ["vocabulary", "WordsInUse", "go"]
        };
        var attempt = new ExerciseAttempt
        {
            ExerciseId = exercise.Id, TopicId = exercise.Topic.Id, ExerciseType = exercise.Type,
            Difficulty = exercise.Difficulty, Question = exercise.Question, UserAnswer = "went",
            CorrectedAnswer = "went", Verdict = AnswerVerdict.Correct, CompletedAt = Noon
        };

        await history.SaveExercisesAsync([exercise], None);
        await history.SaveAttemptAsync(attempt, None);

        var stored = Assert.Single(await history.GetAttemptsAsync(null, None));
        Assert.Equal(attempt with { Mistakes = stored.Mistakes }, stored);
    }

    private Func<Task>[] Operations(CancellationToken token) =>
    [
        () => Lists.GetAllAsync(token),
        () => Lists.GetAsync(Guid.NewGuid(), token),
        () => Lists.SaveAsync(List("one", "word"), token),
        () => Lists.DeleteAsync(Guid.NewGuid(), token),
        () => Progress.GetAsync(["k"], token),
        () => Progress.SaveAsync(Item("k"), token)
    ];

    private static WordList List(string name, params string[] words) =>
        new() { Name = name, Items = words.Select(word => new WordEntry(word)).ToList() };

    private static string Key(WordList list, string english) => WordList.GetItemKey(list.Id, english);

    private static ItemProgress Item(string key) => new(key, 1, Noon.AddDays(1), Noon, 1, 0);

    private async Task SaveProgressAsync(params string[] keys)
    {
        foreach (var key in keys)
        {
            await Progress.SaveAsync(Item(key), None);
        }
    }

    private async Task<IEnumerable<string>> KeysAsync(params string[] keys) =>
        (await Progress.GetAsync(keys, None)).Select(item => item.Key).Order().ToList();

    private ServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddInfrastructureServices();
        // The later registration wins, so the folder of the user is never opened.
        services.AddSingleton(new LearningDatabaseOptions { DatabasePath = _path });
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
}
