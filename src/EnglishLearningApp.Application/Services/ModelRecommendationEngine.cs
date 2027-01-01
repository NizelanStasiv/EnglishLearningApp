using System.Globalization;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Services;

/// <summary>
/// Orders catalog models for the detected hardware. Models that fit completely in GPU memory come first,
/// then models that the CPU can run at a usable speed, then models that are expected to be slow.
/// </summary>
public sealed class ModelRecommendationEngine(IModelCatalog catalog) : IModelRecommendationEngine
{
    private const long Gigabyte = 1024L * 1024 * 1024;

    // Memory left for the operating system and other applications.
    private const long ReservedRamBytes = 2 * Gigabyte;
    private const long ReservedVramBytes = Gigabyte / 2;

    // Share of dedicated memory assumed free when the vendor does not report it.
    private const double AssumedFreeVramShare = 0.8;

    // A smaller GPU share gives little speedup, so the model counts as CPU-only.
    private const double MinimumGpuShare = 0.25;

    // Rough limit for usable CPU speed: half a billion active parameters for each core.
    private const long ActiveParametersPerCore = 500_000_000;

    public async Task<IReadOnlyList<ModelRecommendation>> GetRecommendationsAsync(
        HardwareProfile profile, CancellationToken cancellationToken = default)
    {
        var models = await catalog.GetModelsAsync(cancellationToken).ConfigureAwait(false);

        return models
            .Select(model => Evaluate(model, profile))
            .OrderByDescending(recommendation => recommendation.Compatibility)
            .ThenByDescending(recommendation => recommendation.Placement == ModelPlacement.Gpu)
            .ThenByDescending(recommendation => recommendation.Model.QualityRank)
            .ToList();
    }

    public async Task<ModelRecommendation?> GetBestRecommendationAsync(
        HardwareProfile profile, CancellationToken cancellationToken = default)
    {
        var recommendations = await GetRecommendationsAsync(profile, cancellationToken).ConfigureAwait(false);
        return recommendations.FirstOrDefault(recommendation => recommendation.IsCompatible);
    }

    private static ModelRecommendation Evaluate(ModelMetadata model, HardwareProfile profile)
    {
        var required = model.EstimateMemoryBytes(model.RecommendedContextLength);
        var usableRam = Math.Max(0, profile.AvailableRamBytes - ReservedRamBytes);
        var gpu = FindBestGpu(model, profile);

        ModelRecommendation Result(
            ModelCompatibility compatibility, ModelPlacement placement, string backend, string reason) => new()
        {
            Model = model,
            Compatibility = compatibility,
            Placement = placement,
            Backend = backend,
            EstimatedMemoryUsageBytes = required,
            Reason = reason
        };

        if (gpu is not null && required <= gpu.UsableBytes)
        {
            return Result(ModelCompatibility.Compatible, ModelPlacement.Gpu, gpu.Backend,
                $"Fits completely in the memory of {gpu.Name}: needs {Format(required)}, {Format(gpu.UsableBytes)} usable.");
        }

        var cpuCanRun = model.SupportedBackends.Contains(InferenceBackends.Cpu) && required <= usableRam;
        var cpuIsFastEnough = model.ActiveParameterCount <= profile.CpuCoreCount * ActiveParametersPerCore;
        if (cpuCanRun && cpuIsFastEnough)
        {
            return Result(ModelCompatibility.Compatible, ModelPlacement.Cpu, InferenceBackends.Cpu,
                $"Runs on the processor: needs {Format(required)}, {Format(usableRam)} of RAM usable.");
        }

        if (gpu is not null
            && gpu.UsableBytes >= required * MinimumGpuShare
            && required <= gpu.UsableBytes + usableRam)
        {
            return Result(ModelCompatibility.Limited, ModelPlacement.GpuAndCpu, gpu.Backend,
                $"Too large for {gpu.Name} alone. Part of the model runs on the processor, so answers are slower.");
        }

        if (cpuCanRun)
        {
            return Result(ModelCompatibility.Limited, ModelPlacement.Cpu, InferenceBackends.Cpu,
                "Fits in RAM, but the processor is expected to run it slowly.");
        }

        return Result(ModelCompatibility.Incompatible, ModelPlacement.None, InferenceBackends.Cpu,
            $"Not enough free memory: needs {Format(required)}, {Format(usableRam)} of RAM"
            + (gpu is null ? " usable." : $" and {Format(gpu.UsableBytes)} of GPU memory usable."));
    }

    private static UsableGpu? FindBestGpu(ModelMetadata model, HardwareProfile profile) =>
        profile.Gpus
            .Select(gpu => (Gpu: gpu, Backend: SelectBackend(gpu, model, profile)))
            .Where(candidate => candidate.Backend is not null)
            .Select(candidate => new UsableGpu(
                candidate.Gpu.Model, candidate.Backend!, GetUsableVram(candidate.Gpu)))
            .MaxBy(gpu => gpu.UsableBytes);

    private static string? SelectBackend(GpuInfo gpu, ModelMetadata model, HardwareProfile profile)
    {
        bool IsUsable(string backend) =>
            profile.AvailableBackends.Contains(backend) && model.SupportedBackends.Contains(backend);

        if (gpu.Manufacturer == GpuManufacturers.Nvidia && IsUsable(InferenceBackends.Cuda))
        {
            return InferenceBackends.Cuda;
        }

        return IsUsable(InferenceBackends.Vulkan) ? InferenceBackends.Vulkan : null;
    }

    private static long GetUsableVram(GpuInfo gpu)
    {
        var free = gpu.AvailableMemoryBytes ?? (long)(gpu.DedicatedMemoryBytes * AssumedFreeVramShare);
        return Math.Max(0, free - ReservedVramBytes);
    }

    private static string Format(long bytes) =>
        string.Create(CultureInfo.CurrentCulture, $"{(double)bytes / Gigabyte:F1} GB");

    private sealed record UsableGpu(string Name, string Backend, long UsableBytes);
}
