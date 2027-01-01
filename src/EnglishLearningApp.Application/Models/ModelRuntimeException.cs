namespace EnglishLearningApp.Application.Models;

public enum ModelRuntimeError
{
    RuntimeNotInstalled,
    ModelNotInstalled,
    InsufficientMemory,
    StartupFailed,
    Crashed,
    Busy,
    NotReady,
    ContextTooLong,
    InvalidResponse,
    MissingDependency
}

/// <summary>An expected runtime failure. The UI maps <see cref="Error"/> to a message.</summary>
public sealed class ModelRuntimeException(
    ModelRuntimeError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public ModelRuntimeError Error { get; } = error;
}
