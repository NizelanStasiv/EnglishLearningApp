using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Presentation;

internal static class EvaluationMessages
{
    public static string GetVerdict(AnswerVerdict verdict) => verdict switch
    {
        AnswerVerdict.Correct => "Correct",
        AnswerVerdict.CorrectAlternative => "Correct. Your answer is another valid option.",
        AnswerVerdict.MinorSpellingMistake => "Almost correct. Check the spelling.",
        AnswerVerdict.GrammarMistake => "There is a grammar mistake",
        AnswerVerdict.PartiallyCorrect => "Partially correct",
        _ => "Incorrect"
    };

    public static string GetMistakeKind(MistakeKind kind) => kind switch
    {
        MistakeKind.WrongChoice => "Wrong option",
        MistakeKind.Unchanged => "You did not change the sentence",
        MistakeKind.Spelling => "Spelling",
        MistakeKind.Grammar => "Grammar",
        MistakeKind.WordOrder => "Word order",
        MistakeKind.MissingWord => "Missing word",
        MistakeKind.ExtraWord => "Extra word",
        MistakeKind.WrongWord => "Wrong word",
        _ => "Meaning"
    };

    public static string GetMistake(AnswerMistake mistake)
    {
        var title = GetMistakeKind(mistake.Kind);
        var words = (string.IsNullOrWhiteSpace(mistake.Actual), string.IsNullOrWhiteSpace(mistake.Expected)) switch
        {
            (false, false) => $": {mistake.Actual} → {mistake.Expected}",
            (false, true) => $": {mistake.Actual}",
            (true, false) => $": {mistake.Expected}",
            _ => string.Empty
        };
        var comment = string.IsNullOrWhiteSpace(mistake.Comment) ? string.Empty : $". {mistake.Comment}";
        return title + words + comment;
    }

    public static string GetSource(EvaluationSource source) => source switch
    {
        EvaluationSource.AI => "The AI model checked this answer. It can make mistakes.",
        EvaluationSource.Estimate => "The AI model could not check this answer, so the result is an estimate.",
        _ => string.Empty
    };
}
