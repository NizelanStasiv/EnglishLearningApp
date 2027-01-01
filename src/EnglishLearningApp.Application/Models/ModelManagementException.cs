namespace EnglishLearningApp.Application.Models;

public enum ModelManagementError
{
    InsufficientDiskSpace,
    DownloadInterrupted,
    InvalidModelFile,
    UntrustedSource,
    AlreadyDownloading,
    ModelNotFound,
    FolderNotAccessible
}

/// <summary>An expected model management failure. The UI maps <see cref="Error"/> to a message.</summary>
public sealed class ModelManagementException(
    ModelManagementError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public ModelManagementError Error { get; } = error;
}
