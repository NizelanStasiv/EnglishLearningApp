using System.Security;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed class LearningDataExporter(
    ILearningHistory history,
    ISettingsStore settingsStore,
    TimeProvider timeProvider,
    ILogger<LearningDataExporter> logger) : ILearningDataExporter
{
    private const int FormatVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        // The default encoder escapes Ukrainian letters and apostrophes. The file is not embedded in HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public Task ExportAsync(string filePath, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return Task.Run(() => ExportCoreAsync(filePath, cancellationToken), cancellationToken);
    }

    private async Task ExportCoreAsync(string filePath, CancellationToken cancellationToken)
    {
        var profile = await settingsStore.GetLearningProfileAsync(cancellationToken).ConfigureAwait(false);
        var attempts = await history.GetAttemptsAsync(null, cancellationToken).ConfigureAwait(false);
        var file = new ExportFile(
            FormatVersion,
            timeProvider.GetUtcNow().UtcDateTime,
            profile,
            attempts.Select(ToExport).ToList());

        try
        {
            await WriteAsync(Path.GetFullPath(filePath), file, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or SecurityException)
        {
            logger.LogError(exception, "The learning data could not be exported");
            throw new StorageException(
                StorageError.ExportFailed, "The export file could not be written.", exception);
        }

        logger.LogInformation("Exported {Attempts} attempts", attempts.Count);
    }

    // The target changes only when the new content is complete.
    private async Task WriteAsync(string targetPath, ExportFile file, CancellationToken cancellationToken)
    {
        // The same folder, so that the move does not copy between drives.
        var temporaryPath = Path.Combine(Path.GetDirectoryName(targetPath)!, $"export-{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
            {
                await JsonSerializer.SerializeAsync(stream, file, JsonOptions, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, targetPath, overwrite: true);
        }
        finally
        {
            DeleteIfLeft(temporaryPath);
        }
    }

    private void DeleteIfLeft(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Not thrown, so that it does not hide the reason of the failed export.
            logger.LogWarning(exception, "A temporary export file could not be deleted");
        }
    }

    private static ExportAttempt ToExport(ExerciseAttempt attempt) => new(
        attempt.CompletedAt.UtcDateTime,
        attempt.TopicId,
        attempt.ExerciseType,
        attempt.Difficulty,
        attempt.Question,
        attempt.UserAnswer,
        attempt.CorrectedAnswer,
        attempt.Verdict,
        attempt.Mistakes);

    // The records fix the file format. A change of it needs a new format version.
    private sealed record ExportFile(
        int FormatVersion,
        DateTime ExportedAtUtc,
        LearningProfile? Profile,
        IReadOnlyList<ExportAttempt> Attempts);

    private sealed record ExportAttempt(
        DateTime CompletedAtUtc,
        string TopicId,
        ExerciseType ExerciseType,
        DifficultyLevel Difficulty,
        string Question,
        string UserAnswer,
        string CorrectedAnswer,
        AnswerVerdict Verdict,
        IReadOnlyList<AnswerMistake> Mistakes);
}
