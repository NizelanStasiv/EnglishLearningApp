namespace EnglishLearningApp.Application.Models;

public enum StorageError
{
    /// <summary>The database could not be opened, read or written.</summary>
    OperationFailed,

    /// <summary>An attempt refers to an exercise that is not stored.</summary>
    ExerciseNotStored,

    /// <summary>The export file could not be written.</summary>
    ExportFailed
}

/// <summary>An expected storage failure. The UI maps <see cref="Error"/> to a message.</summary>
public sealed class StorageException(StorageError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public StorageError Error { get; } = error;
}
