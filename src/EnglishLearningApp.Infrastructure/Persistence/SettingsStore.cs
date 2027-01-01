using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Learning;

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
                await context.SaveChangesAsync(token);
            },
            cancellationToken);
    }

    public Task<UserSettings> GetUserSettingsAsync(CancellationToken cancellationToken) =>
        database.ExecuteAsync(
            async (context, token) =>
            {
                var entity = await context.UserSettings.FindAsync([LearningDbContext.SingleRowId], token);
                return new UserSettings { SelectedModelId = entity?.SelectedModelId };
            },
            cancellationToken);

    public Task SaveUserSettingsAsync(UserSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return database.ExecuteAsync(
            async (context, token) =>
            {
                var entity = await context.UserSettings.FindAsync([LearningDbContext.SingleRowId], token);
                if (entity is null)
                {
                    entity = new UserSettingsEntity { Id = LearningDbContext.SingleRowId };
                    context.UserSettings.Add(entity);
                }

                entity.SelectedModelId = settings.SelectedModelId;
                await context.SaveChangesAsync(token);
            },
            cancellationToken);
    }

    // An unreadable value gets the default, so the other choices of the user stay.
    private static LearningProfile ToProfile(LearningProfileEntity entity)
    {
        var defaults = new LearningProfile();
        return new LearningProfile
        {
            Level = StoredEnum.TryParse(entity.Level, out Domain.Enums.DifficultyLevel level) ? level : defaults.Level,
            TopicId = entity.TopicId,
            ExerciseType = StoredEnum.TryParse(entity.ExerciseType, out Domain.Enums.ExerciseType type)
                ? type
                : defaults.ExerciseType,
            ExerciseCount = entity.ExerciseCount,
            CustomInstructions = entity.CustomInstructions
        };
    }
}
