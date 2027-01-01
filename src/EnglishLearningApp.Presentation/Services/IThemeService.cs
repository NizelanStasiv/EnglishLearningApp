using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Presentation.Services;

public interface IThemeService
{
    /// <summary>Applies the theme to the window. Call it on the UI thread.</summary>
    void Apply(AppTheme theme);
}
