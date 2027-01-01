using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Infrastructure.Hardware;
using EnglishLearningApp.Infrastructure.ModelManagement;
using Microsoft.Extensions.DependencyInjection;

namespace EnglishLearningApp.Infrastructure.Extensions;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddSingleton<ICpuProbe, CpuProbe>();
        services.AddSingleton<IMemoryProbe, MemoryProbe>();
        services.AddSingleton<IGraphicsAdapterSource, DxgiAdapterSource>();
        services.AddSingleton<INvidiaMemorySource, NvmlMemorySource>();
        services.AddSingleton<IGpuProbe, GpuProbe>();
        services.AddSingleton<IOperatingSystemProbe, OperatingSystemProbe>();
        services.AddSingleton<IStorageProbe, StorageProbe>();
        services.AddSingleton<IBackendProbe>(_ => new BackendProbe());
        services.AddSingleton<IHardwareAnalyzer, HardwareAnalyzer>();

        services.AddHttpClient(ModelDownloader.HttpClientName);
        services.AddSingleton(new ModelStorageOptions());
        services.AddSingleton<ModelDownloader>();
        services.AddSingleton<IModelCatalog, EmbeddedModelCatalog>();
        services.AddSingleton<IModelManager, ModelManager>();

        return services;
    }
}
