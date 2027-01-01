using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace EnglishLearningApp.Infrastructure.Hardware;

internal sealed class CpuProbe : ICpuProbe
{
    private const string ProcessorKey = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0";
    private const int RelationProcessorCore = 0;
    private const int ErrorInsufficientBuffer = 122;
    private const ushort AllProcessorGroups = 0xFFFF;

    public CpuReading Read()
    {
        using var key = Registry.LocalMachine.OpenSubKey(ProcessorKey);
        var name = (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? string.Empty;

        return new CpuReading(name, CountCores(), (int)GetActiveProcessorCount(AllProcessorGroups));
    }

    private static int CountCores()
    {
        uint length = 0;
        if (!GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref length)
            && Marshal.GetLastPInvokeError() != ErrorInsufficientBuffer)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        var buffer = Marshal.AllocHGlobal((int)length);
        try
        {
            if (!GetLogicalProcessorInformationEx(RelationProcessorCore, buffer, ref length))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            // Each variable-size record describes one core: DWORD Relationship, DWORD Size, data.
            var cores = 0;
            for (var offset = 0; offset < (int)length; cores++)
            {
                offset += Marshal.ReadInt32(buffer, offset + sizeof(int));
            }

            return cores;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLogicalProcessorInformationEx(int relationship, IntPtr buffer, ref uint length);

    [DllImport("kernel32.dll")]
    private static extern uint GetActiveProcessorCount(ushort groupNumber);
}
