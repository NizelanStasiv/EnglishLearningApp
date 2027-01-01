using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class ExplanationLanguageTests
{
    [Theory]
    [InlineData("Use the Past Simple.")]
    [InlineData("It isn't right, because the student's action ended.")]
    [InlineData("The word \"дім\" means house.")]
    [InlineData("The word “дім” means house.")]
    [InlineData("The word «дім» means house.")]
    [InlineData("The word „дім“ means house.")]
    [InlineData("The word „дім” means house.")]
    [InlineData("The word 'дім' means house.")]
    [InlineData("The word ‘дім’ means house.")]
    [InlineData("It's the word 'дім', isn't it?")]
    [InlineData("The word \"м'яч\" means ball.")]
    // Ukrainian words with an apostrophe are common.
    [InlineData("The word 'м'яч' means ball.")]
    [InlineData("The word ‘комп’ютер’ means computer.")]
    public void IsExplanation_English_AcceptsQuotedUkrainian(string text) =>
        Assert.True(AnswerText.IsExplanation(text, ExplanationLanguage.English));

    [Theory]
    [InlineData("The word дім means house.")]
    [InlineData("Потрібен Past Simple.")]
    [InlineData("It's дім, isn't it?")]
    [InlineData("\"дім\"")]
    [InlineData("")]
    [InlineData(null)]
    public void IsExplanation_English_RejectsUnquotedUkrainianAndEmptyText(string? text) =>
        Assert.False(AnswerText.IsExplanation(text, ExplanationLanguage.English));

    [Theory]
    [InlineData("Потрібен Past Simple.", true)]
    [InlineData("Use the Past Simple.", false)]
    [InlineData("Нужен был другой ответ.", false)]
    [InlineData(null, false)]
    public void IsExplanation_Ukrainian_NeedsCyrillicWithoutRussianLetters(string? text, bool expected) =>
        Assert.Equal(expected, AnswerText.IsExplanation(text, ExplanationLanguage.Ukrainian));

    [Theory]
    [InlineData("The action ended yesterday.", ExplanationLanguage.English, true)]
    [InlineData("Дія закінчилася вчора.", ExplanationLanguage.English, false)]
    [InlineData("The action ended yesterday.", ExplanationLanguage.Ukrainian, false)]
    [InlineData("Дія закінчилася вчора.", ExplanationLanguage.Ukrainian, true)]
    public void Validate_Explanation_MustBeInTheLanguage(string explanation, ExplanationLanguage language, bool isValid)
    {
        var exercise = Create(ExerciseType.FillInTheBlank, "saw", explanation);

        Assert.Equal(isValid, ExerciseValidator.Validate(exercise, language).Count == 0);
    }

    [Theory]
    [InlineData("It must be \"saw\", not \"seen\".", true)]
    [InlineData("Потрібно \"saw\", а не \"seen\".", false)]
    public void Validate_EnglishOpenEnded_AnswerMustBeInEnglish(string answer, bool isValid)
    {
        var exercise = Create(ExerciseType.ExplainGrammarMistake, answer, "The action ended yesterday.");

        Assert.Equal(isValid, ExerciseValidator.Validate(exercise, ExplanationLanguage.English).Count == 0);
    }

    [Fact]
    public void Validate_EnglishTranslation_KeepsUkrainianQuestion()
    {
        var exercise = Create(ExerciseType.TranslateUkrainianToEnglish, "I saw him.", "Use the Past Simple.") with
        {
            Question = "Я бачив його."
        };

        Assert.Empty(ExerciseValidator.Validate(exercise, ExplanationLanguage.English));
    }

    private static Exercise Create(ExerciseType type, string answer, string explanation) => new()
    {
        Topic = GrammarTopic.All[1],
        Difficulty = DifficultyLevel.B1,
        Type = type,
        Question = "I ___ him yesterday.",
        ExpectedAnswer = answer,
        Explanation = explanation
    };
}
