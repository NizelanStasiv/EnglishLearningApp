namespace EnglishLearningApp.Application.Models;

/// <summary>Backend identifiers shared by hardware detection, the model catalog and the runtime.</summary>
public static class InferenceBackends
{
    public const string Cpu = "cpu";
    public const string Cuda = "cuda";
    public const string Vulkan = "vulkan";
}
