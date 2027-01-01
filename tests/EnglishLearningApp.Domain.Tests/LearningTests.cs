using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class LearningTests
{
    [Fact]
    public void EveryExerciseType_HasDefinition() =>
        Assert.Equal(Enum.GetValues<ExerciseType>().Order(), ExerciseDefinition.All.Select(item => item.Type).Order());

    [Theory]
    [InlineData("I don't know.", "i do not know")]
    [InlineData("It’s late!", "It is late")]
    [InlineData("I can't  go", "I cannot go")]
    [InlineData("You’ll see, we're here", "You will see we are here")]
    public void Text_IgnoresCasePunctuationAndContractions(string first, string second) =>
        Assert.True(AnswerText.AreEqual(first, second));

    [Theory]
    [InlineData("Anna's book", "Anna is book")]
    [InlineData("its", "it's")]
    [InlineData("м'яч", "мяч")]
    public void Text_KeepsRealDifferences(string first, string second) => Assert.False(AnswerText.AreEqual(first, second));

    [Fact]
    public void Choice_IsCheckedByRulesOnly()
    {
        var exercise = Create(ExerciseType.MultipleChoice, "I ___ him yesterday.", "saw") with
        {
            Choices = ["saw", "have seen", "see"]
        };

        Assert.Equal(AnswerVerdict.Correct, AnswerRules.Check(exercise, "saw").Verdict);
        var wrong = AnswerRules.Check(exercise, "have seen");
        Assert.Equal(AnswerVerdict.Incorrect, wrong.Verdict);
        Assert.True(wrong.IsConclusive);
        Assert.Equal(MistakeKind.WrongChoice, Assert.Single(wrong.Mistakes).Kind);
    }

    [Theory]
    [InlineData("has gone", AnswerVerdict.Correct)]
    [InlineData("She has gone home.", AnswerVerdict.Correct)]
    [InlineData("  ", AnswerVerdict.Incorrect)]
    public void Blank_AcceptsWordsOrFullSentence(string answer, AnswerVerdict expected)
    {
        var exercise = Create(ExerciseType.FillInTheBlank, "She ___ home.", "has gone");

        var check = AnswerRules.Check(exercise, answer);

        Assert.Equal(expected, check.Verdict);
        Assert.True(check.IsConclusive);
    }

    [Theory]
    [InlineData("recieve", "receive")]
    [InlineData("tomorow", "tomorrow")]
    [InlineData("stoped", "stopped")]
    public void SmallTypo_IsSpellingMistake(string typed, string expected)
    {
        var check = AnswerRules.Check(Create(ExerciseType.FillInTheBlank, "We ___ it.", expected), typed);

        Assert.Equal(AnswerVerdict.MinorSpellingMistake, check.Verdict);
        Assert.True(check.IsConclusive);
        Assert.Equal(new AnswerMistake(MistakeKind.Spelling, typed, expected), Assert.Single(check.Mistakes));
    }

    [Theory]
    [InlineData("write", "wrote")]
    [InlineData("works", "worked")]
    [InlineData("choose", "chose")]
    [InlineData("learn", "learns")]
    public void DifferentForm_IsNotSpellingMistake(string typed, string expected)
    {
        var check = AnswerRules.Check(Create(ExerciseType.FillInTheBlank, "He ___ it.", expected), typed);

        Assert.Equal(AnswerVerdict.Incorrect, check.Verdict);
        Assert.False(check.IsConclusive);
    }

    [Fact]
    public void Translation_ReportsMissingExtraAndWrongWords()
    {
        var exercise = Create(ExerciseType.TranslateUkrainianToEnglish, "Вона щодня ходить до школи.", "She goes to school every day");

        var check = AnswerRules.Check(exercise, "She go to the school every");

        Assert.Equal(AnswerVerdict.PartiallyCorrect, check.Verdict);
        Assert.False(check.IsConclusive);
        Assert.Equal(
            [
                new AnswerMistake(MistakeKind.WrongWord, "go", "goes"),
                new AnswerMistake(MistakeKind.ExtraWord, "the"),
                new AnswerMistake(MistakeKind.MissingWord, null, "day")
            ],
            check.Mistakes);
    }

    [Fact]
    public void Correction_WithoutChange_IsIncorrect()
    {
        var exercise = Create(ExerciseType.SentenceCorrection, "She go home.", "She goes home.");

        var check = AnswerRules.Check(exercise, "she go home");

        Assert.Equal(AnswerVerdict.Incorrect, check.Verdict);
        Assert.Equal(MistakeKind.Unchanged, Assert.Single(check.Mistakes).Kind);
    }

    [Fact]
    public void BuiltSentence_NeedsSameWords()
    {
        var exercise = Create(ExerciseType.BuildSentenceFromWords, "yesterday / I / home / went", "I went home yesterday.");

        var order = AnswerRules.Check(exercise, "Yesterday I went home");
        var words = AnswerRules.Check(exercise, "I went home");

        Assert.Equal(MistakeKind.WordOrder, Assert.Single(order.Mistakes).Kind);
        Assert.False(order.IsConclusive);
        Assert.Equal(new AnswerMistake(MistakeKind.MissingWord, null, "yesterday"), Assert.Single(words.Mistakes));
        Assert.True(words.IsConclusive);
    }

    [Fact]
    public void OpenAnswer_NeedsAnotherOpinion() => Assert.False(AnswerRules.Check(
        Create(ExerciseType.ExplainGrammarMistake, "She go home.", "Потрібно goes."), "Немає закінчення").IsConclusive);

    [Theory]
    [InlineData(ExerciseType.FillInTheBlank, "I ___ him.", "saw", true)]
    [InlineData(ExerciseType.FillInTheBlank, "I saw him.", "saw", false)]
    [InlineData(ExerciseType.FillInTheBlank, "I ___ him ___.", "saw", false)]
    [InlineData(ExerciseType.SentenceCorrection, "She go.", "She goes.", true)]
    [InlineData(ExerciseType.SentenceCorrection, "She goes.", "she goes", false)]
    [InlineData(ExerciseType.TranslateUkrainianToEnglish, "Я тут.", "I am here.", true)]
    [InlineData(ExerciseType.TranslateUkrainianToEnglish, "I am here.", "Я тут.", false)]
    [InlineData(ExerciseType.TranslateEnglishToUkrainian, "I am here.", "Я тут.", true)]
    [InlineData(ExerciseType.TranslateEnglishToUkrainian, "These are cats.", "Это мы.", false)]
    [InlineData(ExerciseType.BuildSentenceFromWords, "here / am / I", "I am here.", true)]
    [InlineData(ExerciseType.BuildSentenceFromWords, "here / am", "I am here.", false)]
    [InlineData(ExerciseType.ExplainGrammarMistake, "She go.", "Потрібно goes.", true)]
    [InlineData(ExerciseType.MultipleChoice, "I ___ him.", "saw", false)]
    public void Validator_ChecksRulesOfType(ExerciseType type, string question, string answer, bool isValid) =>
        Assert.Equal(isValid, ExerciseValidator.Validate(Create(type, question, answer)).Count == 0);

    [Theory]
    [InlineData("saw|see|seen", true)]
    [InlineData("see|seen|sees", false)]
    [InlineData("saw|Saw|seen", false)]
    [InlineData("saw|seen", false)]
    [InlineData("saw|seen| ", false)]
    public void Validator_ChecksChoices(string choices, bool isValid)
    {
        var exercise = Create(ExerciseType.MultipleChoice, "I ___ him.", "saw") with { Choices = choices.Split('|') };

        Assert.Equal(isValid, ExerciseValidator.Validate(exercise).Count == 0);
    }

    [Fact]
    public void Validator_RequiresUkrainianExplanation() => Assert.NotEmpty(ExerciseValidator.Validate(
        Create(ExerciseType.FillInTheBlank, "I ___ him.", "saw") with { Explanation = "Past Simple" }));

    private static Exercise Create(ExerciseType type, string question, string answer) => new()
    {
        Topic = GrammarTopic.All[0],
        Difficulty = DifficultyLevel.B1,
        Type = type,
        Question = question,
        ExpectedAnswer = answer,
        Explanation = "Це пояснення."
    };
}
