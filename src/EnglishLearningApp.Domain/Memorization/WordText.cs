namespace EnglishLearningApp.Domain.Memorization;

/// <summary>Rules for English words and phrases that the user enters.</summary>
public static class WordText
{
    public const int MaximumLength = 60;

    /// <summary>
    /// True for one line with Latin letters, spaces, hyphens, apostrophes, dots and slashes. Other characters could
    /// change the meaning of a model prompt.
    /// </summary>
    public static bool IsValidEnglish(string? text) =>
        text is { Length: > 0 and <= MaximumLength }
        && text.Any(IsLatinLetter)
        && text.All(character => IsLatinLetter(character)
            || character is ' ' or '-' or '\'' or '\u2019' or '.' or '/');

    /// <summary>Two texts with the same result are the same word. Keys of word items contain this result.</summary>
    public static string Normalize(string text) =>
        string.Join(' ', text.Replace('\u2019', '\'').ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static bool IsLatinLetter(char character) => character < '\u0250' && char.IsLetter(character);
}
