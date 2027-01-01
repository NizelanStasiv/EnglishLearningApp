namespace EnglishLearningApp.Domain.Learning;

/// <summary>Aligns two word lists and describes the differences.</summary>
internal static class WordComparison
{
    private const int MinimumSpellingLength = 5;
    private const int MaximumSpellingMistakes = 2;
    private const double PartiallyCorrectShare = 0.6;

    public static AnswerCheck Compare(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        if (AnswerText.HaveSameWords(expected, actual))
        {
            return new AnswerCheck(
                AnswerVerdict.PartiallyCorrect, [new AnswerMistake(MistakeKind.WordOrder)], IsConclusive: false);
        }

        var mistakes = Align(expected, actual);
        if (mistakes.Count <= MaximumSpellingMistakes && mistakes.All(mistake => mistake.Kind == MistakeKind.Spelling))
        {
            return new AnswerCheck(AnswerVerdict.MinorSpellingMistake, mistakes, IsConclusive: true);
        }

        var matched = expected.Count - mistakes.Count(mistake => mistake.Kind != MistakeKind.ExtraWord);
        var share = (double)matched / Math.Max(expected.Count, actual.Count);
        return new AnswerCheck(
            share >= PartiallyCorrectShare ? AnswerVerdict.PartiallyCorrect : AnswerVerdict.Incorrect,
            mistakes,
            IsConclusive: false);
    }

    private static List<AnswerMistake> Align(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        // Edit distance between the word lists.
        var costs = new int[expected.Count + 1, actual.Count + 1];
        for (var row = 0; row <= expected.Count; row++)
        {
            for (var column = 0; column <= actual.Count; column++)
            {
                costs[row, column] = row == 0 ? column
                    : column == 0 ? row
                    : Math.Min(
                        costs[row - 1, column - 1] + (expected[row - 1] == actual[column - 1] ? 0 : 1),
                        Math.Min(costs[row - 1, column], costs[row, column - 1]) + 1);
            }
        }

        var mistakes = new List<AnswerMistake>();
        for (int row = expected.Count, column = actual.Count; row > 0 || column > 0;)
        {
            if (row > 0 && column > 0)
            {
                var (expectedWord, actualWord) = (expected[row - 1], actual[column - 1]);
                var cost = expectedWord == actualWord ? 0 : 1;
                if (costs[row, column] == costs[row - 1, column - 1] + cost)
                {
                    if (cost > 0)
                    {
                        var kind = IsSpellingMistake(expectedWord, actualWord)
                            ? MistakeKind.Spelling
                            : MistakeKind.WrongWord;
                        mistakes.Add(new AnswerMistake(kind, actualWord, expectedWord));
                    }

                    row--;
                    column--;
                    continue;
                }
            }

            if (row > 0 && costs[row, column] == costs[row - 1, column] + 1)
            {
                mistakes.Add(new AnswerMistake(MistakeKind.MissingWord, Expected: expected[--row]));
            }
            else
            {
                mistakes.Add(new AnswerMistake(MistakeKind.ExtraWord, Actual: actual[--column]));
            }
        }

        mistakes.Reverse();
        return mistakes;
    }

    /// <summary>
    /// Accepts only two swapped letters, or one missing or extra consonant inside the word. A changed vowel or ending
    /// can be a grammar mistake, for example "write" and "wrote" or "work" and "works".
    /// </summary>
    internal static bool IsSpellingMistake(string expected, string actual)
    {
        var (shorter, longer) = expected.Length < actual.Length ? (expected, actual) : (actual, expected);
        if (shorter.Length < MinimumSpellingLength || longer.Length - shorter.Length > 1)
        {
            return false;
        }

        var index = 0;
        while (index < shorter.Length && shorter[index] == longer[index])
        {
            index++;
        }

        if (shorter.Length == longer.Length)
        {
            return index + 1 < longer.Length
                && shorter[index] == longer[index + 1]
                && shorter[index + 1] == longer[index]
                && shorter[(index + 2)..] == longer[(index + 2)..];
        }

        return index < shorter.Length - 1
            && !"aeiouyаеєиіїоуюя".Contains(longer[index])
            && shorter[index..] == longer[(index + 1)..];
    }
}
