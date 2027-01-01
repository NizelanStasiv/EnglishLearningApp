using System.Text.RegularExpressions;
using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

/// <summary>
/// Describes one exercise type. To add a type, add an enum value, a definition here and a generation prompt.
/// </summary>
public sealed partial record ExerciseDefinition(ExerciseType Type, string Name, string Instruction)
{
    public const string Blank = "___";

    private static readonly Dictionary<ExerciseType, ExerciseDefinition> Definitions = new ExerciseDefinition[]
    {
        new(ExerciseType.MultipleChoice, "Multiple choice", "Select the correct answer.")
        {
            HasChoices = true
        },
        new(ExerciseType.FillInTheBlank, "Fill in the blank", "Type the missing words.")
        {
            Validate = exercise => HasOneBlank(exercise.Question)
                ? null
                : $"The question must contain exactly one blank: {Blank}."
        },
        new(ExerciseType.SentenceCorrection, "Sentence correction", "Write the sentence without the mistake.")
        {
            Validate = ValidateCorrection,
            CheckAnswer = (exercise, words) => words.SequenceEqual(AnswerText.GetWords(exercise.Question))
                ? new AnswerCheck(AnswerVerdict.Incorrect, [new AnswerMistake(MistakeKind.Unchanged)], IsConclusive: true)
                : null
        },
        new(ExerciseType.TranslateUkrainianToEnglish, "Translate to English", "Translate the sentence into English.")
        {
            Validate = exercise => IsTranslation(exercise.Question, exercise.ExpectedAnswer)
                ? null
                : "The question must be in Ukrainian and the answer in English."
        },
        new(ExerciseType.TranslateEnglishToUkrainian, "Translate to Ukrainian", "Translate the sentence into Ukrainian.")
        {
            Validate = exercise => IsTranslation(exercise.ExpectedAnswer, exercise.Question)
                ? null
                : "The question must be in English and the answer in Ukrainian."
        },
        new(ExerciseType.SelectCorrectTense, "Select the tense", "Select the tense that the sentence needs.")
        {
            HasChoices = true
        },
        new(ExerciseType.BuildSentenceFromWords, "Build a sentence", "Write a sentence. Use every word once.")
        {
            Validate = exercise => AnswerText.HaveSameWords(exercise.Question, exercise.ExpectedAnswer)
                ? null
                : "The answer must use exactly the words of the question.",
            CheckAnswer = CheckBuiltSentence
        },
        new(ExerciseType.ExplainGrammarMistake, "Explain the mistake",
            "Explain the grammar mistake in this sentence. You can write in Ukrainian or English.")
        {
            IsOpenEnded = true
        },
        new(ExerciseType.WordsInUse, "Words in use", "Type the correct form of the word in parentheses.")
        {
            RequiresWords = true,
            Validate = ValidateWordInUse,
            CheckAnswer = CheckWordInUse
        }
    }.ToDictionary(definition => definition.Type);

    public static IReadOnlyCollection<ExerciseDefinition> All => Definitions.Values;

    /// <summary>The types that need only a topic. A page without a word list offers these.</summary>
    public static IReadOnlyList<ExerciseDefinition> TopicBased { get; } =
        Definitions.Values.Where(definition => !definition.RequiresWords).ToList();

    public bool HasChoices { get; private init; }

    /// <summary>True when the exercises practise words that the user gives.</summary>
    public bool RequiresWords { get; private init; }

    /// <summary>True when only a judgment of the meaning can evaluate the answer.</summary>
    public bool IsOpenEnded { get; private init; }

    /// <summary>Returns a problem that is specific to this type, or null.</summary>
    internal Func<Exercise, string?> Validate { get; private init; } = _ => null;

    /// <summary>Returns a result that is specific to this type, or null to use the common rules.</summary>
    internal Func<Exercise, IReadOnlyList<string>, AnswerCheck?> CheckAnswer { get; private init; } = (_, _) => null;

    public static ExerciseDefinition Get(ExerciseType type) => Definitions[type];

    private static bool HasOneBlank(string question) => question.Split(Blank).Length == 2;

    /// <summary>The base word in parentheses after the blank, or null.</summary>
    public static string? GetBaseWord(string question) =>
        BaseWordPattern().Match(question) is { Success: true } match ? match.Groups[1].Value.Trim() : null;

    /// <summary>Removes the base word, so that the full sentence can be compared.</summary>
    internal static string RemoveBaseWord(string question) => BaseWordPattern().Replace(question, Blank);

    [GeneratedRegex(@"___\s*\(([^()]*)\)")]
    private static partial Regex BaseWordPattern();

    private static string? ValidateWordInUse(Exercise exercise) =>
        !HasOneBlank(exercise.Question) || string.IsNullOrEmpty(GetBaseWord(exercise.Question))
            ? $"The question must contain exactly one blank {Blank} with the base word in parentheses after it."
            : AnswerText.HasCyrillic(exercise.ExpectedAnswer) || exercise.ExpectedAnswer.Contains(Blank)
                ? "The answer must be only the missing English words."
                : null;

    /// <summary>Rejects an answer that clearly uses another word. Other answers need the common rules.</summary>
    private static AnswerCheck? CheckWordInUse(Exercise exercise, IReadOnlyList<string> words)
    {
        if (GetBaseWord(exercise.Question) is not { Length: > 0 } baseWord)
        {
            return null;
        }

        var answer = string.Join(' ', GetMissingWords(RemoveBaseWord(exercise.Question), words));
        if (WordForms.CouldBeFormOf(answer, baseWord))
        {
            return null;
        }

        var mistake = new AnswerMistake(MistakeKind.WrongWord, answer, exercise.ExpectedAnswer);
        return new AnswerCheck(AnswerVerdict.Incorrect, [mistake], IsConclusive: true);
    }

    /// <summary>The words for the blank, when the user typed the full sentence. Else all words of the answer.</summary>
    private static IReadOnlyList<string> GetMissingWords(string question, IReadOnlyList<string> words)
    {
        if (question.Split(Blank) is not [var start, var end])
        {
            return words;
        }

        var before = AnswerText.GetWords(start);
        var after = AnswerText.GetWords(end);
        var length = words.Count - before.Count - after.Count;
        return length > 0
            && words.Take(before.Count).SequenceEqual(before)
            && words.TakeLast(after.Count).SequenceEqual(after)
                ? words.Skip(before.Count).Take(length).ToList()
                : words;
    }

    private static bool IsTranslation(string ukrainian, string english) =>
        AnswerText.HasCyrillic(ukrainian) && !AnswerText.HasCyrillic(english);

    private static string? ValidateCorrection(Exercise exercise) =>
        AnswerText.AreEqual(exercise.Question, exercise.ExpectedAnswer)
            ? "The question must contain a mistake that the answer corrects."
            : null;

    private static AnswerCheck? CheckBuiltSentence(Exercise exercise, IReadOnlyList<string> words)
    {
        var expected = AnswerText.GetWords(exercise.ExpectedAnswer);
        if (AnswerText.HaveSameWords(expected, words))
        {
            return null;
        }

        // A different set of words breaks the task, so no other opinion is necessary.
        var check = WordComparison.Compare(expected, words);
        return check with { IsConclusive = true };
    }
}
