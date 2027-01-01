using System.Text.RegularExpressions;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services.Learning;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class TenseGenerationTests
{
    private static readonly GrammarTense[] ThreeTenses =
        [GrammarTense.PastSimple, GrammarTense.PastContinuous, GrammarTense.PastPerfect];

    private readonly FakeModel _model = new();

    /// <summary>The tense that the fake model gave to each sentence.</summary>
    private readonly Dictionary<string, string> _sentenceTenses = [];

    private int _sentences;

    /// <summary>The tense that the second check reports, from the expected one. Null omits the field.</summary>
    private Func<string, string?> _seenTense = tense => tense;

    private string _padding = string.Empty;

    public TenseGenerationTests() => _model.Respond = Answer;

    private IEnumerable<ModelRequest> Generations => _model.Requests.Where(IsGeneration);

    [Fact]
    public async Task Generate_TwentyExercises_UsesBatchesAndBalancesTenses()
    {
        var progress = new Progress();

        var result = await GenerateAsync(20, ThreeTenses, progress: progress);

        Assert.Equal(20, result.Exercises.Count);
        Assert.Equal([5, 5, 5, 5], Generations.Select(GetCount));
        Assert.Equal([6, 7, 7], result.Exercises.GroupBy(item => item.Tense).Select(group => group.Count()).Order());
        Assert.All(result.Exercises, item =>
        {
            Assert.Equal(_sentenceTenses[item.ExpectedAnswer], item.Tense!.Name);
            Assert.Equal(["past-tenses", "SentenceCorrection", item.Tense.Id], item.Tags);
        });
        Assert.Equal([5, 10, 15, 20], progress.Values);
    }

    [Fact]
    public async Task Generate_WithoutTenses_HasNoTenseAndNoTenseQuestion()
    {
        var result = await GenerateAsync(7, []);

        Assert.Equal([5, 2], Generations.Select(GetCount));
        Assert.All(result.Exercises, item =>
        {
            Assert.Null(item.Tense);
            Assert.Equal(2, item.Tags.Count);
        });
        Assert.All(_model.Requests, request => Assert.DoesNotContain("\"tense\"", request.JsonSchema));
    }

    [Fact]
    public async Task Generate_MoreTensesThanExercises_TakesARandomSubset()
    {
        var seen = new HashSet<GrammarTense>();
        for (var run = 0; run < 40; run++)
        {
            var result = await GenerateAsync(2, [.. ThreeTenses, GrammarTense.PastPerfectContinuous]);

            Assert.Equal(2, result.Exercises.Select(item => item.Tense).Distinct().Count());
            seen.UnionWith(result.Exercises.Select(item => item.Tense!));
        }

        Assert.Equal(4, seen.Count);
    }

    [Fact]
    public async Task Generate_RejectedTense_IsAskedAgain()
    {
        var isRejected = false;
        _seenTense = tense =>
        {
            if (tense != "Past Perfect" || isRejected)
            {
                return tense;
            }

            isRejected = true;
            return "Other";
        };

        var result = await GenerateAsync(3, ThreeTenses);

        Assert.Equal(3, result.Exercises.Select(item => item.Tense).Distinct().Count());
        var second = Generations.Last();
        Assert.Equal(1, GetCount(second));
        Assert.Contains("Exercise 1: Past Perfect", second.Prompt);
    }

    [Fact]
    public async Task Generate_TenseThatAlwaysFails_DoesNotBlockTheOthers()
    {
        _seenTense = tense => tense == "Past Simple" ? "Other" : tense;

        for (var run = 0; run < 20; run++)
        {
            var result = await GenerateAsync(1, [GrammarTense.PastSimple, GrammarTense.PastPerfect]);

            Assert.Equal(GrammarTense.PastPerfect, Assert.Single(result.Exercises).Tense);
        }
    }

    [Theory]
    [InlineData("Past Continuous")]
    [InlineData("Other")]
    [InlineData(null)]
    public async Task Generate_ModelSeesAnotherTense_RejectsInAllRounds(string? seen)
    {
        _seenTense = _ => seen;

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(
            () => GenerateAsync(1, [GrammarTense.PastSimple]));

        Assert.Equal(ModelRuntimeError.InvalidResponse, error.Error);
        Assert.Equal(3, Generations.Count());
    }

    [Theory]
    [InlineData(5)]
    [InlineData(11)]
    [InlineData(20)]
    public async Task Generate_NothingValid_StopsAfterThreeEmptyRounds(int count)
    {
        _seenTense = _ => "Other";

        await Assert.ThrowsAsync<ModelRuntimeException>(() => GenerateAsync(count, [GrammarTense.PastSimple]));

        Assert.Equal(3, Generations.Count());
    }

    [Fact]
    public async Task Generate_OneOfThreeTensesAlwaysFails_StillGivesTwentyExercises()
    {
        _seenTense = tense => tense == "Past Simple" ? "Other" : tense;

        for (var run = 0; run < 20; run++)
        {
            _model.Requests.Clear();

            var result = await GenerateAsync(20, ThreeTenses);

            Assert.Equal(20, result.Exercises.Count);
            Assert.DoesNotContain(result.Exercises, item => item.Tense == GrammarTense.PastSimple);
            var failed = 0;
            foreach (var request in Generations)
            {
                var places = Regex.Matches(request.Prompt, @"(?m)^Exercise \d+: Past Simple\r?$").Count;
                // After three failures, the tense takes at most one place.
                Assert.True(failed < 3 || places <= 1, $"{places} places after {failed} failures");
                failed += places;
            }
        }
    }

    [Fact]
    public async Task Generate_TenseWithMoreSuccessesThanRejections_Recovers()
    {
        for (var run = 0; run < 20; run++)
        {
            var rejected = 0;
            _seenTense = tense => tense == "Past Simple" && rejected < 3 && ++rejected > 0 ? "Other" : tense;

            var result = await GenerateAsync(20, [GrammarTense.PastSimple, GrammarTense.PastPerfect]);

            Assert.Equal(20, result.Exercises.Count);
            Assert.Null(result.Error);
            // A tense that stays limited to one place per batch would get only 4 or 5.
            Assert.InRange(result.Exercises.Count(item => item.Tense == GrammarTense.PastSimple), 6, 14);
        }
    }

    [Fact]
    public async Task Generate_InvalidResponseRound_DoesNotCountAsAttempts()
    {
        _model.Respond = request => IsGeneration(request) && Generations.Count() <= 3 ? "invalid" : Answer(request);

        for (var run = 0; run < 20; run++)
        {
            _model.Requests.Clear();

            await GenerateAsync(20, [GrammarTense.PastSimple, GrammarTense.PastPerfect]);

            // The three attempts of the first round are invalid. The next request is the second round.
            var second = Generations.ElementAt(3).Prompt;
            Assert.InRange(Regex.Matches(second, @"(?m)^Exercise \d+: Past Simple\r?$").Count, 2, 3);
        }
    }

    [Fact]
    public async Task Generate_EmptyRoundsThatAreNotInARow_DoNotStop()
    {
        _seenTense = tense => Generations.Count() is 3 or 6 ? tense : "Other";

        var result = await GenerateAsync(20, [GrammarTense.PastSimple]);

        Assert.Equal(10, result.Exercises.Count);
        Assert.Equal(9, Generations.Count());
    }

    [Theory]
    [InlineData(ExerciseType.SentenceCorrection)]
    [InlineData(ExerciseType.MultipleChoice)]
    public async Task Check_AsksForTheTenseWithoutTheExpectedOne(ExerciseType type)
    {
        await GenerateAsync(1, [GrammarTense.PastPerfect], type: type);

        var check = _model.Requests[1];
        Assert.Contains("tense: the tense of the main verb", check.Prompt);
        Assert.DoesNotContain("Past Perfect", check.Prompt);
        Assert.Contains("\"Past Perfect\", \"Past Perfect Continuous\"", check.JsonSchema);
        Assert.Contains("\"Other\"", check.JsonSchema);
    }

    [Theory]
    [InlineData(ExerciseType.MultipleChoice)]
    [InlineData(ExerciseType.FillInTheBlank)]
    public async Task Check_VerbTopicBlank_UsesRulesAndNotTheModel(ExerciseType type)
    {
        var generation = 0;
        _model.Respond = request =>
        {
            if (!IsGeneration(request))
            {
                return request.Prompt.StartsWith("Solve")
                    ? new
                    {
                        items = new[]
                        {
                            new
                            {
                                correctOptions = Regex.Matches(request.Prompt, @"(?m)^([A-D])\) was\r?$")
                                    .Select(match => match.Groups[1].Value).ToArray()
                            }
                        }
                    }
                    : (object)new { items = new[] { new { isQuestionValid = true, isAnswerCorrect = true } } };
            }

            var answer = ++generation == 1 ? "is" : "was";
            var item = new { question = $"Case {generation}: I ___ there.", answer, explanation = "Пояснення." };
            return type == ExerciseType.MultipleChoice
                ? new { items = new[] { new { item.question, choices = new[] { "is", "was", "are", "am" }, item.answer, item.explanation } } }
                : (object)new { items = new[] { item } };
        };

        var result = await GenerateAsync(1, [GrammarTense.PastSimple], type: type, topicId: GrammarTopic.ToBeId);

        Assert.Equal("was", Assert.Single(result.Exercises).ExpectedAnswer);
        // The first answer is rejected before the second check.
        Assert.Equal(3, _model.Requests.Count);
        Assert.DoesNotContain("tense:", _model.Requests[2].Prompt);
        Assert.DoesNotContain("\"tense\"", _model.Requests[2].JsonSchema);
        Assert.Contains("the verb \"to be\"", _model.Requests[0].Prompt);
        Assert.Contains("Exercise 1: Past Simple", _model.Requests[0].Prompt);
    }

    [Fact]
    public async Task Check_SelectTense_ComparesTheAnswerWithTheTense()
    {
        var generation = 0;
        _model.Respond = request =>
        {
            if (!IsGeneration(request))
            {
                return new
                {
                    items = new[]
                    {
                        new
                        {
                            correctOptions = Regex.Matches(request.Prompt, @"(?m)^([A-D])\) Past Simple\r?$")
                                .Select(match => match.Groups[1].Value).ToArray()
                        }
                    }
                };
            }

            generation++;
            var answer = generation == 1 ? "Past Perfect" : "Past Simple";
            string[] choices = ["Past Simple", "Past Perfect", "Present Simple", "Future Simple"];
            return new
            {
                items = new[]
                {
                    new { question = $"Case {generation}: I ___ (go) then.", choices, answer, explanation = "Пояснення." }
                }
            };
        };

        var result = await GenerateAsync(1, [GrammarTense.PastSimple], type: ExerciseType.SelectCorrectTense);

        Assert.Equal("Past Simple", Assert.Single(result.Exercises).ExpectedAnswer);
        Assert.Equal(3, _model.Requests.Count);
        Assert.DoesNotContain("tense:", _model.Requests[2].Prompt);
    }

    [Fact]
    public async Task Generate_InvalidResponseInLaterBatch_GivesPartialResult()
    {
        _model.Respond = request => Generations.Count() > 1 ? "invalid" : Answer(request);

        var result = await GenerateAsync(12, ThreeTenses);

        Assert.Equal((5, 12), (result.Exercises.Count, result.RequestedCount));
    }

    [Theory]
    [InlineData(new[] { 2 }, 20)]
    [InlineData(new[] { 2, 4 }, 20)]
    [InlineData(new[] { 1 }, 20)]
    [InlineData(new[] { 2, 3 }, 5)]
    public async Task Generate_InvalidResponse_ContinuesOnceAndStopsAfterTwoInARow(int[] invalidRounds, int expected)
    {
        var round = 0;
        _model.Respond = request =>
        {
            // A retry of the same round has the problem in its prompt.
            if (IsGeneration(request) && !request.Prompt.Contains("previous response was invalid"))
            {
                round++;
            }

            return IsGeneration(request) && invalidRounds.Contains(round) ? "invalid" : Answer(request);
        };

        var result = await GenerateAsync(20, ThreeTenses);

        Assert.Equal(expected, result.Exercises.Count);
        Assert.Null(result.Error);
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(2, 5)]
    [InlineData(3, 10)]
    public async Task Generate_RuntimeError_KeepsTheAcceptedExercisesOrThrows(int failedRound, int? expected)
    {
        var failure = new ModelRuntimeException(ModelRuntimeError.Crashed, "Crashed.");
        _model.Respond = request =>
            IsGeneration(request) && Generations.Count() == failedRound ? throw failure : Answer(request);

        if (expected is null)
        {
            Assert.Same(failure, await Assert.ThrowsAsync<ModelRuntimeException>(() => GenerateAsync(20, ThreeTenses)));
        }
        else
        {
            var result = await GenerateAsync(20, ThreeTenses);

            Assert.Equal((expected.Value, 20), (result.Exercises.Count, result.RequestedCount));
            Assert.Equal(ModelRuntimeError.Crashed, result.Error);
        }

        Assert.Equal(failedRound, Generations.Count());
    }

    [Theory]
    [InlineData(GrammarTopic.ToBeId)]
    [InlineData(GrammarTopic.DoId)]
    [InlineData("past-tenses")]
    public async Task Prompt_HasOnePatternForEachTenseOfVerbTopicsOnly(string topicId)
    {
        var topic = GrammarTopic.All.Single(item => item.Id == topicId);
        var tenses = topic.SupportedTenses.ToArray();
        _model.Respond = _ => "invalid";

        // Every tense gets a batch of its own, and then a batch repeats one tense.
        foreach (var tense in tenses)
        {
            _model.Requests.Clear();

            await Assert.ThrowsAsync<ModelRuntimeException>(() => GenerateAsync(3, [tense], topicId: topicId));

            var lines = Regex.Matches(_model.Requests[0].Prompt, @"(?m)^  Pattern: (.+?)\r?$");
            if (topicId == "past-tenses")
            {
                Assert.Empty(lines);
            }
            else
            {
                Assert.Single(lines);
            }
        }

        _model.Requests.Clear();
        await Assert.ThrowsAsync<ModelRuntimeException>(() => GenerateAsync(5, tenses[..3], topicId: topicId));

        var patterns = Regex.Matches(_model.Requests[0].Prompt, @"(?m)^  Pattern: (.+?)\r?$")
            .Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(topicId == "past-tenses" ? 0 : 3, patterns.Distinct().Count());
        Assert.Equal(topicId == "past-tenses" ? 0 : 3, patterns.Count);
    }

    [Fact]
    public async Task Generate_CancelledInLaterBatch_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        var progress = new Progress
        {
            OnReport = value =>
            {
                if (value == 10)
                {
                    cancellation.Cancel();
                }
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => GenerateAsync(20, ThreeTenses, progress: progress, token: cancellation.Token));

        Assert.Equal([5, 10], progress.Values);
        Assert.Equal(2, Generations.Count());
    }

    [Fact]
    public async Task Generate_LongSentences_KeepsOnlyTheNewestUsedTexts()
    {
        _padding = new string('a', 250);

        await GenerateAsync(20, []);

        var used = Generations.Last().Prompt.Split("Do not repeat these sentences:")[1]
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line[2..])
            .ToList();
        Assert.InRange(used.Sum(text => text.Length), 2700, 3000);
        Assert.Contains(" 15.", used[^1]);
        Assert.DoesNotContain(used, text => text.EndsWith(" 1."));
    }

    [Theory]
    [InlineData(ExerciseGenerationRequest.MaximumCount + 1, "past-tenses", "past-simple", null)]
    [InlineData(0, "past-tenses", "past-simple", null)]
    [InlineData(5, "past-tenses", "present-simple", null)]
    [InlineData(5, "modal-verbs", "past-simple", null)]
    [InlineData(5, "vocabulary", "past-simple", "go")]
    public async Task Generate_InvalidRequest_ThrowsWithoutModelCall(int count, string topicId, string tense, string? word)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => GenerateAsync(
            count,
            [GrammarTense.All.Single(item => item.Id == tense)],
            type: word is null ? ExerciseType.SentenceCorrection : ExerciseType.WordsInUse,
            topicId: topicId,
            words: word is null ? [] : [word]));

        Assert.Empty(_model.Requests);
    }

    private static bool IsGeneration(ModelRequest request) => request.Prompt.StartsWith("Create ");

    private static int GetCount(ModelRequest request) =>
        int.Parse(Regex.Match(request.Prompt, @"^Create (\d+)").Groups[1].Value);

    /// <summary>Correct sentence correction or multiple choice exercises, and a second check that accepts them.</summary>
    private object Answer(ModelRequest request)
    {
        if (IsGeneration(request))
        {
            var tenses = Regex.Matches(request.Prompt, @"(?m)^Exercise \d+: ([A-Za-z ]+?)\r?$")
                .Select(match => match.Groups[1].Value).ToList();
            var isChoice = request.JsonSchema!.Contains("\"choices\"");
            var items = Enumerable.Range(0, GetCount(request)).Select(index =>
            {
                var number = ++_sentences;
                var question = isChoice ? $"I ___ home {_padding} {number}." : $"I goed home {_padding} {number}.";
                var answer = isChoice ? "went" : $"I went home {_padding} {number}.";
                if (tenses.Count > 0)
                {
                    _sentenceTenses[isChoice ? question : answer] = tenses[index];
                }

                return (object)(isChoice
                    ? new { question, choices = new[] { "went", "go", "gone", "goes" }, answer, explanation = "Пояснення." }
                    : new { question, answer, explanation = "Пояснення." });
            }).ToArray();
            return new { items };
        }

        var prefix = request.Prompt.StartsWith("Solve") ? @"(?m)^Exercise \d+\..*\n(.*?)\r?$" : @"(?m)^Answer: (.*?)\r?$";
        return new
        {
            items = Regex.Matches(request.Prompt, prefix).Select(match =>
            {
                var sentence = match.Groups[1].Value;
                var tense = _sentenceTenses.TryGetValue(sentence, out var expected) ? _seenTense(expected) : null;
                var letter = Regex.Match(request.Prompt[match.Index..], @"(?m)^([A-D])\) went\r?$").Groups[1].Value;
                return new
                {
                    isQuestionValid = true, isAnswerCorrect = true, correctOptions = new[] { letter }, tense
                };
            }).ToArray()
        };
    }

    private Task<ExerciseGenerationResult> GenerateAsync(
        int count,
        GrammarTense[] tenses,
        ExerciseType type = ExerciseType.SentenceCorrection,
        string topicId = "past-tenses",
        string[]? words = null,
        IProgress<int>? progress = null,
        CancellationToken token = default) =>
        new ExerciseGenerator(_model.CreateGenerator(), NullLogger<ExerciseGenerator>.Instance).GenerateAsync(
            new ExerciseGenerationRequest
            {
                Level = DifficultyLevel.B1, Topic = GrammarTopic.All.Single(topic => topic.Id == topicId), Type = type,
                Count = count, Tenses = tenses, Words = words ?? []
            },
            ExplanationLanguage.Ukrainian,
            token,
            progress);

    private sealed class Progress : IProgress<int>
    {
        public List<int> Values { get; } = [];

        public Action<int>? OnReport { get; init; }

        public void Report(int value)
        {
            Values.Add(value);
            OnReport?.Invoke(value);
        }
    }
}
