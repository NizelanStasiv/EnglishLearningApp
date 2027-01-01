using Microsoft.Win32;

namespace EnglishLearningApp.Infrastructure.Hardware;

internal sealed class OperatingSystemProbe : IOperatingSystemProbe
{
    private const int FirstWindows11Build = 22000;

    public string Read()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
        return Describe(
            key?.GetValue("ProductName") as string,
            key?.GetValue("DisplayVersion") as string,
            Environment.OSVersion.Version.Build);
    }

    internal static string Describe(string? productName, string? displayVersion, int build)
    {
        var name = string.IsNullOrWhiteSpace(productName) ? "Windows" : productName;

        // Windows 11 still stores "Windows 10 ..." in ProductName.
        if (build >= FirstWindows11Build)
        {
            name = name.Replace("Windows 10", "Windows 11", StringComparison.Ordinal);
        }

        return string.IsNullOrWhiteSpace(displayVersion)
            ? $"{name} (build {build})"
            : $"{name} {displayVersion} (build {build})";
    }
}
