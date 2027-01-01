using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>Each change is saved at once. The choices are positions in the lists of the page.</summary>
public partial class SettingsViewModel(
    ISettingsStore settingsStore,
    IModelManager modelManager,
    ILearningHistory history,
    ILearningDataExporter exporter,
    ExerciseViewModel exercises,
    MemorizeViewModel memorization,
    RuntimeViewModel runtime,
    SerialTaskQueue saveQueue,
    IThemeService themeService,
    IDialogService dialogService,
    INavigationService navigationService,
    TimeProvider timeProvider,
    ILogger<SettingsViewModel> logger) : ObservableObject
{
    private UserSettings _settings = new();
    private LearningProfile _profile = new();
    private IReadOnlyList<LocalModel> _models = [];
    private bool _isShowing;
    private int _changeCount;

    public IReadOnlyList<DifficultyLevel> Levels => exercises.Levels;
    public IReadOnlyList<string> TopicNames { get; } = GrammarTopic.All.Select(topic => topic.Name).ToList();
    public IReadOnlyList<string> TypeNames { get; } = ExerciseDefinition.TopicBased.Select(type => type.Name).ToList();
    public IReadOnlyList<int> Counts => exercises.Counts;

    [ObservableProperty]
    public partial int ThemeIndex { get; set; } = -1;

    [ObservableProperty]
    public partial int LanguageIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool UseCpuOnly { get; set; }

    [ObservableProperty]
    public partial bool StartModelOnLaunch { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> ModelNames { get; private set; } = [];

    [ObservableProperty]
    public partial int ModelIndex { get; set; } = -1;

    [ObservableProperty]
    public partial bool HasModels { get; private set; }

    [ObservableProperty]
    public partial bool HasNoModels { get; private set; }

    [ObservableProperty]
    public partial int LevelIndex { get; set; } = -1;

    [ObservableProperty]
    public partial int TopicIndex { get; set; } = -1;

    [ObservableProperty]
    public partial int TypeIndex { get; set; } = -1;

    [ObservableProperty]
    public partial int CountIndex { get; set; } = -1;

    /// <summary>The controls are disabled until the first load ends.</summary>
    [ObservableProperty]
    public partial bool IsReady { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(ClearHistoryCommand))]
    public partial bool IsDataBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDataSuccess))]
    public partial string DataSuccess { get; private set; } = string.Empty;

    public bool HasDataSuccess => DataSuccess.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDataError))]
    public partial string DataError { get; private set; } = string.Empty;

    public bool HasDataError => DataError.Length > 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Message = string.Empty;
        await ShowStoredAsync();
        IsReady = true;
    }

    [RelayCommand]
    private void OpenModels() => navigationService.NavigateTo(PageKeys.AIModels);

    partial void OnThemeIndexChanged(int value)
    {
        if (_isShowing || value < 0)
        {
            return;
        }

        var theme = (AppTheme)value;
        themeService.Apply(theme);
        SaveSettings(settings => settings with { Theme = theme }, () => themeService.Apply(_settings.Theme));
    }

    partial void OnLanguageIndexChanged(int value)
    {
        if (!_isShowing && value >= 0)
        {
            SaveSettings(settings => settings with { ExplanationLanguage = (ExplanationLanguage)value });
        }
    }

    partial void OnUseCpuOnlyChanged(bool value)
    {
        if (!_isShowing)
        {
            SaveSettings(settings => settings with { UseCpuOnly = value });
        }
    }

    partial void OnStartModelOnLaunchChanged(bool value)
    {
        if (!_isShowing)
        {
            SaveSettings(settings => settings with { StartModelOnLaunch = value });
        }
    }

    partial void OnModelIndexChanged(int value)
    {
        if (!_isShowing && value >= 0 && value < _models.Count)
        {
            var modelId = _models[value].ModelId;
            // The runtime view model saves this one, in the same queue. It handles every error.
            _ = SaveAsync(
                runtime.SelectModelAsync(modelId),
                () => _settings = _settings with { SelectedModelId = modelId },
                () => Task.CompletedTask);
        }
    }

    partial void OnLevelIndexChanged(int value)
    {
        if (!_isShowing && value >= 0)
        {
            var level = Levels[value];
            SaveProfile(
                profile => profile with { Level = level },
                profile => exercises.SetOptionsAsync(level: profile.Level),
                exercises.SetOptionsAsync(level: level));
        }
    }

    partial void OnTopicIndexChanged(int value)
    {
        if (!_isShowing && value >= 0)
        {
            var topicId = GrammarTopic.All[value].Id;
            SaveProfile(
                profile => profile with { TopicId = topicId },
                profile => exercises.SetOptionsAsync(topicId: profile.TopicId),
                exercises.SetOptionsAsync(topicId: topicId));
        }
    }

    partial void OnTypeIndexChanged(int value)
    {
        if (!_isShowing && value >= 0)
        {
            var type = exercises.Types[value].Type;
            SaveProfile(
                profile => profile with { ExerciseType = type },
                profile => exercises.SetOptionsAsync(type: profile.ExerciseType),
                exercises.SetOptionsAsync(type: type));
        }
    }

    partial void OnCountIndexChanged(int value)
    {
        if (!_isShowing && value >= 0)
        {
            var count = Counts[value];
            SaveProfile(
                profile => profile with { ExerciseCount = count },
                profile => exercises.SetOptionsAsync(count: profile.ExerciseCount),
                exercises.SetOptionsAsync(count: count));
        }
    }

    private void SaveSettings(Func<UserSettings, UserSettings> change, Action? restore = null) =>
        // It handles every error.
        _ = SaveAsync(
            saveQueue.RunAsync(() => settingsStore.UpdateUserSettingsAsync(change, CancellationToken.None)),
            () => _settings = change(_settings),
            () =>
            {
                restore?.Invoke();
                return Task.CompletedTask;
            });

    /// <param name="change">Changes one value of the stored profile, so the other values stay.</param>
    /// <param name="restore">Shows the stored value on the Exercises page again.</param>
    /// <param name="applied">The change of the Exercises page, which already runs.</param>
    private void SaveProfile(
        Func<LearningProfile, LearningProfile> change, Func<LearningProfile, Task> restore, Task applied) =>
        // It handles every error.
        _ = SaveAsync(
            saveQueue.RunAsync(async () =>
            {
                // No continuation on the UI thread, which is blocked while the window closes.
                var profile = await settingsStore.GetLearningProfileAsync(CancellationToken.None)
                    .ConfigureAwait(false) ?? new LearningProfile();
                await settingsStore.SaveLearningProfileAsync(change(profile), CancellationToken.None)
                    .ConfigureAwait(false);
            }),
            () => _profile = change(_profile),
            async () =>
            {
                await applied;
                await restore(_profile);
            });

    /// <param name="saving">A save that the queue already has, so saves keep the order of the changes.</param>
    private async Task SaveAsync(Task saving, Action saved, Func<Task> restore)
    {
        _changeCount++;
        Message = string.Empty;
        try
        {
            await saving;
            saved();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "A setting could not be saved");
            Message = "The setting could not be saved.";
            await ShowStoredAsync();
            await restore();
        }
    }

    private async Task ShowStoredAsync()
    {
        var changeCount = _changeCount;
        var settings = _settings;
        var profile = _profile;
        var models = _models;
        try
        {
            // The queue makes the read wait for the saves that are not complete.
            await saveQueue.RunAsync(async () =>
            {
                settings = await settingsStore.GetUserSettingsAsync(CancellationToken.None).ConfigureAwait(false);
                profile = await settingsStore.GetLearningProfileAsync(CancellationToken.None).ConfigureAwait(false)
                    ?? new LearningProfile();
            });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The settings could not be loaded");
            Message = "Your settings could not be loaded.";
        }

        try
        {
            // A model without catalog data cannot start.
            models = (await modelManager.GetInstalledModelsAsync())
                .Where(model => model.Metadata is not null)
                .ToList();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The installed models could not be read");
            Message = "The installed models could not be read.";
        }

        // A newer change is already on the page.
        if (changeCount == _changeCount)
        {
            _settings = settings;
            _profile = profile;
            _models = models;
            Show();
        }
    }

    private void Show()
    {
        _isShowing = true;
        try
        {
            ThemeIndex = (int)_settings.Theme;
            LanguageIndex = (int)_settings.ExplanationLanguage;
            UseCpuOnly = _settings.UseCpuOnly;
            StartModelOnLaunch = _settings.StartModelOnLaunch;

            var names = _models.Select(model => model.DisplayName).ToList();
            if (!names.SequenceEqual(ModelNames))
            {
                ModelNames = names;
            }

            HasModels = _models.Count > 0;
            HasNoModels = !HasModels;
            // The model that was ready last is newer than the stored one, which can still be saving.
            var modelId = runtime.LastReadyModelId ?? _settings.SelectedModelId;
            ModelIndex = _models.ToList().FindIndex(model => model.ModelId == modelId);

            LevelIndex = Levels.ToList().IndexOf(_profile.Level);
            TopicIndex = GrammarTopic.All.ToList().FindIndex(topic => topic.Id == _profile.TopicId);
            TypeIndex = exercises.Types.ToList().FindIndex(type => type.Type == _profile.ExerciseType);
            CountIndex = Counts.ToList().IndexOf(_profile.ExerciseCount);
        }
        finally
        {
            _isShowing = false;
        }
    }

    private bool CanUseData() => !IsDataBusy;

    [RelayCommand(CanExecute = nameof(CanUseData))]
    private Task ExportAsync() => RunDataOperationAsync(
        async () =>
        {
            var name = $"english-learning-data-{timeProvider.GetLocalNow():yyyy-MM-dd}";
            if (await dialogService.PickSaveFileAsync(name, "JSON file", ".json") is { } path)
            {
                await exporter.ExportAsync(path, CancellationToken.None);
                DataSuccess = $"Your data was exported to {path}";
            }
        },
        exception => exception is StorageException { Error: StorageError.ExportFailed }
            ? "Your data could not be exported. Select another folder and try again."
            : "Your learning data could not be exported, because it could not be read. Try again.");

    [RelayCommand(CanExecute = nameof(CanUseData))]
    private Task ClearHistoryAsync() => RunDataOperationAsync(
        async () =>
        {
            var isConfirmed = await dialogService.ConfirmAsync(
                "Clear learning history?",
                "This deletes all your answers, mistakes, saved exercises and memorization progress. Statistics, "
                + "topic status, recommendations and review dates start again.\n\nYour word lists, settings, "
                + "downloaded models and AI engines stay.\n\n"
                + "You cannot undo this.",
                "Clear history");
            if (isConfirmed)
            {
                // An open session holds the old progress and would save it again.
                memorization.EndSession("The session ended because the learning history was cleared.");
                // The queue lets the progress saves that still run finish first.
                await saveQueue.RunAsync(() => history.ClearAsync(CancellationToken.None));
                DataSuccess = "Your learning history was cleared.";
            }
        },
        _ => "Your learning history could not be cleared. Nothing was deleted.");

    private async Task RunDataOperationAsync(Func<Task> operation, Func<Exception, string> getFailureMessage)
    {
        IsDataBusy = true;
        DataSuccess = string.Empty;
        DataError = string.Empty;
        try
        {
            await operation();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "A data operation failed");
            DataError = getFailureMessage(exception);
        }
        finally
        {
            IsDataBusy = false;
        }
    }
}
