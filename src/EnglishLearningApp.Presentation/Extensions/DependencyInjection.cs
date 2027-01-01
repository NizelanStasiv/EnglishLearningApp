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

        // ViewModels
        services.AddTransient<ShellViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<ExerciseViewModel>();
        services.AddTransient<LearningTopicsViewModel>();
        services.AddTransient<AIModelsViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<HardwareViewModel>();

        return services;
    }
}
