using CommunityToolkit.Mvvm.ComponentModel;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class LearningTopicsViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = "LearningTopics";
}
