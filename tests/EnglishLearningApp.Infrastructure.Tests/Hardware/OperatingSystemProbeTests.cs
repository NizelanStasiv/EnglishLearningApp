using EnglishLearningApp.Infrastructure.Hardware;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.Hardware;

public class OperatingSystemProbeTests
{
    [Theory]
    [InlineData("Windows 10 Home", "24H2", 26100, "Windows 11 Home 24H2 (build 26100)")]
    [InlineData("Windows 10 Pro", "22H2", 19045, "Windows 10 Pro 22H2 (build 19045)")]
    [InlineData("Windows Server 2025 Standard", "24H2", 26100, "Windows Server 2025 Standard 24H2 (build 26100)")]
    [InlineData(null, null, 17763, "Windows (build 17763)")]
    public void Describe_ReturnsReadableName(string? product, string? version, int build, string expected)
    {
        Assert.Equal(expected, OperatingSystemProbe.Describe(product, version, build));
    }
}
