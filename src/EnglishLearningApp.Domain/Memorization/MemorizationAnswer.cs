using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Domain.Memorization;

/// <param name="Mistakes">Differences from the closest correct form. Empty when the part is correct.</param>
public sealed record AnswerPartCheck(
    AnswerPart Part, string Answer, bool IsCorrect, IReadOnlyList<AnswerMistake> Mistakes);

public sealed record MemorizationCheck(IReadOnlyList<AnswerPartCheck> Parts)
{
    public bool IsCorrect => Parts.All(part => part.IsCorrect);
}

/// <summary>Compares typed answers with an item. A small spelling mistake is wrong, but it is described.</summary>
public static class MemorizationAnswer
{
    private static readonly string[] Separators = ["/", ",", " or "];

    /// <param name="answers">One answer for each part, in the order of the parts. A missing answer is wrong.</param>
    public static MemorizationCheck Check(MemorizationItem item, IReadOnlyList<string> answers)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(answers);

        return new MemorizationCheck(item.Parts
            .Select((part, index) => CheckPart(part, index < answers.Count ? answers[index].Trim() : string.Empty))
            .ToList());
    }

    private static AnswerPartCheck CheckPart(AnswerPart part, string answer)
    {
        var accepted = part.Forms.Concat(part.AlsoAccepted).ToList();
        if (IsAccepted(accepted, answer)
            // The user can type several correct forms, for example "was/were".
            || (answer.Split(Separators, StringSplitOptions.TrimEntries) is { Length: > 1 } several
                && several.All(form => IsAccepted(accepted, form))))
        {
            return new AnswerPartCheck(part, answer, IsCorrect: true, []);
        }

        var words = AnswerText.GetWords(answer);
        var mistakes = part.Forms
            .Select(form => WordComparison.Compare(AnswerText.GetWords(form), words).Mistakes)
            .MinBy(list => (list.Count, list.Count(mistake => mistake.Kind != MistakeKind.Spelling)))!;
        return new AnswerPartCheck(part, answer, IsCorrect: false, mistakes);
    }

    private static bool IsAccepted(List<string> accepted, string answer) =>
        AnswerText.GetWords(answer).Count > 0 && accepted.Any(form => AnswerText.AreEqual(form, answer));
}
