using System.Text.Json;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services.Learning;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class AIServiceTests
{
    private readonly Queue<object> _responses = [];
    private readonly List<ModelRequest> _requests = [];

    [Fact]
    public async Task Generate_ReturnsVerifiedExercises()
    {
        Respond(Items(Choice("I ___ him yesterday."), Choice("We ____ it last week.")), Options("saw"), Options("saw"));

        var result = await GenerateAsync(ExerciseType.MultipleChoice, 2);

        Assert.Equal(["I ___ him yesterday.", "We ___ it last week."], result.Exercises.Select(item => item.Question));
        Assert.All(result.Exercises, item => Assert.Equal(["past-tenses", "MultipleChoice"], item.Tags));
        Assert.Equal(2, _requests.Count);
    }

    [Fact]
    public async Task Generate_ReplacesAmbiguousAndInvalidExercises()
    {
        // The first exercise has two correct options. The second one has an answer outside the choices.
        Respond(
            Items(Choice("Have you ever ___ there?"), Choice("I ___ him.", answer: "looked")),
            Options("saw", "seen"),
            Items(Choice("I ___ him yesterday."), Choice("We ___ it last week.")),
            Options("saw"), Options("saw"));

        var result = await GenerateAsync(ExerciseType.MultipleChoice, 2);

        Assert.Equal(2, result.Exercises.Count);
        Assert.DoesNotContain(result.Exercises, item => item.Question.StartsWith("Have"));
        Assert.Contains("Have you ever ___ there?", _requests[2].Prompt);
    }

    [Fact]
    public async Task Generate_ChoiceCheck_DoesNotShowAnswer()
    {
        Respond(Items(Choice("I ___ him yesterday.")), Options("saw"));

        await GenerateAsync(ExerciseType.MultipleChoice, 1);

        Assert.DoesNotContain("Answer:", _requests[1].Prompt);
        Assert.Equal(0, _requests[1].Temperature);
    }

    [Fact]
    public async Task Generate_RejectsWrongAnswer()
    {
        var wrong = new { question = "She go home.", answer = "She going home.", explanation = "Пояснення." };
        var right = new { question = "He go home.", answer = "He goes home.", explanation = "Пояснення." };
        Respond(Items(wrong), Items(Review(false)), Items(right), Items(Review(true)));

        var exercise = Assert.Single((await GenerateAsync(ExerciseType.SentenceCorrection, 1)).Exercises);

        Assert.Equal("He goes home.", exercise.ExpectedAnswer);
    }

    [Fact]
    public async Task Generate_BuildSentence_MixesWordsOfAnswer()
    {
        Respond(Items(new { answer = "They went home late.", explanation = "Пояснення." }), Items(Review(true)));

        var exercise = Assert.Single((await GenerateAsync(ExerciseType.BuildSentenceFromWords, 1)).Exercises);

        Assert.NotEqual("they / went / home / late", exercise.Question);
        Assert.Equal(["home", "late", "they", "went"], exercise.Question.Split(" / ").Order());
    }

    [Fact]
    public async Task Generate_ReturnsShorterListAfterAllRounds()
    {
        Respond(Items(Choice("I ___ him yesterday."), Choice("Bad ___.", answer: "x")), Options("saw"));
        for (var round = 0; round < 3; round++)
        {
            Respond(Items(Choice("Bad ___.", answer: "x")));
        }

        var result = await GenerateAsync(ExerciseType.MultipleChoice, 2);

        Assert.Single(result.Exercises);
        Assert.Equal(2, result.RequestedCount);
    }

    [Fact]
    public async Task Generate_WhenNothingIsValid_Fails()
    {
        for (var round = 0; round < 4; round++)
        {
            Respond(Items(Choice("Bad ___.", answer: "x")));
        }

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => GenerateAsync(ExerciseType.MultipleChoice, 1));

        Assert.Equal(ModelRuntimeError.InvalidResponse, error.Error);
    }

    [Fact]
    public async Task Generate_RetriesInvalidJson()
    {
        Respond("""{"items":[{"question":""", Items(Choice("I ___ him yesterday.")), Options("saw"));

        Assert.Single((await GenerateAsync(ExerciseType.MultipleChoice, 1)).Exercises);

        Assert.Contains("previous response was invalid", _requests[1].Prompt);
    }

    [Theory]
    [MemberData(nameof(AllTypes))]
    public async Task Generate_EveryType_HasPromptAndValidSchema(ExerciseType type)
    {
        Respond("x", "x", "x");

        await Assert.ThrowsAsync<ModelRuntimeException>(() => GenerateAsync(type, 1));

        using var schema = JsonDocument.Parse(_requests[0].JsonSchema!);
        Assert.Equal("object", schema.RootElement.GetProperty("type").GetString());
    }

    public static TheoryData<ExerciseType> AllTypes() => [.. Enum.GetValues<ExerciseType>()];

    [Fact]
    public async Task Evaluate_KnownAnswer_DoesNotUseModel()
    {
        var result = await EvaluateAsync("She went home.");

        Assert.Equal(AnswerVerdict.Correct, result.Verdict);
        Assert.Equal(EvaluationSource.Rules, result.Source);
        Assert.Empty(_requests);
    }

    [Fact]
    public async Task Evaluate_OtherAnswer_UsesModel()
    {
        Respond(new { solvesTask = true, isFullyCorrect = true, mistakes = Array.Empty<object>(), correctedAnswer = "", verdict = "CorrectAlternative" });

        var result = await EvaluateAsync("She has returned home.");

        Assert.Equal(AnswerVerdict.CorrectAlternative, result.Verdict);
        Assert.Equal("She has returned home.", result.CorrectedAnswer);
        Assert.Equal(EvaluationSource.AI, result.Source);
    }

    [Fact]
    public async Task Evaluate_RetriesContradiction()
    {
        object[] mistakes = [new { kind = "Grammar", actual = "go", expected = "went", comment = "Потрібен Past Simple." }];
        Respond(
            new { solvesTask = true, isFullyCorrect = true, mistakes, correctedAnswer = "She went home.", verdict = "CorrectAlternative" },
            new { solvesTask = true, isFullyCorrect = true, mistakes, correctedAnswer = "She went home.", verdict = "GrammarMistake" },
            new { solvesTask = true, isFullyCorrect = false, mistakes, correctedAnswer = "She went home.", verdict = "GrammarMistake" });

        var result = await EvaluateAsync("She go home.");

        Assert.Equal(AnswerVerdict.GrammarMistake, result.Verdict);
        Assert.Equal(new AnswerMistake(MistakeKind.Grammar, "go", "went", "Потрібен Past Simple."), Assert.Single(result.Mistakes));
    }

    [Fact]
    public async Task Evaluate_AnswerToAnotherQuestion_ShowsExpectedAnswer()
    {
        object[] mistakes = [new { kind = "Meaning", actual = "pizza", expected = "", comment = "Інший зміст." }];
        Respond(
            new { solvesTask = false, isFullyCorrect = true, mistakes = Array.Empty<object>(), correctedAnswer = "", verdict = "CorrectAlternative" },
            new { solvesTask = false, isFullyCorrect = false, mistakes, correctedAnswer = "I like pizza.", verdict = "Incorrect" });

        var result = await EvaluateAsync("I like pizza.");

        Assert.Equal(AnswerVerdict.Incorrect, result.Verdict);
        Assert.Equal("She went home.", result.CorrectedAnswer);
    }

    [Fact]
    public async Task Evaluate_WhenModelFails_GivesEstimate()
    {
        Respond(new ModelRuntimeException(ModelRuntimeError.Crashed, "Crashed."));

        var result = await EvaluateAsync("She go home.");

        Assert.Equal(EvaluationSource.Estimate, result.Source);
        Assert.Equal(AnswerVerdict.PartiallyCorrect, result.Verdict);
        Assert.Equal("She went home.", result.CorrectedAnswer);
    }

    [Theory]
    [InlineData(ExerciseType.ExplainGrammarMistake, ModelRuntimeError.Crashed)]
    [InlineData(ExerciseType.TranslateUkrainianToEnglish, ModelRuntimeError.Busy)]
    public async Task Evaluate_WhenEstimateIsNotUseful_Fails(ExerciseType type, ModelRuntimeError expected)
    {
        Respond(new ModelRuntimeException(expected, "Failed."));

        var error = await Assert.ThrowsAsync<ModelRuntimeException>(() => EvaluateAsync("She go home.", type));

        Assert.Equal(expected, error.Error);
    }

    [Fact]
    public async Task Explain_RetriesWrongLanguageAndKeepsKnownFacts()
    {
        object Text(string rule) => new
        {
            whatWasWrong = "Слово go.", whyItWasWrong = "Є слово yesterday.", grammarRule = rule,
            examples = new[] { "I went (Я пішов)", "We saw (Ми бачили)" }, practiceRecommendation = ""
        };
        Respond(Text("Use Past Simple."), Text("Потрібен Past Simple."));
        var evaluation = new AnswerEvaluationResult { Verdict = AnswerVerdict.GrammarMistake, CorrectedAnswer = "She went home." };

        var result = await CreateService().ExplainMistakeAsync(
            new ExplanationRequest(CreateExercise(), "She go home.", evaluation));

        Assert.Equal("Потрібен Past Simple.", result.GrammarRule);
        Assert.Equal("She go home.", result.UserAnswer);
        Assert.Equal("She went home.", result.CorrectedVersion);
        Assert.False(result.WasCorrect);
        Assert.Null(result.PracticeRecommendation);
        Assert.Equal(2, _requests.Count);
    }

    private static object Choice(string question, string answer = "saw") => new
    {
        question, choices = new[] { "saw", "seen", "see", "sees" }, answer, explanation = "Пояснення."
    };

    private static Check Options(params string[] options) => new(options);

    private static object Review(bool isCorrect) => new { isQuestionValid = true, isAnswerCorrect = isCorrect };

    private static object Items(params object[] items) => new { items };

    /// <summary>Answer of the fake model to one choice exercise. The choices have a random order.</summary>
    private sealed record Check(string[] Options);

    private static object ReplaceOptionsWithLetters(Check[] checks, string prompt)
    {
        var exercises = prompt.Split("Exercise ")[1..];
        return Items([.. checks.Select((check, index) => new
        {
            correctOptions = check.Options.Select(option => exercises[index].Split('\n')
                .Select(line => line.Trim()).Single(line => line.EndsWith($") {option}"))[..1])
        })]);
    }

    private void Respond(params object[] responses)
    {
        // Adjacent checks belong to one response.
        var isAdded = false;
        for (var index = 0; index < responses.Length; index++)
        {
            if (responses[index] is not Check)
            {
                _responses.Enqueue(responses[index]);
                isAdded = false;
            }
            else if (!isAdded)
            {
                _responses.Enqueue(responses.Skip(index).TakeWhile(item => item is Check).Cast<Check>().ToArray());
                isAdded = true;
            }
        }
    }

    private Task<ExerciseGenerationResult> GenerateAsync(ExerciseType type, int count) =>
        CreateService().GenerateExercisesAsync(new ExerciseGenerationRequest
        {
            Level = DifficultyLevel.B1,
            Topic = GrammarTopic.All.Single(topic => topic.Id == "past-tenses"),
            Type = type,
            Count = count
        });

    private Task<AnswerEvaluationResult> EvaluateAsync(
        string answer, ExerciseType type = ExerciseType.TranslateUkrainianToEnglish) =>
        CreateService().EvaluateAnswerAsync(new AnswerEvaluationRequest(CreateExercise() with { Type = type }, answer));

    private static Exercise CreateExercise() => new()
    {
        Topic = GrammarTopic.All[1],
        Difficulty = DifficultyLevel.B1,
        Type = ExerciseType.TranslateUkrainianToEnglish,
        Question = "Вона пішла додому.",
        ExpectedAnswer = "She went home.",
        Explanation = "Пояснення."
    };

    private AIService CreateService()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        Task<ModelResponse> Respond(object value) =>
            Task.FromResult(new ModelResponse { Text = JsonSerializer.Serialize(value, options) });

        var runtime = new Mock<IModelRuntimeManager>();
        runtime.Setup(mock => mock.GenerateAsync(It.IsAny<ModelRequest>(), It.IsAny<CancellationToken>()))
            .Returns((ModelRequest request, CancellationToken _) =>
            {
                _requests.Add(request);
                return _responses.Dequeue() switch
                {
                    Exception exception => Task.FromException<ModelResponse>(exception),
                    Check[] checks => Respond(ReplaceOptionsWithLetters(checks, request.Prompt)),
                    string text => Task.FromResult(new ModelResponse { Text = text }),
                    var value => Respond(value)
                };
            });

        var generator = new StructuredGenerator(runtime.Object, NullLogger<StructuredGenerator>.Instance);
        return new AIService(
            new ExerciseGenerator(generator, NullLogger<ExerciseGenerator>.Instance),
            new AnswerEvaluator(generator, NullLogger<AnswerEvaluator>.Instance),
            new ExplanationGenerator(generator));
    }
}
