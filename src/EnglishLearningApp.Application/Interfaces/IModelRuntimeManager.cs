using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>Controls the runtime lifecycle. It allows one operation at a time.</summary>
public interface IModelRuntimeManager
{
    RuntimeStatus Status { get; }

    /// <summary>Raised on any thread.</summary>
    event EventHandler<RuntimeStatus>? StatusChanged;

    /// <summary>Loads an installed model. Stops the current model first.</summary>
    Task StartAsync(string modelId, CancellationToken cancellationToken = default);

    /// <summary>Cancels the current operation and unloads the model.</summary>
    Task StopAsync(CancellationToken cancellationToken = default);

    Task<ModelResponse> GenerateAsync(ModelRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> GenerateStreamingAsync(ModelRequest request, CancellationToken cancellationToken = default);
}
