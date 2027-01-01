using CommunityToolkit.Mvvm.ComponentModel;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>One check box of the tense selection.</summary>
public partial class TenseOptionViewModel(GrammarTense tense, Action selectionChanged) : ObservableObject
{
    public GrammarTense Tense => tense;
    public string Name => tense.Name;
    public string AutomationId => $"Tense-{tense.Id}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>True when the selected topic can use the tense.</summary>
    [ObservableProperty]
    public partial bool IsSupported { get; set; }

    partial void OnIsSelectedChanged(bool value) => selectionChanged();
}
