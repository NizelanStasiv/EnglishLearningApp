using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Domain.Memorization.Lists;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <param name="ShowsGroup">True when an item of the list has a group.</param>
public sealed record MemorizationRow(string Prompt, string Forms, string Translation, string Group, bool ShowsGroup)
{
    public string Name => $"{Prompt}: {Forms}. {Translation}. {Group}";

    // Screen readers read it.
    public override string ToString() => Name;
}

/// <summary>A built-in list with its progress and its table.</summary>
public partial class MemorizationListCardViewModel(
    MemorizationList list, string description, ICommand memorizeCommand) : ObservableObject
{
    public MemorizationList List => list;
    public string Title => list.Title;
    public string Description => description;
    public string MemorizeId => $"MemorizeList-{list.Id}";
    public string MemorizeName => $"Memorize {list.Title}";
    public string ViewId => $"ViewList-{list.Id}";
    public string ViewName => $"View {list.Title}";
    public string TableId => $"ListTable-{list.Id}";
    public string StatusId => $"ListStatus-{list.Id}";
    public string ListId => list.Id;
    public ICommand MemorizeCommand => memorizeCommand;
    public bool HasGroups { get; } = list.Items.Any(item => !string.IsNullOrEmpty(item.Group));

    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rows))]
    public partial bool IsTableShown { get; set; }

    public IReadOnlyList<MemorizationRow> Rows => IsTableShown
        ? list.Items.Select(item => new MemorizationRow(
            item.Prompt,
            string.Join(" · ", item.Parts.Select(part => part.DisplayText)),
            item.Translation ?? string.Empty,
            item.Group ?? string.Empty,
            HasGroups)).ToList()
        : [];
}

public partial class MemorizationCatalogViewModel(
    IMemorizationService memorization,
    ISettingsStore settingsStore,
    SerialTaskQueue saveQueue,
    MemorizeViewModel memorize,
    PracticeModeState practiceMode,
    INavigationService navigationService,
    ILogger<MemorizationCatalogViewModel> logger) : ObservableObject
{
    [ObservableProperty]
    public partial IReadOnlyList<MemorizationListCardViewModel> Cards { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    [RelayCommand]
    private async Task LoadAsync()
    {
        Message = string.Empty;
        var language = new Domain.Learning.UserSettings().ExplanationLanguage;
        try
        {
            language = (await settingsStore.GetUserSettingsAsync(CancellationToken.None)).ExplanationLanguage;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The explanation language could not be read");
        }

        var openCommand = new RelayCommand<string>(Memorize);
        var cards = BuiltInLists.All
            .Select(list => new MemorizationListCardViewModel(list, list.Description.Get(language), openCommand))
            .ToList();
        Cards = cards;
        try
        {
            foreach (var card in cards)
            {
                MemorizationStatus? status = null;
                // The queue makes the read wait for the saves that are not complete.
                await saveQueue.RunAsync(async () => status = await memorization
                    .GetStatusAsync(card.List.Items, CancellationToken.None)
                    .ConfigureAwait(false));
                card.StatusText = status is null ? string.Empty : MemorizationMessages.GetStatus(status);
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The memorization progress could not be read");
            Message = MemorizationMessages.StatusNotLoaded;
        }
    }

    private void Memorize(string? listId)
    {
        if (listId is null)
        {
            return;
        }

        memorize.Select(listId, endOtherSession: true);
        practiceMode.Mode = ExerciseMode.Memorize;
        navigationService.NavigateTo(PageKeys.Exercise);
    }
}
