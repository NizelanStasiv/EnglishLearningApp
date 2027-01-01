using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Presentation.Services;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    public partial string SelectedPageKey { get; set; } = PageKeys.Dashboard;

    public ShellViewModel(INavigationService navigationService)
    {
        _navigationService = navigationService;
    }

    [RelayCommand]
    private void NavigateTo(string pageKey)
    {
        _navigationService.NavigateTo(pageKey);
        SelectedPageKey = pageKey;
    }
}
