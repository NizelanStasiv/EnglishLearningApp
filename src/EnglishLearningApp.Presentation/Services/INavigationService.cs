namespace EnglishLearningApp.Presentation.Services;

public interface INavigationService
{
    void NavigateTo(string pageKey);

    event EventHandler<string>? Navigated;
}
