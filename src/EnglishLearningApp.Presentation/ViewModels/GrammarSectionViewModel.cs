using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning.Reference;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>A rule in one language. Its content is created only while it is expanded.</summary>
public partial class GrammarRuleViewModel(GrammarRule rule, ExplanationLanguage language) : ObservableObject
{
    public string Id => $"GrammarRule-{rule.Id}";
    public string Title => rule.Title;
    public string Explanation => rule.Explanation.Get(language);
    public string Forms => string.Join('\n', rule.Forms);
    public IReadOnlyList<string> Examples => rule.Examples;
    public IReadOnlyList<GrammarCorrection> Mistakes => rule.Mistakes;
    public bool HasMistakes => rule.Mistakes.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Details))]
    public partial bool IsExpanded { get; set; }

    public IReadOnlyList<GrammarRuleViewModel> Details => IsExpanded ? [this] : [];
}

/// <param name="rules">The rules to show, which a search can reduce.</param>
public partial class GrammarSectionViewModel(
    GrammarSection section, IReadOnlyList<GrammarRuleViewModel> rules, ICommand practiceCommand) : ObservableObject
{
    public string Id => $"GrammarSection-{section.Id}";
    public string Title => section.Title;
    public string? TopicId => section.TopicId;
    public bool HasPractice => section.TopicId is not null;
    public string PracticeId => $"GrammarPractice-{section.Id}";
    public string PracticeName => $"Practice {section.Title}";
    public ICommand PracticeCommand => practiceCommand;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleRules))]
    public partial bool IsExpanded { get; set; }

    public IReadOnlyList<GrammarRuleViewModel> VisibleRules => IsExpanded ? rules : [];
}
