using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Presentation;

internal static class RuntimeMessages
{
    public static string GetStatus(RuntimeStatus status) => status.State switch
    {
        RuntimeState.NotInitialized => "No model is running",
        RuntimeState.Initializing => "Preparing…",
        RuntimeState.LoadingModel => $"Loading {status.ModelName}…",
        RuntimeState.Ready => $"{status.ModelName} is ready ({GetBackendName(status.Backend)})",
        RuntimeState.Generating => $"{status.ModelName} is writing an answer…",
        RuntimeState.Stopping => "Stopping…",
        _ => status.Error is { } error ? GetError(error) : "The AI engine has a problem."
    };

    public static string GetError(ModelRuntimeError error) => error switch
    {
        ModelRuntimeError.RuntimeNotInstalled => "Download an AI engine first.",
        ModelRuntimeError.ModelNotInstalled => "The model file was not found. Select Refresh.",
        ModelRuntimeError.InsufficientMemory =>
            "There is not enough free memory. Close other applications or select a smaller model.",
        ModelRuntimeError.StartupFailed => "The model could not start. Try again or select another AI engine.",
        ModelRuntimeError.Crashed => "The AI engine stopped unexpectedly. Run the model again.",
        ModelRuntimeError.Busy => "The AI engine is busy. Wait until the current operation ends.",
        ModelRuntimeError.NotReady => "Run a model first.",
        ModelRuntimeError.ContextTooLong => "The text is too long for this model.",
        ModelRuntimeError.MissingDependency => "A Windows component is missing. "
            + "Install the Microsoft Visual C++ Redistributable (x64) from Microsoft, or reinstall the app.",
        _ => "The model returned an answer that the application cannot read. Try again."
    };

    public static string GetBackendName(string? backend) => backend switch
    {
        InferenceBackends.Cuda => "CUDA",
        InferenceBackends.Vulkan => "Vulkan",
        InferenceBackends.Cpu => "CPU",
        _ => backend ?? string.Empty
    };
}
