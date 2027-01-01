using CommunityToolkit.Mvvm.ComponentModel;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class ExerciseViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = "Exercise";
}
