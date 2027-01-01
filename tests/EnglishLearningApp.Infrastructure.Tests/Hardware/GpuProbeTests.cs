using EnglishLearningApp.Infrastructure.Hardware;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.Hardware;

public class GpuProbeTests
{
    private static readonly GraphicsAdapter Nvidia = new("RTX", 0x10DE, 0x2782, 12_000, false);
    private static readonly GraphicsAdapter Amd = new("Radeon", 0x1002, 0x164E, 500, false);
    private static readonly GraphicsAdapter Intel = new("Arc", 0x8086, 0x56A0, 8_000, false);
    private static readonly GraphicsAdapter Software = new("Basic Render", 0x1414, 0x8C, 0, true);

    // A virtual display copies the description of the physical GPU.
    private static readonly GraphicsAdapter VirtualDisplay = Nvidia with { IsVirtual = true };

    [Fact]
    public void Read_SeveralGpus_OrdersByMemoryAndSkipsSoftware()
    {
        var gpus = Read([Amd, Software, Nvidia, Intel], () => [new NvidiaMemory(0x2782, 9_000)]);

        Assert.Equal(["NVIDIA", "Intel", "AMD"], gpus.Select(gpu => gpu.Manufacturer));
        Assert.Equal([9_000L, null, null], gpus.Select(gpu => gpu.AvailableMemoryBytes));
    }

    [Fact]
    public void Read_VirtualDisplayOfGpu_ReportsGpuOnce()
    {
        var gpu = Assert.Single(Read([Nvidia, VirtualDisplay], () => [new NvidiaMemory(0x2782, 9_000)]));

        Assert.Equal(9_000, gpu.AvailableMemoryBytes);
    }

    [Fact]
    public void Read_OnlySoftwareAdapter_ReturnsNoGpu()
    {
        Assert.Empty(Read([Software], () => []));
    }

    [Fact]
    public void Read_WithoutNvml_KeepsGpuWithUnknownFreeMemory()
    {
        var gpu = Assert.Single(Read([Nvidia], () => throw new DllNotFoundException()));

        Assert.Equal(12_000, gpu.DedicatedMemoryBytes);
        Assert.Null(gpu.AvailableMemoryBytes);
    }

    [Fact]
    public void Read_IdenticalNvidiaCards_DoesNotGuessFreeMemory()
    {
        var gpus = Read([Nvidia, Nvidia], () => [new NvidiaMemory(0x2782, 1), new NvidiaMemory(0x2782, 2)]);

        Assert.Equal(2, gpus.Count);
        Assert.All(gpus, gpu => Assert.Null(gpu.AvailableMemoryBytes));
    }

    [Fact]
    public void Read_WithoutNvidiaGpu_DoesNotCallNvml()
    {
        var called = false;

        Read([Amd], () => { called = true; return []; });

        Assert.False(called);
    }

    private static IReadOnlyList<EnglishLearningApp.Application.Models.GpuInfo> Read(
        IReadOnlyList<GraphicsAdapter> adapters, Func<IReadOnlyList<NvidiaMemory>> nvidiaMemory) =>
        new GpuProbe(new Adapters(adapters), new NvidiaSource(nvidiaMemory), NullLogger<GpuProbe>.Instance).Read();

    private sealed class Adapters(IReadOnlyList<GraphicsAdapter> adapters) : IGraphicsAdapterSource
    {
        public IReadOnlyList<GraphicsAdapter> GetAdapters() => adapters;
    }

    private sealed class NvidiaSource(Func<IReadOnlyList<NvidiaMemory>> read) : INvidiaMemorySource
    {
        public IReadOnlyList<NvidiaMemory> GetMemory() => read();
    }
}
