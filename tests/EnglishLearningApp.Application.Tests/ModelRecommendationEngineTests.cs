using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class ModelRecommendationEngineTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    // Estimates with overhead: small about 2.6 GB, medium about 6.8 GB, large about 15.3 GB.
    private static readonly ModelMetadata Small = CreateModel("small", sizeGb: 2, activeBillions: 2, rank: 1);
    private static readonly ModelMetadata Medium = CreateModel("medium", sizeGb: 6, activeBillions: 8, rank: 2);
    private static readonly ModelMetadata Large = CreateModel("large", sizeGb: 14, activeBillions: 4, rank: 3);

    [Fact]
    public async Task Best_IsHighestQualityModelThatFitsInVram()
    {
        var best = await GetBestAsync(CreateProfile(ramGb: 32, Nvidia(freeGb: 10)));

        Assert.Equal("medium", best!.Model.ModelId);
        Assert.Equal(ModelPlacement.Gpu, best.Placement);
        Assert.Equal(InferenceBackends.Cuda, best.Backend);
    }

    [Fact]
    public async Task Best_UsesFreeVram_NotTotalVram()
    {
        var gpu = Nvidia(freeGb: 4) with { DedicatedMemoryBytes = 24 * Gigabyte };

        var best = await GetBestAsync(CreateProfile(ramGb: 8, gpu));

        Assert.Equal("small", best!.Model.ModelId);
    }

    [Fact]
    public async Task UnknownFreeVram_IsEstimatedBelowTotal()
    {
        // 80% of 8 GB minus the reserve is 5.9 GB, which is too small for the medium model.
        var gpu = new GpuInfo { Manufacturer = "AMD", Model = "Radeon", DedicatedMemoryBytes = 8 * Gigabyte };

        var medium = await EvaluateAsync(Medium, CreateProfile(ramGb: 4, gpu));

        Assert.NotEqual(ModelPlacement.Gpu, medium.Placement);
    }

    [Fact]
    public async Task AmdGpu_UsesVulkan()
    {
        var gpu = new GpuInfo { Manufacturer = "AMD", Model = "Radeon", DedicatedMemoryBytes = 16 * Gigabyte };

        var medium = await EvaluateAsync(Medium, CreateProfile(ramGb: 16, gpu));

        Assert.Equal(InferenceBackends.Vulkan, medium.Backend);
        Assert.Equal(ModelPlacement.Gpu, medium.Placement);
    }

    [Fact]
    public async Task GpuWithoutDriver_IsNotUsed()
    {
        var profile = CreateProfile(ramGb: 32, Nvidia(freeGb: 24)) with { AvailableBackends = [InferenceBackends.Cpu] };

        var small = await EvaluateAsync(Small, profile);

        Assert.Equal(ModelPlacement.Cpu, small.Placement);
    }

    [Fact]
    public async Task CpuOnly_RanksFastModelsAboveBetterSlowModels()
    {
        // Eight cores handle four billion active parameters. The medium model has eight billion.
        var result = await GetAllAsync(CreateProfile(ramGb: 32));

        Assert.Equal(["large", "small", "medium"], result.Select(item => item.Model.ModelId));
        Assert.Equal(ModelCompatibility.Limited, result[2].Compatibility);
    }

    [Fact]
    public async Task FewCpuCores_LimitModelThatFitsInRam()
    {
        var profile = CreateProfile(ramGb: 32) with { CpuCoreCount = 2 };

        Assert.Equal(ModelCompatibility.Limited, (await EvaluateAsync(Small, profile)).Compatibility);
    }

    [Fact]
    public async Task ModelLargerThanVram_IsSplitBetweenGpuAndCpu()
    {
        var large = await EvaluateAsync(Large, CreateProfile(ramGb: 12, Nvidia(freeGb: 10)));

        Assert.Equal(ModelPlacement.GpuAndCpu, large.Placement);
        Assert.Equal(ModelCompatibility.Limited, large.Compatibility);
    }

    [Fact]
    public async Task SystemMemoryReserve_IsNotGivenToModel()
    {
        // The small model needs about 2.6 GB. Four gigabytes free minus the reserve leaves two.
        var small = await EvaluateAsync(Small, CreateProfile(ramGb: 4));

        Assert.Equal(ModelCompatibility.Incompatible, small.Compatibility);
        Assert.Contains("Not enough free memory", small.Reason);
    }

    [Fact]
    public async Task Best_IsNull_WhenHardwareIsUnknown()
    {
        Assert.Null(await GetBestAsync(new HardwareProfile()));
    }

    [Fact]
    public void MemoryEstimate_GrowsWithContext()
    {
        var model = Small with { KvCacheBytesPerToken = 1000, FixedKvCacheBytes = 500 };

        Assert.Equal(1_000_000, model.EstimateMemoryBytes(2000) - model.EstimateMemoryBytes(1000));
        Assert.Equal(500, model.EstimateMemoryBytes(0) - Small.EstimateMemoryBytes(0));
    }

    private static ModelMetadata CreateModel(string id, long sizeGb, long activeBillions, int rank) => new()
    {
        ModelId = id,
        DownloadSizeBytes = sizeGb * Gigabyte,
        ActiveParameterCount = activeBillions * 1_000_000_000,
        QualityRank = rank,
        RecommendedContextLength = 8192,
        SupportedBackends = [InferenceBackends.Cuda, InferenceBackends.Vulkan, InferenceBackends.Cpu]
    };

    private static GpuInfo Nvidia(long freeGb) => new()
    {
        Manufacturer = GpuManufacturers.Nvidia,
        Model = "RTX",
        DedicatedMemoryBytes = freeGb * Gigabyte,
        AvailableMemoryBytes = freeGb * Gigabyte
    };

    private static HardwareProfile CreateProfile(long ramGb, params GpuInfo[] gpus) => new()
    {
        CpuCoreCount = 8,
        TotalRamBytes = ramGb * Gigabyte,
        AvailableRamBytes = ramGb * Gigabyte,
        Gpus = gpus,
        AvailableBackends = [InferenceBackends.Cuda, InferenceBackends.Vulkan, InferenceBackends.Cpu]
    };

    private static Task<IReadOnlyList<ModelRecommendation>> GetAllAsync(HardwareProfile profile) =>
        new ModelRecommendationEngine(new Catalog(Small, Medium, Large)).GetRecommendationsAsync(profile);

    private static Task<ModelRecommendation?> GetBestAsync(HardwareProfile profile) =>
        new ModelRecommendationEngine(new Catalog(Small, Medium, Large)).GetBestRecommendationAsync(profile);

    private static async Task<ModelRecommendation> EvaluateAsync(ModelMetadata model, HardwareProfile profile) =>
        Assert.Single(await new ModelRecommendationEngine(new Catalog(model)).GetRecommendationsAsync(profile));

    private sealed class Catalog(params ModelMetadata[] models) : IModelCatalog
    {
        public Task<IReadOnlyList<ModelMetadata>> GetModelsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModelMetadata>>(models);
    }
}
