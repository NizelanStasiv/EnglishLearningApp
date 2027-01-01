using CommunityToolkit.Mvvm.ComponentModel;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>
/// The word lists that the pages show. Changes go through the save queue, so that they keep their order with the
/// saves of the memorization progress.
/// </summary>
public partial class WordListLibrary(
    IWordListStore store, SerialTaskQueue saveQueue, ILogger<WordListLibrary> logger) : ObservableObject
{
    [ObservableProperty]
    public partial IReadOnlyList<WordList> Lists { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    /// <summary>
    /// Raised before and after a list is saved or deleted. The second time catches work that started in between.
    /// </summary>
    public event Action<Guid>? Changing;

    /// <summary>Raised after a list is saved, before the lists are read again.</summary>
    public event Action<Guid>? Saved;

    public void ShowMessage(string message) => Message = message;

    /// <summary>Handles every error. A failed read keeps the lists that are shown.</summary>
    public async Task LoadAsync()
    {
        try
        {
            IReadOnlyList<WordList> lists = [];
            await saveQueue.RunAsync(async () =>
                lists = await store.GetAllAsync(CancellationToken.None).ConfigureAwait(false));
            Message = string.Empty;
            Lists = lists;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The word lists could not be loaded");
            Message = "Your word lists could not be loaded. Open this page again to retry.";
        }
    }

    /// <summary>Throws when the list cannot be saved.</summary>
    public async Task SaveAsync(WordList list)
    {
        Changing?.Invoke(list.Id);
        await saveQueue.RunAsync(() => store.SaveAsync(list, CancellationToken.None));
        Changing?.Invoke(list.Id);
        Saved?.Invoke(list.Id);
        await LoadAsync();
    }

    /// <summary>Throws when the list cannot be deleted.</summary>
    public async Task DeleteAsync(Guid id)
    {
        Changing?.Invoke(id);
        await saveQueue.RunAsync(() => store.DeleteAsync(id, CancellationToken.None));
        Changing?.Invoke(id);
        await LoadAsync();
    }
}
