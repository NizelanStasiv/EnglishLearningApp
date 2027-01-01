using CommunityToolkit.Mvvm.ComponentModel;

namespace EnglishLearningApp.Presentation.ViewModels;

public enum ExerciseMode
{
    Grammar,
    Memorize,
    WordsInUse
}

/// <summary>The mode of the Exercises page. Other pages set it before they open that page.</summary>
public partial class PracticeModeState : ObservableObject
{
    [ObservableProperty]
    public partial ExerciseMode Mode { get; set; } = ExerciseMode.Grammar;
}
