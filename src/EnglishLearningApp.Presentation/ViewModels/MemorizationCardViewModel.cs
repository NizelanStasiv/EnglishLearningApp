using CommunityToolkit.Mvvm.ComponentModel;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>One input of a memorization item and its result.</summary>
public partial class MemorizationAnswerViewModel(string label, int index) : ObservableObject
{
    public string Label => label;
    public string InputId => $"MemorizeAnswer{index}";
    public string ResultId => $"MemorizeResult{index}";

    /// <summary>The first input gets the focus of a new item.</summary>
    public bool IsFirst => index == 0;

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsAnswered { get; private set; }

    [ObservableProperty]
    public partial bool IsRight { get; private set; }

    [ObservableProperty]
    public partial bool IsWrong { get; private set; }

    [ObservableProperty]
    public partial string ResultText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string DifferenceText { get; private set; } = string.Empty;

    public void Show(AnswerPartCheck check)
    {
        IsAnswered = true;
        IsRight = check.IsCorrect;
        IsWrong = !check.IsCorrect;
        ResultText = check.IsCorrect
            ? $"{label}: right, {check.Part.DisplayText}"
            : $"{label}: wrong. Correct form: {check.Part.DisplayText}";
        DifferenceText = string.Join('\n', check.Mistakes.Select(EvaluationMessages.GetMistake));
    }
}

/// <summary>The item that the session shows.</summary>
public partial class MemorizationCardViewModel(MemorizationItem item) : ObservableObject
{
    public string Prompt => item.Prompt;
    public string Translation => item.Translation ?? string.Empty;
    public bool HasTranslation => Translation.Length > 0;
    public string Group => item.Group ?? string.Empty;
    public bool HasGroup => Group.Length > 0;

    public IReadOnlyList<MemorizationAnswerViewModel> Answers { get; } =
        item.Parts.Select((part, index) => new MemorizationAnswerViewModel(part.Label, index)).ToList();

    [ObservableProperty]
    public partial bool IsAnswered { get; private set; }

    [ObservableProperty]
    public partial string ContinueText { get; private set; } = "Check";

    [ObservableProperty]
    public partial string ReviewText { get; private set; } = string.Empty;

    public void Show(MemorizationAnswerResult result, bool isLast, DateTimeOffset now)
    {
        IsAnswered = true;
        for (var index = 0; index < Answers.Count; index++)
        {
            Answers[index].Show(result.Check.Parts[index]);
        }

        ReviewText = result.Check.IsCorrect
            ? MemorizationMessages.GetNextReview(result.Progress.DueAt, now)
            : "This item comes again in this session.";
        ContinueText = isLast ? "Finish" : "Next";
    }
}
