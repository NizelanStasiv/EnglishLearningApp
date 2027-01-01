using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization.Lists;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class WordFormsTests
{
    [Theory]
    [InlineData("worked", "work", true)]
    [InlineData("is working", "to work", true)]
    [InlineData("studies", "study", true)]
    [InlineData("dying", "die", true)]
    [InlineData("unhappiness", "happy", true)]
    [InlineData("went", "go", true)]
    [InlineData("has been", "be", true)]
    [InlineData("are", "be", true)]
    [InlineData("has", "have", true)]
    [InlineData("children", "child", true)]
    [InlineData("best", "good", true)]
    [InlineData("looked after", "look after", true)]
    [InlineData("took her time", "take your time", false)]
    [InlineData("looked", "look after", false)]
    [InlineData("walked", "go", false)]
    [InlineData("table", "chair", false)]
    [InlineData("", "go", false)]
    public void IsFormOf_AcceptsFormsAndRejectsOtherWords(string text, string word, bool expected) =>
        Assert.Equal(expected, WordForms.IsFormOf(text, word));

    [Theory]
    [InlineData("length", "long", true)]
    [InlineData("enable", "able", true)]
    [InlineData("could", "can", true)]
    [InlineData("was able to", "can", true)]
    [InlineData("went", "go", true)]
    [InlineData("was", "be", true)]
    [InlineData("I'm", "be", true)]
    [InlineData("better", "good", true)]
    [InlineData("children", "child", true)]
    [InlineData("looking after", "look after", true)]
    [InlineData("mine", "I", true)]
    [InlineData("international", "nation", true)]
    [InlineData("is", "was", true)]
    [InlineData("banana", "nation", false)]
    [InlineData("is running", "play", false)]
    [InlineData("banana", "go", false)]
    [InlineData("seeking", "look after", false)]
    [InlineData("", "go", false)]
    public void CouldBeFormOf_RejectsOnlyClearlyOtherWords(string text, string word, bool expected) =>
        Assert.Equal(expected, WordForms.CouldBeFormOf(text, word));

    [Fact]
    public void CouldBeFormOf_AcceptsEveryBuiltInIrregularForm()
    {
        var rejected = BuiltInLists.All
            .Where(list => list.Id is "irregular-verbs" or "irregular-plurals" or "irregular-comparatives")
            .SelectMany(list => list.Items)
            .SelectMany(item => item.Parts.SelectMany(part => part.Forms.Concat(part.AlsoAccepted))
                .Where(form => !WordForms.CouldBeFormOf(form, item.Prompt))
                .Select(form => $"{item.Prompt}: {form}"));

        Assert.Empty(rejected);
    }

    [Theory]
    [InlineData("go", "banana", "banana")]
    [InlineData("play", "is running", "is running")]
    [InlineData("play", "She runs home.", "runs")]
    [InlineData("play", "She is running home.", "is running")]
    public void WordsInUse_UnrelatedAnswer_IsConclusivelyWrongWord(string word, string answer, string actual)
    {
        var check = AnswerRules.Check(Create($"She ___ ({word}) home.", $"{word}s"), answer);

        Assert.Equal(AnswerVerdict.Incorrect, check.Verdict);
        Assert.True(check.IsConclusive);
        Assert.Equal(new AnswerMistake(MistakeKind.WrongWord, actual, $"{word}s"), Assert.Single(check.Mistakes));
    }

    [Theory]
    [InlineData("long", "length", "lengthen")]
    [InlineData("able", "enables", "enable")]
    [InlineData("go", "went", "goes")]
    [InlineData("be", "was", "is")]
    [InlineData("good", "best", "better")]
    [InlineData("child", "child's", "children")]
    [InlineData("look after", "looked after", "looking after")]
    [InlineData("play", "She played home.", "plays")]
    public void WordsInUse_PossibleForm_IsNotRejectedByRules(string word, string answer, string expected)
    {
        var check = AnswerRules.Check(Create($"She ___ ({word}) home.", expected), answer);

        Assert.DoesNotContain(check.Mistakes, mistake => mistake.Kind == MistakeKind.WrongWord && check.IsConclusive);
    }

    [Theory]
    [InlineData("She ___ (go) home.", "go")]
    [InlineData("She ___( look after ) him.", "look after")]
    [InlineData("She ___ home.", null)]
    [InlineData("She (go) ___.", null)]
    public void GetBaseWord_ReadsTheParenthesesAfterTheBlank(string question, string? expected) =>
        Assert.Equal(expected, ExerciseDefinition.GetBaseWord(question));

    [Theory]
    [InlineData("She ___ (go) home.", "went", true)]
    [InlineData("She ___ home.", "went", false)]
    [InlineData("She ___ () home.", "went", false)]
    [InlineData("___ (go) and ___ (go).", "went", false)]
    [InlineData("She ___ (go) home.", "пішла", false)]
    [InlineData("She ___ (go) home.", "___", false)]
    public void WordsInUse_Validation(string question, string answer, bool isValid) =>
        Assert.Equal(isValid, ExerciseValidator.Validate(Create(question, answer)).Count == 0);

    [Theory]
    [InlineData("went", true)]
    [InlineData("She went home.", true)]
    [InlineData("She goes home.", false)]
    public void WordsInUse_FullSentenceWithoutBaseWordIsCorrect(string answer, bool isCorrect) => Assert.Equal(
        isCorrect, AnswerRules.Check(Create("She ___ (go) home.", "went"), answer).Verdict == AnswerVerdict.Correct);

    [Fact]
    public void TopicBased_ExcludesOnlyTypesThatNeedWords()
    {
        Assert.Equal(
            Enum.GetValues<ExerciseType>().Except([ExerciseType.WordsInUse]),
            ExerciseDefinition.TopicBased.Select(definition => definition.Type).Order());
        Assert.True(ExerciseDefinition.Get(ExerciseType.WordsInUse).RequiresWords);
    }

    private static Exercise Create(string question, string answer) => new()
    {
        Topic = GrammarTopic.Vocabulary,
        Difficulty = DifficultyLevel.B1,
        Type = ExerciseType.WordsInUse,
        Question = question,
        ExpectedAnswer = answer,
        Explanation = "Минулий час."
    };
}
