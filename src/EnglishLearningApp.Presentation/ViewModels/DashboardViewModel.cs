using CommunityToolkit.Mvvm.ComponentModel;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class DashboardViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string WelcomeMessage { get; set; } = "Welcome to English Learning App";

    [ObservableProperty]
    public partial string CurrentLevel { get; set; } = "Not set";

    [ObservableProperty]
    public partial int ExercisesCompletedToday { get; set; }

    [ObservableProperty]
    public partial string AiStatus { get; set; } = "Not initialized";

    [ObservableProperty]
    public partial bool IsLoading { get; set; }
}
