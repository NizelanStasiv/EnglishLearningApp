using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class GrammarPage : Page
{
    public GrammarViewModel Rules { get; }
    public MemorizationCatalogViewModel Catalog { get; }

    public GrammarPage(
        GrammarViewModel rules, MemorizationCatalogViewModel catalog, SelectionTranslationViewModel translation)
    {
        Rules = rules;
        Catalog = catalog;
        InitializeComponent();
        SelectionTranslationPopup.Attach(this, translation);

        Loaded += (_, _) =>
        {
            Rules.LoadCommand.Execute(null);
            Catalog.LoadCommand.Execute(null);
        };
    }

    // A list without groups has no empty column.
    public static GridLength GetGroupWidth(bool isShown) => new(isShown ? 1 : 0, GridUnitType.Star);

    private void PartSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        // The first selection comes before the panels exist.
        if (RulesPanel is null || MemorizePanel is null)
        {
            return;
        }

        var showRules = sender.SelectedItem == RulesPart;
        RulesPanel.Visibility = showRules ? Visibility.Visible : Visibility.Collapsed;
        MemorizePanel.Visibility = showRules ? Visibility.Collapsed : Visibility.Visible;
    }
}
