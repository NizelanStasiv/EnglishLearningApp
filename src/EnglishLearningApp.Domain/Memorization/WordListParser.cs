using System.Text;
using System.Text.RegularExpressions;

namespace EnglishLearningApp.Domain.Memorization;

public enum WordListProblemKind
{
    InvalidWord,
    Duplicate,
    TranslationTooLong,
    TooManyItems,
    TextTooLong,
    OtherWordInTranslation
}

/// <param name="Line">Line number from 1. It is 0 for a problem of the whole text.</param>
public sealed record WordListProblem(int Line, WordListProblemKind Kind, string Text);

/// <summary>Items with a problem are not in <see cref="Entries"/>, except a translation that is too long.</summary>
public sealed record ParsedWordList(IReadOnlyList<WordEntry> Entries, IReadOnlyList<WordListProblem> Problems);

/// <summary>
/// Reads pasted text. A line is "word - translation" (also with –, —, =, : or a tab), or plain words that commas
/// separate. A hyphen without spaces separates only when Cyrillic follows directly, so "well-known" stays one word.
/// Without a separator, a line splits where the Cyrillic text starts. One line can hold several pairs: a comma or
/// semicolon starts the next pair only after Cyrillic text and outside parentheses.
/// </summary>
public static partial class WordListParser
{
    /// <summary>Enough for the text of a full list.</summary>
    public const int MaximumTextLength = 40_000;

