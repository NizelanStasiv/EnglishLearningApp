using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>
/// Spaced repetition state by item key. Every method throws <see cref="StorageException"/> on failure.
/// Deleting a word list and clearing the learning history delete progress too, and the data export includes it.
/// </summary>
public interface IMemorizationProgressStore
{
    /// <summary>Returns the progress of the keys that have one, in any order. Keys are compared exactly.</summary>
    Task<IReadOnlyList<ItemProgress>> GetAsync(
        IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    /// <summary>Adds the progress or replaces the one with the same key.</summary>
    Task SaveAsync(ItemProgress progress, CancellationToken cancellationToken);
}
