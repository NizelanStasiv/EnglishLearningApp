using System.Text.RegularExpressions;

namespace EnglishLearningApp.Domain.Learning;

/// <summary>
/// Tells whether the words of a blank can be "be" or "do" in a tense. It reads the verb phrase in the full
/// sentence, because the blank can hold only a part of it. In doubt it accepts: a wrong rejection loses a
/// correct exercise.
/// </summary>
public static partial class VerbFormRules
{
    private const int MaximumSubjectWords = 8;
    private const string Start = "zzstart";
    private const string End = "zzend";

    private static readonly HashSet<string> BeForms = ["am", "is", "are", "was", "were"];
    private static readonly HashSet<string> HaveForms = ["have", "has", "had"];
    private static readonly HashSet<string> DoForms = ["do", "does", "did"];
    private static readonly HashSet<string> Modals = ["can", "could", "would", "should", "may", "might", "must"];
    private static readonly HashSet<string> Stops =
        [.. BeForms, .. HaveForms, .. DoForms, .. Modals, "will", "shall", "zzs", "zzd"];

    // These can stand inside a verb phrase.
    private static readonly HashSet<string> Adverbs =
    [
        "not", "never", "ever", "always", "often", "just", "already", "still", "also", "even", "now", "soon",
        "all", "both", "yet", "sometimes", "no", "longer", "most", "then", "twice", "once", "since", "before",
        "perhaps", "maybe", "so", "far", "very"
    ];

    // After these words at the start of a statement, the word order is that of a question.
    private static readonly HashSet<string> InversionOpeners =
        ["never", "rarely", "seldom", "hardly", "nor", "neither"];

    // An -ing form after these words is a noun.
    private static readonly HashSet<string> Determiners =
        ["a", "an", "the", "this", "that", "my", "your", "his", "her", "its", "our", "their", "some", "any"];

    // After "'s", these words show that it is "has".
    private static readonly HashSet<string> HasParticiples = ["got", "gotten", "gone", "come"];

    // Adjectives and nouns that end in -ing. Each other -ing word makes "be" before it an auxiliary.
    private static readonly HashSet<string> IngWords =
    [
        "interesting", "boring", "exciting", "amazing", "surprising", "tiring", "willing", "missing", "charming",
        "annoying", "confusing", "relaxing", "disappointing", "frightening", "embarrassing", "fascinating",
        "entertaining", "shocking", "exhausting", "depressing", "inspiring", "demanding", "challenging",
        "rewarding", "promising", "outstanding", "pleasing", "satisfying", "terrifying", "thrilling", "touching",
        "moving", "striking", "convincing", "overwhelming", "misleading", "worrying", "irritating", "disgusting",
        "encouraging", "refreshing", "welcoming", "outgoing", "caring", "loving", "understanding", "hardworking",
        "easygoing", "forgiving", "upsetting", "stunning", "engaging", "comforting", "freezing", "boiling",
        "humiliating", "frustrating", "amusing", "astonishing", "alarming", "appealing", "morning", "evening",
        "building", "meeting", "wedding", "king", "ring", "thing", "nothing", "something", "anything",
        "everything", "ceiling", "feeling", "painting", "spring", "string", "wing", "beginning", "ending",
        "clothing", "darling", "sibling", "pudding", "during", "parking", "heating", "lightning", "training",
        "housing"
    ];

    // After these words, an -ing form is not a part of the verb phrase.
    private static readonly HashSet<string> GerundMarkers =
    [
        "of", "at", "about", "for", "in", "on", "by", "from", "with", "without", "after", "before", "to", "like",
        "worth", "busy", "enjoy", "love", "hate", "thing", "part", "problem", "job", "hobby", "dream", "goal",
        "passion", "sport", "activity"
    ];

    public static bool IsChecked(GrammarTopic topic) => topic.Id is GrammarTopic.ToBeId or GrammarTopic.DoId;

    /// <param name="question">A sentence with one <see cref="ExerciseDefinition.Blank"/>.</param>
    /// <returns>True for the other topics.</returns>
    public static bool CanBe(GrammarTopic topic, GrammarTense tense, string question, string answer)
    {
        if (!IsChecked(topic))
        {
            return true;
        }

        var filled = ExerciseDefinition.RemoveBaseWord(question).Replace(
            ExerciseDefinition.Blank, $" {Start} {answer.Trim().TrimEnd('.', '!', '?', ';')} {End} ");
        // The dot of a title does not end a sentence.
        var sentence = TitlePattern().Replace(filled, "$1");
        var wanted = (tense.Time, tense.IsPerfect, tense.IsContinuous);
        var isDo = topic.Id == GrammarTopic.DoId;
        var inBlank = false;
        foreach (Match segment in SegmentPattern().Matches(sentence))
        {
            var words = new List<string>();
            var blank = new HashSet<int>();
            var text = ShortVerbPattern().Replace(segment.Value, match => match.Groups[1].Value.ToLowerInvariant() switch
            {
                "m" => " am ",
                "re" => " are ",
                "ve" => " have ",
                "ll" => " will ",
                // 's and 'd have more than one meaning.
                var letter => $" zz{letter} "
            });
            foreach (var word in AnswerText.GetWords(text))
            {
                if (word is Start or End)
                {
                    inBlank = word == Start;
                }
                else
                {
                    if (inBlank)
                    {
                        blank.Add(words.Count);
                    }

                    words.Add(word);
                }
            }

            if (FindPhrases(words, segment.Value.EndsWith('?'), isDo)
                .Any(phrase => phrase.Tense == wanted && phrase.Words.Any(blank.Contains)))
            {
                return true;
            }
        }

        return false;
    }

