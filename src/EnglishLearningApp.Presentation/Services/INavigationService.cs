namespace EnglishLearningApp.Presentation.Services;

public interface INavigationService
{
    bool CanGoBack { get; }

    void NavigateTo(string pageKey, object? parameter = null);

    void GoBack();

    event EventHandler<string>? Navigated;
}
