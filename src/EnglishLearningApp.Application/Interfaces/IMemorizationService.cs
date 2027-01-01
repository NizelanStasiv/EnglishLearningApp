using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services.Memorization;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>Memorization with spaced repetition, without AI. Storage methods throw <see cref="StorageException"/>.</summary>
public interface IMemorizationService
{
    Task<MemorizationStatus> GetStatusAsync(
        IReadOnlyList<MemorizationItem> items, CancellationToken cancellationToken);

    /// <param name="limit">Maximum number of different items.</param>
    /// <param name="isPractice">
    /// True takes items even when none is due. A correct answer before the due time keeps the schedule.
    /// </param>
    Task<MemorizationStart> StartAsync(
        IReadOnlyList<MemorizationItem> items, int limit, bool isPractice, CancellationToken cancellationToken);

    /// <summary>Saves the progress that <see cref="MemorizationSession.Answer"/> returned.</summary>
    Task SaveAsync(ItemProgress progress, CancellationToken cancellationToken);
}
