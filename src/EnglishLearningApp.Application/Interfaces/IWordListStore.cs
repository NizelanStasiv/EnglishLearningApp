using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Interfaces;

/// <summary>Stored word lists of the user. Every method throws <see cref="StorageException"/> on failure.</summary>
public interface IWordListStore
{
    /// <summary>All lists with their items, ordered by name. Items keep their saved order.</summary>
    Task<IReadOnlyList<WordList>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Returns null when there is no list with this id.</summary>
    Task<WordList?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the list or replaces the name and the items of the list with the same id. The caller checks the limits
    /// of <see cref="WordList"/>. In the same operation it deletes the progress of every key that starts with
    /// <see cref="WordList.GetKeyPrefix"/> and belongs to no item of the saved list.
    /// </summary>
    Task SaveAsync(WordList list, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the list, its items and the progress of its items as one operation. An unknown id changes nothing.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
