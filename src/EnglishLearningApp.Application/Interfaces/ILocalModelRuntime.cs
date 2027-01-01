using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface ILocalModelRuntime
{
    Task StartAsync(ModelRuntimeConfiguration configuration, CancellationToken cancellationToken = default);
    Task StopAsync(CancellationToken cancellationToken = default);
    Task<ModelResponse> GenerateAsync(ModelRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<string> GenerateStreamingAsync(ModelRequest request, CancellationToken cancellationToken = default);
    Task<bool> IsRunningAsync(CancellationToken cancellationToken = default);
}
