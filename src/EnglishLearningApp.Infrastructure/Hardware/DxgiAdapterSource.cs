using System.Runtime.InteropServices;

namespace EnglishLearningApp.Infrastructure.Hardware;

/// <summary>Enumerates graphics adapters of every vendor through DXGI.</summary>
internal sealed class DxgiAdapterSource : IGraphicsAdapterSource
{
    private const int DxgiErrorNotFound = unchecked((int)0x887A0002);
    private const uint SoftwareAdapterFlag = 2;
    private const int AdapterTypeQuery = 15;
    private const uint IndirectDisplayFlag = 1 << 6;

    public IReadOnlyList<GraphicsAdapter> GetAdapters()
    {
        var factoryId = typeof(IDxgiFactory1).GUID;
        Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref factoryId, out var factory));
        try
        {
            var adapters = new List<GraphicsAdapter>();
            for (uint index = 0; ; index++)
            {
                var result = factory.EnumAdapters1(index, out var adapter);
                if (result == DxgiErrorNotFound)
                {
                    return adapters;
                }

                Marshal.ThrowExceptionForHR(result);
                try
                {
                    Marshal.ThrowExceptionForHR(adapter!.GetDesc1(out var description));
                    adapters.Add(new GraphicsAdapter(
                        description.Description.Trim(),
                        description.VendorId,
                        description.DeviceId,
                        (long)description.DedicatedVideoMemory,
                        (description.Flags & SoftwareAdapterFlag) != 0 || IsIndirectDisplay(description)));
                }
                finally
                {
                    Marshal.ReleaseComObject(adapter!);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(factory);
        }
    }

    /// <summary>
    /// Detects virtual displays (emulators, remote desktop tools). DXGI lists them as copies of the
    /// physical GPU, so only the kernel adapter type tells them apart.
    /// </summary>
    private static bool IsIndirectDisplay(in AdapterDescription description)
    {
        var adapter = new OpenAdapterRequest
        {
            LuidLow = description.AdapterLuidLow,
            LuidHigh = description.AdapterLuidHigh
        };
        if (D3DKMTOpenAdapterFromLuid(ref adapter) != 0)
        {
            return false;
        }

        var data = Marshal.AllocHGlobal(sizeof(uint));
        try
        {
            var query = new AdapterInfoQuery
            {
                Handle = adapter.Handle,
                Type = AdapterTypeQuery,
                Data = data,
                DataSize = sizeof(uint)
            };
            return D3DKMTQueryAdapterInfo(ref query) == 0
                && ((uint)Marshal.ReadInt32(data) & IndirectDisplayFlag) != 0;
        }
        finally
        {
            Marshal.FreeHGlobal(data);
            _ = D3DKMTCloseAdapter(ref adapter.Handle);
        }
    }

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapterRequest request);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTQueryAdapterInfo(ref AdapterInfoQuery query);

    [DllImport("gdi32.dll")]
    private static extern int D3DKMTCloseAdapter(ref uint handle);

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenAdapterRequest
    {
        public uint LuidLow;
        public int LuidHigh;
        public uint Handle;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AdapterInfoQuery
    {
        public uint Handle;
        public int Type;
        public IntPtr Data;
        public uint DataSize;
    }

    [DllImport("dxgi.dll")]
    private static extern int CreateDXGIFactory1(ref Guid interfaceId, out IDxgiFactory1 factory);

    // The Reserved methods keep the vtable order of the native interfaces. Do not call or reorder them.

    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDxgiFactory1
    {
        void ReservedSetPrivateData();
        void ReservedSetPrivateDataInterface();
        void ReservedGetPrivateData();
        void ReservedGetParent();
        void ReservedEnumAdapters();
        void ReservedMakeWindowAssociation();
        void ReservedGetWindowAssociation();
        void ReservedCreateSwapChain();
        void ReservedCreateSoftwareAdapter();

        [PreserveSig]
        int EnumAdapters1(uint index, out IDxgiAdapter1? adapter);
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDxgiAdapter1
    {
        void ReservedSetPrivateData();
        void ReservedSetPrivateDataInterface();
        void ReservedGetPrivateData();
        void ReservedGetParent();
        void ReservedEnumOutputs();
        void ReservedGetDesc();
        void ReservedCheckInterfaceSupport();

        [PreserveSig]
        int GetDesc1(out AdapterDescription description);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct AdapterDescription
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Description;
        public uint VendorId;
        public uint DeviceId;
        public uint SubSystemId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public uint AdapterLuidLow;
        public int AdapterLuidHigh;
        public uint Flags;
    }
}
