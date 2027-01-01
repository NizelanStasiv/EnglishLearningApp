using System.Text.Json;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.EntityFrameworkCore;

namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed class SettingsStore(LearningDatabase database) : ISettingsStore
{
    public Task<LearningProfile?> GetLearningProfileAsync(CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            async (context, token) =>
            {
                var entity = await context.LearningProfiles.FindAsync([LearningDbContext.SingleRowId], token);
                return entity is null ? null : ToProfile(entity);
            },
            cancellationToken);

    public Task SaveLearningProfileAsync(LearningProfile profile, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return database.ExecuteAsync(
            async (context, token) =>
            {
                var entity = await context.LearningProfiles.FindAsync([LearningDbContext.SingleRowId], token);
                if (entity is null)
                {
                    entity = new LearningProfileEntity { Id = LearningDbContext.SingleRowId };
                    context.LearningProfiles.Add(entity);
                }

                entity.Level = profile.Level.ToString();
                entity.TopicId = profile.TopicId;
                entity.ExerciseType = profile.ExerciseType.ToString();
                entity.ExerciseCount = profile.ExerciseCount;
                entity.CustomInstructions = profile.CustomInstructions;
                entity.TenseMode = profile.TenseMode.ToString();
                entity.SelectedTensesJson = JsonSerializer.Serialize(profile.SelectedTenses);
                await context.SaveChangesAsync(token);
            },
            cancellationToken);
    }

    public Task<UserSettings> GetUserSettingsAsync(CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            async (context, token) =>
                ToSettings(await context.UserSettings.FindAsync([LearningDbContext.SingleRowId], token)),
            cancellationToken);

    public Task UpdateUserSettingsAsync(
        Func<UserSettings, UserSettings> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        return database.ExecuteAsync(
            async (context, token) =>
            {
                // The transaction takes the write lock before the read, so another instance cannot write between.
                await using var transaction = await context.Database.BeginTransactionAsync(token);
                var entity = await context.UserSettings.FindAsync([LearningDbContext.SingleRowId], token);
                var settings = change(ToSettings(entity));
                if (entity is null)
                {
                    entity = new UserSettingsEntity { Id = LearningDbContext.SingleRowId };
                    context.UserSettings.Add(entity);
                }

                entity.SelectedModelId = settings.SelectedModelId;
                entity.Theme = settings.Theme.ToString();
                entity.ExplanationLanguage = settings.ExplanationLanguage.ToString();
                entity.UseCpuOnly = settings.UseCpuOnly;
                entity.StartModelOnLaunch = settings.StartModelOnLaunch;
                await context.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            },
            cancellationToken);
    }

    private static UserSettings ToSettings(UserSettingsEntity? entity)
    {
        var defaults = new UserSettings();
        if (entity is null)
        {
            return defaults;
        }

        return new UserSettings
        {
            SelectedModelId = entity.SelectedModelId,
            Theme = StoredEnum.TryParse(entity.Theme, out AppTheme theme) ? theme : defaults.Theme,
            ExplanationLanguage = StoredEnum.TryParse(entity.ExplanationLanguage, out ExplanationLanguage language)
                ? language
                : defaults.ExplanationLanguage,
            UseCpuOnly = entity.UseCpuOnly,
            StartModelOnLaunch = entity.StartModelOnLaunch
        };
    }

    // An unreadable value gets the default, so the other choices of the user stay.
    private static LearningProfile ToProfile(LearningProfileEntity entity)
    {
        var defaults = new LearningProfile();
        return new LearningProfile
        {
            Level = StoredEnum.TryParse(entity.Level, out DifficultyLevel level) ? level : defaults.Level,
            TopicId = entity.TopicId,
            ExerciseType = StoredEnum.TryParse(entity.ExerciseType, out ExerciseType type)
                ? type
                : defaults.ExerciseType,
            ExerciseCount = entity.ExerciseCount,
            CustomInstructions = entity.CustomInstructions,
            TenseMode = StoredEnum.TryParse(entity.TenseMode, out TenseMode tenseMode)
                ? tenseMode
                : defaults.TenseMode,
            SelectedTenses = ToTenseIds(entity.SelectedTensesJson)
        };
    }

    // Unknown ids stay, like an unknown topic id. Broken JSON gives the default, which is no tenses.
    private static IReadOnlyList<string> ToTenseIds(string json)
    {
        try
        {
            var ids = JsonSerializer.Deserialize<List<string?>>(json);
            return ids?.OfType<string>().ToList() ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
