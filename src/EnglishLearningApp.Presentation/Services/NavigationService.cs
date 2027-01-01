using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Services;

/// <summary>
/// Navigates between pages using DI-resolved page instances.
/// WinUI 3 Frame.Navigate(Type) requires a parameterless constructor.
/// Pages with constructor injection use Frame.Content instead.
/// </summary>
public class NavigationService : INavigationService
{
    private Frame? _frame;
    private readonly IPageService _pageService;
    private readonly Func<Type, object> _pageFactory;
    private string _currentPageKey = string.Empty;

    public NavigationService(IPageService pageService, Func<Type, object> pageFactory)
    {
        _pageService = pageService;
        _pageFactory = pageFactory;
    }

    public bool CanGoBack => false; // Back navigation not implemented in Phase 1

    public event EventHandler<string>? Navigated;

    public void Initialize(Frame frame)
    {
        _frame = frame;
    }

    public void NavigateTo(string pageKey, object? parameter = null)
    {
        if (_frame is null)
        {
            return;
        }

        if (pageKey == _currentPageKey)
        {
            return;
        }

        var pageType = _pageService.GetPageType(pageKey);
        if (pageType is null)
        {
            return;
        }

        var page = _pageFactory(pageType);
        _frame.Content = page;
        _currentPageKey = pageKey;
        Navigated?.Invoke(this, pageKey);
    }

    public void GoBack()
    {
        // Back navigation will be implemented in a later phase
    }
}
