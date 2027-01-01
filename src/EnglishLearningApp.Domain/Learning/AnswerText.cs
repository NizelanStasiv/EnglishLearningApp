using System.Text;
using System.Text.RegularExpressions;
using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

/// <summary>Compares text without regard to case, punctuation and English contractions.</summary>
public static partial class AnswerText
{
    private static readonly Dictionary<string, string> Contractions = new()
    {
        ["can't"] = "can not", ["cannot"] = "can not", ["won't"] = "will not", ["shan't"] = "shall not",
        ["let's"] = "let us", ["i'm"] = "i am"
    };

    // With these words, 's is a verb. With other words it can be a possessive form.
    private static readonly HashSet<string> SubjectsWithVerb =
        ["he", "she", "it", "that", "there", "here", "what", "who", "where", "how"];

    public static IReadOnlyList<string> GetWords(string text)
    {
        var normalized = new StringBuilder(text.Length);
        foreach (var character in text.Trim().ToLowerInvariant())
        {
            normalized.Append(character switch
            {
                '\u2019' or '\u2018' or '\u02BC' or '`' or '\u00B4' => '\'',
                '\'' or '-' => character,
                _ when char.IsLetterOrDigit(character) => character,
                _ => ' '
            });
        }

        return normalized.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Trim('\'', '-'))
            .Where(word => word.Length > 0)
            .SelectMany(Expand)
            .ToList();
    }

    public static bool AreEqual(string first, string second) => GetWords(first).SequenceEqual(GetWords(second));

    public static bool HaveSameWords(string first, string second) => HaveSameWords(GetWords(first), GetWords(second));

    public static bool HaveSameWords(IEnumerable<string> first, IEnumerable<string> second) =>
        first.Order(StringComparer.Ordinal).SequenceEqual(second.Order(StringComparer.Ordinal));

    public static bool HasCyrillic(string text) => text.Any(character => character is >= '\u0400' and <= '\u04FF');

    /// <summary>Letters that Russian has and Ukrainian does not.</summary>
    public static bool HasRussianLetters(string text) => text.Any(character => "ыэъёЫЭЪЁ".Contains(character));

    /// <summary>
    /// True when a text that explains something is in the language. An English explanation can quote Ukrainian
    /// words, but only inside quotation marks.
    /// </summary>
    public static bool IsExplanation(string? text, ExplanationLanguage language)
    {
        if (text is null)
        {
            return false;
        }

        if (language == ExplanationLanguage.Ukrainian)
        {
            return HasCyrillic(text) && !HasRussianLetters(text);
        }

        var ownText = Quotation().Replace(text, " ");
        return !HasCyrillic(ownText) && ownText.Any(char.IsAsciiLetter);
    }

    // A single quote starts and ends a quotation only outside a word. Between two letters it is an apostrophe.
    [GeneratedRegex(
        """
        "[^"]*"|\u201C[^\u201D]*\u201D|\u201E[^\u201C\u201D]*[\u201C\u201D]|\u00AB[^\u00BB]*\u00BB
        |(?<!\p{L})['\u2018](?:[^'\u2018\u2019]|(?<=\p{L})['\u2019](?=\p{L}))*['\u2019](?!\p{L})
        """,
        RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Quotation();

    private static IEnumerable<string> Expand(string word)
    {
        if (Contractions.TryGetValue(word, out var expansion))
        {
            return expansion.Split(' ');
        }

        var apostrophe = word.LastIndexOf('\'');
        if (apostrophe <= 0)
        {
            return [word];
        }

        var start = word[..apostrophe];
        return word[apostrophe..] switch
        {
            "'t" when start.EndsWith('n') => [start[..^1], "not"],
            "'re" => [start, "are"],
            "'ll" => [start, "will"],
            "'ve" => [start, "have"],
            "'s" when SubjectsWithVerb.Contains(start) => [start, "is"],
            _ => [word]
        };
    }
}