    public static ParsedWordList Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaximumTextLength)
        {
            return new ParsedWordList([], [new WordListProblem(0, WordListProblemKind.TextTooLong, string.Empty)]);
        }

        var entries = new List<WordEntry>();
        var positions = new Dictionary<string, int>();
        var problems = new List<WordListProblem>();
        var isFull = false;
        // A text box of Windows separates lines with a carriage return only.
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var number = 1; number <= lines.Length; number++)
        {
            var content = ListMarker().Replace(lines[number - 1].Trim(), string.Empty).Trim();
            foreach (var (english, translation) in SplitPairs(content).SelectMany(SplitPair))
            {
                Add(number, english, translation);
            }
        }

        return new ParsedWordList(entries, problems);

        void Add(int line, string english, string? translation)
        {
            if (!WordText.IsValidEnglish(english))
            {
                problems.Add(new WordListProblem(line, WordListProblemKind.InvalidWord, english));
                return;
            }

            // A second word would be lost without a message.
            if (translation is not null && HasOtherWord(translation))
            {
                problems.Add(new WordListProblem(line, WordListProblemKind.OtherWordInTranslation, english));
                return;
            }

            if (translation?.Length > WordList.MaximumTranslationLength)
            {
                problems.Add(new WordListProblem(line, WordListProblemKind.TranslationTooLong, english));
                translation = null;
            }

            var key = WordText.Normalize(english);
            if (positions.TryGetValue(key, out var position))
            {
                problems.Add(new WordListProblem(line, WordListProblemKind.Duplicate, english));

                // The duplicate can be the line that has the translation.
                if (entries[position].Translation is null)
                {
                    entries[position] = entries[position] with { Translation = translation };
                }

                return;
            }

            if (entries.Count == WordList.MaximumItems)
            {
                if (!isFull)
                {
                    problems.Add(new WordListProblem(line, WordListProblemKind.TooManyItems, english));
                    isFull = true;
                }

                return;
            }

            positions.Add(key, entries.Count);
            entries.Add(new WordEntry(english, translation));
        }
    }

    /// <summary>Removes spaces and punctuation at the ends of a translation.</summary>
    public static string TrimTranslation(string translation) =>
        translation.Trim().Trim(' ', '\t', '-', '–', '—', '=', ':', ';', ',');

    /// <summary>The text that <see cref="Parse"/> reads back, for editing a stored list.</summary>
    public static string Format(IEnumerable<WordEntry> entries) => string.Join(
        '\n',
        entries.Select(entry => entry.Translation is null ? entry.English : $"{entry.English} - {entry.Translation}"));

    /// <summary>
    /// True when a part after a comma or semicolon, outside parentheses, is only English, or is an English word
    /// with its own translation.
    /// </summary>
    private static bool HasOtherWord(string translation)
    {
        var depth = 0;
        var outside = new StringBuilder(translation.Length);
        foreach (var character in translation)
        {
            depth += character == '(' ? 1 : character == ')' && depth > 0 ? -1 : 0;
            if (depth == 0 && character != ')')
            {
                outside.Append(character);
            }
        }

        return outside.ToString().Split(',', ';').Skip(1).Select(part => part.Trim()).Any(part =>
            part.Any(char.IsAsciiLetter) && (!Cyrillic().IsMatch(part) || WordWithTranslation().IsMatch(part)));
    }

    private static IEnumerable<string> SplitPairs(string line)
    {
        var start = 0;
        var depth = 0;
        var hasCyrillic = false;
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (character == '(')
            {
                depth++;
            }
            else if (character == ')')
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (character is >= '\u0400' and <= '\u04FF')
            {
                hasCyrillic = true;
            }
            else if (character is ',' or ';' && depth == 0 && hasCyrillic && PairStart().IsMatch(line, index + 1))
            {
                yield return line[start..index];
                start = index + 1;
                hasCyrillic = false;
            }
        }

        yield return line[start..];
    }

    private static IEnumerable<(string English, string? Translation)> SplitPair(string pair)
    {
        var content = pair.Trim();
        if (content.Length == 0)
        {
            return [];
        }

        var (end, translationStart) = FindSeparator(content);
        if (end < 0)
        {
            return content.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(word => (Clean(word), (string?)null));
        }

        var translation = TrimTranslation(content[translationStart..]);
        return [(Clean(content[..end]), translation.Length > 0 ? translation : null)];
    }

    /// <summary>The end of the English text and the start of the translation, or -1.</summary>
    private static (int End, int TranslationStart) FindSeparator(string line)
    {
        for (var index = 0; index < line.Length; index++)
        {
            if (line[index] is '\t' or '–' or '—' or '=' or ':'
                || (line[index] == '-'
                    && (index == 0 || index == line.Length - 1
                        || char.IsWhiteSpace(line[index - 1]) || char.IsWhiteSpace(line[index + 1]))))
            {
                return (index, index + 1);
            }
        }

        var cyrillic = Cyrillic().Match(line);
        if (!cyrillic.Success || cyrillic.Index == 0)
        {
            return (-1, -1);
        }

        // "cat-кіт", or "T-shirt футболка" without a separator.
        var before = line[cyrillic.Index - 1];
        return before == '-' ? (cyrillic.Index - 1, cyrillic.Index)
            : char.IsWhiteSpace(before) && line[..cyrillic.Index].Any(char.IsAsciiLetter)
                ? (cyrillic.Index, cyrillic.Index)
                : (-1, -1);
    }

    private static string Clean(string word)
    {
        var result = word.Trim().TrimEnd(',', ';', '!', '?').Trim();

        // A dot at the end of a sentence goes, but the dots of "a.m." stay.
        return result.EndsWith('.') && result.IndexOf('.') == result.Length - 1 ? result[..^1].TrimEnd() : result;
    }

    // Bullets and numbers of a pasted list.
    [GeneratedRegex(@"^(?:[-*•]\s+|\d{1,3}[.)]\s*)")]
    private static partial Regex ListMarker();

    // The start of another "word - translation" pair.
    [GeneratedRegex(@"\G\s*[A-Za-z][A-Za-z '’./-]*?(?:\s*[–—=:\t]|\s+-|-\s|-(?=\p{IsCyrillic}))\s*\p{IsCyrillic}")]
    private static partial Regex PairStart();

    // "dog пес" or "dog - пес", but not "USB-накопичувач".
    [GeneratedRegex(@"^[A-Za-z][A-Za-z '’./-]*?[\s–—=:][\s–—=:-]*\p{IsCyrillic}")]
    private static partial Regex WordWithTranslation();

    [GeneratedRegex(@"\p{IsCyrillic}")]
    private static partial Regex Cyrillic();
}
