using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

public sealed record RepeatedMistakeItem(string TopicName, string MistakeName, string CountText);

public sealed record RecentExerciseItem(string Title, string Question, string ResultText, string TimeText);

public sealed record RecommendationItem(
    string TopicId, string TopicName, string ReasonText, ICommand PracticeCommand)
{
    public string ButtonId => $"Recommendation-{TopicId}";

    public string ButtonName => $"Practice {TopicName}";
}

public partial class DashboardViewModel(
    ILearningService learningService,
    ISettingsStore settingsStore,
    RuntimeViewModel runtime,
    ExerciseViewModel exercises,
    PracticeModeState practiceMode,
    INavigationService navigationService,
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

    [ObservableProperty]
    public partial IReadOnlyList<RecentExerciseItem> RecentExercises { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasNoRecentExercises { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<RecommendationItem> Recommendations { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasNoRecommendations { get; private set; }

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
            Show(statistics, profile?.Level ?? new LearningProfile().Level);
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

    private void Show(LearningStatistics statistics, DifficultyLevel level)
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
                GetTopicName(mistake.TopicId),
                EvaluationMessages.GetMistakeKind(mistake.Kind),
                $"{mistake.Count} times"))
            .ToList();
        HasNoRepeatedMistakes = RepeatedMistakes.Count == 0;

        RecentExercises = statistics.RecentAttempts.Select(ToItem).ToList();
        HasNoRecentExercises = RecentExercises.Count == 0;

        Recommendations = statistics.GetLevel(level).Recommendations
            .Select(recommendation => new RecommendationItem(
                recommendation.Topic.Id,
                recommendation.Topic.Name,
                recommendation.Reason switch
                {
                    RecommendationReason.RepeatedMistakes => "You repeat mistakes in this topic",
                    RecommendationReason.LowScore => "Your score in this topic can improve",
                    _ => "You did not practice this topic yet"
                },
                new AsyncRelayCommand(() => PracticeAsync(level, recommendation.Topic.Id))))
            .ToList();
        HasNoRecommendations = Recommendations.Count == 0;
    }

    private async Task PracticeAsync(DifficultyLevel level, string topicId)
    {
        await exercises.SetOptionsAsync(level, topicId);
        practiceMode.Mode = ExerciseMode.Grammar;
        navigationService.NavigateTo(PageKeys.Exercise);
    }

    private static string GetTopicName(string topicId) =>
        GrammarTopic.All.FirstOrDefault(topic => topic.Id == topicId)?.Name ?? "Other topic";

    private static RecentExerciseItem ToItem(ExerciseAttempt attempt) => new(
        $"{GetTopicName(attempt.TopicId)} · {ExerciseDefinition.Get(attempt.ExerciseType).Name}",
        string.Join(' ', attempt.Question.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
        EvaluationMessages.GetVerdict(attempt.Verdict),
        attempt.CompletedAt.ToLocalTime().ToString("g"));
}
