using EnglishLearningApp.Domain.Memorization;
using Xunit;

namespace EnglishLearningApp.Domain.Tests;

public class WordListTests
{
    [Theory]
    [InlineData("cat - кіт")]
    [InlineData("cat – кіт")]
    [InlineData("cat — кіт")]
    [InlineData("cat—кіт")]
    [InlineData("cat = кіт")]
    [InlineData("cat: кіт")]
    [InlineData("cat\tкіт")]
    [InlineData("cat-кіт")]
    [InlineData("cat -кіт")]
    [InlineData("1. cat - кіт")]
    [InlineData("• cat - кіт;")]
    public void Parse_ReadsEverySeparator(string line)
    {
        var parsed = WordListParser.Parse(line);

        Assert.Equal([new WordEntry("cat", "кіт")], parsed.Entries);
        Assert.Empty(parsed.Problems);
    }

    [Theory]
    [InlineData("well-known", "well-known", null)]
    [InlineData("well-known - відомий", "well-known", "відомий")]
    [InlineData("well-known-відомий", "well-known", "відомий")]
    [InlineData("a.m.", "a.m.", null)]
    [InlineData("dog.", "dog", null)]
    [InlineData("look after - доглядати, пильнувати", "look after", "доглядати, пильнувати")]
    public void Parse_KeepsWordsAndPhrases(string line, string english, string? translation) =>
        Assert.Equal([new WordEntry(english, translation)], WordListParser.Parse(line).Entries);

    [Theory]
    [InlineData("T-shirt футболка", "T-shirt|футболка")]
    [InlineData("apple - яблуко, banana - банан", "apple|яблуко", "banana|банан")]
    [InlineData("apple-яблуко; look up — шукати", "apple|яблуко", "look up|шукати")]
    [InlineData("look up - шукати (у словнику, довіднику)", "look up|шукати (у словнику, довіднику)")]
    [InlineData("set - набір, комплект, ставити", "set|набір, комплект, ставити")]
    [InlineData(
        "arrive - прибувати (at - у місце, in - у місто)", "arrive|прибувати (at - у місце, in - у місто)")]
    public void Parse_ThenFormat_KeepsPairsAndCommas(string line, params string[] pairs)
    {
        var expected = pairs.Select(pair => pair.Split('|')).Select(pair => new WordEntry(pair[0], pair[1])).ToList();

        var parsed = WordListParser.Parse(line);
        var again = WordListParser.Parse(WordListParser.Format(parsed.Entries));

        Assert.Equal(expected, parsed.Entries);
        Assert.Empty(parsed.Problems);
        Assert.Equal(expected, again.Entries);
        Assert.Empty(again.Problems);
    }

    [Theory]
    [InlineData("go, went, gone - йти", "go, went, gone")]
    [InlineData("cat, dog - пес", "cat, dog")]
    public void Parse_SeveralWordsWithOneTranslation_ReportsTheLine(string line, string text)
    {
        var parsed = WordListParser.Parse($"fox\n{line}");

        Assert.Equal([new WordEntry("fox")], parsed.Entries);
        Assert.Equal([new WordListProblem(2, WordListProblemKind.InvalidWord, text)], parsed.Problems);
    }

    [Theory]
    [InlineData("cat - кіт, dog, fox - лис", "cat", "fox")]
    [InlineData("apple - яблуко, banana", "apple", null)]
    [InlineData("cat кіт, dog пес", "cat", null)]
    public void Parse_OtherWordInTranslation_ReportsTheLineAndSkipsTheWord(string line, string word, string? kept)
    {
        var parsed = WordListParser.Parse($"sun\n{line}");

        Assert.Equal(
            kept is null ? ["sun"] : ["sun", kept], parsed.Entries.Select(entry => entry.English));
        Assert.Equal([new WordListProblem(2, WordListProblemKind.OtherWordInTranslation, word)], parsed.Problems);
    }

    [Theory]
    [InlineData("look up - шукати (look for), знаходити", "look up", "шукати (look for), знаходити")]
    [InlineData("a.m. - до полудня", "a.m.", "до полудня")]
    [InlineData("computer - комп'ютер, ПК (PC)", "computer", "комп'ютер, ПК (PC)")]
    public void Parse_EnglishThatIsNoOtherWord_IsKept(string line, string english, string translation)
    {
        var parsed = WordListParser.Parse(line);

        Assert.Equal([new WordEntry(english, translation)], parsed.Entries);
        Assert.Empty(parsed.Problems);
    }

