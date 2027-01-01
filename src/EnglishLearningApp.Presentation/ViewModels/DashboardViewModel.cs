using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

public sealed record RepeatedMistakeItem(string TopicName, string MistakeName, string CountText);

public partial class DashboardViewModel(
    ILearningService learningService,
    ISettingsStore settingsStore,
    RuntimeViewModel runtime,
    ILogger<DashboardViewModel> logger) : ObservableObject
{
    private const string UnknownValue = "—";

    [ObservableProperty]
    public partial string WelcomeMessage { get; set; } = "Welcome to English Learning App";

    [ObservableProperty]
    public partial string CurrentLevel { get; private set; } = UnknownValue;

    [ObservableProperty]
    public partial string TodayText { get; private set; } = UnknownValue;

    [ObservableProperty]
    public partial string TodayCorrectText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string TotalText { get; private set; } = UnknownValue;

    [ObservableProperty]
    public partial IReadOnlyList<RepeatedMistakeItem> RepeatedMistakes { get; private set; } = [];

    /// <summary>True only after a successful load, so a failed load does not look like an empty history.</summary>
    [ObservableProperty]
    public partial bool HasNoRepeatedMistakes { get; private set; }

    public RuntimeViewModel Runtime { get; } = runtime;

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        Message = string.Empty;
        try
        {
            var profile = await settingsStore.GetLearningProfileAsync(CancellationToken.None);
            var statistics = await learningService.GetStatisticsAsync(CancellationToken.None);
            CurrentLevel = profile?.Level.ToString() ?? "Not set";
            Show(statistics);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The dashboard could not be loaded");
            Message = StorageMessages.StatisticsNotLoaded;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void Show(LearningStatistics statistics)
    {
        var today = statistics.Today;
        TodayText = today.Completed == 1 ? "1 exercise" : $"{today.Completed} exercises";
        TodayCorrectText = $"{today.Correct} correct";

        var total = statistics.Total;
        var percent = Math.Round(total.CorrectShare * 100, MidpointRounding.AwayFromZero);
        TotalText = total.Completed == 0
            ? "No answers yet"
            : $"{total.Correct} of {total.Completed} correct ({percent}%)";

        RepeatedMistakes = statistics.RepeatedMistakes
            .Select(mistake => new RepeatedMistakeItem(
                GrammarTopic.All.FirstOrDefault(topic => topic.Id == mistake.TopicId)?.Name ?? "Other topic",
                EvaluationMessages.GetMistakeKind(mistake.Kind),
                $"{mistake.Count} times"))
            .ToList();
        HasNoRepeatedMistakes = RepeatedMistakes.Count == 0;
    }
}
