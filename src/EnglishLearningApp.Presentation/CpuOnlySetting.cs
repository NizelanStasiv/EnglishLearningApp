using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation;

internal static class CpuOnlySetting
{
    /// <summary>Returns the default when the settings cannot be read, as the start of a model does.</summary>
    public static async Task<bool> ReadUseCpuOnlyAsync(
        this ISettingsStore settingsStore, ILogger logger, CancellationToken cancellationToken = default)
    {
        try
        {
            return (await settingsStore.GetUserSettingsAsync(cancellationToken)).UseCpuOnly;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The settings could not be read");
            return new UserSettings().UseCpuOnly;
        }
    }
}
