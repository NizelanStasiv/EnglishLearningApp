using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>Stored choices of the user. Every method throws <see cref="StorageException"/> on failure.</summary>
public interface ISettingsStore
{
    /// <summary>Returns null when the profile was never saved.</summary>
    Task<LearningProfile?> GetLearningProfileAsync(CancellationToken cancellationToken);

    Task SaveLearningProfileAsync(LearningProfile profile, CancellationToken cancellationToken);

    /// <summary>Returns the default settings when nothing was saved.</summary>
    Task<UserSettings> GetUserSettingsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads the settings, applies <paramref name="change"/> and saves the result as one operation, so callers
    /// that change different settings do not overwrite each other. <paramref name="change"/> runs on a
    /// background thread. It must only create the new value and must not call this store.
    /// </summary>
    Task UpdateUserSettingsAsync(Func<UserSettings, UserSettings> change, CancellationToken cancellationToken);
}
