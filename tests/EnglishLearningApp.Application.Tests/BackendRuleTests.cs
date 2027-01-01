using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class BackendRuleTests
{
    private static readonly string[] All = [InferenceBackends.Cuda, InferenceBackends.Vulkan, InferenceBackends.Cpu];

    [Fact]
    public void Apply_ModeOff_KeepsAllBackends() => Assert.Equal(All, BackendRule.Apply(All, useCpuOnly: false));

    [Fact]
    public void Apply_ModeOn_KeepsOnlyCpu() =>
        Assert.Equal([InferenceBackends.Cpu], BackendRule.Apply(All, useCpuOnly: true));

    [Fact]
    public void Apply_ModeOnWithoutCpuBackend_ReturnsNothing() =>
        Assert.Empty(BackendRule.Apply([InferenceBackends.Cuda, InferenceBackends.Vulkan], useCpuOnly: true));

    [Fact]
    public void Apply_Profile_ChangesOnlyBackendsOfTheCopy()
    {
        var profile = new HardwareProfile { CpuCoreCount = 8, AvailableBackends = All };

        var result = BackendRule.Apply(profile, useCpuOnly: true);

        Assert.Equal([InferenceBackends.Cpu], result.AvailableBackends);
        Assert.Equal(8, result.CpuCoreCount);
        Assert.Equal(All, profile.AvailableBackends);
    }
}