    private sealed record Phrase((TenseTime, bool, bool) Tense, IReadOnlyList<int> Words);

    /// <summary>The verb phrases that use the verb of the topic.</summary>
    private static IEnumerable<Phrase> FindPhrases(List<string> words, bool isQuestion, bool isDo)
    {
        var used = new HashSet<int>();
        var verb = isDo ? "do" : "be";
        foreach (var phrase in FindSemiModals(words, isQuestion, used).Where(phrase => words[phrase.Words[2]] == verb))
        {
            yield return phrase;
        }

        for (var head = 0; head < words.Count; head++)
        {
            var first = words[head];
            if (!Stops.Contains(first) || Modals.Contains(first) || used.Contains(head)
                // "to have done" and "should do" have no tense.
                || (!BeForms.Contains(first) && head > 0
                    && (words[head - 1] == "to" || Modals.Contains(words[head - 1]))))
            {
                continue;
            }

            var chain = new List<int> { head };
            var isInverted = isQuestion || head == 0 || (head == 1 && InversionOpeners.Contains(words[0]));
            var position = head;
            var next = first switch
            {
                "will" or "shall" => new[] { "be", "have", "do" },
                "have" or "has" or "had" => ["been", "done"],
                "do" or "does" or "did" => ["do"],
                "zzs" or "zzd" => ["been", "done", "doing", "being", "do", "be", "have"],
                _ => ["doing", "being", "done"]
            };
            while (next.Length > 0
                && FindNext(words, position, next, isInverted && position == head) is { } found)
            {
                position = found;
                chain.Add(found);
                used.Add(found);
                next = words[found] switch
                {
                    "be" => ["doing", "being", "done"],
                    "have" => ["been", "done"],
                    "been" => ["doing", "being", "done"],
                    "being" => ["done"],
                    _ => []
                };
            }

            var rest = chain.Skip(1).Select(index => words[index]).ToList();
            var isPerfect = rest.Contains("been") || rest.Contains("have")
                || (HaveForms.Contains(first) && rest.Contains("done"));
            TenseTime? time = first switch
            {
                "will" or "shall" => TenseTime.Future,
                "was" or "were" or "had" or "did" => TenseTime.Past,
                "zzd" => isPerfect || rest.Contains("done") ? TenseTime.Past
                    : isQuestion && !rest.Contains("be") ? TenseTime.Past : null,
                _ => TenseTime.Present
            };
            if (time is not { } tenseTime)
            {
                continue;
            }

            isPerfect |= first is "zzs" or "zzd" && rest.Contains("done");
            var isContinuous = rest.Contains("doing") || rest.Contains("being");
            // "be" before another verb, as in "is reading" or "is going to be", is not a form to practise.
            var endsWithBe = rest.Count == 0
                ? BeForms.Contains(first) || first == "zzs"
                : rest[^1] is "be" or "been";
            if (!isDo && endsWithBe
                && IsAuxiliary(words, head, chain[^1], isInverted && rest.Count == 0))
            {
                continue;
            }

            var usesVerb = isDo
                ? DoForms.Contains(first) || (first == "zzd" && rest.Count == 0)
                    || rest.Any(word => word is "do" or "doing" or "done")
                // The same applies to "doing" and to the passive "done".
                : !rest.Contains("doing") && !rest.Contains("done") && (BeForms.Contains(first) || first is "zzs"
                    || rest.Any(word => word is "be" or "been" or "being"));
            if (usesVerb)
            {
                yield return new Phrase((tenseTime, isPerfect, isContinuous), chain);
            }

            // "Is being honest important?" and "The hardest part is being away" have no Continuous.
            var isShortToo = rest is ["being"] && chain[1] == head + 1
                && (isQuestion || (head > 0 && GerundMarkers.Contains(words[head - 1])));
            if (isShortToo && !isDo)
            {
                yield return new Phrase((tenseTime, false, false), [head]);
            }
        }
    }

