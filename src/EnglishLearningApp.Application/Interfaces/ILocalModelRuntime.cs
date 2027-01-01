using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>
/// One local inference engine with one loaded model. Expected failures throw
/// <see cref="ModelRuntimeException"/>. Use <see cref="IModelRuntimeManager"/> from the UI.
/// </summary>
public interface ILocalModelRuntime
{
    /// <summary>Raised when the engine stops without a call to <see cref="StopAsync"/>.</summary>
    event EventHandler? StoppedUnexpectedly;

    Task StartAsync(ModelRuntimeConfiguration configuration, CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task<ModelResponse> GenerateAsync(ModelRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> GenerateStreamingAsync(ModelRequest request, CancellationToken cancellationToken = default);
    Task<bool> IsRunningAsync(CancellationToken cancellationToken = default);
}
