using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Infrastructure.Downloads;
using EnglishLearningApp.Infrastructure.Hardware;
using EnglishLearningApp.Infrastructure.LlamaCpp;
using EnglishLearningApp.Infrastructure.ModelManagement;
using EnglishLearningApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

        services.AddHttpClient(FileDownloader.HttpClientName);
        services.AddSingleton(new DownloadOptions());
        services.AddSingleton<FileDownloader>();

        services.AddSingleton(ModelStorageOptions.Create());
        services.AddSingleton<ModelFolderStore>();
        services.AddSingleton<IModelCatalog, EmbeddedModelCatalog>();
        services.AddSingleton<IModelManager, ModelManager>();

        // The server runs on this computer, so a system proxy must not see the requests.
        services.AddHttpClient(LlamaCppRuntime.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseProxy = false });
        services.AddSingleton(new LlamaCppOptions());
        services.AddSingleton<LlamaCppPackageManager>();
        services.AddSingleton<IRuntimePackageManager>(sp => sp.GetRequiredService<LlamaCppPackageManager>());
        services.AddSingleton<ILlamaServerLauncher, LlamaServerLauncher>();
        services.AddSingleton<ILocalModelRuntime, LlamaCppRuntime>();

        services.AddSingleton(LearningDatabaseOptions.Create());
        services.AddSingleton<IDbContextFactory<LearningDbContext>, LearningDbContextFactory>();
        services.AddSingleton<LearningDatabase>();
        services.AddSingleton<ILearningHistory, LearningHistory>();
        services.AddSingleton<ISettingsStore, SettingsStore>();
        services.AddSingleton<IWordListStore, WordListStore>();
        services.AddSingleton<MemorizationProgressStore>();
        services.AddSingleton<IMemorizationProgressStore>(sp => sp.GetRequiredService<MemorizationProgressStore>());
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ILearningDataExporter, LearningDataExporter>();

        return services;
    }
}
