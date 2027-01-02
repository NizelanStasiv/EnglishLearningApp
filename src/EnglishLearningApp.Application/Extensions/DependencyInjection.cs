using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Services;
using EnglishLearningApp.Application.Services.Learning;
using EnglishLearningApp.Application.Services.Memorization;
using EnglishLearningApp.Application.Services.Translation;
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
        services.AddSingleton<IWordTranslator, WordTranslator>();
        services.AddSingleton<ITextTranslator, TextTranslator>();
        services.TryAddSingleton(Random.Shared);
        // The storage of the progress comes from Infrastructure.
        services.AddSingleton<IMemorizationService, MemorizationService>();

        return services;
    }
}
