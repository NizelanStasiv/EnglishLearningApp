using System.Security;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Persistence;

internal sealed class LearningDataExporter(
    ILearningHistory history,
    ISettingsStore settingsStore,
    IWordListStore wordListStore,
    MemorizationProgressStore progressStore,
    TimeProvider timeProvider,
    ILogger<LearningDataExporter> logger) : ILearningDataExporter
{
    // Version 2 added the word lists and the memorization progress.
    private const int FormatVersion = 2;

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
        var wordLists = await wordListStore.GetAllAsync(cancellationToken).ConfigureAwait(false);
        var progress = await progressStore.GetAllAsync(cancellationToken).ConfigureAwait(false);
        var file = new ExportFile(
            FormatVersion,
            timeProvider.GetUtcNow().UtcDateTime,
            profile,
            attempts.Select(ToExport).ToList(),
            wordLists.Select(ToExport).ToList(),
            progress.Select(ToExport).ToList());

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

        logger.LogInformation(
            "Exported {Attempts} attempts, {WordLists} word lists, {Memorized} memorized items",
            attempts.Count, wordLists.Count, progress.Count);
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

    private static ExportWordList ToExport(WordList list) => new(
        list.Id,
        list.Name,
        list.Items.Select(item => new ExportWord(item.English, item.Translation)).ToList());

    private static ExportProgress ToExport(ItemProgress progress) => new(
        progress.Key,
        progress.Box,
        progress.DueAt.UtcDateTime,
        progress.LastReviewedAt.UtcDateTime,
        progress.CorrectCount,
        progress.WrongCount);

    // The records fix the file format. A removed or changed field needs a new format version, an added one does not.
    private sealed record ExportFile(
        int FormatVersion,
        DateTime ExportedAtUtc,
        LearningProfile? Profile,
        IReadOnlyList<ExportAttempt> Attempts,
        IReadOnlyList<ExportWordList> WordLists,
        IReadOnlyList<ExportProgress> MemorizationProgress);

    // The id is part of the progress keys of the words.
    private sealed record ExportWordList(Guid Id, string Name, IReadOnlyList<ExportWord> Items);

    private sealed record ExportWord(string English, string? Translation);

    private sealed record ExportProgress(
        string Key,
        int Box,
        DateTime DueAtUtc,
        DateTime LastReviewedAtUtc,
        int CorrectCount,
        int WrongCount);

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
