using CommunityToolkit.Mvvm.ComponentModel;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class DashboardViewModel(RuntimeViewModel runtime) : ObservableObject
{
    [ObservableProperty]
    public partial string WelcomeMessage { get; set; } = "Welcome to English Learning App";

    [ObservableProperty]
    public partial string CurrentLevel { get; set; } = "Not set";

    [ObservableProperty]
    public partial int ExercisesCompletedToday { get; set; }

    public RuntimeViewModel Runtime { get; } = runtime;

    [ObservableProperty]
    public partial bool IsLoading { get; set; }
}
