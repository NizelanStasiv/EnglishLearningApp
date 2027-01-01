using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class LearningTopicsPage : Page
{
    public LearningTopicsViewModel ViewModel { get; }

    public LearningTopicsPage(LearningTopicsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
