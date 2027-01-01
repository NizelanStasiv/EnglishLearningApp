using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.Hardware;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.Hardware;

public class BackendProbeTests
{
    [Theory]
    [InlineData("NVIDIA", true, "cuda,vulkan,cpu")]
    [InlineData("NVIDIA", false, "cpu")]
    [InlineData("AMD", true, "vulkan,cpu")]
    [InlineData("Intel", true, "vulkan,cpu")]
    [InlineData(null, true, "cpu")]
    public void Read_ReportsOnlyUsableBackends(string? manufacturer, bool librariesInstalled, string expected)
    {
        IReadOnlyList<GpuInfo> gpus = manufacturer is null ? [] : [new GpuInfo { Manufacturer = manufacturer }];

        var backends = new BackendProbe(_ => librariesInstalled).Read(gpus);

        Assert.Equal(expected, string.Join(",", backends));
    }
}
