namespace EnglishLearningApp.Presentation.Services;

public class PageService : IPageService
{
    private readonly Dictionary<string, Type> _pages = new();

    public Type? GetPageType(string key)
    {
        _pages.TryGetValue(key, out var pageType);
        return pageType;
    }

    public void RegisterPage<TPage>(string key) where TPage : class
    {
        _pages[key] = typeof(TPage);
    }
}
