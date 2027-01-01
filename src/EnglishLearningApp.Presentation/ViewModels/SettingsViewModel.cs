using CommunityToolkit.Mvvm.ComponentModel;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = "Settings";
}
