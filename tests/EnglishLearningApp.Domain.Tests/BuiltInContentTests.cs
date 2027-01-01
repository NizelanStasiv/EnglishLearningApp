using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Learning.Reference;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Domain.Memorization.Lists;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class BuiltInContentTests
{
    private static IEnumerable<GrammarRule> Rules => GrammarReference.Sections.SelectMany(section => section.Rules);

    private static IEnumerable<MemorizationItem> Items => BuiltInLists.All.SelectMany(list => list.Items);

    [Fact]
    public void Ids_AreUnique()
    {
        AssertUnique(GrammarReference.Sections.Select(section => section.Id));
        AssertUnique(Rules.Select(rule => rule.Id));
        AssertUnique(BuiltInLists.All.Select(list => list.Id));
        AssertUnique(Items.Select(item => item.Key));
        Assert.All(BuiltInLists.All, list => Assert.Same(list, BuiltInLists.Find(list.Id)));
        Assert.Null(BuiltInLists.Find("unknown"));
    }

    [Fact]
    public void Sections_HaveRulesAndExistingTopics()
    {
        var topics = GrammarTopic.All.Select(topic => topic.Id).ToHashSet();

        Assert.NotEmpty(GrammarReference.Sections);
        Assert.All(GrammarReference.Sections, section =>
        {
            Assert.NotEmpty(section.Rules);
            Assert.True(section.TopicId is null || topics.Contains(section.TopicId), section.Id);
        });
        Assert.All(Rules, rule =>
        {
            Assert.NotEmpty(rule.Forms);
            Assert.NotEmpty(rule.Examples);
        });
    }

    [Fact]
    public void UkrainianText_HasCyrillicAndNoRussianLetters()
    {
        var texts = Rules.Select(rule => rule.Explanation.Ukrainian)
            .Concat(BuiltInLists.All.Select(list => list.Description.Ukrainian))
            .Concat(Items.Where(item => item.Translation is not null).Select(item => item.Translation!));

        Assert.All(texts, text => Assert.True(
            AnswerText.HasCyrillic(text) && !AnswerText.HasRussianLetters(text), text));
    }

    [Fact]
    public void EnglishText_IsNotEmptyAndHasNoCyrillic()
    {
        var texts = GrammarReference.Sections.Select(section => section.Title)
            .Concat(Rules.SelectMany(rule => new[] { rule.Id, rule.Title, rule.Explanation.English }
                .Concat(rule.Forms)
                .Concat(rule.Examples)
                .Concat(rule.Mistakes.SelectMany(mistake => new[] { mistake.Wrong, mistake.Correct }))))
            .Concat(BuiltInLists.All.SelectMany(list => new[] { list.Title, list.Description.English }))
            .Concat(Items.SelectMany(item => new[] { item.Key, item.Prompt }
                .Concat(item.Group is null ? [] : [item.Group])
                .Concat(item.Parts.SelectMany(part => part.Forms.Concat(part.AlsoAccepted).Append(part.Label)))));

        Assert.All(texts, text => Assert.True(
            !string.IsNullOrWhiteSpace(text) && !AnswerText.HasCyrillic(text), text));
    }

    [Fact]
    public void Corrections_Differ() => Assert.All(
        Rules.SelectMany(rule => rule.Mistakes),
        mistake => Assert.NotEqual(mistake.Wrong, mistake.Correct));

    [Fact]
    public void EveryItem_AcceptsItsDisplayedAndEveryListedAnswer()
    {
        Assert.All(Items, item =>
        {
            Assert.NotEmpty(item.Parts);
            var displayed = item.Parts.Select(part => part.DisplayText).ToList();
            Assert.True(MemorizationAnswer.Check(item, displayed).IsCorrect, item.Key);
            for (var index = 0; index < item.Parts.Count; index++)
            {
                foreach (var form in item.Parts[index].Forms.Concat(item.Parts[index].AlsoAccepted))
                {
                    var answers = displayed.ToArray();
                    answers[index] = form;
                    Assert.True(MemorizationAnswer.Check(item, answers).IsCorrect, $"{item.Key}: {form}");
                }
            }
        });
    }

    [Theory]
    [InlineData("irregular-verbs", "irregular-verb:go")]
    [InlineData("irregular-verbs", "irregular-verb:be")]
    [InlineData("regular-verbs", "regular-verb:work")]
    [InlineData("verb-patterns", "verb-pattern:enjoy")]
    [InlineData("dependent-prepositions", "preposition:arrive-at")]
    [InlineData("dependent-prepositions", "preposition:accuse-someone-of")]
    [InlineData("irregular-plurals", "plural:child")]
    [InlineData("irregular-comparatives", "comparison:good")]
    public void StableKeys_StayInTheirList(string listId, string key) =>
        Assert.Contains(key, BuiltInLists.Find(listId)!.Items.Select(item => item.Key));

    [Theory]
    [InlineData(Enums.ExplanationLanguage.Ukrainian, "так")]
    [InlineData(Enums.ExplanationLanguage.English, "yes")]
    public void LocalizedText_ReturnsTheLanguage(Enums.ExplanationLanguage language, string expected) =>
        Assert.Equal(expected, new LocalizedText("так", "yes").Get(language));

    private static void AssertUnique(IEnumerable<string> values)
    {
        var repeated = values.GroupBy(value => value).Where(group => group.Count() > 1).Select(group => group.Key);
        Assert.Empty(repeated);
    }
}
