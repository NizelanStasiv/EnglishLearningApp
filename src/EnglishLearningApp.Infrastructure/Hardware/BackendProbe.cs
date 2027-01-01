using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.Hardware;

/// <summary>
/// Reports backends whose driver library is installed and whose GPU is present.
/// It does not prove that a particular model will run on the backend.
/// </summary>
internal sealed class BackendProbe(Func<string, bool> isSystemLibraryInstalled) : IBackendProbe
{
    public BackendProbe()
        : this(name => File.Exists(Path.Combine(Environment.SystemDirectory, name)))
    {
    }

    public IReadOnlyList<string> Read(IReadOnlyList<GpuInfo> gpus)
    {
        var backends = new List<string>();

        if (gpus.Any(gpu => gpu.Manufacturer == GpuVendors.Nvidia) && isSystemLibraryInstalled("nvcuda.dll"))
        {
            backends.Add(InferenceBackends.Cuda);
        }

        if (gpus.Count > 0 && isSystemLibraryInstalled("vulkan-1.dll"))
        {
            backends.Add(InferenceBackends.Vulkan);
        }

        backends.Add(InferenceBackends.Cpu);
        return backends;
    }
}
