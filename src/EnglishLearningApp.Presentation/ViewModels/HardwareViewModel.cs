using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class HardwareViewModel : ObservableObject
{
    private const string Unknown = "Unknown";
    private const double BytesPerGigabyte = 1024d * 1024 * 1024;

    private readonly IHardwareAnalyzer _hardwareAnalyzer;
    private readonly ILogger<HardwareViewModel> _logger;

    public HardwareViewModel(IHardwareAnalyzer hardwareAnalyzer, ILogger<HardwareViewModel> logger)
    {
        _hardwareAnalyzer = hardwareAnalyzer;
        _logger = logger;
    }

    [ObservableProperty]
    public partial string Title { get; set; } = "Hardware";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool HasProfile { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    [ObservableProperty]
    public partial string CpuName { get; set; } = Unknown;

    [ObservableProperty]
    public partial string CpuDetails { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string MemoryTotal { get; set; } = Unknown;

    [ObservableProperty]
    public partial string MemoryDetails { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<GpuItem> Gpus { get; set; } = [];

    /// <summary>Text shown in place of the GPU list when the list is empty.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasGpuSummary))]
    public partial string GpuSummary { get; set; } = string.Empty;

    public bool HasGpuSummary => GpuSummary.Length > 0;

    [ObservableProperty]
    public partial string OperatingSystem { get; set; } = Unknown;

    [ObservableProperty]
    public partial string StorageAvailable { get; set; } = Unknown;

    [ObservableProperty]
    public partial string StorageDetails { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Backends { get; set; } = Unknown;

    [RelayCommand]
    private Task LoadAsync(CancellationToken cancellationToken) =>
        ShowProfileAsync(_hardwareAnalyzer.AnalyzeAsync, cancellationToken);

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private Task RefreshAsync(CancellationToken cancellationToken) =>
        ShowProfileAsync(_hardwareAnalyzer.RefreshAsync, cancellationToken);

    private bool CanRefresh() => !IsLoading;

    /// <summary>Stops hardware detection when the page closes.</summary>
    public void CancelPendingWork()
    {
        LoadCommand.Cancel();
        RefreshCommand.Cancel();
    }

    private async Task ShowProfileAsync(
        Func<CancellationToken, Task<HardwareProfile>> getProfile, CancellationToken cancellationToken)
    {
        IsLoading = true;
        Message = string.Empty;
        try
        {
            Show(await getProfile(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The user left the page.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Hardware detection failed");
            Message = "Hardware detection failed. Select Refresh to try again.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Show(HardwareProfile profile)
    {
        bool IsAvailable(HardwareComponent component) => !profile.UnavailableComponents.Contains(component);

        var hasCpu = IsAvailable(HardwareComponent.Cpu);
        CpuName = hasCpu && profile.CpuName.Length > 0 ? profile.CpuName : Unknown;
        CpuDetails = hasCpu
            ? $"{profile.CpuCoreCount} cores, {profile.LogicalProcessorCount} logical processors"
            : string.Empty;

        var hasMemory = IsAvailable(HardwareComponent.Memory);
        MemoryTotal = hasMemory ? FormatSize(profile.TotalRamBytes) : Unknown;
        MemoryDetails = hasMemory ? $"{FormatSize(profile.AvailableRamBytes)} available" : string.Empty;

        Gpus = profile.Gpus.Select(ToItem).ToList();
        GpuSummary = !IsAvailable(HardwareComponent.Gpu) ? Unknown
            : Gpus.Count == 0 ? "No GPU detected"
            : string.Empty;

        OperatingSystem = IsAvailable(HardwareComponent.OperatingSystem) ? profile.OperatingSystem : Unknown;

        var hasStorage = IsAvailable(HardwareComponent.Storage);
        StorageAvailable = hasStorage ? $"{FormatSize(profile.AvailableDiskSpaceBytes)} available" : Unknown;
        StorageDetails = hasStorage
            ? $"{FormatSize(profile.TotalDiskSpaceBytes)} total on {profile.StorageDrive}"
            : string.Empty;

        Backends = string.Join(", ", profile.AvailableBackends.Select(GetBackendName));

        if (profile.UnavailableComponents.Count > 0)
        {
            Message = "Some hardware information is unavailable. Select Refresh to try again.";
        }

        HasProfile = true;
    }

    private static GpuItem ToItem(GpuInfo gpu) => new(
        gpu.Model.Length > 0 ? gpu.Model : Unknown,
        gpu.Manufacturer,
        $"{FormatSize(gpu.DedicatedMemoryBytes)} dedicated memory",
        gpu.AvailableMemoryBytes is { } available
            ? $"{FormatSize(available)} available"
            : "Available memory: unknown");

    private static string GetBackendName(string backend) => backend switch
    {
        InferenceBackends.Cuda => "CUDA",
        InferenceBackends.Vulkan => "Vulkan",
        InferenceBackends.Cpu => "CPU",
        _ => backend
    };

    private static string FormatSize(long bytes) =>
        string.Create(CultureInfo.CurrentCulture, $"{bytes / BytesPerGigabyte:F1} GB");
}

public sealed record GpuItem(string Model, string Manufacturer, string DedicatedMemory, string AvailableMemory);
