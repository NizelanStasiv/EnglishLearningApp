using System.Runtime.InteropServices;

namespace EnglishLearningApp.Infrastructure.Hardware;

/// <summary>
/// Reads free NVIDIA memory through NVML, which the NVIDIA driver installs.
/// Throws when the library or a required function is missing.
/// </summary>
internal sealed class NvmlMemorySource : INvidiaMemorySource
{
    private const string Library = "nvml.dll";

    public IReadOnlyList<NvidiaMemory> GetMemory()
    {
        ThrowOnError(nvmlInit_v2());
        try
        {
            ThrowOnError(nvmlDeviceGetCount_v2(out var count));
            var result = new List<NvidiaMemory>();
            for (uint index = 0; index < count; index++)
            {
                ThrowOnError(nvmlDeviceGetHandleByIndex_v2(index, out var device));
                ThrowOnError(nvmlDeviceGetPciInfo_v3(device, out var pci));
                ThrowOnError(nvmlDeviceGetMemoryInfo(device, out var memory));

                // NVML packs the device ID into the high word and the vendor ID into the low word.
                result.Add(new NvidiaMemory(pci.PciDeviceId >> 16, (long)memory.Free));
            }

            return result;
        }
        finally
        {
            _ = nvmlShutdown();
        }
    }

    private static void ThrowOnError(int result)
    {
        if (result != 0)
        {
            throw new InvalidOperationException($"NVML returned error code {result}.");
        }
    }

    [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlInit_v2();

    [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlShutdown();

    [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetCount_v2(out uint count);

    [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);

    [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetPciInfo_v3(IntPtr device, out PciInfo pci);

    [DllImport(Library), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int nvmlDeviceGetMemoryInfo(IntPtr device, out MemoryInfo memory);

    [StructLayout(LayoutKind.Sequential)]
    private struct PciInfo
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] BusIdLegacy;
        public uint Domain;
        public uint Bus;
        public uint Device;
        public uint PciDeviceId;
        public uint PciSubSystemId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] BusId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryInfo
    {
        public ulong Total;
        public ulong Free;
        public ulong Used;
    }
}