    [Fact]
    public void Parse_WordsWithoutTranslation_AreSeparatedByCommas()
    {
        var parsed = WordListParser.Parse("cat, dog, bird");

        Assert.Equal([new WordEntry("cat"), new WordEntry("dog"), new WordEntry("bird")], parsed.Entries);
        Assert.Empty(parsed.Problems);
    }

    [Theory]
    [InlineData("\r")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Parse_EveryLineEnd_KeepsLineNumbers(string end)
    {
        var parsed = WordListParser.Parse(string.Join(end, "cat, dog; cow", "", "Cat - кіт", "пес", "fox"));

        Assert.Equal(
            [new WordEntry("cat", "кіт"), new WordEntry("dog"), new WordEntry("cow"), new WordEntry("fox")],
            parsed.Entries);
        Assert.Equal(
            [
                new WordListProblem(3, WordListProblemKind.Duplicate, "Cat"),
                new WordListProblem(4, WordListProblemKind.InvalidWord, "пес")
            ],
            parsed.Problems);
    }

    [Fact]
    public void Parse_TooManyItems_ReportsOnce()
    {
        var text = string.Join('\n', Enumerable.Range(0, WordList.MaximumItems + 2).Select(Name));

        var parsed = WordListParser.Parse(text);

        Assert.Equal(WordList.MaximumItems, parsed.Entries.Count);
        var problem = Assert.Single(parsed.Problems);
        Assert.Equal((WordList.MaximumItems + 1, WordListProblemKind.TooManyItems), (problem.Line, problem.Kind));

        static string Name(int index) => $"w{(char)('a' + (index / 26))}{(char)('a' + (index % 26))}";
    }

    [Fact]
    public void Parse_Limits_OfTranslationWordAndText()
    {
        var longest = new string('ш', WordList.MaximumTranslationLength);
        var word = new string('a', WordText.MaximumLength);

        var parsed = WordListParser.Parse($"cat - {longest}\ndog - {longest}ш\n{word}\n{word}a");

        Assert.Equal(
            [new WordEntry("cat", longest), new WordEntry("dog"), new WordEntry(word)], parsed.Entries);
        Assert.Equal(
            [(2, WordListProblemKind.TranslationTooLong), (4, WordListProblemKind.InvalidWord)],
            parsed.Problems.Select(problem => (problem.Line, problem.Kind)));
        var tooLong = WordListParser.Parse(new string(' ', WordListParser.MaximumTextLength + 1));
        Assert.Equal(WordListProblemKind.TextTooLong, Assert.Single(tooLong.Problems).Kind);
        Assert.Empty(WordListParser.Parse(new string(' ', WordListParser.MaximumTextLength)).Problems);
    }

    [Fact]
    public void Format_ThenParse_GivesTheSameEntries()
    {
        WordEntry[] entries =
        [
            new("well-known", "відомий"), new("look after"), new("a.m.", "до полудня"), new("don't", "не - треба: так"),
            new("and/or")
        ];

        var parsed = WordListParser.Parse(WordListParser.Format(entries));

        Assert.Equal(entries, parsed.Entries);
        Assert.Empty(parsed.Problems);
    }

    [Theory]
    [InlineData("big", "large", "великий (b…)", "великий (l…)")]
    [InlineData("start", "stay", "великий (star…)", "великий (sta…, 4 letters)")]
    [InlineData("big", "bigger", "великий (bi…, 3 letters)", "великий (bigg…)")]
    [InlineData("to speak", "to say", "великий (sp…)", "великий (sa…)")]
    public void Prompts_OfEqualTranslations_GetHints(string first, string second, string firstPrompt, string secondPrompt)
    {
        var list = new WordList
        {
            Name = "n",
            Items = [new WordEntry(first, "великий"), new WordEntry(second, "Великий"), new WordEntry("skip", " ")]
        };

        var items = list.ToMemorizationItems();

        Assert.Equal(
            [firstPrompt, secondPrompt.Replace("великий", "Великий")], items.Select(item => item.Prompt));
        // The hint does not change the key.
        Assert.Equal(
            [WordList.GetItemKey(list.Id, first), WordList.GetItemKey(list.Id, second)], items.Select(item => item.Key));
    }

    [Fact]
    public void Keys_IgnoreCaseSpacesAndApostropheStyle()
    {
        var id = Guid.Parse("11111111-2222-3333-4444-555555555555");

        Assert.Equal("word:11111111222233334444555555555555:", WordList.GetKeyPrefix(id));
        Assert.Equal(WordList.GetItemKey(id, "don't  stop"), WordList.GetItemKey(id, " Don’t Stop "));
        Assert.StartsWith(WordList.GetKeyPrefix(id), WordList.GetItemKey(id, "cat"));
    }
}
