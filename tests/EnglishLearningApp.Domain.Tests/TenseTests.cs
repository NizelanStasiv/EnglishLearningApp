using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class TenseTests
{
    [Fact]
    public void Tenses_AreTwelveWithUniqueIds()
    {
        Assert.Equal(12, GrammarTense.All.Select(tense => tense.Id).Distinct().Count());
        Assert.Equal("present-perfect-continuous", GrammarTense.PresentPerfectContinuous.Id);
        Assert.Equal("Present Perfect Continuous", GrammarTense.PresentPerfectContinuous.Name);
        Assert.Equal(GrammarTopic.All.Count, GrammarTopic.All.Select(topic => topic.Id).Distinct().Count());
        Assert.All(GrammarTopic.All, topic => Assert.Equal(
            topic.SupportedTenses.Count, topic.SupportedTenses.Distinct().Count()));
    }

    [Theory]
    [InlineData("present-tenses", 4)]
    [InlineData("past-tenses", 4)]
    [InlineData("future-forms", 4)]
    [InlineData("present-perfect-past-simple", 2)]
    [InlineData("to-be", 8)]
    [InlineData("do", 12)]
    [InlineData("vocabulary", 7)]
    [InlineData("modal-verbs", 0)]
    [InlineData("conditionals", 0)]
    [InlineData("reported-speech", 0)]
    public void Topic_SupportsItsTenses(string id, int count) =>
        Assert.Equal(count, Topic(id).SupportedTenses.Count);

    [Fact]
    public void ToBe_HasNoPerfectContinuousOrFutureContinuous() => Assert.DoesNotContain(
        Topic(GrammarTopic.ToBeId).SupportedTenses,
        tense => (tense.IsPerfect && tense.IsContinuous) || tense == GrammarTense.FutureContinuous);

    [Fact]
    public void Profile_ComparesSelectedTensesByContent()
    {
        var first = new LearningProfile { TenseMode = TenseMode.Selected, SelectedTenses = ["past-simple", "x"] };
        var same = first with { SelectedTenses = new List<string> { "past-simple", "x" } };

        Assert.Equal(first, same);
        Assert.Equal(first.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(first, same with { SelectedTenses = ["x", "past-simple"] });
        Assert.NotEqual(first, same with { SelectedTenses = ["past-simple"] });
        Assert.NotEqual(first, same with { TenseMode = TenseMode.Random });
        Assert.False(first.Equals(null));
        Assert.Equal((TenseMode.ModelChoice, 0), (new LearningProfile().TenseMode, new LearningProfile().SelectedTenses.Count));
    }

    private static GrammarTopic Topic(string id) => GrammarTopic.All.Single(topic => topic.Id == id);
}
