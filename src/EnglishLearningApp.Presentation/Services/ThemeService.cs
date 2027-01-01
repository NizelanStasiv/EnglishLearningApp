using EnglishLearningApp.Domain.Enums;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace EnglishLearningApp.Presentation.Services;

public sealed class ThemeService : IThemeService
{
    private Window? _window;
    private FrameworkElement? _root;

    /// <summary>Sets the window and its content that get the theme.</summary>
    public void Initialize(Window window, FrameworkElement root)
    {
        _window = window;
        _root = root;
    }

    public void Apply(AppTheme theme)
    {
        if (_window is null || _root is null)
        {
            return;
        }

        _root.RequestedTheme = theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        _window.AppWindow.TitleBar.PreferredTheme = theme switch
        {
            AppTheme.Light => TitleBarTheme.Light,
            AppTheme.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode
        };
    }
}
