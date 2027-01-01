namespace EnglishLearningApp.Domain.Enums;

public enum RuntimeState
{
    NotInitialized,
    Initializing,
    Ready,
    LoadingModel,
    Generating,
    Stopping,
    Error
}
