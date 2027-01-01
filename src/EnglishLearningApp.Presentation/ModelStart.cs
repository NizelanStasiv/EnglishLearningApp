using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Presentation;

internal static class ModelStart
{
    /// <summary>Starts a model on request of the user. Returns the error text, or an empty string.</summary>
    public static async Task<string> TryStartAsync(this IModelRuntimeManager runtimeManager, string modelId)
    {
        try
        {
            await runtimeManager.StartAsync(modelId);
        }
        catch (OperationCanceledException)
        {
            // The user stopped the model while it was loading.
        }
        catch (ModelRuntimeException exception)
        {
            return RuntimeMessages.GetError(exception.Error);
        }
        catch (Exception)
        {
            // The manager already wrote the details to the log.
            return RuntimeMessages.GetError(ModelRuntimeError.StartupFailed);
        }

        return string.Empty;
    }
}