    /// <summary>
    /// "used to be" is Past Simple, and "have to be" has the tense of "have". The words of each phrase are the
    /// first word, "to", the verb and, when there is one, the helper before them.
    /// </summary>
    private static List<Phrase> FindSemiModals(List<string> words, bool isQuestion, HashSet<int> used)
    {
        var phrases = new List<Phrase>();
        for (var index = 0; index + 2 < words.Count; index++)
        {
            var first = words[index];
            if (words[index + 1] != "to" || words[index + 2] is not ("be" or "do"))
            {
                continue;
            }

            var helper = FindHelper(words, index, isQuestion || InversionOpeners.Contains(words[0]));
            (TenseTime, bool, bool) tense;
            if (first is "used" or "use")
            {
                // "is used to" is not a tense of the verb.
                if (index > 0 && words[index - 1] is "am" or "is" or "are" or "was" or "were" or "be" or "been"
                    or "get" or "got" or "getting" or "zzs")
                {
                    continue;
                }

                tense = (TenseTime.Past, false, false);
            }
            else if (HaveForms.Contains(first))
            {
                var before = helper < 0 ? string.Empty : words[helper];
                var time = before switch
                {
                    "will" or "shall" => TenseTime.Future,
                    "did" => TenseTime.Past,
                    "do" or "does" or "has" or "have" => TenseTime.Present,
                    _ => first == "had" ? TenseTime.Past : TenseTime.Present
                };
                tense = (time, first == "had" && HaveForms.Contains(before), false);
            }
            else
            {
                continue;
            }

            used.Add(index);
            int[] phrase = helper < 0 ? [index, index + 1, index + 2] : [index, index + 1, index + 2, helper];
            phrases.Add(new Phrase(tense, phrase));
        }

        return phrases;
    }

    /// <summary>
    /// The helper of "have to", or -1. Only adverbs can stand between them, or also the subject in question order.
    /// A helper farther away belongs to another clause.
    /// </summary>
    private static int FindHelper(List<string> words, int position, bool allowSubject)
    {
        for (var index = position - 1; index >= 0 && position - index <= MaximumSubjectWords + 1; index--)
        {
            var word = words[index];
            if (word is "will" or "shall" or "do" or "does" or "did" or "have" or "has" or "had")
            {
                return index;
            }

            if (Stops.Contains(word) || (!allowSubject && !IsAdverb(word)))
            {
                break;
            }
        }

        return -1;
    }

    /// <summary>Whether the "be" at <paramref name="last"/> belongs to another verb.</summary>
    private static bool IsAuxiliary(List<string> words, int head, int last, bool allowSubject)
    {
        for (var index = last + 1; index < words.Count && index - last <= MaximumSubjectWords + 1; index++)
        {
            var word = words[index];
            if (words[head] == "zzs" && HasParticiples.Contains(word))
            {
                return true;
            }

            if (Stops.Contains(word))
            {
                return false;
            }

            if (word.Length > 4 && word.EndsWith("ing", StringComparison.Ordinal) && !word.Contains('-')
                && word != "being" && !IngWords.Contains(word))
            {
                var before = words[index - 1];
                var isNoun = GerundMarkers.Contains(before) || Determiners.Contains(before)
                    // "There is parking" and "Is there parking?"
                    || (head > 0 && words[head - 1] == "there") || words[head + 1] == "there"
                    // "Is swimming good?" and "My hobby is swimming."
                    || (index == head + 1
                        && (head == 0 ? allowSubject : GerundMarkers.Contains(words[head - 1])));
                return !isNoun;
            }

            if (!allowSubject && !IsAdverb(word))
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsAdverb(string word) =>
        Adverbs.Contains(word) || word.EndsWith("ly", StringComparison.Ordinal);

    /// <summary>
    /// The next part of a verb phrase. Only adverbs can stand before it, or also the subject in question order.
    /// </summary>
    private static int? FindNext(List<string> words, int position, string[] wanted, bool allowSubject)
    {
        for (var index = position + 1; index < words.Count && index - position <= MaximumSubjectWords + 1; index++)
        {
            var word = words[index];
            if (wanted.Contains(word))
            {
                return word is "doing" or "being" && GerundMarkers.Contains(words[index - 1]) ? null : index;
            }

            if (Stops.Contains(word) || (!allowSubject && !IsAdverb(word)))
            {
                return null;
            }
        }

        return null;
    }

    [GeneratedRegex(@"\b(Mr|Mrs|Ms|Dr|St)\.")]
    private static partial Regex TitlePattern();

    [GeneratedRegex(@"[^.!?;]+[.!?;]*")]
    private static partial Regex SegmentPattern();

    [GeneratedRegex(@"['\u2019\u2018\u02BC`\u00B4](s|d|m|re|ve|ll)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ShortVerbPattern();
}
