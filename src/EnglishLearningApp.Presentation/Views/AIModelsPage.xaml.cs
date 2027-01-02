using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class AIModelsPage : Page
{
    public AIModelsViewModel ViewModel { get; }

    public AIModelsPage(AIModelsViewModel viewModel, SelectionTranslationViewModel translation)
    {
        ViewModel = viewModel;
        InitializeComponent();
        SelectionTranslationPopup.Attach(AnswerText, translation);

        Loaded += (_, _) => ViewModel.RefreshCommand.Execute(null);
    }
}
