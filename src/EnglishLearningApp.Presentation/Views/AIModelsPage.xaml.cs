using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class AIModelsPage : Page
{
    public AIModelsViewModel ViewModel { get; }

    public AIModelsPage(AIModelsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        Loaded += (_, _) => ViewModel.RefreshCommand.Execute(null);
    }
}
