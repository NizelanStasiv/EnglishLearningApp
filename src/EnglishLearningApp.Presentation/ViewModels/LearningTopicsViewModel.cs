using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

public sealed record PracticeRequest(string TopicId, ExerciseType Type);

public partial class LearningTopicsViewModel(
    ILearningService learningService,
    ISettingsStore settingsStore,
    ExerciseViewModel exercises,
    PracticeModeState practiceMode,
    INavigationService navigationService,
    ILogger<LearningTopicsViewModel> logger) : ObservableObject
{
    private LearningStatistics? _statistics;

    public IReadOnlyList<DifficultyLevel> Levels { get; } = Enum.GetValues<DifficultyLevel>();

    public IReadOnlyList<ExerciseDefinition> Types { get; } = ExerciseDefinition.TopicBased;

    public IReadOnlyList<TopicItemViewModel> Topics { get; } =
        GrammarTopic.All.Select(topic => new TopicItemViewModel(topic)).ToList();

    /// <summary>Changes only what this page shows.</summary>
    [ObservableProperty]
    public partial int LevelIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    private DifficultyLevel Level => LevelIndex >= 0 ? Levels[LevelIndex] : new LearningProfile().Level;

    partial void OnLevelIndexChanged(int value) => ShowProgress();

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        Message = string.Empty;
        var level = new LearningProfile().Level;
        try
        {
            level = (await settingsStore.GetLearningProfileAsync(CancellationToken.None))?.Level ?? level;
            _statistics = await learningService.GetStatisticsAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            // The topics stay usable without the progress.
            logger.LogError(exception, "The topic progress could not be loaded");
            Message = StorageMessages.StatisticsNotLoaded;
        }
        finally
        {
            IsLoading = false;
        }

        // A level that the user selected during the load stays.
        if (LevelIndex < 0)
        {
            LevelIndex = Levels.ToList().IndexOf(level);
        }

        ShowProgress();
    }

    [RelayCommand]
    private async Task PracticeAsync(PracticeRequest request)
    {
        await exercises.SetOptionsAsync(Level, request.TopicId, request.Type);
        practiceMode.Mode = ExerciseMode.Grammar;
        navigationService.NavigateTo(PageKeys.Exercise);
    }

    private void ShowProgress()
    {
        if (_statistics is null)
        {
            return;
        }

        var progress = _statistics.GetLevel(Level).Topics.ToDictionary(topic => topic.TopicId);
        foreach (var topic in Topics)
        {
            topic.Show(progress[topic.TopicId]);
        }
    }
}
