namespace EnglishLearningApp.Infrastructure.Hardware;

internal static class GpuVendors
{
    public const string Nvidia = EnglishLearningApp.Application.Models.GpuManufacturers.Nvidia;
    public const uint NvidiaId = 0x10DE;

    public static string GetName(uint vendorId) => vendorId switch
    {
        NvidiaId => Nvidia,
        0x1002 or 0x1022 => "AMD",
        0x8086 => "Intel",
        0x5143 or 0x4D4F4351 => "Qualcomm",
        _ => "Unknown"
    };
}
