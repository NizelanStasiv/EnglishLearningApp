using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Application.Interfaces;

public interface ILearningDataExporter
{
    /// <summary>
    /// Writes the learning profile, all answers, all word lists and all memorization progress to a JSON file and replaces an existing file. A failure or
    /// a cancellation leaves an existing file unchanged. Throws <see cref="StorageException"/> on failure.
    /// </summary>
    Task ExportAsync(string filePath, CancellationToken cancellationToken);
}
