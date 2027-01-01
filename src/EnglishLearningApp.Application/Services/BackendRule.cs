using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Services;

/// <summary>
/// Which backends the settings allow. The start of a model and the compatibility that the pages show use it,
/// so they agree.
/// </summary>
public static class BackendRule
{
    public static IReadOnlyList<string> Apply(IEnumerable<string> backends, bool useCpuOnly) =>
        backends.Where(backend => !useCpuOnly || backend == InferenceBackends.Cpu).ToList();

    public static HardwareProfile Apply(HardwareProfile profile, bool useCpuOnly) =>
        profile with { AvailableBackends = Apply(profile.AvailableBackends, useCpuOnly) };
}
