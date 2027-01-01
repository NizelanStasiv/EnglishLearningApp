using CommunityToolkit.Mvvm.ComponentModel;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class AIModelsViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = "AIModels";
}
