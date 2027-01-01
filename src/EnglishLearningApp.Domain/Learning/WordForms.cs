using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Domain.Memorization.Lists;

namespace EnglishLearningApp.Domain.Learning;

/// <summary>
/// Tells whether a text can be a form of a word or phrase, or of a word of the same family. It is a rough check
/// that rejects a clearly different word. It does not check grammar.
/// </summary>
public static class WordForms
{
    private static readonly string[] Prefixes = ["un", "in", "im", "il", "ir", "dis", "mis", "non", "re"];
    private static readonly string[] Placeholders = ["to", "a", "an", "the", "sb", "sth", "somebody", "something"];

    // Word families can add these before the first letter: "large" and "enlarge", "legal" and "illegal".
    private static readonly string[] FamilyPrefixes =
    [
        .. Prefixes, "en", "em", "be", "a", "over", "under", "out", "up", "down", "fore", "for", "mid",
        "inter", "de", "pre", "pro", "co", "com", "con", "anti", "counter", "post", "self", "sub", "super",
        "trans", "semi", "auto", "micro", "multi", "mini", "hyper", "ultra", "ex"
    ];

    // Related words that do not start alike, and short forms such as "'m".
    private static readonly ILookup<string, string> SuppletiveForms = new[]
        {
            "good well", "i me my mine myself", "we us our ours ourselves", "she her hers herself",
            "one first once", "two second twice", "be m re s", "have ve s d", "will ll d", "would d",
            "must had", "can able"
        }
        .Select(line => line.Split(' '))
        .SelectMany(words => words.Skip(1).Select(form => (Base: words[0], Form: form)))
        .ToLookup(pair => pair.Base, pair => pair.Form);

    private static readonly Lazy<ILookup<string, string>> IrregularForms = new(() => BuiltInLists.All
        .SelectMany(list => list.Items)
        .Where(item => item.Key.StartsWith("irregular-verb:", StringComparison.Ordinal)
            || item.Key.StartsWith("plural:", StringComparison.Ordinal)
            || item.Key.StartsWith("comparison:", StringComparison.Ordinal))
        .SelectMany(item => item.Parts.SelectMany(part => part.Forms)
            .SelectMany(AnswerText.GetWords)
            .Select(form => (Base: item.Prompt, Form: form)))
        .Concat(new[] { "am", "is", "are", "being" }.Select(form => (Base: "be", Form: form)))
        .Concat(new[] { "has" }.Select(form => (Base: "have", Form: form)))
        .ToLookup(pair => pair.Base, pair => pair.Form));

    /// <summary>Every word of the phrase, except articles and placeholders, must be in the text in some form.</summary>
    public static bool IsFormOf(string text, string word)
    {
        var actual = AnswerText.GetWords(text);
        return GetImportantWords(word).All(item => actual.Any(other => IsRelated(item, other)));
    }

    /// <summary>
    /// False only when no word of the text can belong to the family of any word of the phrase. It is much more
    /// lenient than <see cref="IsFormOf"/>, so that a family form such as "length" for "long" passes.
    /// </summary>
    public static bool CouldBeFormOf(string text, string word)
    {
        var actual = AnswerText.GetWords(text);
        return GetImportantWords(word)
            .SelectMany(GetWithBaseForms)
            .Any(item => actual.Any(other => IsRelated(item, other)
                || SuppletiveForms[item].Contains(other)
                || IrregularForms.Value[other].Contains(item)
                || other[0] == item[0]
                || HasFamilyPrefix(other, item[0])));
    }

    /// <summary>The word and, when it is itself a form such as "was", the words that it is a form of.</summary>
    private static IEnumerable<string> GetWithBaseForms(string word) => IrregularForms.Value
        .Concat(SuppletiveForms)
        .Where(group => group.Contains(word))
        .Select(group => group.Key)
        .Prepend(word);

    private static bool HasFamilyPrefix(string word, char next) => FamilyPrefixes.Any(prefix =>
        word.StartsWith(prefix, StringComparison.Ordinal)
        && word[prefix.Length..].TrimStart('-') is [var first, ..]
        && first == next);

    private static IReadOnlyList<string> GetImportantWords(string word)
    {
        var words = AnswerText.GetWords(WordText.Normalize(word).Replace('/', ' '));
        var important = words.Where(item => !Placeholders.Contains(item)).ToList();
        return important.Count > 0 ? important : words;
    }

    private static bool IsRelated(string word, string form)
    {
        if (word == form || IrregularForms.Value[word].Contains(form))
        {
            return true;
        }

        // "die" and "dying".
        var stem = word.EndsWith("ie", StringComparison.Ordinal) ? $"{word[..^2]}y" : word;
        var required = Math.Max(2, (word.Length + 1) / 2);
        return SharesStart(stem, form, required)
            || SharesStart(word, form, required)
            || Prefixes.Any(prefix => form.StartsWith(prefix, StringComparison.Ordinal)
                && SharesStart(word, form[prefix.Length..], Math.Max(3, required)));
    }

    private static bool SharesStart(string first, string second, int length) =>
        first.Length >= length && second.Length >= length
        && first.AsSpan(0, length).SequenceEqual(second.AsSpan(0, length));
}
