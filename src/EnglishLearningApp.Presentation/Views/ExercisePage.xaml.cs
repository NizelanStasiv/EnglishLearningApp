using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class ExercisePage : Page
{
    public ExerciseViewModel ViewModel { get; }

    public ExercisePage(ExerciseViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        Loaded += (_, _) => ViewModel.LoadCommand.Execute(null);
    }
}
