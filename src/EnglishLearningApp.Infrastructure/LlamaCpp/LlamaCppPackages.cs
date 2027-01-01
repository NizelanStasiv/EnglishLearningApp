using System.Runtime.InteropServices;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.LlamaCpp;

internal sealed record LlamaCppArchive(string FileName, long SizeBytes, string Sha256);

internal sealed record LlamaCppPackage(
    string Id,
    string DisplayName,
    string Description,
    string License,
    Architecture Architecture,
    IReadOnlyList<string> Backends,
    IReadOnlyList<LlamaCppArchive> Archives);

/// <summary>
/// Pinned builds from the official llama.cpp releases. To update, change the version
/// and copy the size and SHA-256 of each archive from the release page.
/// </summary>
internal static class LlamaCppPackages
{
    public const string Version = "b13880";
    public const string SourceUrl = "https://github.com/ggml-org/llama.cpp/releases/tag/" + Version;
    private const string DownloadUrl = "https://github.com/ggml-org/llama.cpp/releases/download/" + Version + "/";

    public static IReadOnlyList<LlamaCppPackage> All { get; } =
    [
        new("vulkan-x64", "llama.cpp Vulkan", "For NVIDIA, AMD and Intel GPUs. Also runs on the processor.", "MIT",
            Architecture.X64, [InferenceBackends.Vulkan, InferenceBackends.Cpu],
            [new($"llama-{Version}-bin-win-vulkan-x64.zip", 31_274_323,
                "7cdfd16bd222b31295d97ef27154d55a0604b097fa6231e773dd00152900b95a")]),

        new("cuda-x64", "llama.cpp CUDA", "For recent NVIDIA GPUs with a current driver.",
            "MIT, with NVIDIA CUDA libraries (NVIDIA EULA)",
            Architecture.X64, [InferenceBackends.Cuda, InferenceBackends.Cpu],
            [new($"llama-{Version}-bin-win-cuda-13.5-x64.zip", 231_365_631,
                "321d23e11ac644eafd57675c3231d8e9f42090294a9b9e3e90b0084c00bd594a"),
             new("cudart-llama-bin-win-cuda-13.5-x64.zip", 426_314_199,
                "c2bf4cc202bfbaaa7a0b75f5082457c3811326947bb216059b72839d844e9cba")]),

        new("cpu-x64", "llama.cpp CPU", "Runs only on the processor.", "MIT",
            Architecture.X64, [InferenceBackends.Cpu],
            [new($"llama-{Version}-bin-win-cpu-x64.zip", 27_845_554,
                "7e68d505477f6389defca1a1108e3e2c513cdbce4ac6589070062e284c3c24f0")]),

        new("vulkan-arm64", "llama.cpp Vulkan", "For GPUs with a Vulkan driver. Also runs on the processor.", "MIT",
            Architecture.Arm64, [InferenceBackends.Vulkan, InferenceBackends.Cpu],
            [new($"llama-{Version}-bin-win-vulkan-arm64.zip", 20_461_321,
                "76f66a7f3344cebddf4a52498e865512d0db6a8a36180d27b6513f76ae0858bc")]),

        new("cpu-arm64", "llama.cpp CPU", "Runs only on the processor.", "MIT",
            Architecture.Arm64, [InferenceBackends.Cpu],
            [new($"llama-{Version}-bin-win-cpu-arm64.zip", 15_671_791,
                "f19bcb167527a9aa6634d8ef6822fa8ec88264999a5d51ae3a404da8f80d8da5")])
    ];

    public static string GetUrl(LlamaCppArchive archive) => DownloadUrl + archive.FileName;
}
