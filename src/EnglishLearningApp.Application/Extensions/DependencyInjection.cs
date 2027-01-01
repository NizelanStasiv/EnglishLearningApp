using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EnglishLearningApp.Application.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddSingleton<IModelRecommendationEngine, ModelRecommendationEngine>();
        services.AddSingleton<IModelRuntimeManager, ModelRuntimeManager>();

        return services;
    }
}
