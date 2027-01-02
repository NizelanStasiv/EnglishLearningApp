using EnglishLearningApp.Presentation.Services;
using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace EnglishLearningApp.Presentation.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddPresentationServices(this IServiceCollection services)
    {
        // Services
        services.AddSingleton<PageService>();
        services.AddSingleton<IPageService>(sp => sp.GetRequiredService<PageService>());

        // NavigationService with page factory from DI
        services.AddSingleton<NavigationService>(sp =>
            new NavigationService(
                sp.GetRequiredService<IPageService>(),
                type => sp.GetRequiredService(type)));
        services.AddSingleton<INavigationService>(sp => sp.GetRequiredService<NavigationService>());

        services.AddSingleton<DialogService>();
        services.AddSingleton<IDialogService>(sp => sp.GetRequiredService<DialogService>());

        services.AddSingleton<ThemeService>();
        services.AddSingleton<IThemeService>(sp => sp.GetRequiredService<ThemeService>());
        services.AddSingleton<SerialTaskQueue>(); // Keeps the order of settings saves between pages

        // ViewModels
        services.AddTransient<DashboardViewModel>();
        services.AddSingleton<ExerciseViewModel>(); // Keeps the exercise set between pages
        services.AddSingleton<PracticeModeState>();
        services.AddSingleton<ModelShortcutViewModel>();
        services.AddSingleton<WordsInUseViewModel>(); // Keeps the exercise set between pages
        services.AddSingleton<MemorizeViewModel>(); // Keeps the session between pages
        services.AddSingleton<WordListLibrary>();
        services.AddSingleton<WordListEditorViewModel>(); // Keeps the typed text between pages
        services.AddTransient<GrammarViewModel>();
        services.AddTransient<MemorizationCatalogViewModel>();
        services.AddTransient<LearningTopicsViewModel>();
        services.AddSingleton<RuntimeViewModel>();
        services.AddSingleton<SelectionTranslationViewModel>(); // Runs one translation at a time
        services.AddSingleton<AIModelsViewModel>(); // Keeps downloads alive between pages
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<HardwareViewModel>();

        return services;
    }
}
