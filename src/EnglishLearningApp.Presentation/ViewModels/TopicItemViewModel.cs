using CommunityToolkit.Mvvm.ComponentModel;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>One grammar topic with its progress at the level that the page shows.</summary>
public partial class TopicItemViewModel(GrammarTopic topic) : ObservableObject
{
    public string TopicId => topic.Id;
    public string Name => topic.Name;
    public string ButtonId => $"Practice-{topic.Id}";
    public string ButtonName => $"Practice {topic.Name}";

    /// <summary>Empty until the progress is loaded.</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusGlyph { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CountText { get; private set; } = string.Empty;

    public void Show(TopicProgress progress)
    {
        (StatusText, StatusGlyph) = progress.Status switch
        {
            TopicStatus.Completed => ("Completed", "\uE930"),
            TopicStatus.InProgress => ("In progress", "\uE823"),
            _ => ("Not started", "\uECCA")
        };
        var answers = progress.Completed == 1 ? "1 answer" : $"{progress.Completed} answers";
        CountText = $"{answers}, {progress.Correct} correct";
    }
}
