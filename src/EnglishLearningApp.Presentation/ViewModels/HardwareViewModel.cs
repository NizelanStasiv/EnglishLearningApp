using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

public partial class HardwareViewModel : ObservableObject
{
    private const string Unknown = "Unknown";

    private readonly IHardwareAnalyzer _hardwareAnalyzer;
    private readonly IModelRecommendationEngine _recommendationEngine;
    private readonly INavigationService _navigationService;
    private readonly ISettingsStore _settingsStore;
    private readonly ILogger<HardwareViewModel> _logger;

    public HardwareViewModel(
        IHardwareAnalyzer hardwareAnalyzer,
        IModelRecommendationEngine recommendationEngine,
        INavigationService navigationService,
        ISettingsStore settingsStore,
        ILogger<HardwareViewModel> logger)
    {
        _hardwareAnalyzer = hardwareAnalyzer;
        _recommendationEngine = recommendationEngine;
        _navigationService = navigationService;
        _settingsStore = settingsStore;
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

    [ObservableProperty]
    public partial string Compatibility { get; set; } = Unknown;

    [ObservableProperty]
    public partial string CompatibilityDetails { get; set; } = string.Empty;

    [RelayCommand]
    private void OpenModels() => _navigationService.NavigateTo(PageKeys.AIModels);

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
            var profile = await getProfile(cancellationToken);
            Show(profile);
            await ShowCompatibilityAsync(profile, cancellationToken);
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
        MemoryTotal = hasMemory ? ByteSizeFormatter.Format(profile.TotalRamBytes) : Unknown;
        MemoryDetails = hasMemory ? $"{ByteSizeFormatter.Format(profile.AvailableRamBytes)} available" : string.Empty;

        Gpus = profile.Gpus.Select(ToItem).ToList();
        GpuSummary = !IsAvailable(HardwareComponent.Gpu) ? Unknown
            : Gpus.Count == 0 ? "No GPU detected"
            : string.Empty;

        OperatingSystem = IsAvailable(HardwareComponent.OperatingSystem) ? profile.OperatingSystem : Unknown;

        var hasStorage = IsAvailable(HardwareComponent.Storage);
        StorageAvailable = hasStorage ? $"{ByteSizeFormatter.Format(profile.AvailableDiskSpaceBytes)} available" : Unknown;
        StorageDetails = hasStorage
            ? $"{ByteSizeFormatter.Format(profile.TotalDiskSpaceBytes)} total on {profile.StorageDrive}"
            : string.Empty;

        Backends = string.Join(", ", profile.AvailableBackends.Select(RuntimeMessages.GetBackendName));

        if (profile.UnavailableComponents.Count > 0)
        {
            Message = "Some hardware information is unavailable. Select Refresh to try again.";
        }

        HasProfile = true;
    }

    // A failure here does not mean that the detection failed, so it has its own message.
    private async Task ShowCompatibilityAsync(HardwareProfile profile, CancellationToken cancellationToken)
    {
        try
        {
            var useCpuOnly = await _settingsStore.ReadUseCpuOnlyAsync(_logger, cancellationToken);
            var allowed = BackendRule.Apply(profile, useCpuOnly);
            var recommendations = await _recommendationEngine.GetRecommendationsAsync(allowed, cancellationToken);
            var best = await _recommendationEngine.GetBestRecommendationAsync(allowed, cancellationToken);
            var count = recommendations.Count(recommendation => recommendation.IsCompatible);
            Compatibility = $"{count} of {recommendations.Count} AI models can run on this computer";
            var details = best is null
                ? "No model fits in the free memory. Close other applications, then select Refresh."
                : $"Recommended: {best.Model.DisplayName}";
            CompatibilityDetails = useCpuOnly ? $"{details}\nProcessor-only mode is on." : details;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "The model compatibility could not be checked");
            Compatibility = Unknown;
            CompatibilityDetails = "The model compatibility could not be checked. Select Refresh to try again.";
        }
    }

    private static GpuItem ToItem(GpuInfo gpu) => new(
        gpu.Model.Length > 0 ? gpu.Model : Unknown,
        gpu.Manufacturer,
        $"{ByteSizeFormatter.Format(gpu.DedicatedMemoryBytes)} dedicated memory",
        gpu.AvailableMemoryBytes is { } available
            ? $"{ByteSizeFormatter.Format(available)} available"
            : "Available memory: unknown");

}

public sealed record GpuItem(string Model, string Manufacturer, string DedicatedMemory, string AvailableMemory);
