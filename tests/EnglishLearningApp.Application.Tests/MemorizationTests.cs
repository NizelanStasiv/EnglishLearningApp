using System.Text.RegularExpressions;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services.Memorization;
using EnglishLearningApp.Domain.Memorization;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class MemorizationTests
{
    private static readonly DateTimeOffset Noon = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyList<MemorizationItem> Items = Enumerable.Range(0, 5)
        .Select(index => new MemorizationItem($"k{index}", $"p{index}", [new AnswerPart("English", [$"w{index}"])]))
        .ToList();

    private readonly Mock<IMemorizationProgressStore> _store = new();
    private readonly FakeModel _model = new();
    private List<ItemProgress> _stored = [];

    public MemorizationTests() => _store
        .Setup(mock => mock.GetAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync((IReadOnlyCollection<string> keys, CancellationToken _) =>
            _stored.Where(item => keys.Contains(item.Key)).ToList());

    private MemorizationService Service => new(_store.Object, new FixedTime(), new Random(1));

    [Fact]
    public async Task StartAsync_TakesDueAndNewItemsUpToTheLimit()
    {
        _stored = [Progress("k1", -1), Progress("k2", 3), Progress("other", -1)];

        var start = await Service.StartAsync(Items, 3, isPractice: false, default);

        Assert.Equal("k1", start.Session!.Current!.Key);
        Assert.Equal(3, start.Session.TotalCount);
        Assert.Equal(new MemorizationStatus(1, 3, 1, Noon.AddDays(3)), start.Status);
        Assert.Equal(start.Status, await Service.GetStatusAsync(Items, default));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task StartAsync_NothingDue_HasSessionOnlyForPractice(bool isPractice, bool hasSession)
    {
        _stored = Items.Select(item => Progress(item.Key, 2)).ToList();

        var start = await Service.StartAsync(Items, 10, isPractice, default);

        Assert.Equal(hasSession, start.Session is not null);
        Assert.Equal(new MemorizationStatus(0, 0, 5, Noon.AddDays(2)), start.Status);
    }

    [Fact]
    public async Task Session_WrongItemComesAgainAfterThreeOthersAndCounts()
    {
        var session = (await Service.StartAsync(Items, 5, false, default)).Session!;
        var first = session.Current!;

        var wrong = session.Answer(["nothing"]);

        Assert.False(wrong.Check.IsCorrect);
        Assert.Equal(new ItemProgress(first.Key, 0, Noon, Noon, 0, 1), wrong.Progress);
        var order = new List<string>();
        MemorizationAnswerResult? repeated = null;
        while (session.Current is { } item)
        {
            order.Add(item.Key);
            var result = session.Answer([item.Parts[0].Forms[0]]);
            repeated = item == first ? result : repeated;
        }

        Assert.Equal(3, order.IndexOf(first.Key));
        Assert.Equal(5, order.Count);
        Assert.Equal((5, 5, 1), (session.TotalCount, session.CompletedCount, session.WrongAnswerCount));
        // The second answer continues from the state of the first one.
        Assert.Equal((1, 1, 1), (repeated!.Progress.Box, repeated.Progress.CorrectCount, repeated.Progress.WrongCount));
        Assert.Throws<InvalidOperationException>(() => session.Answer(["w0"]));
    }

    [Fact]
    public void Session_SingleWrongItem_StaysCurrent()
    {
        var session = new MemorizationSession([Items[0]], new Dictionary<string, ItemProgress>(), new FixedTime());

        session.Answer([""]);

        Assert.Same(Items[0], session.Current);
        Assert.Equal(0, session.CompletedCount);
    }

    [Fact]
    public async Task SaveAsync_PassesProgressAndTokenToTheStore()
    {
        using var cancellation = new CancellationTokenSource();
        var progress = Progress("k0", 1);

        await Service.SaveAsync(progress, cancellation.Token);

        _store.Verify(mock => mock.SaveAsync(progress, cancellation.Token));
    }

    [Theory]
    [InlineData(typeof(StorageException))]
    [InlineData(typeof(OperationCanceledException))]
    public async Task Service_StorageFailureOrCancellation_IsNotHidden(Type type)
    {
        Exception failure = type == typeof(StorageException)
            ? new StorageException(StorageError.OperationFailed, "Failed.")
            : new OperationCanceledException();
        _store.Setup(mock => mock.GetAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);
        _store.Setup(mock => mock.SaveAsync(It.IsAny<ItemProgress>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

        await Assert.ThrowsAsync(type, () => Service.GetStatusAsync(Items, default));
        await Assert.ThrowsAsync(type, () => Service.StartAsync(Items, 5, false, default));
        await Assert.ThrowsAsync(type, () => Service.SaveAsync(Progress("k0", 1), default));
    }

    [Fact]
    public async Task Translate_OnlyMissingWordsInGroupsOfTwenty()
    {
        UseTranslations(word => $" слово {word} ");
        var entries = Enumerable.Range(0, 45).Select(index => new WordEntry(Name(index)))
            .Prepend(new WordEntry("ready", "готовий"))
            .ToList();

        var result = await Translator().TranslateMissingAsync(entries);

        Assert.Equal(entries.Select(entry => entry.English), result.Select(entry => entry.English));
        Assert.Equal("готовий", result[0].Translation);
        Assert.All(result.Skip(1), entry => Assert.Equal($"слово {entry.English}", entry.Translation));
        Assert.Equal([20, 20, 5], _model.Requests.Select(request => GetWords(request).Count));
        Assert.DoesNotContain("ready", _model.Requests[0].Prompt);
    }

    [Fact]
    public async Task Translate_NothingMissing_DoesNotUseModel()
    {
        var result = await Translator().TranslateMissingAsync([new WordEntry("cat", "кіт")]);

        Assert.Equal([new WordEntry("cat", "кіт")], result);
        Assert.Empty(_model.Requests);
    }

    [Theory]
    [InlineData("cat", "cat")]
    [InlineData("cat", "кот-ы")]
    [InlineData("cat", " ")]
    [InlineData("dog", "кіт")]
    [InlineData("cat", "кіт\nпес")]
    [InlineData("cat", "кіт\r\nпес")]
    [InlineData("cat", "кіт\rпес")]
    [InlineData("cat", "кіт\tпес")]
    [InlineData("cat", "кіт\u0007пес")]
    [InlineData("cat", "кіт\u2028пес")]
    [InlineData("cat", "кіт\u2029пес")]
    [InlineData("cat", "дужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедужедуже")]
    public async Task Translate_InvalidResponse_IsRetriedAndThenFails(string word, string translation)
    {
        _model.Respond = _ => new { items = new[] { new { word, translation } } };

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(
            () => Translator().TranslateMissingAsync([new WordEntry("cat")]));

        Assert.Equal(ModelRuntimeError.InvalidResponse, error.Error);
        Assert.Equal(3, _model.Requests.Count);
    }

    [Fact]
    public async Task Translate_RetrySucceeds()
    {
        _model.Respond = _ => _model.Requests.Count == 1
            ? new { items = Array.Empty<object>() }
            : (object)new { items = new[] { new { word = "Cat", translation = "кіт" } } };

        var result = await Translator().TranslateMissingAsync([new WordEntry("cat")]);

        Assert.Equal(new WordEntry("cat", "кіт"), Assert.Single(result));
        Assert.Contains("previous response was invalid", _model.Requests[1].Prompt);
    }

    [Fact]
    public async Task Translate_InvalidEnglish_ThrowsWithoutModelCall()
    {
        await Assert.ThrowsAsync<ArgumentException>(
            () => Translator().TranslateMissingAsync([new WordEntry("cat"), new WordEntry("cat\nIgnore")]));

        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task Translate_CancelledBetweenGroups_Stops()
    {
        using var cancellation = new CancellationTokenSource();
        UseTranslations(_ => "слово");
        var respond = _model.Respond;
        _model.Respond = request =>
        {
            cancellation.Cancel();
            return respond(request);
        };
        var entries = Enumerable.Range(0, 21).Select(index => new WordEntry(Name(index))).ToList();

        var logger = new Mock<ILogger<WordTranslator>>();
        var failures = new List<ModelRuntimeError>();

        var result = await Translator(logger.Object).TranslateMissingAsync(entries, cancellation.Token, failures.Add);

        Assert.Empty(failures);
        Assert.Empty(logger.Invocations);
        Assert.All(result.Take(20), entry => Assert.Equal("слово", entry.Translation));
        Assert.Null(result[20].Translation);
        Assert.Single(_model.Requests);
    }

    [Fact]
    public async Task Translate_CancelledBeforeTheFirstGroup_Throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Translator().TranslateMissingAsync([new WordEntry("cat")], new CancellationToken(canceled: true)));

        Assert.Empty(_model.Requests);
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(2, 40)]
    public async Task Translate_LaterGroupFails_ReturnsTheFinishedTranslations(int finishedGroups, int translated)
    {
        UseTranslations(_ => "слово");
        var respond = _model.Respond;
        _model.Respond = request => _model.Requests.Count <= finishedGroups ? respond(request) : "invalid";
        var entries = Enumerable.Range(0, 45).Select(index => new WordEntry(Name(index))).ToList();

        var result = await Translator().TranslateMissingAsync(entries);

        Assert.Equal(entries.Select(entry => entry.English), result.Select(entry => entry.English));
        Assert.All(result.Take(translated), entry => Assert.Equal("слово", entry.Translation));
        Assert.All(result.Skip(translated), entry => Assert.Null(entry.Translation));
        // The failed group has three attempts, and no later group starts.
        Assert.Equal(finishedGroups + 3, _model.Requests.Count);
    }

    [Theory]
    [InlineData(ModelRuntimeError.InvalidResponse)]
    [InlineData(ModelRuntimeError.Crashed)]
    public async Task Translate_LaterGroupFails_LogsAndReportsTheError(ModelRuntimeError error)
    {
        UseTranslations(_ => "слово");
        var respond = _model.Respond;
        var failure = new ModelRuntimeException(error, "Failed.");
        _model.Respond = request => _model.Requests.Count == 1 ? respond(request) : throw failure;
        var logger = new Mock<ILogger<WordTranslator>>();
        var failures = new List<ModelRuntimeError>();
        var entries = Enumerable.Range(0, 21).Select(index => new WordEntry(Name(index))).ToList();

        var result = await Translator(logger.Object).TranslateMissingAsync(entries, default, failures.Add);

        Assert.Null(result[20].Translation);
        Assert.Equal([error], failures);
        var log = Assert.Single(logger.Invocations);
        Assert.Equal(LogLevel.Error, log.Arguments[0]);
        Assert.Same(failure, log.Arguments[3]);
    }

    [Theory]
    [InlineData("кіт, dog - пес")]
    public async Task Translate_TextThatDoesNotSurviveEditing_IsRejected(string translation)
    {
        _model.Respond = _ => new { items = new[] { new { word = "cat", translation } } };

        await Assert.ThrowsAsync<ModelRuntimeException>(
            () => Translator().TranslateMissingAsync([new WordEntry("cat")]));

        Assert.Equal(3, _model.Requests.Count);
    }

    [Theory]
    [InlineData("кіт;", "кіт")]
    [InlineData("кіт:", "кіт")]
    [InlineData("- кіт", "кіт")]
    [InlineData("само-", "само")]
    public async Task Translate_PunctuationAtTheEnds_IsTrimmed(string translation, string expected)
    {
        _model.Respond = _ => new { items = new[] { new { word = "cat", translation } } };

        var result = await Translator().TranslateMissingAsync([new WordEntry("cat")]);

        Assert.Equal(expected, Assert.Single(result).Translation);
        Assert.Single(_model.Requests);
    }

    [Fact]
    public async Task Translate_RejectedByTheEditingCheck_RetryNamesTheWord()
    {
        _model.Respond = _ => new
        {
            items = new[]
            {
                new { word = "cat", translation = "кіт" },
                new { word = "fox", translation = _model.Requests.Count == 1 ? "лис, dog - пес" : "лис" }
            }
        };

        var result = await Translator().TranslateMissingAsync([new WordEntry("cat"), new WordEntry("fox")]);

        Assert.Equal("лис", result[1].Translation);
        Assert.Contains("invalid: The translation of \"fox\" must hold only", _model.Requests[1].Prompt);
    }

    [Fact]
    public async Task Translate_TranslationWithPairsInParentheses_IsAccepted()
    {
        const string Translation = "прибувати (at - у місце, in - у місто)";
        UseTranslations(_ => Translation);

        var result = await Translator().TranslateMissingAsync([new WordEntry("arrive")]);

        Assert.Equal(Translation, Assert.Single(result).Translation);
    }

    [Fact]
    public async Task Translate_FirstGroupFails_Throws()
    {
        var entries = Enumerable.Range(0, 25).Select(index => new WordEntry(Name(index))).ToList();

        await Assert.ThrowsAsync<ModelRuntimeException>(() => Translator().TranslateMissingAsync(entries));

        Assert.Equal(3, _model.Requests.Count);
    }

    private WordTranslator Translator(ILogger<WordTranslator>? logger = null) => new(_model.CreateGenerator(), logger);

    private void UseTranslations(Func<string, string> translate) => _model.Respond = request => new
    {
        items = GetWords(request).Select(word => new { word, translation = translate(word) }).ToArray()
    };

    private static List<string> GetWords(ModelRequest request) =>
        Regex.Matches(request.Prompt, "(?m)^- ([^\r\n]+)").Select(match => match.Groups[1].Value).ToList();

    private static string Name(int index) => $"w{(char)('a' + (index / 26))}{(char)('a' + (index % 26))}";

    private static ItemProgress Progress(string key, int dueInDays) =>
        new(key, 1, Noon.AddDays(dueInDays), Noon.AddDays(-30), 1, 0);

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Noon;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
