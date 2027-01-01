namespace EnglishLearningApp.Domain.Learning;

public enum AnswerVerdict
{
    Correct,

    /// <summary>Correct, but different from the expected answer.</summary>
    CorrectAlternative,
    MinorSpellingMistake,
    GrammarMistake,
    PartiallyCorrect,
    Incorrect
}

public enum MistakeKind
{
    WrongChoice,
    Unchanged,
    Spelling,
    Grammar,
    WordOrder,
    MissingWord,
    ExtraWord,
    WrongWord,
    Meaning
}

/// <param name="Actual">Text that the user wrote.</param>
/// <param name="Expected">Text that is correct.</param>
/// <param name="Comment">Explanation in the language that the user selected.</param>
public sealed record AnswerMistake(
    MistakeKind Kind, string? Actual = null, string? Expected = null, string? Comment = null);

/// <param name="IsConclusive">False when the rules give only an estimate, so the answer needs another opinion.</param>
public sealed record AnswerCheck(AnswerVerdict Verdict, IReadOnlyList<AnswerMistake> Mistakes, bool IsConclusive);

public static class AnswerVerdictExtensions
{
    public static bool IsCorrect(this AnswerVerdict verdict) =>
        verdict is AnswerVerdict.Correct or AnswerVerdict.CorrectAlternative;
}
