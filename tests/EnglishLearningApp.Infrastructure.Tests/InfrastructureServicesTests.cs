using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests;

public class InfrastructureServicesTests
{
    /// <summary>Runs the real probes. The assertions hold on any Windows computer, with or without a GPU.</summary>
    [Fact]
    public async Task RegisteredAnalyzer_ReadsThisComputer()
    {
        var services = new ServiceCollection();
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddInfrastructureServices();
        await using var provider = services.BuildServiceProvider();

        var profile = await provider.GetRequiredService<IHardwareAnalyzer>().AnalyzeAsync();

        Assert.InRange(profile.CpuCoreCount, 1, profile.LogicalProcessorCount);
        Assert.InRange(profile.AvailableRamBytes, 1, profile.TotalRamBytes);
        Assert.InRange(profile.AvailableDiskSpaceBytes, 0, profile.TotalDiskSpaceBytes);
        Assert.StartsWith("Windows", profile.OperatingSystem);
        Assert.Contains(InferenceBackends.Cpu, profile.AvailableBackends);
    }
}
