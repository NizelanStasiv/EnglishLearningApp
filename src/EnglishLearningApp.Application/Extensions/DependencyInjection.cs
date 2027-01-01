using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Services;
using EnglishLearningApp.Application.Services.Learning;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EnglishLearningApp.Application.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddSingleton<IModelRecommendationEngine, ModelRecommendationEngine>();
        services.AddSingleton<IModelRuntimeManager, ModelRuntimeManager>();
        services.AddSingleton<StructuredGenerator>();
        services.AddSingleton<ExerciseGenerator>();
        services.AddSingleton<AnswerEvaluator>();
        services.AddSingleton<ExplanationGenerator>();
        services.AddSingleton<IAIService, AIService>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ILearningService, LearningService>();

        return services;
    }
}
