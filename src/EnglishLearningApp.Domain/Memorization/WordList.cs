namespace EnglishLearningApp.Domain.Memorization;

/// <param name="Translation">Ukrainian translation, or null when it is not known yet.</param>
public sealed record WordEntry(string English, string? Translation = null);

/// <summary>A named list of words of the user. The words are unique by <see cref="WordText.Normalize"/>.</summary>
public sealed record WordList
{
    public const int MaximumItems = 200;
    public const int MaximumNameLength = 60;
    public const int MaximumTranslationLength = 100;

    private static readonly string[] OptionalStarts = ["to ", "a ", "an ", "the "];

    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Name { get; init; }
    public IReadOnlyList<WordEntry> Items { get; init; } = [];

    /// <summary>The start of the progress key of every item of a list.</summary>
    public static string GetKeyPrefix(Guid listId) => $"word:{listId:N}:";

    /// <summary>A changed translation keeps the key, and a changed English word gets a new one.</summary>
    public static string GetItemKey(Guid listId, string english) => GetKeyPrefix(listId) + WordText.Normalize(english);

    /// <summary>
    /// Drill items of the words that have a translation. The prompt is the translation. When several words have
    /// the same translation, their prompts get the start of the word, so that the user knows which one is expected.
    /// </summary>
    public IReadOnlyList<MemorizationItem> ToMemorizationItems()
    {
        var entries = Items.Where(entry => !string.IsNullOrWhiteSpace(entry.Translation)).ToList();
        var sameTranslation = entries.ToLookup(entry => WordText.Normalize(entry.Translation!));
        return entries
            .Select(entry => new MemorizationItem(
                GetItemKey(Id, entry.English),
                GetPrompt(entry, sameTranslation[WordText.Normalize(entry.Translation!)]),
                [new AnswerPart("English", [entry.English]) { AlsoAccepted = GetShortForms(entry.English) }]))
            .ToList();
    }

    private static string GetPrompt(WordEntry entry, IEnumerable<WordEntry> sameTranslation)
    {
        var others = sameTranslation.Where(other => other != entry).Select(other => GetHintWord(other.English)).ToList();
        if (others.Count == 0)
        {
            return entry.Translation!;
        }

        // The hint never shows the whole word.
        var word = GetHintWord(entry.English);
        var length = 1;
        while (length < word.Length - 1 && others.Any(other => StartsAlike(word, other, length)))
        {
            length++;
        }

        // "big" and "bigger" start alike, so the number of letters tells them apart.
        var letters = word.Count(char.IsLetter);
        var count = others.Any(other => StartsAlike(word, other, length))
            ? $", {letters} {(letters == 1 ? "letter" : "letters")}"
            : string.Empty;
        return $"{entry.Translation} ({word[..Math.Min(length, word.Length - 1)]}…{count})";
    }

    private static bool StartsAlike(string word, string other, int length) =>
        other.Length >= length && word.Length >= length
        && string.Compare(word, 0, other, 0, length, StringComparison.OrdinalIgnoreCase) == 0;

    /// <summary>"to" or an article would make a useless hint.</summary>
    private static string GetHintWord(string english) =>
        GetShortForms(english) is [var shortForm, ..] ? shortForm : english;

    /// <summary>The user can leave out "to" of a verb or the article of a noun.</summary>
    private static List<string> GetShortForms(string english) => ChangesMeaningWithoutArticle(english)
        ? []
        : OptionalStarts
            .Where(start => english.StartsWith(start, StringComparison.OrdinalIgnoreCase))
            .Select(start => english[start.Length..])
            .ToList();

    /// <summary>"a few" means "some", and "few" means "almost none". "a little" is the same case.</summary>
    private static bool ChangesMeaningWithoutArticle(string english)
    {
        var normalized = WordText.Normalize(english);
        return normalized is "a few" or "a little" || normalized.StartsWith("a few ", StringComparison.Ordinal);
    }
}
