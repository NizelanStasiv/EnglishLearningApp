using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Interfaces;

public interface IWordTranslator
{
    /// <summary>
    /// Returns the entries in the same order, with a Ukrainian translation from the model for each entry that had
    /// none. The result is not saved. The words go to the model in groups. A failure or a cancellation after a
    /// finished group returns the finished translations, and the other entries stay without one. Before that, a
    /// failure throws <see cref="ModelRuntimeException"/>. An invalid English word throws
    /// <see cref="ArgumentException"/>. <paramref name="onFailure"/> gets the reason when a failure, and not a
    /// cancellation, ends a partial result.
    /// </summary>
    Task<IReadOnlyList<WordEntry>> TranslateMissingAsync(
        IReadOnlyList<WordEntry> entries,
        CancellationToken cancellationToken = default,
        Action<ModelRuntimeError>? onFailure = null);
}
