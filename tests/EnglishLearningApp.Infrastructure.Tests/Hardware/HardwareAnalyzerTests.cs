using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.Hardware;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.Hardware;

public class HardwareAnalyzerTests
{
    private readonly FakeProbes _probes = new();

    [Fact]
    public async Task AnalyzeAsync_MapsEveryReading()
    {
        using var analyzer = CreateAnalyzer();

        var profile = await analyzer.AnalyzeAsync();

        Assert.Equal("Test CPU", profile.CpuName);
        Assert.Equal(8, profile.CpuCoreCount);
        Assert.Equal(16, profile.LogicalProcessorCount);
        Assert.Equal(32, profile.TotalRamBytes);
        Assert.Equal(20, profile.AvailableRamBytes);
        Assert.Equal("Test GPU", Assert.Single(profile.Gpus).Model);
        Assert.Equal("Test OS", profile.OperatingSystem);
        Assert.Equal(@"C:\", profile.StorageDrive);
        Assert.Equal(500, profile.TotalDiskSpaceBytes);
        Assert.Equal(100, profile.AvailableDiskSpaceBytes);
        Assert.Equal([InferenceBackends.Vulkan, InferenceBackends.Cpu], profile.AvailableBackends);
        Assert.Empty(profile.UnavailableComponents);
    }

    [Theory]
    [InlineData(HardwareComponent.Cpu)]
    [InlineData(HardwareComponent.Memory)]
    [InlineData(HardwareComponent.Gpu)]
    [InlineData(HardwareComponent.OperatingSystem)]
    [InlineData(HardwareComponent.Storage)]
    [InlineData(HardwareComponent.Backends)]
    public async Task AnalyzeAsync_WhenOneProbeFails_KeepsTheOthers(HardwareComponent failing)
    {
        _probes.Failing = failing;
        using var analyzer = CreateAnalyzer();

        var profile = await analyzer.AnalyzeAsync();

        Assert.Equal([failing], profile.UnavailableComponents);
        Assert.Equal(failing == HardwareComponent.Cpu ? "" : "Test CPU", profile.CpuName);
        Assert.Equal(failing == HardwareComponent.Memory ? 0 : 32, profile.TotalRamBytes);
        Assert.Equal(failing == HardwareComponent.Gpu ? 0 : 1, profile.Gpus.Count);
        Assert.Equal(failing == HardwareComponent.OperatingSystem ? "" : "Test OS", profile.OperatingSystem);
        Assert.Equal(failing == HardwareComponent.Storage ? 0 : 500, profile.TotalDiskSpaceBytes);
        Assert.Contains(InferenceBackends.Cpu, profile.AvailableBackends);
    }

    [Fact]
    public async Task AnalyzeAsync_SecondCall_ReturnsCachedProfile()
    {
        using var analyzer = CreateAnalyzer();

        var first = await analyzer.AnalyzeAsync();
        var second = await analyzer.AnalyzeAsync();

        Assert.Same(first, second);
        Assert.Equal(1, _probes.CpuReadCount);
    }

    [Fact]
    public async Task AnalyzeAsync_ParallelCalls_ReadHardwareOnce()
    {
        using var analyzer = CreateAnalyzer();

        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => analyzer.AnalyzeAsync()));

        Assert.Equal(1, _probes.CpuReadCount);
    }

    [Fact]
    public async Task RefreshAsync_ReadsAgainAndReplacesCache()
    {
        using var analyzer = CreateAnalyzer();
        var first = await analyzer.AnalyzeAsync();

        var refreshed = await analyzer.RefreshAsync();
        var cached = await analyzer.AnalyzeAsync();

        Assert.NotSame(first, refreshed);
        Assert.Same(refreshed, cached);
        Assert.Equal(2, _probes.CpuReadCount);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenAlreadyCanceled_ThrowsAndReadsNothing()
    {
        using var analyzer = CreateAnalyzer();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => analyzer.AnalyzeAsync(new CancellationToken(canceled: true)));

        Assert.Equal(0, _probes.CpuReadCount);
    }

    [Fact]
    public async Task RefreshAsync_WhenCanceledMidway_KeepsCacheAndStaysUsable()
    {
        using var analyzer = CreateAnalyzer();
        var first = await analyzer.AnalyzeAsync();
        using var cancellation = new CancellationTokenSource();
        _probes.OnCpuRead = cancellation.Cancel;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => analyzer.RefreshAsync(cancellation.Token));

        Assert.Same(first, await analyzer.AnalyzeAsync());
    }

    private HardwareAnalyzer CreateAnalyzer() =>
        new(_probes, _probes, _probes, _probes, _probes, _probes, NullLogger<HardwareAnalyzer>.Instance);

    private sealed class FakeProbes :
        ICpuProbe, IMemoryProbe, IGpuProbe, IOperatingSystemProbe, IStorageProbe, IBackendProbe
    {
        public HardwareComponent? Failing { get; set; }
        public int CpuReadCount { get; private set; }
        public Action? OnCpuRead { get; set; }

        CpuReading ICpuProbe.Read()
        {
            CpuReadCount++;
            OnCpuRead?.Invoke();
            return Return(HardwareComponent.Cpu, new CpuReading("Test CPU", 8, 16));
        }

        MemoryReading IMemoryProbe.Read() => Return(HardwareComponent.Memory, new MemoryReading(32, 20));

        IReadOnlyList<GpuInfo> IGpuProbe.Read() =>
            Return<IReadOnlyList<GpuInfo>>(HardwareComponent.Gpu, [new GpuInfo { Model = "Test GPU" }]);

        string IOperatingSystemProbe.Read() => Return(HardwareComponent.OperatingSystem, "Test OS");

        StorageReading IStorageProbe.Read() =>
            Return(HardwareComponent.Storage, new StorageReading(@"C:\", 500, 100));

        IReadOnlyList<string> IBackendProbe.Read(IReadOnlyList<GpuInfo> gpus) =>
            Return<IReadOnlyList<string>>(
                HardwareComponent.Backends, [InferenceBackends.Vulkan, InferenceBackends.Cpu]);

        private T Return<T>(HardwareComponent component, T value) =>
            component == Failing ? throw new InvalidOperationException("Probe failed.") : value;
    }
}
