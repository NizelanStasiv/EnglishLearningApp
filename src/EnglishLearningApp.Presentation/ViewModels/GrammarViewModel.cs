using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Learning.Reference;
using EnglishLearningApp.Presentation.Services;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>The grammar rules with a search, in the language of the explanations.</summary>
public partial class GrammarViewModel(
    ISettingsStore settingsStore,
    ExerciseViewModel exercises,
    PracticeModeState practiceMode,
    INavigationService navigationService,
    ILogger<GrammarViewModel> logger) : ObservableObject
{
    private ExplanationLanguage _language = new UserSettings().ExplanationLanguage;

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<GrammarSectionViewModel> Sections { get; private set; } = [];

    [ObservableProperty]
    public partial bool HasNoMatches { get; private set; }

    partial void OnSearchTextChanged(string value) => ShowSections();

    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            _language = (await settingsStore.GetUserSettingsAsync(CancellationToken.None)).ExplanationLanguage;
        }
        catch (Exception exception)
        {
            // The rules stay readable in the default language.
            logger.LogError(exception, "The explanation language could not be read");
        }

        ShowSections();
    }

    private void ShowSections()
    {
        var search = SearchText.Trim();
        var practice = new AsyncRelayCommand<string>(PracticeAsync);
        var sections = new List<GrammarSectionViewModel>();
        foreach (var section in GrammarReference.Sections)
        {
            // A match of the title shows the whole section.
            var showsAll = search.Length == 0 || Contains(section.Title, search);
            var rules = section.Rules
                .Where(rule => showsAll || Matches(rule, search))
                .Select(rule => new GrammarRuleViewModel(rule, _language))
                .ToList();
            if (rules.Count > 0)
            {
                // One letter matches almost every rule, so it opens no section.
                sections.Add(new GrammarSectionViewModel(section, rules, practice)
                {
                    IsExpanded = search.Length > 1
                });
            }
        }

        Sections = sections;
        HasNoMatches = sections.Count == 0;
    }

    private bool Matches(GrammarRule rule, string search)
        => Contains(rule.Title, search)
            || Contains(rule.Explanation.Get(_language), search)
            || rule.Forms.Concat(rule.Examples)
                .Concat(rule.Mistakes.SelectMany(mistake => new[] { mistake.Wrong, mistake.Correct }))
                .Any(text => Contains(text, search));

    private static bool Contains(string text, string search) =>
        text.Contains(search, StringComparison.CurrentCultureIgnoreCase);

    private async Task PracticeAsync(string? topicId)
    {
        await exercises.SetOptionsAsync(topicId: topicId);
        practiceMode.Mode = ExerciseMode.Grammar;
        navigationService.NavigateTo(PageKeys.Exercise);
    }
}
