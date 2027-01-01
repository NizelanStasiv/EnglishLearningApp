using EnglishLearningApp.Domain.Learning;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class VerbFormRulesTests
{
    [Theory]
    [InlineData("present-simple", "I ___ tired.", "am")]
    [InlineData("present-simple", "I ___ busy.", "'m")]
    [InlineData("present-simple", "It ___ cold today.", "’s")]
    [InlineData("present-simple", "They ___ students.", "aren’t")]
    [InlineData("present-simple", "She ___ at home.", "is not")]
    [InlineData("present-simple", "___ your parents at home?", "Are")]
    [InlineData("present-simple", "What___ your name?", "'s")]
    [InlineData("present-continuous", "He ___ rude.", "is being")]
    [InlineData("present-continuous", "He is ___ rude.", "being")]
    [InlineData("present-continuous", "Why ___ you being so quiet?", "are")]
    [InlineData("present-continuous", "You___ being silly.", "'re")]
    [InlineData("present-perfect", "I ___ to London twice.", "have been")]
    [InlineData("present-perfect", "She has ___ ill since Monday.", "been")]
    [InlineData("present-perfect", "___ you ever been to Rome?", "Have")]
    [InlineData("present-perfect", "I've ___ there.", "been")]
    [InlineData("present-perfect", "He ___ been here.", "hasn't")]
    [InlineData("present-perfect", "It ___ a long day.", "’s been")]
    [InlineData("past-simple", "I ___ at school.", "was")]
    [InlineData("past-simple", "They ___ ready.", "weren’t")]
    [InlineData("past-simple", "Where ___ you yesterday?", "were")]
    [InlineData("past-continuous", "She ___ difficult.", "was being")]
    [InlineData("past-continuous", "They were ___ noisy.", "being")]
    [InlineData("past-perfect", "He ___ there before.", "had been")]
    [InlineData("past-perfect", "She'd ___ there before.", "been")]
    [InlineData("past-perfect", "___ he been ill?", "Had")]
    [InlineData("future-simple", "I ___ there.", "will be")]
    [InlineData("future-simple", "She ___ late.", "won’t be")]
    [InlineData("future-simple", "I'll ___ there.", "be")]
    [InlineData("future-simple", "___ you be at home?", "Will")]
    [InlineData("future-simple", "Will you ___ at home?", "be")]
    [InlineData("future-perfect", "By May she ___ a teacher for a year.", "will have been")]
    [InlineData("future-perfect", "By May she will have ___ here for a year.", "been")]
    // Correct English with other words inside the verb phrase.
    [InlineData("present-perfect", "I have twice ___ to Paris.", "been")]
    [InlineData("future-simple", "She ___ our teacher.", "will no longer be")]
    [InlineData("future-simple", "We will then ___ ready.", "be")]
    public void CanBe_ToBe_AcceptsTheTense(string tense, string question, string answer) =>
        Assert.True(CanBe(GrammarTopic.ToBeId, tense, question, answer));

    [Theory]
    [InlineData("present-simple", "She ___ tired yesterday.", "was")]
    [InlineData("present-simple", "He ___ rude.", "is being")]
    [InlineData("present-simple", "I ___ there.", "will be")]
    [InlineData("present-simple", "She ___ a car.", "has")]
    [InlineData("present-continuous", "He ___ rude.", "is")]
    [InlineData("present-perfect", "He ___ there before.", "had been")]
    [InlineData("past-simple", "She ___ a doctor.", "is")]
    [InlineData("past-simple", "I ___ to London.", "have been")]
    [InlineData("past-continuous", "She ___ difficult.", "was")]
    [InlineData("past-perfect", "I ___ to London.", "have been")]
    [InlineData("future-simple", "By May she ___ a teacher.", "will have been")]
    [InlineData("future-perfect", "I ___ there.", "will be")]
    public void CanBe_ToBe_RejectsAnotherTense(string tense, string question, string answer) =>
        Assert.False(CanBe(GrammarTopic.ToBeId, tense, question, answer));

    [Theory]
    [InlineData("present-simple", "I ___ my homework every day.", "do")]
    [InlineData("present-simple", "He ___ the cooking.", "doesn’t do")]
    [InlineData("present-simple", "___ you like tea?", "Do")]
    [InlineData("present-simple", "He doesn't ___ much.", "do")]
    [InlineData("present-simple", "What do you ___ at weekends?", "do")]
    [InlineData("present-continuous", "I ___ my homework now.", "am doing")]
    [InlineData("present-continuous", "She is ___ the dishes.", "doing")]
    [InlineData("present-continuous", "What ___ you doing?", "are")]
    [InlineData("present-continuous", "What___ he doing?", "'s")]
    [InlineData("present-continuous", "I’m ___ it.", "doing")]
    [InlineData("present-perfect", "I ___ it.", "have done")]
    [InlineData("present-perfect", "___ you done it?", "Have")]
    [InlineData("present-perfect", "She’s ___ it.", "done")]
    [InlineData("present-perfect", "We ___ it yet.", "haven’t done")]
    [InlineData("present-perfect-continuous", "I ___ this all day.", "have been doing")]
    [InlineData("present-perfect-continuous", "How long ___ you been doing this?", "have")]
    [InlineData("present-perfect-continuous", "She has been ___ yoga for a year.", "doing")]
    [InlineData("past-simple", "I ___ it yesterday.", "did")]
    [InlineData("past-simple", "I ___ see him.", "didn't")]
    [InlineData("past-simple", "___ you see him?", "Did")]
    [InlineData("past-simple", "What did you ___ then?", "do")]
    [InlineData("past-continuous", "I ___ my homework at eight.", "was doing")]
    [InlineData("past-continuous", "What ___ you doing at eight?", "were")]
    [InlineData("past-perfect", "She ___ it before.", "had done")]
    [InlineData("past-perfect", "I___ done it before noon.", "'d")]
    [InlineData("past-perfect-continuous", "He ___ it for hours.", "had been doing")]
    [InlineData("future-simple", "I ___ it tomorrow.", "will do")]
    [InlineData("future-simple", "I ___ that again.", "won't do")]
    [InlineData("future-simple", "___ you do it?", "Will")]
    [InlineData("future-simple", "I'll ___ it.", "do")]
    [InlineData("future-continuous", "At six I ___ my homework.", "will be doing")]
    [InlineData("future-continuous", "At six I’ll be ___ my homework.", "doing")]
    [InlineData("future-perfect", "By six I ___ it.", "will have done")]
    [InlineData("future-perfect", "By six I will have ___ it.", "done")]
    [InlineData("future-perfect-continuous", "By six I ___ it for an hour.", "will have been doing")]
    [InlineData("future-perfect-continuous", "By six I will have been ___ it for an hour.", "doing")]
    public void CanBe_Do_AcceptsTheTense(string tense, string question, string answer) =>
        Assert.True(CanBe(GrammarTopic.DoId, tense, question, answer));

    [Theory]
    [InlineData("present-simple", "I ___ it yesterday.", "did")]
    [InlineData("present-simple", "I ___ it now.", "am doing")]
    [InlineData("present-simple", "I ___ a doctor.", "am")]
    [InlineData("present-continuous", "I ___ it.", "do")]
    [InlineData("present-perfect", "I ___ it all day.", "have been doing")]
    [InlineData("present-perfect-continuous", "I ___ it.", "have done")]
    [InlineData("past-simple", "She ___ it.", "does")]
    [InlineData("past-continuous", "I ___ it.", "am doing")]
    [InlineData("past-perfect", "I ___ it.", "have done")]
    [InlineData("past-perfect-continuous", "He ___ it.", "has been doing")]
    [InlineData("future-simple", "I ___ it.", "did")]
    [InlineData("future-continuous", "I ___ it.", "will do")]
    [InlineData("future-perfect", "I ___ it.", "will do")]
    [InlineData("future-perfect-continuous", "I ___ it.", "will have done")]
    public void CanBe_Do_RejectsAnotherTense(string tense, string question, string answer) =>
        Assert.False(CanBe(GrammarTopic.DoId, tense, question, answer));

    [Theory]
    [InlineData("She ___ reading a book.", "is")]
    [InlineData("They ___ still playing.", "are")]
    [InlineData("___ you coming?", "Are")]
    [InlineData("Where ___ he going?", "is")]
    [InlineData("Is it ___?", "raining")]
    [InlineData("___ it raining?", "Is")]
    [InlineData("What___ you doing?", "'re")]
    [InlineData("She has ___ working all day.", "been")]
    [InlineData("I ___ waiting.", "will be")]
    [InlineData("She ___ not listening.", "was")]
    [InlineData("I am going to ___ a doctor.", "be")]
    [InlineData("I ___ going to be a doctor.", "am")]
    [InlineData("It ___ to be cold.", "is going")]
    [InlineData("He___ got a car.", "'s")]
    [InlineData("He___ gone home.", "’s")]
    [InlineData("The work ___.", "is done")]
    public void CanBe_ToBe_RejectsBeOfAnotherVerbInEveryTense(string question, string answer) =>
        AssertNoTense(GrammarTopic.ToBeId, question, answer);

    [Theory]
    [InlineData("I am going to ___ it.", "do")]
    [InlineData("I ___ going to do it.", "am")]
    [InlineData("___ you going to do it?", "Are")]
    [InlineData("She was going to ___ it.", "do")]
    public void CanBe_Do_RejectsGoingToInEveryTense(string question, string answer) =>
        AssertNoTense(GrammarTopic.DoId, question, answer);

    [Theory]
    [InlineData("present-simple", "The book ___ interesting.", "is")]
    [InlineData("present-simple", "It ___ the morning.", "is")]
    [InlineData("present-simple", "She ___ a caring person.", "is")]
    [InlineData("present-simple", "She ___ an engineering student.", "is")]
    [InlineData("present-simple", "His hobby ___ fishing.", "is")]
    [InlineData("present-simple", "___ smoking bad for you?", "Is")]
    [InlineData("present-simple", "There ___ parking behind the house.", "is")]
    [InlineData("past-simple", "There ___ a meeting.", "was")]
    [InlineData("past-simple", "___ the film exciting?", "Was")]
    [InlineData("present-simple", "Mr. Brown ___ a teacher.", "is")]
    [InlineData("past-simple", "Dr. Lee ___ at work.", "was")]
    [InlineData("present-perfect", "Mrs. Smith has ___ ill.", "been")]
    [InlineData("present-perfect", "Never have I ___ so happy.", "been")]
    [InlineData("present-perfect", "Never ___ I been so happy.", "have")]
    [InlineData("present-perfect", "He has once ___ to Rome.", "been")]
    [InlineData("present-perfect", "She has never before ___ late.", "been")]
    [InlineData("present-perfect", "I have since ___ there.", "been")]
    [InlineData("present-perfect", "It has so far ___ easy.", "been")]
    [InlineData("present-perfect", "I have most certainly ___ there.", "been")]
    [InlineData("future-simple", "It will perhaps ___ cold.", "be")]
    [InlineData("future-simple", "It will maybe ___ cold.", "be")]
    [InlineData("future-simple", "I will very soon ___ ready.", "be")]
    [InlineData("past-simple", "I ___ a shy child.", "used to be")]
    [InlineData("past-simple", "I ___ to be shy.", "used")]
    [InlineData("past-simple", "Did you use to ___ shy?", "be")]
    [InlineData("present-simple", "I ___ there at nine.", "have to be")]
    [InlineData("present-simple", "She ___ be quiet.", "has to")]
    [InlineData("past-simple", "We ___ up early.", "had to be")]
    [InlineData("future-simple", "I will have to ___ careful.", "be")]
    [InlineData("present-perfect", "I have had to ___ strong.", "be")]
    // "will" belongs to another clause.
    [InlineData("present-simple", "You will understand, but I ___ there now.", "have to be")]
    [InlineData("past-simple", "I had a meeting, so I ___ early.", "had to be")]
    [InlineData("present-simple", "She did not come because she ___ at work.", "has to be")]
    [InlineData("present-simple", "___ there parking behind the house?", "Is")]
    public void CanBe_ToBe_AcceptsOtherConstructions(string tense, string question, string answer) =>
        Assert.True(CanBe(GrammarTopic.ToBeId, tense, question, answer));

    [Theory]
    [InlineData("past-simple", "She used to ___ the cooking.", "do")]
    [InlineData("past-simple", "I ___ a lot of sport.", "used to do")]
    [InlineData("present-simple", "Do I have to ___ it?", "do")]
    [InlineData("present-simple", "He doesn't have to ___ it.", "do")]
    [InlineData("present-simple", "She ___ do her homework.", "has to")]
    [InlineData("past-simple", "Did you have to ___ that?", "do")]
    [InlineData("past-simple", "I ___ it again.", "had to do")]
    [InlineData("future-simple", "You will have to ___ it.", "do")]
    [InlineData("past-perfect", "She had had to ___ it alone.", "do")]
    public void CanBe_Do_AcceptsSemiModals(string tense, string question, string answer) =>
        Assert.True(CanBe(GrammarTopic.DoId, tense, question, answer));

    [Theory]
    [InlineData(GrammarTopic.ToBeId, "present-simple", "I ___ a shy child.", "used to be")]
    [InlineData(GrammarTopic.ToBeId, "present-perfect", "I ___ there.", "have to be")]
    [InlineData(GrammarTopic.ToBeId, "present-simple", "We ___ up early.", "had to be")]
    [InlineData(GrammarTopic.ToBeId, "past-perfect", "I had a meeting, so I ___ early.", "had to be")]
    [InlineData(GrammarTopic.DoId, "present-simple", "She used to ___ it.", "do")]
    [InlineData(GrammarTopic.DoId, "present-simple", "Did you have to ___ it?", "do")]
    public void CanBe_SemiModalOfAnotherTense_IsRejected(string topic, string tense, string question, string answer) =>
        Assert.False(CanBe(topic, tense, question, answer));

    private static void AssertNoTense(string topicId, string question, string answer) => Assert.Empty(
        GrammarTense.All.Where(tense => CanBe(topicId, tense.Id, question, answer)).Select(tense => tense.Name));

    [Fact]
    public void CanBe_BaseWordAfterBlank_IsIgnored()
    {
        Assert.True(CanBe(GrammarTopic.ToBeId, "past-simple", "I ___ (be) there.", "was."));
        Assert.True(CanBe(GrammarTopic.DoId, "future-simple", "I ___ (do) it.", "will do"));
    }

    [Fact]
    public void CanBe_OtherTopic_IsAlwaysTrue()
    {
        var others = GrammarTopic.All.Where(topic => topic.Id is not (GrammarTopic.ToBeId or GrammarTopic.DoId));

        Assert.All(others, topic =>
        {
            Assert.False(VerbFormRules.IsChecked(topic));
            Assert.True(VerbFormRules.CanBe(topic, GrammarTense.PastSimple, "I ___ it.", "banana"));
        });
    }

    private static bool CanBe(string topicId, string tense, string question, string answer) => VerbFormRules.CanBe(
        GrammarTopic.All.Single(topic => topic.Id == topicId),
        GrammarTense.All.Single(item => item.Id == tense),
        question,
        answer);
}
