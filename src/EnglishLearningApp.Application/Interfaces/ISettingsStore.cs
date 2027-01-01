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

    Task SaveUserSettingsAsync(UserSettings settings, CancellationToken cancellationToken);
}
